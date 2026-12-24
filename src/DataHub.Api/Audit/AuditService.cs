using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using SqlSugar;

namespace DataHub.Api.Audit;

/// <summary>写操作审计：操作人、时间、IP、模块、动作、目标对象、前后值摘要、结果、traceId。</summary>
public class AuditService
{
    private readonly ISqlSugarClient _db;
    private readonly IHttpContextAccessor _http;

    public AuditService(ISqlSugarClient db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    public async Task WriteAsync(HttpContext http, string module, string action, string? targetKey,
        string? beforeJson = null, string? afterJson = null, string result = "SUCCESS")
    {
        var ctx = http.Items["userCtx"] as UserContext;
        var log = new SysAuditLog
        {
            OperatorId = ctx?.UserId,
            OperatorName = ctx?.DisplayName ?? http.User.Identity?.Name,
            OperatorIp = http.Connection.RemoteIpAddress?.ToString(),
            Module = module,
            Action = action,
            TargetKey = targetKey,
            BeforeSummary = beforeJson,
            AfterSummary = afterJson,
            Result = result,
            TraceId = http.Items[TraceIdMiddleware.ItemKey] as string
        };
        await _db.Insertable(log).ExecuteCommandAsync();
    }

    public Task WriteAsync(string module, string action, string? targetKey,
        string? beforeJson = null, string? afterJson = null, string result = "SUCCESS")
    {
        var http = _http.HttpContext
                   ?? new DefaultHttpContext();
        return WriteAsync(http, module, action, targetKey, beforeJson, afterJson, result);
    }
}
