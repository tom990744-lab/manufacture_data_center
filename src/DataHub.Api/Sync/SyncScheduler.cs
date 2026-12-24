using DataHub.Api.Common;
using DataHub.Api.Domain;
using Quartz;
using Quartz.Impl.Matchers;
using SqlSugar;

namespace DataHub.Api.Sync;

/// <summary>按 job_sync_task.cron_expr 注册 Quartz 调度，任务变更后重建触发器。</summary>
public class SyncScheduler
{
    private const string GroupName = "sync";
    private readonly ISchedulerFactory _factory;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<SyncScheduler> _logger;

    public SyncScheduler(ISchedulerFactory factory, IServiceScopeFactory scopes, ILogger<SyncScheduler> logger)
    {
        _factory = factory;
        _scopes = scopes;
        _logger = logger;
    }

    public async Task RefreshAsync()
    {
        var scheduler = await _factory.GetScheduler();
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ISqlSugarClient>();
        var tasks = await db.Queryable<JobSyncTask>()
            .Where(t => !t.IsDeleted && t.Enabled && t.BusinessObject != "")
            .ToListAsync();

        var existing = await scheduler.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(GroupName));
        foreach (var key in existing)
            await scheduler.DeleteJob(key);

        foreach (var task in tasks)
        {
            try
            {
                var jobKey = new JobKey($"sync-{task.Id}", GroupName);
                var job = JobBuilder.Create<SyncQuartzJob>()
                    .WithIdentity(jobKey)
                    .UsingJobData("taskId", task.Id)
                    .Build();
                var trigger = TriggerBuilder.Create()
                    .WithIdentity($"trigger-{task.Id}", GroupName)
                    .WithCronSchedule(task.CronExpr, x => x.WithMisfireHandlingInstructionDoNothing())
                    .Build();
                await scheduler.ScheduleJob(job, trigger);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "任务 {JobCode} 调度注册失败：{Cron}", task.JobCode, task.CronExpr);
            }
        }
        _logger.LogInformation("Quartz 调度刷新完成，注册任务 {Count} 个", tasks.Count);
    }
}

[DisallowConcurrentExecution]
public class SyncQuartzJob : IJob
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<SyncQuartzJob> _logger;

    public SyncQuartzJob(IServiceScopeFactory scopes, ILogger<SyncQuartzJob> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    public async Task Execute(IJobExecutionContext context)
    {
        var taskId = context.JobDetail.JobDataMap.GetLongValue("taskId");
        if (taskId <= 0) return;
        using var scope = _scopes.CreateScope();
        var runner = scope.ServiceProvider.GetRequiredService<SyncRunner>();
        try
        {
            var result = await runner.StartAsync(taskId, "CRON", null);
            _logger.LogInformation("定时任务已触发 {TaskId} {BatchNo}", taskId, result.BatchNo);
        }
        catch (BizException ex) when (ex.Code == ErrorCodes.SyncLocked)
        {
            _logger.LogWarning("任务 {TaskId} 跳过：{Message}", taskId, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "定时任务触发失败 {TaskId}", taskId);
        }
    }
}

public class SchedulerBootstrap : IHostedService
{
    private readonly SyncScheduler _scheduler;
    private readonly ILogger<SchedulerBootstrap> _logger;

    public SchedulerBootstrap(SyncScheduler scheduler, ILogger<SchedulerBootstrap> logger)
    {
        _scheduler = scheduler;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        try
        {
            await _scheduler.RefreshAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "启动时刷新 Quartz 调度失败");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
