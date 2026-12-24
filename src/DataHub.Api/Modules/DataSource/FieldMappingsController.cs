using System.Text.Json.Nodes;
using DataHub.Api.Audit;
using DataHub.Api.Auth;
using DataHub.Api.Common;
using DataHub.Api.DataSource;
using DataHub.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace DataHub.Api.Modules;

public class FieldMappingSaveRequest
{
    public string SourceSystem { get; set; } = "";
    public string BusinessObject { get; set; } = "";
    public string SourceField { get; set; } = "";
    public string TargetField { get; set; } = "";
    public JsonNode? TransformRule { get; set; }
    public bool Enabled { get; set; } = true;
}

public class MappingPreviewRequest
{
    public string SourceSystem { get; set; } = "";
    public string BusinessObject { get; set; } = "";
    public JsonNode? Payload { get; set; }
    public int? Version { get; set; }
}

[ApiController]
[Route("api/v1/field-mappings")]
public class FieldMappingsController : BaseApiController
{
    private static readonly HashSet<string> RuleCodes = new()
    {
        "DIRECT", "DICT", "MDM_CODE", "ORG_MAP", "DATE", "AMOUNT4", "CONCAT", "DEFAULT"
    };

    private readonly ISqlSugarClient _db;
    private readonly MappingEngine _engine;
    private readonly AuditService _audit;

    public FieldMappingsController(ISqlSugarClient db, MappingEngine engine, AuditService audit)
    {
        _db = db;
        _engine = engine;
        _audit = audit;
    }

    [HttpGet]
    [RequirePermission("mapping:view")]
    public async Task<ActionResult> List(string? sourceSystem, string? businessObject, int? version,
        bool? enabled, string? keyword, int? pageIndex, int? pageSize)
    {
        var page = PageQuery.Parse(pageIndex, pageSize ?? 200);
        var query = _db.Queryable<CfgFieldMapping>().Where(m => !m.IsDeleted);
        if (!string.IsNullOrWhiteSpace(sourceSystem)) query = query.Where(m => m.SourceSystem == sourceSystem);
        if (!string.IsNullOrWhiteSpace(businessObject)) query = query.Where(m => m.BusinessObject == businessObject);
        if (version is not null) query = query.Where(m => m.Version == version);
        if (enabled is not null) query = query.Where(m => m.Enabled == enabled);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(m => m.SourceField.Contains(keyword) || m.TargetField.Contains(keyword));

        var total = await query.CountAsync();
        var rows = await query.OrderBy(m => m.BusinessObject).OrderBy(m => m.TargetField)
            .ToPageListAsync(page.PageIndex, page.PageSize);
        var versions = await _db.Queryable<CfgFieldMapping>().Where(m => !m.IsDeleted)
            .GroupBy(m => m.Version).Select(m => new { m.Version }).ToListAsync();
        var objects = await _db.Queryable<CfgFieldMapping>().Where(m => !m.IsDeleted)
            .GroupBy(m => m.BusinessObject).Select(m => new { m.BusinessObject }).ToListAsync();

        return Api(new
        {
            total = total,
            pageIndex = page.PageIndex,
            pageSize = page.PageSize,
            items = rows.Select(m => new
            {
                id = m.Id,
                sourceSystem = m.SourceSystem,
                businessObject = m.BusinessObject,
                sourceField = m.SourceField,
                targetField = m.TargetField,
                transformRule = Json.Deserialize<object>(m.TransformRule),
                ruleCode = Json.Deserialize<Dictionary<string, JsonNode?>>(m.TransformRule)?
                    .GetValueOrDefault("rule")?.ToString(),
                version = m.Version,
                enabled = m.Enabled,
                updatedAt = m.UpdatedAt
            }),
            versions = versions.Select(v => v.Version).OrderBy(v => v),
            businessObjects = objects.Select(o => o.BusinessObject).OrderBy(o => o)
        });
    }

    [HttpPost]
    [RequirePermission("mapping:edit")]
    public async Task<ActionResult> Save([FromBody] FieldMappingSaveRequest request)
    {
        if (request.SourceSystem is not ("KINGDEE_CLOUD" or "U9_CLOUD"))
            throw BizException.Invalid("来源系统非法");
        if (string.IsNullOrWhiteSpace(request.BusinessObject) || string.IsNullOrWhiteSpace(request.SourceField))
            throw BizException.Invalid("业务对象与源字段不能为空");
        if (!System.Text.RegularExpressions.Regex.IsMatch(request.TargetField ?? "", "^[a-z_]+\\.[a-z_]+$"))
            throw BizException.Invalid("目标字段需为 table.field 形式");
        if (request.TransformRule is not JsonObject ruleObj || ruleObj["rule"] is null)
            throw BizException.Invalid("转换规则必须包含 rule 字段");
        var ruleCode = ruleObj["rule"]!.ToString();
        if (!RuleCodes.Contains(ruleCode))
            throw BizException.Invalid($"不支持的转换规则：{ruleCode}");

        var existing = await _db.Queryable<CfgFieldMapping>()
            .Where(m => m.SourceSystem == request.SourceSystem && m.BusinessObject == request.BusinessObject
                        && m.SourceField == request.SourceField && m.TargetField == request.TargetField
                        && !m.IsDeleted)
            .ToListAsync();
        var nextVersion = existing.Count == 0 ? 1 : existing.Max(m => m.Version) + 1;

        var entity = new CfgFieldMapping
        {
            SourceSystem = request.SourceSystem,
            BusinessObject = request.BusinessObject,
            SourceField = request.SourceField,
            TargetField = request.TargetField,
            TransformRule = request.TransformRule.ToJsonString(),
            Version = nextVersion,
            Enabled = request.Enabled,
            CreatedBy = Ctx.UserId,
            UpdatedBy = Ctx.UserId,
            UpdatedAt = DateTime.UtcNow
        };
        var id = await _db.Insertable(entity).ExecuteReturnBigIdentityAsync();

        var oldIds = existing.Select(m => m.Id).ToList();
        if (oldIds.Count > 0)
            await _db.Updateable<CfgFieldMapping>()
                .SetColumns(m => new CfgFieldMapping { Enabled = false, UpdatedAt = DateTime.UtcNow })
                .Where(m => oldIds.Contains(m.Id)).ExecuteCommandAsync();

        await _audit.WriteAsync(HttpContext, "字段映射", "SAVE_VERSION", $"{request.SourceSystem}/{request.BusinessObject}",
            null, Json.Serialize(new
            {
                request.SourceField,
                request.TargetField,
                version = nextVersion,
                rule = ruleCode
            }));
        return Api(new { id, version = nextVersion });
    }

    [HttpPut("{id:long}/toggle")]
    [RequirePermission("mapping:edit")]
    public async Task<ActionResult> Toggle(long id, [FromBody] Dictionary<string, bool> body)
    {
        var entity = await _db.Queryable<CfgFieldMapping>().Where(m => m.Id == id && !m.IsDeleted).FirstAsync()
                     ?? throw BizException.NotFound("映射规则不存在");
        var enabled = body.TryGetValue("enabled", out var value) && value;
        entity.Enabled = enabled;
        entity.UpdatedBy = Ctx.UserId;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.Updateable(entity).ExecuteCommandAsync();
        await _audit.WriteAsync(HttpContext, "字段映射", enabled ? "ENABLE" : "DISABLE", $"{entity.SourceField}->{entity.TargetField}");
        return Api(new { enabled });
    }

    /// <summary>映射试算：提交样例报文，返回标准化结果，不写库。</summary>
    [HttpPost("preview")]
    [RequirePermission("mapping:view")]
    public ActionResult Preview([FromBody] MappingPreviewRequest request)
    {
        if (request.Payload is not JsonObject payload)
            throw BizException.Invalid("样例报文必须为 JSON 对象");

        try
        {
            var normalized = _engine.Normalize(request.SourceSystem, request.BusinessObject, payload, request.Version);
            return Api(new
            {
                success = true,
                idempotentKey = normalized.IdempotentKey,
                main = normalized.Main,
                items = normalized.Items,
                itemErrors = normalized.ItemErrors.Select(e => new { line = e.Line, code = e.Code, message = e.Message })
            });
        }
        catch (MappingException ex)
        {
            return Api(new { success = false, errorCode = ex.Code, errorMessage = ex.Message });
        }
    }
}
