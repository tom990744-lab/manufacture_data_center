using System.Diagnostics;
using Serilog.Context;

namespace DataHub.Api.Common;

/// <summary>traceId 贯穿网关、应用日志、审计日志与批次日志。</summary>
public class TraceIdMiddleware
{
    public const string ItemKey = "traceId";
    private readonly RequestDelegate _next;
    private readonly ILogger<TraceIdMiddleware> _logger;

    public TraceIdMiddleware(RequestDelegate next, ILogger<TraceIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = context.Request.Headers["X-Trace-Id"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(traceId))
            traceId = Guid.NewGuid().ToString("N")[..20];

        context.Items[ItemKey] = traceId;
        context.Response.Headers["X-Trace-Id"] = traceId;

        var sw = Stopwatch.StartNew();
        using (LogContext.PushProperty("TraceId", traceId))
        {
            try
            {
                await _next(context);
            }
            finally
            {
                if (!context.Request.Path.StartsWithSegments("/api/v1/standard-orders") &&
                    !context.Request.Path.StartsWithSegments("/api/v1/mdm"))
                {
                    _logger.LogInformation("HTTP {Method} {Path} => {Status} ({Elapsed}ms)",
                        context.Request.Method, context.Request.Path, context.Response.StatusCode, sw.ElapsedMilliseconds);
                }
            }
        }
    }
}

/// <summary>全局异常处理：业务异常输出统一结构，未捕获异常记 ERROR 并返回 SYS_ERROR。</summary>
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BizException ex)
        {
            await WriteAsync(context, ex.HttpStatus, ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "未捕获异常 {Path}", context.Request.Path);
            await WriteAsync(context, 500, ErrorCodes.SysError, "系统内部错误，请携带 traceId 联系管理员");
        }
    }

    private static async Task WriteAsync(HttpContext context, int status, string code, string message)
    {
        if (context.Response.HasStarted) return;
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        var result = new ApiResult
        {
            Code = code,
            Message = message,
            TraceId = context.Items[TraceIdMiddleware.ItemKey] as string ?? ""
        };
        await context.Response.WriteAsync(Json.Serialize(result));
    }
}
