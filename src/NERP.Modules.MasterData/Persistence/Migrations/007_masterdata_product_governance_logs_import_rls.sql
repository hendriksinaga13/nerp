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
