-- =====================================================================
-- 数据中心管理平台 · 演示基线数据（可在生产初始化时裁剪）
-- 说明：为端到端联调准备数据源、同步任务、主数据映射、下游应用与订阅。
--       数据源指向平台内置的 ERP 模拟接口（/mock-erp/*），
--       目标租户联调时将 endpoint 与 credentials_ref 替换为真实地址与密钥引用即可。
-- 版本：V1.0 | 日期：2026-12-23
-- =====================================================================

-- 1. 数据源连接（金蝶云星空 / 用友 U9 Cloud）
INSERT INTO cfg_connector
    (system_type, connector_name, endpoint, account_id, auth_type, credentials_ref, page_size, org_id)
SELECT v.system_type, v.connector_name, v.endpoint, v.account_id, v.auth_type, v.credentials_ref,
       v.page_size, o.id
FROM (VALUES
    ('KINGDEE_CLOUD', '金蝶-集团账套（模拟）', 'http://localhost:5080/mock-erp/kingdee', 'KD-GROUP', 'APPSECRET', 'ENV:KD_APP_SECRET', 500),
    ('U9_CLOUD',      '用友U9-制造账套（模拟）', 'http://localhost:5080/mock-erp/u9',     'U9-TENANT-01', 'OAUTH2', 'ENV:U9_APP_SECRET', 500)
) AS v(system_type, connector_name, endpoint, account_id, auth_type, credentials_ref, page_size)
JOIN sys_org o ON o.org_code = 'ORG-GROUP' AND o.is_deleted = FALSE
ON CONFLICT (system_type, account_id) DO UPDATE SET
    connector_name  = EXCLUDED.connector_name,
    endpoint        = EXCLUDED.endpoint,
    auth_type       = EXCLUDED.auth_type,
    credentials_ref = EXCLUDED.credentials_ref,
    page_size       = EXCLUDED.page_size,
    org_id          = EXCLUDED.org_id,
    is_deleted      = FALSE,
    updated_at      = NOW();

-- 2. 同步任务（订单类分钟级、主数据小时级；默认仅开启销售订单与对账汇总）
INSERT INTO job_sync_task
    (job_code, job_name, connector_id, business_object, sync_mode, cron_expr,
     overlap_minutes, page_size, max_pages, idempotent_keys, retry_count, enabled)
SELECT v.job_code, v.job_name, c.id, v.business_object, v.sync_mode, v.cron_expr,
       v.overlap_minutes, v.page_size, v.max_pages,
       '["source_system","source_bill_no","line_no"]'::jsonb, 3, v.enabled
FROM (VALUES
    ('u9_org_incr',              'U9 组织增量抽取',        'U9_CLOUD',      'ORG',            'INCREMENTAL', '0 0/30 * * * ?', 5, 500, 100, FALSE),
    ('u9_employee_incr',         'U9 人员增量抽取',        'U9_CLOUD',      'EMPLOYEE',       'INCREMENTAL', '0 10 * * * ?',   5, 500, 100, FALSE),
    ('u9_material_incr',         'U9 物料增量抽取',        'U9_CLOUD',      'MATERIAL',       'INCREMENTAL', '0 5 * * * ?',    5, 500, 100, TRUE),
    ('u9_partner_incr',          'U9 客户/供应商增量抽取', 'U9_CLOUD',      'PARTNER',        'INCREMENTAL', '0 15 * * * ?',   5, 500, 100, FALSE),
    ('kingdee_partner_incr',     '金蝶供应商/客户增量抽取','KINGDEE_CLOUD', 'PARTNER',        'INCREMENTAL', '0 20 * * * ?',   5, 500, 100, FALSE),
    ('u9_sales_order_incr',      'U9 销售订单增量抽取',    'U9_CLOUD',      'SALES_ORDER',    'INCREMENTAL', '0 0/5 * * * ?',  5, 500, 100, TRUE),
    ('kingdee_sales_order_incr', '金蝶销售订单反向抽取',   'KINGDEE_CLOUD', 'SALES_ORDER',    'INCREMENTAL', '0 2/5 * * * ?',  5, 500, 100, FALSE),
    ('u9_purchase_order_incr',   'U9 采购订单增量抽取',    'U9_CLOUD',      'PURCHASE_ORDER', 'INCREMENTAL', '0 1/5 * * * ?',  5, 500, 100, FALSE),
    ('u9_stock_bill_incr',       'U9 出入库单增量抽取',    'U9_CLOUD',      'STOCK_BILL',     'INCREMENTAL', '0 3/5 * * * ?',  5, 500, 100, FALSE),
    ('kingdee_stock_bill_incr',  '金蝶出入库单增量抽取',    'KINGDEE_CLOUD', 'STOCK_BILL',     'INCREMENTAL', '0 4/5 * * * ?',  5, 500, 100, FALSE),
    ('kingdee_finance_bill_incr','金蝶收付款与凭证抽取',    'KINGDEE_CLOUD', 'FINANCE_BILL',   'INCREMENTAL', '0 25 * * * ?',   5, 500, 100, FALSE),
    ('dws_reconcile_hourly',     '业财对账小时级预计算',    'KINGDEE_CLOUD', 'RECONCILE',      'FULL',        '0 0 * * * ?',    0, 500, 1,   TRUE)
) AS v(job_code, job_name, source_system, business_object, sync_mode, cron_expr,
       overlap_minutes, page_size, max_pages, enabled)
JOIN cfg_connector c ON c.system_type = v.source_system AND c.is_deleted = FALSE
ON CONFLICT (job_code) DO UPDATE SET
    job_name        = EXCLUDED.job_name,
    connector_id    = EXCLUDED.connector_id,
    business_object = EXCLUDED.business_object,
    sync_mode       = EXCLUDED.sync_mode,
    cron_expr       = EXCLUDED.cron_expr,
    is_deleted      = FALSE,
    updated_at      = NOW();

-- 3. 初始水位线（演示数据的时间戳集中在 2026-12-22 前后）
INSERT INTO job_watermark (task_id, watermark_value)
SELECT t.id, '2026-12-01T00:00:00Z'::timestamptz
FROM job_sync_task t
WHERE t.job_code IN (
    'u9_org_incr', 'u9_employee_incr', 'u9_material_incr', 'u9_partner_incr',
    'kingdee_partner_incr', 'u9_sales_order_incr', 'kingdee_sales_order_incr',
    'u9_purchase_order_incr', 'u9_stock_bill_incr', 'kingdee_stock_bill_incr',
    'kingdee_finance_bill_incr'
)
ON CONFLICT (task_id) DO NOTHING;

-- 4. 主数据编码映射（物料 / 计量单位 / 客户 / 供应商 / 人员）
INSERT INTO mdm_partner_mapping
    (object_type, std_code, std_name, kingdee_code, u9_code, mapping_type, valid_from, valid_to, status)
SELECT v.object_type, v.std_code, v.std_name, v.kingdee_code, v.u9_code, v.mapping_type,
       v.valid_from::date, v.valid_to::date, 'ACTIVE'
FROM (VALUES
    ('MATERIAL', 'MAT-10086', '精密轴承 6205-2RS', 'KD.MAT.10086', 'U9-MAT-10086', '1:1', '2026-01-01', NULL),
    ('MATERIAL', 'MAT-10087', '精密轴承 6206-2RS', 'KD.MAT.10087', 'U9-MAT-10087', '1:1', '2026-01-01', NULL),
    ('UNIT',     'PCS',       '件',                 'KD-UNIT-PCS',  'U9-UNIT-PCS',  '1:1', '2026-01-01', NULL),
    ('CUSTOMER', 'C000123',   '苏州精工装备有限公司', 'KD.CUST.0321', 'U9-CUST-0321', '1:1', '2026-01-01', NULL),
    ('SUPPLIER', 'SUP-0088',  '无锡特钢贸易有限公司', 'KD.SUP.0088',  'U9-SUP-0088',  '1:1', '2026-01-01', NULL),
    ('EMPLOYEE', 'EMP-1001',  '张伟',               NULL,           'U9-EMP-1001',  '1:1', '2026-01-01', NULL)
) AS v(object_type, std_code, std_name, kingdee_code, u9_code, mapping_type, valid_from, valid_to)
WHERE NOT EXISTS (
    SELECT 1 FROM mdm_partner_mapping m
    WHERE m.object_type = v.object_type
      AND m.std_code = v.std_code
      AND COALESCE(m.kingdee_code, '') = COALESCE(v.kingdee_code, '')
      AND COALESCE(m.u9_code, '') = COALESCE(v.u9_code, '')
);

-- 4.1 映射冲突示例（有效期重叠，用于 F04-02“映射冲突”筛选演示）
INSERT INTO mdm_partner_mapping
    (object_type, std_code, std_name, kingdee_code, u9_code, mapping_type, valid_from, valid_to, status)
SELECT 'CUSTOMER', 'C000999', '苏州示例客户（待仲裁）', 'KD.CUST.0999', 'U9-CUST-0999',
       '1:N', DATE '2026-01-01', DATE '2026-12-31', 'ACTIVE'
WHERE NOT EXISTS (
    SELECT 1 FROM mdm_partner_mapping m
    WHERE m.object_type = 'CUSTOMER' AND m.std_code = 'C000999' AND m.kingdee_code = 'KD.CUST.0999'
);
INSERT INTO mdm_partner_mapping
    (object_type, std_code, std_name, kingdee_code, u9_code, mapping_type, valid_from, valid_to, status)
SELECT 'CUSTOMER', 'C000999', '苏州示例客户（待仲裁）', 'KD.CUST.0999-B', 'U9-CUST-0999',
       '1:N', DATE '2026-06-01', NULL, 'ACTIVE'
WHERE NOT EXISTS (
    SELECT 1 FROM mdm_partner_mapping m
    WHERE m.object_type = 'CUSTOMER' AND m.std_code = 'C000999' AND m.kingdee_code = 'KD.CUST.0999-B'
);

-- 5. 主数据明细（与映射表配套，MDM_CODE 仲裁以主数据名称与信用代码为依据）
INSERT INTO mdm_material
    (std_code, material_name, spec, unit_std_code, material_group, tax_rate, org_id, status, source_updated_at)
SELECT v.std_code, v.material_name, v.spec, v.unit_std_code, v.material_group, v.tax_rate,
       o.id, v.status, v.source_updated_at::timestamptz
FROM (VALUES
    ('MAT-10086', '精密轴承 6205-2RS', '25×52×15', 'PCS', 'BEARING', 13.0000, 'ORG-SZ-01', 'ACTIVE', '2026-12-22T09:05:00Z'),
    ('MAT-10087', '精密轴承 6206-2RS', '30×62×16', 'PCS', 'BEARING', 13.0000, 'ORG-SZ-01', 'ACTIVE', '2026-12-22T09:06:00Z')
) AS v(std_code, material_name, spec, unit_std_code, material_group, tax_rate, org_code, status, source_updated_at)
JOIN sys_org o ON o.org_code = v.org_code
ON CONFLICT (std_code, org_id) DO UPDATE SET
    material_name     = EXCLUDED.material_name,
    spec              = EXCLUDED.spec,
    unit_std_code     = EXCLUDED.unit_std_code,
    material_group    = EXCLUDED.material_group,
    tax_rate          = EXCLUDED.tax_rate,
    status            = EXCLUDED.status,
    source_updated_at = EXCLUDED.source_updated_at,
    is_deleted        = FALSE,
    updated_at        = NOW();

INSERT INTO mdm_partner
    (object_type, std_code, partner_name, credit_code, kingdee_code, u9_code, status)
VALUES
    ('CUSTOMER', 'C000123',  '苏州精工装备有限公司', '91320594MA1X8K2P4L', 'KD.CUST.0321', 'U9-CUST-0321', 'ACTIVE'),
    ('SUPPLIER', 'SUP-0088', '无锡特钢贸易有限公司', '91320200MA1Y7T6Q8N', 'KD.SUP.0088',  'U9-SUP-0088',  'ACTIVE')
ON CONFLICT (object_type, std_code) DO UPDATE SET
    partner_name = EXCLUDED.partner_name,
    credit_code  = EXCLUDED.credit_code,
    kingdee_code = EXCLUDED.kingdee_code,
    u9_code      = EXCLUDED.u9_code,
    status       = EXCLUDED.status,
    is_deleted   = FALSE,
    updated_at   = NOW();

INSERT INTO mdm_employee (employee_no, employee_name, dept_code, org_id, status)
SELECT v.employee_no, v.employee_name, v.dept_code, o.id, 'ACTIVE'
FROM (VALUES
    ('U9-EMP-1001', '张伟', 'ORG-HQ-01', 'ORG-GROUP'),
    ('U9-EMP-1002', '李娜', 'ORG-SZ-01', 'ORG-SZ-01')
) AS v(employee_no, employee_name, dept_code, org_code)
JOIN sys_org o ON o.org_code = v.org_code
ON CONFLICT (employee_no) DO UPDATE SET
    employee_name = EXCLUDED.employee_name,
    dept_code     = EXCLUDED.dept_code,
    org_id        = EXCLUDED.org_id,
    is_deleted    = FALSE,
    updated_at    = NOW();

-- 6. 下游应用授权（MES 服务账号）与变更订阅
INSERT INTO app_client
    (app_name, app_key, secret_hash, credentials_ref, perm_codes, org_scope, org_ids, status, expire_at)
SELECT 'MES 制造执行系统',
       'mes-app-key-0001',
       'PBKDF2-SHA256$260000$VyWpB1qhXswr0uyj1WGEpQ==$inexPJ9bGb1WSJI6qCXK7ppuJqlv3PzHbau151JRZQ4=',
       'ENV:MES_APP_SECRET',
       '["standarddata:view","mdm:view"]'::jsonb,
       'CUSTOM',
       COALESCE((SELECT jsonb_agg(o.id ORDER BY o.id) FROM sys_org o
                 WHERE o.org_code = 'ORG-SZ-01' AND o.is_deleted = FALSE), '[]'::jsonb),
       'ACTIVE',
       '2027-12-31T00:00:00Z'::timestamptz
WHERE NOT EXISTS (SELECT 1 FROM app_client a WHERE a.app_key = 'mes-app-key-0001');

INSERT INTO app_subscription (app_id, topic, callback_url, batch_granularity, enabled)
SELECT a.id, 'STANDARD_ORDER', 'http://localhost:5080/mock-erp/callback', 'BATCH', TRUE
FROM app_client a
WHERE a.app_key = 'mes-app-key-0001' AND a.is_deleted = FALSE
  AND NOT EXISTS (
      SELECT 1 FROM app_subscription s
      WHERE s.app_id = a.id AND s.topic = 'STANDARD_ORDER' AND s.is_deleted = FALSE
  );

-- 7. 演示环境补全 U9 单据状态字典（交付 SQL 中该项为 verified=false 的空映射，需联调实测后确认）
UPDATE cfg_field_mapping
SET transform_rule = '{"rule": "DICT", "mapping": {"A": "RECEIVED", "B": "NORMALIZED", "C": "SYNCED", "D": "REJECTED"}, "verified": true}',
    updated_at = NOW()
WHERE source_system = 'U9_CLOUD'
  AND target_field = 'dwd_standard_order.status'
  AND (transform_rule::jsonb -> 'mapping') = '{}'::jsonb;

-- 8. 补齐职能部门金蝶组织标识（交付 SQL 中 ORG-HQ-01 未填写，组织抽取会因缺少双端映射而失败）
UPDATE sys_org SET kingdee_org_id = 'KD-HQ-01', updated_at = NOW()
WHERE org_code = 'ORG-HQ-01' AND (kingdee_org_id IS NULL OR kingdee_org_id = '');
