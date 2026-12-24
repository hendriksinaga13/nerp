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
