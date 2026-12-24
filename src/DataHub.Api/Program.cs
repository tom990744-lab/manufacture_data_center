using System.Security.Claims;
using System.Text;
using System.Text.Json;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.DataSource;
using DataHub.Api.MockErp;
using DataHub.Api.Sync;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Tokens;
using Quartz;
using Serilog;
using SqlSugar;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------
// 日志：Serilog 结构化日志按天滚动写入 logs/log-yyyyMMdd.txt，保留 90 天
// ---------------------------------------------------------------------
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("app", "data-hub")
    .WriteTo.Console()
    .WriteTo.File(
        path: "logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 90,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {TraceId} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();
builder.Host.UseSerilog();

// ---------------------------------------------------------------------
// 基础设施注册
// ---------------------------------------------------------------------
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 32 * 1024 * 1024);
builder.Services.AddControllers(options => options.Filters.Add<AuthFilter>())
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        o.JsonSerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    });
builder.Services.AddHttpContextAccessor();

var connectionString = builder.Configuration.GetConnectionString("Default")
                       ?? "Host=127.0.0.1;Port=5432;Database=datahub;Username=postgres;Password=postgres;Timezone=UTC";
// 每个请求/后台作用域独立持有 SqlSugar 实例：批次执行在后台任务中运行，
// 共用单例会因 ExecutionContext 传递导致同一连接并发执行命令（Npgsql 1000A）。
builder.Services.AddScoped<ISqlSugarClient>(_ =>
{
    var client = new SqlSugarClient(new ConnectionConfig
    {
        ConnectionString = connectionString,
        DbType = DbType.PostgreSQL,
        IsAutoCloseConnection = true,
        InitKeyType = InitKeyType.Attribute,
        MoreSettings = new ConnMoreSettings { PgSqlIsAutoToLower = false },
        ConfigureExternalServices = new ConfigureExternalServices
        {
            // 统一把 DateTime 参数声明为 timestamptz，避免 SqlSugar 按本地时区转换导致时间偏移
            EntityService = (property, column) =>
            {
                if (property.PropertyType != typeof(DateTime) && property.PropertyType != typeof(DateTime?))
                    return;
                var explicitType = property.GetCustomAttributes(typeof(SugarColumn), false)
                    .OfType<SugarColumn>()
                    .Select(a => a.ColumnDataType)
                    .FirstOrDefault(t => !string.IsNullOrEmpty(t));
                if (string.IsNullOrEmpty(explicitType))
                    column.DataType = "timestamptz";
            }
        }
    });
    client.Aop.OnLogExecuting = (sql, pars) =>
    {
        // SqlSugar 读取 timestamptz 会转成本地时间，回写前统一还原为 UTC，避免时间偏移累积
        foreach (var p in pars ?? Array.Empty<SugarParameter>())
        {
            p.Value = p.Value switch
            {
                DateTime dt when dt.Kind == DateTimeKind.Local => dt.ToUniversalTime(),
                DateTime dt when dt.Kind == DateTimeKind.Unspecified => DateTime.SpecifyKind(dt, DateTimeKind.Utc),
                _ => p.Value
            };
        }
    };
    return client;
});

builder.Services.AddSingleton<IDataCache, CacheService>();
var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<UserContextService>();
builder.Services.AddScoped<DataHub.Api.Audit.AuditService>();
builder.Services.AddSingleton<ConnectorFactory>();
builder.Services.AddScoped<MappingEngine>();
builder.Services.AddScoped<SyncRunner>();
builder.Services.AddScoped<ReconcileService>();
builder.Services.AddScoped<SubscriptionDispatcher>();
builder.Services.AddSingleton<SyncScheduler>();
builder.Services.AddTransient<SyncQuartzJob>();
builder.Services.AddHostedService<SchedulerBootstrap>();
builder.Services.AddHttpClient();

// ---------------------------------------------------------------------
// 认证：JWT（Web 用户） + AppKey（下游应用账号）
// ---------------------------------------------------------------------
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret));
builder.Services.AddAuthentication(o =>
    {
        o.DefaultScheme = "Smart";
    })
    .AddPolicyScheme("Smart", "Smart", o =>
    {
        o.ForwardDefaultSelector = ctx =>
            ctx.Request.Headers.ContainsKey("X-App-Key")
                ? AppKeyAuthenticationHandler.SchemeName
                : JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = signingKey,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.Name
        };
    })
    .AddScheme<AuthenticationSchemeOptions, AppKeyAuthenticationHandler>(
        AppKeyAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();

// ---------------------------------------------------------------------
// 调度：Quartz.NET（cron + misfire 策略）
// ---------------------------------------------------------------------
builder.Services.AddQuartz(q =>
{
    q.SchedulerId = "datahub-scheduler";
    q.SchedulerName = "DataHub Sync Scheduler";
    q.UseDefaultThreadPool(tp => tp.MaxConcurrency = 4);
});
builder.Services.AddQuartzHostedService(o =>
{
    o.WaitForJobsToComplete = false;
});

var app = builder.Build();

// ---------------------------------------------------------------------
// 启动自检：数据库连接与初始化状态
// ---------------------------------------------------------------------
try
{
    using var startupScope = app.Services.CreateScope();
    var db = startupScope.ServiceProvider.GetRequiredService<ISqlSugarClient>();
    if (!db.Ado.IsValidConnection())
        Log.Warning("数据库连接不可用，请先执行 db 目录初始化脚本：{Connection}", connectionString);
    else
    {
        Log.Information("数据库连接正常：{Connection}", connectionString);
        // 预热实体元数据：SqlSugar 列缓存为惰性初始化，启动时单线程预热可避免并发首次查询时报集合被修改
        var entityTypes = typeof(DataHub.Api.Domain.SysUser).Assembly.GetTypes()
            .Where(t => t.GetCustomAttributes(typeof(SugarTable), false).Length > 0)
            .ToList();
        foreach (var type in entityTypes)
        {
            try
            {
                db.EntityMaintenance.GetEntityInfo(type);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "实体元数据预热失败：{Entity}", type.Name);
            }
        }
        Log.Information("实体元数据预热完成，共 {Count} 个表实体", entityTypes.Count);
    }
}
catch (Exception ex)
{
    Log.Error(ex, "数据库连接自检失败，请检查 appsettings.json 连接串");
}

app.UseMiddleware<TraceIdMiddleware>();
app.UseMiddleware<ExceptionMiddleware>();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapMockErp();
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = 404;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(Json.Serialize(new ApiResult
        {
            Code = ErrorCodes.NotFound,
            Message = "接口不存在",
            TraceId = context.Items[TraceIdMiddleware.ItemKey] as string ?? ""
        }));
        return;
    }

    var index = Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html");
    if (!File.Exists(index))
    {
        context.Response.StatusCode = 404;
        return;
    }
    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.SendFileAsync(index);
});

Log.Information("数据中心管理平台服务启动完成");
app.Run();
