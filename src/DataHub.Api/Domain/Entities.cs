using SqlSugar;

namespace DataHub.Api.Domain;

// ---------------------------------------------------------------------
// 身份与权限
// ---------------------------------------------------------------------
[SugarTable("sys_org")]
public class SysOrg
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "org_code")] public string OrgCode { get; set; } = "";
    [SugarColumn(ColumnName = "org_name")] public string OrgName { get; set; } = "";
    [SugarColumn(ColumnName = "org_type")] public string OrgType { get; set; } = "DEPT";
    [SugarColumn(ColumnName = "parent_id")] public long? ParentId { get; set; }
    [SugarColumn(ColumnName = "kingdee_org_id")] public string? KingdeeOrgId { get; set; }
    [SugarColumn(ColumnName = "u9_org_id")] public string? U9OrgId { get; set; }
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("sys_user")]
public class SysUser
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "user_name")] public string UserName { get; set; } = "";
    [SugarColumn(ColumnName = "display_name")] public string DisplayName { get; set; } = "";
    [SugarColumn(ColumnName = "password_hash")] public string PasswordHash { get; set; } = "";
    [SugarColumn(ColumnName = "email")] public string? Email { get; set; }
    [SugarColumn(ColumnName = "phone")] public string? Phone { get; set; }
    [SugarColumn(ColumnName = "org_id")] public long OrgId { get; set; }
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "failed_attempts")] public int FailedAttempts { get; set; }
    [SugarColumn(ColumnName = "last_login_at", ColumnDataType = "timestamptz")] public DateTime? LastLoginAt { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("sys_role")]
public class SysRole
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "role_code")] public string RoleCode { get; set; } = "";
    [SugarColumn(ColumnName = "role_name")] public string RoleName { get; set; } = "";
    [SugarColumn(ColumnName = "role_type")] public string RoleType { get; set; } = "BUSINESS";
    [SugarColumn(ColumnName = "is_built_in")] public bool IsBuiltIn { get; set; }
    [SugarColumn(ColumnName = "remark")] public string? Remark { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("sys_permission")]
public class SysPermission
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "perm_code")] public string PermCode { get; set; } = "";
    [SugarColumn(ColumnName = "perm_type")] public string PermType { get; set; } = "API";
    [SugarColumn(ColumnName = "resource_path")] public string ResourcePath { get; set; } = "";
    [SugarColumn(ColumnName = "perm_name")] public string? PermName { get; set; }
    [SugarColumn(ColumnName = "module")] public string? Module { get; set; }
    [SugarColumn(ColumnName = "sort_no")] public int SortNo { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("sys_user_role")]
public class SysUserRole
{
    [SugarColumn(ColumnName = "user_id", IsPrimaryKey = true)] public long UserId { get; set; }
    [SugarColumn(ColumnName = "role_id", IsPrimaryKey = true)] public long RoleId { get; set; }
    [SugarColumn(ColumnName = "grant_by")] public long? GrantBy { get; set; }
    [SugarColumn(ColumnName = "grant_at", IsOnlyIgnoreInsert = true)] public DateTime GrantAt { get; set; }
    [SugarColumn(ColumnName = "expire_at", ColumnDataType = "timestamptz")] public DateTime? ExpireAt { get; set; }
}

[SugarTable("sys_role_permission")]
public class SysRolePermission
{
    [SugarColumn(ColumnName = "role_id", IsPrimaryKey = true)] public long RoleId { get; set; }
    [SugarColumn(ColumnName = "permission_id", IsPrimaryKey = true)] public long PermissionId { get; set; }
}

[SugarTable("sys_data_scope")]
public class SysDataScope
{
    [SugarColumn(ColumnName = "role_id", IsPrimaryKey = true)] public long RoleId { get; set; }
    [SugarColumn(ColumnName = "scope_type")] public string ScopeType { get; set; } = "SELF";
    [SugarColumn(ColumnName = "org_ids")] public string OrgIds { get; set; } = "[]";
    [SugarColumn(ColumnName = "factory_ids")] public string FactoryIds { get; set; } = "[]";
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("sys_audit_log")]public class SysAuditLog
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "operator_id")] public long? OperatorId { get; set; }
    [SugarColumn(ColumnName = "operator_name")] public string? OperatorName { get; set; }
    [SugarColumn(ColumnName = "operator_ip")] public string? OperatorIp { get; set; }
    [SugarColumn(ColumnName = "module")] public string Module { get; set; } = "";
    [SugarColumn(ColumnName = "action")] public string Action { get; set; } = "";
    [SugarColumn(ColumnName = "target_key")] public string? TargetKey { get; set; }
    [SugarColumn(ColumnName = "before_summary")] public string? BeforeSummary { get; set; }
    [SugarColumn(ColumnName = "after_summary")] public string? AfterSummary { get; set; }
    [SugarColumn(ColumnName = "result")] public string Result { get; set; } = "SUCCESS";
    [SugarColumn(ColumnName = "trace_id")] public string? TraceId { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
}

[SugarTable("sys_password_history")]
public class SysPasswordHistory
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "user_id")] public long UserId { get; set; }
    [SugarColumn(ColumnName = "password_hash")] public string PasswordHash { get; set; } = "";
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
}

// ---------------------------------------------------------------------
// 数据源、字段映射与主数据
// ---------------------------------------------------------------------
[SugarTable("cfg_connector")]
public class CfgConnector
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "system_type")] public string SystemType { get; set; } = "U9_CLOUD";
    [SugarColumn(ColumnName = "connector_name")] public string ConnectorName { get; set; } = "";
    [SugarColumn(ColumnName = "endpoint")] public string Endpoint { get; set; } = "";
    [SugarColumn(ColumnName = "account_id")] public string AccountId { get; set; } = "";
    [SugarColumn(ColumnName = "auth_type")] public string AuthType { get; set; } = "APPSECRET";
    [SugarColumn(ColumnName = "credentials_ref")] public string CredentialsRef { get; set; } = "";
    [SugarColumn(ColumnName = "page_size")] public int PageSize { get; set; } = 500;
    [SugarColumn(ColumnName = "org_id")] public long? OrgId { get; set; }
    [SugarColumn(ColumnName = "enabled")] public bool Enabled { get; set; } = true;
    [SugarColumn(ColumnName = "last_test_at", ColumnDataType = "timestamptz")] public DateTime? LastTestAt { get; set; }
    [SugarColumn(ColumnName = "last_test_result")] public string? LastTestResult { get; set; }
    [SugarColumn(ColumnName = "last_success_at", ColumnDataType = "timestamptz")] public DateTime? LastSuccessAt { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("cfg_field_mapping")]
public class CfgFieldMapping
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "source_system")] public string SourceSystem { get; set; } = "";
    [SugarColumn(ColumnName = "business_object")] public string BusinessObject { get; set; } = "";
    [SugarColumn(ColumnName = "source_field")] public string SourceField { get; set; } = "";
    [SugarColumn(ColumnName = "target_field")] public string TargetField { get; set; } = "";
    [SugarColumn(ColumnName = "transform_rule")] public string TransformRule { get; set; } = "{}";
    [SugarColumn(ColumnName = "version")] public int Version { get; set; } = 1;
    [SugarColumn(ColumnName = "enabled")] public bool Enabled { get; set; } = true;
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("mdm_partner_mapping")]
public class MdmPartnerMapping
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "object_type")] public string ObjectType { get; set; } = "";
    [SugarColumn(ColumnName = "std_code")] public string StdCode { get; set; } = "";
    [SugarColumn(ColumnName = "std_name")] public string? StdName { get; set; }
    [SugarColumn(ColumnName = "kingdee_code")] public string? KingdeeCode { get; set; }
    [SugarColumn(ColumnName = "u9_code")] public string? U9Code { get; set; }
    [SugarColumn(ColumnName = "mapping_type")] public string MappingType { get; set; } = "1:1";
    [SugarColumn(ColumnName = "valid_from", ColumnDataType = "date")] public DateTime ValidFrom { get; set; } = DateTime.UtcNow.Date;
    [SugarColumn(ColumnName = "valid_to", ColumnDataType = "date")] public DateTime? ValidTo { get; set; }
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("mdm_material")]
public class MdmMaterial
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "std_code")] public string StdCode { get; set; } = "";
    [SugarColumn(ColumnName = "material_name")] public string MaterialName { get; set; } = "";
    [SugarColumn(ColumnName = "spec")] public string? Spec { get; set; }
    [SugarColumn(ColumnName = "unit_std_code")] public string? UnitStdCode { get; set; }
    [SugarColumn(ColumnName = "material_group")] public string? MaterialGroup { get; set; }
    [SugarColumn(ColumnName = "tax_rate")] public decimal? TaxRate { get; set; }
    [SugarColumn(ColumnName = "org_id")] public long OrgId { get; set; }
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "source_updated_at", ColumnDataType = "timestamptz")] public DateTime? SourceUpdatedAt { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("mdm_partner")]
public class MdmPartner
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "object_type")] public string ObjectType { get; set; } = "CUSTOMER";
    [SugarColumn(ColumnName = "std_code")] public string StdCode { get; set; } = "";
    [SugarColumn(ColumnName = "partner_name")] public string PartnerName { get; set; } = "";
    [SugarColumn(ColumnName = "credit_code")] public string? CreditCode { get; set; }
    [SugarColumn(ColumnName = "kingdee_code")] public string? KingdeeCode { get; set; }
    [SugarColumn(ColumnName = "u9_code")] public string? U9Code { get; set; }
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("mdm_employee")]
public class MdmEmployee
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "employee_no")] public string EmployeeNo { get; set; } = "";
    [SugarColumn(ColumnName = "employee_name")] public string EmployeeName { get; set; } = "";
    [SugarColumn(ColumnName = "dept_code")] public string? DeptCode { get; set; }
    [SugarColumn(ColumnName = "org_id")] public long? OrgId { get; set; }
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

// ---------------------------------------------------------------------
// 贴源、标准单据与汇总
// ---------------------------------------------------------------------
[SugarTable("ods_raw_message")]
public class OdsRawMessage
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "batch_no")] public string BatchNo { get; set; } = "";
    [SugarColumn(ColumnName = "source_system")] public string SourceSystem { get; set; } = "";
    [SugarColumn(ColumnName = "business_object")] public string BusinessObject { get; set; } = "";
    [SugarColumn(ColumnName = "idempotent_key")] public string? IdempotentKey { get; set; }
    [SugarColumn(ColumnName = "payload")] public string Payload { get; set; } = "{}";
    [SugarColumn(ColumnName = "payload_hash")] public string PayloadHash { get; set; } = "";
    [SugarColumn(ColumnName = "received_at", IsOnlyIgnoreInsert = true)] public DateTime ReceivedAt { get; set; }
}

[SugarTable("dwd_standard_order")]
public class DwdStandardOrder
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "batch_no")] public string BatchNo { get; set; } = "";
    [SugarColumn(ColumnName = "source_system")] public string SourceSystem { get; set; } = "";
    [SugarColumn(ColumnName = "source_bill_no")] public string SourceBillNo { get; set; } = "";
    [SugarColumn(ColumnName = "source_order_no")] public string? SourceOrderNo { get; set; }
    [SugarColumn(ColumnName = "bill_type")] public string BillType { get; set; } = "";
    [SugarColumn(ColumnName = "bill_no")] public string BillNo { get; set; } = "";
    [SugarColumn(ColumnName = "org_id")] public long OrgId { get; set; }
    [SugarColumn(ColumnName = "partner_std_code")] public string? PartnerStdCode { get; set; }
    [SugarColumn(ColumnName = "idempotent_key")] public string IdempotentKey { get; set; } = "";
    [SugarColumn(ColumnName = "amount")] public decimal Amount { get; set; }
    [SugarColumn(ColumnName = "currency")] public string Currency { get; set; } = "CNY";
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "RECEIVED";
    [SugarColumn(ColumnName = "period")] public string? Period { get; set; }
    [SugarColumn(ColumnName = "sync_flag")] public bool SyncFlag { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("dwd_standard_order_item")]
public class DwdStandardOrderItem
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "order_id")] public long OrderId { get; set; }
    [SugarColumn(ColumnName = "line_no")] public int LineNo { get; set; }
    [SugarColumn(ColumnName = "material_std_code")] public string MaterialStdCode { get; set; } = "";
    [SugarColumn(ColumnName = "qty")] public decimal Qty { get; set; }
    [SugarColumn(ColumnName = "unit_code")] public string? UnitCode { get; set; }
    [SugarColumn(ColumnName = "price")] public decimal? Price { get; set; }
    [SugarColumn(ColumnName = "amount")] public decimal? Amount { get; set; }
    [SugarColumn(ColumnName = "tax_amount")] public decimal? TaxAmount { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

[SugarTable("dws_reconcile_summary")]
public class DwsReconcileSummary
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "org_id")] public long OrgId { get; set; }
    [SugarColumn(ColumnName = "period")] public string Period { get; set; } = "";
    [SugarColumn(ColumnName = "source_order_no")] public string SourceOrderNo { get; set; } = "";
    [SugarColumn(ColumnName = "match_status")] public string MatchStatus { get; set; } = "MATCHED";
    [SugarColumn(ColumnName = "biz_count")] public int BizCount { get; set; }
    [SugarColumn(ColumnName = "fin_count")] public int FinCount { get; set; }
    [SugarColumn(ColumnName = "biz_amount")] public decimal BizAmount { get; set; }
    [SugarColumn(ColumnName = "fin_amount")] public decimal FinAmount { get; set; }
    [SugarColumn(ColumnName = "diff_amount")] public decimal DiffAmount { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

// ---------------------------------------------------------------------
// 调度与批次日志
// ---------------------------------------------------------------------
[SugarTable("job_sync_task")]
public class JobSyncTask
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "job_code")] public string JobCode { get; set; } = "";
    [SugarColumn(ColumnName = "job_name")] public string JobName { get; set; } = "";
    [SugarColumn(ColumnName = "connector_id")] public long ConnectorId { get; set; }
    [SugarColumn(ColumnName = "business_object")] public string BusinessObject { get; set; } = "";
    [SugarColumn(ColumnName = "sync_mode")] public string SyncMode { get; set; } = "INCREMENTAL";
    [SugarColumn(ColumnName = "cron_expr")] public string CronExpr { get; set; } = "";
    [SugarColumn(ColumnName = "overlap_minutes")] public int OverlapMinutes { get; set; } = 5;
    [SugarColumn(ColumnName = "page_size")] public int PageSize { get; set; } = 500;
    [SugarColumn(ColumnName = "max_pages")] public int MaxPages { get; set; } = 100;
    [SugarColumn(ColumnName = "idempotent_keys")] public string IdempotentKeys { get; set; } = "[]";
    [SugarColumn(ColumnName = "mapping_version")] public int? MappingVersion { get; set; }
    [SugarColumn(ColumnName = "retry_count")] public int RetryCount { get; set; } = 3;
    [SugarColumn(ColumnName = "enabled")] public bool Enabled { get; set; } = true;
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("job_watermark")]
public class JobWatermark
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "task_id")] public long TaskId { get; set; }
    [SugarColumn(ColumnName = "watermark_value", ColumnDataType = "timestamptz")] public DateTime? WatermarkValue { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

[SugarTable("job_watermark_log")]
public class JobWatermarkLog
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "task_id")] public long TaskId { get; set; }
    [SugarColumn(ColumnName = "old_value", ColumnDataType = "timestamptz")] public DateTime? OldValue { get; set; }
    [SugarColumn(ColumnName = "new_value", ColumnDataType = "timestamptz")] public DateTime? NewValue { get; set; }
    [SugarColumn(ColumnName = "batch_no")] public string? BatchNo { get; set; }
    [SugarColumn(ColumnName = "reason")] public string? Reason { get; set; }
    [SugarColumn(ColumnName = "operator_id")] public long? OperatorId { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
}

[SugarTable("job_sync_batch")]
public class JobSyncBatch
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "batch_no")] public string BatchNo { get; set; } = "";
    [SugarColumn(ColumnName = "task_id")] public long TaskId { get; set; }
    [SugarColumn(ColumnName = "connector_id")] public long? ConnectorId { get; set; }
    [SugarColumn(ColumnName = "trigger_type")] public string TriggerType { get; set; } = "MANUAL";
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "RUNNING";
    [SugarColumn(ColumnName = "watermark_start", ColumnDataType = "timestamptz")] public DateTime? WatermarkStart { get; set; }
    [SugarColumn(ColumnName = "watermark_end", ColumnDataType = "timestamptz")] public DateTime? WatermarkEnd { get; set; }
    [SugarColumn(ColumnName = "ok_count")] public int OkCount { get; set; }
    [SugarColumn(ColumnName = "fail_count")] public int FailCount { get; set; }
    [SugarColumn(ColumnName = "skip_count")] public int SkipCount { get; set; }
    [SugarColumn(ColumnName = "request_params")] public string? RequestParams { get; set; }
    [SugarColumn(ColumnName = "message")] public string? Message { get; set; }
    [SugarColumn(ColumnName = "trace_id")] public string? TraceId { get; set; }
    [SugarColumn(ColumnName = "elapsed_ms")] public int? ElapsedMs { get; set; }
    [SugarColumn(ColumnName = "started_at", ColumnDataType = "timestamptz")] public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "finished_at", ColumnDataType = "timestamptz")] public DateTime? FinishedAt { get; set; }
}

[SugarTable("job_sync_error")]
public class JobSyncError
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "batch_no")] public string BatchNo { get; set; } = "";
    [SugarColumn(ColumnName = "task_id")] public long? TaskId { get; set; }
    [SugarColumn(ColumnName = "source_system")] public string? SourceSystem { get; set; }
    [SugarColumn(ColumnName = "idempotent_key")] public string? IdempotentKey { get; set; }
    [SugarColumn(ColumnName = "error_code")] public string ErrorCode { get; set; } = "";
    [SugarColumn(ColumnName = "error_message")] public string ErrorMessage { get; set; } = "";
    [SugarColumn(ColumnName = "raw_excerpt")] public string? RawExcerpt { get; set; }
    [SugarColumn(ColumnName = "retried")] public bool Retried { get; set; }
    [SugarColumn(ColumnName = "retry_count")] public int RetryCount { get; set; }
    [SugarColumn(ColumnName = "last_retry_at", ColumnDataType = "timestamptz")] public DateTime? LastRetryAt { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
}

// ---------------------------------------------------------------------
// 下游应用授权与订阅
// ---------------------------------------------------------------------
[SugarTable("app_client")]
public class AppClient
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "app_name")] public string AppName { get; set; } = "";
    [SugarColumn(ColumnName = "app_key")] public string AppKey { get; set; } = "";
    [SugarColumn(ColumnName = "secret_hash")] public string SecretHash { get; set; } = "";
    [SugarColumn(ColumnName = "credentials_ref")] public string? CredentialsRef { get; set; }
    [SugarColumn(ColumnName = "perm_codes")] public string PermCodes { get; set; } = "[]";
    [SugarColumn(ColumnName = "org_scope")] public string OrgScope { get; set; } = "CUSTOM";
    [SugarColumn(ColumnName = "org_ids")] public string OrgIds { get; set; } = "[]";
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "ACTIVE";
    [SugarColumn(ColumnName = "expire_at", ColumnDataType = "timestamptz")] public DateTime? ExpireAt { get; set; }
    [SugarColumn(ColumnName = "last_used_at", ColumnDataType = "timestamptz")] public DateTime? LastUsedAt { get; set; }
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("app_subscription")]
public class AppSubscription
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "app_id")] public long AppId { get; set; }
    [SugarColumn(ColumnName = "topic")] public string Topic { get; set; } = "STANDARD_ORDER";
    [SugarColumn(ColumnName = "callback_url")] public string CallbackUrl { get; set; } = "";
    [SugarColumn(ColumnName = "batch_granularity")] public string BatchGranularity { get; set; } = "BATCH";
    [SugarColumn(ColumnName = "retry_policy")] public string RetryPolicy { get; set; } = "{\"max\":3,\"delays\":[1,5,15]}";
    [SugarColumn(ColumnName = "enabled")] public bool Enabled { get; set; } = true;
    [SugarColumn(ColumnName = "created_by")] public long? CreatedBy { get; set; }
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
    [SugarColumn(ColumnName = "updated_by")] public long? UpdatedBy { get; set; }
    [SugarColumn(ColumnName = "updated_at", ColumnDataType = "timestamptz")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    [SugarColumn(ColumnName = "is_deleted")] public bool IsDeleted { get; set; }
}

[SugarTable("app_subscription_log")]
public class AppSubscriptionLog
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    [SugarColumn(ColumnName = "subscription_id")] public long SubscriptionId { get; set; }
    [SugarColumn(ColumnName = "batch_no")] public string? BatchNo { get; set; }
    [SugarColumn(ColumnName = "event_type")] public string EventType { get; set; } = "";
    [SugarColumn(ColumnName = "payload")] public string? Payload { get; set; }
    [SugarColumn(ColumnName = "http_status")] public int? HttpStatus { get; set; }
    [SugarColumn(ColumnName = "response_excerpt")] public string? ResponseExcerpt { get; set; }
    [SugarColumn(ColumnName = "attempt")] public int Attempt { get; set; } = 1;
    [SugarColumn(ColumnName = "status")] public string Status { get; set; } = "SUCCESS";
    [SugarColumn(ColumnName = "created_at", IsOnlyIgnoreInsert = true)] public DateTime CreatedAt { get; set; }
}
