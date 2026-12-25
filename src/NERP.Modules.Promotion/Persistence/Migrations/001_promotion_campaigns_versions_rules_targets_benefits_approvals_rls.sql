-- NERP Enterprise V3 — Waves DPE-1..2 (NERP-DPE-V3 / ADR-032):
-- Schema promotion.* (15th PG16 Schema): Campaigns, Promotions, Immutable Versions, Rules, Targets, Benefits & Approvals
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE SCHEMA IF NOT EXISTS promotion;

CREATE TABLE IF NOT EXISTS promotion.campaigns (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    code              VARCHAR(64) NOT NULL,
    name              VARCHAR(200) NOT NULL,
    owner_name        VARCHAR(128) NOT NULL,
    objective         TEXT,
    cost_center_ref   VARCHAR(64),
    business_timezone VARCHAR(64) NOT NULL DEFAULT 'Asia/Jakarta',
    status            VARCHAR(32) NOT NULL DEFAULT 'Active',
    effective_from    TIMESTAMPTZ NOT NULL,
    effective_to      TIMESTAMPTZ,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    updated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_camp_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_camp_code UNIQUE (tenant_id, code),
    CONSTRAINT ck_promo_camp_dates CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE TABLE IF NOT EXISTS promotion.promotions (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    campaign_id       UUID NOT NULL,
    code              VARCHAR(64) NOT NULL,
    name              VARCHAR(200) NOT NULL,
    promotion_type    VARCHAR(40) NOT NULL,
    priority          INT NOT NULL DEFAULT 10,
    exclusivity_group VARCHAR(64) NOT NULL DEFAULT 'DEFAULT',
    is_stackable      BOOLEAN NOT NULL DEFAULT FALSE,
    status            VARCHAR(32) NOT NULL DEFAULT 'Draft',
    effective_from    TIMESTAMPTZ NOT NULL,
    effective_to      TIMESTAMPTZ,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    updated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_hdr_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_hdr_code UNIQUE (tenant_id, code),
    CONSTRAINT ck_promo_hdr_dates CHECK (effective_to IS NULL OR effective_to > effective_from),
    FOREIGN KEY (tenant_id, campaign_id) REFERENCES promotion.campaigns(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_versions (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    promotion_id     UUID NOT NULL,
    version_no       INT NOT NULL,
    status           VARCHAR(32) NOT NULL DEFAULT 'Draft',
    published_at_utc TIMESTAMPTZ,
    published_by     VARCHAR(128),
    content_hash     CHAR(64),
    created_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_ver_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_promo_ver_no UNIQUE (tenant_id, promotion_id, version_no),
    FOREIGN KEY (tenant_id, promotion_id) REFERENCES promotion.promotions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_rules (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version_id     UUID NOT NULL,
    rule_code      VARCHAR(64) NOT NULL,
    rule_type      VARCHAR(40) NOT NULL,
    schema_version VARCHAR(20) NOT NULL DEFAULT '1.0',
    priority       INT NOT NULL DEFAULT 10,
    condition_json JSONB NOT NULL DEFAULT '{}'::jsonb,
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_targets (
    id           UUID PRIMARY KEY,
    tenant_id    UUID NOT NULL,
    version_id   UUID NOT NULL,
    target_type  VARCHAR(40) NOT NULL,
    target_id    UUID,
    target_code  VARCHAR(64),
    is_exclusion BOOLEAN NOT NULL DEFAULT FALSE,
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_benefits (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    version_id        UUID NOT NULL,
    benefit_type      VARCHAR(40) NOT NULL,
    discount_percent  NUMERIC(9,4),
    discount_amount   NUMERIC(18,4),
    min_qty           NUMERIC(18,6),
    min_amount        NUMERIC(18,4),
    buy_qty           INT,
    free_qty          INT,
    reward_product_id UUID,
    reward_uom_id     UUID,
    max_discount_cap  NUMERIC(18,4),
    bundle_price      NUMERIC(18,4),
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_approvals (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version_id     UUID NOT NULL,
    action         VARCHAR(32) NOT NULL,
    requested_by   VARCHAR(128) NOT NULL,
    reviewed_by    VARCHAR(128),
    decision       VARCHAR(32) NOT NULL,
    reason         TEXT,
    is_emergency   BOOLEAN NOT NULL DEFAULT FALSE,
    decided_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    FOREIGN KEY (tenant_id, version_id) REFERENCES promotion.promotion_versions(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_promo_hdr_active ON promotion.promotions (tenant_id, status, effective_from, effective_to);
CREATE INDEX IF NOT EXISTS idx_promo_ver_lookup ON promotion.promotion_versions (tenant_id, promotion_id, status);
CREATE INDEX IF NOT EXISTS idx_promo_tgt_ver ON promotion.promotion_targets (tenant_id, version_id, target_type);
CREATE INDEX IF NOT EXISTS idx_promo_ben_ver ON promotion.promotion_benefits (tenant_id, version_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'campaigns', 'promotions', 'promotion_versions',
        'promotion_rules', 'promotion_targets', 'promotion_benefits', 'promotion_approvals'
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
