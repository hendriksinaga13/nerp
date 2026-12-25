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
