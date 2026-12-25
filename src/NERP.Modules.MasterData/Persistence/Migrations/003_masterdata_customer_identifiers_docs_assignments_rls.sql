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
