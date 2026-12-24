using System.Text.RegularExpressions;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class OrgSaveRequest
{
    public string OrgCode { get; set; } = "";
    public string OrgName { get; set; } = "";
    public string OrgType { get; set; } = "DEPT";
    public long? ParentId { get; set; }
    public string? KingdeeOrgId { get; set; }
    public string? U9OrgId { get; set; }
    public string Status { get; set; } = "ACTIVE";
}

[ApiController]
[Route("api/v1/orgs")]
public class OrgsController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly IDataCache _cache;
    private readonly AuditService _audit;

    public OrgsController(ISqlSugarClient db, IDataCache cache, AuditService audit)
    {
        _db = db;
        _cache = cache;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("org:view")]
    public async Task<ActionResult> Tree()
    {
        var rows = await _db.Queryable<SysOrg>().Where(o => !o.IsDeleted).OrderBy(o => o.Id).ToListAsync();
        var items = rows.Select(o => new
        {
            id = o.Id,
            orgCode = o.OrgCode,
            orgName = o.OrgName,
            orgType = o.OrgType,
            parentId = o.ParentId,
            kingdeeOrgId = o.KingdeeOrgId,
            u9OrgId = o.U9OrgId,
            status = o.Status,
            updatedAt = o.UpdatedAt,
            children = BuildChildren(rows, o.Id)
        }).ToList();
        var roots = items.Where(i => i.parentId is null).ToList();
        return Api(new { total = rows.Count, tree = roots, flat = rows.Select(o => new
        {
            id = o.Id,
            orgCode = o.OrgCode,
            orgName = o.OrgName,
            orgType = o.OrgType,
            parentId = o.ParentId,
            kingdeeOrgId = o.KingdeeOrgId,
            u9OrgId = o.U9OrgId,
            status = o.Status
        }) });
    }

    private static List<object> BuildChildren(List<SysOrg> all, long parentId)
    {
        return all.Where(o => o.ParentId == parentId).Select(o => (object)new
        {
            id = o.Id,
            orgCode = o.OrgCode,
            orgName = o.OrgName,
            orgType = o.OrgType,
            parentId = o.ParentId,
            kingdeeOrgId = o.KingdeeOrgId,
            u9OrgId = o.U9OrgId,
            status = o.Status,
            updatedAt = o.UpdatedAt,
            children = BuildChildren(all, o.Id)
        }).ToList();
    }

    [HttpPost]
    [RequirePermission("org:edit")]
    public async Task<ActionResult> Create([FromBody] OrgSaveRequest request)
    {
        Validate(request);
        if (await _db.Queryable<SysOrg>().Where(o => o.OrgCode == request.OrgCode && !o.IsDeleted).AnyAsync())
            throw new BizException(ErrorCodes.DataDuplicate, "组织编码已存在", 409);

        if (request.ParentId is not null)
        {
            var parent = await _db.Queryable<SysOrg>()
                .Where(o => o.Id == request.ParentId && !o.IsDeleted).FirstAsync()
                ?? throw BizException.Invalid("上级组织不存在");
            if (!Ctx.CanAccess(parent.Id)) throw BizException.Denied("仅可在数据范围内创建下级组织");
        }

        var entity = new SysOrg
        {
            OrgCode = request.OrgCode,
            OrgName = request.OrgName,
            OrgType = request.OrgType,
            ParentId = request.ParentId,
            KingdeeOrgId = request.KingdeeOrgId,
            U9OrgId = request.U9OrgId,
            Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE",
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "组织管理", "CREATE", request.OrgCode, null, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpPut("{id:long}")]
    [RequirePermission("org:edit")]
    public async Task<ActionResult> Update(long id, [FromBody] OrgSaveRequest request)
    {
        var org = await _db.Queryable<SysOrg>().Where(o => o.Id == id && !o.IsDeleted).FirstAsync()
                  ?? throw BizException.NotFound("组织不存在");
        if (!Ctx.CanAccess(org.Id)) throw BizException.Denied("无权维护数据范围外的组织");
        Validate(request);
        if (request.ParentId == id)
            throw BizException.Invalid("上级组织不能为自身");

        var before = Json.Serialize(new { org.OrgName, org.OrgType, org.ParentId, org.KingdeeOrgId, org.U9OrgId, org.Status });
        org.OrgName = request.OrgName;
        org.OrgType = request.OrgType;
        org.ParentId = request.ParentId;
        org.KingdeeOrgId = request.KingdeeOrgId;
        org.U9OrgId = request.U9OrgId;
        org.Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE";
        org.UpdatedBy = Ctx.UserId;
        org.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(org).ExecuteCommandAsync();
        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "组织管理", "UPDATE", org.OrgCode, before, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpDelete("{id:long}")]
    [RequirePermission("org:edit")]
    public async Task<ActionResult> Delete(long id)
    {
        var org = await _db.Queryable<SysOrg>().Where(o => o.Id == id && !o.IsDeleted).FirstAsync()
                  ?? throw BizException.NotFound("组织不存在");
        if (await _db.Queryable<SysOrg>().Where(o => o.ParentId == id && !o.IsDeleted).AnyAsync())
            throw BizException.Invalid("存在下级组织，不允许删除");
        if (await _db.Queryable<SysUser>().Where(u => u.OrgId == id && !u.IsDeleted).AnyAsync())
            throw BizException.Invalid("组织下仍有用户，不允许删除");
        if (await _db.Queryable<DwdStandardOrder>().Where(o => o.OrgId == id && !o.IsDeleted).AnyAsync())
            throw BizException.Invalid("组织已关联标准单据，不允许删除");
        if (await _db.Queryable<MdmMaterial>().Where(m => m.OrgId == id && !m.IsDeleted).AnyAsync())
            throw BizException.Invalid("组织已关联物料主数据，不允许删除");

        org.IsDeleted = true;
        org.UpdatedBy = Ctx.UserId;
        org.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(org).ExecuteCommandAsync();
        UserContextService.InvalidateRole(_cache);
        await _audit.WriteAsync(HttpContext, "组织管理", "DELETE", org.OrgCode);
        return Api(new { deleted = true });
    }

    private static void Validate(OrgSaveRequest request)
    {
        if (!Regex.IsMatch(request.OrgCode ?? "", "^[A-Z0-9-]{2,64}$"))
            throw BizException.Invalid("组织编码需为大写字母、数字与中划线组合");
        if (string.IsNullOrWhiteSpace(request.OrgName))
            throw BizException.Invalid("组织名称不能为空");
        if (request.OrgType is not ("LEGAL" or "FACTORY" or "DEPT"))
            throw BizException.Invalid("组织类型非法");
    }
}

[ApiController]
[Route("api/v1/audit-logs")]
public class AuditLogsController : BaseApiController
{
    private readonly ISqlSugarClient _db;

    public AuditLogsController(ISqlSugarClient db) => _db = db;

    [HttpGet]
    [RequirePermission("auditlog:view")]
    public async Task<ActionResult> List(string? keyword, string? module, string? action, string? result,
        string? traceId, DateTime? from, DateTime? to, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<SysAuditLog>();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(l => l.OperatorName!.Contains(keyword) || l.TargetKey!.Contains(keyword));
        if (!string.IsNullOrWhiteSpace(module)) query = query.Where(l => l.Module == module);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(l => l.Action == action);
        if (!string.IsNullOrWhiteSpace(result)) query = query.Where(l => l.Result == result);
        if (!string.IsNullOrWhiteSpace(traceId)) query = query.Where(l => l.TraceId == traceId);
        if (from is not null) query = query.Where(l => l.CreatedAt >= from);
        if (to is not null) query = query.Where(l => l.CreatedAt <= to);

        var total = await query.CountAsync();
        var rows = await query.OrderBy(l => l.CreatedAt, OrderByType.Desc)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var modules = await _db.Queryable<SysAuditLog>().GroupBy(l => l.Module)
            .Select(l => new { l.Module }).ToListAsync();
        var actions = await _db.Queryable<SysAuditLog>().GroupBy(l => l.Action)
            .Select(l => new { l.Action }).ToListAsync();

        return Api(new
        {
            total = total,
            pageIndex = page.PageIndex,
            pageSize = page.PageSize,
            items = rows.Select(l => new
            {
                id = l.Id,
                operatorId = l.OperatorId,
                operatorName = l.OperatorName,
                operatorIp = l.OperatorIp,
                module = l.Module,
                action = l.Action,
                targetKey = l.TargetKey,
                result = l.Result,
                traceId = l.TraceId,
                createdAt = l.CreatedAt
            }),
            modules = modules.Select(m => m.Module),
            actions = actions.Select(a => a.Action)
        });
    }

    [HttpGet("{id:long}")]
    [RequirePermission("auditlog:view")]
    public async Task<ActionResult> Detail(long id)
    {
        var log = await _db.Queryable<SysAuditLog>().Where(l => l.Id == id).FirstAsync()
                  ?? throw BizException.NotFound("审计日志不存在");
        return Api(log);
    }

    [HttpGet("export")]
    [RequirePermission("auditlog:export")]
    public async Task<IActionResult> Export(string? module, string? action, string? result,
        string? keyword, DateTime? from, DateTime? to)
    {
        var query = _db.Queryable<SysAuditLog>();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(l => l.OperatorName!.Contains(keyword) || l.TargetKey!.Contains(keyword));
        if (!string.IsNullOrWhiteSpace(module)) query = query.Where(l => l.Module == module);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(l => l.Action == action);
        if (!string.IsNullOrWhiteSpace(result)) query = query.Where(l => l.Result == result);
        if (from is not null) query = query.Where(l => l.CreatedAt >= from);
        if (to is not null) query = query.Where(l => l.CreatedAt <= to);
        var rows = await query.OrderBy(l => l.CreatedAt, OrderByType.Desc).Take(5000).ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("时间,操作人,IP,模块,动作,目标对象,结果,traceId");
        foreach (var l in rows)
            sb.AppendLine($"{l.CreatedAt:yyyy-MM-dd HH:mm:ss},{Escape(l.OperatorName)},{Escape(l.OperatorIp)}," +
                          $"{Escape(l.Module)},{Escape(l.Action)},{Escape(l.TargetKey)},{Escape(l.Result)},{Escape(l.TraceId)}");

        await _db.Insertable(new SysAuditLog
        {
            OperatorId = Ctx.UserId,
            OperatorName = Ctx.DisplayName,
            OperatorIp = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Module = "审计日志",
            Action = "EXPORT",
            Result = "SUCCESS",
            TraceId = TraceId,
            CreatedAt = DateTime.UtcNow
        }).ExecuteCommandAsync();

        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"审计日志_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    private static string Escape(string? value) =>
        string.IsNullOrEmpty(value) ? "" : "\"" + value.Replace("\"", "\"\"") + "\"";
}
