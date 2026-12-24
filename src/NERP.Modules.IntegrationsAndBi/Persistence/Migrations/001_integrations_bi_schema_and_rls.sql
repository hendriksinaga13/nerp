-- Phase 10: Integration Hub (HMAC Webhooks, DLQ, Idempotent Inbound) & BI Governed Reports Schema with Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS integrations_bi;

CREATE TABLE IF NOT EXISTS integrations_bi.webhook_subscriptions (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    name                VARCHAR(160) NOT NULL,
    target_url          VARCHAR(512) NOT NULL,
    secret_hash         VARCHAR(256) NOT NULL,
    event_types         TEXT NOT NULL, -- comma-separated allowlist
    max_retries         INT NOT NULL DEFAULT 3,
    base_backoff_sec    INT NOT NULL DEFAULT 30,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS integrations_bi.webhook_deliveries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    subscription_id     UUID NOT NULL REFERENCES integrations_bi.webhook_subscriptions(id),
    event_type          VARCHAR(120) NOT NULL,
    payload_json        TEXT NOT NULL,
    signature_header    VARCHAR(128) NOT NULL,
    signature_timestamp BIGINT NOT NULL,
    attempt_count       INT NOT NULL DEFAULT 0,
    max_retries         INT NOT NULL DEFAULT 3,
    status              VARCHAR(32) NOT NULL DEFAULT 'Pending', -- Pending, Delivered, DeadLettered
    next_retry_at_utc   TIMESTAMPTZ NULL,
    last_error          TEXT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    delivered_at_utc    TIMESTAMPTZ NULL
);

CREATE TABLE IF NOT EXISTS integrations_bi.inbound_connector_events (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    source_system       VARCHAR(80) NOT NULL,
    external_event_id   VARCHAR(160) NOT NULL,
    event_type          VARCHAR(120) NOT NULL,
    payload_json        TEXT NOT NULL,
    status              VARCHAR(32) NOT NULL DEFAULT 'Processed',
    received_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (tenant_id, source_system, external_event_id)
);

CREATE TABLE IF NOT EXISTS integrations_bi.bi_report_executions (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    branch_id           UUID NULL,
    report_code         VARCHAR(80) NOT NULL,
    generated_by        UUID NOT NULL,
    source_modules      TEXT NOT NULL,
    row_count           INT NOT NULL,
    schema_version      VARCHAR(32) NOT NULL,
    content_sha256      VARCHAR(64) NOT NULL,
    generated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Fail-closed Row-Level Security
ALTER TABLE integrations_bi.webhook_subscriptions ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.webhook_subscriptions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_webhook_subscriptions ON integrations_bi.webhook_subscriptions;
CREATE POLICY tenant_isolation_webhook_subscriptions ON integrations_bi.webhook_subscriptions
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE integrations_bi.webhook_deliveries ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.webhook_deliveries FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_webhook_deliveries ON integrations_bi.webhook_deliveries;
CREATE POLICY tenant_isolation_webhook_deliveries ON integrations_bi.webhook_deliveries
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE integrations_bi.inbound_connector_events ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.inbound_connector_events FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_inbound_connector_events ON integrations_bi.inbound_connector_events;
CREATE POLICY tenant_isolation_inbound_connector_events ON integrations_bi.inbound_connector_events
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE integrations_bi.bi_report_executions ENABLE ROW LEVEL SECURITY;
ALTER TABLE integrations_bi.bi_report_executions FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_bi_report_executions ON integrations_bi.bi_report_executions;
CREATE POLICY tenant_isolation_bi_report_executions ON integrations_bi.bi_report_executions
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);
