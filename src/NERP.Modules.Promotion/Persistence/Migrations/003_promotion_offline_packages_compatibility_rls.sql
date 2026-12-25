-- NERP Enterprise V3 — Wave DPE-7 (NERP-DPE-V3 / ADR-032):
-- HMAC-SHA256 Signed SFA Offline Promotion Packages, Assignments & Compatibility Matrix
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE TABLE IF NOT EXISTS promotion.promotion_offline_packages (
    id             UUID PRIMARY KEY,
    tenant_id      UUID NOT NULL,
    version        VARCHAR(40) NOT NULL,
    schema_version VARCHAR(20) NOT NULL DEFAULT '3.0',
    valid_from_utc TIMESTAMPTZ NOT NULL,
    valid_to_utc   TIMESTAMPTZ NOT NULL,
    content_hash   CHAR(64) NOT NULL,
    signature_ref  VARCHAR(128) NOT NULL,
    payload_json   JSONB NOT NULL DEFAULT '{}'::jsonb,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     VARCHAR(128) NOT NULL,
    CONSTRAINT uq_promo_offpkg_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT ck_promo_offpkg_dates CHECK (valid_to_utc > valid_from_utc)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_offline_assignments (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    package_id      UUID NOT NULL,
    scope_type      VARCHAR(32) NOT NULL,
    scope_id        UUID NOT NULL,
    assigned_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    assigned_by     VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, package_id) REFERENCES promotion.promotion_offline_packages(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS promotion.promotion_rule_compatibility (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    rule_type         VARCHAR(40) NOT NULL,
    rule_version      VARCHAR(20) NOT NULL DEFAULT '1.0',
    offline_supported BOOLEAN NOT NULL DEFAULT TRUE,
    limitation_code   VARCHAR(64),
    CONSTRAINT uq_promo_compat UNIQUE (tenant_id, rule_type, rule_version)
);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'promotion_offline_packages', 'promotion_offline_assignments', 'promotion_rule_compatibility'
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
