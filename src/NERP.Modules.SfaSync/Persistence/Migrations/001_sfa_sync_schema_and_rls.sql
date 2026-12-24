-- NERP Enterprise V3 — Phase 9 SFA & Offline Sync Schema (Inbox Deduplication, Non-LWW Conflicts) & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS sfa;

CREATE TABLE IF NOT EXISTS sfa.sync_policies (
    tenant_id                   UUID PRIMARY KEY,
    max_offline_grace_hours     INT NOT NULL DEFAULT 24 CHECK (max_offline_grace_hours > 0),
    max_offline_order_exposure  NUMERIC(18,4) NOT NULL DEFAULT 25000000 CHECK (max_offline_order_exposure >= 0),
    updated_at_utc              TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS sfa.inbox_events (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    user_id             UUID NOT NULL,
    device_id           UUID NOT NULL,
    client_event_id     UUID NOT NULL,
    local_sequence      BIGINT NOT NULL CHECK (local_sequence > 0),
    command_type        VARCHAR(64) NOT NULL,
    payload_json        JSONB NOT NULL,
    monetary_amount     NUMERIC(18,4) NOT NULL DEFAULT 0,
    client_created_utc  TIMESTAMPTZ NOT NULL,
    received_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    status              VARCHAR(32) NOT NULL,
    status_reason       TEXT,
    correlation_id      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_sfa_inbox_dedup UNIQUE (tenant_id, device_id, client_event_id)
);

CREATE TABLE IF NOT EXISTS sfa.conflict_tickets (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    inbox_event_id      UUID NOT NULL REFERENCES sfa.inbox_events(id),
    device_id           UUID NOT NULL,
    command_type        VARCHAR(64) NOT NULL,
    conflict_reason     TEXT NOT NULL,
    is_resolved         BOOLEAN NOT NULL DEFAULT FALSE,
    resolution_action   VARCHAR(64),
    resolution_reason   TEXT,
    resolved_by         VARCHAR(128),
    resolved_at_utc     TIMESTAMPTZ,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS sfa.device_sync_health (
    tenant_id               UUID NOT NULL,
    device_id               UUID NOT NULL,
    last_local_sequence     BIGINT NOT NULL DEFAULT 0,
    applied_count           BIGINT NOT NULL DEFAULT 0,
    duplicate_count         BIGINT NOT NULL DEFAULT 0,
    pending_conflicts_count BIGINT NOT NULL DEFAULT 0,
    last_synced_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, device_id)
);

-- Fail-closed PostgreSQL Row-Level Security across all sfa tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'sync_policies', 'inbox_events', 'conflict_tickets', 'device_sync_health'
    ]
    LOOP
        EXECUTE format('ALTER TABLE sfa.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE sfa.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_sfa_%I_tenant ON sfa.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_sfa_%I_tenant ON sfa.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
