using DataHub.Api.Common;
using DataHub.Api.Domain;
using SqlSugar;

namespace DataHub.Api.Sync;

/// <summary>业财对账小时级预计算：业务单据与财务凭证按订单号 + 期间 + 组织关联。</summary>
public class ReconcileService
{
    private readonly ISqlSugarClient _db;
    private readonly ILogger<ReconcileService> _logger;

    public ReconcileService(ISqlSugarClient db, ILogger<ReconcileService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<int> ComputeAsync()
    {
        var bizRows = await _db.Queryable<DwdStandardOrder>()
            .Where(o => !o.IsDeleted && o.BillType == "SALES_ORDER")
            .ToListAsync();
        var finRows = await _db.Queryable<DwdStandardOrder>()
            .Where(o => !o.IsDeleted && (o.BillType == "RECEIVABLE" || o.BillType == "PAYABLE" || o.BillType == "VOUCHER")
                        && o.SourceOrderNo != null)
            .ToListAsync();

        // 业务侧的关联键是销售订单号（bill_no），财务侧的关联键是来源单号（source_order_no）
        var keys = bizRows.Select(r => (r.OrgId, r.BillNo))
            .Concat(finRows.Select(r => (r.OrgId, r.SourceOrderNo!)))
            .Distinct()
            .ToList();

        var summary = new List<DwsReconcileSummary>();
        foreach (var (orgId, orderNo) in keys)
        {
            var biz = bizRows.Where(r => r.OrgId == orgId && r.BillNo == orderNo).ToList();
            var fin = finRows.Where(r => r.OrgId == orgId && r.SourceOrderNo == orderNo).ToList();
            var bizAmount = biz.Sum(r => r.Amount);
            var finAmount = fin.Sum(r => r.Amount);
            var period = fin.FirstOrDefault()?.Period
                         ?? biz.FirstOrDefault()?.Period
                         ?? biz.FirstOrDefault()?.UpdatedAt.ToString("yyyy-MM")
                         ?? DateTime.UtcNow.ToString("yyyy-MM");
            var status = biz.Count > 0 && fin.Count == 0 ? "MISSING_FIN"
                : biz.Count == 0 && fin.Count > 0 ? "MISSING_BIZ"
                : bizAmount == finAmount ? "MATCHED" : "AMOUNT_DIFF";
            summary.Add(new DwsReconcileSummary
            {
                OrgId = orgId,
                Period = period,
                SourceOrderNo = orderNo,
                MatchStatus = status,
                BizCount = biz.Count,
                FinCount = fin.Count,
                BizAmount = bizAmount,
                FinAmount = finAmount,
                DiffAmount = bizAmount - finAmount,
                UpdatedAt = DateTime.UtcNow
            });
        }

        await _db.Deleteable<DwsReconcileSummary>().ExecuteCommandAsync();
        if (summary.Count > 0)
            await _db.Insertable(summary).ExecuteCommandAsync();
        _logger.LogInformation("业财对账预计算完成：{Count} 条", summary.Count);
        return summary.Count;
    }
}
