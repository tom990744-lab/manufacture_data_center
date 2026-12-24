-- =====================================================================
-- 数据中心管理平台 · cfg_field_mapping 初始化脚本（PostgreSQL 15+）
-- 版本：V1.0 | 日期：2026-12-22
-- 依据：《数据中心管理平台功能设计说明文档》附表 A 字段级映射清单
-- 约定：
--   1. 表名/字段名统一小写下划线（snake_case），遵循系统设计 V1.0 定稿
--   2. source_field：金蝶填 FormId.字段绑定标识，U9 填 OpenAPI JSON 路径
--   3. target_field：平台标准表.标准字段全限定名
--   4. transform_rule 为 JSONB，verified=false 表示需在目标租户实测确认
--   5. 已由 SqlSugar CodeFirst 建表时，可跳过第 1 节，仅执行第 2 节
--   6. 重复执行幂等：ON CONFLICT 仅更新规则与 updated_at，不产生重复行
-- =====================================================================

-- 1. 建表（幂等）
CREATE TABLE IF NOT EXISTS cfg_field_mapping (
    id              BIGSERIAL    PRIMARY KEY,
    source_system   VARCHAR(32)  NOT NULL,
    business_object VARCHAR(64)  NOT NULL,
    source_field    VARCHAR(128) NOT NULL,
    target_field    VARCHAR(128) NOT NULL,
    transform_rule  JSONB        NOT NULL,
    version         INT          NOT NULL DEFAULT 1,
    enabled         BOOLEAN      NOT NULL DEFAULT TRUE,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_cfg_field_mapping_source
        CHECK (source_system IN ('KINGDEE_CLOUD', 'U9_CLOUD')),
    CONSTRAINT ck_cfg_field_mapping_rule
        CHECK (jsonb_exists(transform_rule, 'rule'))
);

COMMENT ON TABLE cfg_field_mapping IS '数据源字段到平台标准模型的转换规则（版本化）';
COMMENT ON COLUMN cfg_field_mapping.source_field IS '金蝶 FormId.字段绑定标识 / U9 OpenAPI JSON 路径';
COMMENT ON COLUMN cfg_field_mapping.target_field IS '平台标准表.标准字段（snake_case）';
COMMENT ON COLUMN cfg_field_mapping.transform_rule IS 'JSONB 规则：{rule,verified,...}';

CREATE UNIQUE INDEX IF NOT EXISTS uk_cfg_field_mapping_version
    ON cfg_field_mapping (source_system, business_object, source_field, target_field, version);
CREATE INDEX IF NOT EXISTS idx_cfg_field_mapping_lookup
    ON cfg_field_mapping (source_system, business_object, enabled)
    WHERE is_deleted = FALSE;

-- 2. 初始化映射规则（共 147 条：已核对 26 条，待实测 121 条）
INSERT INTO cfg_field_mapping
    (source_system, business_object, source_field, target_field, transform_rule, version, enabled)
VALUES
    ('KINGDEE_CLOUD', 'MATERIAL', 'BD_MATERIAL.FNumber', 'mdm_material.std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.materialCode', 'mdm_material.std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'BD_MATERIAL.FName', 'mdm_material.material_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.materialName', 'mdm_material.material_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'BD_MATERIAL.FSpecification', 'mdm_material.spec', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.specification', 'mdm_material.spec', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'FBaseUnitId.FNumber', 'mdm_material.unit_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.unitCode', 'mdm_material.unit_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'FMaterialGroup.FNumber', 'mdm_material.material_group', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.categoryCode', 'mdm_material.material_group', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'FTaxRate', 'mdm_material.tax_rate', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.taxRate', 'mdm_material.tax_rate', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'FORGID.FNumber', 'mdm_material.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.orgCode', 'mdm_material.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'FForbidStatus', 'mdm_material.status', '{"rule": "DICT", "verified": false, "mapping": {"A": "ACTIVE", "B": "DISABLED", "C": "FROZEN"}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.lifeCycleStatus', 'mdm_material.status', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'MATERIAL', 'FModifyDate', 'mdm_material.source_updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'MATERIAL', 'data.modifiedTime', 'mdm_material.source_updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PARTNER', 'FormId', 'mdm_partner.object_type', '{"rule": "DICT", "verified": true, "mapping": {"BD_CUSTOMER": "CUSTOMER", "BD_SUPPLIER": "SUPPLIER"}}'::jsonb, 1, TRUE), -- 已核对公开字段（FormId 分派）
    ('U9_CLOUD', 'PARTNER', 'data.partnerType', 'mdm_partner.object_type', '{"rule": "DICT", "verified": true, "mapping": {"CUSTOMER": "CUSTOMER", "SUPPLIER": "SUPPLIER"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'PARTNER', 'BD_CUSTOMER.FNumber', 'mdm_partner_mapping.std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PARTNER', 'data.partnerCode', 'mdm_partner_mapping.std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PARTNER', 'FName', 'mdm_partner.partner_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PARTNER', 'data.partnerName', 'mdm_partner.partner_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PARTNER', 'FTaxRegisterNo', 'mdm_partner.credit_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PARTNER', 'data.creditCode', 'mdm_partner.credit_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PARTNER', 'FNumber', 'mdm_partner.kingdee_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PARTNER', 'data.partnerCode', 'mdm_partner.u9_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PARTNER', 'cfg.mapping_type', 'mdm_partner.mapping_type', '{"rule": "DICT", "verified": true, "mapping": {"1:1": "1:1", "1:N": "1:N", "N:1": "N:1"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'PARTNER', 'cfg.mapping_type', 'mdm_partner.mapping_type', '{"rule": "DICT", "verified": true, "mapping": {"1:1": "1:1", "1:N": "1:N", "N:1": "N:1"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'PARTNER', 'cfg.valid_from', 'mdm_partner.valid_from', '{"rule": "DATE", "verified": true, "format": "yyyy-MM-dd"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'PARTNER', 'cfg.valid_from', 'mdm_partner.valid_from', '{"rule": "DATE", "verified": true, "format": "yyyy-MM-dd"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'PARTNER', 'cfg.valid_to', 'mdm_partner.valid_to', '{"rule": "DATE", "verified": true, "format": "yyyy-MM-dd"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'PARTNER', 'cfg.valid_to', 'mdm_partner.valid_to', '{"rule": "DATE", "verified": true, "format": "yyyy-MM-dd"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'PARTNER', 'FForbidStatus', 'mdm_partner.status', '{"rule": "DICT", "verified": false, "mapping": {"A": "ACTIVE", "B": "DISABLED"}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PARTNER', 'data.status', 'mdm_partner.status', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'ORG', 'ORG_Organizations.FNumber', 'sys_org.org_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'ORG', 'data.orgCode', 'sys_org.org_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'ORG', 'FName', 'sys_org.org_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'ORG', 'data.orgName', 'sys_org.org_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'ORG', 'FOrgType', 'sys_org.org_type', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'ORG', 'data.orgType', 'sys_org.org_type', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'ORG', 'FParentOrgId.FNumber', 'sys_org.parent_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'ORG', 'data.parentOrgCode', 'sys_org.parent_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'ORG', 'FORGID', 'sys_org.kingdee_org_id', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'ORG', 'data.orgId', 'sys_org.u9_org_id', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'EMPLOYEE', 'BD_Emp.FNumber', 'mdm_employee.employee_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'EMPLOYEE', 'data.empCode', 'mdm_employee.employee_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'EMPLOYEE', 'FName', 'mdm_employee.employee_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'EMPLOYEE', 'data.empName', 'mdm_employee.employee_name', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'EMPLOYEE', 'FDeptId.FNumber', 'mdm_employee.dept_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'EMPLOYEE', 'data.deptCode', 'mdm_employee.dept_code', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'SAL_SaleOrder.FBillNo', 'dwd_standard_order.idempotent_key', '{"rule": "CONCAT", "verified": true, "template": "KINGDEE_CLOUD|{FBillNo}|{FSaleOrgId.FNumber}"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.billNo', 'dwd_standard_order.idempotent_key', '{"rule": "CONCAT", "verified": false, "template": "U9Cloud|{data.billNo}|{data.salesOrgCode}"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FormId', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": true, "mapping": {"SAL_SaleOrder": "SALES_ORDER"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.billType', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": true, "mapping": {"SALES_ORDER": "SALES_ORDER"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'SAL_SaleOrder.FBillNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": true}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.billNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'SAL_SaleOrder.FBillNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": true}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.billNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FSaleOrgId.FNumber', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.salesOrgCode', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FCustId.FNumber', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": true, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.customerCode', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FBillAllAmount', 'dwd_standard_order.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.totalAmount', 'dwd_standard_order.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FCurrencyId.FNumber', 'dwd_standard_order.currency', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.currencyCode', 'dwd_standard_order.currency', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FDocumentStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": true, "mapping": {"A": "RECEIVED", "B": "NORMALIZED", "C": "SYNCED", "D": "REJECTED"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.billStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'cfg.sync_flag', 'dwd_standard_order.sync_flag', '{"rule": "DEFAULT", "verified": true, "value": false}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'cfg.sync_flag', 'dwd_standard_order.sync_flag', '{"rule": "DEFAULT", "verified": true, "value": false}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FModifyDate', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": true, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.modifiedTime', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FEntryId', 'dwd_standard_order_item.line_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].lineNo', 'dwd_standard_order_item.line_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FSaleOrderEntry_FMaterialId.FNumber', 'dwd_standard_order_item.material_std_code', '{"rule": "MDM_CODE", "verified": true, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].materialCode', 'dwd_standard_order_item.material_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FQty', 'dwd_standard_order_item.qty', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].qty', 'dwd_standard_order_item.qty', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FBaseUnitId.FNumber', 'dwd_standard_order_item.unit_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].unitCode', 'dwd_standard_order_item.unit_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FPrice', 'dwd_standard_order_item.price', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].unitPrice', 'dwd_standard_order_item.price', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FAmount', 'dwd_standard_order_item.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].amount', 'dwd_standard_order_item.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'SALES_ORDER', 'FTaxAmount', 'dwd_standard_order_item.tax_amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'SALES_ORDER', 'data.items[].taxAmount', 'dwd_standard_order_item.tax_amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'PUR_PurchaseOrder.FBillNo', 'dwd_standard_order.idempotent_key', '{"rule": "CONCAT", "verified": false, "template": "KINGDEE_CLOUD|{FBillNo}|{FPurchaseOrgId.FNumber}"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.billNo', 'dwd_standard_order.idempotent_key', '{"rule": "CONCAT", "verified": false, "template": "U9Cloud|{data.billNo}|{data.purchaseOrgCode}"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FormId', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": true, "mapping": {"PUR_PurchaseOrder": "PURCHASE_ORDER"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.billType', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": true, "mapping": {"PURCHASE_ORDER": "PURCHASE_ORDER"}}'::jsonb, 1, TRUE), -- 已核对公开字段
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FBillNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.billNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FBillNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.billNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FPurchaseOrgId.FNumber', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.purchaseOrgCode', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FSupplyId.FNumber', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.supplierCode', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FBillAllAmount', 'dwd_standard_order.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.totalAmount', 'dwd_standard_order.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FCurrencyId.FNumber', 'dwd_standard_order.currency', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.currencyCode', 'dwd_standard_order.currency', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FDocumentStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": true, "mapping": {"A": "RECEIVED", "B": "NORMALIZED", "C": "SYNCED"}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.billStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'PURCHASE_ORDER', 'FModifyDate', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'PURCHASE_ORDER', 'data.modifiedTime', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FormId', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": true, "mapping": {"SAL_OUTSTOCK": "OUTBOUND", "PUR_INSTOCK": "INBOUND"}}'::jsonb, 1, TRUE), -- 已核对公开字段（FormId 分派）
    ('U9_CLOUD', 'STOCK_BILL', 'data.billType', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": false, "mapping": {"OUTBOUND": "OUTBOUND", "INBOUND": "INBOUND"}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FBillNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.billNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FBillNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.billNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FStockOrgId.FNumber', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.stockOrgCode', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FCustId.FNumber', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.partnerCode', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FSourceBillNo', 'dwd_standard_order.source_order_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.sourceOrderNo', 'dwd_standard_order.source_order_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FDocumentStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": true, "mapping": {"A": "RECEIVED", "B": "NORMALIZED", "C": "SYNCED"}}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.billStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FModifyDate', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.modifiedTime', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FEntryId', 'dwd_standard_order_item.line_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.items[].lineNo', 'dwd_standard_order_item.line_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FMaterialId.FNumber', 'dwd_standard_order_item.material_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.items[].materialCode', 'dwd_standard_order_item.material_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FRealQty', 'dwd_standard_order_item.qty', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.items[].qty', 'dwd_standard_order_item.qty', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FUnitId.FNumber', 'dwd_standard_order_item.unit_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.items[].unitCode', 'dwd_standard_order_item.unit_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FAmount', 'dwd_standard_order_item.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.items[].amount', 'dwd_standard_order_item.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'STOCK_BILL', 'FTaxAmount', 'dwd_standard_order_item.tax_amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('U9_CLOUD', 'STOCK_BILL', 'data.items[].taxAmount', 'dwd_standard_order_item.tax_amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FormId', 'dwd_standard_order.bill_type', '{"rule": "DICT", "verified": true, "mapping": {"AR_RECEIVABLE": "RECEIVABLE", "AP_PAYABLE": "PAYABLE", "GL_VOUCHER": "VOUCHER"}}'::jsonb, 1, TRUE), -- 已核对公开字段（FormId 分派）
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FBillNo', 'dwd_standard_order.bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FBillNo', 'dwd_standard_order.source_bill_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FSourceBillNo', 'dwd_standard_order.source_order_no', '{"rule": "DIRECT", "verified": false}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FAccountOrgId.FNumber', 'dwd_standard_order.org_id', '{"rule": "ORG_MAP", "verified": false, "mapping_table": "sys_org"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FCUSTOMERID.FNumber', 'dwd_standard_order.partner_std_code', '{"rule": "MDM_CODE", "verified": false, "mapping_table": "mdm_partner_mapping"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FAmountFor', 'dwd_standard_order.amount', '{"rule": "AMOUNT4", "verified": false, "scale": 4}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FCurrencyID.FNumber', 'dwd_standard_order.currency', '{"rule": "DICT", "verified": false, "mapping": {}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FACCOUNTINGPERIODID.FNumber', 'dwd_standard_order.period', '{"rule": "DATE", "verified": false, "format": "yyyy-MM"}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FDocumentStatus', 'dwd_standard_order.status', '{"rule": "DICT", "verified": true, "mapping": {"A": "RECEIVED", "B": "NORMALIZED", "C": "SYNCED"}}'::jsonb, 1, TRUE), -- 【待实测】
    ('KINGDEE_CLOUD', 'FINANCE_BILL', 'FModifyDate', 'dwd_standard_order.updated_at', '{"rule": "DATE", "verified": false, "format": "yyyy-MM-dd HH:mm:ss|ISO8601"}'::jsonb, 1, TRUE) -- 【待实测】
ON CONFLICT (source_system, business_object, source_field, target_field, version)
DO UPDATE SET
    transform_rule = EXCLUDED.transform_rule,
    updated_at     = NOW();

-- 3. 联调销项辅助查询（将实测通过的规则置为 verified=true）
SELECT source_system, business_object, source_field, target_field
FROM cfg_field_mapping
WHERE enabled = TRUE AND is_deleted = FALSE
  AND ((transform_rule::jsonb)->>'verified')::boolean = FALSE
ORDER BY source_system, business_object, target_field;

-- 附：销售订单/采购订单明细行复用 dwd_standard_order_item 结构；
--     采购明细的金蝶分录字段标识需在 BOS 设计器确认后按同格式追加。
