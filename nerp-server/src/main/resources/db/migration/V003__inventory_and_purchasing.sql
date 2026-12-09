-- =============================================================================
-- NERP Enterprise — V003: Inventory Ledger (FEFO/FIFO, Batch) & Purchasing (P2P)
-- Target Database: PostgreSQL 16+
-- =============================================================================

CREATE TABLE stock_batches (
    id            UUID PRIMARY KEY,
    warehouse_id  UUID NOT NULL REFERENCES warehouses(id),
    product_id    UUID NOT NULL REFERENCES products(id),
    batch_no      VARCHAR(64) NOT NULL,
    expired_date  DATE,
    received_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    unit_cost     NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (unit_cost >= 0),
    on_hand_qty   NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (on_hand_qty >= 0),
    reserved_qty  NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (reserved_qty >= 0),
    available_qty NUMERIC(19, 6) GENERATED ALWAYS AS (on_hand_qty - reserved_qty) STORED,
    version       BIGINT NOT NULL DEFAULT 0,
    updated_at    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_stock_batches_wh_prod_batch UNIQUE (warehouse_id, product_id, batch_no),
    CONSTRAINT chk_stock_batches_reserved_le_on_hand CHECK (reserved_qty <= on_hand_qty)
);

CREATE INDEX idx_stock_batches_fefo
    ON stock_batches (warehouse_id, product_id, expired_date ASC NULLS LAST, received_at ASC)
    WHERE on_hand_qty > 0;

CREATE TABLE stock_reservations (
    id                UUID PRIMARY KEY,
    warehouse_id      UUID NOT NULL REFERENCES warehouses(id),
    product_id        UUID NOT NULL REFERENCES products(id),
    batch_id          UUID NOT NULL REFERENCES stock_batches(id),
    reference_type    VARCHAR(32) NOT NULL,
    reference_id      UUID NOT NULL,
    reference_item_id UUID NOT NULL,
    qty_base          NUMERIC(19, 6) NOT NULL CHECK (qty_base > 0),
    consumed_qty_base NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (consumed_qty_base >= 0 AND consumed_qty_base <= qty_base),
    status            VARCHAR(20) NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE', 'CONSUMED', 'RELEASED')),
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_stock_reservations_ref ON stock_reservations (reference_type, reference_id, status);

-- Immutable Append-Only Inventory Ledger (Single Source of Truth)
CREATE TABLE inventory_ledger (
    id                  UUID PRIMARY KEY,
    occurred_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    warehouse_id        UUID NOT NULL REFERENCES warehouses(id),
    product_id          UUID NOT NULL REFERENCES products(id),
    batch_id            UUID REFERENCES stock_batches(id),
    batch_no            VARCHAR(64),
    movement_type       VARCHAR(32) NOT NULL CHECK (movement_type IN (
        'PURCHASE_IN','PURCHASE_RETURN_OUT','SALE_RESERVE','SALE_RELEASE',
        'SALE_OUT','SALE_RETURN_IN','TRANSFER_OUT','TRANSFER_IN',
        'ADJUSTMENT_IN','ADJUSTMENT_OUT'
    )),
    qty_delta_base      NUMERIC(19, 6) NOT NULL DEFAULT 0,
    reserved_delta_base NUMERIC(19, 6) NOT NULL DEFAULT 0,
    unit_cost           NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (unit_cost >= 0),
    total_cost          NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_cost >= 0),
    balance_after_base  NUMERIC(19, 6) NOT NULL CHECK (balance_after_base >= 0),
    reference_type      VARCHAR(32) NOT NULL,
    reference_id        UUID NOT NULL,
    reference_no        VARCHAR(64) NOT NULL,
    notes               TEXT,
    created_by          UUID REFERENCES users(id)
);

CREATE INDEX idx_inventory_ledger_card
    ON inventory_ledger (warehouse_id, product_id, occurred_at DESC);
CREATE INDEX idx_inventory_ledger_ref
    ON inventory_ledger (reference_type, reference_id);

CREATE OR REPLACE FUNCTION prevent_inventory_ledger_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'inventory_ledger is append-only and cannot be modified or deleted';
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_inventory_ledger_immutable
BEFORE UPDATE OR DELETE ON inventory_ledger
FOR EACH ROW EXECUTE FUNCTION prevent_inventory_ledger_mutation();

CREATE TABLE stock_transfers (
    id                       UUID PRIMARY KEY,
    transfer_no              VARCHAR(64) NOT NULL UNIQUE,
    source_warehouse_id      UUID NOT NULL REFERENCES warehouses(id),
    destination_warehouse_id UUID NOT NULL REFERENCES warehouses(id),
    transfer_date            DATE NOT NULL,
    status                   VARCHAR(24) NOT NULL,
    total_cost               NUMERIC(19, 4) NOT NULL DEFAULT 0,
    notes                    TEXT,
    created_at               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by               UUID REFERENCES users(id),
    CONSTRAINT chk_stock_transfers_diff_wh CHECK (source_warehouse_id <> destination_warehouse_id)
);

CREATE TABLE stock_adjustments (
    id              UUID PRIMARY KEY,
    adjustment_no   VARCHAR(64) NOT NULL UNIQUE,
    warehouse_id    UUID NOT NULL REFERENCES warehouses(id),
    adjustment_date DATE NOT NULL,
    adjustment_kind VARCHAR(24) NOT NULL CHECK (adjustment_kind IN ('OPNAME', 'ADJUSTMENT')),
    status          VARCHAR(24) NOT NULL,
    notes           TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID REFERENCES users(id)
);

-- =============================================================================
-- Module 03: Procurement & Purchasing (PR -> PO -> GR -> 3-Way Match PI -> Return)
-- =============================================================================

CREATE TABLE purchase_requisitions (
    id              UUID PRIMARY KEY,
    pr_no           VARCHAR(64) NOT NULL UNIQUE,
    branch_id       UUID NOT NULL REFERENCES branches(id),
    req_date        DATE NOT NULL,
    status          VARCHAR(24) NOT NULL,
    estimated_total NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (estimated_total >= 0),
    notes           TEXT,
    approved_by     UUID REFERENCES users(id),
    approved_at     TIMESTAMPTZ,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID REFERENCES users(id)
);

CREATE TABLE purchase_requisition_items (
    id                   UUID PRIMARY KEY,
    pr_id                UUID NOT NULL REFERENCES purchase_requisitions(id) ON DELETE CASCADE,
    product_id           UUID NOT NULL REFERENCES products(id),
    uom_id               UUID NOT NULL REFERENCES uoms(id),
    qty                  NUMERIC(19, 6) NOT NULL CHECK (qty > 0),
    estimated_unit_price NUMERIC(19, 4) NOT NULL CHECK (estimated_unit_price >= 0)
);

CREATE TABLE purchase_orders (
    id           UUID PRIMARY KEY,
    po_no        VARCHAR(64) NOT NULL UNIQUE,
    branch_id    UUID NOT NULL REFERENCES branches(id),
    warehouse_id UUID NOT NULL REFERENCES warehouses(id),
    supplier_id  UUID NOT NULL REFERENCES suppliers(id),
    pr_id        UUID REFERENCES purchase_requisitions(id),
    order_date   DATE NOT NULL,
    expected_date DATE,
    status       VARCHAR(24) NOT NULL,
    subtotal     NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (subtotal >= 0),
    tax_total    NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (tax_total >= 0),
    grand_total  NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (grand_total >= 0),
    notes        TEXT,
    approved_by  UUID REFERENCES users(id),
    approved_at  TIMESTAMPTZ,
    version      BIGINT NOT NULL DEFAULT 0,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by   UUID REFERENCES users(id)
);

CREATE INDEX idx_purchase_orders_branch_status ON purchase_orders (branch_id, status, order_date DESC);

CREATE TABLE purchase_order_items (
    id                UUID PRIMARY KEY,
    po_id             UUID NOT NULL REFERENCES purchase_orders(id) ON DELETE CASCADE,
    product_id        UUID NOT NULL REFERENCES products(id),
    uom_id            UUID NOT NULL REFERENCES uoms(id),
    base_multiplier   NUMERIC(19, 6) NOT NULL CHECK (base_multiplier > 0),
    ordered_qty       NUMERIC(19, 6) NOT NULL CHECK (ordered_qty > 0),
    received_qty      NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (received_qty >= 0 AND received_qty <= ordered_qty),
    invoiced_qty      NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0 AND invoiced_qty <= received_qty),
    unit_price        NUMERIC(19, 4) NOT NULL CHECK (unit_price >= 0),
    disc_percent_1    NUMERIC(7, 4) NOT NULL DEFAULT 0,
    disc_percent_2    NUMERIC(7, 4) NOT NULL DEFAULT 0,
    tax_rate_percent  NUMERIC(7, 4) NOT NULL DEFAULT 11,
    net_unit_price    NUMERIC(19, 4) NOT NULL CHECK (net_unit_price >= 0),
    tax_amount        NUMERIC(19, 4) NOT NULL DEFAULT 0,
    line_total        NUMERIC(19, 4) NOT NULL DEFAULT 0
);

CREATE TABLE goods_receipts (
    id                   UUID PRIMARY KEY,
    gr_no                VARCHAR(64) NOT NULL UNIQUE,
    purchase_order_id    UUID NOT NULL REFERENCES purchase_orders(id),
    branch_id            UUID NOT NULL REFERENCES branches(id),
    warehouse_id         UUID NOT NULL REFERENCES warehouses(id),
    receipt_date         DATE NOT NULL,
    status               VARCHAR(24) NOT NULL,
    supplier_delivery_no VARCHAR(80),
    total_cost           NUMERIC(19, 4) NOT NULL DEFAULT 0,
    notes                TEXT,
    created_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by           UUID REFERENCES users(id)
);

CREATE TABLE goods_receipt_items (
    id                     UUID PRIMARY KEY,
    goods_receipt_id       UUID NOT NULL REFERENCES goods_receipts(id) ON DELETE CASCADE,
    purchase_order_item_id UUID NOT NULL REFERENCES purchase_order_items(id),
    product_id             UUID NOT NULL REFERENCES products(id),
    uom_id                 UUID NOT NULL REFERENCES uoms(id),
    received_qty           NUMERIC(19, 6) NOT NULL CHECK (received_qty > 0),
    received_qty_base      NUMERIC(19, 6) NOT NULL CHECK (received_qty_base > 0),
    invoiced_qty           NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0 AND invoiced_qty <= received_qty),
    batch_no               VARCHAR(64) NOT NULL,
    expired_date           DATE,
    unit_cost_base         NUMERIC(19, 4) NOT NULL CHECK (unit_cost_base >= 0)
);

CREATE TABLE purchase_invoices (
    id                  UUID PRIMARY KEY,
    pi_no               VARCHAR(64) NOT NULL UNIQUE,
    supplier_invoice_no VARCHAR(80) NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES purchase_orders(id),
    goods_receipt_id    UUID NOT NULL REFERENCES goods_receipts(id),
    branch_id           UUID NOT NULL REFERENCES branches(id),
    supplier_id         UUID NOT NULL REFERENCES suppliers(id),
    invoice_date        DATE NOT NULL,
    due_date            DATE NOT NULL,
    status              VARCHAR(24) NOT NULL,
    subtotal            NUMERIC(19, 4) NOT NULL CHECK (subtotal >= 0),
    tax_total           NUMERIC(19, 4) NOT NULL CHECK (tax_total >= 0),
    grand_total         NUMERIC(19, 4) NOT NULL CHECK (grand_total >= 0),
    notes               TEXT,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by          UUID REFERENCES users(id),
    CONSTRAINT uq_purchase_invoices_supplier_inv UNIQUE (supplier_id, supplier_invoice_no)
);

CREATE TABLE purchase_invoice_items (
    id                     UUID PRIMARY KEY,
    purchase_invoice_id    UUID NOT NULL REFERENCES purchase_invoices(id) ON DELETE CASCADE,
    purchase_order_item_id UUID NOT NULL REFERENCES purchase_order_items(id),
    product_id             UUID NOT NULL REFERENCES products(id),
    uom_id                 UUID NOT NULL REFERENCES uoms(id),
    invoiced_qty           NUMERIC(19, 6) NOT NULL CHECK (invoiced_qty > 0),
    unit_price             NUMERIC(19, 4) NOT NULL CHECK (unit_price >= 0),
    tax_amount             NUMERIC(19, 4) NOT NULL DEFAULT 0,
    line_total             NUMERIC(19, 4) NOT NULL DEFAULT 0
);

CREATE TABLE purchase_returns (
    id                  UUID PRIMARY KEY,
    return_no           VARCHAR(64) NOT NULL UNIQUE,
    purchase_invoice_id UUID NOT NULL REFERENCES purchase_invoices(id),
    branch_id           UUID NOT NULL REFERENCES branches(id),
    warehouse_id        UUID NOT NULL REFERENCES warehouses(id),
    supplier_id         UUID NOT NULL REFERENCES suppliers(id),
    return_date         DATE NOT NULL,
    status              VARCHAR(24) NOT NULL,
    reason              TEXT NOT NULL,
    total_amount        NUMERIC(19, 4) NOT NULL CHECK (total_amount >= 0),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by          UUID REFERENCES users(id)
);

INSERT INTO system_configs (config_key, config_value, description) VALUES
    ('po_approval_threshold', '10000000.0000', 'Nominal PO yang wajib melewati approval manajer'),
    ('three_way_price_tolerance_pct', '0.0000', 'Toleransi selisih harga pada Three-Way Matching PO vs Invoice')
ON CONFLICT (config_key) DO NOTHING;
