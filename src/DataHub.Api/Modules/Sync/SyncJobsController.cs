using System.Text.Json.Nodes;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using DataHub.Api.Sync;
using Microsoft.AspNetCore.Mvc;
using Quartz;
using SqlSugar;

namespace DataHub.Api.Modules;

public class SyncJobSaveRequest
{
    public string JobCode { get; set; } = "";
    public string JobName { get; set; } = "";
    public long ConnectorId { get; set; }
    public string BusinessObject { get; set; } = "";
    public string SyncMode { get; set; } = "INCREMENTAL";
    public string CronExpr { get; set; } = "";
    public int OverlapMinutes { get; set; } = 5;
    public int PageSize { get; set; } = 500;
    public int MaxPages { get; set; } = 100;
    public int RetryCount { get; set; } = 3;
    public bool Enabled { get; set; } = true;
}

public class SyncRunRequest
{
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public bool IgnoreWatermark { get; set; }
    public int? MaxPages { get; set; }
}

public class WatermarkUpdateRequest
{
    public DateTime WatermarkValue { get; set; }
    public string Reason { get; set; } = "";
}

[ApiController]
[Route("api/v1/sync-jobs")]
public class SyncJobsController : BaseApiController
{
    private static readonly string[] BusinessObjects =
    {
        "MATERIAL", "PARTNER", "ORG", "EMPLOYEE", "SALES_ORDER", "PURCHASE_ORDER",
        "STOCK_BILL", "FINANCE_BILL", "RECONCILE"
    };

    private readonly ISqlSugarClient _db;
    private readonly SyncRunner _runner;
    private readonly SyncScheduler _scheduler;
    private readonly IDataCache _cache;
    private readonly AuditService _audit;

    public SyncJobsController(ISqlSugarClient db, SyncRunner runner, SyncScheduler scheduler,
        IDataCache cache, AuditService audit)
    {
        _db = db;
        _runner = runner;
        _scheduler = scheduler;
        _cache = cache;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("syncjob:view")]
    public async Task<ActionResult> List(string? keyword, long? connectorId, bool? enabled,
        int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize ?? 200);
        var query = _db.Queryable<JobSyncTask>().Where(t => !t.IsDeleted);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(t => t.JobCode.Contains(keyword) || t.JobName.Contains(keyword));
        if (connectorId is not null) query = query.Where(t => t.ConnectorId == connectorId);
        if (enabled is not null) query = query.Where(t => t.Enabled == enabled);

        var total = await query.CountAsync();
        var rows = await query.OrderBy(t => t.Id).ToPageListAsync(page.PageIndex, page.PageSize);
        var connectorIds = rows.Select(r => r.ConnectorId).Distinct().ToList();
        var connectors = await _db.Queryable<CfgConnector>().Where(c => connectorIds.Contains(c.Id)).ToListAsync();
        var taskIds = rows.Select(r => r.Id).ToList();
        var watermarks = taskIds.Count == 0 ? new List<JobWatermark>()
            : await _db.Queryable<JobWatermark>().Where(w => taskIds.Contains(w.TaskId)).ToListAsync();
        var batches = taskIds.Count == 0 ? new List<JobSyncBatch>()
            : await _db.Queryable<JobSyncBatch>().Where(b => taskIds.Contains(b.TaskId)).ToListAsync();

        var items = rows.Select(t =>
        {
            var last = batches.Where(b => b.TaskId == t.Id).OrderByDescending(b => b.StartedAt).FirstOrDefault();
            return new
            {
                id = t.Id,
                jobCode = t.JobCode,
                jobName = t.JobName,
                connectorId = t.ConnectorId,
                connectorName = connectors.FirstOrDefault(c => c.Id == t.ConnectorId)?.ConnectorName,
                systemType = connectors.FirstOrDefault(c => c.Id == t.ConnectorId)?.SystemType,
                businessObject = t.BusinessObject,
                syncMode = t.SyncMode,
                cronExpr = t.CronExpr,
                overlapMinutes = t.OverlapMinutes,
                pageSize = t.PageSize,
                maxPages = t.MaxPages,
                mappingVersion = t.MappingVersion,
                retryCount = t.RetryCount,
                enabled = t.Enabled,
                watermark = watermarks.FirstOrDefault(w => w.TaskId == t.Id)?.WatermarkValue,
                lastBatchNo = last?.BatchNo,
                lastBatchStatus = last?.Status,
                lastBatchAt = last?.StartedAt,
                updatedAt = t.UpdatedAt
            };
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpGet("{id:long}")]
    [RequirePermission("syncjob:view")]
    public async Task<ActionResult> Detail(long id)
    {
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("同步任务不存在");
        var watermark = await _db.Queryable<JobWatermark>().Where(w => w.TaskId == id).FirstAsync();
        var history = await _db.Queryable<JobWatermarkLog>().Where(l => l.TaskId == id)
            .OrderBy(l => l.CreatedAt, OrderByType.Desc).Take(10).ToListAsync();
        return Api(new
        {
            task = new
            {
                id = task.Id,
                jobCode = task.JobCode,
                jobName = task.JobName,
                connectorId = task.ConnectorId,
                businessObject = task.BusinessObject,
                syncMode = task.SyncMode,
                cronExpr = task.CronExpr,
                overlapMinutes = task.OverlapMinutes,
                pageSize = task.PageSize,
                maxPages = task.MaxPages,
                idempotentKeys = Json.ToStringList(task.IdempotentKeys),
                mappingVersion = task.MappingVersion,
                retryCount = task.RetryCount,
                enabled = task.Enabled
            },
            watermark = watermark?.WatermarkValue,
            watermarkHistory = history.Select(h => new
            {
                oldValue = h.OldValue,
                newValue = h.NewValue,
                batchNo = h.BatchNo,
                reason = h.Reason,
                createdAt = h.CreatedAt
            })
        });
    }

    [HttpPost]
    [RequirePermission("syncjob:edit")]
    public async Task<ActionResult> Create([FromBody] SyncJobSaveRequest request)
    {
        await ValidateAsync(request, null);
        var entity = new JobSyncTask
        {
            JobCode = request.JobCode,
            JobName = request.JobName,
            ConnectorId = request.ConnectorId,
            BusinessObject = request.BusinessObject,
            SyncMode = request.SyncMode,
            CronExpr = request.CronExpr,
            OverlapMinutes = request.OverlapMinutes,
            PageSize = request.PageSize,
            MaxPages = request.MaxPages,
            IdempotentKeys = "[\"source_system\",\"source_bill_no\",\"line_no\"]",
            RetryCount = request.RetryCount,
            Enabled = request.Enabled,
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await _scheduler.RefreshAsync();
        await _audit.WriteAsync(HttpContext, "同步任务", "CREATE", request.JobCode, null, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpPut("{id:long}")]
    [RequirePermission("syncjob:edit")]
    public async Task<ActionResult> Update(long id, [FromBody] SyncJobSaveRequest request)
    {
        var entity = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("同步任务不存在");
        await ValidateAsync(request, id);
        var before = Json.Serialize(new
        {
            entity.JobName, entity.CronExpr, entity.BusinessObject, entity.ConnectorId, entity.Enabled
        });
        entity.JobName = request.JobName;
        entity.ConnectorId = request.ConnectorId;
        entity.BusinessObject = request.BusinessObject;
        entity.SyncMode = request.SyncMode;
        entity.CronExpr = request.CronExpr;
        entity.OverlapMinutes = request.OverlapMinutes;
        entity.PageSize = request.PageSize;
        entity.MaxPages = request.MaxPages;
        entity.RetryCount = request.RetryCount;
        entity.Enabled = request.Enabled;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _scheduler.RefreshAsync();
        await _audit.WriteAsync(HttpContext, "同步任务", "UPDATE", entity.JobCode, before, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("syncjob:edit")]
    public async Task<ActionResult> Delete(long id)
    {
        var entity = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("同步任务不存在");
        var running = await _db.Queryable<JobSyncBatch>()
            .Where(b => b.TaskId == id && b.Status == "RUNNING").AnyAsync();
        if (running) throw BizException.Invalid("任务存在运行中批次，请先终止后再删除");

        entity.IsDeleted = true;
        entity.Enabled = false;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _scheduler.RefreshAsync();
        await _audit.WriteAsync(HttpContext, "同步任务", "DELETE", entity.JobCode);
        return Api(new { deleted = true });
    }

    [HttpPut("{id:long}/status")]
    [RequirePermission("syncjob:edit")]
    public async Task<ActionResult> Toggle(long id, [FromBody] Dictionary<string, bool> body)
    {
        var entity = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("同步任务不存在");
        entity.Enabled = body.TryGetValue("enabled", out var enabled) && enabled;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _scheduler.RefreshAsync();
        await _audit.WriteAsync(HttpContext, "同步任务", entity.Enabled ? "ENABLE" : "DISABLE", entity.JobCode);
        return Api(new { enabled = entity.Enabled });
    }

    [HttpPost("{id:long}/run")]
    [RequirePermission("syncjob:run")]
    public async Task<ActionResult> Run(long id, [FromBody] SyncRunRequest? request)
    {
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("同步任务不存在");
        var options = new RunOptions
        {
            StartTime = request?.StartTime,
            EndTime = request?.EndTime,
            IgnoreWatermark = request?.IgnoreWatermark ?? false,
            MaxPages = request?.MaxPages
        };
        var result = await _runner.StartAsync(id, "MANUAL", options, TraceId);
        await _audit.WriteAsync(HttpContext, "同步任务", "RUN", task.JobCode, null,
            Json.Serialize(new { result.BatchNo, result.Status, request }));
        return Api(result);
    }

    [HttpPost("{id:long}/stop")]
    [RequirePermission("syncjob:run")]
    public async Task<ActionResult> Stop(long id)
    {
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("同步任务不存在");
        await _runner.StopAsync(id);
        await _audit.WriteAsync(HttpContext, "同步任务", "STOP", task.JobCode);
        return Api(new { stopped = true });
    }

    [HttpGet("{id:long}/watermark")]
    [RequirePermission("syncjob:view")]
    public async Task<ActionResult> Watermark(long id)
    {
        var row = await _db.Queryable<JobWatermark>().Where(w => w.TaskId == id).FirstAsync();
        var history = await _db.Queryable<JobWatermarkLog>().Where(l => l.TaskId == id)
            .OrderBy(l => l.CreatedAt, OrderByType.Desc).Take(10).ToListAsync();
        return Api(new
        {
            watermarkValue = row?.WatermarkValue,
            updatedAt = row?.UpdatedAt,
            history = history.Select(h => new
            {
                oldValue = h.OldValue,
                newValue = h.NewValue,
                batchNo = h.BatchNo,
                reason = h.Reason,
                createdAt = h.CreatedAt
            })
        });
    }

    [HttpPut("{id:long}/watermark")]
    [RequirePermission("syncjob:edit")]
    public async Task<ActionResult> UpdateWatermark(long id, [FromBody] WatermarkUpdateRequest request)
    {
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == id && !t.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("同步任务不存在");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw BizException.Invalid("人工修正水位线必须填写原因，写入审计日志");
        if (request.WatermarkValue > DateTime.UtcNow.AddHours(1))
            throw BizException.Invalid("水位线不能晚于当前时间");

        var row = await _db.Queryable<JobWatermark>().Where(w => w.TaskId == id).FirstAsync();
        var isNew = row is null;
        var oldValue = row?.WatermarkValue;
        row ??= new JobWatermark { TaskId = id };
        row.WatermarkValue = SyncRunner.EnsureUtc(request.WatermarkValue);
        row.UpdatedAt = DateTime.UtcNow;
        if (isNew) await _db.Insertable(row).ExecuteCommandAsync();
        else await _db.Updateable(row).ExecuteCommandAsync();

        await _db.Insertable(new JobWatermarkLog
        {
            TaskId = id,
            OldValue = oldValue,
            NewValue = row.WatermarkValue,
            Reason = request.Reason,
            OperatorId = Ctx.UserId,
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();
        _cache.Remove($"watermark:{id}");
        await _audit.WriteAsync(HttpContext, "水位线", "MANUAL_UPDATE", task.JobCode,
            Json.Serialize(new { oldValue }), Json.Serialize(new { request.WatermarkValue, request.Reason }));
        return Api(new { watermarkValue = row.WatermarkValue });
    }

    private async Task ValidateAsync(SyncJobSaveRequest request, long? id)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(request.JobCode ?? "", "^[a-z][a-z0-9_]{2,63}$"))
            throw BizException.Invalid("任务编码需为小写字母开头的小写下划线格式");
        if (string.IsNullOrWhiteSpace(request.JobName)) throw BizException.Invalid("任务名称不能为空");
        if (!BusinessObjects.Contains(request.BusinessObject))
            throw BizException.Invalid("业务对象非法");
        if (!CronExpression.IsValidExpression(request.CronExpr))
            throw BizException.Invalid("cron 表达式非法（Quartz 6 段式，例如 0 0/5 * * * ?）");
        if (request.OverlapMinutes is < 0 or > 1440) throw BizException.Invalid("重叠窗口需在 0-1440 分钟之间");
        if (request.PageSize is < 1 or > 2000) throw BizException.Invalid("分页大小需在 1-2000 之间");
        if (request.MaxPages is < 1 or > 1000) throw BizException.Invalid("最大页数需在 1-1000 之间");
        if (request.RetryCount is < 0 or > 10) throw BizException.Invalid("重试次数需在 0-10 之间");

        var connector = await _db.Queryable<CfgConnector>()
            .Where(c => c.Id == request.ConnectorId && !c.IsDeleted).FirstAsync()
            ?? throw BizException.Invalid("数据源不存在");
        if (request.BusinessObject != "RECONCILE" && connector.SystemType is not ("KINGDEE_CLOUD" or "U9_CLOUD"))
            throw BizException.Invalid("数据源类型非法");

        var duplicate = await _db.Queryable<JobSyncTask>()
            .Where(t => t.JobCode == request.JobCode && t.Id != (id ?? 0) && !t.IsDeleted).AnyAsync();
        if (duplicate) throw new BizException(ErrorCodes.DataDuplicate, "任务编码已存在", 409);
    }
}
