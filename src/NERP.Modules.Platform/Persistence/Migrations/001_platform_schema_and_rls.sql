-- NERP Enterprise V3 — Phase 2 Platform Schema & Fail-Closed PostgreSQL RLS
-- Executed by dedicated migrator role; runtime application connects with non-superuser role `nerp_app`.

CREATE SCHEMA IF NOT EXISTS platform;

CREATE TABLE IF NOT EXISTS platform.tenants (
    id              UUID PRIMARY KEY,
    code            VARCHAR(64) NOT NULL UNIQUE,
    name            VARCHAR(200) NOT NULL,
    isolation_tier  VARCHAR(32) NOT NULL DEFAULT 'SHARED_RLS',
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    updated_at_utc  TIMESTAMPTZ,
    updated_by      VARCHAR(128)
);

CREATE TABLE IF NOT EXISTS platform.legal_entities (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL REFERENCES platform.tenants(id),
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(200) NOT NULL,
    tax_id          VARCHAR(64),
    base_currency   CHAR(3) NOT NULL DEFAULT 'IDR',
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    updated_at_utc  TIMESTAMPTZ,
    updated_by      VARCHAR(128),
    CONSTRAINT uq_platform_legal_entities_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS platform.branches (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL REFERENCES platform.tenants(id),
    legal_entity_id  UUID NOT NULL REFERENCES platform.legal_entities(id),
    code             VARCHAR(64) NOT NULL,
    name             VARCHAR(200) NOT NULL,
    timezone_iana    VARCHAR(64) NOT NULL DEFAULT 'Asia/Jakarta',
    is_active        BOOLEAN NOT NULL DEFAULT TRUE,
    version          BIGINT NOT NULL DEFAULT 0,
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    updated_at_utc   TIMESTAMPTZ,
    updated_by       VARCHAR(128),
    CONSTRAINT uq_platform_branches_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS platform.warehouses (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL REFERENCES platform.tenants(id),
    branch_id       UUID NOT NULL REFERENCES platform.branches(id),
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(200) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    updated_at_utc  TIMESTAMPTZ,
    updated_by      VARCHAR(128),
    CONSTRAINT uq_platform_warehouses_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS platform.tenant_settings (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL REFERENCES platform.tenants(id),
    setting_key     VARCHAR(128) NOT NULL,
    setting_value   TEXT NOT NULL,
    version         BIGINT NOT NULL DEFAULT 0,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_platform_tenant_settings UNIQUE (tenant_id, setting_key)
);

CREATE TABLE IF NOT EXISTS platform.feature_flags (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL REFERENCES platform.tenants(id),
    flag_key        VARCHAR(128) NOT NULL,
    is_enabled      BOOLEAN NOT NULL DEFAULT FALSE,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_platform_feature_flags UNIQUE (tenant_id, flag_key)
);

CREATE TABLE IF NOT EXISTS platform.audit_logs (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL REFERENCES platform.tenants(id),
    actor_user_id   UUID,
    device_id       VARCHAR(128),
    correlation_id  VARCHAR(128) NOT NULL,
    action          VARCHAR(128) NOT NULL,
    entity_type     VARCHAR(128) NOT NULL,
    entity_id       VARCHAR(128) NOT NULL,
    before_json     JSONB,
    after_json      JSONB,
    reason          TEXT,
    ip_address      VARCHAR(64),
    occurred_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS ix_platform_audit_logs_tenant_time
    ON platform.audit_logs (tenant_id, occurred_at_utc DESC);

-- Append-only guard for platform.audit_logs
CREATE OR REPLACE FUNCTION platform.prevent_audit_log_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'platform.audit_logs is append-only; UPDATE and DELETE are prohibited.';
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_platform_audit_logs_immutable ON platform.audit_logs;
CREATE TRIGGER trg_platform_audit_logs_immutable
BEFORE UPDATE OR DELETE ON platform.audit_logs
FOR EACH ROW EXECUTE FUNCTION platform.prevent_audit_log_mutation();

-- Fail-closed PostgreSQL Row-Level Security (missing app.current_tenant_id => 0 rows)
ALTER TABLE platform.legal_entities ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.legal_entities FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_platform_legal_entities_tenant ON platform.legal_entities;
CREATE POLICY rls_platform_legal_entities_tenant ON platform.legal_entities
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE platform.branches ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.branches FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_platform_branches_tenant ON platform.branches;
CREATE POLICY rls_platform_branches_tenant ON platform.branches
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE platform.warehouses ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.warehouses FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_platform_warehouses_tenant ON platform.warehouses;
CREATE POLICY rls_platform_warehouses_tenant ON platform.warehouses
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE platform.tenant_settings ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.tenant_settings FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_platform_tenant_settings_tenant ON platform.tenant_settings;
CREATE POLICY rls_platform_tenant_settings_tenant ON platform.tenant_settings
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE platform.feature_flags ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.feature_flags FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_platform_feature_flags_tenant ON platform.feature_flags;
CREATE POLICY rls_platform_feature_flags_tenant ON platform.feature_flags
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE platform.audit_logs ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.audit_logs FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_platform_audit_logs_tenant ON platform.audit_logs;
CREATE POLICY rls_platform_audit_logs_tenant ON platform.audit_logs
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);
