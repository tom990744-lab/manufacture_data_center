using System.Text.RegularExpressions;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class RoleSaveRequest
{
    public string RoleCode { get; set; } = "";
    public string RoleName { get; set; } = "";
    public string RoleType { get; set; } = "BUSINESS";
    public string? Remark { get; set; }
}

public class RolePermissionsRequest
{
    public List<long> PermissionIds { get; set; } = new();
}

public class DataScopeRequest
{
    public string ScopeType { get; set; } = "SELF";
    public List<long> OrgIds { get; set; } = new();
    public List<long> FactoryIds { get; set; } = new();
}

[ApiController]
[Route("api/v1/roles")]
public class RolesController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;
    private readonly AuditService _audit;

    public RolesController(ISqlSugarClient db, IDataCache cache, AuditService audit)
    {
        _db = db;
        _cache = cache;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("role:view")]
    public async Task<ActionResult> List(string? keyword, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize ?? 200);
        var query = _db.Queryable<SysRole>().Where(r => !r.IsDeleted);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(r => r.RoleCode.Contains(keyword) || r.RoleName.Contains(keyword));
        var total = await query.CountAsync();
        var roles = await query.OrderBy(r => r.Id).ToPageListAsync(page.PageIndex, page.PageSize);

        var roleIds = roles.Select(r => r.Id).ToList();
        var links = roleIds.Count == 0 ? new List<SysUserRole>()
            : await _db.Queryable<SysUserRole>().Where(ur => roleIds.Contains(ur.RoleId)).ToListAsync();
        var permLinks = roleIds.Count == 0 ? new List<SysRolePermission>()
            : await _db.Queryable<SysRolePermission>().Where(rp => roleIds.Contains(rp.RoleId)).ToListAsync();
        var scopes = roleIds.Count == 0 ? new List<SysDataScope>()
            : await _db.Queryable<SysDataScope>().Where(s => roleIds.Contains(s.RoleId) && !s.IsDeleted).ToListAsync();

        var items = roles.Select(r => new
        {
            id = r.Id,
            roleCode = r.RoleCode,
            roleName = r.RoleName,
            roleType = r.RoleType,
            isBuiltIn = r.IsBuiltIn,
            remark = r.Remark,
            userCount = links.Count(l => l.RoleId == r.Id),
            permissionCount = permLinks.Count(p => p.RoleId == r.Id),
            scopeType = scopes.FirstOrDefault(s => s.RoleId == r.Id)?.ScopeType,
            updatedAt = r.UpdatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpPost]
    [RequirePermission("role:edit")]
    public async Task<ActionResult> Create([FromBody] RoleSaveRequest request)
    {
        if (!Regex.IsMatch(request.RoleCode ?? "", "^[a-z][a-z0-9_]{2,63}$"))
            throw BizException.Invalid("角色编码需为小写字母开头的小写下划线格式");
        if (string.IsNullOrWhiteSpace(request.RoleName))
            throw BizException.Invalid("角色名称不能为空");
        if (await _db.Queryable<SysRole>().Where(r => r.RoleCode == request.RoleCode).AnyAsync())
            throw new BizException(ErrorCodes.DataDuplicate, "角色编码已存在", 409);

        var entity = new SysRole
        {
            RoleCode = request.RoleCode,
            RoleName = request.RoleName,
            RoleType = request.RoleType is "ADMIN" or "BUSINESS" or "AUDIT" or "SERVICE" ? request.RoleType : "BUSINESS",
            IsBuiltIn = false,
            Remark = request.Remark,
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await _db.Insertable(new SysDataScope
        {
            RoleId = id,
            ScopeType = "SELF",
            OrgIds = "[]",
            FactoryIds = "[]",
            UpdatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "角色管理", "CREATE", request.RoleCode, null, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpPut("{id:long}")]
    [RequirePermission("role:edit")]
    public async Task<ActionResult> Update(long id, [FromBody] RoleSaveRequest request)
    {
        var role = await _db.Queryable<SysRole>().Where(r => r.Id == id && !r.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("角色不存在");
        var before = Json.Serialize(new { role.RoleName, role.RoleType, role.Remark });
        if (!role.IsBuiltIn && !string.Equals(role.RoleCode, request.RoleCode, StringComparison.OrdinalIgnoreCase))
        {
            if (!Regex.IsMatch(request.RoleCode ?? "", "^[a-z][a-z0-9_]{2,63}$"))
                throw BizException.Invalid("角色编码需为小写字母开头的小写下划线格式");
            if (await _db.Queryable<SysRole>().Where(r => r.RoleCode == request.RoleCode && r.Id != id).AnyAsync())
                throw new BizException(ErrorCodes.DataDuplicate, "角色编码已存在", 409);
            role.RoleCode = request.RoleCode;
        }
        role.RoleName = request.RoleName;
        role.RoleType = request.RoleType is "ADMIN" or "BUSINESS" or "AUDIT" or "SERVICE" ? request.RoleType : role.RoleType;
        role.Remark = request.Remark;
        role.UpdatedBy = Ctx.UserId;
        role.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(role).ExecuteCommandAsync();
        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "角色管理", "UPDATE", role.RoleCode, before, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("role:delete")]
    public async Task<ActionResult> Delete(long id)
    {
        var role = await _db.Queryable<SysRole>().Where(r => r.Id == id && !r.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("角色不存在");
        if (role.IsBuiltIn)
            throw BizException.Invalid("内置角色不可删除");
        var bound = await _db.Queryable<SysUserRole>().Where(ur => ur.RoleId == id).AnyAsync();
        if (bound)
            throw BizException.Invalid("该角色仍有用户绑定，请先解除关联");

        role.IsDeleted = true;
        role.UpdatedBy = Ctx.UserId;
        role.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(role).ExecuteCommandAsync();
        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "角色管理", "DELETE", role.RoleCode);
        return Api(new { deleted = true });
    }

    [HttpGet("{id:long}/permissions")]
    [RequirePermission("role:view")]
    public async Task<ActionResult> Permissions(long id)
    {
        var ids = await _db.Queryable<SysRolePermission>().Where(rp => rp.RoleId == id)
            .Select(rp => rp.PermissionId).ToListAsync();
        return Api(new { permissionIds = ids });
    }

    [HttpPut("{id:long}/permissions")]
    [RequirePermission("role:edit")]
    public async Task<ActionResult> SavePermissions(long id, [FromBody] RolePermissionsRequest request)
    {
        var role = await _db.Queryable<SysRole>().Where(r => r.Id == id && !r.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("角色不存在");
        var validIds = await _db.Queryable<SysPermission>()
            .Where(p => request.PermissionIds.Contains(p.Id) && !p.IsDeleted)
            .Select(p => p.Id).ToListAsync();

        await _db.Deleteable<SysRolePermission>().Where(rp => rp.RoleId == id).ExecuteCommandAsync();
        foreach (var permissionId in validIds.Distinct())
            await _db.Insertable(new SysRolePermission { RoleId = id, PermissionId = permissionId }).ExecuteCommandAsync();

        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "角色管理", "GRANT", role.RoleCode, null,
            Json.Serialize(new { permissionIds = validIds }));
        return Api(new { permissionIds = validIds });
    }

    [HttpGet("{id:long}/data-scope")]
    [RequirePermission("role:view")]
    public async Task<ActionResult> GetScope(long id)
    {
        var scope = await _db.Queryable<SysDataScope>().Where(s => s.RoleId == id && !s.IsDeleted).FirstAsync();
        return Api(new
        {
            scopeType = scope?.ScopeType ?? "SELF",
            orgIds = Json.ToLongList(scope?.OrgIds),
            factoryIds = Json.ToLongList(scope?.FactoryIds)
        });
    }

    [HttpPut("{id:long}/data-scope")]
    [RequirePermission("role:edit")]
    public async Task<ActionResult> SaveScope(long id, [FromBody] DataScopeRequest request)
    {
        var role = await _db.Queryable<SysRole>().Where(r => r.Id == id && !r.IsDeleted).FirstAsync()
                   ?? throw BizException.NotFound("角色不存在");
        if (request.ScopeType is not ("ALL" or "SELF_AND_CHILD" or "SELF" or "CUSTOM"))
            throw BizException.Invalid("数据范围类型非法");
        if (request.ScopeType == "CUSTOM" && request.OrgIds.Count == 0)
            throw BizException.Invalid("自定义数据范围至少选择 1 个组织");
        if (request.ScopeType != "CUSTOM" && (request.OrgIds.Count > 0 || request.FactoryIds.Count > 0))
            throw BizException.Invalid("非自定义范围不允许指定组织集合");

        var scope = await _db.Queryable<SysDataScope>().Where(s => s.RoleId == id).FirstAsync();
        var isNew = scope is null;
        scope ??= new SysDataScope { RoleId = id };
        scope.ScopeType = request.ScopeType;
        scope.OrgIds = Json.Serialize(request.OrgIds);
        scope.FactoryIds = Json.Serialize(request.FactoryIds);
        scope.IsDeleted = false;
        scope.UpdatedBy = Ctx.UserId;
        scope.UpdatedAt = DateTime.UtcNow;
        if (isNew) await _db.Insertable(scope).ExecuteCommandAsync();
        else await _db.Updateable(scope).ExecuteCommandAsync();

        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "角色管理", "DATA_SCOPE", role.RoleCode, null, Json.Serialize(request));
        return Api(new { saved = true });
    }
}

[ApiController]
[Route("api/v1/permissions")]
public class PermissionsController : BaseApiController
{
    private readonly ISqlSugarClient _db;

    public PermissionsController(ISqlSugarClient db) => _db = db;

    [HttpGet]
    [RequirePermission("permission:view")]
    public async Task<ActionResult> Tree()
    {
        var rows = await _db.Queryable<SysPermission>()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.SortNo).ToListAsync();
        var modules = rows
            .GroupBy(r => r.PermCode.Split(':')[0])
            .Select(g => new
            {
                module = g.Key,
                items = g.Select(p => new
                {
                    id = p.Id,
                    permCode = p.PermCode,
                    permType = p.PermType,
                    resourcePath = p.ResourcePath,
                    sortNo = p.SortNo
                })
            }).ToList();
        return Api(new { total = rows.Count, modules = modules, items = rows });
    }
}
