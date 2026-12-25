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
