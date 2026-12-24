-- NERP Enterprise V3 — Phase 2 Identity (IAM) Schema & Fail-Closed PostgreSQL RLS

CREATE SCHEMA IF NOT EXISTS iam;

CREATE TABLE IF NOT EXISTS iam.users (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    username             VARCHAR(128) NOT NULL,
    email                VARCHAR(256) NOT NULL,
    password_hash        TEXT NOT NULL,
    must_change_password BOOLEAN NOT NULL DEFAULT TRUE,
    is_active            BOOLEAN NOT NULL DEFAULT TRUE,
    version              BIGINT NOT NULL DEFAULT 0,
    created_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by           VARCHAR(128) NOT NULL,
    updated_at_utc       TIMESTAMPTZ,
    updated_by           VARCHAR(128),
    CONSTRAINT uq_iam_users_tenant_username UNIQUE (tenant_id, username),
    CONSTRAINT uq_iam_users_tenant_email UNIQUE (tenant_id, email)
);

CREATE TABLE IF NOT EXISTS iam.roles (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(128) NOT NULL,
    is_system       BOOLEAN NOT NULL DEFAULT FALSE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_iam_roles_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS iam.role_permissions (
    tenant_id       UUID NOT NULL,
    role_id         UUID NOT NULL REFERENCES iam.roles(id),
    permission_code VARCHAR(128) NOT NULL,
    PRIMARY KEY (tenant_id, role_id, permission_code)
);

CREATE TABLE IF NOT EXISTS iam.user_role_assignments (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    user_id          UUID NOT NULL REFERENCES iam.users(id),
    role_id          UUID NOT NULL REFERENCES iam.roles(id),
    legal_entity_id  UUID,
    branch_id        UUID,
    warehouse_id     UUID,
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS iam.devices (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    user_id         UUID NOT NULL REFERENCES iam.users(id),
    device_key      VARCHAR(128) NOT NULL,
    device_name     VARCHAR(200) NOT NULL,
    fingerprint     VARCHAR(256),
    is_revoked      BOOLEAN NOT NULL DEFAULT FALSE,
    revoked_at_utc  TIMESTAMPTZ,
    revoked_reason  TEXT,
    last_seen_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_iam_devices_tenant_user_key UNIQUE (tenant_id, user_id, device_key)
);

CREATE TABLE IF NOT EXISTS iam.refresh_tokens (
    id                    UUID PRIMARY KEY,
    tenant_id             UUID NOT NULL,
    user_id               UUID NOT NULL REFERENCES iam.users(id),
    device_id             UUID NOT NULL REFERENCES iam.devices(id),
    token_family_id       UUID NOT NULL,
    token_hash            VARCHAR(128) NOT NULL UNIQUE,
    expires_at_utc        TIMESTAMPTZ NOT NULL,
    used_at_utc           TIMESTAMPTZ,
    replaced_by_token_id  UUID,
    revoked_at_utc        TIMESTAMPTZ,
    revoked_reason        TEXT,
    created_at_utc        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS ix_iam_refresh_tokens_family
    ON iam.refresh_tokens (tenant_id, token_family_id);

-- Fail-closed PostgreSQL Row-Level Security
ALTER TABLE iam.users ENABLE ROW LEVEL SECURITY;
ALTER TABLE iam.users FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_iam_users_tenant ON iam.users;
CREATE POLICY rls_iam_users_tenant ON iam.users
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE iam.roles ENABLE ROW LEVEL SECURITY;
ALTER TABLE iam.roles FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_iam_roles_tenant ON iam.roles;
CREATE POLICY rls_iam_roles_tenant ON iam.roles
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE iam.role_permissions ENABLE ROW LEVEL SECURITY;
ALTER TABLE iam.role_permissions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_iam_role_permissions_tenant ON iam.role_permissions;
CREATE POLICY rls_iam_role_permissions_tenant ON iam.role_permissions
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE iam.user_role_assignments ENABLE ROW LEVEL SECURITY;
ALTER TABLE iam.user_role_assignments FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_iam_user_role_assignments_tenant ON iam.user_role_assignments;
CREATE POLICY rls_iam_user_role_assignments_tenant ON iam.user_role_assignments
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE iam.devices ENABLE ROW LEVEL SECURITY;
ALTER TABLE iam.devices FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_iam_devices_tenant ON iam.devices;
CREATE POLICY rls_iam_devices_tenant ON iam.devices
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE iam.refresh_tokens ENABLE ROW LEVEL SECURITY;
ALTER TABLE iam.refresh_tokens FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_iam_refresh_tokens_tenant ON iam.refresh_tokens;
CREATE POLICY rls_iam_refresh_tokens_tenant ON iam.refresh_tokens
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);
