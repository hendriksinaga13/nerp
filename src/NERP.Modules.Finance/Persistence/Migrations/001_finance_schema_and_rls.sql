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
