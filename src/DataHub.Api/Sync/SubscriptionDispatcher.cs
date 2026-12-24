using System.Text;
using System.Text.Json.Nodes;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using SqlSugar;

namespace DataHub.Api.Sync;

/// <summary>变更订阅推送：批次成功后按批次号推送增量变更清单，失败按 1/5/15 分钟重试 3 次。</summary>
public class SubscriptionDispatcher
{
    private readonly ISqlSugarClient _db;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<SubscriptionDispatcher> _logger;

    public SubscriptionDispatcher(ISqlSugarClient db, IHttpClientFactory http, ILogger<SubscriptionDispatcher> logger)
    {
        _db = db;
        _http = http;
        _logger = logger;
    }

    public async Task DispatchAsync(string batchNo, List<string> changedKeys)
    {
        var apps = await _db.Queryable<AppClient>()
            .Where(a => !a.IsDeleted && a.Status == "ACTIVE").ToListAsync();
        if (apps.Count == 0) return;

        var subscriptions = await _db.Queryable<AppSubscription>()
            .Where(s => !s.IsDeleted && s.Enabled).ToListAsync();
        foreach (var sub in subscriptions)
        {
            var app = apps.FirstOrDefault(a => a.Id == sub.AppId);
            if (app is null) continue;

            var payload = Json.Serialize(new
            {
                topic = sub.Topic,
                batchNo = batchNo,
                eventName = "BATCH_COMPLETED",
                total = changedKeys.Count,
                changedKeys = changedKeys.Take(500).ToList(),
                pushedAt = DateTime.UtcNow
            });

            var delays = new[] { 1, 5, 15 };
            var success = false;
            for (var attempt = 1; attempt <= 3 && !success; attempt++)
            {
                var (status, excerpt) = await SendAsync(sub.CallbackUrl, app.AppKey, payload);
                success = status is >= 200 and < 300;
                await _db.Insertable(new AppSubscriptionLog
                {
                    SubscriptionId = sub.Id,
                    BatchNo = batchNo,
                    EventType = "BATCH_COMPLETED",
                    Payload = payload,
                    HttpStatus = status,
                    ResponseExcerpt = Mask.Excerpt(excerpt, 500),
                    Attempt = attempt,
                    Status = success ? "SUCCESS" : attempt >= 3 ? "DEAD_LETTER" : "FAILED",
                    CreatedAt = DateTime.UtcNow
                }).ExecuteCommandAsync();

                if (!success && attempt < 3)
                    await Task.Delay(TimeSpan.FromMinutes(delays[Math.Min(attempt - 1, delays.Length - 1)]));
            }

            if (!success)
                _logger.LogError("订阅回调进入死信：{App} {Url} batch={BatchNo}", app.AppName, sub.CallbackUrl, batchNo);
        }
    }

    private async Task<(int Status, string Body)> SendAsync(string url, string appKey, string payload)
    {
        try
        {
            var client = _http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-App-Key", appKey);
            var response = await client.SendAsync(request);
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync());
        }
        catch (Exception ex)
        {
            return (0, ex.Message);
        }
    }
}
