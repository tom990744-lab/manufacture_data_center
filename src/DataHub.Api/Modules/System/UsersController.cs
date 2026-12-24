using System.Text.RegularExpressions;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class UserSaveRequest
{
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Password { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public long OrgId { get; set; }
    public List<long> RoleIds { get; set; } = new();
    public string Status { get; set; } = "ACTIVE";
}

public class ResetPasswordRequest
{
    public string? Password { get; set; }
}

[ApiController]
[Route("api/v1/users")]
public class UsersController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;
    private readonly AuditService _audit;
    private readonly JwtTokenService _jwt;

    public UsersController(ISqlSugarClient db, IDataCache cache, AuditService audit, JwtTokenService jwt)
    {
        _db = db;
        _cache = cache;
        _audit = audit;
        _jwt = jwt;
    }

    [HttpGet]
    [RequirePermission("user:view")]
    public async Task<ActionResult> List(string? keyword, string? status, long? orgId, long? roleId,
        int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<SysUser>().Where(u => !u.IsDeleted);
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, u => u.OrgId);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(u => u.UserName.Contains(keyword) || u.DisplayName.Contains(keyword));
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(u => u.Status == status);
        if (orgId is not null)
            query = query.Where(u => u.OrgId == orgId);
        if (roleId is not null)
            query = query.Where(u => SqlFunc.Subqueryable<SysUserRole>()
                .Where(ur => ur.UserId == u.Id && ur.RoleId == roleId).Any());

        var total = await query.CountAsync();
        var rows = await query.OrderBy(u => u.CreatedAt, OrderByType.Desc)
            .ToPageListAsync(page.PageIndex, page.PageSize);

        var ids = rows.Select(r => r.Id).ToList();
        var links = ids.Count == 0
            ? new List<SysUserRole>()
            : await _db.Queryable<SysUserRole>().Where(ur => ids.Contains(ur.UserId)).ToListAsync();
        var roleIds = links.Select(l => l.RoleId).Distinct().ToList();
        var roles = roleIds.Count == 0
            ? new List<SysRole>()
            : await _db.Queryable<SysRole>().Where(r => roleIds.Contains(r.Id) && !r.IsDeleted).ToListAsync();
        var orgIds = rows.Select(r => r.OrgId).Distinct().ToList();
        var orgs = await _db.Queryable<SysOrg>().Where(o => orgIds.Contains(o.Id)).ToListAsync();

        var items = rows.Select(u => new
        {
            id = u.Id,
            userName = u.UserName,
            displayName = u.DisplayName,
            email = u.Email,
            phone = u.Phone,
            orgId = u.OrgId,
            orgName = orgs.FirstOrDefault(o => o.Id == u.OrgId)?.OrgName,
            status = u.Status,
            lastLoginAt = u.LastLoginAt,
            createdAt = u.CreatedAt,
            roles = links.Where(l => l.UserId == u.Id)
                .Select(l => roles.FirstOrDefault(r => r.Id == l.RoleId))
                .Where(r => r is not null)
                .Select(r => new { id = r!.Id, roleCode = r.RoleCode, roleName = r.RoleName })
        }).ToList();

        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpPost]
    [RequirePermission("user:edit")]
    public async Task<ActionResult> Create([FromBody] UserSaveRequest request)
    {
        ValidateUserName(request.UserName);
        AuthController.ValidatePassword(request.Password ?? "");
        if (string.IsNullOrWhiteSpace(request.DisplayName))
            throw BizException.Invalid("显示姓名不能为空");
        if (request.RoleIds.Count == 0)
            throw BizException.Invalid("至少选择 1 个角色");

        var exists = await _db.Queryable<SysUser>().Where(u => u.UserName == request.UserName).AnyAsync();
        if (exists) throw new BizException(ErrorCodes.DataDuplicate, "账号已存在", 409);

        var org = await _db.Queryable<SysOrg>().Where(o => o.Id == request.OrgId && !o.IsDeleted).FirstAsync()
                  ?? throw BizException.Invalid("所属组织不存在");
        if (!Ctx.CanAccess(org.Id)) throw BizException.Denied("仅可选择当前操作人数据范围内的组织");

        var roles = await _db.Queryable<SysRole>().Where(r => request.RoleIds.Contains(r.Id) && !r.IsDeleted).ToListAsync();
        if (roles.Count != request.RoleIds.Count) throw BizException.Invalid("存在无效角色");

        var entity = new SysUser
        {
            UserName = request.UserName,
            DisplayName = request.DisplayName,
            PasswordHash = PasswordHasher.Hash(request.Password!),
            Email = request.Email,
            Phone = request.Phone,
            OrgId = request.OrgId,
            Status = request.Status is "DISABLED" ? "DISABLED" : "ACTIVE",
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        foreach (var roleId in request.RoleIds)
            await _db.Insertable(new SysUserRole { UserId = id, RoleId = roleId, GrantBy = Ctx.UserId }).ExecuteCommandAsync();

        await _audit.WriteAsync(HttpContext, "用户管理", "CREATE", request.UserName, null,
            Json.Serialize(new { request.UserName, request.DisplayName, request.OrgId, request.RoleIds }));
        return Api(new { id });
    }

    [HttpPut("{id:long}")]
    [RequirePermission("user:edit")]
    public async Task<ActionResult> Update(long id, [FromBody] UserSaveRequest request)
    {
        var user = await _db.Queryable<SysUser>().Where(u => u.Id == id && !u.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("用户不存在");
        var isSelf = user.Id == Ctx.UserId;
        if (isSelf && request.Status == "DISABLED")
            throw new BizException(ErrorCodes.PermSelfDeny, "禁止停用自己的账号，请由另一名系统管理员操作", 403);

        var before = Json.Serialize(new { user.UserName, user.DisplayName, user.OrgId, user.Status });
        if (request.RoleIds.Count == 0) throw BizException.Invalid("至少选择 1 个角色");

        var adminRoleIds = await _db.Queryable<SysRole>()
            .Where(r => r.RoleCode == "sys_admin" && !r.IsDeleted).Select(r => r.Id).ToListAsync();
        if (isSelf && adminRoleIds.Count > 0 && !request.RoleIds.Intersect(adminRoleIds).Any())
            throw new BizException(ErrorCodes.PermSelfDeny, "禁止移除自身的系统管理员角色", 403);

        user.DisplayName = request.DisplayName;
        user.Email = request.Email;
        user.Phone = request.Phone;
        user.OrgId = request.OrgId;
        user.Status = request.Status is "DISABLED" ? "DISABLED" : "ACTIVE";
        user.UpdatedBy = Ctx.UserId;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(user).ExecuteCommandAsync();

        await _db.Deleteable<SysUserRole>().Where(ur => ur.UserId == id).ExecuteCommandAsync();
        foreach (var roleId in request.RoleIds)
            await _db.Insertable(new SysUserRole { UserId = id, RoleId = roleId, GrantBy = Ctx.UserId }).ExecuteCommandAsync();

        UserContextService.Invalidate(_cache, id);
        if (user.Status == "DISABLED") _jwt.RevokeAllForUser(id);
        await _audit.WriteAsync(HttpContext, "用户管理", "UPDATE", user.UserName, before,
            Json.Serialize(new { user.DisplayName, user.OrgId, user.Status, request.RoleIds }));
        return Api(new { id });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("user:delete")]
    public async Task<ActionResult> Delete(long id)
    {
        var user = await _db.Queryable<SysUser>().Where(u => u.Id == id && !u.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("用户不存在");
        if (user.Id == Ctx.UserId)
            throw new BizException(ErrorCodes.PermSelfDeny, "禁止删除自己的账号", 403);
        if (user.UserName == "admin")
            throw new BizException(ErrorCodes.PermSelfDeny, "内置管理员账号不可删除", 403);

        var hasAudit = await _db.Queryable<SysAuditLog>().Where(l => l.OperatorId == id).AnyAsync();
        if (hasAudit)
            throw BizException.Invalid("该用户存在审计记录，不允许物理删除，请使用停用");

        user.IsDeleted = true;
        user.UpdatedBy = Ctx.UserId;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(user).ExecuteCommandAsync();
        UserContextService.Invalidate(_cache, id);
        _jwt.RevokeAllForUser(id);
        await _audit.WriteAsync(HttpContext, "用户管理", "DELETE", user.UserName);
        return Api(new { deleted = true });
    }

    [HttpPost("{id:long}/reset-password")]
    [RequirePermission("user:edit")]
    public async Task<ActionResult> ResetPassword(long id, [FromBody] ResetPasswordRequest? request)
    {
        var user = await _db.Queryable<SysUser>().Where(u => u.Id == id && !u.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("用户不存在");
        var password = string.IsNullOrWhiteSpace(request?.Password)
            ? "Dh@" + Guid.NewGuid().ToString("N")[..8] + "a1"
            : request!.Password!;
        AuthController.ValidatePassword(password);

        await _db.Insertable(new SysPasswordHistory
        {
            UserId = user.Id,
            PasswordHash = user.PasswordHash,
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();
        user.PasswordHash = PasswordHasher.Hash(password);
        user.FailedAttempts = 0;
        user.UpdatedBy = Ctx.UserId;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(user).ExecuteCommandAsync();
        _jwt.RevokeAllForUser(user.Id);
        UserContextService.Invalidate(_cache, id);
        await _audit.WriteAsync(HttpContext, "用户管理", "RESET_PASSWORD", user.UserName);
        return Api(new { password, forceChange = true });
    }

    [HttpGet("options")]
    public async Task<ActionResult> Options()
    {
        var query = _db.Queryable<SysUser>().Where(u => !u.IsDeleted && u.Status == "ACTIVE");
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, u => u.OrgId);
        var rows = await query.OrderBy(u => u.UserName).Select(u => new { u.Id, u.UserName, u.DisplayName }).ToListAsync();
        return Api(rows);
    }

    private static void ValidateUserName(string userName)
    {
        if (!Regex.IsMatch(userName ?? "", "^[A-Za-z0-9_.]{4,32}$"))
            throw BizException.Invalid("账号需为 4-32 位字母、数字、下划线或点");
    }
}
