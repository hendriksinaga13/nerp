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
