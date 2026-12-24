using System.Globalization;
using System.Text.Json.Nodes;
using DataHub.Api.Common;

namespace DataHub.Api.MockErp;

/// <summary>
/// 内置 ERP 模拟接口：用于在没有目标租户 ERP 凭证时打通“连接器 → 抽取 → 映射 → 入库”全链路。
/// 目标租户联调时，只需把 cfg_connector.endpoint 替换为真实地址。
/// </summary>
public static class MockErpEndpoints
{
    public static void MapMockErp(this WebApplication app)
    {
        var group = app.MapGroup("/mock-erp").WithTags("MockERP");

        group.MapPost("/kingdee/login", () => Results.Json(new { status = true, token = "mock-kd-token" }));

        group.MapPost("/kingdee/execute-bill-query", async (HttpContext http) =>
        {
            var node = await JsonNode.ParseAsync(http.Request.Body);
            var body = node as JsonObject ?? new JsonObject();
            var formId = Field(body, "FormId", "formId");
            var filter = Field(body, "FilterString", "filterString");
            var fields = Field(body, "FieldKeys", "fieldKeys").Split(',', StringSplitOptions.RemoveEmptyEntries);
            var startRow = IntField(body, "StartRow", "startRow");
            var limit = IntField(body, "Limit", "limit", 500);

            var (from, to) = ParseFilter(filter);
            var rows = KingdeeRows(formId)
                .Where(r => InRange(ParseDate(r["FModifyDate"]?.ToString()), from, to))
                .ToList();
            var page = rows.Skip(startRow).Take(limit).ToList();

            var result = new JsonArray();
            foreach (var row in page)
            {
                // 金蝶标准返回为二维数组，按 FieldKeys 顺序输出；同时附带对象形态便于调试
                var arr = new JsonArray();
                foreach (var field in fields) arr.Add(row[field]?.DeepClone());
                var obj = (JsonObject)row.DeepClone();
                obj["_array"] = arr;
                result.Add(obj);
            }
            return Results.Json(new { status = true, message = "ok", result = result, totalCount = rows.Count });
        });

        group.MapPost("/u9/oauth/login", () =>
            Results.Json(new { code = "200", message = "ok", data = new { accessToken = "mock-u9-token", expiresIn = 7200 } }));

        group.MapPost("/u9/bill/query", async (HttpContext http) =>
        {
            var node = await JsonNode.ParseAsync(http.Request.Body);
            var body = node as JsonObject ?? new JsonObject();
            var objectType = body["objectType"]?.ToString() ?? "";
            var from = ParseDate(body["modifiedFrom"]?.ToString());
            var to = ParseDate(body["modifiedTo"]?.ToString());
            var pageIndex = body["pageIndex"]?.GetValue<int>() ?? 1;
            var pageSize = body["pageSize"]?.GetValue<int>() ?? 500;

            var rows = U9Rows(objectType)
                .Where(r => InRange(ParseDate(r["modifiedTime"]?.ToString()), from, to))
                .ToList();
            var page = rows.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList();
            var items = new JsonArray();
            foreach (var row in page) items.Add(row.DeepClone());
            return Results.Json(new
            {
                code = "200",
                message = "ok",
                data = new
                {
                    items = items,
                    total = rows.Count,
                    pageIndex = pageIndex,
                    hasMore = pageIndex * pageSize < rows.Count
                }
            });
        });

        group.MapPost("/callback", async (HttpContext http) =>
        {
            using var reader = new StreamReader(http.Request.Body);
            var body = await reader.ReadToEndAsync();
            return Results.Json(new { code = 0, message = "ok", received = body.Length });
        });

        group.MapGet("/health", () => Results.Json(new { code = 0, message = "mock erp ready" }));
    }

    private static string Field(JsonObject body, string pascal, string camel) =>
        body[pascal]?.ToString() ?? body[camel]?.ToString() ?? "";

    private static int IntField(JsonObject body, string pascal, string camel, int fallback = 0)
    {
        var node = body[pascal] ?? body[camel];
        return node?.GetValue<int>() ?? fallback;
    }

    private static (DateTime? From, DateTime? To) ParseFilter(string filter)
    {
        DateTime? from = null, to = null;
        var matches = System.Text.RegularExpressions.Regex.Matches(
            filter, "FModifyDate\\s*(>=|<=)\\s*'([^']+)'");
        foreach (System.Text.RegularExpressions.Match m in matches)
        {
            var value = ParseDate(m.Groups[2].Value);
            if (m.Groups[1].Value == ">=") from = value;
            else to = value;
        }
        return (from, to);
    }

    private static bool InRange(DateTime? value, DateTime? from, DateTime? to)
    {
        if (value is null) return true;
        if (from is not null && value < from) return false;
        if (to is not null && value > to) return false;
        return true;
    }

    private static DateTime? ParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return DateTime.TryParse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var dt)
            ? dt
            : null;
    }

    private static readonly Dictionary<string, List<JsonObject>> U9Data = new()
    {
        ["ORG"] = new()
        {
            U9Org("ORG-GROUP", "星智制造集团", "LEGAL", null, "u9-1000"),
            U9Org("ORG-HQ-01", "集团管理总部", "DEPT", "ORG-GROUP", null),
            U9Org("ORG-SZ-01", "苏州制造一厂", "FACTORY", "ORG-GROUP", "u9-1001"),
            U9Org("ORG-SZ-02", "苏州制造二厂", "FACTORY", "ORG-GROUP", "u9-1002"),
            U9Org("ORG-NJ-01", "南京制造工厂", "FACTORY", "ORG-GROUP", "u9-1003")
        },
        ["EMPLOYEE"] = new()
        {
            new JsonObject
            {
                ["empCode"] = "U9-EMP-1001", ["empName"] = "张伟", ["deptCode"] = "ORG-HQ-01",
                ["orgCode"] = "ORG-GROUP", ["modifiedTime"] = "2026-12-22T08:30:00Z"
            },
            new JsonObject
            {
                ["empCode"] = "U9-EMP-1002", ["empName"] = "李娜", ["deptCode"] = "ORG-SZ-01",
                ["orgCode"] = "ORG-SZ-01", ["modifiedTime"] = "2026-12-22T08:31:00Z"
            }
        },
        ["MATERIAL"] = new()
        {
            new JsonObject
            {
                ["materialCode"] = "U9-MAT-10086", ["materialName"] = "精密轴承 6205-2RS",
                ["specification"] = "25×52×15", ["unitCode"] = "U9-UNIT-PCS",
                ["categoryCode"] = "BEARING", ["taxRate"] = "13.0000",
                ["orgCode"] = "ORG-SZ-01", ["lifeCycleStatus"] = "ACTIVE",
                ["modifiedTime"] = "2026-12-22T09:05:00Z"
            },
            new JsonObject
            {
                ["materialCode"] = "U9-MAT-10087", ["materialName"] = "精密轴承 6206-2RS",
                ["specification"] = "30×62×16", ["unitCode"] = "U9-UNIT-PCS",
                ["categoryCode"] = "BEARING", ["taxRate"] = "13.0000",
                ["orgCode"] = "ORG-SZ-01", ["lifeCycleStatus"] = "ACTIVE",
                ["modifiedTime"] = "2026-12-22T09:06:00Z"
            }
        },
        ["PARTNER"] = new()
        {
            new JsonObject
            {
                ["partnerType"] = "CUSTOMER", ["partnerCode"] = "U9-CUST-0321",
                ["partnerName"] = "苏州精工装备有限公司", ["creditCode"] = "91320594MA1X8K2P4L",
                ["validFrom"] = "2026-01-01", ["validTo"] = null,
                ["status"] = "ACTIVE", ["modifiedTime"] = "2026-12-22T08:40:00Z"
            },
            new JsonObject
            {
                ["partnerType"] = "SUPPLIER", ["partnerCode"] = "U9-SUP-0088",
                ["partnerName"] = "无锡特钢贸易有限公司", ["creditCode"] = "91320200MA1Y7T6Q8N",
                ["validFrom"] = "2026-01-01", ["validTo"] = null,
                ["status"] = "ACTIVE", ["modifiedTime"] = "2026-12-22T08:41:00Z"
            }
        },
        ["SALES_ORDER"] = new()
        {
            new JsonObject
            {
                ["billNo"] = "SO202612220001", ["billType"] = "SALES_ORDER",
                ["salesOrgCode"] = "ORG-SZ-01", ["customerCode"] = "U9-CUST-0321",
                ["totalAmount"] = "128600.0000", ["currencyCode"] = "CNY", ["billStatus"] = "C",
                ["modifiedTime"] = "2026-12-22T09:32:11Z",
                ["items"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["lineNo"] = 1, ["materialCode"] = "U9-MAT-10086", ["qty"] = "20.0000",
                        ["unitCode"] = "U9-UNIT-PCS", ["unitPrice"] = "5800.0000",
                        ["amount"] = "116000.0000", ["taxAmount"] = "15080.0000"
                    },
                    new JsonObject
                    {
                        ["lineNo"] = 2, ["materialCode"] = "U9-MAT-10087", ["qty"] = "2.0000",
                        ["unitCode"] = "U9-UNIT-PCS", ["unitPrice"] = "6300.0000",
                        ["amount"] = "12600.0000", ["taxAmount"] = "1638.0000"
                    }
                }
            },
            new JsonObject
            {
                ["billNo"] = "SO202612220002", ["billType"] = "SALES_ORDER",
                ["salesOrgCode"] = "ORG-SZ-01", ["customerCode"] = "U9-CUST-0321",
                ["totalAmount"] = "58000.0000", ["currencyCode"] = "CNY", ["billStatus"] = "C",
                ["modifiedTime"] = "2026-12-22T10:05:00Z",
                ["items"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["lineNo"] = 1, ["materialCode"] = "U9-MAT-10086", ["qty"] = "10.0000",
                        ["unitCode"] = "U9-UNIT-PCS", ["unitPrice"] = "5800.0000",
                        ["amount"] = "58000.0000", ["taxAmount"] = "7540.0000"
                    }
                }
            }
        },
        ["PURCHASE_ORDER"] = new()
        {
            new JsonObject
            {
                ["billNo"] = "PO202612220008", ["billType"] = "PURCHASE_ORDER",
                ["purchaseOrgCode"] = "ORG-SZ-01", ["supplierCode"] = "U9-SUP-0088",
                ["totalAmount"] = "456200.0000", ["currencyCode"] = "CNY", ["billStatus"] = "C",
                ["modifiedTime"] = "2026-12-22T10:40:00Z",
                ["items"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["lineNo"] = 1, ["materialCode"] = "U9-MAT-10086", ["qty"] = "80.0000",
                        ["unitCode"] = "U9-UNIT-PCS", ["unitPrice"] = "5702.5000",
                        ["amount"] = "456200.0000", ["taxAmount"] = "59306.0000"
                    }
                }
            }
        },
        ["STOCK_BILL"] = new()
        {
            new JsonObject
            {
                ["billType"] = "OUTBOUND", ["billNo"] = "OUT202612220015",
                ["stockOrgCode"] = "ORG-SZ-01", ["partnerCode"] = "U9-CUST-0321",
                ["sourceOrderNo"] = "SO202612220001", ["billStatus"] = "C",
                ["totalAmount"] = "116000.0000", ["currencyCode"] = "CNY",
                ["modifiedTime"] = "2026-12-22T11:05:00Z",
                ["items"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["lineNo"] = 1, ["materialCode"] = "U9-MAT-10086", ["qty"] = "20.0000",
                        ["unitCode"] = "U9-UNIT-PCS", ["amount"] = "116000.0000", ["taxAmount"] = "15080.0000"
                    }
                }
            }
        },
        ["FINANCE_BILL"] = new()
    };

    private static JsonObject U9Org(string code, string name, string type, string? parent, string? orgId) => new()
    {
        ["orgCode"] = code,
        ["orgName"] = name,
        ["orgType"] = type,
        ["parentOrgCode"] = parent,
        ["orgId"] = orgId,
        ["modifiedTime"] = "2026-12-22T08:15:00Z"
    };

    private static readonly Dictionary<string, List<JsonObject>> KingdeeData = new()
    {
        ["BD_SUPPLIER"] = new()
        {
            new JsonObject
            {
                ["FNumber"] = "KD.SUP.0088", ["FName"] = "无锡特钢贸易有限公司",
                ["FTaxRegisterNo"] = "91320200MA1Y7T6Q8N", ["FForbidStatus"] = "A",
                ["FModifyDate"] = "2026-12-22 10:00:00"
            }
        },
        ["SAL_SaleOrder"] = new()
        {
            new JsonObject
            {
                ["FBillNo"] = "XSDD202612220001", ["FSaleOrgId.FNumber"] = "KD-SZ-01",
                ["FCustId.FNumber"] = "KD.CUST.0321", ["FBillAllAmount"] = "98000.0000",
                ["FCurrencyId.FNumber"] = "CNY", ["FDocumentStatus"] = "C",
                ["FModifyDate"] = "2026-12-22 10:12:30",
                ["FEntryId"] = "1", ["FSaleOrderEntry_FMaterialId.FNumber"] = "KD.MAT.10086",
                ["FQty"] = "10.0000", ["FBaseUnitId.FNumber"] = "KD-UNIT-PCS",
                ["FPrice"] = "9800.0000", ["FAmount"] = "98000.0000", ["FTaxAmount"] = "12740.0000"
            }
        },
        ["PUR_INSTOCK"] = new()
        {
            new JsonObject
            {
                ["FBillNo"] = "CKD202612220007", ["FStockOrgId.FNumber"] = "KD-SZ-01",
                ["FSupplyId.FNumber"] = "KD.SUP.0088", ["FCustId.FNumber"] = "KD.CUST.0321",
                ["FSourceBillNo"] = "PO202612220008",
                ["FDocumentStatus"] = "C", ["FModifyDate"] = "2026-12-22 11:00:00",
                ["FEntryId"] = "1", ["FMaterialId.FNumber"] = "KD.MAT.10086",
                ["FRealQty"] = "80.0000", ["FUnitId.FNumber"] = "KD-UNIT-PCS",
                ["FAmount"] = "456200.0000", ["FTaxAmount"] = "59306.0000",
                ["FBillAllAmount"] = "456200.0000", ["FCurrencyId.FNumber"] = "CNY"
            }
        },
        ["AR_RECEIVABLE"] = new()
        {
            new JsonObject
            {
                ["FBillNo"] = "AR202612220003", ["FSourceBillNo"] = "SO202612220001",
                ["FAccountOrgId.FNumber"] = "KD-SZ-01", ["FCUSTOMERID.FNumber"] = "KD.CUST.0321",
                ["FAmountFor"] = "128600.0000", ["FCurrencyID.FNumber"] = "CNY",
                ["FACCOUNTINGPERIODID.FNumber"] = "2026-12", ["FDocumentStatus"] = "C",
                ["FModifyDate"] = "2026-12-22 11:30:00"
            }
        }
    };

    private static List<JsonObject> U9Rows(string objectType) =>
        U9Data.TryGetValue(objectType, out var rows) ? rows : new List<JsonObject>();

    private static List<JsonObject> KingdeeRows(string formId) =>
        KingdeeData.TryGetValue(formId, out var rows) ? rows : new List<JsonObject>();
}
