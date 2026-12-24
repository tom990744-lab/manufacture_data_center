using System.Globalization;
using ClosedXML.Excel;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class PartnerMappingSaveRequest
{
    public string ObjectType { get; set; } = "CUSTOMER";
    public string StdCode { get; set; } = "";
    public string? StdName { get; set; }
    public string? KingdeeCode { get; set; }
    public string? U9Code { get; set; }
    public string MappingType { get; set; } = "1:1";
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string Status { get; set; } = "ACTIVE";
}

[ApiController]
[Route("api/v1/mdm")]
public class MdmController : BaseApiController
{
    private static readonly string[] ObjectTypes = { "MATERIAL", "UNIT", "CUSTOMER", "SUPPLIER", "EMPLOYEE" };
    private readonly ISqlSugarClient _db;
    private readonly AuditService _audit;

    public MdmController(ISqlSugarClient db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet("mappings")]
    [RequirePermission("mdm:view")]
    public async Task<ActionResult> Mappings(string? objectType, string? keyword, bool? conflictOnly,
        int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<MdmPartnerMapping>().Where(m => !m.IsDeleted);
        if (!string.IsNullOrWhiteSpace(objectType)) query = query.Where(m => m.ObjectType == objectType);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(m => m.StdCode.Contains(keyword) || m.StdName!.Contains(keyword)
                                     || m.KingdeeCode!.Contains(keyword) || m.U9Code!.Contains(keyword));

        var total = await query.CountAsync();
        var rows = await query.OrderBy(m => m.ObjectType).OrderBy(m => m.StdCode)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var all = await _db.Queryable<MdmPartnerMapping>().Where(m => !m.IsDeleted).ToListAsync();
        var items = rows.Select(m => new
        {
            id = m.Id,
            objectType = m.ObjectType,
            stdCode = m.StdCode,
            stdName = m.StdName,
            kingdeeCode = m.KingdeeCode,
            u9Code = m.U9Code,
            mappingType = m.MappingType,
            validFrom = m.ValidFrom,
            validTo = m.ValidTo,
            status = m.Status,
            conflict = IsConflict(all, m)
        }).Where(x => conflictOnly != true || x.conflict).ToList();

        return Api(new
        {
            total = total,
            pageIndex = page.PageIndex,
            pageSize = page.PageSize,
            items = items,
            objectTypes = ObjectTypes,
            conflictCount = all.Count(m => IsConflict(all, m))
        });
    }

    [HttpPost("mappings")]
    [RequirePermission("mdm:edit")]
    public async Task<ActionResult> CreateMapping([FromBody] PartnerMappingSaveRequest request)
    {
        await ValidateMappingAsync(request, null);
        var entity = new MdmPartnerMapping
        {
            ObjectType = request.ObjectType,
            StdCode = request.StdCode,
            StdName = request.StdName,
            KingdeeCode = request.KingdeeCode,
            U9Code = request.U9Code,
            MappingType = request.MappingType,
            ValidFrom = (request.ValidFrom ?? DateTime.UtcNow.Date).Date,
            ValidTo = request.ValidTo?.Date,
            Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE",
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await _audit.WriteAsync(HttpContext, "主数据编码映射", "CREATE", $"{request.ObjectType}/{request.StdCode}",
            null, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpPut("mappings/{id:long}")]
    [RequirePermission("mdm:edit")]
    public async Task<ActionResult> UpdateMapping(long id, [FromBody] PartnerMappingSaveRequest request)
    {
        var entity = await _db.Queryable<MdmPartnerMapping>().Where(m => m.Id == id && !m.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("映射不存在");
        await ValidateMappingAsync(request, id);
        var before = Json.Serialize(new { entity.StdCode, entity.KingdeeCode, entity.U9Code, entity.ValidFrom, entity.ValidTo });
        entity.ObjectType = request.ObjectType;
        entity.StdCode = request.StdCode;
        entity.StdName = request.StdName;
        entity.KingdeeCode = request.KingdeeCode;
        entity.U9Code = request.U9Code;
        entity.MappingType = request.MappingType;
        entity.ValidFrom = (request.ValidFrom ?? entity.ValidFrom).Date;
        entity.ValidTo = request.ValidTo?.Date;
        entity.Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE";
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "主数据编码映射", "UPDATE", $"{request.ObjectType}/{request.StdCode}",
            before, Json.Serialize(request));
        return Api(new { id });
    }

    [HttpDelete("mappings/{id:long}")]
    [RequirePermission("mdm:edit")]
    public async Task<ActionResult> DeleteMapping(long id)
    {
        var entity = await _db.Queryable<MdmPartnerMapping>().Where(m => m.Id == id && !m.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("映射不存在");
        entity.IsDeleted = true;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "主数据编码映射", "DELETE", $"{entity.ObjectType}/{entity.StdCode}");
        return Api(new { deleted = true });
    }

    [HttpGet("conflicts")]
    [RequirePermission("mdm:view")]
    public async Task<ActionResult> Conflicts(string? objectType)
    {
        var all = await _db.Queryable<MdmPartnerMapping>().Where(m => !m.IsDeleted).ToListAsync();
        var conflicts = all.Where(m => IsConflict(all, m))
            .Select(m => new
            {
                id = m.Id,
                objectType = m.ObjectType,
                stdCode = m.StdCode,
                stdName = m.StdName,
                kingdeeCode = m.KingdeeCode,
                u9Code = m.U9Code,
                mappingType = m.MappingType,
                validFrom = m.ValidFrom,
                validTo = m.ValidTo,
                message = "同一标准编码在有效期重叠的区间内对应多个来源编码，需人工仲裁"
            })
            .Where(x => objectType is null || x.objectType == objectType)
            .ToList();
        return Api(conflicts);
    }

    [HttpGet("summary")]
    [RequirePermission("mdm:view")]
    public async Task<ActionResult> Summary()
    {
        var mappings = await _db.Queryable<MdmPartnerMapping>().Where(m => !m.IsDeleted).ToListAsync();
        return Api(new
        {
            total = mappings.Count,
            byObjectType = mappings.GroupBy(m => m.ObjectType)
                .Select(g => new { objectType = g.Key, count = g.Count() }),
            conflictCount = mappings.Count(m => IsConflict(mappings, m)),
            materialCount = await _db.Queryable<MdmMaterial>().Where(m => !m.IsDeleted).CountAsync(),
            partnerCount = await _db.Queryable<MdmPartner>().Where(m => !m.IsDeleted).CountAsync(),
            employeeCount = await _db.Queryable<MdmEmployee>().Where(m => !m.IsDeleted).CountAsync()
        });
    }

    [HttpGet("materials")]
    [RequirePermission("mdm:view")]
    public async Task<ActionResult> Materials(string? keyword, long? orgId, string? status,
        int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<MdmMaterial>().Where(m => !m.IsDeleted);
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, m => m.OrgId);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(m => m.StdCode.Contains(keyword) || m.MaterialName.Contains(keyword));
        if (orgId is not null) query = query.Where(m => m.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(m => m.Status == status);

        var total = await query.CountAsync();
        var rows = await query.OrderBy(m => m.StdCode).ToPageListAsync(page.PageIndex, page.PageSize);
        var orgIds = rows.Select(r => r.OrgId).Distinct().ToList();
        var orgs = await _db.Queryable<SysOrg>().Where(o => orgIds.Contains(o.Id)).ToListAsync();
        var items = rows.Select(m => new
        {
            id = m.Id,
            stdCode = m.StdCode,
            materialName = m.MaterialName,
            spec = m.Spec,
            unitCode = m.UnitStdCode,
            materialGroup = m.MaterialGroup,
            taxRate = m.TaxRate,
            orgId = m.OrgId,
            orgName = orgs.FirstOrDefault(o => o.Id == m.OrgId)?.OrgName,
            status = m.Status,
            sourceUpdatedAt = m.SourceUpdatedAt,
            updatedAt = m.UpdatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpGet("partner-master")]
    [RequirePermission("mdm:view")]
    public async Task<ActionResult> PartnerMaster(string? objectType, string? keyword, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<MdmPartner>().Where(p => !p.IsDeleted);
        if (!string.IsNullOrWhiteSpace(objectType)) query = query.Where(p => p.ObjectType == objectType);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(p => p.StdCode.Contains(keyword) || p.PartnerName.Contains(keyword)
                                     || p.CreditCode!.Contains(keyword));
        var total = await query.CountAsync();
        var rows = await query.OrderBy(p => p.ObjectType).OrderBy(p => p.StdCode)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var items = rows.Select(p => new
        {
            id = p.Id,
            objectType = p.ObjectType,
            stdCode = p.StdCode,
            partnerName = p.PartnerName,
            creditCode = p.CreditCode,
            kingdeeCode = p.KingdeeCode,
            u9Code = p.U9Code,
            status = p.Status,
            updatedAt = p.UpdatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    [HttpGet("employees")]
    [RequirePermission("mdm:view")]
    public async Task<ActionResult> Employees(string? keyword, long? orgId, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<MdmEmployee>().Where(e => !e.IsDeleted);
        if (!Ctx.AllOrg)
            query = query.Where(e => e.OrgId != null && Ctx.OrgIds.Contains(e.OrgId!.Value));
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(e => e.EmployeeNo.Contains(keyword) || e.EmployeeName.Contains(keyword));
        if (orgId is not null) query = query.Where(e => e.OrgId == orgId);
        var total = await query.CountAsync();
        var rows = await query.OrderBy(e => e.EmployeeNo).ToPageListAsync(page.PageIndex, page.PageSize);
        var orgIds = rows.Where(r => r.OrgId is not null).Select(r => r.OrgId!.Value).Distinct().ToList();
        var orgs = await _db.Queryable<SysOrg>().Where(o => orgIds.Contains(o.Id)).ToListAsync();
        var items = rows.Select(e => new
        {
            id = e.Id,
            employeeNo = e.EmployeeNo,
            employeeName = e.EmployeeName,
            deptCode = e.DeptCode,
            orgId = e.OrgId,
            orgName = orgs.FirstOrDefault(o => o.Id == e.OrgId)?.OrgName,
            status = e.Status,
            updatedAt = e.UpdatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(items, total, page));
    }

    /// <summary>Excel 批量导入编码映射：逐行校验，返回成功/失败明细。</summary>
    [HttpPost("import")]
    [RequirePermission("mdm:edit")]
    public async Task<ActionResult> Import(IFormFile? file)
    {
        if (file is null || file.Length == 0)
            throw BizException.Invalid("请上传 Excel 文件（.xlsx）");
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw BizException.Invalid("仅支持 .xlsx 格式，请先下载模板");

        var success = 0;
        var skipped = 0;
        var errors = new List<object>();
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();

        var header = new Dictionary<string, int>();
        foreach (var cell in sheet.Row(1).CellsUsed())
            header[cell.GetString().Trim()] = cell.Address.ColumnNumber;

        string? Value(IXLRow row, string name) =>
            header.TryGetValue(name, out var col) ? row.Cell(col).GetString().Trim() : null;

        var existing = await _db.Queryable<MdmPartnerMapping>().Where(m => !m.IsDeleted).ToListAsync();
        var rowNumber = 1;
        foreach (var row in sheet.RowsUsed().Skip(1))
        {
            rowNumber++;
            try
            {
                var objectType = Value(row, "对象类型")?.ToUpperInvariant();
                if (string.IsNullOrEmpty(objectType)) continue;
                if (!ObjectTypes.Contains(objectType))
                    throw new FormatException("对象类型非法（MATERIAL/UNIT/CUSTOMER/SUPPLIER/EMPLOYEE）");

                var request = new PartnerMappingSaveRequest
                {
                    ObjectType = objectType,
                    StdCode = Value(row, "标准编码") ?? "",
                    StdName = Value(row, "标准名称"),
                    KingdeeCode = NullIfEmpty(Value(row, "金蝶编码")),
                    U9Code = NullIfEmpty(Value(row, "用友编码")),
                    MappingType = Value(row, "映射类型") is { Length: > 0 } type ? type : "1:1",
                    ValidFrom = ParseDate(Value(row, "生效日期")) ?? DateTime.UtcNow.Date,
                    ValidTo = ParseDate(Value(row, "失效日期")),
                    Status = Value(row, "状态") is { Length: > 0 } status ? status : "ACTIVE"
                };
                await ValidateMappingAsync(request, null);

                var duplicate = existing.Any(m => m.ObjectType == request.ObjectType
                                                  && m.StdCode == request.StdCode
                                                  && string.Equals(m.KingdeeCode ?? "", request.KingdeeCode ?? "")
                                                  && string.Equals(m.U9Code ?? "", request.U9Code ?? ""));
                if (duplicate)
                {
                    skipped++;
                    continue;
                }

                var entity = new MdmPartnerMapping
                {
                    ObjectType = request.ObjectType,
                    StdCode = request.StdCode,
                    StdName = request.StdName,
                    KingdeeCode = request.KingdeeCode,
                    U9Code = request.U9Code,
                    MappingType = request.MappingType,
                    ValidFrom = (request.ValidFrom ?? DateTime.UtcNow.Date).Date,
                    ValidTo = request.ValidTo?.Date,
                    Status = request.Status == "DISABLED" ? "DISABLED" : "ACTIVE",
                    CreatedBy = Ctx.UserId,
                    UpdatedBy = Ctx.UserId,
                    UpdatedAt = DateTime.UtcNow
                };
                await _db.Insertable(entity).ExecuteCommandAsync();
                existing.Add(entity);
                success++;
            }
            catch (Exception ex)
            {
                errors.Add(new { row = rowNumber, message = ex.Message });
            }
        }

        await _audit.WriteAsync(HttpContext, "主数据编码映射", "IMPORT", file.FileName, null,
            Json.Serialize(new { success, skipped, failed = errors.Count }));
        return Api(new { successCount = success, skipCount = skipped, failCount = errors.Count, errors });
    }

    [HttpGet("template")]
    [RequirePermission("mdm:view")]
    public IActionResult Template()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("编码映射");
        var headers = new[] { "对象类型", "标准编码", "标准名称", "金蝶编码", "用友编码", "映射类型", "生效日期", "失效日期", "状态" };
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Cell(1, i + 1).Style.Font.Bold = true;
        }
        sheet.Cell(2, 1).Value = "CUSTOMER";
        sheet.Cell(2, 2).Value = "C000123";
        sheet.Cell(2, 3).Value = "苏州精工装备有限公司";
        sheet.Cell(2, 4).Value = "KD.CUST.0321";
        sheet.Cell(2, 5).Value = "U9-CUST-0321";
        sheet.Cell(2, 6).Value = "1:1";
        sheet.Cell(2, 7).Value = "2026-01-01";
        sheet.Cell(2, 9).Value = "ACTIVE";
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "编码映射导入模板.xlsx");
    }

    [HttpGet("export")]
    [RequirePermission("mdm:view")]
    public async Task<IActionResult> Export(string? objectType)
    {
        var query = _db.Queryable<MdmPartnerMapping>().Where(m => !m.IsDeleted);
        if (!string.IsNullOrWhiteSpace(objectType)) query = query.Where(m => m.ObjectType == objectType);
        var rows = await query.OrderBy(m => m.ObjectType).OrderBy(m => m.StdCode).Take(5000).ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("对象类型,标准编码,标准名称,金蝶编码,用友编码,映射类型,生效日期,失效日期,状态");
        foreach (var m in rows)
            sb.AppendLine(string.Join(',', new[]
            {
                m.ObjectType, Esc(m.StdCode), Esc(m.StdName), Esc(m.KingdeeCode), Esc(m.U9Code),
                m.MappingType, m.ValidFrom.ToString("yyyy-MM-dd"),
                m.ValidTo?.ToString("yyyy-MM-dd") ?? "", m.Status
            }));

        await _audit.WriteAsync(HttpContext, "主数据编码映射", "EXPORT", objectType ?? "ALL");
        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"编码映射_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    private static string Esc(string? value) =>
        string.IsNullOrEmpty(value) ? "" : "\"" + value.Replace("\"", "\"\"") + "\"";

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.Date
            : null;
    }

    private async Task ValidateMappingAsync(PartnerMappingSaveRequest request, long? id)
    {
        if (!ObjectTypes.Contains(request.ObjectType))
            throw BizException.Invalid("对象类型非法");
        if (string.IsNullOrWhiteSpace(request.StdCode))
            throw BizException.Invalid("标准编码不能为空");
        if (request.MappingType is not ("1:1" or "1:N" or "N:1"))
            throw BizException.Invalid("映射类型仅支持 1:1 / 1:N / N:1");
        if (string.IsNullOrWhiteSpace(request.KingdeeCode) && string.IsNullOrWhiteSpace(request.U9Code))
            throw BizException.Invalid("金蝶编码与用友编码至少填写一个");

        var from = (request.ValidFrom ?? DateTime.UtcNow.Date).Date;
        if (request.ValidTo is not null && request.ValidTo.Value.Date < from)
            throw BizException.Invalid("失效日期不能早于生效日期");

        var overlaps = await _db.Queryable<MdmPartnerMapping>()
            .Where(m => m.ObjectType == request.ObjectType && m.StdCode == request.StdCode
                        && m.Id != (id ?? 0) && !m.IsDeleted && m.Status == "ACTIVE")
            .ToListAsync();
        var conflict = overlaps.Any(m =>
            (m.ValidTo is null || m.ValidTo >= from)
            && m.ValidFrom <= (request.ValidTo?.Date ?? DateTime.MaxValue.Date)
            && ((!string.IsNullOrEmpty(request.KingdeeCode) && m.KingdeeCode == request.KingdeeCode)
                || (!string.IsNullOrEmpty(request.U9Code) && m.U9Code == request.U9Code)));
        if (conflict)
            throw new BizException(ErrorCodes.DataDuplicate,
                "同一来源编码在有效期重叠区间内已存在标准映射，请先关闭旧映射的有效期", 409);
    }

    private static bool IsConflict(List<MdmPartnerMapping> all, MdmPartnerMapping row)
    {
        if (row.Status != "ACTIVE") return false;
        return all.Any(other =>
            other.Id != row.Id
            && other.ObjectType == row.ObjectType
            && other.StdCode == row.StdCode
            && other.Status == "ACTIVE"
            && other.ValidFrom <= (row.ValidTo ?? DateTime.MaxValue.Date)
            && row.ValidFrom <= (other.ValidTo ?? DateTime.MaxValue.Date)
            && ((!string.IsNullOrEmpty(row.KingdeeCode) && other.KingdeeCode == row.KingdeeCode)
                || (!string.IsNullOrEmpty(row.U9Code) && other.U9Code == row.U9Code)));
    }
}
