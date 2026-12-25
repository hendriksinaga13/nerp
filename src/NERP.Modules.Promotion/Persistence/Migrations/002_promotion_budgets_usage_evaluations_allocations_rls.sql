-- NERP Enterprise V3 — Waves DPE-3..6 (NERP-DPE-V3 / ADR-032):
-- Budgets, Concurrency-Safe Idempotent Usage Reservations, Evaluation Audit & Pro-Rata Allocations
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS promotion.promotion_budgets (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    promotion_id            UUID NOT NULL,
    max_budget_amount       NUMERIC(18,4),
    reserved_budget_amount  NUMERIC(18,4) NOT NULL DEFAULT 0,
    consumed_budget_amount  NUMERIC(18,4) NOT NULL DEFAULT 0,
    max_redemptions         INT,
    reserved_redemptions    INT NOT NULL DEFAULT 0,
    consumed_redemptions    INT NOT NULL DEFAULT 0,
    per_customer_limit      INT,
    updated_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_promo_bgt_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_bgt_promo UNIQUE (tenant_id, promotion_id),
    FOREIGN KEY (tenant_id, promotion_id) REFERENCES promotion.promotions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_usage_reservations (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    budget_id       UUID NOT NULL,
    idempotency_key VARCHAR(128) NOT NULL,
    document_id     UUID NOT NULL,
    customer_id     UUID,
    status          VARCHAR(32) NOT NULL DEFAULT 'Reserved',
    reserved_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    reserved_qty    INT NOT NULL DEFAULT 1,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_promo_res_idem UNIQUE (tenant_id, idempotency_key),
    FOREIGN KEY (tenant_id, budget_id) REFERENCES promotion.promotion_budgets(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_evaluations (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    context_hash     CHAR(64) NOT NULL,
    result_status    VARCHAR(32) NOT NULL,
    error_code       VARCHAR(64),
    currency_code    CHAR(3) NOT NULL DEFAULT 'IDR',
    total_discount   NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bonus_qty  NUMERIC(18,6) NOT NULL DEFAULT 0,
    correlation_id   VARCHAR(128),
    evaluated_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    evaluated_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_eval_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_allocations (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    evaluation_id        UUID NOT NULL,
    document_type        VARCHAR(40) NOT NULL,
    document_id          UUID NOT NULL,
    line_no              INT NOT NULL,
    product_id           UUID NOT NULL,
    promotion_version_id UUID NOT NULL,
    allocated_discount   NUMERIC(18,4) NOT NULL DEFAULT 0,
    bonus_qty            NUMERIC(18,6) NOT NULL DEFAULT 0,
    reward_product_id    UUID,
    trace_hash           CHAR(64) NOT NULL,
    FOREIGN KEY (tenant_id, evaluation_id) REFERENCES promotion.promotion_evaluations(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_promo_res_budget ON promotion.promotion_usage_reservations (tenant_id, budget_id, status);
CREATE INDEX IF NOT EXISTS idx_promo_eval_lookup ON promotion.promotion_evaluations (tenant_id, evaluated_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_promo_alloc_doc ON promotion.promotion_allocations (tenant_id, document_id, line_no);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'promotion_budgets', 'promotion_usage_reservations',
        'promotion_evaluations', 'promotion_allocations'
    ]
    LOOP
        EXECUTE format('ALTER TABLE promotion.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE promotion.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_promotion_%I_tenant ON promotion.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_promotion_%I_tenant ON promotion.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
