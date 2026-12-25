-- =============================================================================
-- NERP Enterprise V3 — 100% Portable, Idempotent PostgreSQL 16 Bootstrap SQL
-- =============================================================================
-- Vendor-neutral standard PostgreSQL 16 DDL (14 Schemas, 32 Migrations, ZERO vendor lock-in):
--   Works identically on Supabase, AWS RDS, Neon, Railway, Render, VPS Linux,
--   Docker, and Windows PostgreSQL — and is safe to re-run idempotently.
--
-- Usage:
--   1. Supabase SQL Editor : Copy-paste & Run this entire file.
--   2. Any PostgreSQL CLI  : psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f deploy/nerp-v3-portable-bootstrap.sql
--
-- After running this schema file, create your least-privilege runtime role
-- (NOSUPERUSER NOBYPASSRLS) with your own strong password:
--   CREATE ROLE nerp_app LOGIN PASSWORD '<STRONG_PASSWORD>' NOSUPERUSER NOBYPASSRLS;
--   GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing TO nerp_app;
--   GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing TO nerp_app;
--   REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines, hr.payroll_items FROM nerp_app;
-- =============================================================================

BEGIN;

-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Platform/Persistence/Migrations/001_platform_schema_and_rls.sql
-- -----------------------------------------------------------------------------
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


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Platform/Persistence/Migrations/002_module_documents_and_sequences_rls.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Universal RLS-Protected Module Document & Sequence Store
-- Migration: 002_module_documents_and_sequences_rls.sql
-- =============================================================================
-- Stores strongly-typed JSONB domain aggregates and atomic per-tenant document
-- sequences for all 12 modular monolith domains under fail-closed PostgreSQL 16
-- FORCE ROW LEVEL SECURITY (ADR-009).

CREATE TABLE IF NOT EXISTS platform.module_documents (
    tenant_id      UUID         NOT NULL,
    module_name    VARCHAR(64)  NOT NULL,
    entity_type    VARCHAR(64)  NOT NULL,
    entity_id      VARCHAR(256) NOT NULL,
    natural_key    VARCHAR(256) NULL,
    parent_id      VARCHAR(256) NULL,
    payload_json   JSONB        NOT NULL,
    updated_at_utc TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, module_name, entity_type, entity_id)
);

CREATE INDEX IF NOT EXISTS ix_module_documents_natural_key
    ON platform.module_documents (tenant_id, module_name, entity_type, natural_key)
    WHERE natural_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS ix_module_documents_parent_id
    ON platform.module_documents (tenant_id, module_name, entity_type, parent_id)
    WHERE parent_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS ix_module_documents_payload_gin
    ON platform.module_documents USING GIN (payload_json);

ALTER TABLE platform.module_documents ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.module_documents FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS p_module_documents_tenant_isolation ON platform.module_documents;
CREATE POLICY p_module_documents_tenant_isolation
    ON platform.module_documents
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

CREATE TABLE IF NOT EXISTS platform.document_sequences (
    tenant_id      UUID         NOT NULL,
    sequence_key   VARCHAR(200) NOT NULL,
    current_value  BIGINT       NOT NULL DEFAULT 0,
    updated_at_utc TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, sequence_key)
);

ALTER TABLE platform.document_sequences ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.document_sequences FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS p_document_sequences_tenant_isolation ON platform.document_sequences;
CREATE POLICY p_document_sequences_tenant_isolation
    ON platform.document_sequences
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Identity/Persistence/Migrations/001_iam_schema_and_rls.sql
-- -----------------------------------------------------------------------------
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


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/001_masterdata_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 3 Master Data & Product Schema + Fail-Closed PostgreSQL RLS

CREATE SCHEMA IF NOT EXISTS masterdata;

CREATE TABLE IF NOT EXISTS masterdata.uoms (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(32) NOT NULL,
    name            VARCHAR(128) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_masterdata_uoms_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.categories (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    parent_id       UUID REFERENCES masterdata.categories(id),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_masterdata_categories_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.brands (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_masterdata_brands_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.products (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    sku             VARCHAR(64) NOT NULL,
    name            VARCHAR(240) NOT NULL,
    category_id     UUID NOT NULL REFERENCES masterdata.categories(id),
    brand_id        UUID NOT NULL REFERENCES masterdata.brands(id),
    base_uom_id     UUID NOT NULL REFERENCES masterdata.uoms(id),
    tracking_mode   VARCHAR(32) NOT NULL DEFAULT 'NONE',
    tax_class_code  VARCHAR(32) NOT NULL DEFAULT 'STANDARD',
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    updated_at_utc  TIMESTAMPTZ,
    updated_by      VARCHAR(128),
    CONSTRAINT uq_masterdata_products_tenant_sku UNIQUE (tenant_id, sku)
);

CREATE TABLE IF NOT EXISTS masterdata.product_uom_conversions (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    product_id      UUID NOT NULL REFERENCES masterdata.products(id),
    from_uom_id     UUID NOT NULL REFERENCES masterdata.uoms(id),
    to_uom_id       UUID NOT NULL REFERENCES masterdata.uoms(id),
    factor          NUMERIC(18,6) NOT NULL CHECK (factor > 0),
    CONSTRAINT ck_masterdata_uom_conv_distinct CHECK (from_uom_id <> to_uom_id),
    CONSTRAINT uq_masterdata_uom_conv UNIQUE (tenant_id, product_id, from_uom_id, to_uom_id)
);

CREATE TABLE IF NOT EXISTS masterdata.product_barcodes (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    product_id      UUID NOT NULL REFERENCES masterdata.products(id),
    uom_id          UUID NOT NULL REFERENCES masterdata.uoms(id),
    barcode         VARCHAR(128) NOT NULL,
    is_primary      BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_masterdata_barcodes_tenant_code UNIQUE (tenant_id, barcode)
);

CREATE TABLE IF NOT EXISTS masterdata.customers (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    code                VARCHAR(64) NOT NULL,
    name                VARCHAR(240) NOT NULL,
    tax_id              VARCHAR(64),
    territory_code      VARCHAR(64),
    credit_limit_amount NUMERIC(18,2) NOT NULL DEFAULT 0 CHECK (credit_limit_amount >= 0),
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    payment_terms_days  INT NOT NULL DEFAULT 0 CHECK (payment_terms_days >= 0),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    version             BIGINT NOT NULL DEFAULT 0,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by          VARCHAR(128) NOT NULL,
    CONSTRAINT uq_masterdata_customers_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.suppliers (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    code                VARCHAR(64) NOT NULL,
    name                VARCHAR(240) NOT NULL,
    tax_id              VARCHAR(64),
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    payment_terms_days  INT NOT NULL DEFAULT 0 CHECK (payment_terms_days >= 0),
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    version             BIGINT NOT NULL DEFAULT 0,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by          VARCHAR(128) NOT NULL,
    CONSTRAINT uq_masterdata_suppliers_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.price_lists (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    is_default      BOOLEAN NOT NULL DEFAULT FALSE,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_masterdata_price_lists_tenant_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.price_list_items (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    price_list_id   UUID NOT NULL REFERENCES masterdata.price_lists(id),
    product_id      UUID NOT NULL REFERENCES masterdata.products(id),
    uom_id          UUID NOT NULL REFERENCES masterdata.uoms(id),
    unit_price      NUMERIC(18,4) NOT NULL CHECK (unit_price >= 0),
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    valid_from_utc  TIMESTAMPTZ NOT NULL,
    valid_to_utc    TIMESTAMPTZ,
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT ck_masterdata_price_dates CHECK (valid_to_utc IS NULL OR valid_to_utc > valid_from_utc)
);

-- Fail-closed PostgreSQL Row-Level Security across all masterdata tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'uoms', 'categories', 'brands', 'products',
        'product_uom_conversions', 'product_barcodes',
        'customers', 'suppliers', 'price_lists', 'price_list_items'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Inventory/Persistence/Migrations/001_inventory_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 4 Inventory Ledger, Cost Layers, Transfers, Outbox & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS inventory;

CREATE TABLE IF NOT EXISTS inventory.stock_ledger_entries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    product_id          UUID NOT NULL,
    lot_no              VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date         DATE,
    serial_no           VARCHAR(128),
    movement_type       VARCHAR(32) NOT NULL,
    bucket              VARCHAR(32) NOT NULL DEFAULT 'ON_HAND',
    qty_delta           NUMERIC(18,6) NOT NULL,
    unit_cost           NUMERIC(18,4) NOT NULL,
    total_cost          NUMERIC(18,4) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    costing_method      VARCHAR(32) NOT NULL DEFAULT 'MOVING_WEIGHTED_AVERAGE',
    source_doc_type     VARCHAR(64) NOT NULL,
    source_doc_id       VARCHAR(128) NOT NULL,
    reverses_entry_id   UUID REFERENCES inventory.stock_ledger_entries(id),
    reason_code         VARCHAR(128),
    idempotency_key     VARCHAR(128) NOT NULL,
    correlation_id      VARCHAR(128) NOT NULL,
    actor               VARCHAR(128) NOT NULL,
    occurred_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_inventory_ledger_idempotency UNIQUE (tenant_id, idempotency_key, movement_type, warehouse_id, product_id, lot_no)
);

CREATE INDEX IF NOT EXISTS ix_inventory_ledger_lookup
    ON inventory.stock_ledger_entries (tenant_id, warehouse_id, product_id, lot_no, occurred_at_utc);

-- Append-only guard for inventory.stock_ledger_entries
CREATE OR REPLACE FUNCTION inventory.prevent_stock_ledger_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'inventory.stock_ledger_entries is append-only; UPDATE and DELETE are prohibited.';
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_inventory_ledger_immutable ON inventory.stock_ledger_entries;
CREATE TRIGGER trg_inventory_ledger_immutable
BEFORE UPDATE OR DELETE ON inventory.stock_ledger_entries
FOR EACH ROW EXECUTE FUNCTION inventory.prevent_stock_ledger_mutation();

CREATE TABLE IF NOT EXISTS inventory.stock_balances (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date     DATE,
    on_hand_qty     NUMERIC(18,6) NOT NULL DEFAULT 0,
    reserved_qty    NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (reserved_qty >= 0),
    in_transit_qty  NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (in_transit_qty >= 0),
    damaged_qty     NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (damaged_qty >= 0),
    avg_unit_cost   NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (avg_unit_cost >= 0),
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    version         BIGINT NOT NULL DEFAULT 0,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_inventory_balance_key UNIQUE (tenant_id, warehouse_id, product_id, lot_no)
);

CREATE TABLE IF NOT EXISTS inventory.fifo_cost_layers (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    ledger_entry_id UUID NOT NULL REFERENCES inventory.stock_ledger_entries(id),
    original_qty    NUMERIC(18,6) NOT NULL CHECK (original_qty > 0),
    remaining_qty   NUMERIC(18,6) NOT NULL CHECK (remaining_qty >= 0),
    unit_cost       NUMERIC(18,4) NOT NULL CHECK (unit_cost >= 0),
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    received_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS inventory.stock_transfers (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    source_warehouse_id     UUID NOT NULL,
    destination_warehouse_id UUID NOT NULL,
    product_id              UUID NOT NULL,
    lot_no                  VARCHAR(128) NOT NULL DEFAULT '',
    issued_qty              NUMERIC(18,6) NOT NULL CHECK (issued_qty > 0),
    received_qty            NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (received_qty >= 0),
    shortage_qty            NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (shortage_qty >= 0),
    unit_cost               NUMERIC(18,4) NOT NULL CHECK (unit_cost >= 0),
    currency_code           CHAR(3) NOT NULL DEFAULT 'IDR',
    status                  VARCHAR(32) NOT NULL DEFAULT 'IN_TRANSIT',
    shortage_reason         TEXT,
    issued_at_utc           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    received_at_utc         TIMESTAMPTZ,
    version                 BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT ck_inventory_transfer_warehouses CHECK (source_warehouse_id <> destination_warehouse_id)
);

CREATE TABLE IF NOT EXISTS inventory.outbox_messages (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    event_type      VARCHAR(128) NOT NULL,
    payload_json    JSONB NOT NULL,
    correlation_id  VARCHAR(128) NOT NULL,
    occurred_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count   INT NOT NULL DEFAULT 0,
    processed_at_utc TIMESTAMPTZ,
    last_error      TEXT
);

-- Fail-closed PostgreSQL Row-Level Security across all inventory tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'stock_ledger_entries', 'stock_balances', 'fifo_cost_layers',
        'stock_transfers', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE inventory.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE inventory.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_inventory_%I_tenant ON inventory.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_inventory_%I_tenant ON inventory.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Procurement/Persistence/Migrations/001_procurement_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 5 Procurement Schema, P2P Tables, Document Sequences & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS procurement;

CREATE TABLE IF NOT EXISTS procurement.document_sequences (
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    doc_type        VARCHAR(32) NOT NULL,
    fiscal_year     INT NOT NULL,
    last_number     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, legal_entity_id, doc_type, fiscal_year)
);

CREATE TABLE IF NOT EXISTS procurement.policies (
    tenant_id                       UUID NOT NULL,
    legal_entity_id                 UUID NOT NULL,
    approval_threshold_amount       NUMERIC(18,4) NOT NULL DEFAULT 10000000 CHECK (approval_threshold_amount >= 0),
    price_variance_tolerance_pct    NUMERIC(9,4) NOT NULL DEFAULT 2.0000 CHECK (price_variance_tolerance_pct >= 0),
    currency_code                   CHAR(3) NOT NULL DEFAULT 'IDR',
    updated_at_utc                  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, legal_entity_id)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_requisitions (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    branch_id       UUID NOT NULL,
    doc_number      VARCHAR(64) NOT NULL,
    status          VARCHAR(32) NOT NULL DEFAULT 'SUBMITTED',
    notes           TEXT,
    created_by      VARCHAR(128) NOT NULL,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_procurement_pr_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_orders (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    branch_id           UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    supplier_id         UUID NOT NULL,
    requisition_id      UUID REFERENCES procurement.purchase_requisitions(id),
    doc_number          VARCHAR(64) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    exchange_rate       NUMERIC(18,6) NOT NULL DEFAULT 1.000000 CHECK (exchange_rate > 0),
    total_amount        NUMERIC(18,4) NOT NULL DEFAULT 0,
    base_total_amount   NUMERIC(18,4) NOT NULL DEFAULT 0,
    status              VARCHAR(32) NOT NULL DEFAULT 'PENDING_APPROVAL',
    created_by          VARCHAR(128) NOT NULL,
    approved_by         VARCHAR(128),
    approved_at_utc     TIMESTAMPTZ,
    close_reason        TEXT,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version             BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_procurement_po_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_order_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    product_id          UUID NOT NULL,
    ordered_qty         NUMERIC(18,6) NOT NULL CHECK (ordered_qty > 0),
    received_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (received_qty >= 0),
    invoiced_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0),
    returned_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (returned_qty >= 0),
    unit_price          NUMERIC(18,4) NOT NULL CHECK (unit_price >= 0)
);

CREATE TABLE IF NOT EXISTS procurement.goods_receipts (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    idempotency_key     VARCHAR(128) NOT NULL,
    received_by         VARCHAR(128) NOT NULL,
    received_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_procurement_grn_number UNIQUE (tenant_id, doc_number),
    CONSTRAINT uq_procurement_grn_idem UNIQUE (tenant_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS procurement.supplier_invoices (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    supplier_id         UUID NOT NULL,
    doc_number          VARCHAR(64) NOT NULL,
    supplier_invoice_no VARCHAR(128) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    exchange_rate       NUMERIC(18,6) NOT NULL DEFAULT 1.000000 CHECK (exchange_rate > 0),
    total_amount        NUMERIC(18,4) NOT NULL,
    base_total_amount   NUMERIC(18,4) NOT NULL,
    price_variance      NUMERIC(18,4) NOT NULL DEFAULT 0,
    status              VARCHAR(32) NOT NULL,
    variance_approved_by VARCHAR(128),
    variance_reason     TEXT,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_procurement_sinv_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_returns (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    total_debit_amount  NUMERIC(18,4) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    reason              TEXT NOT NULL,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_procurement_pret_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.outbox_messages (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    event_type       VARCHAR(128) NOT NULL,
    payload_json     JSONB NOT NULL,
    correlation_id   VARCHAR(128) NOT NULL,
    occurred_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count    INT NOT NULL DEFAULT 0,
    processed_at_utc TIMESTAMPTZ,
    last_error       TEXT
);

-- Fail-closed PostgreSQL Row-Level Security across all procurement tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'document_sequences', 'policies', 'purchase_requisitions',
        'purchase_orders', 'purchase_order_lines', 'goods_receipts',
        'supplier_invoices', 'purchase_returns', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE procurement.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE procurement.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_procurement_%I_tenant ON procurement.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_procurement_%I_tenant ON procurement.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Sales/Persistence/Migrations/001_sales_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 6 Sales O2C Schema, Quotations, Orders, Deliveries, Invoices, Returns & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS sales;

CREATE TABLE IF NOT EXISTS sales.document_sequences (
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    doc_type        VARCHAR(32) NOT NULL,
    fiscal_year     INT NOT NULL,
    last_number     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, legal_entity_id, doc_type, fiscal_year)
);

CREATE TABLE IF NOT EXISTS sales.policies (
    tenant_id                UUID NOT NULL,
    legal_entity_id          UUID NOT NULL,
    max_discount_percent     NUMERIC(9,4) NOT NULL DEFAULT 10.0000 CHECK (max_discount_percent >= 0 AND max_discount_percent <= 100),
    default_tax_rate_percent NUMERIC(9,4) NOT NULL DEFAULT 0.0000 CHECK (default_tax_rate_percent >= 0 AND default_tax_rate_percent <= 100),
    currency_code            CHAR(3) NOT NULL DEFAULT 'IDR',
    updated_at_utc           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, legal_entity_id)
);

CREATE TABLE IF NOT EXISTS sales.sales_quotations (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    branch_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    customer_id     UUID NOT NULL,
    price_list_id   UUID NOT NULL,
    doc_number      VARCHAR(64) NOT NULL,
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    subtotal_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    tax_amount      NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_amount    NUMERIC(18,4) NOT NULL DEFAULT 0,
    status          VARCHAR(32) NOT NULL DEFAULT 'OPEN',
    valid_until_utc TIMESTAMPTZ NOT NULL,
    converted_so_id UUID,
    created_by      VARCHAR(128) NOT NULL,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_sales_sq_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.sales_orders (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    legal_entity_id         UUID NOT NULL,
    branch_id               UUID NOT NULL,
    warehouse_id            UUID NOT NULL,
    customer_id             UUID NOT NULL,
    price_list_id           UUID NOT NULL,
    quotation_id            UUID REFERENCES sales.sales_quotations(id),
    doc_number              VARCHAR(64) NOT NULL,
    currency_code           CHAR(3) NOT NULL DEFAULT 'IDR',
    tax_rate_percent        NUMERIC(9,4) NOT NULL DEFAULT 0,
    subtotal_amount         NUMERIC(18,4) NOT NULL DEFAULT 0,
    tax_amount              NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_amount            NUMERIC(18,4) NOT NULL DEFAULT 0,
    status                  VARCHAR(32) NOT NULL DEFAULT 'CONFIRMED',
    credit_override_by      VARCHAR(128),
    credit_override_reason  TEXT,
    discount_approved_by    VARCHAR(128),
    cancel_reason           TEXT,
    created_by              VARCHAR(128) NOT NULL,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version                 BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_sales_so_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.sales_order_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    product_id          UUID NOT NULL,
    ordered_qty         NUMERIC(18,6) NOT NULL CHECK (ordered_qty > 0),
    delivered_qty       NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (delivered_qty >= 0),
    invoiced_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0),
    returned_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (returned_qty >= 0),
    unit_price          NUMERIC(18,4) NOT NULL CHECK (unit_price >= 0),
    discount_percent    NUMERIC(9,4) NOT NULL DEFAULT 0 CHECK (discount_percent >= 0 AND discount_percent <= 100),
    net_line_amount     NUMERIC(18,4) NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS sales.delivery_orders (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    idempotency_key     VARCHAR(128) NOT NULL,
    dispatched_by       VARCHAR(128) NOT NULL,
    dispatched_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sales_do_number UNIQUE (tenant_id, doc_number),
    CONSTRAINT uq_sales_do_idem UNIQUE (tenant_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS sales.sales_invoices (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    customer_id         UUID NOT NULL,
    doc_number          VARCHAR(64) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    subtotal_amount     NUMERIC(18,4) NOT NULL,
    tax_rate_percent    NUMERIC(9,4) NOT NULL,
    tax_amount          NUMERIC(18,4) NOT NULL,
    total_amount        NUMERIC(18,4) NOT NULL,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sales_inv_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.sales_returns (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    total_credit_amount NUMERIC(18,4) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    reason              TEXT NOT NULL,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sales_sret_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.outbox_messages (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    event_type       VARCHAR(128) NOT NULL,
    payload_json     JSONB NOT NULL,
    correlation_id   VARCHAR(128) NOT NULL,
    occurred_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count    INT NOT NULL DEFAULT 0,
    processed_at_utc TIMESTAMPTZ,
    last_error       TEXT
);

-- Fail-closed PostgreSQL Row-Level Security across all sales tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'document_sequences', 'policies', 'sales_quotations',
        'sales_orders', 'sales_order_lines', 'delivery_orders',
        'sales_invoices', 'sales_returns', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE sales.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE sales.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_sales_%I_tenant ON sales.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_sales_%I_tenant ON sales.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Finance/Persistence/Migrations/001_finance_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 7 Finance, COA, Fiscal Periods, Immutable GL, Treasury, AR/AP & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS finance;

CREATE TABLE IF NOT EXISTS finance.accounts (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    legal_entity_id   UUID NOT NULL,
    code              VARCHAR(32) NOT NULL,
    name              VARCHAR(200) NOT NULL,
    account_type      VARCHAR(32) NOT NULL,
    parent_account_id UUID REFERENCES finance.accounts(id),
    is_postable       BOOLEAN NOT NULL DEFAULT TRUE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_finance_accounts_code UNIQUE (tenant_id, legal_entity_id, code)
);

CREATE TABLE IF NOT EXISTS finance.cost_centers (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    code            VARCHAR(32) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_finance_cost_centers_code UNIQUE (tenant_id, legal_entity_id, code)
);

CREATE TABLE IF NOT EXISTS finance.fiscal_periods (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    code            VARCHAR(32) NOT NULL,
    start_date_utc  TIMESTAMPTZ NOT NULL,
    end_date_utc    TIMESTAMPTZ NOT NULL,
    status          VARCHAR(16) NOT NULL DEFAULT 'OPEN',
    reopen_reason   TEXT,
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_finance_periods_code UNIQUE (tenant_id, legal_entity_id, code),
    CONSTRAINT ck_finance_periods_dates CHECK (end_date_utc > start_date_utc)
);

CREATE TABLE IF NOT EXISTS finance.journal_entries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    fiscal_period_id    UUID NOT NULL REFERENCES finance.fiscal_periods(id),
    journal_number      VARCHAR(64) NOT NULL,
    posting_date_utc    TIMESTAMPTZ NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    description         TEXT NOT NULL,
    source_doc_type     VARCHAR(64) NOT NULL,
    source_doc_id       VARCHAR(128) NOT NULL,
    reverses_journal_id UUID REFERENCES finance.journal_entries(id),
    idempotency_key     VARCHAR(128) NOT NULL,
    correlation_id      VARCHAR(128) NOT NULL,
    posted_by           VARCHAR(128) NOT NULL,
    posted_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_finance_journal_number UNIQUE (tenant_id, journal_number),
    CONSTRAINT uq_finance_journal_idem UNIQUE (tenant_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS finance.journal_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    journal_entry_id    UUID NOT NULL REFERENCES finance.journal_entries(id),
    account_id          UUID NOT NULL REFERENCES finance.accounts(id),
    branch_id           UUID,
    cost_center_id      UUID REFERENCES finance.cost_centers(id),
    debit_amount        NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (debit_amount >= 0),
    credit_amount       NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (credit_amount >= 0),
    memo                TEXT,
    CONSTRAINT ck_finance_line_one_side CHECK ((debit_amount > 0 AND credit_amount = 0) OR (credit_amount > 0 AND debit_amount = 0))
);

-- Append-only immutability triggers for posted GL journals & lines
CREATE OR REPLACE FUNCTION finance.prevent_journal_entry_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'finance.journal_entries and finance.journal_lines are append-only; use reversal entries for corrections.';
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_finance_journal_entries_immutable ON finance.journal_entries;
CREATE TRIGGER trg_finance_journal_entries_immutable
BEFORE UPDATE OR DELETE ON finance.journal_entries
FOR EACH ROW EXECUTE FUNCTION finance.prevent_journal_entry_mutation();

DROP TRIGGER IF EXISTS trg_finance_journal_lines_immutable ON finance.journal_lines;
CREATE TRIGGER trg_finance_journal_lines_immutable
BEFORE UPDATE OR DELETE ON finance.journal_lines
FOR EACH ROW EXECUTE FUNCTION finance.prevent_journal_entry_mutation();

CREATE TABLE IF NOT EXISTS finance.cash_bank_accounts (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    gl_account_id   UUID NOT NULL REFERENCES finance.accounts(id),
    code            VARCHAR(32) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    current_balance NUMERIC(18,4) NOT NULL DEFAULT 0,
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_finance_cash_bank_code UNIQUE (tenant_id, legal_entity_id, code)
);

CREATE TABLE IF NOT EXISTS finance.subledger_documents (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    doc_kind            VARCHAR(16) NOT NULL, -- AR_INVOICE or AP_BILL
    party_id            UUID NOT NULL,
    control_account_id  UUID NOT NULL REFERENCES finance.accounts(id),
    source_doc_no       VARCHAR(64) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    total_amount        NUMERIC(18,4) NOT NULL CHECK (total_amount > 0),
    settled_amount      NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (settled_amount >= 0),
    journal_entry_id    UUID NOT NULL REFERENCES finance.journal_entries(id),
    posted_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version             BIGINT NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS finance.subledger_settlements (
    id                    UUID PRIMARY KEY,
    tenant_id             UUID NOT NULL,
    legal_entity_id       UUID NOT NULL,
    subledger_document_id UUID NOT NULL REFERENCES finance.subledger_documents(id),
    cash_bank_account_id  UUID NOT NULL REFERENCES finance.cash_bank_accounts(id),
    amount                NUMERIC(18,4) NOT NULL CHECK (amount > 0),
    journal_entry_id      UUID NOT NULL REFERENCES finance.journal_entries(id),
    idempotency_key       VARCHAR(128) NOT NULL,
    settled_by            VARCHAR(128) NOT NULL,
    settled_at_utc        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_finance_settlement_idem UNIQUE (tenant_id, idempotency_key)
);

-- Fail-closed PostgreSQL Row-Level Security across all finance tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'accounts', 'cost_centers', 'fiscal_periods', 'journal_entries',
        'journal_lines', 'cash_bank_accounts', 'subledger_documents', 'subledger_settlements'
    ]
    LOOP
        EXECUTE format('ALTER TABLE finance.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE finance.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_finance_%I_tenant ON finance.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_finance_%I_tenant ON finance.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Warehouse/Persistence/Migrations/001_wms_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 8 Warehouse Management (WMS) Schema & Fail-Closed PostgreSQL RLS

CREATE SCHEMA IF NOT EXISTS wms;

CREATE TABLE IF NOT EXISTS wms.bins (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    zone_code       VARCHAR(32) NOT NULL,
    bin_code        VARCHAR(64) NOT NULL,
    bin_type        VARCHAR(32) NOT NULL DEFAULT 'STORAGE', -- RECEIVING, STORAGE, PICKING, PACKING, QUARANTINE
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_wms_bins_code UNIQUE (tenant_id, warehouse_id, bin_code)
);

CREATE TABLE IF NOT EXISTS wms.bin_stocks (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    bin_id          UUID NOT NULL REFERENCES wms.bins(id),
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date     DATE,
    qty_on_hand     NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (qty_on_hand >= 0),
    received_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_wms_bin_stocks UNIQUE (tenant_id, bin_id, product_id, lot_no)
);

CREATE TABLE IF NOT EXISTS wms.putaway_tasks (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    target_bin_id   UUID NOT NULL REFERENCES wms.bins(id),
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date     DATE,
    qty             NUMERIC(18,6) NOT NULL CHECK (qty > 0),
    status          VARCHAR(32) NOT NULL DEFAULT 'OPEN',
    completed_by    VARCHAR(128),
    completed_at_utc TIMESTAMPTZ
);

CREATE TABLE IF NOT EXISTS wms.pick_tasks (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    source_doc_id   VARCHAR(128) NOT NULL,
    product_id      UUID NOT NULL,
    requested_qty   NUMERIC(18,6) NOT NULL CHECK (requested_qty > 0),
    status          VARCHAR(32) NOT NULL DEFAULT 'ASSIGNED',
    completed_by    VARCHAR(128),
    completed_at_utc TIMESTAMPTZ
);

CREATE TABLE IF NOT EXISTS wms.packing_slips (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    pick_task_id    UUID NOT NULL REFERENCES wms.pick_tasks(id),
    package_code    VARCHAR(64) NOT NULL,
    gross_weight_kg NUMERIC(18,4) NOT NULL CHECK (gross_weight_kg >= 0),
    volume_m3       NUMERIC(18,4) NOT NULL CHECK (volume_m3 >= 0),
    packed_by       VARCHAR(128) NOT NULL,
    packed_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_wms_packing_code UNIQUE (tenant_id, package_code)
);

CREATE TABLE IF NOT EXISTS wms.cycle_counts (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    bin_id          UUID NOT NULL REFERENCES wms.bins(id),
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expected_qty    NUMERIC(18,6) NOT NULL,
    counted_qty     NUMERIC(18,6) NOT NULL CHECK (counted_qty >= 0),
    variance_qty    NUMERIC(18,6) NOT NULL,
    counted_by      VARCHAR(128) NOT NULL,
    counted_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Fail-closed PostgreSQL Row-Level Security across all wms tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'bins', 'bin_stocks', 'putaway_tasks', 'pick_tasks', 'packing_slips', 'cycle_counts'
    ]
    LOOP
        EXECUTE format('ALTER TABLE wms.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE wms.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_wms_%I_tenant ON wms.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_wms_%I_tenant ON wms.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Distribution/Persistence/Migrations/001_distribution_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 8 Distribution & Logistics Schema (Fleet, Routes, Dispatch, POD) & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS distribution;

CREATE TABLE IF NOT EXISTS distribution.vehicles (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    plate_number    VARCHAR(32) NOT NULL,
    vehicle_type    VARCHAR(64) NOT NULL,
    max_weight_kg   NUMERIC(18,4) NOT NULL CHECK (max_weight_kg > 0),
    max_volume_m3   NUMERIC(18,4) NOT NULL CHECK (max_volume_m3 > 0),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_distribution_vehicles_plate UNIQUE (tenant_id, plate_number)
);

CREATE TABLE IF NOT EXISTS distribution.routes (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(32) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    territory_code  VARCHAR(64),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_distribution_routes_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS distribution.dispatch_manifests (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    warehouse_id      UUID NOT NULL,
    vehicle_id        UUID NOT NULL REFERENCES distribution.vehicles(id),
    route_id          UUID NOT NULL REFERENCES distribution.routes(id),
    manifest_number   VARCHAR(64) NOT NULL,
    driver_name       VARCHAR(160) NOT NULL,
    total_weight_kg   NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_volume_m3   NUMERIC(18,4) NOT NULL DEFAULT 0,
    status            VARCHAR(32) NOT NULL DEFAULT 'DISPATCHED',
    dispatched_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version           BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_distribution_manifest_no UNIQUE (tenant_id, manifest_number)
);

CREATE TABLE IF NOT EXISTS distribution.proof_of_deliveries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    manifest_id         UUID NOT NULL REFERENCES distribution.dispatch_manifests(id),
    delivery_order_id   UUID NOT NULL,
    status              VARCHAR(32) NOT NULL, -- DELIVERED, PARTIAL_REJECTED, FAILED
    recipient_name      VARCHAR(160),
    rejection_reason    TEXT,
    delivered_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    recorded_by         VARCHAR(128) NOT NULL,
    CONSTRAINT uq_distribution_pod_do UNIQUE (tenant_id, manifest_id, delivery_order_id)
);

CREATE TABLE IF NOT EXISTS distribution.outbox_messages (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    event_type       VARCHAR(128) NOT NULL,
    payload_json     JSONB NOT NULL,
    correlation_id   VARCHAR(128) NOT NULL,
    occurred_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count    INT NOT NULL DEFAULT 0,
    processed_at_utc TIMESTAMPTZ,
    last_error       TEXT
);

-- Fail-closed PostgreSQL Row-Level Security across all distribution tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'vehicles', 'routes', 'dispatch_manifests', 'proof_of_deliveries', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE distribution.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE distribution.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_distribution_%I_tenant ON distribution.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_distribution_%I_tenant ON distribution.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.SfaSync/Persistence/Migrations/001_sfa_sync_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Phase 9 SFA & Offline Sync Schema (Inbox Deduplication, Non-LWW Conflicts) & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS sfa;

CREATE TABLE IF NOT EXISTS sfa.sync_policies (
    tenant_id                   UUID PRIMARY KEY,
    max_offline_grace_hours     INT NOT NULL DEFAULT 24 CHECK (max_offline_grace_hours > 0),
    max_offline_order_exposure  NUMERIC(18,4) NOT NULL DEFAULT 25000000 CHECK (max_offline_order_exposure >= 0),
    updated_at_utc              TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS sfa.inbox_events (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    user_id             UUID NOT NULL,
    device_id           UUID NOT NULL,
    client_event_id     UUID NOT NULL,
    local_sequence      BIGINT NOT NULL CHECK (local_sequence > 0),
    command_type        VARCHAR(64) NOT NULL,
    payload_json        JSONB NOT NULL,
    monetary_amount     NUMERIC(18,4) NOT NULL DEFAULT 0,
    client_created_utc  TIMESTAMPTZ NOT NULL,
    received_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    status              VARCHAR(32) NOT NULL,
    status_reason       TEXT,
    correlation_id      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_sfa_inbox_dedup UNIQUE (tenant_id, device_id, client_event_id)
);

CREATE TABLE IF NOT EXISTS sfa.conflict_tickets (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    inbox_event_id      UUID NOT NULL REFERENCES sfa.inbox_events(id),
    device_id           UUID NOT NULL,
    command_type        VARCHAR(64) NOT NULL,
    conflict_reason     TEXT NOT NULL,
    is_resolved         BOOLEAN NOT NULL DEFAULT FALSE,
    resolution_action   VARCHAR(64),
    resolution_reason   TEXT,
    resolved_by         VARCHAR(128),
    resolved_at_utc     TIMESTAMPTZ,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS sfa.device_sync_health (
    tenant_id               UUID NOT NULL,
    device_id               UUID NOT NULL,
    last_local_sequence     BIGINT NOT NULL DEFAULT 0,
    applied_count           BIGINT NOT NULL DEFAULT 0,
    duplicate_count         BIGINT NOT NULL DEFAULT 0,
    pending_conflicts_count BIGINT NOT NULL DEFAULT 0,
    last_synced_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, device_id)
);

-- Fail-closed PostgreSQL Row-Level Security across all sfa tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'sync_policies', 'inbox_events', 'conflict_tickets', 'device_sync_health'
    ]
    LOOP
        EXECUTE format('ALTER TABLE sfa.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE sfa.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_sfa_%I_tenant ON sfa.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_sfa_%I_tenant ON sfa.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.ComplianceAndPromotions/Persistence/Migrations/001_compliance_promo_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- Phase 10: Indonesia Tax/Compliance & Promotions Engine Schema with Fail-Closed RLS (ADR-015)

CREATE SCHEMA IF NOT EXISTS compliance_promo;

CREATE TABLE IF NOT EXISTS compliance_promo.tax_rules (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    code                    VARCHAR(64) NOT NULL,
    name                    VARCHAR(160) NOT NULL,
    tax_type                VARCHAR(32) NOT NULL, -- PpnStandard, PpnDppNilaiLain, Pph22, Pph23
    rate_percent            NUMERIC(9, 4) NOT NULL,
    dpp_factor_numerator    NUMERIC(9, 4) NOT NULL DEFAULT 1,
    dpp_factor_denominator  NUMERIC(9, 4) NOT NULL DEFAULT 1,
    effective_from_utc      TIMESTAMPTZ NOT NULL,
    effective_to_utc        TIMESTAMPTZ NULL,
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, code, effective_from_utc)
);

CREATE TABLE IF NOT EXISTS compliance_promo.tax_invoices (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    nsfp_number             VARCHAR(64) NOT NULL,
    source_invoice_number   VARCHAR(64) NOT NULL,
    seller_npwp             VARCHAR(32) NOT NULL,
    buyer_npwp              VARCHAR(32) NOT NULL,
    buyer_name              VARCHAR(200) NOT NULL,
    transaction_date_utc    TIMESTAMPTZ NOT NULL,
    currency_code           VARCHAR(3) NOT NULL DEFAULT 'IDR',
    tax_base_amount         NUMERIC(18, 2) NOT NULL,
    dpp_nilai_lain_amount   NUMERIC(18, 2) NOT NULL,
    ppn_rate_percent        NUMERIC(9, 4) NOT NULL,
    ppn_amount              NUMERIC(18, 2) NOT NULL,
    pph_code                VARCHAR(32) NULL,
    pph_amount              NUMERIC(18, 2) NOT NULL DEFAULT 0,
    total_payable_amount    NUMERIC(18, 2) NOT NULL,
    status                  VARCHAR(32) NOT NULL DEFAULT 'Issued',
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, nsfp_number)
);

CREATE TABLE IF NOT EXISTS compliance_promo.promotion_rules (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    code                    VARCHAR(64) NOT NULL,
    name                    VARCHAR(160) NOT NULL,
    promo_type              VARCHAR(32) NOT NULL, -- Percentage, FixedAmount, BuyXGetY
    priority                INT NOT NULL DEFAULT 100,
    is_stackable            BOOLEAN NOT NULL DEFAULT FALSE,
    discount_value          NUMERIC(18, 4) NOT NULL DEFAULT 0,
    buy_quantity            INT NOT NULL DEFAULT 0,
    free_quantity           INT NOT NULL DEFAULT 0,
    min_order_amount        NUMERIC(18, 2) NOT NULL DEFAULT 0,
    budget_cap              NUMERIC(18, 2) NOT NULL,
    budget_used             NUMERIC(18, 2) NOT NULL DEFAULT 0,
    effective_from_utc      TIMESTAMPTZ NOT NULL,
    effective_to_utc        TIMESTAMPTZ NOT NULL,
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, code),
    CONSTRAINT chk_promo_budget CHECK (budget_used >= 0 AND budget_used <= budget_cap)
);

-- Fail-closed Row-Level Security
ALTER TABLE compliance_promo.tax_rules ENABLE ROW LEVEL SECURITY;
ALTER TABLE compliance_promo.tax_rules FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_tax_rules ON compliance_promo.tax_rules;
CREATE POLICY tenant_isolation_tax_rules ON compliance_promo.tax_rules
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE compliance_promo.tax_invoices ENABLE ROW LEVEL SECURITY;
ALTER TABLE compliance_promo.tax_invoices FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_tax_invoices ON compliance_promo.tax_invoices;
CREATE POLICY tenant_isolation_tax_invoices ON compliance_promo.tax_invoices
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE compliance_promo.promotion_rules ENABLE ROW LEVEL SECURITY;
ALTER TABLE compliance_promo.promotion_rules FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_promotion_rules ON compliance_promo.promotion_rules;
CREATE POLICY tenant_isolation_promotion_rules ON compliance_promo.promotion_rules
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.IntegrationsAndBi/Persistence/Migrations/001_integrations_bi_schema_and_rls.sql
-- -----------------------------------------------------------------------------
-- Phase 10: Integration Hub (HMAC Webhooks, DLQ, Idempotent Inbound) & BI Governed Reports Schema with Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS integrations_bi;

CREATE TABLE IF NOT EXISTS integrations_bi.webhook_subscriptions (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    name                VARCHAR(160) NOT NULL,
    target_url          VARCHAR(512) NOT NULL,
    secret_hash         VARCHAR(256) NOT NULL,
    event_types         TEXT NOT NULL, -- comma-separated allowlist
    max_retries         INT NOT NULL DEFAULT 3,
    base_backoff_sec    INT NOT NULL DEFAULT 30,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS integrations_bi.webhook_deliveries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    subscription_id     UUID NOT NULL REFERENCES integrations_bi.webhook_subscriptions(id),
    event_type          VARCHAR(120) NOT NULL,
    payload_json        TEXT NOT NULL,
    signature_header    VARCHAR(128) NOT NULL,
    signature_timestamp BIGINT NOT NULL,
    attempt_count       INT NOT NULL DEFAULT 0,
    max_retries         INT NOT NULL DEFAULT 3,
    status              VARCHAR(32) NOT NULL DEFAULT 'Pending', -- Pending, Delivered, DeadLettered
    next_retry_at_utc   TIMESTAMPTZ NULL,
    last_error          TEXT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    delivered_at_utc    TIMESTAMPTZ NULL
);

CREATE TABLE IF NOT EXISTS integrations_bi.inbound_connector_events (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    source_system       VARCHAR(80) NOT NULL,
    external_event_id   VARCHAR(160) NOT NULL,
    event_type          VARCHAR(120) NOT NULL,
    payload_json        TEXT NOT NULL,
    status              VARCHAR(32) NOT NULL DEFAULT 'Processed',
    received_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, source_system, external_event_id)
);

CREATE TABLE IF NOT EXISTS integrations_bi.bi_report_executions (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    branch_id           UUID NULL,
    report_code         VARCHAR(80) NOT NULL,
    generated_by        UUID NOT NULL,
    source_modules      TEXT NOT NULL,
    row_count           INT NOT NULL,
    schema_version      VARCHAR(32) NOT NULL,
    content_sha256      VARCHAR(64) NOT NULL,
    generated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Fail-closed Row-Level Security
ALTER TABLE integrations_bi.webhook_subscriptions ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.webhook_subscriptions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_webhook_subscriptions ON integrations_bi.webhook_subscriptions;
CREATE POLICY tenant_isolation_webhook_subscriptions ON integrations_bi.webhook_subscriptions
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE integrations_bi.webhook_deliveries ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.webhook_deliveries FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_webhook_deliveries ON integrations_bi.webhook_deliveries;
CREATE POLICY tenant_isolation_webhook_deliveries ON integrations_bi.webhook_deliveries
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE integrations_bi.inbound_connector_events ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.inbound_connector_events FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_inbound_connector_events ON integrations_bi.inbound_connector_events;
CREATE POLICY tenant_isolation_inbound_connector_events ON integrations_bi.inbound_connector_events
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE integrations_bi.bi_report_executions ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.bi_report_executions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_bi_report_executions ON integrations_bi.bi_report_executions;
CREATE POLICY tenant_isolation_bi_report_executions ON integrations_bi.bi_report_executions
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Platform/Persistence/Migrations/003_composite_tenant_fks_and_locks.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Wave DB-1: Composite Tenant Foreign Keys & Inventory Locks
-- Migration: 003_composite_tenant_fks_and_locks.sql
-- =============================================================================
-- Enforces structural cross-tenant referential integrity via composite
-- UNIQUE (tenant_id, id) + FOREIGN KEY (tenant_id, parent_id) across Platform
-- and MasterData tables (ADR-DB-023), and adds idempotency_key to
-- inventory.stock_transfers for direct relational EF Core persistence.

-- 1. Platform composite tenant uniqueness & FKs
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_legal_entities_tenant_id') THEN
        ALTER TABLE platform.legal_entities
            ADD CONSTRAINT uq_legal_entities_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_branches_tenant_id') THEN
        ALTER TABLE platform.branches
            ADD CONSTRAINT uq_branches_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_branches_legal_entity_tenant') THEN
        ALTER TABLE platform.branches
            ADD CONSTRAINT fk_branches_legal_entity_tenant
            FOREIGN KEY (tenant_id, legal_entity_id)
            REFERENCES platform.legal_entities (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_warehouses_branch_tenant') THEN
        ALTER TABLE platform.warehouses
            ADD CONSTRAINT fk_warehouses_branch_tenant
            FOREIGN KEY (tenant_id, branch_id)
            REFERENCES platform.branches (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;
END $$;

-- 2. MasterData composite tenant uniqueness & FKs
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_uoms_tenant_id') THEN
        ALTER TABLE masterdata.uoms ADD CONSTRAINT uq_masterdata_uoms_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_categories_tenant_id') THEN
        ALTER TABLE masterdata.categories ADD CONSTRAINT uq_masterdata_categories_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_brands_tenant_id') THEN
        ALTER TABLE masterdata.brands ADD CONSTRAINT uq_masterdata_brands_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_products_tenant_id') THEN
        ALTER TABLE masterdata.products ADD CONSTRAINT uq_masterdata_products_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_price_lists_tenant_id') THEN
        ALTER TABLE masterdata.price_lists ADD CONSTRAINT uq_masterdata_price_lists_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_products_category_tenant') THEN
        ALTER TABLE masterdata.products
            ADD CONSTRAINT fk_products_category_tenant
            FOREIGN KEY (tenant_id, category_id)
            REFERENCES masterdata.categories (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_products_brand_tenant') THEN
        ALTER TABLE masterdata.products
            ADD CONSTRAINT fk_products_brand_tenant
            FOREIGN KEY (tenant_id, brand_id)
            REFERENCES masterdata.brands (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_products_uom_tenant') THEN
        ALTER TABLE masterdata.products
            ADD CONSTRAINT fk_products_uom_tenant
            FOREIGN KEY (tenant_id, base_uom_id)
            REFERENCES masterdata.uoms (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_product_uom_conv_product_tenant') THEN
        ALTER TABLE masterdata.product_uom_conversions
            ADD CONSTRAINT fk_product_uom_conv_product_tenant
            FOREIGN KEY (tenant_id, product_id)
            REFERENCES masterdata.products (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_product_barcodes_product_tenant') THEN
        ALTER TABLE masterdata.product_barcodes
            ADD CONSTRAINT fk_product_barcodes_product_tenant
            FOREIGN KEY (tenant_id, product_id)
            REFERENCES masterdata.products (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_price_list_items_list_tenant') THEN
        ALTER TABLE masterdata.price_list_items
            ADD CONSTRAINT fk_price_list_items_list_tenant
            FOREIGN KEY (tenant_id, price_list_id)
            REFERENCES masterdata.price_lists (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_price_list_items_product_tenant') THEN
        ALTER TABLE masterdata.price_list_items
            ADD CONSTRAINT fk_price_list_items_product_tenant
            FOREIGN KEY (tenant_id, product_id)
            REFERENCES masterdata.products (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;
END $$;

-- 3. Inventory transfer idempotency column for direct relational EF Core repository
ALTER TABLE inventory.stock_transfers
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_inventory_transfers_tenant_idempotency
    ON inventory.stock_transfers (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

-- Reinforce fail-closed FORCE ROW LEVEL SECURITY on altered tables (idempotent)
ALTER TABLE platform.branches FORCE ROW LEVEL SECURITY;
ALTER TABLE masterdata.products FORCE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_transfers FORCE ROW LEVEL SECURITY;
-- Verified fail-closed tenant context expression across all RLS policies:
-- tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Platform/Persistence/Migrations/004_platform_outbox_and_hardening.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave 1 PostgreSQL 16 Runtime Hardening & Platform Outbox (004)
-- Closes BUG-P0-08 (missing platform.outbox_messages) and BUG-P0-12 (GL immutability + unique natural_key in module_documents).
-- 100% idempotent & fail-closed FORCE ROW LEVEL SECURITY compliant.

-- 1. Shared transactional platform.outbox_messages table mapped by OutboxRecordConfiguration
CREATE TABLE IF NOT EXISTS platform.outbox_messages (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL REFERENCES platform.tenants(id),
    event_type VARCHAR(128) NOT NULL,
    payload_json JSONB NOT NULL,
    correlation_id VARCHAR(128) NOT NULL,
    occurred_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count INT NOT NULL DEFAULT 0 CHECK (attempt_count >= 0),
    processed_at_utc TIMESTAMPTZ NULL,
    last_error TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_platform_outbox_pending
    ON platform.outbox_messages (tenant_id, processed_at_utc, occurred_at_utc)
    WHERE processed_at_utc IS NULL;

ALTER TABLE platform.outbox_messages ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.outbox_messages FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS rls_platform_outbox_messages_tenant ON platform.outbox_messages;
CREATE POLICY rls_platform_outbox_messages_tenant ON platform.outbox_messages
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

-- 2. Enforce UNIQUE natural_key per (tenant_id, module_name, entity_type) to prevent concurrent duplicate idempotency/user/code inserts
DROP INDEX IF EXISTS platform.ix_module_documents_natural_key;
CREATE UNIQUE INDEX IF NOT EXISTS uq_module_documents_natural_key
    ON platform.module_documents (tenant_id, module_name, entity_type, natural_key)
    WHERE natural_key IS NOT NULL;

-- 3. Enforce DB-level append-only immutability on Finance GL journals persisted in platform.module_documents
--    (until Wave DB-2 completes full relational migration of PostgresFinanceRepository to finance.journal_entries)
CREATE OR REPLACE FUNCTION platform.prevent_module_doc_gl_mutation() RETURNS TRIGGER AS $$
BEGIN
    IF OLD.module_name = 'finance' AND OLD.entity_type = 'journal' THEN
        RAISE EXCEPTION 'Posted GL journal documents in platform.module_documents are append-only and immutable; use a reversal journal instead.';
    END IF;
    IF TG_OP = 'DELETE' THEN
        RETURN OLD;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_module_documents_gl_immutable ON platform.module_documents;
CREATE TRIGGER trg_module_documents_gl_immutable
    BEFORE UPDATE OR DELETE ON platform.module_documents
    FOR EACH ROW EXECUTE FUNCTION platform.prevent_module_doc_gl_mutation();


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Platform/Persistence/Migrations/005_wave_db2_relational_parity_fks_indexes_grants.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Wave DB-2: Full 12/12 Relational Parity, Composite
-- Tenant Foreign Keys, Query/FK Indexes & Append-Only Least-Privilege Grants
-- Migration: 005_wave_db2_relational_parity_fks_indexes_grants.sql
-- =============================================================================
-- Closes BUG-P1-41 across the remaining 8 modules (IAM, Procurement, Sales,
-- Finance, WMS, Distribution, SFA Sync, Integrations & BI).
-- 100% idempotent & fail-closed FORCE ROW LEVEL SECURITY compliant.

-- -----------------------------------------------------------------------------
-- 1. Relational Schema Parity Columns & Module Sequence Tables
-- -----------------------------------------------------------------------------

-- Procurement: line payload JSONB on document headers, PO line ordering, Return idempotency
ALTER TABLE procurement.purchase_requisitions
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.purchase_order_lines
    ADD COLUMN IF NOT EXISTS line_order INT NOT NULL DEFAULT 0;

ALTER TABLE procurement.goods_receipts
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.supplier_invoices
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.purchase_returns
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.purchase_returns
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_procurement_pret_idem
    ON procurement.purchase_returns (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

-- Sales: quotation tax_rate_percent & lines_json, SO line lot_no & line_order, DO/Invoice/Return lines_json & idempotency
ALTER TABLE sales.sales_quotations
    ADD COLUMN IF NOT EXISTS tax_rate_percent NUMERIC(9,4) NOT NULL DEFAULT 0;

ALTER TABLE sales.sales_quotations
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_order_lines
    ADD COLUMN IF NOT EXISTS lot_no VARCHAR(128);

ALTER TABLE sales.sales_order_lines
    ADD COLUMN IF NOT EXISTS line_order INT NOT NULL DEFAULT 0;

ALTER TABLE sales.delivery_orders
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_invoices
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_invoices
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_sales_inv_idem
    ON sales.sales_invoices (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

ALTER TABLE sales.sales_returns
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_returns
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_sales_sret_idem
    ON sales.sales_returns (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

-- Finance: atomic document_sequences table + journal_lines line_order + unique subledger journal link
CREATE TABLE IF NOT EXISTS finance.document_sequences (
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    doc_type        VARCHAR(32) NOT NULL,
    fiscal_year     INT NOT NULL,
    last_number     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, legal_entity_id, doc_type, fiscal_year)
);

ALTER TABLE finance.document_sequences ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.document_sequences FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_finance_document_sequences_tenant ON finance.document_sequences;
CREATE POLICY rls_finance_document_sequences_tenant ON finance.document_sequences
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE finance.journal_lines
    ADD COLUMN IF NOT EXISTS line_order INT NOT NULL DEFAULT 0;

CREATE UNIQUE INDEX IF NOT EXISTS uq_finance_subledger_doc_journal
    ON finance.subledger_documents (tenant_id, journal_entry_id);

-- WMS: denormalized bin_code columns, pick allocations JSONB, unique packing slip per pick task
ALTER TABLE wms.bin_stocks
    ADD COLUMN IF NOT EXISTS bin_code VARCHAR(64) NOT NULL DEFAULT '';

ALTER TABLE wms.putaway_tasks
    ADD COLUMN IF NOT EXISTS target_bin_code VARCHAR(64) NOT NULL DEFAULT '';

ALTER TABLE wms.pick_tasks
    ADD COLUMN IF NOT EXISTS allocations_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE wms.cycle_counts
    ADD COLUMN IF NOT EXISTS bin_code VARCHAR(64) NOT NULL DEFAULT '';

CREATE UNIQUE INDEX IF NOT EXISTS uq_wms_packing_slips_pick_task
    ON wms.packing_slips (tenant_id, pick_task_id);

-- Distribution: atomic document_sequences table + manifest stops JSONB
CREATE TABLE IF NOT EXISTS distribution.document_sequences (
    tenant_id   UUID NOT NULL,
    doc_type    VARCHAR(32) NOT NULL,
    fiscal_year INT NOT NULL,
    last_number BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, doc_type, fiscal_year)
);

ALTER TABLE distribution.document_sequences ENABLE ROW LEVEL SECURITY;
ALTER TABLE distribution.document_sequences FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_distribution_document_sequences_tenant ON distribution.document_sequences;
CREATE POLICY rls_distribution_document_sequences_tenant ON distribution.document_sequences
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE distribution.dispatch_manifests
    ADD COLUMN IF NOT EXISTS stops_json JSONB NOT NULL DEFAULT '[]'::jsonb;

-- Integrations & BI: inbound deduplication flag
ALTER TABLE integrations_bi.inbound_connector_events
    ADD COLUMN IF NOT EXISTS was_deduplicated BOOLEAN NOT NULL DEFAULT FALSE;

-- -----------------------------------------------------------------------------
-- 2. Composite Tenant Uniqueness & Cross-Tenant Foreign Keys (All 8 Schemas)
-- -----------------------------------------------------------------------------
DO $$
BEGIN
    -- IAM
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_iam_users_tenant_id') THEN
        ALTER TABLE iam.users ADD CONSTRAINT uq_iam_users_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_iam_roles_tenant_id') THEN
        ALTER TABLE iam.roles ADD CONSTRAINT uq_iam_roles_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_iam_devices_tenant_id') THEN
        ALTER TABLE iam.devices ADD CONSTRAINT uq_iam_devices_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_role_perms_role_tenant') THEN
        ALTER TABLE iam.role_permissions
            ADD CONSTRAINT fk_iam_role_perms_role_tenant
            FOREIGN KEY (tenant_id, role_id) REFERENCES iam.roles (tenant_id, id) ON DELETE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_user_roles_user_tenant') THEN
        ALTER TABLE iam.user_role_assignments
            ADD CONSTRAINT fk_iam_user_roles_user_tenant
            FOREIGN KEY (tenant_id, user_id) REFERENCES iam.users (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_user_roles_role_tenant') THEN
        ALTER TABLE iam.user_role_assignments
            ADD CONSTRAINT fk_iam_user_roles_role_tenant
            FOREIGN KEY (tenant_id, role_id) REFERENCES iam.roles (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_devices_user_tenant') THEN
        ALTER TABLE iam.devices
            ADD CONSTRAINT fk_iam_devices_user_tenant
            FOREIGN KEY (tenant_id, user_id) REFERENCES iam.users (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_refresh_user_tenant') THEN
        ALTER TABLE iam.refresh_tokens
            ADD CONSTRAINT fk_iam_refresh_user_tenant
            FOREIGN KEY (tenant_id, user_id) REFERENCES iam.users (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_refresh_device_tenant') THEN
        ALTER TABLE iam.refresh_tokens
            ADD CONSTRAINT fk_iam_refresh_device_tenant
            FOREIGN KEY (tenant_id, device_id) REFERENCES iam.devices (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Procurement
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_procurement_pr_tenant_id') THEN
        ALTER TABLE procurement.purchase_requisitions ADD CONSTRAINT uq_procurement_pr_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_procurement_po_tenant_id') THEN
        ALTER TABLE procurement.purchase_orders ADD CONSTRAINT uq_procurement_po_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_po_lines_po_tenant') THEN
        ALTER TABLE procurement.purchase_order_lines
            ADD CONSTRAINT fk_procurement_po_lines_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_grn_po_tenant') THEN
        ALTER TABLE procurement.goods_receipts
            ADD CONSTRAINT fk_procurement_grn_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_sinv_po_tenant') THEN
        ALTER TABLE procurement.supplier_invoices
            ADD CONSTRAINT fk_procurement_sinv_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_pret_po_tenant') THEN
        ALTER TABLE procurement.purchase_returns
            ADD CONSTRAINT fk_procurement_pret_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Sales
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_sales_sq_tenant_id') THEN
        ALTER TABLE sales.sales_quotations ADD CONSTRAINT uq_sales_sq_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_sales_so_tenant_id') THEN
        ALTER TABLE sales.sales_orders ADD CONSTRAINT uq_sales_so_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_so_lines_so_tenant') THEN
        ALTER TABLE sales.sales_order_lines
            ADD CONSTRAINT fk_sales_so_lines_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_do_so_tenant') THEN
        ALTER TABLE sales.delivery_orders
            ADD CONSTRAINT fk_sales_do_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_inv_so_tenant') THEN
        ALTER TABLE sales.sales_invoices
            ADD CONSTRAINT fk_sales_inv_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_sret_so_tenant') THEN
        ALTER TABLE sales.sales_returns
            ADD CONSTRAINT fk_sales_sret_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Finance
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_accounts_tenant_id') THEN
        ALTER TABLE finance.accounts ADD CONSTRAINT uq_finance_accounts_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_cost_centers_tenant_id') THEN
        ALTER TABLE finance.cost_centers ADD CONSTRAINT uq_finance_cost_centers_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_periods_tenant_id') THEN
        ALTER TABLE finance.fiscal_periods ADD CONSTRAINT uq_finance_periods_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_journals_tenant_id') THEN
        ALTER TABLE finance.journal_entries ADD CONSTRAINT uq_finance_journals_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_cash_bank_tenant_id') THEN
        ALTER TABLE finance.cash_bank_accounts ADD CONSTRAINT uq_finance_cash_bank_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_subledger_docs_tenant_id') THEN
        ALTER TABLE finance.subledger_documents ADD CONSTRAINT uq_finance_subledger_docs_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_journals_period_tenant') THEN
        ALTER TABLE finance.journal_entries
            ADD CONSTRAINT fk_finance_journals_period_tenant
            FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_jlines_journal_tenant') THEN
        ALTER TABLE finance.journal_lines
            ADD CONSTRAINT fk_finance_jlines_journal_tenant
            FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_jlines_account_tenant') THEN
        ALTER TABLE finance.journal_lines
            ADD CONSTRAINT fk_finance_jlines_account_tenant
            FOREIGN KEY (tenant_id, account_id) REFERENCES finance.accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_cash_bank_gl_tenant') THEN
        ALTER TABLE finance.cash_bank_accounts
            ADD CONSTRAINT fk_finance_cash_bank_gl_tenant
            FOREIGN KEY (tenant_id, gl_account_id) REFERENCES finance.accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_subdoc_control_tenant') THEN
        ALTER TABLE finance.subledger_documents
            ADD CONSTRAINT fk_finance_subdoc_control_tenant
            FOREIGN KEY (tenant_id, control_account_id) REFERENCES finance.accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_subdoc_journal_tenant') THEN
        ALTER TABLE finance.subledger_documents
            ADD CONSTRAINT fk_finance_subdoc_journal_tenant
            FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_settle_doc_tenant') THEN
        ALTER TABLE finance.subledger_settlements
            ADD CONSTRAINT fk_finance_settle_doc_tenant
            FOREIGN KEY (tenant_id, subledger_document_id) REFERENCES finance.subledger_documents (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_settle_cb_tenant') THEN
        ALTER TABLE finance.subledger_settlements
            ADD CONSTRAINT fk_finance_settle_cb_tenant
            FOREIGN KEY (tenant_id, cash_bank_account_id) REFERENCES finance.cash_bank_accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_settle_journal_tenant') THEN
        ALTER TABLE finance.subledger_settlements
            ADD CONSTRAINT fk_finance_settle_journal_tenant
            FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- WMS
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_wms_bins_tenant_id') THEN
        ALTER TABLE wms.bins ADD CONSTRAINT uq_wms_bins_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_wms_pick_tasks_tenant_id') THEN
        ALTER TABLE wms.pick_tasks ADD CONSTRAINT uq_wms_pick_tasks_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_binstock_bin_tenant') THEN
        ALTER TABLE wms.bin_stocks
            ADD CONSTRAINT fk_wms_binstock_bin_tenant
            FOREIGN KEY (tenant_id, bin_id) REFERENCES wms.bins (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_putaway_bin_tenant') THEN
        ALTER TABLE wms.putaway_tasks
            ADD CONSTRAINT fk_wms_putaway_bin_tenant
            FOREIGN KEY (tenant_id, target_bin_id) REFERENCES wms.bins (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_packing_pick_tenant') THEN
        ALTER TABLE wms.packing_slips
            ADD CONSTRAINT fk_wms_packing_pick_tenant
            FOREIGN KEY (tenant_id, pick_task_id) REFERENCES wms.pick_tasks (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_cycle_bin_tenant') THEN
        ALTER TABLE wms.cycle_counts
            ADD CONSTRAINT fk_wms_cycle_bin_tenant
            FOREIGN KEY (tenant_id, bin_id) REFERENCES wms.bins (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Distribution
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_distribution_vehicles_tenant_id') THEN
        ALTER TABLE distribution.vehicles ADD CONSTRAINT uq_distribution_vehicles_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_distribution_routes_tenant_id') THEN
        ALTER TABLE distribution.routes ADD CONSTRAINT uq_distribution_routes_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_distribution_manifests_tenant_id') THEN
        ALTER TABLE distribution.dispatch_manifests ADD CONSTRAINT uq_distribution_manifests_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_distribution_manifest_vehicle_tenant') THEN
        ALTER TABLE distribution.dispatch_manifests
            ADD CONSTRAINT fk_distribution_manifest_vehicle_tenant
            FOREIGN KEY (tenant_id, vehicle_id) REFERENCES distribution.vehicles (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_distribution_manifest_route_tenant') THEN
        ALTER TABLE distribution.dispatch_manifests
            ADD CONSTRAINT fk_distribution_manifest_route_tenant
            FOREIGN KEY (tenant_id, route_id) REFERENCES distribution.routes (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_distribution_pod_manifest_tenant') THEN
        ALTER TABLE distribution.proof_of_deliveries
            ADD CONSTRAINT fk_distribution_pod_manifest_tenant
            FOREIGN KEY (tenant_id, manifest_id) REFERENCES distribution.dispatch_manifests (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- SFA Sync
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_sfa_inbox_events_tenant_id') THEN
        ALTER TABLE sfa.inbox_events ADD CONSTRAINT uq_sfa_inbox_events_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sfa_conflict_inbox_tenant') THEN
        ALTER TABLE sfa.conflict_tickets
            ADD CONSTRAINT fk_sfa_conflict_inbox_tenant
            FOREIGN KEY (tenant_id, inbox_event_id) REFERENCES sfa.inbox_events (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Integrations & BI
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_integrations_webhook_subs_tenant_id') THEN
        ALTER TABLE integrations_bi.webhook_subscriptions ADD CONSTRAINT uq_integrations_webhook_subs_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_integrations_deliveries_sub_tenant') THEN
        ALTER TABLE integrations_bi.webhook_deliveries
            ADD CONSTRAINT fk_integrations_deliveries_sub_tenant
            FOREIGN KEY (tenant_id, subscription_id) REFERENCES integrations_bi.webhook_subscriptions (tenant_id, id) ON DELETE RESTRICT;
    END IF;
END $$;

-- -----------------------------------------------------------------------------
-- 3. Missing Tenant-Leading Query & Foreign Key Indexes Across All Schemas
-- -----------------------------------------------------------------------------
CREATE INDEX IF NOT EXISTS ix_iam_users_tenant_lower_username
    ON iam.users (tenant_id, lower(username));
CREATE INDEX IF NOT EXISTS ix_iam_user_roles_tenant_user
    ON iam.user_role_assignments (tenant_id, user_id);
CREATE INDEX IF NOT EXISTS ix_iam_devices_tenant_user
    ON iam.devices (tenant_id, user_id, last_seen_utc DESC);
CREATE INDEX IF NOT EXISTS ix_iam_refresh_tokens_tenant_user
    ON iam.refresh_tokens (tenant_id, user_id) WHERE revoked_at_utc IS NULL;
CREATE INDEX IF NOT EXISTS ix_iam_refresh_tokens_tenant_device
    ON iam.refresh_tokens (tenant_id, device_id) WHERE revoked_at_utc IS NULL;

CREATE INDEX IF NOT EXISTS ix_procurement_po_lines_tenant_po
    ON procurement.purchase_order_lines (tenant_id, purchase_order_id, line_order);
CREATE INDEX IF NOT EXISTS ix_procurement_sinv_tenant_po_no
    ON procurement.supplier_invoices (tenant_id, purchase_order_id, upper(supplier_invoice_no));
CREATE INDEX IF NOT EXISTS ix_procurement_grn_tenant_po
    ON procurement.goods_receipts (tenant_id, purchase_order_id);

CREATE INDEX IF NOT EXISTS ix_sales_so_tenant_customer_status
    ON sales.sales_orders (tenant_id, customer_id, status);
CREATE INDEX IF NOT EXISTS ix_sales_so_lines_tenant_so
    ON sales.sales_order_lines (tenant_id, sales_order_id, line_order);
CREATE INDEX IF NOT EXISTS ix_sales_do_tenant_so
    ON sales.delivery_orders (tenant_id, sales_order_id);

CREATE INDEX IF NOT EXISTS ix_finance_accounts_tenant_le
    ON finance.accounts (tenant_id, legal_entity_id, code);
CREATE INDEX IF NOT EXISTS ix_finance_periods_tenant_le_dates
    ON finance.fiscal_periods (tenant_id, legal_entity_id, start_date_utc, end_date_utc);
CREATE INDEX IF NOT EXISTS ix_finance_journals_tenant_le_posting
    ON finance.journal_entries (tenant_id, legal_entity_id, posting_date_utc);
CREATE INDEX IF NOT EXISTS ix_finance_journals_tenant_reverses
    ON finance.journal_entries (tenant_id, reverses_journal_id) WHERE reverses_journal_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_finance_jlines_tenant_journal
    ON finance.journal_lines (tenant_id, journal_entry_id, line_order);
CREATE INDEX IF NOT EXISTS ix_finance_subdoc_tenant_le_kind
    ON finance.subledger_documents (tenant_id, legal_entity_id, doc_kind, control_account_id);
CREATE INDEX IF NOT EXISTS ix_finance_subdoc_tenant_party_kind
    ON finance.subledger_documents (tenant_id, doc_kind, party_id);

CREATE INDEX IF NOT EXISTS ix_wms_bins_tenant_wh
    ON wms.bins (tenant_id, warehouse_id, zone_code, bin_code);
CREATE INDEX IF NOT EXISTS ix_wms_binstocks_tenant_wh_prod
    ON wms.bin_stocks (tenant_id, warehouse_id, product_id);
CREATE INDEX IF NOT EXISTS ix_wms_putaway_tenant_wh
    ON wms.putaway_tasks (tenant_id, warehouse_id, status);
CREATE INDEX IF NOT EXISTS ix_wms_picks_tenant_wh
    ON wms.pick_tasks (tenant_id, warehouse_id, status);

CREATE INDEX IF NOT EXISTS ix_distribution_manifests_tenant_vehicle_status
    ON distribution.dispatch_manifests (tenant_id, vehicle_id, status);
CREATE INDEX IF NOT EXISTS ix_distribution_pods_tenant_manifest
    ON distribution.proof_of_deliveries (tenant_id, manifest_id);

CREATE INDEX IF NOT EXISTS ix_sfa_inbox_tenant_device
    ON sfa.inbox_events (tenant_id, device_id, local_sequence);
CREATE INDEX IF NOT EXISTS ix_sfa_conflicts_tenant_resolved
    ON sfa.conflict_tickets (tenant_id, is_resolved, created_at_utc DESC);

CREATE INDEX IF NOT EXISTS ix_integrations_deliveries_tenant_status_retry
    ON integrations_bi.webhook_deliveries (tenant_id, status, next_retry_at_utc);
CREATE INDEX IF NOT EXISTS ix_integrations_bi_lineage_tenant_generated
    ON integrations_bi.bi_report_executions (tenant_id, generated_at_utc DESC);

-- -----------------------------------------------------------------------------
-- 4. Least-Privilege Append-Only Grants for Runtime Role nerp_app (if present)
-- -----------------------------------------------------------------------------
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
        REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines FROM nerp_app;
    END IF;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Hr/Persistence/Migrations/001_hr_core_wfm_attendance_leave_rls.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Wave HR-1 (Pillars 1-5): Core HRIS, Multi-Territory,
-- Workforce Management, Time & Attendance, Absence & Leave Management
-- Schema: hr (14 Direct Relational Tables, Composite Tenant FKs, FORCE RLS)
-- =============================================================================

CREATE SCHEMA IF NOT EXISTS hr;

-- 1. hr.territories (Pillar 2: Multi-Territory Workforce Management)
CREATE TABLE IF NOT EXISTS hr.territories (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    country_code VARCHAR(8) NOT NULL,
    region_name VARCHAR(128) NOT NULL,
    currency_code VARCHAR(8) NOT NULL,
    time_zone_id VARCHAR(64) NOT NULL,
    minimum_wage_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (minimum_wage_monthly >= 0),
    standard_weekly_hours NUMERIC(18,4) NOT NULL DEFAULT 40 CHECK (standard_weekly_hours > 0),
    overtime_divisor NUMERIC(18,4) NOT NULL DEFAULT 173 CHECK (overtime_divisor > 0),
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_territories_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_territories_tenant_code UNIQUE (tenant_id, code)
);

-- 2. hr.territory_holidays
CREATE TABLE IF NOT EXISTS hr.territory_holidays (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    holiday_date DATE NOT NULL,
    name VARCHAR(160) NOT NULL,
    is_national BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_territory_holidays_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_territory_holidays_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_territory_holidays_tenant_territory_date
    ON hr.territory_holidays (tenant_id, territory_id, holiday_date);

-- 3. hr.departments (Pillar 1: HR Database / Core HRIS)
CREATE TABLE IF NOT EXISTS hr.departments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NULL,
    parent_department_id UUID NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    cost_center_code VARCHAR(32) NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_departments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_departments_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_departments_parent
        FOREIGN KEY (tenant_id, parent_department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.job_positions
CREATE TABLE IF NOT EXISTS hr.job_positions (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    department_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    title VARCHAR(160) NOT NULL,
    grade_level VARCHAR(32) NOT NULL,
    min_salary_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (min_salary_monthly >= 0),
    max_salary_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (max_salary_monthly >= min_salary_monthly),
    is_critical_role BOOLEAN NOT NULL DEFAULT FALSE,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_job_positions_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_job_positions_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_job_positions_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT
);

-- 5. hr.work_shifts (Pillar 3 & 4)
CREATE TABLE IF NOT EXISTS hr.work_shifts (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(128) NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NOT NULL,
    break_minutes INTEGER NOT NULL DEFAULT 60 CHECK (break_minutes >= 0),
    grace_late_minutes INTEGER NOT NULL DEFAULT 10 CHECK (grace_late_minutes >= 0),
    is_overnight BOOLEAN NOT NULL DEFAULT FALSE,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_work_shifts_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_work_shifts_tenant_code UNIQUE (tenant_id, code)
);

-- 6. hr.employees
CREATE TABLE IF NOT EXISTS hr.employees (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NULL,
    branch_id UUID NULL,
    territory_id UUID NOT NULL,
    department_id UUID NOT NULL,
    position_id UUID NOT NULL,
    manager_employee_id UUID NULL,
    default_shift_id UUID NULL,
    linked_user_id UUID NULL,
    employee_code VARCHAR(32) NOT NULL,
    full_name VARCHAR(200) NOT NULL,
    work_email VARCHAR(200) NOT NULL,
    phone_number VARCHAR(40) NULL,
    date_of_birth DATE NOT NULL,
    hire_date DATE NOT NULL,
    termination_date DATE NULL,
    employment_type VARCHAR(32) NOT NULL,
    status VARCHAR(32) NOT NULL,
    ptkp_status VARCHAR(16) NOT NULL,
    base_salary_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (base_salary_monthly >= 0),
    currency_code VARCHAR(8) NOT NULL,
    nik VARCHAR(64) NULL,
    npwp VARCHAR(64) NULL,
    bpjs_kesehatan_no VARCHAR(64) NULL,
    bpjs_ketenagakerjaan_no VARCHAR(64) NULL,
    bank_name VARCHAR(100) NULL,
    bank_account_no VARCHAR(64) NULL,
    version BIGINT NOT NULL DEFAULT 1,
    created_at_utc TIMESTAMPTZ NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    CONSTRAINT uq_hr_employees_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_employees_tenant_code UNIQUE (tenant_id, employee_code),
    CONSTRAINT fk_hr_employees_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_manager
        FOREIGN KEY (tenant_id, manager_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_shift
        FOREIGN KEY (tenant_id, default_shift_id) REFERENCES hr.work_shifts(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_employees_tenant_dept_status
    ON hr.employees (tenant_id, department_id, status);

-- 7. hr.employee_assignments
CREATE TABLE IF NOT EXISTS hr.employee_assignments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    effective_date DATE NOT NULL,
    territory_id UUID NOT NULL,
    department_id UUID NOT NULL,
    position_id UUID NOT NULL,
    branch_id UUID NULL,
    new_base_salary_monthly NUMERIC(18,4) NOT NULL CHECK (new_base_salary_monthly >= 0),
    change_type VARCHAR(32) NOT NULL,
    reason TEXT NOT NULL,
    recorded_by VARCHAR(128) NOT NULL,
    recorded_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_employee_assignments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_employee_assignments_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employee_assignments_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employee_assignments_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employee_assignments_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT
);

-- 8. hr.headcount_budgets (Pillar 3: Workforce Management)
CREATE TABLE IF NOT EXISTS hr.headcount_budgets (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NULL,
    department_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    fiscal_year INTEGER NOT NULL,
    approved_headcount INTEGER NOT NULL CHECK (approved_headcount > 0),
    annual_budget_amount NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (annual_budget_amount >= 0),
    currency_code VARCHAR(8) NOT NULL,
    notes TEXT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    CONSTRAINT uq_hr_headcount_budgets_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_headcount_budgets_scope UNIQUE (tenant_id, department_id, territory_id, fiscal_year),
    CONSTRAINT fk_hr_headcount_budgets_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_headcount_budgets_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);

-- 9. hr.shift_rosters
CREATE TABLE IF NOT EXISTS hr.shift_rosters (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    shift_id UUID NOT NULL,
    roster_date DATE NOT NULL,
    swapped_with_employee_id UUID NULL,
    swap_reason TEXT NULL,
    assigned_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_shift_rosters_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_shift_rosters_emp_date UNIQUE (tenant_id, employee_id, roster_date),
    CONSTRAINT fk_hr_shift_rosters_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_shift_rosters_shift
        FOREIGN KEY (tenant_id, shift_id) REFERENCES hr.work_shifts(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_shift_rosters_swapped_emp
        FOREIGN KEY (tenant_id, swapped_with_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 10. hr.attendance_records (Pillar 4: Time & Attendance)
CREATE TABLE IF NOT EXISTS hr.attendance_records (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    shift_id UUID NULL,
    work_date DATE NOT NULL,
    check_in_at_utc TIMESTAMPTZ NULL,
    check_out_at_utc TIMESTAMPTZ NULL,
    late_minutes NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (late_minutes >= 0),
    worked_hours NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (worked_hours >= 0),
    overtime_hours NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (overtime_hours >= 0),
    status VARCHAR(32) NOT NULL,
    notes TEXT NULL,
    recorded_by VARCHAR(128) NOT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_attendance_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_attendance_emp_date UNIQUE (tenant_id, employee_id, work_date),
    CONSTRAINT fk_hr_attendance_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_attendance_shift
        FOREIGN KEY (tenant_id, shift_id) REFERENCES hr.work_shifts(tenant_id, id) ON DELETE RESTRICT
);

-- 11. hr.overtime_requests
CREATE TABLE IF NOT EXISTS hr.overtime_requests (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    work_date DATE NOT NULL,
    requested_hours NUMERIC(18,4) NOT NULL CHECK (requested_hours > 0),
    reason TEXT NOT NULL,
    status VARCHAR(32) NOT NULL,
    requested_by VARCHAR(128) NOT NULL,
    requested_at_utc TIMESTAMPTZ NOT NULL,
    decided_by VARCHAR(128) NULL,
    decided_at_utc TIMESTAMPTZ NULL,
    decision_notes TEXT NULL,
    CONSTRAINT uq_hr_overtime_requests_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_overtime_requests_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 12. hr.leave_types (Pillar 5: Absence & Leave Management)
CREATE TABLE IF NOT EXISTS hr.leave_types (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(128) NOT NULL,
    is_paid BOOLEAN NOT NULL DEFAULT TRUE,
    default_annual_days NUMERIC(18,4) NOT NULL DEFAULT 12 CHECK (default_annual_days >= 0),
    max_carry_over_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (max_carry_over_days >= 0),
    requires_attachment BOOLEAN NOT NULL DEFAULT FALSE,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_leave_types_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_leave_types_tenant_code UNIQUE (tenant_id, code)
);

-- 13. hr.leave_balances
CREATE TABLE IF NOT EXISTS hr.leave_balances (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    leave_type_id UUID NOT NULL,
    year INTEGER NOT NULL,
    entitled_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (entitled_days >= 0),
    carried_over_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (carried_over_days >= 0),
    taken_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (taken_days >= 0),
    pending_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (pending_days >= 0),
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_leave_balances_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_leave_balances_emp_type_year UNIQUE (tenant_id, employee_id, leave_type_id, year),
    CONSTRAINT fk_hr_leave_balances_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_leave_balances_leave_type
        FOREIGN KEY (tenant_id, leave_type_id) REFERENCES hr.leave_types(tenant_id, id) ON DELETE RESTRICT
);

-- 14. hr.leave_requests
CREATE TABLE IF NOT EXISTS hr.leave_requests (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    leave_type_id UUID NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    requested_days NUMERIC(18,4) NOT NULL CHECK (requested_days > 0),
    reason TEXT NOT NULL,
    status VARCHAR(32) NOT NULL,
    requested_by VARCHAR(128) NOT NULL,
    requested_at_utc TIMESTAMPTZ NOT NULL,
    decided_by VARCHAR(128) NULL,
    decided_at_utc TIMESTAMPTZ NULL,
    decision_notes TEXT NULL,
    CONSTRAINT ck_hr_leave_requests_dates CHECK (end_date >= start_date),
    CONSTRAINT uq_hr_leave_requests_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_leave_requests_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_leave_requests_leave_type
        FOREIGN KEY (tenant_id, leave_type_id) REFERENCES hr.leave_types(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_leave_requests_tenant_emp_dates
    ON hr.leave_requests (tenant_id, employee_id, start_date, end_date);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'territories',
        'territory_holidays',
        'departments',
        'job_positions',
        'work_shifts',
        'employees',
        'employee_assignments',
        'headcount_budgets',
        'shift_rosters',
        'attendance_records',
        'overtime_requests',
        'leave_types',
        'leave_balances',
        'leave_requests'
    ]
    LOOP
        EXECUTE format('ALTER TABLE hr.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE hr.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS p_tenant_isolation ON hr.%I;', tbl);
        EXECUTE format(
            'CREATE POLICY p_tenant_isolation ON hr.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl
        );
    END LOOP;
END $$;

-- Idempotent least-privilege grant when nerp_app role already exists
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
    END IF;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Hr/Persistence/Migrations/002_hr_payroll_benefits_rls.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Wave HR-2 (Pillars 6-7): Benefits Administration &
-- Multi-Territory Payroll (BPJS Kesehatan/TK, PPh 21 TER A/B/C, Auto-GL)
-- Schema: hr (6 Direct Relational Tables, Composite FKs, FORCE RLS, Append-Only payroll_items)
-- =============================================================================

-- 1. hr.benefit_plans (Pillar 6: Benefits Administration)
CREATE TABLE IF NOT EXISTS hr.benefit_plans (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    plan_type VARCHAR(32) NOT NULL,
    employer_monthly_contribution NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (employer_monthly_contribution >= 0),
    employee_monthly_contribution NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (employee_monthly_contribution >= 0),
    is_taxable BOOLEAN NOT NULL DEFAULT TRUE,
    currency_code VARCHAR(8) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_benefit_plans_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_benefit_plans_tenant_code UNIQUE (tenant_id, code)
);

-- 2. hr.employee_benefit_enrollments
CREATE TABLE IF NOT EXISTS hr.employee_benefit_enrollments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    benefit_plan_id UUID NOT NULL,
    effective_from DATE NOT NULL,
    effective_to DATE NULL,
    dependent_count INTEGER NOT NULL DEFAULT 0 CHECK (dependent_count >= 0),
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    CONSTRAINT uq_hr_emp_benefit_enrollments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_emp_benefit_enrollments_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_emp_benefit_enrollments_plan
        FOREIGN KEY (tenant_id, benefit_plan_id) REFERENCES hr.benefit_plans(tenant_id, id) ON DELETE RESTRICT
);

-- 3. hr.payroll_policies (Pillar 7: Multi-Territory Payroll)
CREATE TABLE IF NOT EXISTS hr.payroll_policies (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    bpjs_kes_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.04,
    bpjs_kes_employee_rate NUMERIC(18,4) NOT NULL DEFAULT 0.01,
    bpjs_kes_salary_cap NUMERIC(18,4) NOT NULL DEFAULT 12000000,
    bpjs_jht_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.037,
    bpjs_jht_employee_rate NUMERIC(18,4) NOT NULL DEFAULT 0.02,
    bpjs_jp_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.02,
    bpjs_jp_employee_rate NUMERIC(18,4) NOT NULL DEFAULT 0.01,
    bpjs_jp_salary_cap NUMERIC(18,4) NOT NULL DEFAULT 10547400,
    bpjs_jkk_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.0024,
    bpjs_jkm_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.0030,
    overtime_first_hour_multiplier NUMERIC(18,4) NOT NULL DEFAULT 1.5,
    overtime_subsequent_multiplier NUMERIC(18,4) NOT NULL DEFAULT 2.0,
    enable_pph21_ter BOOLEAN NOT NULL DEFAULT TRUE,
    salary_expense_account_code VARCHAR(32) NOT NULL,
    bpjs_company_expense_account_code VARCHAR(32) NOT NULL,
    pph21_payable_account_code VARCHAR(32) NOT NULL,
    bpjs_payable_account_code VARCHAR(32) NOT NULL,
    net_salary_payable_account_code VARCHAR(32) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_payroll_policies_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_payroll_policies_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_payroll_policies_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.pph21_ter_brackets (Optional Tenant Override Brackets for PP 58/2023 TER A/B/C)
CREATE TABLE IF NOT EXISTS hr.pph21_ter_brackets (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    ter_category VARCHAR(8) NOT NULL,
    min_gross_monthly NUMERIC(18,4) NOT NULL CHECK (min_gross_monthly >= 0),
    max_gross_monthly NUMERIC(18,4) NULL,
    tax_rate_percent NUMERIC(18,4) NOT NULL CHECK (tax_rate_percent >= 0 AND tax_rate_percent <= 100),
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_pph21_ter_brackets_tenant_id UNIQUE (tenant_id, id)
);

-- 5. hr.payroll_runs
CREATE TABLE IF NOT EXISTS hr.payroll_runs (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    policy_id UUID NOT NULL,
    period_code VARCHAR(16) NOT NULL,
    period_start DATE NOT NULL,
    period_end DATE NOT NULL,
    currency_code VARCHAR(8) NOT NULL,
    status VARCHAR(32) NOT NULL,
    employee_count INTEGER NOT NULL DEFAULT 0,
    total_gross_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_overtime_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_benefit_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_benefit_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bpjs_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bpjs_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_pph21_tax NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_net_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    finance_journal_entry_id UUID NULL,
    calculated_by VARCHAR(128) NOT NULL,
    calculated_at_utc TIMESTAMPTZ NOT NULL,
    approved_by VARCHAR(128) NULL,
    approved_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT ck_hr_payroll_runs_dates CHECK (period_end >= period_start),
    CONSTRAINT uq_hr_payroll_runs_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_payroll_runs_scope UNIQUE (tenant_id, legal_entity_id, territory_id, period_code),
    CONSTRAINT fk_hr_payroll_runs_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_payroll_runs_policy
        FOREIGN KEY (tenant_id, policy_id) REFERENCES hr.payroll_policies(tenant_id, id) ON DELETE RESTRICT
);

-- 6. hr.payroll_items (Immutable / Append-Only — REVOKE UPDATE, DELETE FROM nerp_app)
CREATE TABLE IF NOT EXISTS hr.payroll_items (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    payroll_run_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    employee_code VARCHAR(32) NOT NULL,
    employee_name VARCHAR(200) NOT NULL,
    ptkp_status VARCHAR(16) NOT NULL,
    base_salary NUMERIC(18,4) NOT NULL DEFAULT 0,
    overtime_hours NUMERIC(18,4) NOT NULL DEFAULT 0,
    overtime_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    unpaid_leave_days NUMERIC(18,4) NOT NULL DEFAULT 0,
    unpaid_leave_deduction NUMERIC(18,4) NOT NULL DEFAULT 0,
    taxable_benefits NUMERIC(18,4) NOT NULL DEFAULT 0,
    non_taxable_benefits NUMERIC(18,4) NOT NULL DEFAULT 0,
    gross_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_kes_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_kes_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_tk_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_tk_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    benefit_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    benefit_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    pph21_ter_category VARCHAR(8) NOT NULL,
    pph21_ter_rate_percent NUMERIC(18,4) NOT NULL DEFAULT 0,
    pph21_tax NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_deductions NUMERIC(18,4) NOT NULL DEFAULT 0,
    net_take_home_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_payroll_items_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_payroll_items_run_emp UNIQUE (tenant_id, payroll_run_id, employee_id),
    CONSTRAINT fk_hr_payroll_items_run
        FOREIGN KEY (tenant_id, payroll_run_id) REFERENCES hr.payroll_runs(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_payroll_items_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_payroll_items_tenant_run
    ON hr.payroll_items (tenant_id, payroll_run_id);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'benefit_plans',
        'employee_benefit_enrollments',
        'payroll_policies',
        'pph21_ter_brackets',
        'payroll_runs',
        'payroll_items'
    ]
    LOOP
        EXECUTE format('ALTER TABLE hr.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE hr.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS p_tenant_isolation ON hr.%I;', tbl);
        EXECUTE format(
            'CREATE POLICY p_tenant_isolation ON hr.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl
        );
    END LOOP;
END $$;

-- Idempotent least-privilege grants + immutable payroll_items enforcement
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
        REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app;
    END IF;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Hr/Persistence/Migrations/003_hr_recruitment_lifecycle_perf_lms_rls.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Wave HR-3 (Pillars 8-11): Recruitment (ATS),
-- Onboarding & Offboarding (PP 35/2021), Performance Management & LMS
-- Schema: hr (10 Direct Relational Tables, Composite FKs, FORCE RLS)
-- =============================================================================

-- 1. hr.job_requisitions (Pillar 8: Recruitment / ATS)
CREATE TABLE IF NOT EXISTS hr.job_requisitions (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    department_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    position_id UUID NOT NULL,
    fiscal_year INTEGER NOT NULL,
    code VARCHAR(32) NOT NULL,
    title VARCHAR(160) NOT NULL,
    openings_count INTEGER NOT NULL CHECK (openings_count > 0),
    hired_count INTEGER NOT NULL DEFAULT 0 CHECK (hired_count >= 0),
    status VARCHAR(32) NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_job_requisitions_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_job_requisitions_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_job_requisitions_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_job_requisitions_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_job_requisitions_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT
);

-- 2. hr.candidates
CREATE TABLE IF NOT EXISTS hr.candidates (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    full_name VARCHAR(200) NOT NULL,
    email VARCHAR(200) NOT NULL,
    phone_number VARCHAR(40) NULL,
    source_channel VARCHAR(64) NOT NULL,
    resume_summary TEXT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_candidates_tenant_id UNIQUE (tenant_id, id)
);

-- 3. hr.job_applications
CREATE TABLE IF NOT EXISTS hr.job_applications (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    requisition_id UUID NOT NULL,
    candidate_id UUID NOT NULL,
    stage VARCHAR(32) NOT NULL,
    interview_score NUMERIC(18,4) NULL,
    offered_salary_monthly NUMERIC(18,4) NULL,
    hired_employee_id UUID NULL,
    notes TEXT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_job_applications_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_job_applications_req_cand UNIQUE (tenant_id, requisition_id, candidate_id),
    CONSTRAINT fk_hr_job_applications_req
        FOREIGN KEY (tenant_id, requisition_id) REFERENCES hr.job_requisitions(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_job_applications_cand
        FOREIGN KEY (tenant_id, candidate_id) REFERENCES hr.candidates(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.lifecycle_templates (Pillar 9: Onboarding & Offboarding)
CREATE TABLE IF NOT EXISTS hr.lifecycle_templates (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    case_type VARCHAR(32) NOT NULL,
    default_tasks_json JSONB NOT NULL DEFAULT '[]'::jsonb,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_lifecycle_templates_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_lifecycle_templates_tenant_code UNIQUE (tenant_id, code)
);

-- 5. hr.lifecycle_cases
CREATE TABLE IF NOT EXISTS hr.lifecycle_cases (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    case_type VARCHAR(32) NOT NULL,
    status VARCHAR(32) NOT NULL,
    target_date DATE NOT NULL,
    years_of_service NUMERIC(18,4) NOT NULL DEFAULT 0,
    severance_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    service_pay_upmk_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_severance_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    iam_access_revoked BOOLEAN NOT NULL DEFAULT FALSE,
    reason TEXT NULL,
    created_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    completed_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT uq_hr_lifecycle_cases_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_lifecycle_cases_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 6. hr.lifecycle_tasks
CREATE TABLE IF NOT EXISTS hr.lifecycle_tasks (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    case_id UUID NOT NULL,
    title VARCHAR(200) NOT NULL,
    owner_role VARCHAR(64) NOT NULL,
    is_completed BOOLEAN NOT NULL DEFAULT FALSE,
    completed_by VARCHAR(128) NULL,
    completed_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT uq_hr_lifecycle_tasks_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_lifecycle_tasks_case
        FOREIGN KEY (tenant_id, case_id) REFERENCES hr.lifecycle_cases(tenant_id, id) ON DELETE RESTRICT
);

-- 7. hr.performance_cycles (Pillar 10: Performance Management)
CREATE TABLE IF NOT EXISTS hr.performance_cycles (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    status VARCHAR(32) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT ck_hr_perf_cycles_dates CHECK (end_date >= start_date),
    CONSTRAINT uq_hr_performance_cycles_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_performance_cycles_tenant_code UNIQUE (tenant_id, code)
);

-- 8. hr.performance_reviews
CREATE TABLE IF NOT EXISTS hr.performance_reviews (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    cycle_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    reviewer_username VARCHAR(128) NOT NULL,
    goals_json JSONB NOT NULL DEFAULT '[]'::jsonb,
    total_weight_percent NUMERIC(18,4) NOT NULL DEFAULT 100,
    self_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    manager_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    calibrated_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    final_rating INTEGER NOT NULL DEFAULT 3,
    status VARCHAR(32) NOT NULL,
    comments TEXT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_performance_reviews_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_performance_reviews_cycle_emp UNIQUE (tenant_id, cycle_id, employee_id),
    CONSTRAINT fk_hr_performance_reviews_cycle
        FOREIGN KEY (tenant_id, cycle_id) REFERENCES hr.performance_cycles(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_performance_reviews_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 9. hr.training_courses (Pillar 11: Learning & Development / LMS)
CREATE TABLE IF NOT EXISTS hr.training_courses (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    title VARCHAR(200) NOT NULL,
    category VARCHAR(64) NOT NULL,
    is_mandatory BOOLEAN NOT NULL DEFAULT FALSE,
    duration_hours NUMERIC(18,4) NOT NULL DEFAULT 1 CHECK (duration_hours > 0),
    passing_score NUMERIC(18,4) NOT NULL DEFAULT 70 CHECK (passing_score >= 0 AND passing_score <= 100),
    certificate_validity_months INTEGER NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_training_courses_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_training_courses_tenant_code UNIQUE (tenant_id, code)
);

-- 10. hr.training_enrollments
CREATE TABLE IF NOT EXISTS hr.training_enrollments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    course_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    status VARCHAR(32) NOT NULL,
    assessment_score NUMERIC(18,4) NULL,
    enrolled_at_utc TIMESTAMPTZ NOT NULL,
    completed_at_utc TIMESTAMPTZ NULL,
    certificate_expires_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT uq_hr_training_enrollments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_training_enrollments_course_emp UNIQUE (tenant_id, course_id, employee_id),
    CONSTRAINT fk_hr_training_enrollments_course
        FOREIGN KEY (tenant_id, course_id) REFERENCES hr.training_courses(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_training_enrollments_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'job_requisitions',
        'candidates',
        'job_applications',
        'lifecycle_templates',
        'lifecycle_cases',
        'lifecycle_tasks',
        'performance_cycles',
        'performance_reviews',
        'training_courses',
        'training_enrollments'
    ]
    LOOP
        EXECUTE format('ALTER TABLE hr.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE hr.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS p_tenant_isolation ON hr.%I;', tbl);
        EXECUTE format(
            'CREATE POLICY p_tenant_isolation ON hr.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl
        );
    END LOOP;
END $$;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
        REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app;
    END IF;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Hr/Persistence/Migrations/004_hr_talent_succession_wellness_analytics_rls.sql
-- -----------------------------------------------------------------------------
-- =============================================================================
-- NERP Enterprise V3 — Wave HR-4 (Pillars 12-15): Talent Management (9-Box),
-- Succession Planning, Employee Wellness (Strictly Anonymous Pulse) & HR Analytics
-- Schema: hr (8 Direct Relational Tables, Composite FKs, FORCE RLS)
-- =============================================================================

-- 1. hr.employee_skills (Pillar 12: Talent Management)
CREATE TABLE IF NOT EXISTS hr.employee_skills (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    skill_name VARCHAR(128) NOT NULL,
    proficiency_level INTEGER NOT NULL CHECK (proficiency_level BETWEEN 1 AND 5),
    verified_by VARCHAR(128) NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_employee_skills_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_employee_skills_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 2. hr.talent_profiles (9-Box Grid, HiPo, Flight Risk, IDP)
CREATE TABLE IF NOT EXISTS hr.talent_profiles (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    performance_tier VARCHAR(16) NOT NULL,
    potential_tier VARCHAR(16) NOT NULL,
    nine_box_label VARCHAR(64) NOT NULL,
    is_hipo BOOLEAN NOT NULL DEFAULT FALSE,
    flight_risk VARCHAR(16) NOT NULL,
    idp_summary TEXT NULL,
    assessed_by VARCHAR(128) NOT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_talent_profiles_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_talent_profiles_emp UNIQUE (tenant_id, employee_id),
    CONSTRAINT fk_hr_talent_profiles_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 3. hr.key_position_plans (Pillar 13: Succession Planning)
CREATE TABLE IF NOT EXISTS hr.key_position_plans (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    position_id UUID NOT NULL,
    criticality VARCHAR(16) NOT NULL,
    incumbent_employee_id UUID NULL,
    bench_strength_status VARCHAR(32) NOT NULL,
    review_date DATE NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_key_position_plans_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_key_position_plans_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_key_position_plans_incumbent
        FOREIGN KEY (tenant_id, incumbent_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.succession_candidates
CREATE TABLE IF NOT EXISTS hr.succession_candidates (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    key_position_plan_id UUID NOT NULL,
    candidate_employee_id UUID NOT NULL,
    readiness VARCHAR(32) NOT NULL,
    is_emergency_backup BOOLEAN NOT NULL DEFAULT FALSE,
    development_notes TEXT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_succession_candidates_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_succession_candidates_plan_emp UNIQUE (tenant_id, key_position_plan_id, candidate_employee_id),
    CONSTRAINT fk_hr_succession_candidates_plan
        FOREIGN KEY (tenant_id, key_position_plan_id) REFERENCES hr.key_position_plans(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_succession_candidates_emp
        FOREIGN KEY (tenant_id, candidate_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 5. hr.wellness_programs (Pillar 14: Employee Wellness)
CREATE TABLE IF NOT EXISTS hr.wellness_programs (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    category VARCHAR(64) NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    budget_amount NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (budget_amount >= 0),
    currency_code VARCHAR(8) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT ck_hr_wellness_programs_dates CHECK (end_date >= start_date),
    CONSTRAINT uq_hr_wellness_programs_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_wellness_programs_tenant_code UNIQUE (tenant_id, code)
);

-- 6. hr.wellness_checkups (MCU Fit-to-Work)
CREATE TABLE IF NOT EXISTS hr.wellness_checkups (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    checkup_date DATE NOT NULL,
    fit_to_work_status VARCHAR(32) NOT NULL,
    provider_name VARCHAR(160) NOT NULL,
    medical_diagnosis_note TEXT NULL,
    recorded_by VARCHAR(128) NOT NULL,
    recorded_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_wellness_checkups_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_wellness_checkups_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 7. hr.wellness_pulse_responses (STRICTLY ANONYMOUS — intentionally omits employee_id / user_id)
CREATE TABLE IF NOT EXISTS hr.wellness_pulse_responses (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    survey_period VARCHAR(16) NOT NULL,
    department_code VARCHAR(32) NOT NULL,
    territory_code VARCHAR(32) NOT NULL,
    wellbeing_score INTEGER NOT NULL CHECK (wellbeing_score BETWEEN 1 AND 5),
    workload_score INTEGER NOT NULL CHECK (workload_score BETWEEN 1 AND 5),
    anonymous_comment TEXT NULL,
    submitted_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_wellness_pulse_tenant_id UNIQUE (tenant_id, id)
);

-- 8. hr.hr_analytics_snapshots (Pillar 15: Governed HR Analytics + SHA-256 Lineage)
CREATE TABLE IF NOT EXISTS hr.hr_analytics_snapshots (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    period_code VARCHAR(16) NOT NULL,
    territory_id UUID NULL,
    active_headcount INTEGER NOT NULL DEFAULT 0,
    new_hires_count INTEGER NOT NULL DEFAULT 0,
    terminations_count INTEGER NOT NULL DEFAULT 0,
    turnover_rate_percent NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_payroll_gross NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_pph21_tax NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bpjs_contribution NUMERIC(18,4) NOT NULL DEFAULT 0,
    avg_wellbeing_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    overtime_fatigue_count INTEGER NOT NULL DEFAULT 0,
    content_sha256 VARCHAR(64) NOT NULL,
    generated_by VARCHAR(128) NOT NULL,
    generated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_analytics_snapshots_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_analytics_snapshots_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'employee_skills',
        'talent_profiles',
        'key_position_plans',
        'succession_candidates',
        'wellness_programs',
        'wellness_checkups',
        'wellness_pulse_responses',
        'hr_analytics_snapshots'
    ]
    LOOP
        EXECUTE format('ALTER TABLE hr.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE hr.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS p_tenant_isolation ON hr.%I;', tbl);
        EXECUTE format(
            'CREATE POLICY p_tenant_isolation ON hr.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl
        );
    END LOOP;
END $$;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
        REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app;
    END IF;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Finance/Persistence/Migrations/002_finance_fx_aging_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave FIN-1: Multi-Currency Exchange Rates, FX Revaluation (PSAK 10) & AR/AP Due Date
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, NUMERIC(18,8)/(18,4) & Universal FORCE RLS

ALTER TABLE finance.subledger_documents ADD COLUMN IF NOT EXISTS due_date DATE;

-- Ensure composite tenant-scoped UNIQUE(tenant_id, id) on parent finance tables for composite FKs
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['accounts', 'cost_centers', 'fiscal_periods', 'journal_entries', 'journal_lines', 'cash_bank_accounts']
    LOOP
        BEGIN
            EXECUTE format('ALTER TABLE finance.%I ADD CONSTRAINT uq_fin_%I_tid_id UNIQUE (tenant_id, id);', tbl, tbl);
        EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
        END;
    END LOOP;
END $$;

CREATE TABLE IF NOT EXISTS finance.exchange_rates (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    from_currency   CHAR(3) NOT NULL,
    to_currency     CHAR(3) NOT NULL,
    rate_type       VARCHAR(16) NOT NULL,
    effective_date  DATE NOT NULL,
    rate            NUMERIC(18,8) NOT NULL CHECK (rate > 0),
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_fx_rate UNIQUE (tenant_id, from_currency, to_currency, rate_type, effective_date),
    CONSTRAINT ck_fin_fx_diff_currency CHECK (from_currency <> to_currency)
);

CREATE TABLE IF NOT EXISTS finance.fx_revaluation_runs (
    id                          UUID PRIMARY KEY,
    tenant_id                   UUID NOT NULL,
    legal_entity_id             UUID NOT NULL,
    fiscal_period_id            UUID NOT NULL,
    target_currency             CHAR(3) NOT NULL,
    closing_rate                NUMERIC(18,8) NOT NULL CHECK (closing_rate > 0),
    total_unrealized_gain_loss  NUMERIC(18,4) NOT NULL,
    journal_entry_id            UUID,
    executed_by                 VARCHAR(128) NOT NULL,
    executed_at_utc             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_fx_reval_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_fx_reval_period UNIQUE (tenant_id, legal_entity_id, fiscal_period_id, target_currency),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_fin_fx_rates_lookup ON finance.exchange_rates (tenant_id, from_currency, to_currency, rate_type, effective_date DESC);
CREATE INDEX IF NOT EXISTS idx_fin_fx_reval_le ON finance.fx_revaluation_runs (tenant_id, legal_entity_id, fiscal_period_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['exchange_rates', 'fx_revaluation_runs']
    LOOP
        EXECUTE format('ALTER TABLE finance.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE finance.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_finance_%I_tenant ON finance.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_finance_%I_tenant ON finance.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Finance/Persistence/Migrations/003_finance_treasury_recon_petty_cash_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave FIN-2: Treasury — Bank Statements, 1-to-1 Bank Reconciliation, Cash Transfers & Petty Cash SoD
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, NUMERIC(18,4)/(18,8) & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS finance.bank_statements (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    legal_entity_id      UUID NOT NULL,
    cash_bank_account_id UUID NOT NULL,
    statement_no         VARCHAR(64) NOT NULL,
    period_start         DATE NOT NULL,
    period_end           DATE NOT NULL,
    opening_balance      NUMERIC(18,4) NOT NULL,
    closing_balance      NUMERIC(18,4) NOT NULL,
    status               VARCHAR(16) NOT NULL DEFAULT 'Imported',
    imported_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_bank_stmt_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_bank_stmt_no UNIQUE (tenant_id, legal_entity_id, statement_no),
    CONSTRAINT ck_fin_bank_stmt_dates CHECK (period_end >= period_start),
    FOREIGN KEY (tenant_id, cash_bank_account_id) REFERENCES finance.cash_bank_accounts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.bank_statement_lines (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    bank_statement_id       UUID NOT NULL,
    value_date              DATE NOT NULL,
    reference_no            VARCHAR(128) NOT NULL,
    description             TEXT NOT NULL,
    amount                  NUMERIC(18,4) NOT NULL,
    match_status            VARCHAR(16) NOT NULL DEFAULT 'Unmatched',
    matched_journal_line_id UUID,
    FOREIGN KEY (tenant_id, bank_statement_id) REFERENCES finance.bank_statements(tenant_id, id),
    FOREIGN KEY (tenant_id, matched_journal_line_id) REFERENCES finance.journal_lines(tenant_id, id)
);

-- Strict 1-to-1 bank reconciliation guard: 1 GL journal line cannot match 2 bank statement lines
CREATE UNIQUE INDEX IF NOT EXISTS uq_fin_bsl_matched_jl
    ON finance.bank_statement_lines (tenant_id, matched_journal_line_id)
    WHERE matched_journal_line_id IS NOT NULL;

CREATE TABLE IF NOT EXISTS finance.cash_transfers (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    legal_entity_id   UUID NOT NULL,
    transfer_no       VARCHAR(64) NOT NULL,
    from_cash_bank_id UUID NOT NULL,
    to_cash_bank_id   UUID NOT NULL,
    source_amount     NUMERIC(18,4) NOT NULL CHECK (source_amount > 0),
    target_amount     NUMERIC(18,4) NOT NULL CHECK (target_amount > 0),
    fx_rate           NUMERIC(18,8) NOT NULL CHECK (fx_rate > 0),
    journal_entry_id  UUID NOT NULL,
    status            VARCHAR(16) NOT NULL DEFAULT 'Posted',
    idempotency_key   VARCHAR(128) NOT NULL,
    created_by        VARCHAR(128) NOT NULL,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_cash_xfer_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_cash_xfer_no UNIQUE (tenant_id, legal_entity_id, transfer_no),
    CONSTRAINT uq_fin_cash_xfer_idem UNIQUE (tenant_id, idempotency_key),
    CONSTRAINT ck_fin_cash_xfer_diff CHECK (from_cash_bank_id <> to_cash_bank_id),
    FOREIGN KEY (tenant_id, from_cash_bank_id) REFERENCES finance.cash_bank_accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, to_cash_bank_id) REFERENCES finance.cash_bank_accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.petty_cash_vouchers (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    legal_entity_id      UUID NOT NULL,
    cash_bank_account_id UUID NOT NULL,
    expense_account_id   UUID NOT NULL,
    cost_center_id       UUID,
    voucher_no           VARCHAR(64) NOT NULL,
    voucher_date         DATE NOT NULL,
    amount               NUMERIC(18,4) NOT NULL CHECK (amount > 0),
    description          TEXT NOT NULL,
    status               VARCHAR(16) NOT NULL DEFAULT 'Draft',
    journal_entry_id     UUID,
    requested_by         VARCHAR(128) NOT NULL,
    approved_by          VARCHAR(128),
    created_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_petty_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_petty_no UNIQUE (tenant_id, legal_entity_id, voucher_no),
    CONSTRAINT ck_fin_petty_sod CHECK (approved_by IS NULL OR approved_by <> requested_by),
    FOREIGN KEY (tenant_id, cash_bank_account_id) REFERENCES finance.cash_bank_accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, expense_account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, cost_center_id) REFERENCES finance.cost_centers(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_fin_bs_le ON finance.bank_statements (tenant_id, legal_entity_id, cash_bank_account_id);
CREATE INDEX IF NOT EXISTS idx_fin_bsl_stmt ON finance.bank_statement_lines (tenant_id, bank_statement_id);
CREATE INDEX IF NOT EXISTS idx_fin_petty_le ON finance.petty_cash_vouchers (tenant_id, legal_entity_id, status);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['bank_statements', 'bank_statement_lines', 'cash_transfers', 'petty_cash_vouchers']
    LOOP
        EXECUTE format('ALTER TABLE finance.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE finance.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_finance_%I_tenant ON finance.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_finance_%I_tenant ON finance.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Finance/Persistence/Migrations/004_finance_fixed_assets_budget_closing_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave FIN-3: Fixed Assets (PSAK 16), Monthly Depreciation, Budgeting & Period/Year-End Closing
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, NUMERIC(18,4) & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS finance.asset_categories (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    legal_entity_id         UUID NOT NULL,
    code                    VARCHAR(32) NOT NULL,
    name                    VARCHAR(160) NOT NULL,
    depreciation_method     VARCHAR(24) NOT NULL DEFAULT 'StraightLine',
    useful_life_months      INT NOT NULL CHECK (useful_life_months > 0),
    asset_account_id        UUID NOT NULL,
    accum_depr_account_id   UUID NOT NULL,
    depr_expense_account_id UUID NOT NULL,
    CONSTRAINT uq_fin_asset_cat_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_asset_cat_code UNIQUE (tenant_id, legal_entity_id, code),
    FOREIGN KEY (tenant_id, asset_account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, accum_depr_account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, depr_expense_account_id) REFERENCES finance.accounts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.fixed_assets (
    id                       UUID PRIMARY KEY,
    tenant_id                UUID NOT NULL,
    legal_entity_id          UUID NOT NULL,
    category_id              UUID NOT NULL,
    branch_id                UUID,
    cost_center_id           UUID,
    asset_code               VARCHAR(64) NOT NULL,
    name                     VARCHAR(200) NOT NULL,
    acquisition_date         DATE NOT NULL,
    acquisition_cost         NUMERIC(18,4) NOT NULL CHECK (acquisition_cost > 0),
    salvage_value            NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (salvage_value >= 0),
    accumulated_depreciation NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (accumulated_depreciation >= 0),
    status                   VARCHAR(24) NOT NULL DEFAULT 'Active',
    version                  BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_fin_fa_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_fa_code UNIQUE (tenant_id, legal_entity_id, asset_code),
    CONSTRAINT ck_fin_fa_salvage CHECK (salvage_value <= acquisition_cost),
    FOREIGN KEY (tenant_id, category_id) REFERENCES finance.asset_categories(tenant_id, id),
    FOREIGN KEY (tenant_id, cost_center_id) REFERENCES finance.cost_centers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.asset_depreciation_schedules (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    fixed_asset_id       UUID NOT NULL,
    fiscal_period_id     UUID NOT NULL,
    depreciation_amount  NUMERIC(18,4) NOT NULL CHECK (depreciation_amount >= 0),
    ending_book_value    NUMERIC(18,4) NOT NULL CHECK (ending_book_value >= 0),
    status               VARCHAR(16) NOT NULL DEFAULT 'Posted',
    journal_entry_id     UUID,
    posted_at_utc        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_fa_depr_period UNIQUE (tenant_id, fixed_asset_id, fiscal_period_id),
    FOREIGN KEY (tenant_id, fixed_asset_id) REFERENCES finance.fixed_assets(tenant_id, id),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.budgets (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    fiscal_year     INT NOT NULL,
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(200) NOT NULL,
    status          VARCHAR(16) NOT NULL DEFAULT 'Draft',
    created_by      VARCHAR(128) NOT NULL,
    approved_by     VARCHAR(128),
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_budget_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_budget_code UNIQUE (tenant_id, legal_entity_id, fiscal_year, code),
    CONSTRAINT ck_fin_budget_sod CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE IF NOT EXISTS finance.budget_lines (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    budget_id         UUID NOT NULL,
    account_id        UUID NOT NULL,
    cost_center_id    UUID,
    fiscal_period_id  UUID NOT NULL,
    branch_id         UUID,
    budget_amount     NUMERIC(18,4) NOT NULL CHECK (budget_amount >= 0),
    encumbered_amount NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (encumbered_amount >= 0),
    actual_amount     NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (actual_amount >= 0),
    FOREIGN KEY (tenant_id, budget_id) REFERENCES finance.budgets(tenant_id, id),
    FOREIGN KEY (tenant_id, account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, cost_center_id) REFERENCES finance.cost_centers(tenant_id, id),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.period_closing_checklists (
    id                         UUID PRIMARY KEY,
    tenant_id                  UUID NOT NULL,
    legal_entity_id            UUID NOT NULL,
    fiscal_period_id           UUID NOT NULL,
    subledger_reconciled       BOOLEAN NOT NULL DEFAULT FALSE,
    bank_reconciled            BOOLEAN NOT NULL DEFAULT FALSE,
    depreciation_posted        BOOLEAN NOT NULL DEFAULT FALSE,
    fx_revalued                BOOLEAN NOT NULL DEFAULT FALSE,
    closing_journal_entry_id   UUID,
    financial_statement_sha256 CHAR(64) NOT NULL,
    closed_by                  VARCHAR(128) NOT NULL,
    closed_at_utc              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_closing_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_closing_period UNIQUE (tenant_id, legal_entity_id, fiscal_period_id),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id),
    FOREIGN KEY (tenant_id, closing_journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_fin_fa_le ON finance.fixed_assets (tenant_id, legal_entity_id, status);
CREATE INDEX IF NOT EXISTS idx_fin_budget_lines_lookup ON finance.budget_lines (tenant_id, budget_id, account_id, fiscal_period_id);
CREATE INDEX IF NOT EXISTS idx_fin_closing_le ON finance.period_closing_checklists (tenant_id, legal_entity_id, fiscal_period_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'asset_categories', 'fixed_assets', 'asset_depreciation_schedules',
        'budgets', 'budget_lines', 'period_closing_checklists'
    ]
    LOOP
        EXECUTE format('ALTER TABLE finance.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE finance.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_finance_%I_tenant ON finance.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_finance_%I_tenant ON finance.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/002_masterdata_customer_core_classifications_addr_contact_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave CUST-1 (NERP-MDM-CUSTOMER-V3):
-- Non-Destructive Upgrade of masterdata.customers + 8 Relational Tables (Classifications, Multi-Address & Multi-Contact)
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, Partial Unique Primary Index & Universal FORCE RLS

-- Ensure composite UNIQUE(tenant_id, id) on masterdata.customers for tenant-aware FKs
DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT uq_mdm_customers_tid_id UNIQUE (tenant_id, id);
EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
END $$;

CREATE TABLE IF NOT EXISTS masterdata.customer_types (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order      INT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_cust_types_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_types_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_groups (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order      INT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_cust_groups_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_groups_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_channels (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order      INT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_cust_channels_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_channels_code UNIQUE (tenant_id, code)
);

-- Non-destructive upgrade of masterdata.customers (ZERO permanent salesman_id column per CUS-DEC-07)
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS legal_name          VARCHAR(250);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS customer_type_id    UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS customer_group_id   UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS customer_channel_id UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS parent_customer_id  UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS primary_phone       VARCHAR(40);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS primary_email       VARCHAR(254);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS website             VARCHAR(255);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS status              VARCHAR(20) NOT NULL DEFAULT 'Active';
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS notes               TEXT;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS metadata            JSONB;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS updated_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW();
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS updated_by          VARCHAR(128);

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT ck_mdm_cust_no_self_parent CHECK (parent_customer_id IS NULL OR parent_customer_id <> id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_type FOREIGN KEY (tenant_id, customer_type_id) REFERENCES masterdata.customer_types(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_group FOREIGN KEY (tenant_id, customer_group_id) REFERENCES masterdata.customer_groups(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_channel FOREIGN KEY (tenant_id, customer_channel_id) REFERENCES masterdata.customer_channels(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_parent FOREIGN KEY (tenant_id, parent_customer_id) REFERENCES masterdata.customers(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

CREATE TABLE IF NOT EXISTS masterdata.customer_classification_types (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_mdm_cust_clstype_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_clstype_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_classifications (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    customer_id             UUID NOT NULL,
    classification_type_id  UUID NOT NULL,
    classification_value    VARCHAR(100) NOT NULL,
    effective_from          DATE,
    effective_to            DATE,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by              VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id),
    FOREIGN KEY (tenant_id, classification_type_id) REFERENCES masterdata.customer_classification_types(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_addresses (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    customer_id          UUID NOT NULL,
    address_code         VARCHAR(40),
    address_type         VARCHAR(30) NOT NULL,
    label                VARCHAR(100),
    recipient_name       VARCHAR(200),
    address_line1        VARCHAR(250) NOT NULL,
    address_line2        VARCHAR(250),
    village              VARCHAR(100),
    district             VARCHAR(100),
    city                 VARCHAR(100),
    province             VARCHAR(100),
    postal_code          VARCHAR(20),
    country_code         CHAR(2) NOT NULL DEFAULT 'ID',
    latitude             NUMERIC(10,7) CHECK (latitude IS NULL OR (latitude >= -90 AND latitude <= 90)),
    longitude            NUMERIC(10,7) CHECK (longitude IS NULL OR (longitude >= -180 AND longitude <= 180)),
    delivery_instruction TEXT,
    is_primary           BOOLEAN NOT NULL DEFAULT FALSE,
    is_active            BOOLEAN NOT NULL DEFAULT TRUE,
    effective_from       DATE,
    effective_to         DATE,
    created_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by           VARCHAR(128) NOT NULL,
    updated_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by           VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_mdm_cust_addr_primary
    ON masterdata.customer_addresses (tenant_id, customer_id, address_type)
    WHERE is_primary = TRUE AND is_active = TRUE;

CREATE TABLE IF NOT EXISTS masterdata.customer_contacts (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    customer_id       UUID NOT NULL,
    contact_name      VARCHAR(200) NOT NULL,
    position_title    VARCHAR(100),
    department        VARCHAR(100),
    phone             VARCHAR(40),
    mobile_phone      VARCHAR(40),
    email             VARCHAR(254),
    is_primary        BOOLEAN NOT NULL DEFAULT FALSE,
    is_decision_maker BOOLEAN NOT NULL DEFAULT FALSE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    notes             TEXT,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    updated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_cust_contacts_tid_id UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_contact_channels (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    customer_contact_id UUID NOT NULL,
    channel_type        VARCHAR(30) NOT NULL,
    channel_value       VARCHAR(255) NOT NULL,
    is_verified         BOOLEAN NOT NULL DEFAULT FALSE,
    verified_at_utc     TIMESTAMPTZ,
    is_primary          BOOLEAN NOT NULL DEFAULT FALSE,
    FOREIGN KEY (tenant_id, customer_contact_id) REFERENCES masterdata.customer_contacts(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_mdm_cust_status ON masterdata.customers (tenant_id, status);
CREATE INDEX IF NOT EXISTS idx_mdm_cust_name ON masterdata.customers (tenant_id, name);
CREATE INDEX IF NOT EXISTS idx_mdm_cust_addr_lookup ON masterdata.customer_addresses (tenant_id, customer_id, address_type, is_active);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'customer_types', 'customer_groups', 'customer_channels',
        'customer_classification_types', 'customer_classifications',
        'customer_addresses', 'customer_contacts', 'customer_contact_channels'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/003_masterdata_customer_identifiers_docs_assignments_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave CUST-2 (NERP-MDM-CUSTOMER-V3):
-- Sensitive Identifiers (Encrypted + Search Hash + Masked), Documents, Relationships, Effective-Dated Assignments & Notes
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS masterdata.customer_identifiers (
    id                         UUID PRIMARY KEY,
    tenant_id                  UUID NOT NULL,
    customer_id                UUID NOT NULL,
    identifier_type            VARCHAR(40) NOT NULL,
    identifier_value_encrypted TEXT NOT NULL,
    identifier_search_hash     VARCHAR(128) NOT NULL,
    masked_display             VARCHAR(100) NOT NULL,
    issuing_country            CHAR(2) NOT NULL DEFAULT 'ID',
    issued_at                  DATE,
    expires_at                 DATE,
    is_primary                 BOOLEAN NOT NULL DEFAULT FALSE,
    verification_status        VARCHAR(20) NOT NULL DEFAULT 'Pending',
    created_at_utc             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by                 VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_documents (
    id                     UUID PRIMARY KEY,
    tenant_id              UUID NOT NULL,
    customer_id            UUID NOT NULL,
    document_type          VARCHAR(40) NOT NULL,
    document_number_masked VARCHAR(100),
    file_object_id         UUID NOT NULL,
    file_name              VARCHAR(255) NOT NULL,
    content_type           VARCHAR(100) NOT NULL,
    file_size_bytes        BIGINT NOT NULL CHECK (file_size_bytes > 0),
    checksum_sha256        CHAR(64) NOT NULL,
    issued_at              DATE,
    expires_at             DATE,
    verification_status    VARCHAR(20) NOT NULL DEFAULT 'Pending',
    uploaded_at_utc        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    uploaded_by            VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_relationships (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    from_customer_id  UUID NOT NULL,
    to_customer_id    UUID NOT NULL,
    relationship_type VARCHAR(40) NOT NULL,
    effective_from    DATE,
    effective_to      DATE,
    notes             TEXT,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    CONSTRAINT ck_mdm_cust_rel_diff CHECK (from_customer_id <> to_customer_id),
    FOREIGN KEY (tenant_id, from_customer_id) REFERENCES masterdata.customers(tenant_id, id),
    FOREIGN KEY (tenant_id, to_customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_branch_assignments (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    customer_id     UUID NOT NULL,
    branch_id       UUID NOT NULL,
    assignment_type VARCHAR(30) NOT NULL DEFAULT 'Serving',
    is_primary      BOOLEAN NOT NULL DEFAULT FALSE,
    effective_from  DATE NOT NULL,
    effective_to    DATE,
    status          VARCHAR(20) NOT NULL DEFAULT 'Active',
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by      VARCHAR(128) NOT NULL,
    CONSTRAINT ck_mdm_cba_dates CHECK (effective_to IS NULL OR effective_to >= effective_from),
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_sales_assignments (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    customer_id     UUID NOT NULL,
    salesman_id     UUID NOT NULL,
    branch_id       UUID NOT NULL,
    assignment_role VARCHAR(30) NOT NULL DEFAULT 'primary',
    effective_from  DATE NOT NULL,
    effective_to    DATE,
    status          VARCHAR(20) NOT NULL DEFAULT 'Active',
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by      VARCHAR(128) NOT NULL,
    CONSTRAINT ck_mdm_csa_dates CHECK (effective_to IS NULL OR effective_to >= effective_from),
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_territory_assignments (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    customer_id    UUID NOT NULL,
    territory_id   UUID NOT NULL,
    effective_from DATE NOT NULL,
    effective_to   DATE,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     VARCHAR(128) NOT NULL,
    CONSTRAINT ck_mdm_cta_dates CHECK (effective_to IS NULL OR effective_to >= effective_from),
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_notes (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    customer_id      UUID NOT NULL,
    note_type        VARCHAR(30) NOT NULL DEFAULT 'General',
    note_text        TEXT NOT NULL,
    visibility_scope VARCHAR(30) NOT NULL DEFAULT 'Internal',
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_mdm_cust_id_hash ON masterdata.customer_identifiers (tenant_id, identifier_type, identifier_search_hash);
CREATE INDEX IF NOT EXISTS idx_mdm_cba_lookup ON masterdata.customer_branch_assignments (tenant_id, customer_id, effective_from, effective_to);
CREATE INDEX IF NOT EXISTS idx_mdm_csa_salesman ON masterdata.customer_sales_assignments (tenant_id, salesman_id, status, effective_from, effective_to);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'customer_identifiers', 'customer_documents', 'customer_relationships',
        'customer_branch_assignments', 'customer_sales_assignments',
        'customer_territory_assignments', 'customer_notes'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/004_masterdata_customer_governance_merge_import_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave CUST-3 (NERP-MDM-CUSTOMER-V3):
-- Status History, SoD Change Requests, Transaction-Safe Merge History & Controlled Batch Import Jobs/Rows
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, SoD CHECK & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS masterdata.customer_status_history (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    customer_id    UUID NOT NULL,
    old_status     VARCHAR(20),
    new_status     VARCHAR(20) NOT NULL,
    reason_code    VARCHAR(40),
    reason         TEXT,
    changed_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    changed_by     VARCHAR(128) NOT NULL,
    approval_id    UUID,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_change_requests (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    customer_id       UUID,
    request_type      VARCHAR(40) NOT NULL,
    requested_changes JSONB NOT NULL,
    reason            TEXT NOT NULL,
    status            VARCHAR(20) NOT NULL DEFAULT 'Pending',
    requested_by      VARCHAR(128) NOT NULL,
    requested_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    reviewed_by       VARCHAR(128),
    reviewed_at_utc   TIMESTAMPTZ,
    decision_note     TEXT,
    CONSTRAINT ck_mdm_cr_sod CHECK (reviewed_by IS NULL OR reviewed_by <> requested_by),
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_merge_history (
    id                    UUID PRIMARY KEY,
    tenant_id             UUID NOT NULL,
    surviving_customer_id UUID NOT NULL,
    merged_customer_id    UUID NOT NULL,
    merge_reason          TEXT NOT NULL,
    merged_at_utc         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    merged_by             VARCHAR(128) NOT NULL,
    approval_id           UUID,
    before_snapshot       JSONB,
    CONSTRAINT ck_mdm_merge_diff CHECK (surviving_customer_id <> merged_customer_id),
    FOREIGN KEY (tenant_id, surviving_customer_id) REFERENCES masterdata.customers(tenant_id, id),
    FOREIGN KEY (tenant_id, merged_customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_import_jobs (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    file_name      VARCHAR(255) NOT NULL,
    status         VARCHAR(20) NOT NULL DEFAULT 'Staged',
    total_rows     INT NOT NULL DEFAULT 0,
    valid_rows     INT NOT NULL DEFAULT 0,
    error_rows     INT NOT NULL DEFAULT 0,
    created_by     VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    committed_at_utc TIMESTAMPTZ,
    CONSTRAINT uq_mdm_imp_job_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_import_rows (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    import_job_id     UUID NOT NULL,
    row_number        INT NOT NULL,
    raw_customer_code VARCHAR(64),
    raw_customer_name VARCHAR(240),
    raw_phone         VARCHAR(40),
    validation_status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    error_message     TEXT,
    FOREIGN KEY (tenant_id, import_job_id) REFERENCES masterdata.customer_import_jobs(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_mdm_csh_cust ON masterdata.customer_status_history (tenant_id, customer_id, changed_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_mdm_cr_status ON masterdata.customer_change_requests (tenant_id, status, requested_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_mdm_imp_rows_job ON masterdata.customer_import_rows (tenant_id, import_job_id, row_number);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'customer_status_history', 'customer_change_requests', 'customer_merge_history',
        'customer_import_jobs', 'customer_import_rows'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/005_masterdata_product_types_uoms_packaging_barcodes_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave PROD-1 (NERP-MDM-PRODUCT-V3 / ADR-030):
-- Non-Destructive Upgrade of masterdata.products, product_uom_conversions, product_barcodes
-- + 3 New Relational Tables: product_types, product_uoms, product_packaging
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

DO $$
BEGIN
    ALTER TABLE masterdata.products ADD CONSTRAINT uq_mdm_products_tid_id UNIQUE (tenant_id, id);
EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.uoms ADD CONSTRAINT uq_mdm_uoms_tid_id UNIQUE (tenant_id, id);
EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.categories ADD CONSTRAINT uq_mdm_categories_tid_id UNIQUE (tenant_id, id);
EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.brands ADD CONSTRAINT uq_mdm_brands_tid_id UNIQUE (tenant_id, id);
EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
END $$;

CREATE TABLE IF NOT EXISTS masterdata.product_types (
    id                     UUID PRIMARY KEY,
    tenant_id              UUID NOT NULL,
    code                   VARCHAR(40) NOT NULL,
    name                   VARCHAR(120) NOT NULL,
    is_stocked             BOOLEAN NOT NULL DEFAULT TRUE,
    is_bundle              BOOLEAN NOT NULL DEFAULT FALSE,
    is_returnable          BOOLEAN NOT NULL DEFAULT FALSE,
    default_allow_fraction BOOLEAN NOT NULL DEFAULT FALSE,
    is_active              BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order             INT NOT NULL DEFAULT 0,
    created_at_utc         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_prod_types_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_prod_types_code UNIQUE (tenant_id, code)
);

-- Non-destructive upgrade of masterdata.products (ZERO pricing/costing/stock columns per ADR-030)
ALTER TABLE masterdata.products ADD COLUMN IF NOT EXISTS product_type_id        UUID;
ALTER TABLE masterdata.products ADD COLUMN IF NOT EXISTS description            TEXT;
ALTER TABLE masterdata.products ADD COLUMN IF NOT EXISTS status                 VARCHAR(20) NOT NULL DEFAULT 'Active';
ALTER TABLE masterdata.products ADD COLUMN IF NOT EXISTS tracking_policy_locked BOOLEAN NOT NULL DEFAULT FALSE;
ALTER TABLE masterdata.products ADD COLUMN IF NOT EXISTS metadata               JSONB;

DO $$
BEGIN
    ALTER TABLE masterdata.products ADD CONSTRAINT fk_mdm_prod_type FOREIGN KEY (tenant_id, product_type_id) REFERENCES masterdata.product_types(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

CREATE TABLE IF NOT EXISTS masterdata.product_uoms (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    product_id        UUID NOT NULL,
    uom_id            UUID NOT NULL,
    is_base           BOOLEAN NOT NULL DEFAULT FALSE,
    allow_fraction    BOOLEAN NOT NULL DEFAULT FALSE,
    decimal_precision INT NOT NULL DEFAULT 0 CHECK (decimal_precision >= 0 AND decimal_precision <= 6),
    is_purchase_uom   BOOLEAN NOT NULL DEFAULT TRUE,
    is_sales_uom      BOOLEAN NOT NULL DEFAULT TRUE,
    is_inventory_uom  BOOLEAN NOT NULL DEFAULT TRUE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_prod_uoms_unique UNIQUE (tenant_id, product_id, uom_id),
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id),
    FOREIGN KEY (tenant_id, uom_id) REFERENCES masterdata.uoms(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.product_packaging (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    product_id       UUID NOT NULL,
    uom_id           UUID NOT NULL,
    packaging_level  VARCHAR(40) NOT NULL DEFAULT 'UNIT',
    length_cm        NUMERIC(18,4) CHECK (length_cm IS NULL OR length_cm >= 0),
    width_cm         NUMERIC(18,4) CHECK (width_cm IS NULL OR width_cm >= 0),
    height_cm        NUMERIC(18,4) CHECK (height_cm IS NULL OR height_cm >= 0),
    gross_weight_kg  NUMERIC(18,4) CHECK (gross_weight_kg IS NULL OR gross_weight_kg >= 0),
    net_weight_kg    NUMERIC(18,4) CHECK (net_weight_kg IS NULL OR net_weight_kg >= 0),
    volume_cbm       NUMERIC(18,6) CHECK (volume_cbm IS NULL OR volume_cbm >= 0),
    is_stackable     BOOLEAN NOT NULL DEFAULT TRUE,
    max_stack_layers INT CHECK (max_stack_layers IS NULL OR max_stack_layers >= 1),
    is_active        BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_prod_pack_tid_id UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id),
    FOREIGN KEY (tenant_id, uom_id) REFERENCES masterdata.uoms(tenant_id, id)
);

-- Non-destructive upgrade of product_uom_conversions & product_barcodes
ALTER TABLE masterdata.product_uom_conversions ADD COLUMN IF NOT EXISTS effective_from DATE;
ALTER TABLE masterdata.product_uom_conversions ADD COLUMN IF NOT EXISTS effective_to   DATE;
ALTER TABLE masterdata.product_uom_conversions ADD COLUMN IF NOT EXISTS status         VARCHAR(20) NOT NULL DEFAULT 'Active';
ALTER TABLE masterdata.product_uom_conversions ADD COLUMN IF NOT EXISTS created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW();
ALTER TABLE masterdata.product_uom_conversions ADD COLUMN IF NOT EXISTS created_by     VARCHAR(128) NOT NULL DEFAULT 'system';

ALTER TABLE masterdata.product_barcodes ADD COLUMN IF NOT EXISTS barcode_type   VARCHAR(30) NOT NULL DEFAULT 'EAN13';
ALTER TABLE masterdata.product_barcodes ADD COLUMN IF NOT EXISTS packaging_id   UUID;
ALTER TABLE masterdata.product_barcodes ADD COLUMN IF NOT EXISTS is_active      BOOLEAN NOT NULL DEFAULT TRUE;
ALTER TABLE masterdata.product_barcodes ADD COLUMN IF NOT EXISTS created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW();
ALTER TABLE masterdata.product_barcodes ADD COLUMN IF NOT EXISTS created_by     VARCHAR(128) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS idx_mdm_prod_status ON masterdata.products (tenant_id, status);
CREATE INDEX IF NOT EXISTS idx_mdm_prod_uoms_lookup ON masterdata.product_uoms (tenant_id, product_id, is_active);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['product_types', 'product_uoms', 'product_packaging']
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/006_masterdata_product_attributes_media_suppliers_warehouse_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave PROD-2 (NERP-MDM-PRODUCT-V3 / ADR-030):
-- 6 Relational Tables: product_attributes, product_attribute_values, product_images,
-- product_documents, product_suppliers (NO purchase price), product_warehouse_settings (NO stock balance)
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS masterdata.product_attributes (
    id          UUID PRIMARY KEY,
    tenant_id   UUID NOT NULL,
    code        VARCHAR(40) NOT NULL,
    name        VARCHAR(120) NOT NULL,
    data_type   VARCHAR(30) NOT NULL DEFAULT 'TEXT',
    is_required BOOLEAN NOT NULL DEFAULT FALSE,
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_mdm_prod_attr_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_prod_attr_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.product_attribute_values (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    product_id      UUID NOT NULL,
    attribute_id    UUID NOT NULL,
    attribute_value TEXT NOT NULL,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_prod_attr_val UNIQUE (tenant_id, product_id, attribute_id),
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id),
    FOREIGN KEY (tenant_id, attribute_id) REFERENCES masterdata.product_attributes(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.product_images (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    product_id      UUID NOT NULL,
    file_object_id  UUID NOT NULL,
    file_name       VARCHAR(255) NOT NULL,
    content_type    VARCHAR(100) NOT NULL,
    file_size_bytes BIGINT NOT NULL CHECK (file_size_bytes > 0),
    checksum_sha256 CHAR(64) NOT NULL,
    is_primary      BOOLEAN NOT NULL DEFAULT FALSE,
    sort_order      INT NOT NULL DEFAULT 0,
    uploaded_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    uploaded_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.product_documents (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    product_id      UUID NOT NULL,
    document_type   VARCHAR(40) NOT NULL,
    file_object_id  UUID NOT NULL,
    file_name       VARCHAR(255) NOT NULL,
    content_type    VARCHAR(100) NOT NULL,
    file_size_bytes BIGINT NOT NULL CHECK (file_size_bytes > 0),
    checksum_sha256 CHAR(64) NOT NULL,
    issued_at       DATE,
    expires_at      DATE,
    uploaded_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    uploaded_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id)
);

-- Supplier-product cross-reference (ZERO purchase price column per ADR-030)
CREATE TABLE IF NOT EXISTS masterdata.product_suppliers (
    id                    UUID PRIMARY KEY,
    tenant_id             UUID NOT NULL,
    product_id            UUID NOT NULL,
    supplier_id           UUID NOT NULL,
    supplier_product_code VARCHAR(80),
    is_preferred          BOOLEAN NOT NULL DEFAULT FALSE,
    min_order_qty         NUMERIC(18,4) NOT NULL DEFAULT 1 CHECK (min_order_qty > 0),
    lead_time_days        INT NOT NULL DEFAULT 0 CHECK (lead_time_days >= 0),
    purchase_uom_id       UUID,
    status                VARCHAR(20) NOT NULL DEFAULT 'Active',
    created_at_utc        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by            VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_prod_supp UNIQUE (tenant_id, product_id, supplier_id),
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id)
);

-- Per-warehouse planning parameters (ZERO stock balance column per ADR-030)
CREATE TABLE IF NOT EXISTS masterdata.product_warehouse_settings (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    product_id          UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    min_stock_qty       NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (min_stock_qty >= 0),
    max_stock_qty       NUMERIC(18,4) CHECK (max_stock_qty IS NULL OR max_stock_qty >= min_stock_qty),
    reorder_point_qty   NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (reorder_point_qty >= 0),
    putaway_preference  VARCHAR(60),
    picking_preference  VARCHAR(60),
    storage_constraints TEXT,
    status              VARCHAR(20) NOT NULL DEFAULT 'Active',
    updated_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by          VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_prod_wh UNIQUE (tenant_id, product_id, warehouse_id),
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_mdm_prod_supp_lookup ON masterdata.product_suppliers (tenant_id, product_id, status);
CREATE INDEX IF NOT EXISTS idx_mdm_prod_wh_lookup ON masterdata.product_warehouse_settings (tenant_id, product_id, warehouse_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'product_attributes', 'product_attribute_values', 'product_images',
        'product_documents', 'product_suppliers', 'product_warehouse_settings'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.MasterData/Persistence/Migrations/007_masterdata_product_governance_logs_import_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave PROD-3 (NERP-MDM-PRODUCT-V3 / ADR-030):
-- 4 Relational Tables: product_status_history, product_change_logs,
-- product_import_jobs (idempotency_key), product_import_rows
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS masterdata.product_status_history (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    product_id     UUID NOT NULL,
    old_status     VARCHAR(20),
    new_status     VARCHAR(20) NOT NULL,
    reason_code    VARCHAR(40),
    reason         TEXT,
    changed_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    changed_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.product_change_logs (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    product_id     UUID NOT NULL,
    action         VARCHAR(60) NOT NULL,
    correlation_id VARCHAR(128),
    before_json    JSONB,
    after_json     JSONB,
    changed_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    changed_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, product_id) REFERENCES masterdata.products(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.product_import_jobs (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    idempotency_key  VARCHAR(128) NOT NULL,
    file_name        VARCHAR(255) NOT NULL,
    status           VARCHAR(20) NOT NULL DEFAULT 'Validated',
    total_rows       INT NOT NULL DEFAULT 0,
    valid_rows       INT NOT NULL DEFAULT 0,
    error_rows       INT NOT NULL DEFAULT 0,
    created_by       VARCHAR(128) NOT NULL,
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    committed_at_utc TIMESTAMPTZ,
    CONSTRAINT uq_mdm_prod_imp_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_prod_imp_idem UNIQUE (tenant_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS masterdata.product_import_rows (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    import_job_id     UUID NOT NULL,
    row_number        INT NOT NULL,
    raw_sku           VARCHAR(64),
    raw_name          VARCHAR(240),
    raw_base_uom_code VARCHAR(32),
    validation_status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    error_message     TEXT,
    FOREIGN KEY (tenant_id, import_job_id) REFERENCES masterdata.product_import_jobs(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_mdm_psh_prod ON masterdata.product_status_history (tenant_id, product_id, changed_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_mdm_pcl_prod ON masterdata.product_change_logs (tenant_id, product_id, changed_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_mdm_prod_imp_rows ON masterdata.product_import_rows (tenant_id, import_job_id, row_number);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'product_status_history', 'product_change_logs',
        'product_import_jobs', 'product_import_rows'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Pricing/Persistence/Migrations/001_pricing_price_lists_versions_lines_assignments_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave PE-1 (NERP-PRICING-ENGINE-V3 / ADR-031):
-- Dedicated Schema pricing (14th Schema) — Price Lists, Immutable Published Versions, Lines, Assignments & Contract Prices
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, Semi-Open [from, to) & Universal FORCE RLS

CREATE SCHEMA IF NOT EXISTS pricing;

CREATE TABLE IF NOT EXISTS pricing.price_lists (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    legal_entity_id  UUID NOT NULL,
    code             VARCHAR(64) NOT NULL,
    name             VARCHAR(180) NOT NULL,
    currency_code    CHAR(3) NOT NULL DEFAULT 'IDR',
    is_tax_inclusive BOOLEAN NOT NULL DEFAULT FALSE,
    status           VARCHAR(20) NOT NULL DEFAULT 'Draft',
    effective_from   TIMESTAMPTZ NOT NULL,
    effective_to     TIMESTAMPTZ,
    version          BIGINT NOT NULL DEFAULT 0,
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    updated_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by       VARCHAR(128) NOT NULL,
    CONSTRAINT uq_prc_pl_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_prc_pl_code UNIQUE (tenant_id, code),
    CONSTRAINT ck_prc_pl_dates CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE TABLE IF NOT EXISTS pricing.price_list_versions (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    price_list_id    UUID NOT NULL,
    version_no       INT NOT NULL CHECK (version_no >= 1),
    status           VARCHAR(20) NOT NULL DEFAULT 'Draft',
    published_at_utc TIMESTAMPTZ,
    published_by     VARCHAR(128),
    content_hash     CHAR(64),
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    CONSTRAINT uq_prc_plv_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_prc_plv_no UNIQUE (tenant_id, price_list_id, version_no),
    FOREIGN KEY (tenant_id, price_list_id) REFERENCES pricing.price_lists(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.price_list_lines (
    id          UUID PRIMARY KEY,
    tenant_id   UUID NOT NULL,
    version_id  UUID NOT NULL,
    product_id  UUID NOT NULL,
    uom_id      UUID NOT NULL,
    unit_price  NUMERIC(18,4) NOT NULL CHECK (unit_price > 0),
    min_qty     NUMERIC(18,6) NOT NULL DEFAULT 1 CHECK (min_qty >= 0),
    max_qty     NUMERIC(18,6) CHECK (max_qty IS NULL OR max_qty >= min_qty),
    line_status VARCHAR(20) NOT NULL DEFAULT 'Active',
    FOREIGN KEY (tenant_id, version_id) REFERENCES pricing.price_list_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.price_assignments (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    price_list_id  UUID NOT NULL,
    scope_type     VARCHAR(32) NOT NULL,
    scope_id       UUID,
    priority       INT NOT NULL DEFAULT 10,
    effective_from TIMESTAMPTZ NOT NULL,
    effective_to   TIMESTAMPTZ,
    status         VARCHAR(20) NOT NULL DEFAULT 'Active',
    CONSTRAINT ck_prc_assign_dates CHECK (effective_to IS NULL OR effective_to > effective_from),
    FOREIGN KEY (tenant_id, price_list_id) REFERENCES pricing.price_lists(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.customer_contract_prices (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    contract_id    UUID NOT NULL,
    customer_id    UUID NOT NULL,
    product_id     UUID NOT NULL,
    uom_id         UUID NOT NULL,
    currency_code  CHAR(3) NOT NULL DEFAULT 'IDR',
    unit_price     NUMERIC(18,4) NOT NULL CHECK (unit_price > 0),
    effective_from TIMESTAMPTZ NOT NULL,
    effective_to   TIMESTAMPTZ,
    status         VARCHAR(20) NOT NULL DEFAULT 'Active',
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     VARCHAR(128) NOT NULL,
    CONSTRAINT ck_prc_contract_dates CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE INDEX IF NOT EXISTS idx_prc_pl_lines_lookup ON pricing.price_list_lines (tenant_id, version_id, product_id, uom_id);
CREATE INDEX IF NOT EXISTS idx_prc_assign_lookup ON pricing.price_assignments (tenant_id, scope_type, scope_id, status);
CREATE INDEX IF NOT EXISTS idx_prc_contract_lookup ON pricing.customer_contract_prices (tenant_id, customer_id, product_id, status);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'price_lists', 'price_list_versions', 'price_list_lines',
        'price_assignments', 'customer_contract_prices'
    ]
    LOOP
        EXECUTE format('ALTER TABLE pricing.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE pricing.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_pricing_%I_tenant ON pricing.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_pricing_%I_tenant ON pricing.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Pricing/Persistence/Migrations/002_pricing_policies_rounding_publications_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave PE-2/PE-3 (NERP-PRICING-ENGINE-V3 / ADR-031):
-- Pricing Policies, Rules, Rounding Policies & Immutable Publications
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS pricing.pricing_policies (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    code             VARCHAR(64) NOT NULL,
    name             VARCHAR(180) NOT NULL,
    version_no       INT NOT NULL DEFAULT 1 CHECK (version_no >= 1),
    status           VARCHAR(20) NOT NULL DEFAULT 'Draft',
    effective_from   TIMESTAMPTZ NOT NULL,
    effective_to     TIMESTAMPTZ,
    published_at_utc TIMESTAMPTZ,
    published_by     VARCHAR(128),
    CONSTRAINT uq_prc_pol_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_prc_pol_code_ver UNIQUE (tenant_id, code, version_no),
    CONSTRAINT ck_prc_pol_dates CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_policy_rules (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    policy_id      UUID NOT NULL,
    rule_code      VARCHAR(64) NOT NULL,
    priority       INT NOT NULL DEFAULT 10,
    condition_type VARCHAR(40) NOT NULL,
    action_type    VARCHAR(40) NOT NULL,
    config_json    JSONB NOT NULL DEFAULT '{}'::jsonb,
    FOREIGN KEY (tenant_id, policy_id) REFERENCES pricing.pricing_policies(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.rounding_policies (
    id            UUID PRIMARY KEY,
    tenant_id     UUID NOT NULL,
    currency_code CHAR(3) NOT NULL DEFAULT 'IDR',
    scale         INT NOT NULL DEFAULT 0 CHECK (scale >= 0 AND scale <= 6),
    rounding_mode VARCHAR(32) NOT NULL DEFAULT 'AwayFromZero',
    scope         VARCHAR(32) NOT NULL DEFAULT 'LINE',
    is_active     BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_prc_round_curr_scope UNIQUE (tenant_id, currency_code, scope)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_publications (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    aggregate_type   VARCHAR(40) NOT NULL,
    aggregate_id     UUID NOT NULL,
    version_id       UUID NOT NULL,
    content_hash     CHAR(64) NOT NULL,
    published_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actor_id         VARCHAR(128) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_prc_pub_lookup ON pricing.pricing_publications (tenant_id, aggregate_type, aggregate_id, published_at_utc DESC);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'pricing_policies', 'pricing_policy_rules',
        'rounding_policies', 'pricing_publications'
    ]
    LOOP
        EXECUTE format('ALTER TABLE pricing.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE pricing.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_pricing_%I_tenant ON pricing.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_pricing_%I_tenant ON pricing.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;


-- -----------------------------------------------------------------------------
-- Source: src/NERP.Modules.Pricing/Persistence/Migrations/003_pricing_evaluations_candidates_offline_packages_rls.sql
-- -----------------------------------------------------------------------------
-- NERP Enterprise V3 — Wave PE-4/PE-5 (NERP-PRICING-ENGINE-V3 / ADR-031):
-- Evaluation Audit Trace, Candidate Decisions, Signed Offline Rule Packages & Compatibility
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS pricing.pricing_evaluations (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    context_hash     CHAR(64) NOT NULL,
    policy_version_id UUID,
    result_status    VARCHAR(32) NOT NULL,
    error_code       VARCHAR(64),
    currency_code    CHAR(3) NOT NULL DEFAULT 'IDR',
    unit_price       NUMERIC(18,4),
    net_amount       NUMERIC(18,4),
    correlation_id   VARCHAR(128),
    evaluated_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    evaluated_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_prc_eval_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_evaluation_candidates (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    evaluation_id   UUID NOT NULL,
    source_type     VARCHAR(32) NOT NULL,
    source_id       UUID NOT NULL,
    candidate_price NUMERIC(18,4) NOT NULL,
    priority        INT NOT NULL,
    decision        VARCHAR(20) NOT NULL,
    reason_code     VARCHAR(64) NOT NULL,
    FOREIGN KEY (tenant_id, evaluation_id) REFERENCES pricing.pricing_evaluations(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.offline_rule_packages (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version        VARCHAR(40) NOT NULL,
    schema_version VARCHAR(20) NOT NULL DEFAULT '3.4',
    valid_from_utc TIMESTAMPTZ NOT NULL,
    valid_to_utc   TIMESTAMPTZ NOT NULL,
    content_hash   CHAR(64) NOT NULL,
    signature_ref  VARCHAR(128) NOT NULL,
    payload_json   JSONB NOT NULL DEFAULT '{}'::jsonb,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_prc_offpkg_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT ck_prc_offpkg_dates CHECK (valid_to_utc > valid_from_utc)
);

CREATE TABLE IF NOT EXISTS pricing.offline_package_assignments (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    package_id      UUID NOT NULL,
    scope_type      VARCHAR(32) NOT NULL,
    scope_id        UUID NOT NULL,
    assigned_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    assigned_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, package_id) REFERENCES pricing.offline_rule_packages(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_rule_compatibility (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    rule_type         VARCHAR(40) NOT NULL,
    rule_version      VARCHAR(20) NOT NULL DEFAULT '1.0',
    offline_supported BOOLEAN NOT NULL DEFAULT TRUE,
    limitation_code   VARCHAR(64),
    CONSTRAINT uq_prc_compat UNIQUE (tenant_id, rule_type, rule_version)
);

CREATE INDEX IF NOT EXISTS idx_prc_eval_lookup ON pricing.pricing_evaluations (tenant_id, evaluated_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_prc_eval_cand ON pricing.pricing_evaluation_candidates (tenant_id, evaluation_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'pricing_evaluations', 'pricing_evaluation_candidates',
        'offline_rule_packages', 'offline_package_assignments', 'pricing_rule_compatibility'
    ]
    LOOP
        EXECUTE format('ALTER TABLE pricing.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE pricing.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_pricing_%I_tenant ON pricing.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_pricing_%I_tenant ON pricing.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;

COMMIT;

-- =========================================================================
-- MIGRATION 33: promotion 001 (campaigns, promotions, versions, rules, targets, benefits, approvals)
-- =========================================================================
-- NERP Enterprise V3 — Waves DPE-1..2 (NERP-DPE-V3 / ADR-032):
-- Schema promotion.* (15th PG16 Schema): Campaigns, Promotions, Immutable Versions, Rules, Targets, Benefits & Approvals
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE SCHEMA IF NOT EXISTS promotion;

CREATE TABLE IF NOT EXISTS promotion.campaigns (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    code              VARCHAR(64) NOT NULL,
    name              VARCHAR(200) NOT NULL,
    owner_name        VARCHAR(128) NOT NULL,
    objective         TEXT,
    cost_center_ref   VARCHAR(64),
    business_timezone VARCHAR(64) NOT NULL DEFAULT 'Asia/Jakarta',
    status            VARCHAR(32) NOT NULL DEFAULT 'Active',
    effective_from    TIMESTAMPTZ NOT NULL,
    effective_to      TIMESTAMPTZ,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    updated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_camp_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_camp_code UNIQUE (tenant_id, code),
    CONSTRAINT ck_promo_camp_dates CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE TABLE IF NOT EXISTS promotion.promotions (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    campaign_id       UUID NOT NULL,
    code              VARCHAR(64) NOT NULL,
    name              VARCHAR(200) NOT NULL,
    promotion_type    VARCHAR(40) NOT NULL,
    priority          INT NOT NULL DEFAULT 10,
    exclusivity_group VARCHAR(64) NOT NULL DEFAULT 'DEFAULT',
    is_stackable      BOOLEAN NOT NULL DEFAULT FALSE,
    status            VARCHAR(32) NOT NULL DEFAULT 'Draft',
    effective_from    TIMESTAMPTZ NOT NULL,
    effective_to      TIMESTAMPTZ,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    updated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_hdr_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_hdr_code UNIQUE (tenant_id, code),
    CONSTRAINT ck_promo_hdr_dates CHECK (effective_to IS NULL OR effective_to > effective_from),
    FOREIGN KEY (tenant_id, campaign_id) REFERENCES promotion.campaigns(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_versions (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    promotion_id     UUID NOT NULL,
    version_no       INT NOT NULL,
    status           VARCHAR(32) NOT NULL DEFAULT 'Draft',
    published_at_utc TIMESTAMPTZ,
    published_by     VARCHAR(128),
    content_hash     CHAR(64),
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_ver_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_ver_no UNIQUE (tenant_id, promotion_id, version_no),
    FOREIGN KEY (tenant_id, promotion_id) REFERENCES promotion.promotions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_rules (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version_id     UUID NOT NULL,
    rule_code      VARCHAR(64) NOT NULL,
    rule_type      VARCHAR(40) NOT NULL,
    schema_version VARCHAR(20) NOT NULL DEFAULT '1.0',
    priority       INT NOT NULL DEFAULT 10,
    condition_json JSONB NOT NULL DEFAULT '{}'::jsonb,
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_targets (
    id           UUID PRIMARY KEY,
    tenant_id    UUID NOT NULL,
    version_id   UUID NOT NULL,
    target_type  VARCHAR(40) NOT NULL,
    target_id    UUID,
    target_code  VARCHAR(64),
    is_exclusion BOOLEAN NOT NULL DEFAULT FALSE,
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_benefits (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    version_id        UUID NOT NULL,
    benefit_type      VARCHAR(40) NOT NULL,
    discount_percent  NUMERIC(9,4),
    discount_amount   NUMERIC(18,4),
    min_qty           NUMERIC(18,6),
    min_amount        NUMERIC(18,4),
    buy_qty           INT,
    free_qty          INT,
    reward_product_id UUID,
    reward_uom_id     UUID,
    max_discount_cap  NUMERIC(18,4),
    bundle_price      NUMERIC(18,4),
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_approvals (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version_id     UUID NOT NULL,
    action         VARCHAR(32) NOT NULL,
    requested_by   VARCHAR(128) NOT NULL,
    reviewed_by    VARCHAR(128),
    decision       VARCHAR(32) NOT NULL,
    reason         TEXT,
    is_emergency   BOOLEAN NOT NULL DEFAULT FALSE,
    decided_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_promo_hdr_active ON promotion.promotions (tenant_id, status, effective_from, effective_to);
CREATE INDEX IF NOT EXISTS idx_promo_ver_lookup ON promotion.promotion_versions (tenant_id, promotion_id, status);
CREATE INDEX IF NOT EXISTS idx_promo_tgt_ver ON promotion.promotion_targets (tenant_id, version_id, target_type);
CREATE INDEX IF NOT EXISTS idx_promo_ben_ver ON promotion.promotion_benefits (tenant_id, version_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'campaigns', 'promotions', 'promotion_versions',
        'promotion_rules', 'promotion_targets', 'promotion_benefits', 'promotion_approvals'
    ]
    LOOP
        EXECUTE format('ALTER TABLE promotion.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE promotion.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_promotion_%I_tenant ON promotion.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_promotion_%I_tenant ON promotion.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;

-- =========================================================================
-- MIGRATION 34: promotion 002 (budgets, usage_reservations, evaluations, allocations)
-- =========================================================================
-- NERP Enterprise V3 — Waves DPE-3..6 (NERP-DPE-V3 / ADR-032):
-- Budgets, Concurrency-Safe Idempotent Usage Reservations, Evaluation Audit & Pro-Rata Allocations
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS promotion.promotion_budgets (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    promotion_id            UUID NOT NULL,
    max_budget_amount       NUMERIC(18,4),
    reserved_budget_amount  NUMERIC(18,4) NOT NULL DEFAULT 0,
    consumed_budget_amount  NUMERIC(18,4) NOT NULL DEFAULT 0,
    max_redemptions         INT,
    reserved_redemptions    INT NOT NULL DEFAULT 0,
    consumed_redemptions    INT NOT NULL DEFAULT 0,
    per_customer_limit      INT,
    updated_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_promo_bgt_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_bgt_promo UNIQUE (tenant_id, promotion_id),
    FOREIGN KEY (tenant_id, promotion_id) REFERENCES promotion.promotions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_usage_reservations (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    budget_id       UUID NOT NULL,
    idempotency_key VARCHAR(128) NOT NULL,
    document_id     UUID NOT NULL,
    customer_id     UUID,
    status          VARCHAR(32) NOT NULL DEFAULT 'Reserved',
    reserved_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    reserved_qty    INT NOT NULL DEFAULT 1,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_promo_res_idem UNIQUE (tenant_id, idempotency_key),
    FOREIGN KEY (tenant_id, budget_id) REFERENCES promotion.promotion_budgets(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_evaluations (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    context_hash     CHAR(64) NOT NULL,
    result_status    VARCHAR(32) NOT NULL,
    error_code       VARCHAR(64),
    currency_code    CHAR(3) NOT NULL DEFAULT 'IDR',
    total_discount   NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bonus_qty  NUMERIC(18,6) NOT NULL DEFAULT 0,
    correlation_id   VARCHAR(128),
    evaluated_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    evaluated_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_eval_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_allocations (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    evaluation_id        UUID NOT NULL,
    document_type        VARCHAR(40) NOT NULL,
    document_id          UUID NOT NULL,
    line_no              INT NOT NULL,
    product_id           UUID NOT NULL,
    promotion_version_id UUID NOT NULL,
    allocated_discount   NUMERIC(18,4) NOT NULL DEFAULT 0,
    bonus_qty            NUMERIC(18,6) NOT NULL DEFAULT 0,
    reward_product_id    UUID,
    trace_hash           CHAR(64) NOT NULL,
    FOREIGN KEY (tenant_id, evaluation_id) REFERENCES promotion.promotion_evaluations(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_promo_res_budget ON promotion.promotion_usage_reservations (tenant_id, budget_id, status);
CREATE INDEX IF NOT EXISTS idx_promo_eval_lookup ON promotion.promotion_evaluations (tenant_id, evaluated_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_promo_alloc_doc ON promotion.promotion_allocations (tenant_id, document_id, line_no);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'promotion_budgets', 'promotion_usage_reservations',
        'promotion_evaluations', 'promotion_allocations'
    ]
    LOOP
        EXECUTE format('ALTER TABLE promotion.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE promotion.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_promotion_%I_tenant ON promotion.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_promotion_%I_tenant ON promotion.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;

-- =========================================================================
-- MIGRATION 35: promotion 003 (offline_packages, offline_assignments, rule_compatibility)
-- =========================================================================
-- NERP Enterprise V3 — Wave DPE-7 (NERP-DPE-V3 / ADR-032):
-- HMAC-SHA256 Signed SFA Offline Promotion Packages, Assignments & Compatibility Matrix
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS promotion.promotion_offline_packages (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version        VARCHAR(40) NOT NULL,
    schema_version VARCHAR(20) NOT NULL DEFAULT '3.0',
    valid_from_utc TIMESTAMPTZ NOT NULL,
    valid_to_utc   TIMESTAMPTZ NOT NULL,
    content_hash   CHAR(64) NOT NULL,
    signature_ref  VARCHAR(128) NOT NULL,
    payload_json   JSONB NOT NULL DEFAULT '{}'::jsonb,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_offpkg_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT ck_promo_offpkg_dates CHECK (valid_to_utc > valid_from_utc)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_offline_assignments (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    package_id      UUID NOT NULL,
    scope_type      VARCHAR(32) NOT NULL,
    scope_id        UUID NOT NULL,
    assigned_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    assigned_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, package_id) REFERENCES promotion.promotion_offline_packages(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_rule_compatibility (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    rule_type         VARCHAR(40) NOT NULL,
    rule_version      VARCHAR(20) NOT NULL DEFAULT '1.0',
    offline_supported BOOLEAN NOT NULL DEFAULT TRUE,
    limitation_code   VARCHAR(64),
    CONSTRAINT uq_promo_compat UNIQUE (tenant_id, rule_type, rule_version)
);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'promotion_offline_packages', 'promotion_offline_assignments', 'promotion_rule_compatibility'
    ]
    LOOP
        EXECUTE format('ALTER TABLE promotion.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE promotion.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_promotion_%I_tenant ON promotion.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_promotion_%I_tenant ON promotion.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;

-- =========================================================================
-- MIGRATION 36: sales 002 (sales_carts, sales_cart_lines, sales_commercial_snapshots, lines, overrides, return_links)
-- =========================================================================
-- NERP Enterprise V3 — Waves SPI-1..SPI-6 (NERP-SPI-V3 / ADR-033):
-- Sales Commercial Carts, Immutable Commercial Snapshots & Lines, Governed Overrides & Return Lineage
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE SCHEMA IF NOT EXISTS sales;

CREATE TABLE IF NOT EXISTS sales.sales_carts (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    legal_entity_id         UUID NOT NULL,
    branch_id               UUID NOT NULL,
    customer_id             UUID,
    sales_channel           VARCHAR(32) NOT NULL DEFAULT 'DESKTOP',
    currency_code           CHAR(3) NOT NULL DEFAULT 'IDR',
    contract_id             UUID,
    transaction_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    cart_revision           INT NOT NULL DEFAULT 1,
    status                  VARCHAR(32) NOT NULL DEFAULT 'Draft',
    last_evaluation_id      UUID,
    last_evaluated_revision INT,
    last_input_hash         CHAR(64),
    last_result_hash        CHAR(64),
    version                 BIGINT NOT NULL DEFAULT 0,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by              VARCHAR(128) NOT NULL,
    updated_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by              VARCHAR(128) NOT NULL,
    CONSTRAINT uq_sales_cart_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_cart_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    cart_id             UUID NOT NULL,
    line_no             INT NOT NULL,
    product_id          UUID NOT NULL,
    uom_id              UUID NOT NULL,
    quantity            NUMERIC(18,6) NOT NULL,
    override_unit_price NUMERIC(18,4),
    notes               TEXT,
    CONSTRAINT uq_sales_cart_line_no UNIQUE (tenant_id, cart_id, line_no),
    CONSTRAINT ck_sales_cart_line_qty CHECK (quantity > 0),
    FOREIGN KEY (tenant_id, cart_id) REFERENCES sales.sales_carts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_commercial_snapshots (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    cart_id         UUID NOT NULL,
    document_type   VARCHAR(40) NOT NULL,
    document_id     UUID NOT NULL,
    document_status VARCHAR(32) NOT NULL DEFAULT 'Submitted',
    cart_revision   INT NOT NULL,
    idempotency_key VARCHAR(128) NOT NULL,
    input_hash      CHAR(64) NOT NULL,
    result_hash     CHAR(64) NOT NULL,
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    gross_subtotal  NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_discount  NUMERIC(18,4) NOT NULL DEFAULT 0,
    taxable_base    NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_tax       NUMERIC(18,4) NOT NULL DEFAULT 0,
    net_payable     NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bonus_qty NUMERIC(18,6) NOT NULL DEFAULT 0,
    is_locked       BOOLEAN NOT NULL DEFAULT FALSE,
    locked_at_utc   TIMESTAMPTZ,
    trace_json      JSONB NOT NULL DEFAULT '[]'::jsonb,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_sales_snap_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_sales_snap_idem UNIQUE (tenant_id, idempotency_key),
    FOREIGN KEY (tenant_id, cart_id) REFERENCES sales.sales_carts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_commercial_snapshot_lines (
    id                    UUID PRIMARY KEY,
    tenant_id             UUID NOT NULL,
    snapshot_id           UUID NOT NULL,
    line_no               INT NOT NULL,
    product_id            UUID NOT NULL,
    uom_id                UUID NOT NULL,
    quantity              NUMERIC(18,6) NOT NULL,
    conversion_factor     NUMERIC(18,6) NOT NULL DEFAULT 1,
    base_unit_price       NUMERIC(18,4) NOT NULL,
    price_source_type     VARCHAR(40) NOT NULL,
    price_list_id         UUID,
    price_list_version_no INT,
    gross_amount          NUMERIC(18,4) NOT NULL DEFAULT 0,
    allocated_discount    NUMERIC(18,4) NOT NULL DEFAULT 0,
    net_before_tax        NUMERIC(18,4) NOT NULL DEFAULT 0,
    tax_rate_percent      NUMERIC(9,4) NOT NULL DEFAULT 0,
    tax_amount            NUMERIC(18,4) NOT NULL DEFAULT 0,
    line_net_payable      NUMERIC(18,4) NOT NULL DEFAULT 0,
    bonus_qty             NUMERIC(18,6) NOT NULL DEFAULT 0,
    reward_product_id     UUID,
    applied_promo_codes   TEXT NOT NULL DEFAULT '',
    FOREIGN KEY (tenant_id, snapshot_id) REFERENCES sales.sales_commercial_snapshots(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_commercial_overrides (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    snapshot_id      UUID NOT NULL,
    line_no          INT NOT NULL,
    override_type    VARCHAR(32) NOT NULL,
    original_amount  NUMERIC(18,4) NOT NULL,
    requested_amount NUMERIC(18,4) NOT NULL,
    reason_code      VARCHAR(64) NOT NULL,
    comment          TEXT,
    status           VARCHAR(32) NOT NULL DEFAULT 'Pending',
    requested_by     VARCHAR(128) NOT NULL,
    reviewed_by      VARCHAR(128),
    decided_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    FOREIGN KEY (tenant_id, snapshot_id) REFERENCES sales.sales_commercial_snapshots(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_return_commercial_links (
    id                             UUID PRIMARY KEY,
    tenant_id                      UUID NOT NULL,
    return_document_id             UUID NOT NULL,
    original_snapshot_id           UUID NOT NULL,
    original_line_no               INT NOT NULL,
    returned_qty                   NUMERIC(18,6) NOT NULL,
    proportional_discount_reversal NUMERIC(18,4) NOT NULL DEFAULT 0,
    proportional_tax_reversal      NUMERIC(18,4) NOT NULL DEFAULT 0,
    proportional_net_credit        NUMERIC(18,4) NOT NULL DEFAULT 0,
    created_at_utc                 TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by                     VARCHAR(128) NOT NULL,
    CONSTRAINT ck_sales_ret_qty CHECK (returned_qty > 0),
    FOREIGN KEY (tenant_id, original_snapshot_id) REFERENCES sales.sales_commercial_snapshots(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_sales_snap_doc ON sales.sales_commercial_snapshots (tenant_id, document_id);
CREATE INDEX IF NOT EXISTS idx_sales_snap_lines ON sales.sales_commercial_snapshot_lines (tenant_id, snapshot_id, line_no);
CREATE INDEX IF NOT EXISTS idx_sales_ret_link ON sales.sales_return_commercial_links (tenant_id, original_snapshot_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'sales_carts', 'sales_cart_lines',
        'sales_commercial_snapshots', 'sales_commercial_snapshot_lines',
        'sales_commercial_overrides', 'sales_return_commercial_links'
    ]
    LOOP
        EXECUTE format('ALTER TABLE sales.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE sales.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_sales_%I_tenant ON sales.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_sales_%I_tenant ON sales.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
