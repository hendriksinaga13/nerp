-- NERP Enterprise V3 — Phase 5 Procurement Schema, P2P Tables, Document Sequences & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS procurement;

CREATE TABLE IF NOT EXISTS procurement.document_sequences (
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    doc_type        VARCHAR(32) NOT NULL,
    fiscal_year     INT NOT NULL,
    last_number     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, legal_entity_id, doc_type, fiscal_year)
);

CREATE TABLE IF NOT EXISTS procurement.policies (
    tenant_id                       UUID NOT NULL,
    legal_entity_id                 UUID NOT NULL,
    approval_threshold_amount       NUMERIC(18,4) NOT NULL DEFAULT 10000000 CHECK (approval_threshold_amount >= 0),
    price_variance_tolerance_pct    NUMERIC(9,4) NOT NULL DEFAULT 2.0000 CHECK (price_variance_tolerance_pct >= 0),
    currency_code                   CHAR(3) NOT NULL DEFAULT 'IDR',
    updated_at_utc                  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, legal_entity_id)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_requisitions (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    branch_id       UUID NOT NULL,
    doc_number      VARCHAR(64) NOT NULL,
    status          VARCHAR(32) NOT NULL DEFAULT 'SUBMITTED',
    notes           TEXT,
    created_by      VARCHAR(128) NOT NULL,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_procurement_pr_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_orders (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    branch_id           UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    supplier_id         UUID NOT NULL,
    requisition_id      UUID REFERENCES procurement.purchase_requisitions(id),
    doc_number          VARCHAR(64) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    exchange_rate       NUMERIC(18,6) NOT NULL DEFAULT 1.000000 CHECK (exchange_rate > 0),
    total_amount        NUMERIC(18,4) NOT NULL DEFAULT 0,
    base_total_amount   NUMERIC(18,4) NOT NULL DEFAULT 0,
    status              VARCHAR(32) NOT NULL DEFAULT 'PENDING_APPROVAL',
    created_by          VARCHAR(128) NOT NULL,
    approved_by         VARCHAR(128),
    approved_at_utc     TIMESTAMPTZ,
    close_reason        TEXT,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version             BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_procurement_po_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_order_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    product_id          UUID NOT NULL,
    ordered_qty         NUMERIC(18,6) NOT NULL CHECK (ordered_qty > 0),
    received_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (received_qty >= 0),
    invoiced_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0),
    returned_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (returned_qty >= 0),
    unit_price          NUMERIC(18,4) NOT NULL CHECK (unit_price >= 0)
);

CREATE TABLE IF NOT EXISTS procurement.goods_receipts (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    idempotency_key     VARCHAR(128) NOT NULL,
    received_by         VARCHAR(128) NOT NULL,
    received_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_procurement_grn_number UNIQUE (tenant_id, doc_number),
    CONSTRAINT uq_procurement_grn_idem UNIQUE (tenant_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS procurement.supplier_invoices (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    supplier_id         UUID NOT NULL,
    doc_number          VARCHAR(64) NOT NULL,
    supplier_invoice_no VARCHAR(128) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    exchange_rate       NUMERIC(18,6) NOT NULL DEFAULT 1.000000 CHECK (exchange_rate > 0),
    total_amount        NUMERIC(18,4) NOT NULL,
    base_total_amount   NUMERIC(18,4) NOT NULL,
    price_variance      NUMERIC(18,4) NOT NULL DEFAULT 0,
    status              VARCHAR(32) NOT NULL,
    variance_approved_by VARCHAR(128),
    variance_reason     TEXT,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_procurement_sinv_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.purchase_returns (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    purchase_order_id   UUID NOT NULL REFERENCES procurement.purchase_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    total_debit_amount  NUMERIC(18,4) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    reason              TEXT NOT NULL,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_procurement_pret_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS procurement.outbox_messages (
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

-- Fail-closed PostgreSQL Row-Level Security across all procurement tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'document_sequences', 'policies', 'purchase_requisitions',
        'purchase_orders', 'purchase_order_lines', 'goods_receipts',
        'supplier_invoices', 'purchase_returns', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE procurement.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE procurement.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_procurement_%I_tenant ON procurement.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_procurement_%I_tenant ON procurement.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
