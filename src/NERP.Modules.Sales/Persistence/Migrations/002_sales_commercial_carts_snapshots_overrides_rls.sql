-- NERP Enterprise V3 — Waves SPI-1..SPI-6 (NERP-SPI-V3 / ADR-033):
-- Sales Commercial Carts, Immutable Commercial Snapshots & Lines, Governed Overrides & Return Lineage
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs & Universal FORCE RLS

CREATE SCHEMA IF NOT EXISTS sales;

CREATE TABLE IF NOT EXISTS sales.sales_carts (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    legal_entity_id         UUID NOT NULL,
    branch_id               UUID NOT NULL,
    customer_id             UUID,
    sales_channel           VARCHAR(32) NOT NULL DEFAULT 'DESKTOP',
    currency_code           CHAR(3) NOT NULL DEFAULT 'IDR',
    contract_id             UUID,
    transaction_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    cart_revision           INT NOT NULL DEFAULT 1,
    status                  VARCHAR(32) NOT NULL DEFAULT 'Draft',
    last_evaluation_id      UUID,
    last_evaluated_revision INT,
    last_input_hash         CHAR(64),
    last_result_hash        CHAR(64),
    version                 BIGINT NOT NULL DEFAULT 0,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by              VARCHAR(128) NOT NULL,
    updated_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by              VARCHAR(128) NOT NULL,
    CONSTRAINT uq_sales_cart_tid_id UNIQUE (tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_cart_lines (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    cart_id             UUID NOT NULL,
    line_no             INT NOT NULL,
    product_id          UUID NOT NULL,
    uom_id              UUID NOT NULL,
    quantity            NUMERIC(18,6) NOT NULL,
    override_unit_price NUMERIC(18,4),
    notes               TEXT,
    CONSTRAINT uq_sales_cart_line_no UNIQUE (tenant_id, cart_id, line_no),
    CONSTRAINT ck_sales_cart_line_qty CHECK (quantity > 0),
    FOREIGN KEY (tenant_id, cart_id) REFERENCES sales.sales_carts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_commercial_snapshots (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    cart_id         UUID NOT NULL,
    document_type   VARCHAR(40) NOT NULL,
    document_id     UUID NOT NULL,
    document_status VARCHAR(32) NOT NULL DEFAULT 'Submitted',
    cart_revision   INT NOT NULL,
    idempotency_key VARCHAR(128) NOT NULL,
    input_hash      CHAR(64) NOT NULL,
    result_hash     CHAR(64) NOT NULL,
    currency_code   CHAR(3) NOT NULL DEFAULT 'IDR',
    gross_subtotal  NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_discount  NUMERIC(18,4) NOT NULL DEFAULT 0,
    taxable_base    NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_tax       NUMERIC(18,4) NOT NULL DEFAULT 0,
    net_payable     NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bonus_qty NUMERIC(18,6) NOT NULL DEFAULT 0,
    is_locked       BOOLEAN NOT NULL DEFAULT FALSE,
    locked_at_utc   TIMESTAMPTZ,
    trace_json      JSONB NOT NULL DEFAULT '[]'::jsonb,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      VARCHAR(128) NOT NULL,
    CONSTRAINT uq_sales_snap_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_sales_snap_idem UNIQUE (tenant_id, idempotency_key),
    FOREIGN KEY (tenant_id, cart_id) REFERENCES sales.sales_carts(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_commercial_snapshot_lines (
    id                    UUID PRIMARY KEY,
    tenant_id             UUID NOT NULL,
    snapshot_id           UUID NOT NULL,
    line_no               INT NOT NULL,
    product_id            UUID NOT NULL,
    uom_id                UUID NOT NULL,
    quantity              NUMERIC(18,6) NOT NULL,
    conversion_factor     NUMERIC(18,6) NOT NULL DEFAULT 1,
    base_unit_price       NUMERIC(18,4) NOT NULL,
    price_source_type     VARCHAR(40) NOT NULL,
    price_list_id         UUID,
    price_list_version_no INT,
    gross_amount          NUMERIC(18,4) NOT NULL DEFAULT 0,
    allocated_discount    NUMERIC(18,4) NOT NULL DEFAULT 0,
    net_before_tax        NUMERIC(18,4) NOT NULL DEFAULT 0,
    tax_rate_percent      NUMERIC(9,4) NOT NULL DEFAULT 0,
    tax_amount            NUMERIC(18,4) NOT NULL DEFAULT 0,
    line_net_payable      NUMERIC(18,4) NOT NULL DEFAULT 0,
    bonus_qty             NUMERIC(18,6) NOT NULL DEFAULT 0,
    reward_product_id     UUID,
    applied_promo_codes   TEXT NOT NULL DEFAULT '',
    FOREIGN KEY (tenant_id, snapshot_id) REFERENCES sales.sales_commercial_snapshots(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_commercial_overrides (
    id               UUID PRIMARY KEY,
    tenant_id        UUID NOT NULL,
    snapshot_id      UUID NOT NULL,
    line_no          INT NOT NULL,
    override_type    VARCHAR(32) NOT NULL,
    original_amount  NUMERIC(18,4) NOT NULL,
    requested_amount NUMERIC(18,4) NOT NULL,
    reason_code      VARCHAR(64) NOT NULL,
    comment          TEXT,
    status           VARCHAR(32) NOT NULL DEFAULT 'Pending',
    requested_by     VARCHAR(128) NOT NULL,
    reviewed_by      VARCHAR(128),
    decided_at_utc   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    FOREIGN KEY (tenant_id, snapshot_id) REFERENCES sales.sales_commercial_snapshots(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS sales.sales_return_commercial_links (
    id                             UUID PRIMARY KEY,
    tenant_id                      UUID NOT NULL,
    return_document_id             UUID NOT NULL,
    original_snapshot_id           UUID NOT NULL,
    original_line_no               INT NOT NULL,
    returned_qty                   NUMERIC(18,6) NOT NULL,
    proportional_discount_reversal NUMERIC(18,4) NOT NULL DEFAULT 0,
    proportional_tax_reversal      NUMERIC(18,4) NOT NULL DEFAULT 0,
    proportional_net_credit        NUMERIC(18,4) NOT NULL DEFAULT 0,
    created_at_utc                 TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by                     VARCHAR(128) NOT NULL,
    CONSTRAINT ck_sales_ret_qty CHECK (returned_qty > 0),
    FOREIGN KEY (tenant_id, original_snapshot_id) REFERENCES sales.sales_commercial_snapshots(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_sales_snap_doc ON sales.sales_commercial_snapshots (tenant_id, document_id);
CREATE INDEX IF NOT EXISTS idx_sales_snap_lines ON sales.sales_commercial_snapshot_lines (tenant_id, snapshot_id, line_no);
CREATE INDEX IF NOT EXISTS idx_sales_ret_link ON sales.sales_return_commercial_links (tenant_id, original_snapshot_id);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'sales_carts', 'sales_cart_lines',
        'sales_commercial_snapshots', 'sales_commercial_snapshot_lines',
        'sales_commercial_overrides', 'sales_return_commercial_links'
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
