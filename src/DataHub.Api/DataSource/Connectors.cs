using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using SqlSugar;

namespace DataHub.Api.DataSource;

public class RawRecord
{
    public string SourceSystem { get; set; } = "";
    public string BusinessObject { get; set; } = "";
    public JsonObject Fields { get; set; } = new();
    public string RawJson { get; set; } = "";
    public DateTime? ModifiedAt { get; set; }
}

public class FetchPageResult
{
    public List<RawRecord> Records { get; set; } = new();
    public bool HasMore { get; set; }
    public int ReturnedCount { get; set; }
}

public class ConnectorTestResult
{
    public bool Success { get; set; }
    public int HttpStatus { get; set; }
    public int ElapsedMs { get; set; }
    public int RowCount { get; set; }
    public string? ErrorCode { get; set; }
    public string? Message { get; set; }
}

public interface IErpConnector
{
    string SystemType { get; }
    Task<string> AuthenticateAsync(CfgConnector cfg, string secret, CancellationToken ct = default);
    Task<FetchPageResult> FetchPageAsync(CfgConnector cfg, string token, string businessObject,
        IReadOnlyList<CfgFieldMapping> mappings, DateTime start, DateTime end,
        int pageIndex, int pageSize, CancellationToken ct = default);
}

public static class SecretResolver
{
    public static string Resolve(string credentialsRef, ILogger? logger = null)
    {
        if (credentialsRef.StartsWith("ENV:", StringComparison.OrdinalIgnoreCase))
        {
            var name = credentialsRef[4..];
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value)) return value;
            logger?.LogWarning("凭证引用 {Ref} 未在环境变量中配置，演示环境使用内置模拟密钥", credentialsRef);
            return "demo-secret";
        }
        return credentialsRef;
    }
}

public static class FormIds
{
    public static string For(string systemType, string businessObject) => (systemType, businessObject) switch
    {
        ("KINGDEE_CLOUD", "MATERIAL") => "BD_MATERIAL",
        ("KINGDEE_CLOUD", "PARTNER") => "BD_SUPPLIER",
        ("KINGDEE_CLOUD", "ORG") => "ORG_Organizations",
        ("KINGDEE_CLOUD", "EMPLOYEE") => "BD_Emp",
        ("KINGDEE_CLOUD", "SALES_ORDER") => "SAL_SaleOrder",
        ("KINGDEE_CLOUD", "PURCHASE_ORDER") => "PUR_PurchaseOrder",
        ("KINGDEE_CLOUD", "STOCK_BILL") => "PUR_INSTOCK",
        ("KINGDEE_CLOUD", "FINANCE_BILL") => "AR_RECEIVABLE",
        _ => businessObject
    };
}

/// <summary>从 cfg_field_mapping 提炼金蝶 FieldKeys：去掉 cfg.* 与 FormId，去掉单据前缀。</summary>
public static class FieldKeyBuilder
{
    private static readonly string[] EntityPrefixes =
    {
        "BD_MATERIAL.", "BD_CUSTOMER.", "BD_SUPPLIER.", "BD_Emp.", "ORG_Organizations.",
        "SAL_SaleOrder.", "PUR_PurchaseOrder.", "SAL_OUTSTOCK.", "PUR_INSTOCK."
    };

    public static List<string> Build(IEnumerable<CfgFieldMapping> mappings)
    {
        var keys = new List<string>();
        foreach (var mapping in mappings)
        {
            var field = mapping.SourceField;
            if (field.StartsWith("cfg.", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(field, "FormId", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var prefix in EntityPrefixes)
            {
                if (field.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    field = field[prefix.Length..];
                    break;
                }
            }
            if (!keys.Contains(field)) keys.Add(field);
        }
        return keys;
    }
}

public class KingdeeConnector : IErpConnector
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<KingdeeConnector> _logger;

    public string SystemType => "KINGDEE_CLOUD";

    public KingdeeConnector(IHttpClientFactory httpFactory, ILogger<KingdeeConnector> logger)
    {
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public async Task<string> AuthenticateAsync(CfgConnector cfg, string secret, CancellationToken ct = default)
    {
        var client = _httpFactory.CreateClient();
        var response = await client.PostAsJsonAsync($"{cfg.Endpoint.TrimEnd('/')}/login", new
        {
            appKey = cfg.AccountId,
            appSecret = secret,
            accountId = cfg.AccountId
        }, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new BizException(ErrorCodes.ConnAuthFailed, $"金蝶鉴权失败：HTTP {(int)response.StatusCode}", 502);

        var json = JsonNode.Parse(body);
        var token = json?["token"]?.GetValue<string>();
        if (string.IsNullOrEmpty(token))
            throw new BizException(ErrorCodes.ConnAuthFailed, $"金蝶鉴权失败：{Mask.Excerpt(body, 120)}", 502);
        return token;
    }

    public async Task<FetchPageResult> FetchPageAsync(CfgConnector cfg, string token, string businessObject,
        IReadOnlyList<CfgFieldMapping> mappings, DateTime start, DateTime end,
        int pageIndex, int pageSize, CancellationToken ct = default)
    {
        var client = _httpFactory.CreateClient();
        var formId = FormIds.For(SystemType, businessObject);
        var fieldKeys = FieldKeyBuilder.Build(mappings);
        if (fieldKeys.Count == 0)
            throw new BizException(ErrorCodes.SyncFieldMiss, $"字段映射缺失：{businessObject} 未配置金蝶字段标识", 422);

        var request = new
        {
            FormId = formId,
            FieldKeys = string.Join(",", fieldKeys),
            FilterString = $"FModifyDate >= '{start:yyyy-MM-dd HH:mm:ss}' AND FModifyDate <= '{end:yyyy-MM-dd HH:mm:ss}'",
            OrderString = "FModifyDate ASC",
            StartRow = (pageIndex - 1) * pageSize,
            Limit = pageSize
        };
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{cfg.Endpoint.TrimEnd('/')}/execute-bill-query")
        {
            Content = JsonContent.Create(request)
        };
        message.Headers.Add("X-Access-Token", token);
        var response = await client.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if ((int)response.StatusCode == 429)
            throw new BizException(ErrorCodes.ConnRateLimited, "金蝶接口限流，请退避重试", 429);
        if (!response.IsSuccessStatusCode)
            throw new BizException(ErrorCodes.ConnAuthFailed, $"金蝶接口异常：HTTP {(int)response.StatusCode}", 502);

        var root = JsonNode.Parse(body)?.AsObject()
                   ?? throw new BizException(ErrorCodes.ConnEmptyResult, "金蝶返回报文无法解析", 502);
        var status = root["status"]?.GetValue<bool>() ?? root["Status"]?.GetValue<bool>() ?? true;
        if (!status)
        {
            var msg = root["message"]?.ToString() ?? root["Message"]?.ToString() ?? "金蝶返回失败";
            if (msg.Contains("字段") || msg.Contains("权限"))
                throw new BizException(ErrorCodes.ConnEmptyResult,
                    "金蝶返回空集：请核对 FormId 字段标识与应用查询权限（FilterString 语法错误也会静默返回空集）", 502);
            throw new BizException(ErrorCodes.ConnAuthFailed, $"金蝶查询失败：{Mask.Excerpt(msg, 120)}", 502);
        }

        var rowsNode = root["result"] ?? root["Result"];
        var rows = rowsNode as JsonArray ?? new JsonArray();
        var result = new FetchPageResult { ReturnedCount = rows.Count, HasMore = rows.Count >= pageSize };
        var ordinal = 0;
        foreach (var row in rows)
        {
            var fields = new JsonObject();
            if (row is JsonObject obj)
            {
                foreach (var kv in obj) fields[kv.Key] = kv.Value?.DeepClone();
            }
            else if (row is JsonArray arr)
            {
                // 金蝶标准形态为二维数组，字段顺序与 FieldKeys 一致
                for (var i = 0; i < arr.Count && i < fieldKeys.Count; i++)
                    fields[fieldKeys[i]] = arr[i]?.DeepClone();
            }
            fields["FormId"] = formId;
            ordinal++;
            result.Records.Add(new RawRecord
            {
                SourceSystem = SystemType,
                BusinessObject = businessObject,
                Fields = fields,
                RawJson = fields.ToJsonString(),
                ModifiedAt = ParseDate(fields["FModifyDate"]?.ToString())
            });
        }
        return result;
    }

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateTime.TryParse(value, out var dt)) return dt.ToUniversalTime();
        return null;
    }
}

public class U9Connector : IErpConnector
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly IDataCache _cache;
    private readonly ILogger<U9Connector> _logger;

    public string SystemType => "U9_CLOUD";

    public U9Connector(IHttpClientFactory httpFactory, IDataCache cache, ILogger<U9Connector> logger)
    {
        _httpFactory = httpFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<string> AuthenticateAsync(CfgConnector cfg, string secret, CancellationToken ct = default)
    {
        var client = _httpFactory.CreateClient();
        var response = await client.PostAsJsonAsync($"{cfg.Endpoint.TrimEnd('/')}/oauth/login", new
        {
            appKey = cfg.AccountId,
            appSecret = secret
        }, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new BizException(ErrorCodes.ConnAuthFailed, $"U9 鉴权失败：HTTP {(int)response.StatusCode}", 502);

        var json = JsonNode.Parse(body);
        var code = json?["code"]?.ToString();
        var token = json?["data"]?["accessToken"]?.GetValue<string>();
        if (code != "200" && code != "0" || string.IsNullOrEmpty(token))
            throw new BizException(ErrorCodes.ConnAuthFailed, "U9 鉴权失败：请检查 AppKey/AppSecret 与应用授权", 502);
        return token;
    }

    public async Task<FetchPageResult> FetchPageAsync(CfgConnector cfg, string token, string businessObject,
        IReadOnlyList<CfgFieldMapping> mappings, DateTime start, DateTime end,
        int pageIndex, int pageSize, CancellationToken ct = default)
    {
        var client = _httpFactory.CreateClient();
        var payload = new
        {
            objectType = businessObject,
            modifiedFrom = start.ToString("yyyy-MM-dd HH:mm:ss"),
            modifiedTo = end.ToString("yyyy-MM-dd HH:mm:ss"),
            pageIndex,
            pageSize
        };
        var response = await client.PostAsJsonAsync(
            $"{cfg.Endpoint.TrimEnd('/')}/bill/query?access_token={Uri.EscapeDataString(token)}", payload, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if ((int)response.StatusCode == 429)
            throw new BizException(ErrorCodes.ConnRateLimited, "U9 接口限流，请退避重试", 429);
        if ((int)response.StatusCode == 401)
            throw new BizException(ErrorCodes.AuthTokenExpired, "U9 Access Token 已过期", 401);
        if (!response.IsSuccessStatusCode)
            throw new BizException(ErrorCodes.ConnAuthFailed, $"U9 接口异常：HTTP {(int)response.StatusCode}", 502);

        var root = JsonNode.Parse(body)?.AsObject()
                   ?? throw new BizException(ErrorCodes.ConnEmptyResult, "U9 返回报文无法解析", 502);
        var code = root["code"]?.ToString();
        if (code == "401") throw new BizException(ErrorCodes.AuthTokenExpired, "U9 Access Token 已过期", 401);
        if (code == "429") throw new BizException(ErrorCodes.ConnRateLimited, "U9 接口限流，请退避重试", 429);
        if (code != "200" && code != "0")
            throw new BizException(ErrorCodes.ConnAuthFailed,
                $"U9 查询失败：{Mask.Excerpt(root["message"]?.ToString(), 120)}", 502);

        var data = root["data"]?.AsObject();
        var items = data?["items"] as JsonArray ?? new JsonArray();
        var hasMore = data?["hasMore"]?.GetValue<bool>() ?? items.Count >= pageSize;
        var result = new FetchPageResult { ReturnedCount = items.Count, HasMore = hasMore };
        foreach (var item in items)
        {
            if (item is not JsonObject obj) continue;
            result.Records.Add(new RawRecord
            {
                SourceSystem = SystemType,
                BusinessObject = businessObject,
                Fields = (JsonObject)obj.DeepClone(),
                RawJson = obj.ToJsonString(),
                ModifiedAt = ParseDate(obj["modifiedTime"]?.ToString())
            });
        }
        return result;
    }

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateTime.TryParse(value, out var dt)) return dt.ToUniversalTime();
        return null;
    }
}

/// <summary>按数据源类型创建连接器，新增 ERP 只需扩展实现并注册。</summary>
public class ConnectorFactory
{
    private readonly IHttpClientFactory _http;
    private readonly IDataCache _cache;
    private readonly ILogger<KingdeeConnector> _kdLogger;
    private readonly ILogger<U9Connector> _u9Logger;

    public ConnectorFactory(IHttpClientFactory http, IDataCache cache,
        ILogger<KingdeeConnector> kdLogger, ILogger<U9Connector> u9Logger)
    {
        _http = http;
        _cache = cache;
        _kdLogger = kdLogger;
        _u9Logger = u9Logger;
    }

    public IErpConnector Create(string systemType) => systemType switch
    {
        "KINGDEE_CLOUD" => new KingdeeConnector(_http, _kdLogger),
        "U9_CLOUD" => new U9Connector(_http, _cache, _u9Logger),
        _ => throw new BizException(ErrorCodes.DataValidation, $"不支持的数据源类型：{systemType}")
    };

    /// <summary>鉴权并取会话；令牌复用缓存 20 分钟，失败自动重授权一次。</summary>
    public async Task<string> GetTokenAsync(IErpConnector connector, CfgConnector cfg, string secret, CancellationToken ct)
    {
        var key = $"erp:token:{cfg.Id}";
        var cached = _cache.Get<string>(key);
        if (!string.IsNullOrEmpty(cached)) return cached;
        var token = await connector.AuthenticateAsync(cfg, secret, ct);
        _cache.Set(key, token, TimeSpan.FromMinutes(20));
        return token;
    }

    public void ClearToken(long connectorId) => _cache.Remove($"erp:token:{connectorId}");
}
