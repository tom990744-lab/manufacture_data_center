using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using DataHub.Api.Sync;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class RetryRequest
{
    public List<long> Ids { get; set; } = new();
}

[ApiController]
[Route("api/v1/sync-batches")]
public class SyncBatchesController : BaseApiController
{
    private readonly ISqlSugarClient _db;

    public SyncBatchesController(ISqlSugarClient db) => _db = db;

    [HttpGet]
    [RequirePermission("synclog:view")]
    public async Task<ActionResult> List(string? batchNo, long? taskId, string? status, string? triggerType,
        string? traceId, DateTime? from, DateTime? to, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<JobSyncBatch>();
        if (!string.IsNullOrWhiteSpace(batchNo)) query = query.Where(b => b.BatchNo.Contains(batchNo));
        if (taskId is not null) query = query.Where(b => b.TaskId == taskId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(b => b.Status == status);
        if (!string.IsNullOrWhiteSpace(triggerType)) query = query.Where(b => b.TriggerType == triggerType);
        if (!string.IsNullOrWhiteSpace(traceId)) query = query.Where(b => b.TraceId == traceId);
        if (from is not null) query = query.Where(b => b.StartedAt >= from);
        if (to is not null) query = query.Where(b => b.StartedAt <= to);

        var total = await query.CountAsync();
        var rows = await query.OrderBy(b => b.StartedAt, OrderByType.Desc)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var taskIds = rows.Select(r => r.TaskId).Distinct().ToList();
        var tasks = taskIds.Count == 0 ? new List<JobSyncTask>()
            : await _db.Queryable<JobSyncTask>().Where(t => taskIds.Contains(t.Id)).ToListAsync();
        var connectorIds = tasks.Select(t => t.ConnectorId).Distinct().ToList();
        var connectors = connectorIds.Count == 0 ? new List<CfgConnector>()
            : await _db.Queryable<CfgConnector>().Where(c => connectorIds.Contains(c.Id)).ToListAsync();

        var items = rows.Select(b =>
        {
            var task = tasks.FirstOrDefault(t => t.Id == b.TaskId);
            return new
            {
                batchNo = b.BatchNo,
                taskId = b.TaskId,
                jobCode = task?.JobCode,
                jobName = task?.JobName,
                systemType = connectors.FirstOrDefault(c => c.Id == task?.ConnectorId)?.SystemType,
                triggerType = b.TriggerType,
                status = b.Status,
                okCount = b.OkCount,
                failCount = b.FailCount,
                skipCount = b.SkipCount,
                elapsedMs = b.ElapsedMs,
                watermarkStart = b.WatermarkStart,
                watermarkEnd = b.WatermarkEnd,
                traceId = b.TraceId,
                message = b.Message,
                startedAt = b.StartedAt,
                finishedAt = b.FinishedAt
            };
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpGet("{batchNo}")]
    [RequirePermission("synclog:view")]
    public async Task<ActionResult> Detail(string batchNo)
    {
        var batch = await _db.Queryable<JobSyncBatch>().Where(b => b.BatchNo == batchNo).FirstAsync()
                    ?? throw BizException.NotFound("批次不存在");
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == batch.TaskId).FirstAsync();
        var connector = task is null ? null
            : await _db.Queryable<CfgConnector>().Where(c => c.Id == task.ConnectorId).FirstAsync();
        var errors = await _db.Queryable<JobSyncError>().Where(e => e.BatchNo == batchNo).ToListAsync();
        var odsCount = await _db.Queryable<OdsRawMessage>().Where(o => o.BatchNo == batchNo).CountAsync();

        return Api(new
        {
            batchNo = batch.BatchNo,
            taskId = batch.TaskId,
            jobCode = task?.JobCode,
            jobName = task?.JobName,
            connectorName = connector?.ConnectorName,
            systemType = connector?.SystemType,
            businessObject = task?.BusinessObject,
            triggerType = batch.TriggerType,
            status = batch.Status,
            okCount = batch.OkCount,
            failCount = batch.FailCount,
            skipCount = batch.SkipCount,
            elapsedMs = batch.ElapsedMs,
            watermarkStart = batch.WatermarkStart,
            watermarkEnd = batch.WatermarkEnd,
            requestParams = string.IsNullOrWhiteSpace(batch.RequestParams) ? null : Json.Deserialize<object>(batch.RequestParams),
            message = batch.Message,
            traceId = batch.TraceId,
            startedAt = batch.StartedAt,
            finishedAt = batch.FinishedAt,
            odsCount = odsCount,
            errorGroups = errors.GroupBy(e => e.ErrorCode).Select(g => new
            {
                errorCode = g.Key,
                count = g.Count(),
                sample = g.First().ErrorMessage
            }),
            errors = errors.OrderBy(e => e.Id).Take(200).Select(e => new
            {
                id = e.Id,
                idempotentKey = e.IdempotentKey,
                errorCode = e.ErrorCode,
                errorMessage = e.ErrorMessage,
                rawExcerpt = e.RawExcerpt,
                retried = e.Retried,
                retryCount = e.RetryCount,
                createdAt = e.CreatedAt
            })
        });
    }
}

[ApiController]
[Route("api/v1/sync-errors")]
public class SyncErrorsController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly SyncRunner _runner;
    private readonly AuditService _audit;

    public SyncErrorsController(ISqlSugarClient db, SyncRunner runner, AuditService audit)
    {
        _db = db;
        _runner = runner;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("synclog:view")]
    public async Task<ActionResult> List(string? batchNo, long? taskId, string? errorCode, bool? retried,
        string? keyword, DateTime? from, DateTime? to, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<JobSyncError>();
        if (!string.IsNullOrWhiteSpace(batchNo)) query = query.Where(e => e.BatchNo == batchNo);
        if (taskId is not null) query = query.Where(e => e.TaskId == taskId);
        if (!string.IsNullOrWhiteSpace(errorCode)) query = query.Where(e => e.ErrorCode == errorCode);
        if (retried is not null) query = query.Where(e => e.Retried == retried);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(e => e.IdempotentKey!.Contains(keyword) || e.ErrorMessage.Contains(keyword));
        if (from is not null) query = query.Where(e => e.CreatedAt >= from);
        if (to is not null) query = query.Where(e => e.CreatedAt <= to);

        var total = await query.CountAsync();
        var rows = await query.OrderBy(e => e.Id, OrderByType.Desc)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var codes = await _db.Queryable<JobSyncError>().GroupBy(e => e.ErrorCode)
            .Select(e => new { e.ErrorCode }).ToListAsync();
        return Api(new
        {
            total = total,
            pageIndex = page.PageIndex,
            pageSize = page.PageSize,
            items = rows.Select(e => new
            {
                id = e.Id,
                batchNo = e.BatchNo,
                taskId = e.TaskId,
                sourceSystem = e.SourceSystem,
                idempotentKey = e.IdempotentKey,
                errorCode = e.ErrorCode,
                errorMessage = e.ErrorMessage,
                rawExcerpt = e.RawExcerpt,
                retried = e.Retried,
                retryCount = e.RetryCount,
                lastRetryAt = e.LastRetryAt,
                createdAt = e.CreatedAt
            }),
            errorCodes = codes.Select(c => c.ErrorCode)
        });
    }

    [HttpPost("{id:long}/retry")]
    [RequirePermission("synclog:retry")]
    public async Task<ActionResult> Retry(long id)
    {
        var error = await _db.Queryable<JobSyncError>().Where(e => e.Id == id).FirstAsync()
                    ?? throw BizException.NotFound("异常记录不存在");
        try
        {
            await _runner.RetryErrorAsync(id);
        }
        catch (BizException ex)
        {
            await _audit.WriteAsync(HttpContext, "异常重试", "RETRY", error.IdempotentKey,
                null, Json.Serialize(new { ex.Code, ex.Message }), "FAILED");
            throw;
        }
        await _audit.WriteAsync(HttpContext, "异常重试", "RETRY", error.IdempotentKey, null,
            Json.Serialize(new { success = true }));
        return Api(new { retried = true });
    }

    [HttpPost("batch-retry")]
    [RequirePermission("synclog:retry")]
    public async Task<ActionResult> BatchRetry([FromBody] RetryRequest request)
    {
        if (request.Ids.Count == 0) throw BizException.Invalid("请选择需要重试的异常记录");
        if (request.Ids.Count > 200) throw BizException.Invalid("单次批量重试最多 200 条，请分批执行");

        var results = new List<object>();
        var success = 0;
        foreach (var id in request.Ids.Distinct())
        {
            try
            {
                await _runner.RetryErrorAsync(id);
                success++;
                results.Add(new { id, success = true });
            }
            catch (Exception ex)
            {
                results.Add(new { id, success = false, message = ex.Message });
            }
        }
        await _audit.WriteAsync(HttpContext, "异常重试", "BATCH_RETRY", string.Join(',', request.Ids.Take(20)),
            null, Json.Serialize(new { total = request.Ids.Count, success }));
        return Api(new { total = request.Ids.Count, success, failed = request.Ids.Count - success, results });
    }
}
