using System.Linq.Expressions;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using SqlSugar;

namespace DataHub.Api.Auth;

/// <summary>单次请求的用户上下文：功能权限码集合 + 数据范围（组织）集合。</summary>
public class UserContext
{
    public long UserId { get; set; }
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public long OrgId { get; set; }
    public bool IsApp { get; set; }
    public long? AppId { get; set; }
    public HashSet<string> Permissions { get; set; } = new();
    public string ScopeType { get; set; } = "SELF";
    public bool AllOrg { get; set; }
    public HashSet<long> OrgIds { get; set; } = new();

    public bool Has(string? permission) =>
        string.IsNullOrEmpty(permission) || Permissions.Contains(permission);
}

public class UserContextService
{
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;

    public UserContextService(ISqlSugarClient db, IDataCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public static void Invalidate(IDataCache cache, long userId) => cache.Remove($"userctx:{userId}");

    public static void InvalidateRole(IDataCache cache) => cache.RemoveByPrefix("userctx:");

    public UserContext? Resolve(HttpContext http)
    {
        var identity = http.User.Identity;
        if (identity is null || !identity.IsAuthenticated) return null;

        var appId = http.User.FindFirst("app_id")?.Value;
        if (!string.IsNullOrEmpty(appId) && long.TryParse(appId, out var id))
            return ResolveApp(id);

        var sub = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                  ?? http.User.FindFirst("sub")?.Value;
        if (!long.TryParse(sub, out var userId)) return null;

        return Get(userId);
    }

    /// <summary>按用户构建上下文（带 60 秒缓存，权限变更时主动失效）。</summary>
    public UserContext? Get(long userId)
    {
        var cacheKey = $"userctx:{userId}";
        var cached = _cache.Get<UserContext>(cacheKey);
        if (cached is not null) return cached;

        var ctx = BuildUser(userId);
        if (ctx is not null) _cache.Set(cacheKey, ctx, TimeSpan.FromSeconds(60));
        return ctx;
    }

    private UserContext? BuildUser(long userId)
    {
        var user = _db.Queryable<SysUser>()
            .Where(u => u.Id == userId && !u.IsDeleted)
            .First();
        if (user is null || user.Status != "ACTIVE") return null;

        var now = DateTime.UtcNow;
        var roleIds = _db.Queryable<SysUserRole>()
            .Where(ur => ur.UserId == userId && (ur.ExpireAt == null || ur.ExpireAt > now))
            .Select(ur => ur.RoleId)
            .ToList();

        var ctx = new UserContext
        {
            UserId = user.Id,
            UserName = user.UserName,
            DisplayName = user.DisplayName,
            OrgId = user.OrgId
        };
        if (roleIds.Count == 0) return ctx;

        ctx.Permissions = _db.Queryable<SysRolePermission>()
            .InnerJoin<SysPermission>((rp, p) => rp.PermissionId == p.Id)
            .Where((rp, p) => roleIds.Contains(rp.RoleId) && !p.IsDeleted)
            .Select((rp, p) => p.PermCode)
            .ToList()
            .ToHashSet();

        var scopes = _db.Queryable<SysDataScope>()
            .Where(s => roleIds.Contains(s.RoleId) && !s.IsDeleted)
            .ToList();

        var allOrgs = _db.Queryable<SysOrg>().Where(o => !o.IsDeleted).ToList();
        var ids = new HashSet<long>();
        foreach (var scope in scopes)
        {
            switch (scope.ScopeType)
            {
                case "ALL":
                    ctx.AllOrg = true;
                    break;
                case "SELF":
                    ids.Add(user.OrgId);
                    break;
                case "SELF_AND_CHILD":
                    foreach (var orgId in SubTree(allOrgs, user.OrgId)) ids.Add(orgId);
                    break;
                default:
                    foreach (var orgId in Json.ToLongList(scope.OrgIds)) ids.Add(orgId);
                    break;
            }
        }

        ctx.ScopeType = scopes.FirstOrDefault()?.ScopeType ?? "SELF";
        ctx.OrgIds = ids;
        return ctx;
    }

    private UserContext? ResolveApp(long appId)
    {
        var cacheKey = $"appctx:{appId}";
        var cached = _cache.Get<UserContext>(cacheKey);
        if (cached is not null) return cached;

        var app = _db.Queryable<AppClient>().Where(a => a.Id == appId && !a.IsDeleted).First();
        if (app is null || app.Status != "ACTIVE") return null;
        if (app.ExpireAt is not null && app.ExpireAt < DateTime.UtcNow) return null;

        var ctx = new UserContext
        {
            UserId = 0,
            UserName = app.AppKey,
            DisplayName = app.AppName,
            IsApp = true,
            AppId = app.Id,
            Permissions = Json.ToStringList(app.PermCodes).ToHashSet(),
            ScopeType = app.OrgScope,
            AllOrg = app.OrgScope == "ALL",
            OrgIds = Json.ToLongList(app.OrgIds).ToHashSet()
        };
        _cache.Set(cacheKey, ctx, TimeSpan.FromSeconds(60));
        return ctx;
    }

    private static IEnumerable<long> SubTree(List<SysOrg> all, long rootId)
    {
        var result = new List<long> { rootId };
        var queue = new Queue<long>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var child in all.Where(o => o.ParentId == current))
            {
                if (result.Contains(child.Id)) continue;
                result.Add(child.Id);
                queue.Enqueue(child.Id);
            }
        }
        return result;
    }
}

/// <summary>声明接口所需权限码；未声明权限码的管理接口仍需登录。</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RequirePermissionAttribute : Attribute
{
    public string Code { get; }
    public RequirePermissionAttribute(string code) => Code = code;
}

/// <summary>匿名可访问端点标记（登录、验证码、模拟 ERP 等）。</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class PublicEndpointAttribute : Attribute
{
}

/// <summary>统一鉴权过滤器：解析上下文、校验权限码、越权写审计日志。</summary>
public class AuthFilter : IAsyncAuthorizationFilter, IOrderedFilter
{
    public int Order => -1000;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<AllowAnonymousAttribute>().Any() || metadata.OfType<PublicEndpointAttribute>().Any())
            return;

        var http = context.HttpContext;
        var svc = http.RequestServices.GetRequiredService<UserContextService>();
        var ctx = svc.Resolve(http);

        if (ctx is null)
        {
            context.Result = Envelope(http, 401, ErrorCodes.AuthUnauthorized, "登录状态已失效，请重新登录");
            return;
        }

        http.Items["userCtx"] = ctx;
        var required = metadata.OfType<RequirePermissionAttribute>().FirstOrDefault();
        if (required is not null && !ctx.Has(required.Code))
        {
            var audit = http.RequestServices.GetRequiredService<Audit.AuditService>();
            await audit.WriteAsync(http, "权限校验", "DENY", required.Code,
                null, Json.Serialize(new { required = required.Code }), "FAILED");
            context.Result = Envelope(http, 403, ErrorCodes.PermDenied,
                $"缺少权限码 {required.Code} 或数据范围越权");
        }
    }

    private static ObjectResult Envelope(HttpContext http, int status, string code, string message) =>
        new(new ApiResult
        {
            Code = code,
            Message = message,
            TraceId = http.Items[TraceIdMiddleware.ItemKey] as string ?? ""
        })
        { StatusCode = status };
}

/// <summary>下游应用账号（AppKey/AppSecret）鉴权处理器。</summary>
public class AppKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "AppKey";

    public AppKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var appKey = Request.Headers["X-App-Key"].FirstOrDefault();
        var appSecret = Request.Headers["X-App-Secret"].FirstOrDefault();
        if (string.IsNullOrEmpty(appKey) || string.IsNullOrEmpty(appSecret))
            return Task.FromResult(AuthenticateResult.NoResult());

        var db = Context.RequestServices.GetRequiredService<ISqlSugarClient>();
        var app = db.Queryable<AppClient>()
            .Where(a => a.AppKey == appKey && !a.IsDeleted)
            .First();
        if (app is null || app.Status != "ACTIVE")
            return Task.FromResult(AuthenticateResult.Fail("应用账号或密钥无效"));
        if (app.ExpireAt is not null && app.ExpireAt < DateTime.UtcNow)
            return Task.FromResult(AuthenticateResult.Fail("应用密钥已过期"));

        // 应用密钥使用 PBKDF2 校验成本较高，验证通过后写入 10 分钟缓存
        var cache = Context.RequestServices.GetRequiredService<IDataCache>();
        var fingerprint = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(appSecret)))[..16];
        var cacheKey = $"appauth:{appKey}:{fingerprint}";
        if (!cache.Get<bool>(cacheKey))
        {
            if (!PasswordHasher.Verify(appSecret, app.SecretHash))
                return Task.FromResult(AuthenticateResult.Fail("应用账号或密钥无效"));
            cache.Set(cacheKey, true, TimeSpan.FromMinutes(10));
        }

        if (app.LastUsedAt is null || app.LastUsedAt < DateTime.UtcNow.AddMinutes(-5))
        {
            app.LastUsedAt = DateTime.UtcNow;
            _ = Task.Run(() => db.Updateable<AppClient>()
                .SetColumns(a => new AppClient { LastUsedAt = app.LastUsedAt })
                .Where(a => a.Id == app.Id).ExecuteCommandAsync());
        }

        var claims = new[]
        {
            new Claim("app_id", app.Id.ToString()),
            new Claim(ClaimTypes.Name, app.AppKey),
            new Claim("display_name", app.AppName)
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

/// <summary>数据范围过滤：把 org_id IN (...) 条件统一注入查询。</summary>
public static class ScopeExtensions
{
    public static ISugarQueryable<T> WhereOrgIn<T>(this ISugarQueryable<T> query, UserContext ctx,
        Expression<Func<T, long>> orgSelector)
    {
        if (ctx.AllOrg) return query;
        var ids = ctx.OrgIds.ToList();
        if (ids.Count == 0) return query.Where(_ => false);

        var parameter = orgSelector.Parameters[0];
        var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains),
            new[] { typeof(long) }, Expression.Constant(ids), orgSelector.Body);
        return query.Where(Expression.Lambda<Func<T, bool>>(contains, parameter));
    }

    public static bool CanAccess(this UserContext ctx, long orgId) => ctx.AllOrg || ctx.OrgIds.Contains(orgId);
}
