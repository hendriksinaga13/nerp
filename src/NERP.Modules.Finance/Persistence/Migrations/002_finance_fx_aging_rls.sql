-- NERP Enterprise V3 — Wave FIN-1: Multi-Currency Exchange Rates, FX Revaluation (PSAK 10) & AR/AP Due Date
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, NUMERIC(18,8)/(18,4) & Universal FORCE RLS

ALTER TABLE finance.subledger_documents ADD COLUMN IF NOT EXISTS due_date DATE;

-- Ensure composite tenant-scoped UNIQUE(tenant_id, id) on parent finance tables for composite FKs
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['accounts', 'cost_centers', 'fiscal_periods', 'journal_entries', 'journal_lines', 'cash_bank_accounts']
    LOOP
        BEGIN
            EXECUTE format('ALTER TABLE finance.%I ADD CONSTRAINT uq_fin_%I_tid_id UNIQUE (tenant_id, id);', tbl, tbl);
        EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
        END;
    END LOOP;
END $$;

CREATE TABLE IF NOT EXISTS finance.exchange_rates (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    from_currency   CHAR(3) NOT NULL,
    to_currency     CHAR(3) NOT NULL,
    rate_type       VARCHAR(16) NOT NULL,
    effective_date  DATE NOT NULL,
    rate            NUMERIC(18,8) NOT NULL CHECK (rate > 0),
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_fx_rate UNIQUE (tenant_id, from_currency, to_currency, rate_type, effective_date),
    CONSTRAINT ck_fin_fx_diff_currency CHECK (from_currency <> to_currency)
);

CREATE TABLE IF NOT EXISTS finance.fx_revaluation_runs (
    id                          UUID PRIMARY KEY,
    tenant_id                   UUID NOT NULL,
    legal_entity_id             UUID NOT NULL,
    fiscal_period_id            UUID NOT NULL,
    target_currency             CHAR(3) NOT NULL,
    closing_rate                NUMERIC(18,8) NOT NULL CHECK (closing_rate > 0),
    total_unrealized_gain_loss  NUMERIC(18,4) NOT NULL,
    journal_entry_id            UUID,
    executed_by                 VARCHAR(128) NOT NULL,
    executed_at_utc             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_fx_reval_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_fx_reval_period UNIQUE (tenant_id, legal_entity_id, fiscal_period_id, target_currency),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_fin_fx_rates_lookup ON finance.exchange_rates (tenant_id, from_currency, to_currency, rate_type, effective_date DESC);
CREATE INDEX IF NOT EXISTS idx_fin_fx_reval_le ON finance.fx_revaluation_runs (tenant_id, legal_entity_id, fiscal_period_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['exchange_rates', 'fx_revaluation_runs']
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
