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
