-- NERP Enterprise V3 — Wave PE-4/PE-5 (NERP-PRICING-ENGINE-V3 / ADR-031):
-- Evaluation Audit Trace, Candidate Decisions, Signed Offline Rule Packages & Compatibility
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS pricing.pricing_evaluations (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    context_hash     CHAR(64) NOT NULL,
    policy_version_id UUID,
    result_status    VARCHAR(32) NOT NULL,
    error_code       VARCHAR(64),
    currency_code    CHAR(3) NOT NULL DEFAULT 'IDR',
    unit_price       NUMERIC(18,4),
    net_amount       NUMERIC(18,4),
    correlation_id   VARCHAR(128),
    evaluated_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    evaluated_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_prc_eval_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_evaluation_candidates (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    evaluation_id   UUID NOT NULL,
    source_type     VARCHAR(32) NOT NULL,
    source_id       UUID NOT NULL,
    candidate_price NUMERIC(18,4) NOT NULL,
    priority        INT NOT NULL,
    decision        VARCHAR(20) NOT NULL,
    reason_code     VARCHAR(64) NOT NULL,
    FOREIGN KEY (tenant_id, evaluation_id) REFERENCES pricing.pricing_evaluations(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.offline_rule_packages (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version        VARCHAR(40) NOT NULL,
    schema_version VARCHAR(20) NOT NULL DEFAULT '3.4',
    valid_from_utc TIMESTAMPTZ NOT NULL,
    valid_to_utc   TIMESTAMPTZ NOT NULL,
    content_hash   CHAR(64) NOT NULL,
    signature_ref  VARCHAR(128) NOT NULL,
    payload_json   JSONB NOT NULL DEFAULT '{}'::jsonb,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_prc_offpkg_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT ck_prc_offpkg_dates CHECK (valid_to_utc > valid_from_utc)
);

CREATE TABLE IF NOT EXISTS pricing.offline_package_assignments (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    package_id      UUID NOT NULL,
    scope_type      VARCHAR(32) NOT NULL,
    scope_id        UUID NOT NULL,
    assigned_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    assigned_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, package_id) REFERENCES pricing.offline_rule_packages(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_rule_compatibility (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    rule_type         VARCHAR(40) NOT NULL,
    rule_version      VARCHAR(20) NOT NULL DEFAULT '1.0',
    offline_supported BOOLEAN NOT NULL DEFAULT TRUE,
    limitation_code   VARCHAR(64),
    CONSTRAINT uq_prc_compat UNIQUE (tenant_id, rule_type, rule_version)
);

CREATE INDEX IF NOT EXISTS idx_prc_eval_lookup ON pricing.pricing_evaluations (tenant_id, evaluated_at_utc DESC);
CREATE INDEX IF NOT EXISTS idx_prc_eval_cand ON pricing.pricing_evaluation_candidates (tenant_id, evaluation_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'pricing_evaluations', 'pricing_evaluation_candidates',
        'offline_rule_packages', 'offline_package_assignments', 'pricing_rule_compatibility'
    ]
    LOOP
        EXECUTE format('ALTER TABLE pricing.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE pricing.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_pricing_%I_tenant ON pricing.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_pricing_%I_tenant ON pricing.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
