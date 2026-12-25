-- NERP Enterprise V3 — Wave FIN-3: Fixed Assets (PSAK 16), Monthly Depreciation, Budgeting & Period/Year-End Closing
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, NUMERIC(18,4) & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS finance.asset_categories (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    legal_entity_id         UUID NOT NULL,
    code                    VARCHAR(32) NOT NULL,
    name                    VARCHAR(160) NOT NULL,
    depreciation_method     VARCHAR(24) NOT NULL DEFAULT 'StraightLine',
    useful_life_months      INT NOT NULL CHECK (useful_life_months > 0),
    asset_account_id        UUID NOT NULL,
    accum_depr_account_id   UUID NOT NULL,
    depr_expense_account_id UUID NOT NULL,
    CONSTRAINT uq_fin_asset_cat_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_asset_cat_code UNIQUE (tenant_id, legal_entity_id, code),
    FOREIGN KEY (tenant_id, asset_account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, accum_depr_account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, depr_expense_account_id) REFERENCES finance.accounts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.fixed_assets (
    id                       UUID PRIMARY KEY,
    tenant_id                UUID NOT NULL,
    legal_entity_id          UUID NOT NULL,
    category_id              UUID NOT NULL,
    branch_id                UUID,
    cost_center_id           UUID,
    asset_code               VARCHAR(64) NOT NULL,
    name                     VARCHAR(200) NOT NULL,
    acquisition_date         DATE NOT NULL,
    acquisition_cost         NUMERIC(18,4) NOT NULL CHECK (acquisition_cost > 0),
    salvage_value            NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (salvage_value >= 0),
    accumulated_depreciation NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (accumulated_depreciation >= 0),
    status                   VARCHAR(24) NOT NULL DEFAULT 'Active',
    version                  BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_fin_fa_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_fa_code UNIQUE (tenant_id, legal_entity_id, asset_code),
    CONSTRAINT ck_fin_fa_salvage CHECK (salvage_value <= acquisition_cost),
    FOREIGN KEY (tenant_id, category_id) REFERENCES finance.asset_categories(tenant_id, id),
    FOREIGN KEY (tenant_id, cost_center_id) REFERENCES finance.cost_centers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.asset_depreciation_schedules (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    fixed_asset_id       UUID NOT NULL,
    fiscal_period_id     UUID NOT NULL,
    depreciation_amount  NUMERIC(18,4) NOT NULL CHECK (depreciation_amount >= 0),
    ending_book_value    NUMERIC(18,4) NOT NULL CHECK (ending_book_value >= 0),
    status               VARCHAR(16) NOT NULL DEFAULT 'Posted',
    journal_entry_id     UUID,
    posted_at_utc        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_fa_depr_period UNIQUE (tenant_id, fixed_asset_id, fiscal_period_id),
    FOREIGN KEY (tenant_id, fixed_asset_id) REFERENCES finance.fixed_assets(tenant_id, id),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id),
    FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.budgets (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    fiscal_year     INT NOT NULL,
    code            VARCHAR(64) NOT NULL,
    name            VARCHAR(200) NOT NULL,
    status          VARCHAR(16) NOT NULL DEFAULT 'Draft',
    created_by      VARCHAR(128) NOT NULL,
    approved_by     VARCHAR(128),
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_budget_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_budget_code UNIQUE (tenant_id, legal_entity_id, fiscal_year, code),
    CONSTRAINT ck_fin_budget_sod CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE IF NOT EXISTS finance.budget_lines (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    budget_id         UUID NOT NULL,
    account_id        UUID NOT NULL,
    cost_center_id    UUID,
    fiscal_period_id  UUID NOT NULL,
    branch_id         UUID,
    budget_amount     NUMERIC(18,4) NOT NULL CHECK (budget_amount >= 0),
    encumbered_amount NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (encumbered_amount >= 0),
    actual_amount     NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (actual_amount >= 0),
    FOREIGN KEY (tenant_id, budget_id) REFERENCES finance.budgets(tenant_id, id),
    FOREIGN KEY (tenant_id, account_id) REFERENCES finance.accounts(tenant_id, id),
    FOREIGN KEY (tenant_id, cost_center_id) REFERENCES finance.cost_centers(tenant_id, id),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS finance.period_closing_checklists (
    id                         UUID PRIMARY KEY,
    tenant_id                  UUID NOT NULL,
    legal_entity_id            UUID NOT NULL,
    fiscal_period_id           UUID NOT NULL,
    subledger_reconciled       BOOLEAN NOT NULL DEFAULT FALSE,
    bank_reconciled            BOOLEAN NOT NULL DEFAULT FALSE,
    depreciation_posted        BOOLEAN NOT NULL DEFAULT FALSE,
    fx_revalued                BOOLEAN NOT NULL DEFAULT FALSE,
    closing_journal_entry_id   UUID,
    financial_statement_sha256 CHAR(64) NOT NULL,
    closed_by                  VARCHAR(128) NOT NULL,
    closed_at_utc              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_fin_closing_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_fin_closing_period UNIQUE (tenant_id, legal_entity_id, fiscal_period_id),
    FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods(tenant_id, id),
    FOREIGN KEY (tenant_id, closing_journal_entry_id) REFERENCES finance.journal_entries(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_fin_fa_le ON finance.fixed_assets (tenant_id, legal_entity_id, status);
CREATE INDEX IF NOT EXISTS idx_fin_budget_lines_lookup ON finance.budget_lines (tenant_id, budget_id, account_id, fiscal_period_id);
CREATE INDEX IF NOT EXISTS idx_fin_closing_le ON finance.period_closing_checklists (tenant_id, legal_entity_id, fiscal_period_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'asset_categories', 'fixed_assets', 'asset_depreciation_schedules',
        'budgets', 'budget_lines', 'period_closing_checklists'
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
