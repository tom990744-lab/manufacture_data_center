using System.Text;
using System.Text.RegularExpressions;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class LoginRequest
{
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string? CaptchaId { get; set; }
    public string? Captcha { get; set; }
}

public class ChangePasswordRequest
{
    public string OldPassword { get; set; } = "";
    public string NewPassword { get; set; } = "";
}

[ApiController]
[Route("api/v1/auth")]
public class AuthController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;
    private readonly JwtTokenService _jwt;
    private readonly UserContextService _contexts;
    private readonly AuditService _audit;
    private readonly IConfiguration _configuration;

    public AuthController(ISqlSugarClient db, IDataCache cache, JwtTokenService jwt,
        UserContextService contexts, AuditService audit, IConfiguration configuration)
    {
        _db = db;
        _cache = cache;
        _jwt = jwt;
        _contexts = contexts;
        _audit = audit;
        _configuration = configuration;
    }

    private bool CaptchaEnabled => _configuration.GetValue("Auth:CaptchaEnabled", true);
    private int MaxAttempts => _configuration.GetValue("Auth:MaxFailedAttempts", 5);
    private int LockMinutes => _configuration.GetValue("Auth:LockMinutes", 15);

    /// <summary>图形验证码：4 位字符缓存 5 分钟，校验后即失效。</summary>
    [HttpGet("captcha")]
    [PublicEndpoint]
    public ActionResult Captcha()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var random = Random.Shared;
        var code = new string(Enumerable.Range(0, 4).Select(_ => chars[random.Next(chars.Length)]).ToArray());
        var captchaId = Guid.NewGuid().ToString("N");
        _cache.Set($"captcha:{captchaId}", code, TimeSpan.FromMinutes(5));

        var sb = new StringBuilder();
        sb.Append("<svg xmlns='http://www.w3.org/2000/svg' width='120' height='40' viewBox='0 0 120 40'>");
        sb.Append("<rect width='120' height='40' fill='#eef2f8'/>");
        for (var i = 0; i < 6; i++)
            sb.Append($"<line x1='{random.Next(0, 120)}' y1='{random.Next(0, 40)}' x2='{random.Next(0, 120)}' y2='{random.Next(0, 40)}' stroke='#c7d2e3' stroke-width='1'/>");
        for (var i = 0; i < code.Length; i++)
        {
            var rotate = random.Next(-18, 18);
            sb.Append($"<text x='{18 + i * 24}' y='28' font-size='22' font-family='monospace' fill='#2b4a7d' transform='rotate({rotate} {18 + i * 24} 24)'>{code[i]}</text>");
        }
        sb.Append("</svg>");
        var image = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        return Api(new { captchaId = captchaId, image = image, enabled = CaptchaEnabled });
    }

    [HttpPost("login")]
    [PublicEndpoint]
    public async Task<ActionResult> Login([FromBody] LoginRequest request)
    {
        if (CaptchaEnabled)
        {
            var expected = _cache.Get<string>($"captcha:{request.CaptchaId}");
            _cache.Remove($"captcha:{request.CaptchaId}");
            if (string.IsNullOrEmpty(expected) ||
                !string.Equals(expected, request.Captcha?.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new BizException(ErrorCodes.AuthCaptcha, "验证码错误或已过期", 401);
        }

        var lockKey = $"login:lock:{request.UserName}";
        var locked = _cache.Get<long?>(lockKey);
        if (locked is not null)
            throw new BizException(ErrorCodes.AuthLocked,
                $"账号已锁定，请 {locked} 分钟后重试", 401);

        var user = await _db.Queryable<SysUser>()
            .Where(u => u.UserName == request.UserName && !u.IsDeleted).FirstAsync();
        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            if (user is not null)
            {
                user.FailedAttempts++;
                user.UpdatedAt = DateTime.UtcNow;
                await _db.Updateable(user).UpdateColumns(u => new { u.FailedAttempts, u.UpdatedAt }).ExecuteCommandAsync();
                if (user.FailedAttempts >= MaxAttempts)
                {
                    _cache.Set(lockKey, (long)LockMinutes, TimeSpan.FromMinutes(LockMinutes));
                    await _audit.WriteAsync(HttpContext, "登录", "LOCK", request.UserName, null, null, "FAILED");
                }
            }
            throw new BizException(ErrorCodes.AuthInvalidCredential,
                $"账号或密码错误，连续 {MaxAttempts} 次失败将锁定 {LockMinutes} 分钟", 401);
        }

        if (user.Status != "ACTIVE")
            throw new BizException(ErrorCodes.AuthLocked, "账号已停用，请联系系统管理员", 401);

        user.FailedAttempts = 0;
        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(user).UpdateColumns(u => new { u.FailedAttempts, u.LastLoginAt, u.UpdatedAt }).ExecuteCommandAsync();

        var ctx = _contexts.Get(user.Id);
        UserContextService.Invalidate(_cache, user.Id);
        ctx = _contexts.Get(user.Id);
        var permissions = ctx?.Permissions.OrderBy(p => p).ToList() ?? new List<string>();
        var menus = BuildMenus(permissions);
        var org = await _db.Queryable<SysOrg>().Where(o => o.Id == user.OrgId).FirstAsync();

        var accessToken = _jwt.CreateAccessToken(user.Id, user.UserName, user.DisplayName);
        var refreshToken = _jwt.CreateRefreshToken(user.Id);
        HttpContext.Items["userCtx"] = ctx;

        await _audit.WriteAsync(HttpContext, "登录", "LOGIN", user.UserName, null,
            Json.Serialize(new { user.UserName, ip = HttpContext.Connection.RemoteIpAddress?.ToString() }));

        return Api(new
        {
            accessToken = accessToken,
            refreshToken = refreshToken,
            expiresIn = 1800,
            user = new
            {
                id = user.Id,
                userName = user.UserName,
                displayName = user.DisplayName,
                orgId = user.OrgId,
                orgName = org?.OrgName,
                lastLoginAt = user.LastLoginAt
            },
            permissions = permissions,
            menus = menus
        });
    }

    [HttpPost("refresh")]
    [PublicEndpoint]
    public async Task<ActionResult> Refresh([FromBody] Dictionary<string, string> body)
    {
        body.TryGetValue("refreshToken", out var token);
        var userId = token is null ? null : _jwt.ValidateRefreshToken(token);
        if (userId is null)
            throw new BizException(ErrorCodes.AuthTokenExpired, "Refresh Token 无效或已过期", 401);

        var user = await _db.Queryable<SysUser>().Where(u => u.Id == userId && !u.IsDeleted).FirstAsync();
        if (user is null || user.Status != "ACTIVE")
            throw new BizException(ErrorCodes.AuthTokenExpired, "账号不可用，请重新登录", 401);

        var accessToken = _jwt.CreateAccessToken(user.Id, user.UserName, user.DisplayName);
        return Api(new { accessToken = accessToken, expiresIn = 1800 });
    }

    [HttpPost("logout")]
    public async Task<ActionResult> Logout([FromBody] Dictionary<string, string>? body)
    {
        if (body is not null && body.TryGetValue("refreshToken", out var token) && !string.IsNullOrEmpty(token))
            _jwt.RevokeRefreshToken(token);
        if (!Ctx.IsApp)
        {
            UserContextService.Invalidate(_cache, Ctx.UserId);
            await _audit.WriteAsync(HttpContext, "登录", "LOGOUT", Ctx.UserName);
        }
        return Api(new { loggedOut = true });
    }

    [HttpGet("me")]
    public async Task<ActionResult> Me()
    {
        var user = await _db.Queryable<SysUser>().Where(u => u.Id == Ctx.UserId).FirstAsync();
        if (user is null) throw BizException.NotFound("用户不存在");
        var org = await _db.Queryable<SysOrg>().Where(o => o.Id == user.OrgId).FirstAsync();
        var roles = await _db.Queryable<SysUserRole>()
            .InnerJoin<SysRole>((ur, r) => ur.RoleId == r.Id)
            .Where((ur, r) => ur.UserId == user.Id && !r.IsDeleted)
            .Select((ur, r) => new { r.RoleCode, r.RoleName, r.RoleType, r.IsBuiltIn })
            .ToListAsync();
        return Api(new
        {
            id = user.Id,
            userName = user.UserName,
            displayName = user.DisplayName,
            email = user.Email,
            phone = user.Phone,
            orgId = user.OrgId,
            orgName = org?.OrgName,
            status = user.Status,
            lastLoginAt = user.LastLoginAt,
            createdAt = user.CreatedAt,
            roles = roles,
            permissions = Ctx.Permissions.OrderBy(p => p),
            scopeType = Ctx.ScopeType,
            orgIds = Ctx.OrgIds
        });
    }

    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var user = await _db.Queryable<SysUser>().Where(u => u.Id == Ctx.UserId).FirstAsync()
                   ?? throw BizException.NotFound("用户不存在");
        if (!PasswordHasher.Verify(request.OldPassword, user.PasswordHash))
            throw BizException.Invalid("原密码不正确");
        ValidatePassword(request.NewPassword);

        var history = await _db.Queryable<SysPasswordHistory>()
            .Where(h => h.UserId == user.Id)
            .OrderByDescending(h => h.CreatedAt)
            .Take(3).ToListAsync();
        if (history.Any(h => PasswordHasher.Verify(request.NewPassword, h.PasswordHash)))
            throw BizException.Invalid("新密码不能与最近 3 次使用的密码相同");

        await _db.Insertable(new SysPasswordHistory
        {
            UserId = user.Id,
            PasswordHash = user.PasswordHash,
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();

        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(user).UpdateColumns(u => new { u.PasswordHash, u.UpdatedAt }).ExecuteCommandAsync();

        _jwt.RevokeAllForUser(user.Id);
        UserContextService.Invalidate(_cache, user.Id);
        await _audit.WriteAsync(HttpContext, "个人中心", "CHANGE_PASSWORD", user.UserName);
        return Api(new { changed = true, relogin = true });
    }

    public static void ValidatePassword(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length is < 8 or > 32 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
            throw BizException.Invalid("密码长度 8-32 位，且必须包含大小写字母与数字");
    }

    private static readonly Dictionary<string, string> MenuRoutes = new()
    {
        ["menu:user"] = "/system/users",
        ["menu:role"] = "/system/roles",
        ["menu:permission"] = "/system/permissions",
        ["menu:org"] = "/system/orgs",
        ["menu:auditlog"] = "/system/audit-logs",
        ["menu:connector"] = "/data/connectors",
        ["menu:field_mapping"] = "/data/field-mappings",
        ["menu:mdm_mapping"] = "/mdm/mappings",
        ["menu:syncjob"] = "/sync/jobs",
        ["menu:synclog"] = "/sync/batches",
        ["menu:watermark"] = "/sync/watermarks",
        ["menu:standard_order"] = "/data-center/orders",
        ["menu:mdm"] = "/data-center/mdm",
        ["menu:reconcile"] = "/data-center/reconcile",
        ["menu:app"] = "/service/apps"
    };

    private List<object> BuildMenus(List<string> permissions)
    {
        var menuCodes = permissions.Where(p => p.StartsWith("menu:")).ToList();
        var rows = _db.Queryable<SysPermission>()
            .Where(p => menuCodes.Contains(p.PermCode) && !p.IsDeleted)
            .OrderBy(p => p.SortNo)
            .ToList();

        var groups = rows
            .Select(r =>
            {
                var parts = r.ResourcePath.Split('/', StringSplitOptions.TrimEntries);
                return new
                {
                    Row = r,
                    Group = parts.Length > 1 ? parts[0] : parts[0],
                    Label = parts.Length > 1 ? parts[^1] : parts[0],
                    Route = MenuRoutes.GetValueOrDefault(r.PermCode)
                };
            })
            .Where(x => x.Route is not null)
            .GroupBy(x => x.Group)
            .OrderBy(g => g.Min(x => x.Row.SortNo))
            .Select(g => (object)new
            {
                label = g.Key,
                children = g.OrderBy(x => x.Row.SortNo).Select(x => new
                {
                    code = x.Row.PermCode,
                    label = x.Label,
                    path = x.Route
                })
            })
            .ToList();
        return groups;
    }
}
