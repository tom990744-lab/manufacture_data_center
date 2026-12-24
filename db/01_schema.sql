-- =====================================================================
-- 数据中心管理平台 · 数据库结构定义（PostgreSQL 15+）
-- 版本：V1.0 | 依据《功能设计说明文档》V1.0 第 8 章字段字典与附表 A
-- 约定：表名/列名 snake_case；金额 DECIMAL(18,4)；日期 TIMESTAMPTZ；
--       业务表统一保留 created_by/created_at/updated_by/updated_at/is_deleted
--       JSON 载荷列使用 TEXT 存储并附加 jsonb 合法性校验：
--       SqlSugar/Npgsql 以 text 参数写入 jsonb 列会触发 42804 类型错误，
--       故按“文本存储 + jsonb 校验 + 查询时 ::jsonb 转换”的方式落地，
--       既保持 JSON 结构约束，又与 ORM 参数类型兼容。
-- =====================================================================

-- ---------------------------------------------------------------------
-- 一、身份与权限（sys_）
-- ---------------------------------------------------------------------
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
    CONSTRAINT ck_sys_org_type CHECK (org_type IN ('LEGAL', 'FACTORY', 'DEPT')),
    CONSTRAINT ck_sys_org_status CHECK (status IN ('ACTIVE', 'DISABLED'))
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_org_code ON sys_org (org_code);
CREATE INDEX IF NOT EXISTS idx_sys_org_parent ON sys_org (parent_id) WHERE is_deleted = FALSE;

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
    CONSTRAINT ck_sys_user_status CHECK (status IN ('ACTIVE', 'DISABLED', 'LOCKED'))
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_user_name ON sys_user (user_name);
CREATE INDEX IF NOT EXISTS idx_sys_user_org ON sys_user (org_id) WHERE is_deleted = FALSE;

CREATE TABLE IF NOT EXISTS sys_role (
    id           BIGSERIAL    PRIMARY KEY,
    role_code    VARCHAR(64)  NOT NULL,
    role_name    VARCHAR(64)  NOT NULL,
    role_type    VARCHAR(16)  NOT NULL,
    is_built_in  BOOLEAN      NOT NULL DEFAULT FALSE,
    remark       VARCHAR(256),
    created_by   BIGINT,
    created_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by   BIGINT,
    updated_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted   BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_role_type CHECK (role_type IN ('ADMIN', 'BUSINESS', 'AUDIT', 'SERVICE'))
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_role_code ON sys_role (role_code);

CREATE TABLE IF NOT EXISTS sys_permission (
    id              BIGSERIAL    PRIMARY KEY,
    perm_code       VARCHAR(64)  NOT NULL,
    perm_type       VARCHAR(16)  NOT NULL,
    resource_path   VARCHAR(128) NOT NULL,
    perm_name       VARCHAR(64),
    module          VARCHAR(32),
    sort_no         INT          NOT NULL DEFAULT 0,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_permission_type CHECK (perm_type IN ('MENU', 'API', 'BUTTON'))
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_sys_permission_code ON sys_permission (perm_code);
CREATE INDEX IF NOT EXISTS idx_sys_permission_tree ON sys_permission (perm_type, sort_no) WHERE is_deleted = FALSE;

CREATE TABLE IF NOT EXISTS sys_user_role (
    user_id    BIGINT      NOT NULL,
    role_id    BIGINT      NOT NULL,
    grant_by   BIGINT,
    grant_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expire_at  TIMESTAMPTZ,
    PRIMARY KEY (user_id, role_id)
);

CREATE TABLE IF NOT EXISTS sys_role_permission (
    role_id       BIGINT NOT NULL,
    permission_id BIGINT NOT NULL,
    PRIMARY KEY (role_id, permission_id)
);

CREATE TABLE IF NOT EXISTS sys_data_scope (
    role_id       BIGINT       PRIMARY KEY,
    scope_type    VARCHAR(24)  NOT NULL,
    org_ids       TEXT         NOT NULL DEFAULT '[]',
    factory_ids   TEXT         NOT NULL DEFAULT '[]',
    created_by    BIGINT,
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by    BIGINT,
    updated_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted    BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_sys_data_scope_type CHECK (scope_type IN ('ALL', 'SELF_AND_CHILD', 'SELF', 'CUSTOM')),
    CONSTRAINT ck_sys_data_scope_org_ids_array CHECK (jsonb_typeof(org_ids::jsonb) = 'array'),
    CONSTRAINT ck_sys_data_scope_factory_ids_array CHECK (jsonb_typeof(factory_ids::jsonb) = 'array'),
    CONSTRAINT ck_sys_data_scope_custom_orgs CHECK (scope_type <> 'CUSTOM' OR jsonb_array_length(org_ids::jsonb) > 0),
    CONSTRAINT ck_sys_data_scope_auto_orgs_empty CHECK (
        scope_type = 'CUSTOM'
        OR (jsonb_array_length(org_ids::jsonb) = 0 AND jsonb_array_length(factory_ids::jsonb) = 0)
    )
);

CREATE TABLE IF NOT EXISTS sys_audit_log (
    id             BIGSERIAL    PRIMARY KEY,
    operator_id    BIGINT,
    operator_name  VARCHAR(64),
    operator_ip    VARCHAR(64),
    module         VARCHAR(64)  NOT NULL,
    action         VARCHAR(32)  NOT NULL,
    target_key     VARCHAR(128),
    before_summary TEXT,
    after_summary  TEXT,
    result         VARCHAR(16)  NOT NULL DEFAULT 'SUCCESS',
    trace_id       VARCHAR(64),
    created_at     TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_sys_audit_log_time ON sys_audit_log (created_at DESC);
CREATE INDEX IF NOT EXISTS idx_sys_audit_log_operator ON sys_audit_log (operator_id, created_at DESC);

CREATE TABLE IF NOT EXISTS sys_password_history (
    id            BIGSERIAL    PRIMARY KEY,
    user_id       BIGINT       NOT NULL,
    password_hash VARCHAR(256) NOT NULL,
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_sys_password_history_user ON sys_password_history (user_id, created_at DESC);

-- ---------------------------------------------------------------------
-- 二、数据源、映射与主数据（cfg_ / mdm_）
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS cfg_connector (
    id              BIGSERIAL    PRIMARY KEY,
    system_type     VARCHAR(32)  NOT NULL,
    connector_name  VARCHAR(128) NOT NULL,
    endpoint        VARCHAR(256) NOT NULL,
    account_id      VARCHAR(64)  NOT NULL,
    auth_type       VARCHAR(32)  NOT NULL,
    credentials_ref VARCHAR(128) NOT NULL,
    page_size       INT          NOT NULL DEFAULT 500,
    org_id          BIGINT,
    enabled         BOOLEAN      NOT NULL DEFAULT TRUE,
    last_test_at    TIMESTAMPTZ,
    last_test_result TEXT,
    last_success_at TIMESTAMPTZ,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_cfg_connector_system CHECK (system_type IN ('KINGDEE_CLOUD', 'U9_CLOUD')),
    CONSTRAINT ck_cfg_connector_page_size CHECK (page_size BETWEEN 1 AND 2000)
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_cfg_connector_account ON cfg_connector (system_type, account_id);

CREATE TABLE IF NOT EXISTS cfg_field_mapping (
    id              BIGSERIAL    PRIMARY KEY,
    source_system   VARCHAR(32)  NOT NULL,
    business_object VARCHAR(64)  NOT NULL,
    source_field    VARCHAR(128) NOT NULL,
    target_field    VARCHAR(128) NOT NULL,
    transform_rule  TEXT         NOT NULL,
    version         INT          NOT NULL DEFAULT 1,
    enabled         BOOLEAN      NOT NULL DEFAULT TRUE,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_cfg_field_mapping_source CHECK (source_system IN ('KINGDEE_CLOUD', 'U9_CLOUD')),
    CONSTRAINT ck_cfg_field_mapping_rule CHECK (jsonb_typeof(transform_rule::jsonb) = 'object')
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_cfg_field_mapping_version
    ON cfg_field_mapping (source_system, business_object, source_field, target_field, version);
CREATE INDEX IF NOT EXISTS idx_cfg_field_mapping_lookup
    ON cfg_field_mapping (source_system, business_object, enabled) WHERE is_deleted = FALSE;

CREATE TABLE IF NOT EXISTS mdm_partner_mapping (
    id           BIGSERIAL    PRIMARY KEY,
    object_type  VARCHAR(32)  NOT NULL,
    std_code     VARCHAR(64)  NOT NULL,
    std_name     VARCHAR(256),
    kingdee_code VARCHAR(64),
    u9_code      VARCHAR(64),
    mapping_type VARCHAR(8)   NOT NULL DEFAULT '1:1',
    valid_from   DATE         NOT NULL DEFAULT CURRENT_DATE,
    valid_to     DATE,
    status       VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    created_by   BIGINT,
    created_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by   BIGINT,
    updated_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted   BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_mdm_partner_mapping_type CHECK (mapping_type IN ('1:1', '1:N', 'N:1'))
);
CREATE INDEX IF NOT EXISTS idx_mdm_partner_mapping_lookup
    ON mdm_partner_mapping (object_type, std_code, valid_from);

CREATE TABLE IF NOT EXISTS mdm_material (
    id                BIGSERIAL    PRIMARY KEY,
    std_code          VARCHAR(64)  NOT NULL,
    material_name     VARCHAR(256) NOT NULL,
    spec              VARCHAR(256),
    unit_std_code     VARCHAR(16),
    material_group    VARCHAR(64),
    tax_rate          DECIMAL(9,4),
    org_id            BIGINT       NOT NULL,
    status            VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    source_updated_at TIMESTAMPTZ,
    created_by        BIGINT,
    created_at        TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by        BIGINT,
    updated_at        TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted        BOOLEAN      NOT NULL DEFAULT FALSE
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_mdm_material_code_org ON mdm_material (std_code, org_id);

CREATE TABLE IF NOT EXISTS mdm_partner (
    id           BIGSERIAL    PRIMARY KEY,
    object_type  VARCHAR(32)  NOT NULL,
    std_code     VARCHAR(64)  NOT NULL,
    partner_name VARCHAR(256) NOT NULL,
    credit_code  VARCHAR(32),
    kingdee_code VARCHAR(64),
    u9_code      VARCHAR(64),
    status       VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    created_by   BIGINT,
    created_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by   BIGINT,
    updated_at   TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted   BOOLEAN      NOT NULL DEFAULT FALSE
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_mdm_partner_code ON mdm_partner (object_type, std_code);
CREATE INDEX IF NOT EXISTS idx_mdm_partner_credit ON mdm_partner (credit_code);

CREATE TABLE IF NOT EXISTS mdm_employee (
    id            BIGSERIAL    PRIMARY KEY,
    employee_no   VARCHAR(64)  NOT NULL,
    employee_name VARCHAR(64)  NOT NULL,
    dept_code     VARCHAR(64),
    org_id        BIGINT,
    status        VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    created_by    BIGINT,
    created_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by    BIGINT,
    updated_at    TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted    BOOLEAN      NOT NULL DEFAULT FALSE
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_mdm_employee_no ON mdm_employee (employee_no);

-- ---------------------------------------------------------------------
-- 三、贴源、标准单据与汇总（ods_ / dwd_ / dws_）
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS ods_raw_message (
    id              BIGSERIAL    PRIMARY KEY,
    batch_no        VARCHAR(32)  NOT NULL,
    source_system   VARCHAR(32)  NOT NULL,
    business_object VARCHAR(64)  NOT NULL,
    idempotent_key  VARCHAR(128),
    payload         TEXT         NOT NULL,
    payload_hash    VARCHAR(64)  NOT NULL,
    received_at     TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    CONSTRAINT ck_ods_raw_message_payload CHECK (jsonb_typeof(payload::jsonb) IS NOT NULL)
);
CREATE INDEX IF NOT EXISTS idx_ods_raw_message_batch ON ods_raw_message (batch_no);
CREATE INDEX IF NOT EXISTS idx_ods_raw_message_key ON ods_raw_message (idempotent_key);
CREATE INDEX IF NOT EXISTS idx_ods_raw_message_time ON ods_raw_message (received_at DESC);

CREATE TABLE IF NOT EXISTS dwd_standard_order (
    id               BIGSERIAL      PRIMARY KEY,
    batch_no         VARCHAR(32)    NOT NULL,
    source_system    VARCHAR(32)    NOT NULL,
    source_bill_no   VARCHAR(64)    NOT NULL,
    source_order_no  VARCHAR(64),
    bill_type        VARCHAR(32)    NOT NULL,
    bill_no          VARCHAR(64)    NOT NULL,
    org_id           BIGINT         NOT NULL,
    partner_std_code VARCHAR(64),
    idempotent_key   VARCHAR(128)   NOT NULL,
    amount           DECIMAL(18,4)  NOT NULL DEFAULT 0,
    currency         VARCHAR(8)     NOT NULL DEFAULT 'CNY',
    status           VARCHAR(16)    NOT NULL DEFAULT 'RECEIVED',
    period           VARCHAR(7),
    sync_flag        BOOLEAN        NOT NULL DEFAULT FALSE,
    created_by       BIGINT,
    created_at       TIMESTAMPTZ    NOT NULL DEFAULT NOW(),
    updated_by       BIGINT,
    updated_at       TIMESTAMPTZ    NOT NULL DEFAULT NOW(),
    is_deleted       BOOLEAN        NOT NULL DEFAULT FALSE
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_dwd_standard_order_key ON dwd_standard_order (idempotent_key);
CREATE INDEX IF NOT EXISTS idx_dwd_standard_order_org_time ON dwd_standard_order (org_id, updated_at DESC);
CREATE INDEX IF NOT EXISTS idx_dwd_standard_order_bill ON dwd_standard_order (bill_type, bill_no);

CREATE TABLE IF NOT EXISTS dwd_standard_order_item (
    id               BIGSERIAL      PRIMARY KEY,
    order_id         BIGINT         NOT NULL,
    line_no          INT            NOT NULL,
    material_std_code VARCHAR(64)   NOT NULL,
    qty              DECIMAL(18,4)  NOT NULL DEFAULT 0,
    unit_code        VARCHAR(16),
    price            DECIMAL(18,4),
    amount           DECIMAL(18,4),
    tax_amount       DECIMAL(18,4),
    created_at       TIMESTAMPTZ    NOT NULL DEFAULT NOW(),
    updated_at       TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_dwd_standard_order_item ON dwd_standard_order_item (order_id, line_no);

CREATE TABLE IF NOT EXISTS dws_reconcile_summary (
    id              BIGSERIAL      PRIMARY KEY,
    org_id          BIGINT         NOT NULL,
    period          VARCHAR(7)     NOT NULL,
    source_order_no VARCHAR(64)    NOT NULL,
    match_status    VARCHAR(24)    NOT NULL,
    biz_count       INT            NOT NULL DEFAULT 0,
    fin_count       INT            NOT NULL DEFAULT 0,
    biz_amount      DECIMAL(18,4)  NOT NULL DEFAULT 0,
    fin_amount      DECIMAL(18,4)  NOT NULL DEFAULT 0,
    diff_amount     DECIMAL(18,4)  NOT NULL DEFAULT 0,
    updated_at      TIMESTAMPTZ    NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_dws_reconcile ON dws_reconcile_summary (org_id, period, source_order_no);

-- ---------------------------------------------------------------------
-- 四、调度与批次日志（job_）
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS job_sync_task (
    id               BIGSERIAL    PRIMARY KEY,
    job_code         VARCHAR(64)  NOT NULL,
    job_name         VARCHAR(128) NOT NULL,
    connector_id     BIGINT       NOT NULL,
    business_object  VARCHAR(64)  NOT NULL,
    sync_mode        VARCHAR(16)  NOT NULL DEFAULT 'INCREMENTAL',
    cron_expr        VARCHAR(64)  NOT NULL,
    overlap_minutes  INT          NOT NULL DEFAULT 5,
    page_size        INT          NOT NULL DEFAULT 500,
    max_pages        INT          NOT NULL DEFAULT 100,
    idempotent_keys  TEXT         NOT NULL DEFAULT '[]',
    mapping_version  INT,
    retry_count      INT          NOT NULL DEFAULT 3,
    enabled          BOOLEAN      NOT NULL DEFAULT TRUE,
    created_by       BIGINT,
    created_at       TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by       BIGINT,
    updated_at       TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted       BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_job_sync_task_mode CHECK (sync_mode IN ('INCREMENTAL', 'FULL', 'BACKFILL'))
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_job_sync_task_code ON job_sync_task (job_code);

CREATE TABLE IF NOT EXISTS job_watermark (
    id              BIGSERIAL    PRIMARY KEY,
    task_id         BIGINT       NOT NULL,
    watermark_value TIMESTAMPTZ,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_job_watermark_task ON job_watermark (task_id);

CREATE TABLE IF NOT EXISTS job_watermark_log (
    id          BIGSERIAL    PRIMARY KEY,
    task_id     BIGINT       NOT NULL,
    old_value   TIMESTAMPTZ,
    new_value   TIMESTAMPTZ,
    batch_no    VARCHAR(32),
    reason      VARCHAR(256),
    operator_id BIGINT,
    created_at  TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_job_watermark_log_task ON job_watermark_log (task_id, created_at DESC);

CREATE TABLE IF NOT EXISTS job_sync_batch (
    id              BIGSERIAL    PRIMARY KEY,
    batch_no        VARCHAR(32)  NOT NULL,
    task_id         BIGINT       NOT NULL,
    connector_id    BIGINT,
    trigger_type    VARCHAR(16)  NOT NULL,
    status          VARCHAR(16)  NOT NULL,
    watermark_start TIMESTAMPTZ,
    watermark_end   TIMESTAMPTZ,
    ok_count        INT          NOT NULL DEFAULT 0,
    fail_count      INT          NOT NULL DEFAULT 0,
    skip_count      INT          NOT NULL DEFAULT 0,
    request_params  TEXT,
    message         VARCHAR(512),
    trace_id        VARCHAR(64),
    elapsed_ms      INT,
    started_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    finished_at     TIMESTAMPTZ,
    CONSTRAINT ck_job_sync_batch_status CHECK (status IN ('RUNNING', 'SUCCESS', 'PARTIAL', 'FAILED', 'STOPPED')),
    CONSTRAINT ck_job_sync_batch_trigger CHECK (trigger_type IN ('MANUAL', 'CRON', 'RETRY', 'BACKFILL'))
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_job_sync_batch_no ON job_sync_batch (batch_no);
CREATE INDEX IF NOT EXISTS idx_job_sync_batch_task_time ON job_sync_batch (task_id, started_at DESC);

CREATE TABLE IF NOT EXISTS job_sync_error (
    id             BIGSERIAL    PRIMARY KEY,
    batch_no       VARCHAR(32)  NOT NULL,
    task_id        BIGINT,
    source_system  VARCHAR(32),
    idempotent_key VARCHAR(128),
    error_code     VARCHAR(32)  NOT NULL,
    error_message  VARCHAR(512) NOT NULL,
    raw_excerpt    TEXT,
    retried        BOOLEAN      NOT NULL DEFAULT FALSE,
    retry_count    INT          NOT NULL DEFAULT 0,
    last_retry_at  TIMESTAMPTZ,
    created_at     TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_job_sync_error_batch ON job_sync_error (batch_no, error_code);

-- ---------------------------------------------------------------------
-- 五、下游应用授权与变更订阅（app_）
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS app_client (
    id              BIGSERIAL    PRIMARY KEY,
    app_name        VARCHAR(128) NOT NULL,
    app_key         VARCHAR(64)  NOT NULL,
    secret_hash     VARCHAR(256) NOT NULL,
    credentials_ref VARCHAR(128),
    perm_codes      TEXT         NOT NULL DEFAULT '[]',
    org_scope       VARCHAR(24)  NOT NULL DEFAULT 'CUSTOM',
    org_ids         TEXT         NOT NULL DEFAULT '[]',
    status          VARCHAR(16)  NOT NULL DEFAULT 'ACTIVE',
    expire_at       TIMESTAMPTZ,
    last_used_at    TIMESTAMPTZ,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE
);
CREATE UNIQUE INDEX IF NOT EXISTS uk_app_client_key ON app_client (app_key);

CREATE TABLE IF NOT EXISTS app_subscription (
    id              BIGSERIAL    PRIMARY KEY,
    app_id          BIGINT       NOT NULL,
    topic           VARCHAR(32)  NOT NULL,
    callback_url    VARCHAR(256) NOT NULL,
    batch_granularity VARCHAR(16) NOT NULL DEFAULT 'BATCH',
    retry_policy    TEXT         NOT NULL DEFAULT '{"max": 3, "delays": [1, 5, 15]}',
    enabled         BOOLEAN      NOT NULL DEFAULT TRUE,
    created_by      BIGINT,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    updated_by      BIGINT,
    updated_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    is_deleted      BOOLEAN      NOT NULL DEFAULT FALSE
);
CREATE INDEX IF NOT EXISTS idx_app_subscription_app ON app_subscription (app_id);

CREATE TABLE IF NOT EXISTS app_subscription_log (
    id              BIGSERIAL    PRIMARY KEY,
    subscription_id BIGINT       NOT NULL,
    batch_no        VARCHAR(32),
    event_type      VARCHAR(32)  NOT NULL,
    payload         TEXT,
    http_status     INT,
    response_excerpt VARCHAR(512),
    attempt         INT          NOT NULL DEFAULT 1,
    status          VARCHAR(16)  NOT NULL,
    created_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_app_subscription_log_sub ON app_subscription_log (subscription_id, created_at DESC);
