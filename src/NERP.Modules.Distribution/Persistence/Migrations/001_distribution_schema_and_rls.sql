-- NERP Enterprise V3 — Phase 8 Distribution & Logistics Schema (Fleet, Routes, Dispatch, POD) & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS distribution;

CREATE TABLE IF NOT EXISTS distribution.vehicles (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    plate_number    VARCHAR(32) NOT NULL,
    vehicle_type    VARCHAR(64) NOT NULL,
    max_weight_kg   NUMERIC(18,4) NOT NULL CHECK (max_weight_kg > 0),
    max_volume_m3   NUMERIC(18,4) NOT NULL CHECK (max_volume_m3 > 0),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_distribution_vehicles_plate UNIQUE (tenant_id, plate_number)
);

CREATE TABLE IF NOT EXISTS distribution.routes (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(32) NOT NULL,
    name            VARCHAR(160) NOT NULL,
    territory_code  VARCHAR(64),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_distribution_routes_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS distribution.dispatch_manifests (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    warehouse_id      UUID NOT NULL,
    vehicle_id        UUID NOT NULL REFERENCES distribution.vehicles(id),
    route_id          UUID NOT NULL REFERENCES distribution.routes(id),
    manifest_number   VARCHAR(64) NOT NULL,
    driver_name       VARCHAR(160) NOT NULL,
    total_weight_kg   NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_volume_m3   NUMERIC(18,4) NOT NULL DEFAULT 0,
    status            VARCHAR(32) NOT NULL DEFAULT 'DISPATCHED',
    dispatched_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version           BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_distribution_manifest_no UNIQUE (tenant_id, manifest_number)
);

CREATE TABLE IF NOT EXISTS distribution.proof_of_deliveries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    manifest_id         UUID NOT NULL REFERENCES distribution.dispatch_manifests(id),
    delivery_order_id   UUID NOT NULL,
    status              VARCHAR(32) NOT NULL, -- DELIVERED, PARTIAL_REJECTED, FAILED
    recipient_name      VARCHAR(160),
    rejection_reason    TEXT,
    delivered_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    recorded_by         VARCHAR(128) NOT NULL,
    CONSTRAINT uq_distribution_pod_do UNIQUE (tenant_id, manifest_id, delivery_order_id)
);

CREATE TABLE IF NOT EXISTS distribution.outbox_messages (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    event_type       VARCHAR(128) NOT NULL,
    payload_json     JSONB NOT NULL,
    correlation_id   VARCHAR(128) NOT NULL,
    occurred_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count    INT NOT NULL DEFAULT 0,
    processed_at_utc TIMESTAMPTZ,
    last_error       TEXT
);

-- Fail-closed PostgreSQL Row-Level Security across all distribution tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'vehicles', 'routes', 'dispatch_manifests', 'proof_of_deliveries', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE distribution.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE distribution.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_distribution_%I_tenant ON distribution.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_distribution_%I_tenant ON distribution.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
