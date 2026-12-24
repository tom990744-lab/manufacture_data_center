using ClosedXML.Excel;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using DataHub.Api.Sync;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

[ApiController]
[Route("api/v1/reconciliation")]
public class ReconcileController : BaseApiController
{
    private readonly ISqlSugarClient _db;
    private readonly ReconcileService _reconcile;
    private readonly AuditService _audit;

    public ReconcileController(ISqlSugarClient db, ReconcileService reconcile, AuditService audit)
    {
        _db = db;
        _reconcile = reconcile;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("reconcile:view")]
    public async Task<ActionResult> List(string? period, long? orgId, string? matchStatus,
        string? sourceOrderNo, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize);
        var query = _db.Queryable<DwsReconcileSummary>();
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, r => r.OrgId);
        if (!string.IsNullOrWhiteSpace(period)) query = query.Where(r => r.Period == period);
        if (orgId is not null) query = query.Where(r => r.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(matchStatus)) query = query.Where(r => r.MatchStatus == matchStatus);
        if (!string.IsNullOrWhiteSpace(sourceOrderNo)) query = query.Where(r => r.SourceOrderNo.Contains(sourceOrderNo));

        var total = await query.CountAsync();
        var rows = await query.OrderBy(r => r.Period, OrderByType.Desc).OrderBy(r => r.SourceOrderNo)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var orgIds = rows.Select(r => r.OrgId).Distinct().ToList();
        var orgs = await _db.Queryable<SysOrg>().Where(o => orgIds.Contains(o.Id)).ToListAsync();

        var all = await query.ToListAsync();
        var stats = new
        {
            total = all.Count,
            matched = all.Count(r => r.MatchStatus == "MATCHED"),
            amountDiff = all.Count(r => r.MatchStatus == "AMOUNT_DIFF"),
            missingFin = all.Count(r => r.MatchStatus == "MISSING_FIN"),
            missingBiz = all.Count(r => r.MatchStatus == "MISSING_BIZ"),
            bizAmount = Json.Money(all.Sum(r => r.BizAmount)),
            finAmount = Json.Money(all.Sum(r => r.FinAmount)),
            diffAmount = Json.Money(all.Sum(r => r.DiffAmount))
        };

        var items = rows.Select(r => new
        {
            id = r.Id,
            orgId = r.OrgId,
            orgName = orgs.FirstOrDefault(o => o.Id == r.OrgId)?.OrgName,
            period = r.Period,
            sourceOrderNo = r.SourceOrderNo,
            matchStatus = r.MatchStatus,
            bizCount = r.BizCount,
            finCount = r.FinCount,
            bizAmount = Json.Money(r.BizAmount),
            finAmount = Json.Money(r.FinAmount),
            diffAmount = Json.Money(r.DiffAmount),
            updatedAt = r.UpdatedAt
        }).ToList();

        return Api(new { total = total, pageIndex = page.PageIndex, pageSize = page.PageSize, stats = stats, items = items });
    }

    [HttpPost("recalc")]
    [RequirePermission("syncjob:edit")]
    public async Task<ActionResult> Recalc()
    {
        var count = await _reconcile.ComputeAsync();
        await _audit.WriteAsync(HttpContext, "业财对账", "RECALC", "ALL", null, Json.Serialize(new { count }));
        return Api(new { rows = count });
    }

    [HttpGet("export")]
    [RequirePermission("reconcile:export")]
    public async Task<IActionResult> Export(string? period, string? matchStatus, long? orgId)
    {
        var query = _db.Queryable<DwsReconcileSummary>();
        if (!Ctx.AllOrg) query = query.WhereOrgIn(Ctx, r => r.OrgId);
        if (!string.IsNullOrWhiteSpace(period)) query = query.Where(r => r.Period == period);
        if (!string.IsNullOrWhiteSpace(matchStatus)) query = query.Where(r => r.MatchStatus == matchStatus);
        if (orgId is not null) query = query.Where(r => r.OrgId == orgId);
        var rows = await query.OrderBy(r => r.Period, OrderByType.Desc).Take(5000).ToListAsync();
        var orgs = await _db.Queryable<SysOrg>().ToListAsync();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("业财对账差异");
        var headers = new[] { "期间", "组织", "来源单号", "对账状态", "业务单据数", "财务单据数", "业务金额", "财务金额", "差异金额", "更新时间" };
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
            sheet.Cell(1, i + 1).Style.Font.Bold = true;
            sheet.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF7");
        }
        var rowIndex = 2;
        foreach (var r in rows)
        {
            sheet.Cell(rowIndex, 1).Value = r.Period;
            sheet.Cell(rowIndex, 2).Value = orgs.FirstOrDefault(o => o.Id == r.OrgId)?.OrgName ?? r.OrgId.ToString();
            sheet.Cell(rowIndex, 3).Value = r.SourceOrderNo;
            sheet.Cell(rowIndex, 4).Value = StatusText(r.MatchStatus);
            sheet.Cell(rowIndex, 5).Value = r.BizCount;
            sheet.Cell(rowIndex, 6).Value = r.FinCount;
            sheet.Cell(rowIndex, 7).Value = r.BizAmount;
            sheet.Cell(rowIndex, 8).Value = r.FinAmount;
            sheet.Cell(rowIndex, 9).Value = r.DiffAmount;
            sheet.Cell(rowIndex, 10).Value = r.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss");
            rowIndex++;
        }
        sheet.Columns().AdjustToContents();

        await _audit.WriteAsync(HttpContext, "业财对账", "EXPORT", period ?? "ALL", null,
            Json.Serialize(new { count = rows.Count }));
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"业财对账_{DateTime.Now:yyyyMMddHHmmss}.xlsx");
    }

    private static string StatusText(string status) => status switch
    {
        "MATCHED" => "已匹配",
        "AMOUNT_DIFF" => "金额差异",
        "MISSING_FIN" => "缺少财务凭证",
        "MISSING_BIZ" => "缺少业务单据",
        _ => status
    };
}
