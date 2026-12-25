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
