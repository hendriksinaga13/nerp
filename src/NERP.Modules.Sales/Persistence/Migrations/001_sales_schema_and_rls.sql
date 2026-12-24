-- NERP Enterprise V3 — Phase 6 Sales O2C Schema, Quotations, Orders, Deliveries, Invoices, Returns & Fail-Closed RLS

CREATE SCHEMA IF NOT EXISTS sales;

CREATE TABLE IF NOT EXISTS sales.document_sequences (
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    doc_type        VARCHAR(32) NOT NULL,
    fiscal_year     INT NOT NULL,
    last_number     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, legal_entity_id, doc_type, fiscal_year)
);

CREATE TABLE IF NOT EXISTS sales.policies (
    tenant_id                UUID NOT NULL,
    legal_entity_id          UUID NOT NULL,
    max_discount_percent     NUMERIC(9,4) NOT NULL DEFAULT 10.0000 CHECK (max_discount_percent >= 0 AND max_discount_percent <= 100),
    default_tax_rate_percent NUMERIC(9,4) NOT NULL DEFAULT 0.0000 CHECK (default_tax_rate_percent >= 0 AND default_tax_rate_percent <= 100),
    currency_code            CHAR(3) NOT NULL DEFAULT 'IDR',
    updated_at_utc           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (tenant_id, legal_entity_id)
);

CREATE TABLE IF NOT EXISTS sales.sales_quotations (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    branch_id       UUID NOT NULL,
    warehouse_id    UUID NOT NULL,
    customer_id     UUID NOT NULL,
    price_list_id   UUID NOT NULL,
    doc_number      VARCHAR(64) NOT NULL,
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    subtotal_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    tax_amount      NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_amount    NUMERIC(18,4) NOT NULL DEFAULT 0,
    status          VARCHAR(32) NOT NULL DEFAULT 'OPEN',
    valid_until_utc TIMESTAMPTZ NOT NULL,
    converted_so_id UUID,
    created_by      VARCHAR(128) NOT NULL,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version         BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_sales_sq_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.sales_orders (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    legal_entity_id         UUID NOT NULL,
    branch_id               UUID NOT NULL,
    warehouse_id            UUID NOT NULL,
    customer_id             UUID NOT NULL,
    price_list_id           UUID NOT NULL,
    quotation_id            UUID REFERENCES sales.sales_quotations(id),
    doc_number              VARCHAR(64) NOT NULL,
    currency_code           CHAR(3) NOT NULL DEFAULT 'IDR',
    tax_rate_percent        NUMERIC(9,4) NOT NULL DEFAULT 0,
    subtotal_amount         NUMERIC(18,4) NOT NULL DEFAULT 0,
    tax_amount              NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_amount            NUMERIC(18,4) NOT NULL DEFAULT 0,
    status                  VARCHAR(32) NOT NULL DEFAULT 'CONFIRMED',
    credit_override_by      VARCHAR(128),
    credit_override_reason  TEXT,
    discount_approved_by    VARCHAR(128),
    cancel_reason           TEXT,
    created_by              VARCHAR(128) NOT NULL,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    version                 BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_sales_so_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.sales_order_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    product_id          UUID NOT NULL,
    ordered_qty         NUMERIC(18,6) NOT NULL CHECK (ordered_qty > 0),
    delivered_qty       NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (delivered_qty >= 0),
    invoiced_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0),
    returned_qty        NUMERIC(18,6) NOT NULL DEFAULT 0 CHECK (returned_qty >= 0),
    unit_price          NUMERIC(18,4) NOT NULL CHECK (unit_price >= 0),
    discount_percent    NUMERIC(9,4) NOT NULL DEFAULT 0 CHECK (discount_percent >= 0 AND discount_percent <= 100),
    net_line_amount     NUMERIC(18,4) NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS sales.delivery_orders (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    idempotency_key     VARCHAR(128) NOT NULL,
    dispatched_by       VARCHAR(128) NOT NULL,
    dispatched_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sales_do_number UNIQUE (tenant_id, doc_number),
    CONSTRAINT uq_sales_do_idem UNIQUE (tenant_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS sales.sales_invoices (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    customer_id         UUID NOT NULL,
    doc_number          VARCHAR(64) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    subtotal_amount     NUMERIC(18,4) NOT NULL,
    tax_rate_percent    NUMERIC(9,4) NOT NULL,
    tax_amount          NUMERIC(18,4) NOT NULL,
    total_amount        NUMERIC(18,4) NOT NULL,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sales_inv_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.sales_returns (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    legal_entity_id     UUID NOT NULL,
    warehouse_id        UUID NOT NULL,
    sales_order_id      UUID NOT NULL REFERENCES sales.sales_orders(id),
    doc_number          VARCHAR(64) NOT NULL,
    total_credit_amount NUMERIC(18,4) NOT NULL,
    currency_code       CHAR(3) NOT NULL DEFAULT 'IDR',
    reason              TEXT NOT NULL,
    created_by          VARCHAR(128) NOT NULL,
    created_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_sales_sret_number UNIQUE (tenant_id, doc_number)
);

CREATE TABLE IF NOT EXISTS sales.outbox_messages (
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

-- Fail-closed PostgreSQL Row-Level Security across all sales tables
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'document_sequences', 'policies', 'sales_quotations',
        'sales_orders', 'sales_order_lines', 'delivery_orders',
        'sales_invoices', 'sales_returns', 'outbox_messages'
    ]
    LOOP
        EXECUTE format('ALTER TABLE sales.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE sales.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_sales_%I_tenant ON sales.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_sales_%I_tenant ON sales.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
