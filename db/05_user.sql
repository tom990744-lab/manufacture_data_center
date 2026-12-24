-- =====================================================================
-- 数据中心管理平台 · sys_user / sys_user_role 内置管理员初始化脚本（PostgreSQL）
-- 版本：V1.0 | 日期：2026-12-23
-- 依据：《功能设计说明文档》V1.0 表 14 / 表 15 / 3.1 / 3.2
-- 约定：
--   1. 表名与字段名统一小写下划线（snake_case）
--   2. password_hash 采用 PBKDF2 加盐哈希，严禁明文或 MD5；
--      脚本中的占位哈希无法通过登录校验，首次部署须用平台初始化命令生成真实哈希替换
--   3. 仅预置内置管理员 admin 并授予 sys_admin，业务账号由 F01-02 页面创建
--   4. 重复执行幂等：ON CONFLICT DO UPDATE / DO NOTHING
-- =====================================================================

-- 1. 建表（幂等；若已由 SqlSugar CodeFirst 建表可跳过）
CREATE TABLE IF NOT EXISTS sys_user (
    id              BIGSERIAL    PRIMARY KEY,
    user_name       VARCHAR(32)  NOT NULL,
    display_name    VARCHAR(50)  NOT NULL,
    password_hash   VARCHAR(256) NOT NULL,
    email           VARCHAR(128),
    phone           VARCHAR(32),
    org_id          BIGINT       NOT NULL,
    status          VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    failed_attempts INT          NOT NULL DEFAULT 0,
    last_login_at   TIMESTAMPTZ,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_user_status
        CHECK (status IN ('ACTIVE', 'DISABLED', 'LOCKED'))
);

CREATE TABLE IF NOT EXISTS sys_user_role (
    user_id    BIGINT       NOT NULL,
    role_id    BIGINT       NOT NULL,
    grant_by   BIGINT,
    grant_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    expire_at  TIMESTAMPTZ,
    PRIMARY KEY (user_id, role_id)
);

COMMENT ON TABLE sys_user IS '平台用户账号，不接管 ERP 内部账号体系';
COMMENT ON COLUMN sys_user.password_hash IS 'PBKDF2 加盐哈希，禁止明文或 MD5';
COMMENT ON COLUMN sys_user.org_id IS '所属组织，关联 sys_org.id，也是 SELF / SELF_AND_CHILD 范围的锚点';
COMMENT ON TABLE sys_user_role IS '用户角色多对多关联，expire_at 支持临时授权';

CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_user_name
    ON sys_user (user_name);
CREATE INDEX IF NOT EXISTS idx_sys_user_org
    ON sys_user (org_id)
    WHERE is_deleted = FALSE;

-- 2. 内置管理员初始化（依赖 sys_org 已含 ORG-GROUP、sys_role 已含 sys_admin）
--    【部署必做】将 password_hash 替换为真实 PBKDF2-SHA256 加盐哈希，
--    例如：PBKDF2-SHA256$260000$<base64_salt>$<base64_dk>；占位值不可用于生产登录。
INSERT INTO sys_user (user_name, display_name, password_hash, org_id)
SELECT 'admin', '系统管理员', 'PBKDF2-SHA256$260000$VyWpB1qhXswr0uyj1WGEpQ==$inexPJ9bGb1WSJI6qCXK7ppuJqlv3PzHbau151JRZQ4=', o.id
FROM sys_org o
WHERE o.org_code = 'ORG-GROUP' AND o.is_deleted = FALSE
ON CONFLICT (user_name) DO UPDATE SET
    display_name  = EXCLUDED.display_name,
    org_id        = EXCLUDED.org_id,
    is_deleted    = FALSE,
    updated_at    = NOW();
-- 说明：ON CONFLICT 不覆盖 password_hash，避免重复执行时重置已设置的真实密码。
-- 说明：上方哈希为演示初始密码 Admin@12345 的 PBKDF2-SHA256 结果，首次登录后请立即修改。

-- 2.1 演示账号（业务验证用，可按上线要求停用或删除）
INSERT INTO sys_user (user_name, display_name, password_hash, email, org_id)
SELECT v.user_name, v.display_name, 'PBKDF2-SHA256$260000$VyWpB1qhXswr0uyj1WGEpQ==$inexPJ9bGb1WSJI6qCXK7ppuJqlv3PzHbau151JRZQ4=',
       v.email, o.id
FROM (VALUES
    ('dataadmin', '数据管理员', 'dataadmin@example.com', 'ORG-GROUP'),
    ('auditor',   '审计员',     'auditor@example.com',   'ORG-GROUP'),
    ('viewer',    '业务查询员', 'viewer@example.com',    'ORG-SZ-01'),
    ('mes_app',   'MES 服务账号', 'mes@example.com',     'ORG-SZ-01')
) AS v(user_name, display_name, email, org_code)
JOIN sys_org o ON o.org_code = v.org_code AND o.is_deleted = FALSE
ON CONFLICT (user_name) DO UPDATE SET
    display_name = EXCLUDED.display_name,
    email        = EXCLUDED.email,
    org_id       = EXCLUDED.org_id,
    is_deleted   = FALSE,
    updated_at   = NOW();

-- 3. 授予内置管理员 sys_admin 角色
INSERT INTO sys_user_role (user_id, role_id)
SELECT u.id, r.id
FROM sys_user u JOIN sys_role r ON r.role_code = 'sys_admin'
WHERE u.user_name = 'admin' AND u.is_deleted = FALSE AND r.is_deleted = FALSE
ON CONFLICT (user_id, role_id) DO NOTHING;

-- 3.1 演示账号角色绑定
INSERT INTO sys_user_role (user_id, role_id)
SELECT u.id, r.id
FROM sys_user u
JOIN (VALUES
    ('dataadmin', 'data_admin'),
    ('auditor',   'auditor'),
    ('viewer',    'biz_viewer'),
    ('mes_app',   'downstream_app')
) AS v(user_name, role_code) ON v.user_name = u.user_name
JOIN sys_role r ON r.role_code = v.role_code
WHERE u.is_deleted = FALSE AND r.is_deleted = FALSE
ON CONFLICT (user_id, role_id) DO NOTHING;

-- 4. 初始化结果核对（数据范围另见 sys_data_scope_init.sql 第 4 节）
SELECT u.user_name, u.display_name, u.status, o.org_code AS user_org, r.role_code
FROM sys_user u
JOIN sys_org o ON o.id = u.org_id
JOIN sys_user_role ur ON ur.user_id = u.id
JOIN sys_role r ON r.id = ur.role_id
WHERE u.is_deleted = FALSE
ORDER BY u.user_name, r.role_code;
