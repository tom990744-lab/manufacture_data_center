-- =====================================================================
-- 数据中心管理平台 · sys_permission 权限码初始化脚本（PostgreSQL 15+）
-- 版本：V1.0 | 日期：2026-12-23
-- 依据：《数据中心管理平台功能设计说明文档》V1.0 表 4 / 表 5 / 表 11
-- 约定：
--   1. 表名与字段名统一小写下划线（snake_case），遵循系统设计 V1.0 定稿
--   2. perm_code 全系统唯一；菜单渲染与 API 鉴权共用同一权限码集合
--   3. perm_type：MENU 菜单树节点 / API 接口鉴权码 / BUTTON 页面操作码
--   4. 27 个业务 API 权限码与功能设计表 4 一一对应，resource_path 对齐表 11
--   5. 16 个 MENU 码承载菜单树，3 个 BUTTON 码对应正文明确要求的导出动作
--   6. 重复执行幂等：ON CONFLICT 仅更新类型、资源路径与排序，不产生重复行
--   7. /api/v1/auth/* 为匿名或已登录可访问，不纳入权限码表
--   8. 只需权限码时执行第 1~3 节；第 4 节为可选段，依赖 sys_role 与 sys_role_permission 已建
-- =====================================================================

-- 1. 建表（幂等；若已由 SqlSugar CodeFirst 建表可跳过）
CREATE TABLE IF NOT EXISTS sys_permission (
    id              BIGSERIAL    PRIMARY KEY,
    perm_code       VARCHAR(64)  NOT NULL,
    perm_type       VARCHAR(16)  NOT NULL,
    resource_path   VARCHAR(128) NOT NULL,
    sort_no         INT          NOT NULL DEFAULT 0,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_permission_type
        CHECK (perm_type IN ('MENU', 'API', 'BUTTON')),
    CONSTRAINT ck_sys_permission_code_format
        CHECK (perm_code ~ '^[a-z]+:[a-z_]+$')
);

COMMENT ON TABLE sys_permission IS '菜单、接口与按钮权限码定义（全系统唯一）';
COMMENT ON COLUMN sys_permission.perm_code IS '权限码，如 user:view、syncjob:run、menu:user';
COMMENT ON COLUMN sys_permission.perm_type IS 'MENU / API / BUTTON';
COMMENT ON COLUMN sys_permission.resource_path IS 'API 路径或菜单路径';

CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_permission_code
    ON sys_permission (perm_code);
CREATE INDEX IF NOT EXISTS idx_sys_permission_tree
    ON sys_permission (perm_type, sort_no)
    WHERE is_deleted = FALSE;

-- 2. 初始化权限码（共 46 条：MENU 16 / API 27 / BUTTON 3）
INSERT INTO sys_permission (perm_code, perm_type, resource_path, perm_name, sort_no)
VALUES
    ('menu:iam', 'MENU', '系统管理', '系统管理', 10),
    ('menu:user', 'MENU', '系统管理 / 用户管理', '用户管理', 11),
    ('menu:role', 'MENU', '系统管理 / 角色管理', '角色管理', 12),
    ('menu:permission', 'MENU', '系统管理 / 权限管理', '权限管理', 13),
    ('menu:org', 'MENU', '系统管理 / 组织管理', '组织管理', 14),
    ('menu:auditlog', 'MENU', '系统管理 / 审计日志', '审计日志', 15),
    ('menu:connector', 'MENU', '数据接入 / 数据源管理', '数据源管理', 20),
    ('menu:field_mapping', 'MENU', '数据接入 / 字段映射', '字段映射', 21),
    ('menu:mdm_mapping', 'MENU', '主数据 / 编码映射', '编码映射', 30),
    ('menu:syncjob', 'MENU', '调度中心 / 同步任务', '同步任务', 40),
    ('menu:synclog', 'MENU', '调度中心 / 批次日志', '批次日志', 41),
    ('menu:watermark', 'MENU', '调度中心 / 水位线', '水位线管理', 42),
    ('menu:standard_order', 'MENU', '数据中心 / 标准单据', '标准单据', 50),
    ('menu:mdm', 'MENU', '数据中心 / 主数据', '主数据查询', 51),
    ('menu:reconcile', 'MENU', '数据中心 / 业财对账', '业财对账', 52),
    ('menu:app', 'MENU', '数据服务 / 应用授权', '应用授权', 60),
    ('user:view', 'API', '/api/v1/users', '查看用户', 110),
    ('user:edit', 'API', '/api/v1/users', '编辑用户', 111),
    ('user:delete', 'API', '/api/v1/users/{id}', '删除用户', 112),
    ('role:view', 'API', '/api/v1/roles', '查看角色', 120),
    ('role:edit', 'API', '/api/v1/roles', '编辑角色', 121),
    ('role:delete', 'API', '/api/v1/roles/{id}', '删除角色', 122),
    ('permission:view', 'API', '/api/v1/permissions', '查看权限', 130),
    ('permission:edit', 'API', '/api/v1/permissions', '编辑权限', 131),
    ('org:view', 'API', '/api/v1/orgs', '查看组织', 140),
    ('org:edit', 'API', '/api/v1/orgs', '编辑组织', 141),
    ('auditlog:view', 'API', '/api/v1/audit-logs', '查看审计日志', 150),
    ('connector:view', 'API', '/api/v1/connectors', '查看数据源', 210),
    ('connector:edit', 'API', '/api/v1/connectors', '编辑数据源', 211),
    ('connector:test', 'API', '/api/v1/connectors/{id}/test', '测试数据源连通性', 212),
    ('mapping:view', 'API', '/api/v1/field-mappings', '查看字段映射', 220),
    ('mapping:edit', 'API', '/api/v1/field-mappings', '编辑字段映射', 221),
    ('mdm:view', 'API', '/api/v1/mdm/partners', '查看主数据', 310),
    ('mdm:edit', 'API', '/api/v1/mdm/partners', '编辑主数据', 311),
    ('syncjob:view', 'API', '/api/v1/sync-jobs', '查看同步任务', 410),
    ('syncjob:edit', 'API', '/api/v1/sync-jobs', '编辑同步任务', 411),
    ('syncjob:run', 'API', '/api/v1/sync-jobs/{id}/run', '执行同步任务', 412),
    ('synclog:view', 'API', '/api/v1/sync-batches', '查看批次日志', 420),
    ('synclog:retry', 'API', '/api/v1/sync-errors/{id}/retry', '重试同步异常', 421),
    ('standarddata:view', 'API', '/api/v1/standard-orders', '查看标准单据', 510),
    ('reconcile:view', 'API', '/api/v1/reconciliation', '查看业财对账', 520),
    ('app:view', 'API', '/api/v1/apps', '查看应用授权', 610),
    ('app:edit', 'API', '/api/v1/apps', '编辑应用授权', 611),
    ('auditlog:export', 'BUTTON', '系统管理 / 审计日志 / 导出', '导出审计日志', 151),
    ('standarddata:export', 'BUTTON', '数据中心 / 标准单据 / 导出', '导出标准单据', 511),
    ('reconcile:export', 'BUTTON', '数据中心 / 业财对账 / 差异导出', '导出对账结果', 521)
ON CONFLICT (perm_code)
DO UPDATE SET
    perm_type     = EXCLUDED.perm_type,
    resource_path = EXCLUDED.resource_path,
    perm_name     = EXCLUDED.perm_name,
    sort_no       = EXCLUDED.sort_no,
    updated_at    = NOW();

-- 3. 权限树与鉴权码核对查询
SELECT perm_type, perm_code, perm_name, resource_path, sort_no
FROM sys_permission
WHERE is_deleted = FALSE
ORDER BY sort_no, perm_code;
-- 4. 可选：内置角色与权限初始化（对齐功能设计表 5；不执行则仅初始化权限码）
--    说明：sys_data_scope 数据范围须按表 5 另行配置；
--          role_type 建议取值 ADMIN / BUSINESS / AUDIT / SERVICE。
INSERT INTO sys_role (role_code, role_name, role_type, is_built_in)
VALUES
    ('sys_admin', '系统管理员', 'ADMIN', TRUE), -- 默认数据范围：全部组织
    ('data_admin', '数据管理员', 'BUSINESS', TRUE), -- 默认数据范围：全部组织
    ('auditor', '审计员', 'AUDIT', TRUE), -- 默认数据范围：全部组织
    ('biz_viewer', '业务查询员', 'BUSINESS', FALSE), -- 默认数据范围：本组织及下级
    ('downstream_app', '下游集成账号', 'SERVICE', FALSE) -- 默认数据范围：自定义组织
ON CONFLICT (role_code)
DO UPDATE SET
    role_name = EXCLUDED.role_name,
    role_type = EXCLUDED.role_type,
    is_built_in = EXCLUDED.is_built_in;

-- 4.1 授权关联（系统管理员授予全部权限码，其余按表 5 精确授权）
INSERT INTO sys_role_permission (role_id, permission_id)
SELECT r.id, p.id
FROM sys_role r CROSS JOIN sys_permission p
WHERE r.role_code = 'sys_admin' AND p.is_deleted = FALSE
ON CONFLICT (role_id, permission_id) DO NOTHING;

INSERT INTO sys_role_permission (role_id, permission_id)
SELECT r.id, p.id
FROM sys_role r CROSS JOIN sys_permission p
WHERE r.role_code = 'data_admin' AND p.is_deleted = FALSE
  AND p.perm_code IN (
    'menu:user',
    'menu:role',
    'menu:connector',
    'menu:field_mapping',
    'menu:mdm_mapping',
    'menu:syncjob',
    'menu:synclog',
    'menu:watermark',
    'menu:standard_order',
    'menu:mdm',
    'menu:app',
    'connector:view',
    'connector:edit',
    'connector:test',
    'mapping:view',
    'mapping:edit',
    'mdm:view',
    'mdm:edit',
    'syncjob:view',
    'syncjob:edit',
    'syncjob:run',
    'synclog:view',
    'synclog:retry',
    'standarddata:view',
    'standarddata:export',
    'app:view',
    'app:edit',
    'user:view',
    'role:view'
  )
ON CONFLICT (role_id, permission_id) DO NOTHING;

INSERT INTO sys_role_permission (role_id, permission_id)
SELECT r.id, p.id
FROM sys_role r CROSS JOIN sys_permission p
WHERE r.role_code = 'auditor' AND p.is_deleted = FALSE
  AND p.perm_code IN (
    'menu:auditlog',
    'menu:synclog',
    'menu:standard_order',
    'auditlog:view',
    'synclog:view',
    'standarddata:view'
  )
ON CONFLICT (role_id, permission_id) DO NOTHING;

INSERT INTO sys_role_permission (role_id, permission_id)
SELECT r.id, p.id
FROM sys_role r CROSS JOIN sys_permission p
WHERE r.role_code = 'biz_viewer' AND p.is_deleted = FALSE
  AND p.perm_code IN (
    'menu:standard_order',
    'menu:mdm',
    'menu:reconcile',
    'standarddata:view',
    'standarddata:export',
    'mdm:view',
    'reconcile:view',
    'reconcile:export'
  )
ON CONFLICT (role_id, permission_id) DO NOTHING;

INSERT INTO sys_role_permission (role_id, permission_id)
SELECT r.id, p.id
FROM sys_role r CROSS JOIN sys_permission p
WHERE r.role_code = 'downstream_app' AND p.is_deleted = FALSE
  AND p.perm_code IN (
    'standarddata:view',
    'mdm:view'
  )
ON CONFLICT (role_id, permission_id) DO NOTHING;

-- 4.2 授权结果核对（每角色权限码数量及菜单/API/BUTTON 分布）
SELECT r.role_code, r.role_name, p.perm_type, COUNT(*) AS perm_count
FROM sys_role r
JOIN sys_role_permission rp ON rp.role_id = r.id
JOIN sys_permission p ON p.id = rp.permission_id
WHERE r.is_deleted = FALSE AND p.is_deleted = FALSE
GROUP BY r.role_code, r.role_name, p.perm_type
ORDER BY r.role_code, p.perm_type;
