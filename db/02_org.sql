-- =====================================================================
-- 数据中心管理平台 · sys_org 组织树初始化脚本（PostgreSQL 15+）
-- 版本：V1.0 | 日期：2026-12-23
-- 依据：《功能设计说明文档》V1.0 表 15 / 3.5 与《联调用例清单》TC-ORG-01
-- 约定：
--   1. 表名与字段名统一小写下划线（snake_case）
--   2. org_type：LEGAL 法人 / FACTORY 工厂 / DEPT 部门；parent_id 构建三级组织树
--   3. kingdee_org_id / u9_org_id 为双 ERP 组织映射，示例值均标【待实测】，
--      须在目标租户以金蝶 BOS 与 U9 组织档案实测替换，并同步 cfg_field_mapping
--   4. 重复执行幂等：ON CONFLICT (org_code) DO UPDATE，parent_id 通过自连接回填
-- =====================================================================

-- 1. 建表（幂等；若已由 SqlSugar CodeFirst 建表可跳过）
CREATE TABLE IF NOT EXISTS sys_org (
    id              BIGSERIAL    PRIMARY KEY,
    org_code        VARCHAR(64)  NOT NULL,
    org_name        VARCHAR(128) NOT NULL,
    org_type        VARCHAR(24)  NOT NULL,
    parent_id       BIGINT,
    kingdee_org_id  VARCHAR(64),
    u9_org_id       VARCHAR(64),
    status          VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_org_type
        CHECK (org_type IN ('LEGAL', 'FACTORY', 'DEPT')),
    CONSTRAINT ck_sys_org_status
        CHECK (status IN ('ACTIVE', 'DISABLED'))
);

COMMENT ON TABLE sys_org IS '集团组织架构树与金蝶/U9 双端组织映射';
COMMENT ON COLUMN sys_org.kingdee_org_id IS '金蝶账套/组织标识，用于 ORG_MAP 转换，留空触发 SYNC_MAPPING_MISS';
COMMENT ON COLUMN sys_org.u9_org_id IS 'U9 组织内码，用于 ORG_MAP 转换';

CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_org_code
    ON sys_org (org_code);
CREATE INDEX IF NOT EXISTS idx_sys_org_parent
    ON sys_org (parent_id)
    WHERE is_deleted = FALSE;

-- 2. 初始化组织节点（共 5 条，全部标记【待实测】）
INSERT INTO sys_org (org_code, org_name, org_type, kingdee_org_id, u9_org_id)
VALUES
    ('ORG-GROUP', '星智制造集团', 'LEGAL', 'KD-GROUP', 'u9-1000'), -- 集团根节点，【待实测】
    ('ORG-HQ-01', '集团管理总部', 'DEPT', NULL, NULL), -- 职能部门，【待实测】
    ('ORG-SZ-01', '苏州制造一厂', 'FACTORY', 'KD-SZ-01', 'u9-1001'), -- TC-ORG-01 断言 org_type/u9_org_id，双端标识【待实测】
    ('ORG-SZ-02', '苏州制造二厂', 'FACTORY', 'KD-SZ-02', 'u9-1002'), -- downstream_app 示例范围，【待实测】
    ('ORG-NJ-01', '南京制造工厂', 'FACTORY', 'KD-NJ-01', 'u9-1003') -- 【待实测】
ON CONFLICT (org_code) DO UPDATE SET
    org_name       = EXCLUDED.org_name,
    org_type       = EXCLUDED.org_type,
    kingdee_org_id = EXCLUDED.kingdee_org_id,
    u9_org_id      = EXCLUDED.u9_org_id,
    is_deleted     = FALSE,
    updated_at     = NOW();

-- 3. 回填组织树父节点（先插节点再自连接，避免插入顺序依赖；根节点 parent_id 为 NULL）
UPDATE sys_org c
SET parent_id = p.id, updated_at = NOW()
FROM sys_org p
WHERE c.org_code = 'ORG-HQ-01' AND p.org_code = 'ORG-GROUP'
  AND c.is_deleted = FALSE AND p.is_deleted = FALSE;
UPDATE sys_org c
SET parent_id = p.id, updated_at = NOW()
FROM sys_org p
WHERE c.org_code = 'ORG-SZ-01' AND p.org_code = 'ORG-GROUP'
  AND c.is_deleted = FALSE AND p.is_deleted = FALSE;
UPDATE sys_org c
SET parent_id = p.id, updated_at = NOW()
FROM sys_org p
WHERE c.org_code = 'ORG-SZ-02' AND p.org_code = 'ORG-GROUP'
  AND c.is_deleted = FALSE AND p.is_deleted = FALSE;
UPDATE sys_org c
SET parent_id = p.id, updated_at = NOW()
FROM sys_org p
WHERE c.org_code = 'ORG-NJ-01' AND p.org_code = 'ORG-GROUP'
  AND c.is_deleted = FALSE AND p.is_deleted = FALSE;

-- 4. 组织树与双端映射核对查询（SELF_AND_CHILD 展开可复用 sys_data_scope_init.sql 第 5 节）
SELECT c.id, c.org_code, c.org_name, c.org_type, p.org_code AS parent_code,
       c.kingdee_org_id, c.u9_org_id, c.status
FROM sys_org c
LEFT JOIN sys_org p ON p.id = c.parent_id
WHERE c.is_deleted = FALSE
ORDER BY c.org_code;
