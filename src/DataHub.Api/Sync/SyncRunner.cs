using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.DataSource;
using DataHub.Api.Domain;
using SqlSugar;

namespace DataHub.Api.Sync;

public class RunOptions
{
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public bool IgnoreWatermark { get; set; }
    public int? MaxPages { get; set; }
}

public class StartBatchResult
{
    public string BatchNo { get; set; } = "";
    public string Status { get; set; } = "RUNNING";
    public string TriggerType { get; set; } = "MANUAL";
}

/// <summary>抽取执行管线：水位线 + 重叠窗口 + 幂等 UPSERT + 批次/异常日志。</summary>
public class SyncRunner
{
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;
    private readonly ConnectorFactory _connectors;
    private readonly MappingEngine _engine;
    private readonly SubscriptionDispatcher _dispatcher;
    private readonly ReconcileService _reconcile;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<SyncRunner> _logger;

    public SyncRunner(ISqlSugarClient db, IDataCache cache, ConnectorFactory connectors,
        MappingEngine engine, SubscriptionDispatcher dispatcher, ReconcileService reconcile,
        IServiceScopeFactory scopes, ILogger<SyncRunner> logger)
    {
        _db = db;
        _cache = cache;
        _connectors = connectors;
        _engine = engine;
        _dispatcher = dispatcher;
        _reconcile = reconcile;
        _scopes = scopes;
        _logger = logger;
    }

    public async Task<StartBatchResult> StartAsync(long taskId, string triggerType, RunOptions? options,
        string? traceId = null)
    {
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == taskId && !t.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound($"同步任务不存在：{taskId}");
        var connector = await _db.Queryable<CfgConnector>().Where(c => c.Id == task.ConnectorId && !c.IsDeleted).FirstAsync()
                        ?? throw BizException.NotFound("数据源不存在或已删除");
        if (!task.Enabled && triggerType == "CRON")
            throw new BizException(ErrorCodes.DataValidation, "任务已停用，不参与调度");

        var lockKey = $"lock:syncjob:{task.JobCode}";
        if (!_cache.TryLock(lockKey, TimeSpan.FromMinutes(30)))
            throw new BizException(ErrorCodes.SyncLocked, "任务已被其他实例获取执行锁，请等待当前批次完成", 409);

        var batchNo = await NextBatchNoAsync();        var (start, end) = ResolveWindow(task, options);
        var batch = new JobSyncBatch
        {
            BatchNo = batchNo,
            TaskId = task.Id,
            ConnectorId = connector.Id,
            TriggerType = triggerType,
            Status = "RUNNING",
            WatermarkStart = start,
            WatermarkEnd = end,
            RequestParams = Json.Serialize(new
            {
                startTime = options?.StartTime,
                endTime = options?.EndTime,
                ignoreWatermark = options?.IgnoreWatermark ?? false,
                pageSize = task.PageSize,
                maxPages = options?.MaxPages ?? task.MaxPages
            }),
            TraceId = traceId ?? Guid.NewGuid().ToString("N")[..20],
            StartedAt = DateTime.UtcNow
        };
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _db.Insertable(batch).ExecuteCommandAsync();
                break;
            }
            catch (Exception ex) when (attempt < 5 && ex.ToString().Contains("uk_job_sync_batch_no"))
            {
                // 并发批次号冲突：重新取号后重试
                batchNo = await NextBatchNoAsync();
                batch.BatchNo = batchNo;
            }
        }

        _ = Task.Run(() => ExecuteInScopeAsync(batchNo, task.Id, triggerType, options));
        return new StartBatchResult { BatchNo = batchNo, Status = "RUNNING", TriggerType = triggerType };
    }

    private async Task ExecuteInScopeAsync(string batchNo, long taskId, string triggerType, RunOptions? options)
    {
        using var scope = _scopes.CreateScope();
        var runner = scope.ServiceProvider.GetRequiredService<SyncRunner>();
        try
        {
            await runner.ExecuteAsync(batchNo, taskId);
        }
        catch (Exception ex)
        {
            runner._logger.LogError(ex, "同步批次执行异常 {BatchNo}", batchNo);
            var batch = await runner._db.Queryable<JobSyncBatch>().Where(b => b.BatchNo == batchNo).FirstAsync();
            if (batch is not null)
            {
                NormalizeBatchTimes(batch);
                batch.Status = "FAILED";
                batch.Message = Mask.Excerpt(ex.Message, 300);
                batch.FinishedAt = DateTime.UtcNow;
                batch.ElapsedMs = (int)Math.Max(0, (DateTime.UtcNow - batch.StartedAt).TotalMilliseconds);
                await runner._db.Updateable(batch).ExecuteCommandAsync();
            }
            var task = await runner._db.Queryable<JobSyncTask>().Where(t => t.Id == taskId).FirstAsync();
            if (task is not null) runner._cache.ReleaseLock($"lock:syncjob:{task.JobCode}");
        }
    }

    public async Task ExecuteAsync(string batchNo, long taskId)
    {
        var batch = await _db.Queryable<JobSyncBatch>().Where(b => b.BatchNo == batchNo).FirstAsync()
                    ?? throw BizException.NotFound($"批次不存在：{batchNo}");
        NormalizeBatchTimes(batch);
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == taskId).FirstAsync()
                   ?? throw BizException.NotFound($"同步任务不存在：{taskId}");
        var connectorCfg = await _db.Queryable<CfgConnector>().Where(c => c.Id == task.ConnectorId).FirstAsync()
                           ?? throw BizException.NotFound("数据源不存在");

        var okCount = 0;
        var failCount = 0;
        var skipCount = 0;
        var changedKeys = new List<string>();
        DateTime? maxModified = null;
        var stopKey = $"stop:batch:{batchNo}";

        try
        {
            if (task.BusinessObject == "RECONCILE")
            {
                var rows = await _reconcile.ComputeAsync();
                okCount = rows;
                batch.Status = "SUCCESS";
                batch.Message = $"业财对账预计算完成，生成 {rows} 条汇总";
            }
            else
            {
                var connector = _connectors.Create(connectorCfg.SystemType);
                var secret = SecretResolver.Resolve(connectorCfg.CredentialsRef, _logger);
                var token = await _connectors.GetTokenAsync(connector, connectorCfg, secret, CancellationToken.None);
                var tokenHolder = new TokenHolder { Value = token };
                var mappings = _engine.LoadMappings(connectorCfg.SystemType, task.BusinessObject, task.MappingVersion);
                var pageSize = Math.Min(task.PageSize, connectorCfg.PageSize);
                var maxPages = Math.Max(1, task.MaxPages);
                var start = batch.WatermarkStart ?? DateTime.UtcNow.AddDays(-7);
                var end = batch.WatermarkEnd ?? DateTime.UtcNow;
                var totalRecords = 0;

                for (var page = 1; page <= maxPages; page++)
                {
                    if (_cache.Get<bool>(stopKey))
                    {
                        batch.Status = "STOPPED";
                        batch.Message = $"人工终止：已处理 {page - 1} 页，保留已入库数据，水位线不推进";
                        break;
                    }

                    var pageResult = await FetchWithRetryAsync(connector, connectorCfg, tokenHolder, task, mappings, start, end, page, pageSize);
                    foreach (var raw in pageResult.Records)
                    {
                        totalRecords++;
                        if (raw.ModifiedAt is not null && (maxModified is null || raw.ModifiedAt > maxModified))
                            maxModified = raw.ModifiedAt;

                        var ods = new OdsRawMessage
                        {
                            BatchNo = batchNo,
                            SourceSystem = connectorCfg.SystemType,
                            BusinessObject = task.BusinessObject,
                            Payload = raw.Fields.ToJsonString(),
                            PayloadHash = Sha256(raw.Fields.ToJsonString()),
                            ReceivedAt = DateTime.UtcNow
                        };
                        var odsId = await _db.Insertable(ods).ExecuteReturnBigIdentityAsync();

                        try
                        {
                            var normalized = _engine.Normalize(connectorCfg.SystemType, task.BusinessObject, raw.Fields, task.MappingVersion);
                            ods.IdempotentKey = normalized.IdempotentKey;
                            await _db.Updateable<OdsRawMessage>()
                                .SetColumns(o => o.IdempotentKey == normalized.IdempotentKey)
                                .Where(o => o.Id == odsId).ExecuteCommandAsync();

                            var itemErrors = await PersistAsync(normalized, connectorCfg.SystemType, batchNo);
                            okCount++;
                            if (!string.IsNullOrEmpty(normalized.IdempotentKey)) changedKeys.Add(normalized.IdempotentKey);
                            foreach (var itemError in itemErrors)
                            {
                                await WriteErrorAsync(batchNo, task, connectorCfg.SystemType,
                                    $"{normalized.IdempotentKey}|{itemError.Line}", itemError.Code, itemError.Message, raw.RawJson);
                                failCount++;
                            }
                        }
                        catch (MappingException ex)
                        {
                            failCount++;
                            var fallbackKey = BuildFallbackKey(connectorCfg.SystemType, task.BusinessObject, raw.Fields);
                            ods.IdempotentKey = fallbackKey;
                            await _db.Updateable<OdsRawMessage>()
                                .SetColumns(o => o.IdempotentKey == fallbackKey)
                                .Where(o => o.Id == odsId).ExecuteCommandAsync();
                            await WriteErrorAsync(batchNo, task, connectorCfg.SystemType, fallbackKey,
                                ex.Code, ex.Message, raw.RawJson);
                            _logger.LogWarning("单条数据处理失败 {BatchNo} {Key} {Code}: {Message}",
                                batchNo, fallbackKey, ex.Code, ex.Message);
                        }
                    }

                    if (!pageResult.HasMore || pageResult.ReturnedCount == 0) break;
                }

                if (batch.Status != "STOPPED")
                    batch.Status = failCount == 0 ? "SUCCESS" : okCount > 0 ? "PARTIAL" : "FAILED";
                if (batch.Status == "SUCCESS" || batch.Status == "PARTIAL")
                {
                    batch.Message = $"拉取 {totalRecords} 条，成功 {okCount} 条，失败 {failCount} 条";
                    await AdvanceWatermarkAsync(task.Id, batchNo, maxModified, totalRecords);
                }
            }
        }
        catch (BizException ex)
        {
            batch.Status = "FAILED";
            batch.Message = Mask.Excerpt($"{ex.Code}: {ex.Message}", 300);
            await WriteErrorAsync(batchNo, task, connectorCfg.SystemType, "-", ex.Code, ex.Message, "");
            _logger.LogError("批次失败 {BatchNo} {Code}: {Message}", batchNo, ex.Code, ex.Message);
        }
        finally
        {
            batch.OkCount = okCount;
            batch.FailCount = failCount;
            batch.SkipCount = skipCount;
            batch.FinishedAt = DateTime.UtcNow;
            batch.ElapsedMs = (int)Math.Max(0, (batch.FinishedAt.Value - batch.StartedAt).TotalMilliseconds);
            await _db.Updateable(batch).ExecuteCommandAsync();
            _cache.ReleaseLock($"lock:syncjob:{task.JobCode}");
            _cache.Remove(stopKey);

            _logger.LogInformation("Sync batch completed {BatchNo} {JobCode} ok={Ok} fail={Fail} status={Status} elapsed={Elapsed}ms",
                batchNo, task.JobCode, okCount, failCount, batch.Status, batch.ElapsedMs);
        }

        if ((batch.Status == "SUCCESS" || batch.Status == "PARTIAL") && okCount > 0)
            await _dispatcher.DispatchAsync(batchNo, changedKeys);
    }

    private sealed class TokenHolder
    {
        public string Value { get; set; } = "";
    }

    private async Task<FetchPageResult> FetchWithRetryAsync(IErpConnector connector, CfgConnector cfg,
        TokenHolder token, JobSyncTask task, List<CfgFieldMapping> mappings,
        DateTime start, DateTime end, int page, int pageSize)
    {
        var delays = new[] { 1, 5, 15 };
        var attempt = 0;
        while (true)
        {
            try
            {
                return await connector.FetchPageAsync(cfg, token.Value, task.BusinessObject, mappings, start, end, page, pageSize);
            }
            catch (BizException ex) when (ex.Code is ErrorCodes.AuthTokenExpired)
            {
                _logger.LogWarning("令牌过期，重新鉴权重试 {JobCode}", task.JobCode);
                _connectors.ClearToken(cfg.Id);
                token.Value = await _connectors.GetTokenAsync(connector, cfg, SecretResolver.Resolve(cfg.CredentialsRef, _logger), CancellationToken.None);
            }
            catch (BizException ex) when (ex.Code == ErrorCodes.ConnRateLimited && attempt < delays.Length)
            {
                var delay = delays[attempt++];
                _logger.LogWarning("ERP 限流，{Delay} 秒后重试（第 {Attempt} 次）", delay, attempt);
                await Task.Delay(TimeSpan.FromSeconds(delay));
            }
        }
    }

    private (DateTime Start, DateTime End) ResolveWindow(JobSyncTask task, RunOptions? options)
    {
        var end = EnsureUtc(options?.EndTime ?? DateTime.UtcNow);
        DateTime start;
        if (options?.StartTime is not null)
            start = EnsureUtc(options.StartTime.Value);
        else
        {
            var watermark = _db.Queryable<JobWatermark>().Where(w => w.TaskId == task.Id).First()?.WatermarkValue;
            start = EnsureUtc(watermark ?? end.AddDays(-7));
        }
        if (options?.IgnoreWatermark != true)
            start = start.AddMinutes(-task.OverlapMinutes);
        if (start >= end) start = end.AddDays(-1);
        return (start, end);
    }

    private async Task<string> NextBatchNoAsync()
    {
        var prefix = "B" + DateTime.UtcNow.ToString("yyyyMMdd");
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var used = await _db.Queryable<JobSyncBatch>()
                .Where(b => b.BatchNo.StartsWith(prefix))
                .CountAsync();
            var candidate = $"{prefix}{used + 1 + attempt:D3}";
            var exists = await _db.Queryable<JobSyncBatch>().Where(b => b.BatchNo == candidate).AnyAsync();
            if (!exists) return candidate;
        }
        return prefix + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }

    private async Task AdvanceWatermarkAsync(long taskId, string batchNo, DateTime? maxModified, int total)
    {
        if (maxModified is null || total == 0) return;
        var row = await _db.Queryable<JobWatermark>().Where(w => w.TaskId == taskId).FirstAsync();
        var newValue = EnsureUtc(maxModified.Value);
        if (row is null)
        {
            await _db.Insertable(new JobWatermark
            {
                TaskId = taskId,
                WatermarkValue = newValue,
                UpdatedAt = DateTime.UtcNow
            }).ExecuteCommandAsync();
        }
        else
        {
            if (row.WatermarkValue is not null && row.WatermarkValue >= newValue) return;
            var old = row.WatermarkValue;
            row.WatermarkValue = newValue;
            row.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(row).ExecuteCommandAsync();
            await _db.Insertable(new JobWatermarkLog
            {
                TaskId = taskId,
                OldValue = old,
                NewValue = newValue,
                BatchNo = batchNo,
                Reason = "批次成功推进",
                CreatedAt = DateTime.UtcNow
            }).ExecuteCommandAsync();
        }
    }

    private async Task WriteErrorAsync(string batchNo, JobSyncTask task, string sourceSystem,
        string key, string code, string message, string rawJson)
    {
        await _db.Insertable(new JobSyncError
        {
            BatchNo = batchNo,
            TaskId = task.Id,
            SourceSystem = sourceSystem,
            IdempotentKey = key,
            ErrorCode = code,
            ErrorMessage = Mask.Excerpt(message, 500) ?? "",
            RawExcerpt = Mask.Excerpt(rawJson, 500),
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();
    }

    // -----------------------------------------------------------------
    // 标准模型落库（幂等 UPSERT）
    // -----------------------------------------------------------------
    private async Task<List<(int Line, string Code, string Message)>> PersistAsync(
        NormalizedRecord record, string sourceSystem, string batchNo)
    {
        switch (record.BusinessObject)
        {
            case "MATERIAL":
                await UpsertMaterialAsync(record);
                return new();
            case "PARTNER":
                await UpsertPartnerAsync(record);
                return new();
            case "ORG":
                await UpsertOrgAsync(record);
                return new();
            case "EMPLOYEE":
                await UpsertEmployeeAsync(record);
                return new();
            default:
                return await UpsertStandardOrderAsync(record, sourceSystem, batchNo);
        }
    }

    private async Task UpsertMaterialAsync(NormalizedRecord record)
    {
        var stdCode = Str(record.Main, "std_code")!;
        var orgId = Long(record.Main, "org_id")!.Value;
        var entity = await _db.Queryable<MdmMaterial>()
            .Where(m => m.StdCode == stdCode && m.OrgId == orgId).FirstAsync();
        var isNew = entity is null;
        entity ??= new MdmMaterial { StdCode = stdCode, OrgId = orgId };
        entity.MaterialName = Str(record.Main, "material_name") ?? entity.MaterialName;
        entity.Spec = Str(record.Main, "spec") ?? entity.Spec;
        entity.UnitStdCode = Str(record.Main, "unit_std_code") ?? entity.UnitStdCode;
        entity.MaterialGroup = Str(record.Main, "material_group") ?? entity.MaterialGroup;
        entity.TaxRate = Dec(record.Main, "tax_rate") ?? entity.TaxRate;
        entity.Status = Str(record.Main, "status") ?? "ACTIVE";
        entity.SourceUpdatedAt = record.SourceUpdatedAt;
        entity.UpdatedAt = DateTime.UtcNow;
        if (isNew) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    private async Task UpsertPartnerAsync(NormalizedRecord record)
    {
        var objectType = Str(record.Main, "object_type") ?? "CUSTOMER";
        var stdCode = Str(record.Main, "std_code")!;
        var entity = await _db.Queryable<MdmPartner>()
            .Where(p => p.ObjectType == objectType && p.StdCode == stdCode).FirstAsync();
        var isNew = entity is null;
        entity ??= new MdmPartner { ObjectType = objectType, StdCode = stdCode };
        entity.PartnerName = Str(record.Main, "partner_name") ?? entity.PartnerName;
        entity.CreditCode = Str(record.Main, "credit_code") ?? entity.CreditCode;
        entity.KingdeeCode = Str(record.Main, "kingdee_code") ?? entity.KingdeeCode;
        entity.U9Code = Str(record.Main, "u9_code") ?? entity.U9Code;
        entity.Status = Str(record.Main, "status") ?? "ACTIVE";
        entity.UpdatedAt = DateTime.UtcNow;
        if (isNew) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();

        var mapping = await _db.Queryable<MdmPartnerMapping>()
            .Where(m => m.ObjectType == objectType && m.StdCode == stdCode && !m.IsDeleted)
            .FirstAsync();
        if (mapping is not null)
        {
            mapping.KingdeeCode = entity.KingdeeCode ?? mapping.KingdeeCode;
            mapping.U9Code = entity.U9Code ?? mapping.U9Code;
            mapping.StdName = entity.PartnerName;
            mapping.UpdatedAt = DateTime.UtcNow;
            await _db.Updateable(mapping).ExecuteCommandAsync();
        }
    }

    private async Task UpsertOrgAsync(NormalizedRecord record)
    {
        var orgCode = Str(record.Main, "org_code")!;
        var entity = await _db.Queryable<SysOrg>().Where(o => o.OrgCode == orgCode).FirstAsync();
        var isNew = entity is null;
        var kingdee = Str(record.Main, "kingdee_org_id") ?? entity?.KingdeeOrgId;
        if (string.IsNullOrWhiteSpace(kingdee))
            throw new MappingException(ErrorCodes.SyncMappingMiss,
                $"组织 {orgCode} 未配置 kingdee_org_id，请在组织管理中补全双端映射");
        entity ??= new SysOrg { OrgCode = orgCode };
        entity.OrgName = Str(record.Main, "org_name") ?? entity.OrgName;
        entity.OrgType = Str(record.Main, "org_type") ?? entity.OrgType;
        entity.ParentId = Long(record.Main, "parent_id") ?? entity.ParentId;
        entity.KingdeeOrgId = kingdee;
        entity.U9OrgId = Str(record.Main, "u9_org_id") ?? entity.U9OrgId;
        entity.UpdatedAt = DateTime.UtcNow;
        if (isNew) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    private async Task UpsertEmployeeAsync(NormalizedRecord record)
    {
        var employeeNo = Str(record.Main, "employee_no")!;
        var entity = await _db.Queryable<MdmEmployee>().Where(e => e.EmployeeNo == employeeNo).FirstAsync();
        var isNew = entity is null;
        entity ??= new MdmEmployee { EmployeeNo = employeeNo };
        entity.EmployeeName = Str(record.Main, "employee_name") ?? entity.EmployeeName;
        entity.DeptCode = Str(record.Main, "dept_code") ?? entity.DeptCode;
        entity.UpdatedAt = DateTime.UtcNow;
        if (isNew) await _db.Insertable(entity).ExecuteCommandAsync();
        else await _db.Updateable(entity).ExecuteCommandAsync();
    }

    private async Task<List<(int Line, string Code, string Message)>> UpsertStandardOrderAsync(
        NormalizedRecord record, string sourceSystem, string batchNo)
    {
        var key = record.IdempotentKey!;
        var orgId = Long(record.Main, "org_id")
                    ?? throw new MappingException(ErrorCodes.SyncMappingMiss, "单据组织映射失败：org_id 为空");
        var existing = await _db.Queryable<DwdStandardOrder>()
            .Where(o => o.IdempotentKey == key).FirstAsync();
        var isNew = existing is null;
        var order = existing ?? new DwdStandardOrder { IdempotentKey = key };
        order.BatchNo = batchNo;
        order.SourceSystem = sourceSystem;
        order.SourceBillNo = Str(record.Main, "source_bill_no") ?? order.SourceBillNo;
        order.SourceOrderNo = Str(record.Main, "source_order_no") ?? order.SourceOrderNo;
        order.BillType = Str(record.Main, "bill_type") ?? order.BillType;
        order.BillNo = Str(record.Main, "bill_no") ?? order.BillNo;
        order.OrgId = orgId;
        order.PartnerStdCode = Str(record.Main, "partner_std_code") ?? order.PartnerStdCode;
        order.Amount = Dec(record.Main, "amount") ?? order.Amount;
        order.Currency = Str(record.Main, "currency") ?? (string.IsNullOrEmpty(order.Currency) ? "CNY" : order.Currency);
        order.Status = Str(record.Main, "status") ?? "NORMALIZED";
        order.Period = Str(record.Main, "period") ?? order.Period;
        order.SyncFlag = record.Main.GetValueOrDefault("sync_flag") is bool flag && flag;
        order.UpdatedAt = EnsureUtc(record.SourceUpdatedAt ?? DateTime.UtcNow);
        if (isNew)
        {
            var id = await _db.Insertable(order).ExecuteReturnBigIdentityAsync();
            order.Id = id;
        }
        else
        {
            await _db.Updateable(order).ExecuteCommandAsync();
        }

        var itemErrors = new List<(int, string, string)>();
        foreach (var item in record.Items)
        {
            var lineNo = (int)(Long(item, "line_no") ?? 0);
            if (lineNo <= 0) continue;
            if (record.ItemErrors.Any(e => e.Line == lineNo)) continue;

            var row = await _db.Queryable<DwdStandardOrderItem>()
                .Where(i => i.OrderId == order.Id && i.LineNo == lineNo).FirstAsync();
            var isNewItem = row is null;
            row ??= new DwdStandardOrderItem { OrderId = order.Id, LineNo = lineNo };
            row.MaterialStdCode = Str(item, "material_std_code") ?? row.MaterialStdCode;
            row.Qty = Dec(item, "qty") ?? row.Qty;
            row.UnitCode = Str(item, "unit_code") ?? row.UnitCode;
            row.Price = Dec(item, "price") ?? row.Price;
            row.Amount = Dec(item, "amount") ?? row.Amount;
            row.TaxAmount = Dec(item, "tax_amount") ?? row.TaxAmount;
            row.UpdatedAt = DateTime.UtcNow;
            if (isNewItem) await _db.Insertable(row).ExecuteCommandAsync();
            else await _db.Updateable(row).ExecuteCommandAsync();
        }

        itemErrors.AddRange(record.ItemErrors);
        return itemErrors;
    }

    // -----------------------------------------------------------------
    // 异常重试：读取 ods_raw_message 重新标准化与入库
    // -----------------------------------------------------------------
    public async Task<bool> RetryErrorAsync(long errorId)
    {
        var error = await _db.Queryable<JobSyncError>().Where(e => e.Id == errorId).FirstAsync()
                    ?? throw BizException.NotFound($"异常记录不存在：{errorId}");
        if (error.Retried)
            throw new BizException(ErrorCodes.DataValidation, "该异常已重试成功，无需重复处理");

        var mainKey = error.IdempotentKey?.Contains('|') == true
            ? string.Join('|', error.IdempotentKey.Split('|').SkipLast(1))
            : error.IdempotentKey;

        var ods = await _db.Queryable<OdsRawMessage>()
                      .Where(o => o.BatchNo == error.BatchNo && o.IdempotentKey == error.IdempotentKey)
                      .FirstAsync()
                  ?? await _db.Queryable<OdsRawMessage>()
                      .Where(o => o.BatchNo == error.BatchNo && o.IdempotentKey == mainKey)
                      .FirstAsync()
                  ?? throw new BizException(ErrorCodes.DataValidation, "前置条件未满足：原始报文缺失，无法重放", 422);

        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == error.TaskId).FirstAsync();
        var payload = JsonNode.Parse(ods.Payload) as JsonObject
                      ?? throw new BizException(ErrorCodes.DataValidation, "原始报文不是合法 JSON 对象");

        try
        {
            var normalized = _engine.Normalize(ods.SourceSystem, ods.BusinessObject, payload, task?.MappingVersion);
            normalized.IdempotentKey = mainKey ?? normalized.IdempotentKey;
            var itemErrors = await PersistAsync(normalized, ods.SourceSystem, error.BatchNo);
            if (itemErrors.Count > 0)
                throw new MappingException(itemErrors[0].Code, itemErrors[0].Message);
        }
        catch (MappingException ex)
        {
            error.RetryCount++;
            error.LastRetryAt = DateTime.UtcNow;
            await _db.Updateable(error).ExecuteCommandAsync();
            throw new BizException(ex.Code, $"前置条件未满足，重试失败：{ex.Message}", 422);
        }

        error.Retried = true;
        error.RetryCount++;
        error.LastRetryAt = DateTime.UtcNow;
        await _db.Updateable(error).ExecuteCommandAsync();
        _logger.LogInformation("异常重试成功 {ErrorId} {Key}", errorId, error.IdempotentKey);
        return true;
    }

    public async Task StopAsync(long taskId)
    {
        var task = await _db.Queryable<JobSyncTask>().Where(t => t.Id == taskId).FirstAsync()
                   ?? throw BizException.NotFound($"同步任务不存在：{taskId}");
        var running = await _db.Queryable<JobSyncBatch>()
            .Where(b => b.TaskId == taskId && b.Status == "RUNNING")
            .OrderByDescending(b => b.StartedAt)
            .FirstAsync();
        if (running is null)
            throw new BizException(ErrorCodes.DataValidation, "当前任务没有运行中的批次");
        _cache.Set($"stop:batch:{running.BatchNo}", true, TimeSpan.FromMinutes(30));
    }

    private static string BuildFallbackKey(string sourceSystem, string businessObject, JsonObject fields)
    {
        var billNo = fields["billNo"]?.ToString() ?? fields["FBillNo"]?.ToString()
                     ?? fields["materialCode"]?.ToString() ?? fields["partnerCode"]?.ToString()
                     ?? fields["orgCode"]?.ToString() ?? fields["empCode"]?.ToString() ?? "NA";
        return $"{sourceSystem}|{businessObject}|{billNo}";
    }

    private static string Sha256(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    /// <summary>SqlSugar 读取 timestamptz 会返回本地时间，统一还原为 UTC 便于比较与回写。</summary>
    private static void NormalizeBatchTimes(JobSyncBatch batch)
    {
        batch.StartedAt = EnsureUtc(batch.StartedAt);
        if (batch.WatermarkStart is { } start) batch.WatermarkStart = EnsureUtc(start);
        if (batch.WatermarkEnd is { } end) batch.WatermarkEnd = EnsureUtc(end);
        if (batch.FinishedAt is { } finished) batch.FinishedAt = EnsureUtc(finished);
    }

    private static string? Str(Dictionary<string, object?> dict, string key) =>
        dict.TryGetValue(key, out var value) ? value?.ToString() : null;

    private static long? Long(Dictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value) || value is null) return null;
        if (value is long l) return l;
        if (value is int i) return i;
        return long.TryParse(value.ToString(), out var parsed) ? parsed : null;
    }

    private static decimal? Dec(Dictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value) || value is null) return null;
        if (value is decimal d) return d;
        return decimal.TryParse(value.ToString(), out var parsed) ? parsed : null;
    }
}
