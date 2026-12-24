-- NERP Enterprise V3 — Phase 8 Warehouse Management (WMS) Schema & Fail-Closed PostgreSQL RLS

CREATE SCHEMA IF NOT EXISTS wms;

CREATE TABLE IF NOT EXISTS wms.bins (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    zone_code       VARCHAR(32) NOT NULL,
    bin_code        VARCHAR(64) NOT NULL,
    bin_type        VARCHAR(32) NOT NULL DEFAULT 'STORAGE', -- RECEIVING, STORAGE, PICKING, PACKING, QUARANTINE
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_wms_bins_code UNIQUE (tenant_id, warehouse_id, bin_code)
);

CREATE TABLE IF NOT EXISTS wms.bin_stocks (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    bin_id          UUID NOT NULL REFERENCES wms.bins(id),
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date     DATE,
    qty_on_hand     NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (qty_on_hand >= 0),
    received_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_wms_bin_stocks UNIQUE (tenant_id, bin_id, product_id, lot_no)
);

CREATE TABLE IF NOT EXISTS wms.putaway_tasks (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    target_bin_id   UUID NOT NULL REFERENCES wms.bins(id),
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expiry_date     DATE,
    qty             NUMERIC(18,6) NOT NULL CHECK (qty > 0),
    status          VARCHAR(32) NOT NULL DEFAULT 'OPEN',
    completed_by    VARCHAR(128),
    completed_at_utc TIMESTAMPTZ
);

CREATE TABLE IF NOT EXISTS wms.pick_tasks (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    source_doc_id   VARCHAR(128) NOT NULL,
    product_id      UUID NOT NULL,
    requested_qty   NUMERIC(18,6) NOT NULL CHECK (requested_qty > 0),
    status          VARCHAR(32) NOT NULL DEFAULT 'ASSIGNED',
    completed_by    VARCHAR(128),
    completed_at_utc TIMESTAMPTZ
);

CREATE TABLE IF NOT EXISTS wms.packing_slips (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    pick_task_id    UUID NOT NULL REFERENCES wms.pick_tasks(id),
    package_code    VARCHAR(64) NOT NULL,
    gross_weight_kg NUMERIC(18,4) NOT NULL CHECK (gross_weight_kg >= 0),
    volume_m3       NUMERIC(18,4) NOT NULL CHECK (volume_m3 >= 0),
    packed_by       VARCHAR(128) NOT NULL,
    packed_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_wms_packing_code UNIQUE (tenant_id, package_code)
);

CREATE TABLE IF NOT EXISTS wms.cycle_counts (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    bin_id          UUID NOT NULL REFERENCES wms.bins(id),
    product_id      UUID NOT NULL,
    lot_no          VARCHAR(128) NOT NULL DEFAULT '',
    expected_qty    NUMERIC(18,6) NOT NULL,
    counted_qty     NUMERIC(18,6) NOT NULL CHECK (counted_qty >= 0),
    variance_qty    NUMERIC(18,6) NOT NULL,
    counted_by      VARCHAR(128) NOT NULL,
    counted_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Fail-closed PostgreSQL Row-Level Security across all wms tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'bins', 'bin_stocks', 'putaway_tasks', 'pick_tasks', 'packing_slips', 'cycle_counts'
    ]
    LOOP
        EXECUTE format('ALTER TABLE wms.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE wms.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_wms_%I_tenant ON wms.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_wms_%I_tenant ON wms.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
