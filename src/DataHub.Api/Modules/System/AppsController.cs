using System.Security.Cryptography;
using System.Text;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class AppSaveRequest
{
    public string AppName { get; set; } = "";
    public List<string> PermCodes { get; set; } = new();
    public string OrgScope { get; set; } = "CUSTOM";
    public List<long> OrgIds { get; set; } = new();
    public string Status { get; set; } = "ACTIVE";
    public DateTime? ExpireAt { get; set; }
    public bool ResetSecret { get; set; }
}

public class SubscriptionSaveRequest
{
    public string Topic { get; set; } = "STANDARD_ORDER";
    public string CallbackUrl { get; set; } = "";
    public string BatchGranularity { get; set; } = "BATCH";
    public int RetryMax { get; set; } = 3;
    public bool Enabled { get; set; } = true;
}

[ApiController]
[Route("api/v1/apps")]
public class AppsController : BaseApiController
{
    private static readonly string[] Topics = { "STANDARD_ORDER", "MASTER_DATA", "BATCH_STATUS" };
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;
    private readonly AuditService _audit;

    public AppsController(ISqlSugarClient db, IDataCache cache, AuditService audit)
    {
        _db = db;
        _cache = cache;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("app:view")]
    public async Task<ActionResult> List(string? keyword, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<AppClient>().Where(a => !a.IsDeleted);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(a => a.AppName.Contains(keyword) || a.AppKey.Contains(keyword));
        var total = await query.CountAsync();
        var rows = await query.OrderBy(a => a.Id).ToPageListAsync(page.PageIndex, page.PageSize);
        var appIds = rows.Select(r => r.Id).ToList();
        var subs = appIds.Count == 0 ? new List<AppSubscription>()
            : await _db.Queryable<AppSubscription>().Where(s => appIds.Contains(s.AppId) && !s.IsDeleted).ToListAsync();
        var logs = appIds.Count == 0 ? new List<AppSubscriptionLog>()
            : await _db.Queryable<AppSubscriptionLog>()
                .Where(l => subs.Select(s => s.Id).Contains(l.SubscriptionId))
                .ToListAsync();

        var items = rows.Select(a => new
        {
            id = a.Id,
            appName = a.AppName,
            appKey = a.AppKey,
            credentialsRef = a.CredentialsRef,
            permCodes = Json.ToStringList(a.PermCodes),
            orgScope = a.OrgScope,
            orgIds = Json.ToLongList(a.OrgIds),
            status = a.Status,
            expireAt = a.ExpireAt,
            lastUsedAt = a.LastUsedAt,
            createdAt = a.CreatedAt,
            subscriptionCount = subs.Count(s => s.AppId == a.Id),
            lastPushAt = logs.Where(l => subs.Where(s => s.AppId == a.Id).Select(s => s.Id).Contains(l.SubscriptionId))
                .OrderByDescending(l => l.CreatedAt).FirstOrDefault()?.CreatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpPost]
    [RequirePermission("app:edit")]
    public async Task<ActionResult> Create([FromBody] AppSaveRequest request)
    {
        await ValidateAsync(request);
        var appKey = "ak_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        var secret = "as_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .Replace("+", "").Replace("/", "").TrimEnd('=');

        var entity = new AppClient
        {
            AppName = request.AppName,
            AppKey = appKey,
            SecretHash = PasswordHasher.Hash(secret),
            CredentialsRef = $"ENV:{appKey.ToUpperInvariant().Replace('-', '_')}_SECRET",
            PermCodes = Json.Serialize(request.PermCodes),
            OrgScope = request.OrgScope,
            OrgIds = Json.Serialize(request.OrgIds),
            Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE",
            ExpireAt = request.ExpireAt,
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await _audit.WriteAsync(HttpContext, "应用授权", "CREATE", appKey, null,
            Json.Serialize(new { request.AppName, request.PermCodes, request.OrgScope, request.OrgIds }));
        return Api(new
        {
            id,
            appKey,
            appSecret = secret,
            notice = "应用密钥仅在创建时展示一次，请立即转存到密钥管理系统"
        });
    }

    [HttpPut("{id:long}")]
    [RequirePermission("app:edit")]
    public async Task<ActionResult> Update(long id, [FromBody] AppSaveRequest request)
    {
        var entity = await _db.Queryable<AppClient>().Where(a => a.Id == id && !a.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("应用不存在");
        await ValidateAsync(request);
        var before = Json.Serialize(new
        {
            entity.AppName, entity.PermCodes, entity.OrgScope, entity.OrgIds, entity.Status
        });
        entity.AppName = request.AppName;
        entity.PermCodes = Json.Serialize(request.PermCodes);
        entity.OrgScope = request.OrgScope;
        entity.OrgIds = Json.Serialize(request.OrgIds);
        entity.Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE";
        entity.ExpireAt = request.ExpireAt;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;

        string? newSecret = null;
        if (request.ResetSecret)
        {
            newSecret = "as_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
                .Replace("+", "").Replace("/", "").TrimEnd('=');
            entity.SecretHash = PasswordHasher.Hash(newSecret);
        }
        await _db.Updateable(entity).ExecuteCommandAsync();
        _cache.RemoveByPrefix("appctx:");
        await _audit.WriteAsync(HttpContext, "应用授权", request.ResetSecret ? "RESET_SECRET" : "UPDATE",
            entity.AppKey, before, Json.Serialize(new { request.PermCodes, request.OrgScope, entity.Status }));
        return Api(new { id, appSecret = newSecret, resetSecret = request.ResetSecret });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("app:edit")]
    public async Task<ActionResult> Delete(long id)
    {
        var entity = await _db.Queryable<AppClient>().Where(a => a.Id == id && !a.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("应用不存在");
        entity.IsDeleted = true;
        entity.Status = "DISABLED";
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        _cache.RemoveByPrefix("appctx:");
        await _audit.WriteAsync(HttpContext, "应用授权", "DELETE", entity.AppKey);
        return Api(new { deleted = true });
    }

    [HttpGet("{id:long}/subscriptions")]
    [RequirePermission("app:view")]
    public async Task<ActionResult> Subscriptions(long id)
    {
        var rows = await _db.Queryable<AppSubscription>().Where(s => s.AppId == id && !s.IsDeleted)
            .OrderBy(s => s.Id).ToListAsync();
        return Api(rows.Select(s => new
        {
            id = s.Id,
            topic = s.Topic,
            callbackUrl = s.CallbackUrl,
            batchGranularity = s.BatchGranularity,
            retryPolicy = Json.Deserialize<object>(s.RetryPolicy),
            enabled = s.Enabled,
            updatedAt = s.UpdatedAt
        }));
    }

    [HttpPost("{id:long}/subscriptions")]
    [RequirePermission("app:edit")]
    public async Task<ActionResult> CreateSubscription(long id, [FromBody] SubscriptionSaveRequest request)
    {
        var app = await _db.Queryable<AppClient>().Where(a => a.Id == id && !a.IsDeleted).FirstAsync()
                  ?? throw BizException.NotFound("应用不存在");
        ValidateSubscription(request);
        var entity = new AppSubscription
        {
            AppId = id,
            Topic = request.Topic,
            CallbackUrl = request.CallbackUrl,
            BatchGranularity = request.BatchGranularity,
            RetryPolicy = Json.Serialize(new { max = request.RetryMax, delays = new[] { 1, 5, 15 } }),
            Enabled = request.Enabled,
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var sid = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await _audit.WriteAsync(HttpContext, "应用授权", "SUBSCRIBE", app.AppKey, null, Json.Serialize(request));
        return Api(new { id = sid });
    }

    [HttpPut("subscriptions/{sid:long}")]
    [RequirePermission("app:edit")]
    public async Task<ActionResult> UpdateSubscription(long sid, [FromBody] SubscriptionSaveRequest request)
    {
        var entity = await _db.Queryable<AppSubscription>().Where(s => s.Id == sid && !s.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("订阅不存在");
        ValidateSubscription(request);
        entity.Topic = request.Topic;
        entity.CallbackUrl = request.CallbackUrl;
        entity.BatchGranularity = request.BatchGranularity;
        entity.RetryPolicy = Json.Serialize(new { max = request.RetryMax, delays = new[] { 1, 5, 15 } });
        entity.Enabled = request.Enabled;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "应用授权", "UPDATE_SUBSCRIPTION", sid.ToString(), null, Json.Serialize(request));
        return Api(new { id = sid });
    }

    [HttpDelete("subscriptions/{sid:long}")]
    [RequirePermission("app:edit")]
    public async Task<ActionResult> DeleteSubscription(long sid)
    {
        var entity = await _db.Queryable<AppSubscription>().Where(s => s.Id == sid && !s.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("订阅不存在");
        entity.IsDeleted = true;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "应用授权", "DELETE_SUBSCRIPTION", sid.ToString());
        return Api(new { deleted = true });
    }

    [HttpGet("{id:long}/logs")]
    [RequirePermission("app:view")]
    public async Task<ActionResult> Logs(long id, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var subIds = await _db.Queryable<AppSubscription>().Where(s => s.AppId == id)
            .Select(s => s.Id).ToListAsync();
        if (subIds.Count == 0)
            return Api(PagedResult<object>.Of(new List<object>(), 0, page));

        var query = _db.Queryable<AppSubscriptionLog>().Where(l => subIds.Contains(l.SubscriptionId));
        var total = await query.CountAsync();
        var rows = await query.OrderBy(l => l.CreatedAt, OrderByType.Desc)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var items = rows.Select(l => new
        {
            id = l.Id,
            subscriptionId = l.SubscriptionId,
            batchNo = l.BatchNo,
            eventType = l.EventType,
            httpStatus = l.HttpStatus,
            responseExcerpt = l.ResponseExcerpt,
            attempt = l.Attempt,
            status = l.Status,
            createdAt = l.CreatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    private async Task ValidateAsync(AppSaveRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.AppName))
            throw BizException.Invalid("应用名称不能为空");
        if (request.PermCodes.Count == 0)
            throw BizException.Invalid("至少授予 1 个权限码");
        var validCodes = await _db.Queryable<SysPermission>()
            .Where(p => request.PermCodes.Contains(p.PermCode) && !p.IsDeleted)
            .Select(p => p.PermCode).ToListAsync();
        var invalid = request.PermCodes.Except(validCodes).ToList();
        if (invalid.Count > 0)
            throw BizException.Invalid($"存在无效权限码：{string.Join(',', invalid)}");
        if (request.OrgScope is not ("ALL" or "CUSTOM"))
            throw BizException.Invalid("应用组织范围仅支持 ALL / CUSTOM");
        if (request.OrgScope == "CUSTOM")
        {
            if (request.OrgIds.Count == 0) throw BizException.Invalid("自定义组织范围至少选择 1 个组织");
            var orgCount = await _db.Queryable<SysOrg>()
                .Where(o => request.OrgIds.Contains(o.Id) && !o.IsDeleted).CountAsync();
            if (orgCount != request.OrgIds.Distinct().Count())
                throw BizException.Invalid("存在无效组织");
        }
        if (request.ExpireAt is not null && request.ExpireAt < DateTime.UtcNow)
            throw BizException.Invalid("密钥过期时间必须晚于当前时间");
    }

    private static void ValidateSubscription(SubscriptionSaveRequest request)
    {
        if (!Topics.Contains(request.Topic))
            throw BizException.Invalid("订阅主题非法");
        if (!Uri.TryCreate(request.CallbackUrl, UriKind.Absolute, out var uri))
            throw BizException.Invalid("回调地址必须是完整的 URL");
        if (uri.Scheme != "https" && uri.Host is not ("localhost" or "127.0.0.1"))
            throw BizException.Invalid("回调地址必须为 HTTPS（本地联调 localhost 除外）");
        if (request.BatchGranularity is not ("BATCH" or "RECORD"))
            throw BizException.Invalid("推送粒度仅支持 BATCH / RECORD");
        if (request.RetryMax is < 0 or > 5) throw BizException.Invalid("重试次数需在 0-5 之间");
    }
}
