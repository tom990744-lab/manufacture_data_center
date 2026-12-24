-- =====================================================================
-- 数据中心管理平台 · sys_data_scope 数据范围初始化脚本（PostgreSQL 15+）
-- 版本：V1.0 | 日期：2026-12-23
-- 依据：《数据中心管理平台功能设计说明文档》V1.0 表 5 / 3.4 / 3.5 / 7.4 / 8.2.2
-- 约定：
--   1. 表名与字段名统一小写下划线（snake_case），遵循系统设计 V1.0 定稿
--   2. 数据范围按角色配置，一个角色唯一一条 sys_data_scope 记录
--   3. scope_type：ALL 全部 / SELF_AND_CHILD 本组织及下级 / SELF 本组织 / CUSTOM 自定义
--   4. org_ids 与 factory_ids 为 JSONB 数组，存放 sys_org.id；非 CUSTOM 时为空数组
--   5. 用户多角色时：功能权限取并集，数据范围取并集后去重；
--      SELF_AND_CHILD 由仓储层递归展开组织树后追加 org_id IN (...) 条件
--   6. 令牌 Claims：org_scope 与 org_ids，服务端仓储层统一注入，禁止绕过直查
--   7. 重复执行幂等：ON CONFLICT (role_id) DO UPDATE，不产生重复行
--   8. 执行顺序：先执行 sys_permission_init.sql 建 sys_role，再建 sys_org 组织树，
--      最后执行本脚本；第 3 节依赖 sys_org 已存在示例组织编码
-- =====================================================================

-- 1. 建表（幂等；若已由 SqlSugar CodeFirst 建表可跳过）
CREATE TABLE IF NOT EXISTS sys_data_scope (
    role_id       BIGINT       PRIMARY KEY,
    scope_type    VARCHAR(24)  NOT NULL,
    org_ids       JSONB        NOT NULL DEFAULT '[]'::jsonb,
    factory_ids   JSONB        NOT NULL DEFAULT '[]'::jsonb,
    created_by    BIGINT,
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by    BIGINT,
    updated_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted    BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_data_scope_type
        CHECK (scope_type IN ('ALL', 'SELF_AND_CHILD', 'SELF', 'CUSTOM')),
    CONSTRAINT ck_sys_data_scope_org_ids_array
        CHECK (jsonb_typeof(org_ids) = 'array'),
    CONSTRAINT ck_sys_data_scope_factory_ids_array
        CHECK (jsonb_typeof(factory_ids) = 'array'),
    CONSTRAINT ck_sys_data_scope_custom_orgs
        CHECK (scope_type <> 'CUSTOM' OR jsonb_array_length(org_ids) > 0),
    CONSTRAINT ck_sys_data_scope_auto_orgs_empty
        CHECK (scope_type = 'CUSTOM'
               OR (jsonb_array_length(org_ids) = 0
                   AND jsonb_array_length(factory_ids) = 0))
);

COMMENT ON TABLE sys_data_scope IS '角色数据范围配置，与功能权限正交叠加';
COMMENT ON COLUMN sys_data_scope.role_id IS '关联 sys_role.id，一个角色唯一一条';
COMMENT ON COLUMN sys_data_scope.scope_type IS 'ALL / SELF_AND_CHILD / SELF / CUSTOM';
COMMENT ON COLUMN sys_data_scope.org_ids IS 'CUSTOM 时允许访问的 sys_org.id 数组';
COMMENT ON COLUMN sys_data_scope.factory_ids IS 'CUSTOM 时允许访问的工厂节点 sys_org.id 数组（org_type=FACTORY）';

CREATE INDEX IF NOT EXISTS idx_sys_data_scope_type
    ON sys_data_scope (scope_type)
    WHERE is_deleted = FALSE;

-- 2. 初始化内置角色的默认数据范围（不含 CUSTOM，对齐功能设计表 5）
--    对应角色：系统管理员(ALL)、数据管理员(ALL)、审计员(ALL)、业务查询员(SELF_AND_CHILD)
INSERT INTO sys_data_scope (role_id, scope_type, org_ids, factory_ids)
SELECT r.id, v.scope_type, '[]'::jsonb, '[]'::jsonb
FROM sys_role r
JOIN (VALUES
    ('sys_admin', 'ALL'),  -- 全部组织
    ('data_admin', 'ALL'),  -- 全部组织
    ('auditor', 'ALL'),  -- 全部组织
    ('biz_viewer', 'SELF_AND_CHILD')  -- 本组织及下级
) AS v(role_code, scope_type) ON v.role_code = r.role_code
WHERE r.is_deleted = FALSE
ON CONFLICT (role_id) DO UPDATE SET
    scope_type  = EXCLUDED.scope_type,
    org_ids     = EXCLUDED.org_ids,
    factory_ids = EXCLUDED.factory_ids,
    is_deleted  = FALSE,
    updated_at  = NOW();

-- 3. 自定义数据范围示例：下游集成账号（downstream_app）
--    按 sys_org.org_code 动态取 id 构造 org_ids；示例编码 ORG-SZ-01, ORG-SZ-02【待按目标租户调整】
--    若 sys_org 尚未导入或编码未命中，本节插入 0 行，须先导入组织树再重跑本节。
INSERT INTO sys_data_scope (role_id, scope_type, org_ids, factory_ids)
SELECT r.id, 'CUSTOM', jsonb_agg(o.id ORDER BY o.id), '[]'::jsonb
FROM sys_role r
JOIN sys_org o
  ON o.is_deleted = FALSE
 AND o.org_code IN (
    'ORG-SZ-01',  -- 【待按目标租户调整】
    'ORG-SZ-02'  -- 【待按目标租户调整】
 )
WHERE r.role_code = 'downstream_app' AND r.is_deleted = FALSE
GROUP BY r.id
ON CONFLICT (role_id)
DO UPDATE SET
    scope_type  = EXCLUDED.scope_type,
    org_ids     = EXCLUDED.org_ids,
    factory_ids = EXCLUDED.factory_ids,
    is_deleted  = FALSE,
    updated_at  = NOW();

-- 3.1 如需按工厂维度进一步收窄，可将 factory_ids 改为工厂节点 id 数组，例如：
--     UPDATE sys_data_scope
--     SET factory_ids = (SELECT jsonb_agg(o.id ORDER BY o.id)
--                        FROM sys_org o
--                        WHERE o.is_deleted = FALSE
--                          AND o.org_type = 'FACTORY'
--                          AND o.org_code IN ('ORG-SZ-01'))
--     WHERE role_id = (SELECT id FROM sys_role WHERE role_code = 'downstream_app');
--     说明：factory_ids 仅对带 factory_id 的明细/生产数据生效，且须是 org_ids 的子集。

-- 4. 数据范围与令牌 Claims 对照查询（核验 5 个内置角色是否均有配置）
SELECT r.role_code,
       r.role_name,
       s.scope_type,
       s.org_ids,
       s.factory_ids,
       CASE s.scope_type
           WHEN 'ALL'            THEN 'org_scope=ALL; org_ids=[]'
           WHEN 'SELF_AND_CHILD' THEN 'org_scope=SELF_AND_CHILD; org_ids=递归展开用户 org_id 子树'
           WHEN 'SELF'           THEN 'org_scope=SELF; org_ids=[用户 org_id]'
           WHEN 'CUSTOM'         THEN 'org_scope=CUSTOM; org_ids=配置值（多角色取并集去重）'
       END AS token_claim_rule
FROM sys_role r
LEFT JOIN sys_data_scope s
       ON s.role_id = r.id AND s.is_deleted = FALSE
WHERE r.is_deleted = FALSE
ORDER BY r.role_code;

-- 5. 组织树递归展开参考查询（SELF_AND_CHILD 仓储层等价逻辑，以 ORG-GROUP 为例）
WITH RECURSIVE org_tree AS (
    SELECT id, org_code, org_name, parent_id, 1 AS depth
    FROM sys_org
    WHERE org_code = 'ORG-GROUP' AND is_deleted = FALSE
    UNION ALL
    SELECT o.id, o.org_code, o.org_name, o.parent_id, t.depth + 1
    FROM sys_org o
    JOIN org_tree t ON o.parent_id = t.id
    WHERE o.is_deleted = FALSE AND t.depth < 10
)
SELECT id, org_code, org_name, depth
FROM org_tree
ORDER BY depth, org_code;
