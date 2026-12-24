using DataHub.Api.Auth;
using DataHub.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace DataHub.Api.Modules;

/// <summary>控制器基类：统一返回结构与当前用户上下文。</summary>
public abstract class BaseApiController : ControllerBase
{
    protected string TraceId => HttpContext.Items[TraceIdMiddleware.ItemKey] as string ?? "";

    protected UserContext Ctx =>
        HttpContext.Items["userCtx"] as UserContext
        ?? throw new BizException(ErrorCodes.AuthUnauthorized, "登录状态已失效", 401);

    protected ActionResult Api(object? data = null) => Ok(ApiResult.Ok(data, TraceId));
}
