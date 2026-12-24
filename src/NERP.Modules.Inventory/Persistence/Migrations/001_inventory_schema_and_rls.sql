-- NERP Enterprise V3 — Phase 4 Inventory Ledger, Cost Layers, Transfers, Outbox & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS inventory;

CREATE TABLE IF NOT EXISTS inventory.stock_ledger_entries (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    product_id          UUID NOT NULL,
    lot_no              VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date         DATE,
    serial_no           VARCHAR(128),
    movement_type       VARCHAR(32) NOT NULL,
    bucket              VARCHAR(32) NOT NULL DEFAULT 'ON_HAND',
    qty_delta           NUMERIC(18,6) NOT NULL,
    unit_cost           NUMERIC(18,4) NOT NULL,
    total_cost          NUMERIC(18,4) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    costing_method      VARCHAR(32) NOT NULL DEFAULT 'MOVING_WEIGHTED_AVERAGE',
    source_doc_type     VARCHAR(64) NOT NULL,
    source_doc_id       VARCHAR(128) NOT NULL,
    reverses_entry_id   UUID REFERENCES inventory.stock_ledger_entries(id),
    reason_code         VARCHAR(128),
    idempotency_key     VARCHAR(128) NOT NULL,
    correlation_id      VARCHAR(128) NOT NULL,
    actor               VARCHAR(128) NOT NULL,
    occurred_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_inventory_ledger_idempotency UNIQUE (tenant_id, idempotency_key, movement_type, warehouse_id, product_id, lot_no)
);

CREATE INDEX IF NOT EXISTS ix_inventory_ledger_lookup
    ON inventory.stock_ledger_entries (tenant_id, warehouse_id, product_id, lot_no, occurred_at_utc);

-- Append-only guard for inventory.stock_ledger_entries
CREATE OR REPLACE FUNCTION inventory.prevent_stock_ledger_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'inventory.stock_ledger_entries is append-only; UPDATE and DELETE are prohibited.';
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_inventory_ledger_immutable ON inventory.stock_ledger_entries;
CREATE TRIGGER trg_inventory_ledger_immutable
BEFORE UPDATE OR DELETE ON inventory.stock_ledger_entries
FOR EACH ROW EXECUTE FUNCTION inventory.prevent_stock_ledger_mutation();

CREATE TABLE IF NOT EXISTS inventory.stock_balances (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date     DATE,
    on_hand_qty     NUMERIC(18,6) NOT NULL DEFAULT 0,
    reserved_qty    NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (reserved_qty >= 0),
    in_transit_qty  NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (in_transit_qty >= 0),
    damaged_qty     NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (damaged_qty >= 0),
    avg_unit_cost   NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (avg_unit_cost >= 0),
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    version         BIGINT NOT NULL DEFAULT 0,
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_inventory_balance_key UNIQUE (tenant_id, warehouse_id, product_id, lot_no)
);

CREATE TABLE IF NOT EXISTS inventory.fifo_cost_layers (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    ledger_entry_id UUID NOT NULL REFERENCES inventory.stock_ledger_entries(id),
    original_qty    NUMERIC(18,6) NOT NULL CHECK (original_qty > 0),
    remaining_qty   NUMERIC(18,6) NOT NULL CHECK (remaining_qty >= 0),
    unit_cost       NUMERIC(18,4) NOT NULL CHECK (unit_cost >= 0),
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    received_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS inventory.stock_transfers (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    source_warehouse_id     UUID NOT NULL,
    destination_warehouse_id UUID NOT NULL,
    product_id              UUID NOT NULL,
    lot_no                  VARCHAR(128) NOT NULL DEFAULT '',
    issued_qty              NUMERIC(18,6) NOT NULL CHECK (issued_qty > 0),
    received_qty            NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (received_qty >= 0),
    shortage_qty            NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (shortage_qty >= 0),
    unit_cost               NUMERIC(18,4) NOT NULL CHECK (unit_cost >= 0),
    currency_code           CHAR(3) NOT NULL DEFAULT 'IDR',
    status                  VARCHAR(32) NOT NULL DEFAULT 'IN_TRANSIT',
    shortage_reason         TEXT,
    issued_at_utc           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    received_at_utc         TIMESTAMPTZ,
    version                 BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT ck_inventory_transfer_warehouses CHECK (source_warehouse_id <> destination_warehouse_id)
);

CREATE TABLE IF NOT EXISTS inventory.outbox_messages (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    event_type      VARCHAR(128) NOT NULL,
    payload_json    JSONB NOT NULL,
    correlation_id  VARCHAR(128) NOT NULL,
    occurred_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    attempt_count   INT NOT NULL DEFAULT 0,
    processed_at_utc TIMESTAMPTZ,
    last_error      TEXT
);

-- Fail-closed PostgreSQL Row-Level Security across all inventory tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'stock_ledger_entries', 'stock_balances', 'fifo_cost_layers',
        'stock_transfers', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE inventory.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE inventory.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_inventory_%I_tenant ON inventory.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_inventory_%I_tenant ON inventory.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
