using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

[ApiController]
[Route("api/v1/standard-orders")]
public class StandardOrdersController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly AuditService _audit;

    public StandardOrdersController(ISqlSugarClient db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("standarddata:view")]
    public async Task<ActionResult> List(string? billType, string? billNo, string? sourceSystem,
        string? sourceOrderNo, string? partnerCode, long? orgId, string? status, string? batchNo,
        string? period, DateTime? from, DateTime? to, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<DwdStandardOrder>().Where(o => !o.IsDeleted);
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, o => o.OrgId);
        if (!string.IsNullOrWhiteSpace(billType)) query = query.Where(o => o.BillType == billType);
        if (!string.IsNullOrWhiteSpace(billNo))
            query = query.Where(o => o.BillNo.Contains(billNo) || o.SourceBillNo.Contains(billNo));
        if (!string.IsNullOrWhiteSpace(sourceSystem)) query = query.Where(o => o.SourceSystem == sourceSystem);
        if (!string.IsNullOrWhiteSpace(sourceOrderNo)) query = query.Where(o => o.SourceOrderNo == sourceOrderNo);
        if (!string.IsNullOrWhiteSpace(partnerCode)) query = query.Where(o => o.PartnerStdCode == partnerCode);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(batchNo)) query = query.Where(o => o.BatchNo == batchNo);
        if (!string.IsNullOrWhiteSpace(period)) query = query.Where(o => o.Period == period);
        if (orgId is not null) query = query.Where(o => o.OrgId == orgId);
        if (from is not null) query = query.Where(o => o.UpdatedAt >= from);
        if (to is not null) query = query.Where(o => o.UpdatedAt <= to);

        var total = await query.CountAsync();
        var rows = await query.OrderBy(o => o.UpdatedAt, OrderByType.Desc)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var orgIds = rows.Select(r => r.OrgId).Distinct().ToList();
        var orgs = await _db.Queryable<SysOrg>().Where(o => orgIds.Contains(o.Id)).ToListAsync();
        var orderIds = rows.Select(r => r.Id).ToList();
        var items = orderIds.Count == 0 ? new List<DwdStandardOrderItem>()
            : await _db.Queryable<DwdStandardOrderItem>().Where(i => orderIds.Contains(i.OrderId)).ToListAsync();

        var list = rows.Select(o => new
        {
            id = o.Id,
            batchNo = o.BatchNo,
            sourceSystem = o.SourceSystem,
            sourceBillNo = o.SourceBillNo,
            sourceOrderNo = o.SourceOrderNo,
            billType = o.BillType,
            billNo = o.BillNo,
            orgId = o.OrgId,
            orgName = orgs.FirstOrDefault(g => g.Id == o.OrgId)?.OrgName,
            partnerStdCode = o.PartnerStdCode,
            amount = Json.Money(o.Amount),
            currency = o.Currency,
            status = o.Status,
            period = o.Period,
            syncFlag = o.SyncFlag,
            itemCount = items.Count(i => i.OrderId == o.Id),
            updatedAt = o.UpdatedAt
        }).ToList();
        return Api(PagedResult<object>.Of(list, total, page));
    }

    [HttpGet("{id:long}")]
    [RequirePermission("standarddata:view")]
    public async Task<ActionResult> Detail(long id)
    {
        var order = await _db.Queryable<DwdStandardOrder>().Where(o => o.Id == id && !o.IsDeleted).FirstAsync()
                    ?? throw BizException.NotFound("标准单据不存在");
        if (!Ctx.CanAccess(order.OrgId)) throw BizException.Denied("数据范围越权");

        var org = await _db.Queryable<SysOrg>().Where(o => o.Id == order.OrgId).FirstAsync();
        var items = await _db.Queryable<DwdStandardOrderItem>()
            .Where(i => i.OrderId == id).OrderBy(i => i.LineNo).ToListAsync();
        return Api(new
        {
            id = order.Id,
            batchNo = order.BatchNo,
            sourceSystem = order.SourceSystem,
            sourceBillNo = order.SourceBillNo,
            sourceOrderNo = order.SourceOrderNo,
            billType = order.BillType,
            billNo = order.BillNo,
            orgId = order.OrgId,
            orgName = org?.OrgName,
            partnerStdCode = order.PartnerStdCode,
            amount = Json.Money(order.Amount),
            currency = order.Currency,
            status = order.Status,
            period = order.Period,
            syncFlag = order.SyncFlag,
            idempotentKey = order.IdempotentKey,
            updatedAt = order.UpdatedAt,
            createdAt = order.CreatedAt,
            items = items.Select(i => new
            {
                lineNo = i.LineNo,
                materialStdCode = i.MaterialStdCode,
                qty = Json.Money(i.Qty),
                unitCode = i.UnitCode,
                price = i.Price is null ? null : Json.Money(i.Price.Value),
                amount = i.Amount is null ? null : Json.Money(i.Amount.Value),
                taxAmount = i.TaxAmount is null ? null : Json.Money(i.TaxAmount.Value)
            })
        });
    }

    [HttpGet("{id:long}/raw")]
    [RequirePermission("standarddata:view")]
    public async Task<ActionResult> Raw(long id)
    {
        var order = await _db.Queryable<DwdStandardOrder>().Where(o => o.Id == id && !o.IsDeleted).FirstAsync()
                    ?? throw BizException.NotFound("标准单据不存在");
        if (!Ctx.CanAccess(order.OrgId)) throw BizException.Denied("数据范围越权");

        var messages = await _db.Queryable<OdsRawMessage>()
            .Where(m => m.IdempotentKey == order.IdempotentKey || m.IdempotentKey!.StartsWith(order.IdempotentKey))
            .OrderBy(m => m.ReceivedAt, OrderByType.Desc)
            .Take(10).ToListAsync();
        return Api(new
        {
            idempotentKey = order.IdempotentKey,
            messages = messages.Select(m => new
            {
                batchNo = m.BatchNo,
                sourceSystem = m.SourceSystem,
                businessObject = m.BusinessObject,
                payloadHash = m.PayloadHash,
                receivedAt = m.ReceivedAt,
                payload = Json.Deserialize<object>(m.Payload)
            })
        });
    }

    [HttpGet("export")]
    [RequirePermission("standarddata:export")]
    public async Task<IActionResult> Export(string? billType, string? sourceSystem, string? status,
        string? batchNo, string? period, DateTime? from, DateTime? to)
    {
        var query = _db.Queryable<DwdStandardOrder>().Where(o => !o.IsDeleted);
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, o => o.OrgId);
        if (!string.IsNullOrWhiteSpace(billType)) query = query.Where(o => o.BillType == billType);
        if (!string.IsNullOrWhiteSpace(sourceSystem)) query = query.Where(o => o.SourceSystem == sourceSystem);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(batchNo)) query = query.Where(o => o.BatchNo == batchNo);
        if (!string.IsNullOrWhiteSpace(period)) query = query.Where(o => o.Period == period);
        if (from is not null) query = query.Where(o => o.UpdatedAt >= from);
        if (to is not null) query = query.Where(o => o.UpdatedAt <= to);
        var rows = await query.OrderBy(o => o.UpdatedAt, OrderByType.Desc).Take(5000).ToListAsync();
        var orgs = await _db.Queryable<SysOrg>().ToListAsync();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("批次号,来源系统,来源单号,单据类型,标准单号,组织,往来单位,金额,币种,状态,期间,更新时间");
        foreach (var o in rows)
            sb.AppendLine(string.Join(',', new[]
            {
                o.BatchNo, o.SourceSystem, Esc(o.SourceBillNo), o.BillType, Esc(o.BillNo),
                Esc(orgs.FirstOrDefault(g => g.Id == o.OrgId)?.OrgName ?? o.OrgId.ToString()),
                Esc(o.PartnerStdCode), Json.Money(o.Amount), o.Currency, o.Status, o.Period ?? "",
                o.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss")
            }));

        await _audit.WriteAsync(HttpContext, "标准单据", "EXPORT", billType ?? "ALL", null,
            Json.Serialize(new { count = rows.Count }));
        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"标准单据_{DateTime.Now:yyyyMMddHHmmss}.csv");
    }

    private static string Esc(string? value) =>
        string.IsNullOrEmpty(value) ? "" : "\"" + value.Replace("\"", "\"\"") + "\"";
}
