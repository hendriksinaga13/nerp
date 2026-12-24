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
