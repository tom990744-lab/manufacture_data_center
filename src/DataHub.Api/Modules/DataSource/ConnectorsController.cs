using System.Diagnostics;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.DataSource;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class ConnectorSaveRequest
{
    public string SystemType { get; set; } = "U9_CLOUD";
    public string ConnectorName { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string AccountId { get; set; } = "";
    public string AuthType { get; set; } = "APPSECRET";
    public string CredentialsRef { get; set; } = "";
    public int PageSize { get; set; } = 500;
    public long? OrgId { get; set; }
    public bool Enabled { get; set; } = true;
}

public class ConnectorStatusRequest
{
    public bool Enabled { get; set; }
}

[ApiController]
[Route("api/v1/connectors")]
public class ConnectorsController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly ConnectorFactory _factory;
    private readonly MappingEngine _engine;
    private readonly AuditService _audit;
    private readonly ILogger<ConnectorsController> _logger;

    public ConnectorsController(ISqlSugarClient db, ConnectorFactory factory, MappingEngine engine,
        AuditService audit, ILogger<ConnectorsController> logger)
    {
        _db = db;
        _factory = factory;
        _engine = engine;
        _audit = audit;
        _logger = logger;
    }

    [HttpGet]
    [RequirePermission("connector:view")]
    public async Task<ActionResult> List(string? systemType, string? keyword, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<CfgConnector>().Where(c => !c.IsDeleted);
        if (!string.IsNullOrWhiteSpace(systemType)) query = query.Where(c => c.SystemType == systemType);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(c => c.ConnectorName.Contains(keyword) || c.AccountId.Contains(keyword));
        var total = await query.CountAsync();
        var rows = await query.OrderBy(c => c.Id).ToPageListAsync(page.PageIndex, page.PageSize);
        var orgIds = rows.Where(r => r.OrgId is not null).Select(r => r.OrgId!.Value).Distinct().ToList();
        var orgs = orgIds.Count == 0 ? new List<SysOrg>()
            : await _db.Queryable<SysOrg>().Where(o => orgIds.Contains(o.Id)).ToListAsync();
        var taskCounts = await _db.Queryable<JobSyncTask>().Where(t => !t.IsDeleted)
            .GroupBy(t => t.ConnectorId).Select(t => new { t.ConnectorId, Count = SqlFunc.AggregateCount(t.Id) })
            .ToListAsync();

        var items = rows.Select(c => new
        {
            id = c.Id,
            systemType = c.SystemType,
            connectorName = c.ConnectorName,
            endpoint = c.Endpoint,
            accountId = c.AccountId,
            authType = c.AuthType,
            credentialsRef = c.CredentialsRef,
            pageSize = c.PageSize,
            orgId = c.OrgId,
            orgName = orgs.FirstOrDefault(o => o.Id == c.OrgId)?.OrgName,
            enabled = c.Enabled,
            lastTestAt = c.LastTestAt,
            lastTestResult = string.IsNullOrWhiteSpace(c.LastTestResult) ? null : Json.Deserialize<object>(c.LastTestResult),
            lastSuccessAt = c.LastSuccessAt,
            updatedAt = c.UpdatedAt,
            taskCount = taskCounts.FirstOrDefault(t => t.ConnectorId == c.Id)?.Count ?? 0
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpPost]
    [RequirePermission("connector:edit")]
    public async Task<ActionResult> Create([FromBody] ConnectorSaveRequest request)
    {
        await ValidateAsync(request, null);
        var entity = new CfgConnector
        {
            SystemType = request.SystemType,
            ConnectorName = request.ConnectorName,
            Endpoint = request.Endpoint.TrimEnd('/'),
            AccountId = request.AccountId,
            AuthType = request.AuthType,
            CredentialsRef = request.CredentialsRef,
            PageSize = request.PageSize,
            OrgId = request.OrgId,
            Enabled = request.Enabled,
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await _audit.WriteAsync(HttpContext, "数据源管理", "CREATE", request.ConnectorName, null, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpPut("{id:long}")]
    [RequirePermission("connector:edit")]
    public async Task<ActionResult> Update(long id, [FromBody] ConnectorSaveRequest request)
    {
        var entity = await _db.Queryable<CfgConnector>().Where(c => c.Id == id && !c.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("数据源不存在");
        if (!entity.Enabled && request.Enabled == false && entity.Endpoint != request.Endpoint)
        {
            // 允许修改，仅用于提示不会触发额外动作
        }
        await ValidateAsync(request, id);
        var before = Json.Serialize(new { entity.ConnectorName, entity.Endpoint, entity.AccountId, entity.Enabled });

        entity.SystemType = request.SystemType;
        entity.ConnectorName = request.ConnectorName;
        entity.Endpoint = request.Endpoint.TrimEnd('/');
        entity.AccountId = request.AccountId;
        entity.AuthType = request.AuthType;
        entity.CredentialsRef = request.CredentialsRef;
        entity.PageSize = request.PageSize;
        entity.OrgId = request.OrgId;
        entity.Enabled = request.Enabled;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        _factory.ClearToken(id);
        await _audit.WriteAsync(HttpContext, "数据源管理", "UPDATE", entity.ConnectorName, before, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpPut("{id:long}/status")]
    [RequirePermission("connector:edit")]
    public async Task<ActionResult> Toggle(long id, [FromBody] ConnectorStatusRequest request)
    {
        var entity = await _db.Queryable<CfgConnector>().Where(c => c.Id == id && !c.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("数据源不存在");
        entity.Enabled = request.Enabled;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        _factory.ClearToken(id);
        await _audit.WriteAsync(HttpContext, "数据源管理", request.Enabled ? "ENABLE" : "DISABLE", entity.ConnectorName);
        return Api(new { enabled = entity.Enabled });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("connector:edit")]
    public async Task<ActionResult> Delete(long id)
    {
        var entity = await _db.Queryable<CfgConnector>().Where(c => c.Id == id && !c.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("数据源不存在");
        var referenced = await _db.Queryable<JobSyncTask>()
            .Where(t => t.ConnectorId == id && !t.IsDeleted).AnyAsync();
        if (referenced)
            throw BizException.Invalid("数据源已被同步任务引用，请先解除引用或停用数据源");

        entity.IsDeleted = true;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "数据源管理", "DELETE", entity.ConnectorName);
        return Api(new { deleted = true });
    }

    /// <summary>连接测试：鉴权 + 拉取 1 页最小数据，记录耗时与结果；报文不落库敏感字段。</summary>
    [HttpPost("{id:long}/test")]
    [RequirePermission("connector:test")]
    public async Task<ActionResult> Test(long id, string? businessObject)
    {
        var cfg = await _db.Queryable<CfgConnector>().Where(c => c.Id == id && !c.IsDeleted).FirstAsync()
                  ?? throw BizException.NotFound("数据源不存在");
        var stopwatch = Stopwatch.StartNew();
        var result = new ConnectorTestResult { Success = false, Message = "未执行" };
        try
        {
            var connector = _factory.Create(cfg.SystemType);
            var secret = SecretResolver.Resolve(cfg.CredentialsRef, _logger);
            var token = await connector.AuthenticateAsync(cfg, secret);
            result.HttpStatus = 200;
            var obj = string.IsNullOrWhiteSpace(businessObject) ? "SALES_ORDER" : businessObject.ToUpperInvariant();
            var mappings = _engine.LoadMappings(cfg.SystemType, obj, null);
            if (mappings.Count == 0)
            {
                result.ErrorCode = ErrorCodes.SyncFieldMiss;
                result.Message = $"鉴权成功，但 {obj} 未配置字段映射，无法拉取测试数据";
            }
            else
            {
                var page = await connector.FetchPageAsync(cfg, token, obj, mappings,
                    DateTime.UtcNow.AddDays(-30), DateTime.UtcNow, 1, 5);
                result.Success = true;
                result.RowCount = page.ReturnedCount;
                result.Message = page.ReturnedCount == 0
                    ? "鉴权成功，最近 30 天无增量数据（空集）"
                    : $"鉴权成功，样例拉取 {page.ReturnedCount} 条";
                cfg.LastSuccessAt = DateTime.UtcNow;
            }
        }
        catch (BizException ex)
        {
            result.ErrorCode = ex.Code;
            result.Message = ex.Message;
            result.HttpStatus = ex.HttpStatus;
        }
        catch (Exception ex)
        {
            result.ErrorCode = ErrorCodes.SysError;
            result.Message = "连接测试异常：" + ex.Message;
        }
        stopwatch.Stop();
        result.ElapsedMs = (int)stopwatch.ElapsedMilliseconds;

        cfg.LastTestAt = DateTime.UtcNow;
        cfg.LastTestResult = Json.Serialize(new
        {
            success = result.Success,
            httpStatus = result.HttpStatus,
            elapsedMs = result.ElapsedMs,
            rowCount = result.RowCount,
            errorCode = result.ErrorCode,
            message = result.Message
        });
        cfg.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(cfg).UpdateColumns(c => new
        {
            c.LastTestAt, c.LastTestResult, c.LastSuccessAt, c.UpdatedAt
        }).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "数据源管理", "TEST", cfg.ConnectorName, null,
            Json.Serialize(result), result.Success ? "SUCCESS" : "FAILED");
        return Api(result);
    }

    private async Task ValidateAsync(ConnectorSaveRequest request, long? id)
    {
        if (request.SystemType is not ("KINGDEE_CLOUD" or "U9_CLOUD"))
            throw BizException.Invalid("数据源类型仅支持 KINGDEE_CLOUD / U9_CLOUD");
        if (string.IsNullOrWhiteSpace(request.ConnectorName))
            throw BizException.Invalid("数据源名称不能为空");
        if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out var uri))
            throw BizException.Invalid("接口地址必须是完整的 URL");
        var isLocal = uri.Host is "localhost" or "127.0.0.1";
        if (uri.Scheme != "https" && !isLocal)
            throw BizException.Invalid("接口地址必须为 HTTPS（本地联调 localhost 除外）");
        if (string.IsNullOrWhiteSpace(request.AccountId))
            throw BizException.Invalid("账套/租户标识不能为空");
        if (request.AuthType is not ("APPSECRET" or "OAUTH2" or "TOKEN"))
            throw BizException.Invalid("鉴权方式非法");
        if (!(request.CredentialsRef.StartsWith("ENV:") || request.CredentialsRef.StartsWith("VAULT:")))
            throw BizException.Invalid("凭证引用必须以 ENV: 或 VAULT: 前缀声明，禁止明文存储密钥");
        if (request.PageSize is < 1 or > 2000)
            throw BizException.Invalid("分页大小需在 1-2000 之间");

        var duplicate = await _db.Queryable<CfgConnector>()
            .Where(c => c.SystemType == request.SystemType && c.AccountId == request.AccountId
                        && c.Id != (id ?? 0) && !c.IsDeleted)
            .AnyAsync();
        if (duplicate) throw new BizException(ErrorCodes.DataDuplicate, "同一系统类型下账套标识已存在", 409);
    }
}
