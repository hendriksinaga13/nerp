-- NERP Enterprise V3 — Wave PE-2/PE-3 (NERP-PRICING-ENGINE-V3 / ADR-031):
-- Pricing Policies, Rules, Rounding Policies & Immutable Publications
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS pricing.pricing_policies (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    code             VARCHAR(64) NOT NULL,
    name             VARCHAR(180) NOT NULL,
    version_no       INT NOT NULL DEFAULT 1 CHECK (version_no >= 1),
    status           VARCHAR(20) NOT NULL DEFAULT 'Draft',
    effective_from   TIMESTAMPTZ NOT NULL,
    effective_to     TIMESTAMPTZ,
    published_at_utc TIMESTAMPTZ,
    published_by     VARCHAR(128),
    CONSTRAINT uq_prc_pol_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_prc_pol_code_ver UNIQUE (tenant_id, code, version_no),
    CONSTRAINT ck_prc_pol_dates CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_policy_rules (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    policy_id      UUID NOT NULL,
    rule_code      VARCHAR(64) NOT NULL,
    priority       INT NOT NULL DEFAULT 10,
    condition_type VARCHAR(40) NOT NULL,
    action_type    VARCHAR(40) NOT NULL,
    config_json    JSONB NOT NULL DEFAULT '{}'::jsonb,
    FOREIGN KEY (tenant_id, policy_id) REFERENCES pricing.pricing_policies(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS pricing.rounding_policies (
    id            UUID PRIMARY KEY,
    tenant_id     UUID NOT NULL,
    currency_code CHAR(3) NOT NULL DEFAULT 'IDR',
    scale         INT NOT NULL DEFAULT 0 CHECK (scale >= 0 AND scale <= 6),
    rounding_mode VARCHAR(32) NOT NULL DEFAULT 'AwayFromZero',
    scope         VARCHAR(32) NOT NULL DEFAULT 'LINE',
    is_active     BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_prc_round_curr_scope UNIQUE (tenant_id, currency_code, scope)
);

CREATE TABLE IF NOT EXISTS pricing.pricing_publications (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    aggregate_type   VARCHAR(40) NOT NULL,
    aggregate_id     UUID NOT NULL,
    version_id       UUID NOT NULL,
    content_hash     CHAR(64) NOT NULL,
    published_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actor_id         VARCHAR(128) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_prc_pub_lookup ON pricing.pricing_publications (tenant_id, aggregate_type, aggregate_id, published_at_utc DESC);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'pricing_policies', 'pricing_policy_rules',
        'rounding_policies', 'pricing_publications'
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
