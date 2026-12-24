using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DataHub.Api.Common;
using DataHub.Api.Domain;
using SqlSugar;

namespace DataHub.Api.DataSource;

/// <summary>单条记录标准化失败，携带错误码写入 job_sync_error。</summary>
public class MappingException : Exception
{
    public string Code { get; }
    public MappingException(string code, string message) : base(message) => Code = code;
}

public class NormalizedRecord
{
    public string BusinessObject { get; set; } = "";
    public Dictionary<string, object?> Main { get; set; } = new();
    public List<Dictionary<string, object?>> Items { get; set; } = new();
    public string? IdempotentKey { get; set; }
    public DateTime? SourceUpdatedAt { get; set; }
    public string? BillNo { get; set; }
    public long? OrgId { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public List<(int Line, string Code, string Message)> ItemErrors { get; set; } = new();
}

/// <summary>配置化字段映射引擎：按 cfg_field_mapping 的 JSONB 规则把源报文标准化。</summary>
public class MappingEngine
{
    private static readonly Dictionary<string, string[]> RequiredFields = new()
    {
        ["dwd_standard_order"] = new[] { "bill_type", "bill_no", "source_bill_no", "org_id", "amount", "currency" },
        ["dwd_standard_order_item"] = new[] { "line_no", "material_std_code", "qty", "unit_code" },
        ["mdm_material"] = new[] { "std_code", "material_name", "org_id" },
        ["mdm_partner"] = new[] { "object_type", "std_code", "partner_name" },
        ["sys_org"] = new[] { "org_code", "org_name", "org_type" },
        ["mdm_employee"] = new[] { "employee_no", "employee_name" }
    };

    private readonly ISqlSugarClient _db;

    public MappingEngine(ISqlSugarClient db) => _db = db;

    public List<CfgFieldMapping> LoadMappings(string sourceSystem, string businessObject, int? version)
    {
        var all = _db.Queryable<CfgFieldMapping>()
            .Where(m => m.SourceSystem == sourceSystem && m.BusinessObject == businessObject
                        && !m.IsDeleted && m.Enabled)
            .ToList();
        if (all.Count == 0) return all;

        var targetVersion = version ?? all.Max(m => m.Version);
        return all
            .Where(m => m.Version == targetVersion)
            .GroupBy(m => new { m.SourceField, m.TargetField })
            .Select(g => g.OrderByDescending(m => m.Version).First())
            .ToList();
    }

    public NormalizedRecord Normalize(string sourceSystem, string businessObject, JsonObject raw, int? version = null)
    {
        var mappings = LoadMappings(sourceSystem, businessObject, version);
        if (mappings.Count == 0)
            throw new MappingException(ErrorCodes.SyncFieldMiss,
                $"字段映射缺失：{sourceSystem}/{businessObject} 未配置启用规则");

        var result = new NormalizedRecord { BusinessObject = businessObject };
        var errors = new List<string>();

        foreach (var mapping in mappings)
        {
            var targetTable = mapping.TargetField.Split('.')[0];
            var targetField = mapping.TargetField.Split('.')[1];
            if (targetTable == "dwd_standard_order_item") continue;

            try
            {
                var value = Evaluate(mapping, raw, raw, businessObject, sourceSystem, result);
                result.Main[targetField] = value;
            }
            catch (MappingException ex)
            {
                errors.Add($"{mapping.TargetField}: {ex.Message}");
                if (ex.Code != ErrorCodes.SyncMappingMiss) result.ErrorCode ??= ex.Code;
            }
        }

        // 明细行：U9 使用 items[] 数组，金蝶为单行平铺
        var itemMappings = mappings.Where(m => m.TargetField.StartsWith("dwd_standard_order_item.")).ToList();
        if (itemMappings.Count > 0)
        {
            var arrayPath = itemMappings.Select(m => ArrayPath(m.SourceField)).FirstOrDefault(p => p is not null);
            if (arrayPath is not null)
            {
                var itemsNode = ResolveNode(raw, arrayPath) as JsonArray;
                var line = 0;
                foreach (var node in itemsNode ?? new JsonArray())
                {
                    if (node is not JsonObject item) continue;
                    line++;
                    var row = new Dictionary<string, object?>();
                    foreach (var mapping in itemMappings)
                    {
                        try
                        {
                            row[mapping.TargetField.Split('.')[1]] =
                                Evaluate(mapping, item, raw, businessObject, sourceSystem, result, stripArrayPrefix: true);
                        }
                        catch (MappingException ex)
                        {
                            result.ItemErrors.Add((line, ex.Code, $"{mapping.TargetField}: {ex.Message}"));
                        }
                    }
                    result.Items.Add(row);
                }
            }
            else
            {
                var row = new Dictionary<string, object?>();
                foreach (var mapping in itemMappings)
                {
                    try
                    {
                        row[mapping.TargetField.Split('.')[1]] =
                            Evaluate(mapping, raw, raw, businessObject, sourceSystem, result);
                    }
                    catch (MappingException ex)
                    {
                        result.ItemErrors.Add((1, ex.Code, $"{mapping.TargetField}: {ex.Message}"));
                    }
                }
                result.Items.Add(row);
            }
        }

        // 兜底：币种缺省 CNY；出入库单等无表头金额时按明细金额汇总
        if (result.Main.GetValueOrDefault("currency") is null or "")
            result.Main["currency"] = "CNY";
        if (result.Main.GetValueOrDefault("amount") is null && result.Items.Count > 0)
        {
            var sum = 0m;
            foreach (var item in result.Items)
            {
                if (item.GetValueOrDefault("amount") is { } value &&
                    decimal.TryParse(value.ToString(), out var parsed))
                    sum += parsed;
            }
            result.Main["amount"] = sum;
        }

        // 必填校验：先解析错误，再校验字段完整性
        if (errors.Count > 0)
            throw new MappingException(result.ErrorCode ?? ErrorCodes.DataValidation, string.Join("；", errors));

        foreach (var (table, fields) in RequiredFields)
        {
            var isMain = result.Main.Count > 0 && BuildTableName(businessObject, false) == table;
            if (isMain)
            {
                foreach (var field in fields)
                {
                    if (!result.Main.TryGetValue(field, out var value) || value is null || value.ToString() == "")
                        throw new MappingException(ErrorCodes.DataValidation, $"必填字段为空：{table}.{field}");
                }
            }
        }

        for (var i = 0; i < result.Items.Count; i++)
        {
            foreach (var field in RequiredFields["dwd_standard_order_item"])
            {
                if (!result.Items[i].TryGetValue(field, out var value) || value is null || value.ToString() == "")
                    result.ItemErrors.Add((i + 1, ErrorCodes.DataValidation, $"必填字段为空：明细第 {i + 1} 行 {field}"));
            }
        }

        result.IdempotentKey = BuildIdempotentKey(sourceSystem, businessObject, result);
        result.BillNo = result.Main.GetValueOrDefault("bill_no")?.ToString()
                        ?? result.Main.GetValueOrDefault("source_bill_no")?.ToString()
                        ?? result.Main.GetValueOrDefault("org_code")?.ToString()
                        ?? result.Main.GetValueOrDefault("std_code")?.ToString()
                        ?? result.Main.GetValueOrDefault("employee_no")?.ToString();
        result.OrgId = result.Main.GetValueOrDefault("org_id") is long orgId ? orgId : null;
        if (result.Main.GetValueOrDefault("updated_at") is DateTime updated) result.SourceUpdatedAt = updated;
        if (result.Main.GetValueOrDefault("source_updated_at") is DateTime matUpdated) result.SourceUpdatedAt = matUpdated;
        return result;
    }

    private static string BuildTableName(string businessObject, bool item) => businessObject switch
    {
        "MATERIAL" => "mdm_material",
        "PARTNER" => "mdm_partner",
        "ORG" => "sys_org",
        "EMPLOYEE" => "mdm_employee",
        _ => item ? "dwd_standard_order_item" : "dwd_standard_order"
    };

    private static string? ArrayPath(string sourceField)
    {
        var index = sourceField.IndexOf("[]", StringComparison.Ordinal);
        return index < 0 ? null : sourceField[..index].TrimEnd('.');
    }

    private object? Evaluate(CfgFieldMapping mapping, JsonObject source, JsonObject root,
        string businessObject, string sourceSystem, NormalizedRecord result, bool stripArrayPrefix = false)
    {
        var rule = Json.Deserialize<Dictionary<string, JsonNode?>>(mapping.TransformRule)
                   ?? new Dictionary<string, JsonNode?>();
        var ruleCode = rule.GetValueOrDefault("rule")?.ToString() ?? "DIRECT";
        var path = mapping.SourceField;
        if (stripArrayPrefix && path.Contains("[]"))
            path = path[(path.IndexOf("[]", StringComparison.Ordinal) + 2)..].TrimStart('.');

        var targetField = mapping.TargetField.Split('.')[1];
        var rawValue = ResolveNode(source, path);
        var text = rawValue is JsonValue value
            ? value.TryGetValue<string>(out var s) ? s : value.ToString()
            : rawValue?.ToString();

        switch (ruleCode)
        {
            case "CONCAT":
                var template = rule.GetValueOrDefault("template")?.ToString() ?? "";
                var built = Regex.Replace(template, "\\{([^}]+)\\}", m =>
                {
                    var v = ResolveNode(source, m.Groups[1].Value);
                    return v is JsonValue jv && jv.TryGetValue<string>(out var str) ? str : v?.ToString() ?? "";
                });
                return built;
            case "DEFAULT":
                return ConvertNode(rule.GetValueOrDefault("value"), targetField);
            case "DICT":
                return DictMap(rule, text, mapping.TargetField);
            case "MDM_CODE":
                return ResolveMdmCode(sourceSystem, businessObject, targetField, source, text, result);
            case "ORG_MAP":
                return ResolveOrgId(sourceSystem, targetField, text);
            case "DATE":
                return ConvertDate(text, mapping.TargetField);
            case "AMOUNT4":
                return ConvertAmount(text, mapping.TargetField);
            case "DIRECT":
            default:
                return text?.Trim();
        }
    }

    private static object? ConvertNode(JsonNode? node, string targetField)
    {
        if (node is null) return null;
        if (targetField is "sync_flag" or "enabled" or "is_built_in")
            return node.GetValue<bool>();
        return node.ToString();
    }

    private static string? DictMap(Dictionary<string, JsonNode?> rule, string? text, string targetField)
    {
        var mapping = rule.GetValueOrDefault("mapping") as JsonObject;
        if (mapping is null || mapping.Count == 0) return text?.Trim();
        if (text is null) return null;
        if (mapping.TryGetPropertyValue(text, out var mapped)) return mapped?.ToString();
        throw new MappingException(ErrorCodes.DataValidation,
            $"字典映射缺失：{targetField} 原值 {text}");
    }

    private string? ResolveMdmCode(string sourceSystem, string businessObject, string targetField,
        JsonObject source, string? code, NormalizedRecord result)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new MappingException(ErrorCodes.SyncMappingMiss, $"编码映射缺失：{targetField} 源编码为空");

        var objectType = ObjectTypeOf(businessObject, targetField, source, result);
        var mapped = LookupStdCode(objectType, code!, sourceSystem);
        if (mapped is not null)
        {
            if (mapped.Value.IsConflict)
                throw new MappingException(ErrorCodes.SyncMappingMiss,
                    $"编码映射冲突：{objectType}/{code} 命中多条有效期重叠映射，请人工仲裁");
            return mapped.Value.Code;
        }

        // 往来单位支持统一社会信用代码优先仲裁
        if (objectType is "CUSTOMER" or "SUPPLIER")
        {
            var creditCode = source["creditCode"]?.ToString() ?? source["FTaxRegisterNo"]?.ToString();
            if (!string.IsNullOrWhiteSpace(creditCode))
            {
                var byCredit = _db.Queryable<MdmPartner>()
                    .Where(p => p.ObjectType == objectType && p.CreditCode == creditCode && !p.IsDeleted)
                    .First();
                if (byCredit is not null) return byCredit.StdCode;
            }
            var byName = source["partnerName"]?.ToString() ?? source["FName"]?.ToString();
            if (!string.IsNullOrWhiteSpace(byName))
            {
                var byNameHit = _db.Queryable<MdmPartner>()
                    .Where(p => p.ObjectType == objectType && p.PartnerName == byName && !p.IsDeleted)
                    .First();
                if (byNameHit is not null) return byNameHit.StdCode;
            }
        }

        throw new MappingException(ErrorCodes.SyncMappingMiss,
            $"主数据编码映射缺失：{objectType}/{code} 未在 mdm_partner_mapping 中配置有效映射");
    }

    private static string ObjectTypeOf(string businessObject, string targetField, JsonObject source, NormalizedRecord result)
    {
        if (businessObject == "PARTNER")
        {
            var type = result.Main.GetValueOrDefault("object_type")?.ToString()
                       ?? source["partnerType"]?.ToString()
                       ?? source["FormId"]?.ToString();
            return type switch
            {
                "SUPPLIER" or "BD_SUPPLIER" => "SUPPLIER",
                _ => "CUSTOMER"
            };
        }
        if (targetField.Contains("material")) return "MATERIAL";
        if (targetField.Contains("unit")) return "UNIT";
        if (targetField.Contains("partner") || targetField.Contains("customer") || targetField.Contains("supplier"))
        {
            return businessObject is "PURCHASE_ORDER" ? "SUPPLIER" : "CUSTOMER";
        }
        return "MATERIAL";
    }

    private (string? Code, bool IsConflict)? LookupStdCode(string objectType, string code, string sourceSystem)
    {
        var today = DateTime.UtcNow.Date;
        var rows = _db.Queryable<MdmPartnerMapping>()
            .Where(m => m.ObjectType == objectType && !m.IsDeleted && m.Status == "ACTIVE")
            .ToList()
            .Where(m => m.ValidFrom <= today && (m.ValidTo == null || m.ValidTo >= today))
            .Where(m => m.StdCode == code
                        || (sourceSystem == "U9_CLOUD" && m.U9Code == code)
                        || (sourceSystem == "KINGDEE_CLOUD" && m.KingdeeCode == code))
            .ToList();

        var distinct = rows.Select(r => r.StdCode).Distinct().ToList();
        if (distinct.Count > 1) return (null, true);
        if (distinct.Count == 1)
        {
            // 同一标准码下多行（1:N / N:1）不视为冲突，但仍需保证有效期不重叠
            var stdCode = distinct[0];
            var sameStd = rows.Where(r => r.StdCode == stdCode).ToList();
            if (sameStd.Count > 1 && objectType is "CUSTOMER" or "SUPPLIER" && sameStd.Select(r => r.KingdeeCode).Distinct().Count() > 1)
                return (null, true);
            return (stdCode, false);
        }
        return null;
    }

    private long? ResolveOrgId(string sourceSystem, string targetField, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var org = _db.Queryable<SysOrg>()
            .Where(o => !o.IsDeleted && (o.OrgCode == code
                                          || (sourceSystem == "U9_CLOUD" && o.U9OrgId == code)
                                          || (sourceSystem == "KINGDEE_CLOUD" && o.KingdeeOrgId == code)))
            .First();
        if (org is null)
            throw new MappingException(ErrorCodes.SyncMappingMiss,
                $"组织未配置双端映射：{code}，请在组织管理中补全 kingdee_org_id / u9_org_id");
        return org.Id;
    }

    private static object? ConvertDate(string? text, string targetField)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        if (targetField.EndsWith("period", StringComparison.Ordinal))
        {
            if (DateTime.TryParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var period))
                return period.ToString("yyyy-MM");
            throw new MappingException(ErrorCodes.DataValidation, $"会计期间格式错误：{text}（期望 yyyy-MM）");
        }

        var formats = new[] { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss.fff", "yyyy-MM-dd" };
        if (DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
            return dt;
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out dt))
            return dt;

        throw new MappingException(ErrorCodes.DataValidation, $"日期无法解析：{text}（字段 {targetField}）");
    }

    private static decimal ConvertAmount(string? text, string targetField)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new MappingException(ErrorCodes.DataValidation, $"金额字段为空：{targetField}");
        if (text.Contains('e') || text.Contains('E'))
            throw new MappingException(ErrorCodes.DataValidation, $"金额格式非法（科学计数法）：{text}");
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            throw new MappingException(ErrorCodes.DataValidation, $"金额格式非法：{text}");
        if (decimal.Round(value, 4) != value)
            throw new MappingException(ErrorCodes.DataValidation, $"金额超出 4 位小数精度：{text}");
        return value;
    }

    private static JsonNode? ResolveNode(JsonObject source, string path)
    {
        var candidates = new List<string> { path };
        if (path.StartsWith("data.", StringComparison.Ordinal)) candidates.Add(path[5..]);
        var dot = path.IndexOf('.');
        if (dot > 0) candidates.Add(path[(dot + 1)..]);

        foreach (var candidate in candidates)
        {
            if (source.TryGetPropertyValue(candidate, out var node)) return node;
        }

        // 逐段下钻
        JsonNode? current = source;
        foreach (var segment in path.Split('.'))
        {
            if (current is not JsonObject obj) return null;
            if (!obj.TryGetPropertyValue(segment, out current)) return null;
        }
        return current;
    }

    private static string BuildIdempotentKey(string sourceSystem, string businessObject, NormalizedRecord result)
    {
        if (result.Main.GetValueOrDefault("idempotent_key") is string mappedKey && mappedKey.Length > 0)
            return mappedKey;

        var billNo = result.Main.GetValueOrDefault("bill_no")?.ToString()
                     ?? result.Main.GetValueOrDefault("source_bill_no")?.ToString() ?? "";
        var org = result.Main.GetValueOrDefault("org_id")?.ToString() ?? "";
        return $"{sourceSystem}|{billNo}|{org}";
    }
}
