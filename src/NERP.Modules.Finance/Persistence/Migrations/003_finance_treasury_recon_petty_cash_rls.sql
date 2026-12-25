-- NERP Enterprise V3 — Wave FIN-2: Treasury — Bank Statements, 1-to-1 Bank Reconciliation, Cash Transfers & Petty Cash SoD
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, NUMERIC(18,4)/(18,8) & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS finance.bank_statements (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    legal_entity_id      UUID NOT NULL,
    cash_bank_account_id UUID NOT NULL,
    statement_no         VARCHAR(64) NOT NULL,
    period_start         DATE NOT NULL,
    period_end           DATE NOT NULL,
    opening_balance      NUMERIC(18,4) NOT NULL,
    closing_balance      NUMERIC(18,4) NOT NULL,
    status               VARCHAR(16) NOT NULL DEFAULT 'Imported',
    imported_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_bank_stmt_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_bank_stmt_no UNIQUE (tenant_id, legal_entity_id, statement_no),
    CONSTRAINT ck_fin_bank_stmt_dates CHECK (period_end >= period_start),
    FOREIGN KEY (tenant_id, cash_bank_account_id) REFERENCES finance.cash_bank_accounts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.bank_statement_lines (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    bank_statement_id       UUID NOT NULL,
    value_date              DATE NOT NULL,
    reference_no            VARCHAR(128) NOT NULL,
    description             TEXT NOT NULL,
    amount                  NUMERIC(18,4) NOT NULL,
    match_status            VARCHAR(16) NOT NULL DEFAULT 'Unmatched',
    matched_journal_line_id UUID,
    FOREIGN KEY (tenant_id, bank_statement_id) REFERENCES finance.bank_statements(tenant_id, id),
    FOREIGN KEY (tenant_id, matched_journal_line_id) REFERENCES finance.journal_lines(tenant_id, id)
);

-- Strict 1-to-1 bank reconciliation guard: 1 GL journal line cannot match 2 bank statement lines
CREATE UNIQUE INDEX IF NOT EXISTS uq_fin_bsl_matched_jl
    ON finance.bank_statement_lines (tenant_id, matched_journal_line_id)
    WHERE matched_journal_line_id IS NOT NULL;

CREATE TABLE IF NOT EXISTS finance.cash_transfers (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    legal_entity_id   UUID NOT NULL,
    transfer_no       VARCHAR(64) NOT NULL,
    from_cash_bank_id UUID NOT NULL,
    to_cash_bank_id   UUID NOT NULL,
    source_amount     NUMERIC(18,4) NOT NULL CHECK (source_amount > 0),
    target_amount     NUMERIC(18,4) NOT NULL CHECK (target_amount > 0),
    fx_rate           NUMERIC(18,8) NOT NULL CHECK (fx_rate > 0),
    journal_entry_id  UUID NOT NULL,
    status            VARCHAR(16) NOT NULL DEFAULT 'Posted',
    idempotency_key   VARCHAR(128) NOT NULL,
    created_by        VARCHAR(128) NOT NULL,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_cash_xfer_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_cash_xfer_no UNIQUE (tenant_id, legal_entity_id, transfer_no),
    CONSTRAINT uq_fin_cash_xfer_idem UNIQUE (tenant_id, idempotency_key),
    CONSTRAINT ck_fin_cash_xfer_diff CHECK (from_cash_bank_id <> to_cash_bank_id),
    FOREIGN KEY (tenant_id, from_cash_bank_id) REFERENCES finance.cash_bank_accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, to_cash_bank_id) REFERENCES finance.cash_bank_accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.petty_cash_vouchers (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    legal_entity_id      UUID NOT NULL,
    cash_bank_account_id UUID NOT NULL,
    expense_account_id   UUID NOT NULL,
    cost_center_id       UUID,
    voucher_no           VARCHAR(64) NOT NULL,
    voucher_date         DATE NOT NULL,
    amount               NUMERIC(18,4) NOT NULL CHECK (amount > 0),
    description          TEXT NOT NULL,
    status               VARCHAR(16) NOT NULL DEFAULT 'Draft',
    journal_entry_id     UUID,
    requested_by         VARCHAR(128) NOT NULL,
    approved_by          VARCHAR(128),
    created_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_petty_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_petty_no UNIQUE (tenant_id, legal_entity_id, voucher_no),
    CONSTRAINT ck_fin_petty_sod CHECK (approved_by IS NULL OR approved_by <> requested_by),
    FOREIGN KEY (tenant_id, cash_bank_account_id) REFERENCES finance.cash_bank_accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, expense_account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, cost_center_id) REFERENCES finance.cost_centers(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_fin_bs_le ON finance.bank_statements (tenant_id, legal_entity_id, cash_bank_account_id);
CREATE INDEX IF NOT EXISTS idx_fin_bsl_stmt ON finance.bank_statement_lines (tenant_id, bank_statement_id);
CREATE INDEX IF NOT EXISTS idx_fin_petty_le ON finance.petty_cash_vouchers (tenant_id, legal_entity_id, status);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['bank_statements', 'bank_statement_lines', 'cash_transfers', 'petty_cash_vouchers']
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
