using System.Text.Json;
using System.Text.Json.Serialization;

namespace DataHub.Api.Common;

/// <summary>统一返回结构：code = 0 成功，非 0 为业务错误码（字符串）。</summary>
public class ApiResult
{
    [JsonPropertyName("code")] public object Code { get; set; } = 0;
    [JsonPropertyName("message")] public string Message { get; set; } = "ok";
    [JsonPropertyName("traceId")] public string TraceId { get; set; } = "";
    [JsonPropertyName("data")] public object? Data { get; set; }

    public static ApiResult Ok(object? data = null, string traceId = "") =>
        new() { Code = 0, Message = "ok", Data = data, TraceId = traceId };

    public static ApiResult Fail(string code, string message, string traceId = "", int httpStatus = 400) =>
        new() { Code = code, Message = message, TraceId = traceId };
}

public static class ErrorCodes
{
    public const string AuthInvalidCredential = "AUTH_INVALID_CREDENTIAL";
    public const string AuthTokenExpired = "AUTH_TOKEN_EXPIRED";
    public const string AuthUnauthorized = "AUTH_UNAUTHORIZED";
    public const string AuthLocked = "AUTH_LOCKED";
    public const string AuthCaptcha = "AUTH_CAPTCHA_INVALID";
    public const string PermDenied = "PERM_DENIED";
    public const string PermSelfDeny = "PERM_SELF_DENY";
    public const string ConnAuthFailed = "CONN_AUTH_FAILED";
    public const string ConnEmptyResult = "CONN_EMPTY_RESULT";
    public const string ConnRateLimited = "CONN_RATE_LIMITED";
    public const string SyncLocked = "SYNC_LOCKED";
    public const string SyncMappingMiss = "SYNC_MAPPING_MISS";
    public const string SyncFieldMiss = "SYNC_FIELD_MISS";
    public const string DataDuplicate = "DATA_DUPLICATE";
    public const string DataValidation = "DATA_VALIDATION";
    public const string SysRateLimit = "SYS_RATE_LIMIT";
    public const string SysError = "SYS_ERROR";
    public const string NotFound = "DATA_NOT_FOUND";
}

/// <summary>业务异常，由全局异常中间件转换为统一返回结构。</summary>
public class BizException : Exception
{
    public string Code { get; }
    public int HttpStatus { get; }

    public BizException(string code, string message, int httpStatus = 400) : base(message)
    {
        Code = code;
        HttpStatus = httpStatus;
    }

    public static BizException Invalid(string message) => new(ErrorCodes.DataValidation, message, 400);
    public static BizException Denied(string message = "缺少权限码或数据范围越权") => new(ErrorCodes.PermDenied, message, 403);
    public static BizException NotFound(string message) => new(ErrorCodes.NotFound, message, 404);
}

/// <summary>分页入参校验：page_size 上限 500，超限直接 400。</summary>
public class PageQuery
{
    public int PageIndex { get; private set; } = 1;
    public int PageSize { get; private set; } = 50;

    public static PageQuery Parse(int? pageIndex, int? pageSize)
    {
        var q = new PageQuery { PageIndex = pageIndex is null or < 1 ? 1 : pageIndex.Value, PageSize = pageSize ?? 50 };
        if (q.PageSize is < 1 or > 500)
            throw new BizException(ErrorCodes.DataValidation, "page_size 取值需在 1-500 之间，超限请缩小范围", 400);
        return q;
    }

    public int Skip => (PageIndex - 1) * PageSize;
}

public class PagedResult<T>
{
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("pageIndex")] public int PageIndex { get; set; }
    [JsonPropertyName("pageSize")] public int PageSize { get; set; }
    [JsonPropertyName("items")] public List<T> Items { get; set; } = new();

    public static PagedResult<T> Of(IEnumerable<T> items, int total, PageQuery q) =>
        new() { Items = items.ToList(), Total = total, PageIndex = q.PageIndex, PageSize = q.PageSize };
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(object? value) => JsonSerializer.Serialize(value, Options);

    public static T? Deserialize<T>(string? json) =>
        string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, Options);

    public static List<string> ToStringList(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(json, Options) ?? new();
        }
        catch
        {
            return new List<string>();
        }
    }

    public static List<long> ToLongList(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? new List<long>() : JsonSerializer.Deserialize<List<long>>(json, Options) ?? new();
        }
        catch
        {
            return new List<long>();
        }
    }

    /// <summary>金额统一 4 位小数字符串化，避免前端浮点精度丢失。</summary>
    public static string Money(decimal value) => value.ToString("0.0000");
}

/// <summary>脱敏工具：客户名称、税号、手机号在日志与异常摘要中需脱敏。</summary>
public static class Mask
{
    public static string? TaxNo(string? value) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= 6 ? "***" : value[..3] + "****" + value[^3..];

    public static string? Phone(string? value) =>
        string.IsNullOrEmpty(value) ? value : value.Length < 7 ? "***" : value[..3] + "****" + value[^2..];

    public static string Excerpt(string? text, int max = 500) =>
        string.IsNullOrEmpty(text) ? "" : text.Length <= max ? text : text[..max] + "...";
}
