-- Phase 10: Indonesia Tax/Compliance & Promotions Engine Schema with Fail-Closed RLS (ADR-015)

CREATE SCHEMA IF NOT EXISTS compliance_promo;

CREATE TABLE IF NOT EXISTS compliance_promo.tax_rules (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    code                    VARCHAR(64) NOT NULL,
    name                    VARCHAR(160) NOT NULL,
    tax_type                VARCHAR(32) NOT NULL, -- PpnStandard, PpnDppNilaiLain, Pph22, Pph23
    rate_percent            NUMERIC(9, 4) NOT NULL,
    dpp_factor_numerator    NUMERIC(9, 4) NOT NULL DEFAULT 1,
    dpp_factor_denominator  NUMERIC(9, 4) NOT NULL DEFAULT 1,
    effective_from_utc      TIMESTAMPTZ NOT NULL,
    effective_to_utc        TIMESTAMPTZ NULL,
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, code, effective_from_utc)
);

CREATE TABLE IF NOT EXISTS compliance_promo.tax_invoices (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    nsfp_number             VARCHAR(64) NOT NULL,
    source_invoice_number   VARCHAR(64) NOT NULL,
    seller_npwp             VARCHAR(32) NOT NULL,
    buyer_npwp              VARCHAR(32) NOT NULL,
    buyer_name              VARCHAR(200) NOT NULL,
    transaction_date_utc    TIMESTAMPTZ NOT NULL,
    currency_code           VARCHAR(3) NOT NULL DEFAULT 'IDR',
    tax_base_amount         NUMERIC(18, 2) NOT NULL,
    dpp_nilai_lain_amount   NUMERIC(18, 2) NOT NULL,
    ppn_rate_percent        NUMERIC(9, 4) NOT NULL,
    ppn_amount              NUMERIC(18, 2) NOT NULL,
    pph_code                VARCHAR(32) NULL,
    pph_amount              NUMERIC(18, 2) NOT NULL DEFAULT 0,
    total_payable_amount    NUMERIC(18, 2) NOT NULL,
    status                  VARCHAR(32) NOT NULL DEFAULT 'Issued',
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, nsfp_number)
);

CREATE TABLE IF NOT EXISTS compliance_promo.promotion_rules (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    code                    VARCHAR(64) NOT NULL,
    name                    VARCHAR(160) NOT NULL,
    promo_type              VARCHAR(32) NOT NULL, -- Percentage, FixedAmount, BuyXGetY
    priority                INT NOT NULL DEFAULT 100,
    is_stackable            BOOLEAN NOT NULL DEFAULT FALSE,
    discount_value          NUMERIC(18, 4) NOT NULL DEFAULT 0,
    buy_quantity            INT NOT NULL DEFAULT 0,
    free_quantity           INT NOT NULL DEFAULT 0,
    min_order_amount        NUMERIC(18, 2) NOT NULL DEFAULT 0,
    budget_cap              NUMERIC(18, 2) NOT NULL,
    budget_used             NUMERIC(18, 2) NOT NULL DEFAULT 0,
    effective_from_utc      TIMESTAMPTZ NOT NULL,
    effective_to_utc        TIMESTAMPTZ NOT NULL,
    is_active               BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, code),
    CONSTRAINT chk_promo_budget CHECK (budget_used >= 0 AND budget_used <= budget_cap)
);

-- Fail-closed Row-Level Security
ALTER TABLE compliance_promo.tax_rules ENABLE ROW LEVEL SECURITY;
ALTER TABLE compliance_promo.tax_rules FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_tax_rules ON compliance_promo.tax_rules;
CREATE POLICY tenant_isolation_tax_rules ON compliance_promo.tax_rules
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE compliance_promo.tax_invoices ENABLE ROW LEVEL SECURITY;
ALTER TABLE compliance_promo.tax_invoices FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_tax_invoices ON compliance_promo.tax_invoices;
CREATE POLICY tenant_isolation_tax_invoices ON compliance_promo.tax_invoices
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE compliance_promo.promotion_rules ENABLE ROW LEVEL SECURITY;
ALTER TABLE compliance_promo.promotion_rules FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_promotion_rules ON compliance_promo.promotion_rules;
CREATE POLICY tenant_isolation_promotion_rules ON compliance_promo.promotion_rules
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);
