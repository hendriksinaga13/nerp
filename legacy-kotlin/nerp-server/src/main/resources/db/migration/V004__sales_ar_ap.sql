-- =============================================================================
-- NERP Enterprise — V004: Sales Management (O2C), Account Receivable & Account Payable
-- Target Database: PostgreSQL 16+
-- =============================================================================

CREATE TABLE sales_orders (
    id                     UUID PRIMARY KEY,
    so_no                  VARCHAR(64) NOT NULL UNIQUE,
    branch_id              UUID NOT NULL REFERENCES branches(id),
    warehouse_id           UUID NOT NULL REFERENCES warehouses(id),
    customer_id            UUID NOT NULL REFERENCES customers(id),
    salesman_id            UUID REFERENCES salesmen(id),
    order_type             VARCHAR(24) NOT NULL CHECK (order_type IN ('SALES_ORDER', 'TAKING_ORDER', 'CANVAS')),
    order_date             DATE NOT NULL,
    valuation_strategy     VARCHAR(16) NOT NULL DEFAULT 'FEFO' CHECK (valuation_strategy IN ('FEFO', 'FIFO')),
    status                 VARCHAR(24) NOT NULL,
    credit_approval_reason TEXT,
    subtotal               NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (subtotal >= 0),
    discount_total         NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (discount_total >= 0),
    tax_total              NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (tax_total >= 0),
    grand_total            NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (grand_total >= 0),
    notes                  TEXT,
    approved_by            UUID REFERENCES users(id),
    approved_at            TIMESTAMPTZ,
    version                BIGINT NOT NULL DEFAULT 0,
    created_at             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by             UUID REFERENCES users(id)
);

CREATE INDEX idx_sales_orders_branch_status ON sales_orders (branch_id, status, order_date DESC);
CREATE INDEX idx_sales_orders_customer ON sales_orders (customer_id, status);

CREATE TABLE sales_order_items (
    id               UUID PRIMARY KEY,
    so_id            UUID NOT NULL REFERENCES sales_orders(id) ON DELETE CASCADE,
    product_id       UUID NOT NULL REFERENCES products(id),
    uom_id           UUID NOT NULL REFERENCES uoms(id),
    base_multiplier  NUMERIC(19, 6) NOT NULL CHECK (base_multiplier > 0),
    ordered_qty      NUMERIC(19, 6) NOT NULL CHECK (ordered_qty > 0),
    delivered_qty    NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (delivered_qty >= 0 AND delivered_qty <= ordered_qty),
    unit_price       NUMERIC(19, 4) NOT NULL CHECK (unit_price >= 0),
    disc_percent_1   NUMERIC(7, 4) NOT NULL DEFAULT 0,
    disc_percent_2   NUMERIC(7, 4) NOT NULL DEFAULT 0,
    disc_flat_amount NUMERIC(19, 4) NOT NULL DEFAULT 0,
    discount_amount  NUMERIC(19, 4) NOT NULL DEFAULT 0,
    tax_rate_percent NUMERIC(7, 4) NOT NULL DEFAULT 11,
    tax_amount       NUMERIC(19, 4) NOT NULL DEFAULT 0,
    line_total       NUMERIC(19, 4) NOT NULL DEFAULT 0,
    is_bonus         BOOLEAN NOT NULL DEFAULT FALSE
);

CREATE TABLE delivery_orders (
    id             UUID PRIMARY KEY,
    do_no          VARCHAR(64) NOT NULL UNIQUE,
    sales_order_id UUID NOT NULL REFERENCES sales_orders(id),
    branch_id      UUID NOT NULL REFERENCES branches(id),
    warehouse_id   UUID NOT NULL REFERENCES warehouses(id),
    delivery_date  DATE NOT NULL,
    status         VARCHAR(24) NOT NULL,
    total_cogs     NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_cogs >= 0),
    driver_name    VARCHAR(120),
    vehicle_no     VARCHAR(40),
    notes          TEXT,
    invoiced       BOOLEAN NOT NULL DEFAULT FALSE,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     UUID REFERENCES users(id)
);

CREATE TABLE delivery_order_items (
    id                  UUID PRIMARY KEY,
    delivery_order_id   UUID NOT NULL REFERENCES delivery_orders(id) ON DELETE CASCADE,
    sales_order_item_id UUID NOT NULL REFERENCES sales_order_items(id),
    product_id          UUID NOT NULL REFERENCES products(id),
    uom_id              UUID NOT NULL REFERENCES uoms(id),
    delivered_qty       NUMERIC(19, 6) NOT NULL CHECK (delivered_qty > 0),
    delivered_qty_base  NUMERIC(19, 6) NOT NULL CHECK (delivered_qty_base > 0),
    cogs_amount         NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (cogs_amount >= 0)
);

CREATE TABLE sales_invoices (
    id                UUID PRIMARY KEY,
    si_no             VARCHAR(64) NOT NULL UNIQUE,
    sales_order_id    UUID NOT NULL REFERENCES sales_orders(id),
    delivery_order_id UUID NOT NULL UNIQUE REFERENCES delivery_orders(id),
    branch_id         UUID NOT NULL REFERENCES branches(id),
    customer_id       UUID NOT NULL REFERENCES customers(id),
    salesman_id       UUID REFERENCES salesmen(id),
    invoice_date      DATE NOT NULL,
    due_date          DATE NOT NULL,
    status            VARCHAR(24) NOT NULL,
    subtotal          NUMERIC(19, 4) NOT NULL CHECK (subtotal >= 0),
    discount_total    NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (discount_total >= 0),
    tax_total         NUMERIC(19, 4) NOT NULL CHECK (tax_total >= 0),
    grand_total       NUMERIC(19, 4) NOT NULL CHECK (grand_total >= 0),
    total_cogs        NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_cogs >= 0),
    notes             TEXT,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID REFERENCES users(id)
);

CREATE INDEX idx_sales_invoices_branch_date ON sales_invoices (branch_id, invoice_date DESC);

CREATE TABLE sales_returns (
    id               UUID PRIMARY KEY,
    return_no        VARCHAR(64) NOT NULL UNIQUE,
    sales_invoice_id UUID NOT NULL REFERENCES sales_invoices(id),
    branch_id        UUID NOT NULL REFERENCES branches(id),
    warehouse_id     UUID NOT NULL REFERENCES warehouses(id),
    customer_id      UUID NOT NULL REFERENCES customers(id),
    return_date      DATE NOT NULL,
    status           VARCHAR(24) NOT NULL,
    reason           TEXT NOT NULL,
    total_amount     NUMERIC(19, 4) NOT NULL CHECK (total_amount >= 0),
    total_cogs       NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_cogs >= 0),
    created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       UUID REFERENCES users(id)
);

-- =============================================================================
-- Module 06: Account Receivable (AR) & Giro Instruments
-- =============================================================================

CREATE TABLE ar_ledgers (
    id                   UUID PRIMARY KEY,
    branch_id            UUID NOT NULL REFERENCES branches(id),
    customer_id          UUID NOT NULL REFERENCES customers(id),
    sales_invoice_id     UUID NOT NULL UNIQUE REFERENCES sales_invoices(id),
    invoice_no           VARCHAR(64) NOT NULL,
    invoice_date         DATE NOT NULL,
    due_date             DATE NOT NULL,
    original_amount      NUMERIC(19, 4) NOT NULL CHECK (original_amount >= 0),
    paid_amount          NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (paid_amount >= 0),
    return_credit_amount NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (return_credit_amount >= 0),
    balance_amount       NUMERIC(19, 4) GENERATED ALWAYS AS (GREATEST(original_amount - paid_amount - return_credit_amount, 0)) STORED,
    status               VARCHAR(16) NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN', 'PARTIAL', 'PAID')),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_ar_ledgers_customer_status ON ar_ledgers (customer_id, status, due_date);
CREATE INDEX idx_ar_ledgers_branch_status ON ar_ledgers (branch_id, status, due_date);

CREATE TABLE customer_payments (
    id                 UUID PRIMARY KEY,
    payment_no         VARCHAR(64) NOT NULL UNIQUE,
    branch_id          UUID NOT NULL REFERENCES branches(id),
    customer_id        UUID NOT NULL REFERENCES customers(id),
    salesman_id        UUID REFERENCES salesmen(id),
    payment_method_id  UUID NOT NULL REFERENCES payment_methods(id),
    payment_date       DATE NOT NULL,
    total_amount       NUMERIC(19, 4) NOT NULL CHECK (total_amount > 0),
    allocated_amount   NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (allocated_amount >= 0),
    overpayment_amount NUMERIC(19, 4) GENERATED ALWAYS AS (GREATEST(total_amount - allocated_amount, 0)) STORED,
    reference_no       VARCHAR(80),
    notes              TEXT,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by         UUID REFERENCES users(id),
    CONSTRAINT chk_customer_payments_alloc CHECK (allocated_amount <= total_amount)
);

CREATE TABLE ar_payment_allocations (
    id                  UUID PRIMARY KEY,
    customer_payment_id UUID NOT NULL REFERENCES customer_payments(id) ON DELETE CASCADE,
    ar_ledger_id        UUID NOT NULL REFERENCES ar_ledgers(id),
    allocated_amount    NUMERIC(19, 4) NOT NULL CHECK (allocated_amount > 0),
    is_reversed         BOOLEAN NOT NULL DEFAULT FALSE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE giro_instruments (
    id                  UUID PRIMARY KEY,
    customer_payment_id UUID NOT NULL UNIQUE REFERENCES customer_payments(id) ON DELETE CASCADE,
    giro_no             VARCHAR(64) NOT NULL,
    bank_name           VARCHAR(100),
    due_date            DATE NOT NULL,
    amount              NUMERIC(19, 4) NOT NULL CHECK (amount > 0),
    status              VARCHAR(16) NOT NULL DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'CLEARED', 'BOUNCED')),
    cleared_at          TIMESTAMPTZ,
    bounced_reason      TEXT,
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- =============================================================================
-- Module 07: Account Payable (AP)
-- =============================================================================

CREATE TABLE ap_ledgers (
    id                  UUID PRIMARY KEY,
    branch_id           UUID NOT NULL REFERENCES branches(id),
    supplier_id         UUID NOT NULL REFERENCES suppliers(id),
    purchase_invoice_id UUID NOT NULL UNIQUE REFERENCES purchase_invoices(id),
    invoice_no          VARCHAR(64) NOT NULL,
    invoice_date        DATE NOT NULL,
    due_date            DATE NOT NULL,
    original_amount     NUMERIC(19, 4) NOT NULL CHECK (original_amount >= 0),
    paid_amount         NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (paid_amount >= 0),
    return_debit_amount NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (return_debit_amount >= 0),
    balance_amount      NUMERIC(19, 4) GENERATED ALWAYS AS (GREATEST(original_amount - paid_amount - return_debit_amount, 0)) STORED,
    status              VARCHAR(16) NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN', 'PARTIAL', 'PAID')),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_ap_ledgers_supplier_status ON ap_ledgers (supplier_id, status, due_date);
CREATE INDEX idx_ap_ledgers_branch_status ON ap_ledgers (branch_id, status, due_date);

CREATE TABLE supplier_payments (
    id                 UUID PRIMARY KEY,
    payment_no         VARCHAR(64) NOT NULL UNIQUE,
    branch_id          UUID NOT NULL REFERENCES branches(id),
    supplier_id        UUID NOT NULL REFERENCES suppliers(id),
    payment_method_id  UUID NOT NULL REFERENCES payment_methods(id),
    payment_date       DATE NOT NULL,
    total_amount       NUMERIC(19, 4) NOT NULL CHECK (total_amount > 0),
    allocated_amount   NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (allocated_amount >= 0),
    unallocated_amount NUMERIC(19, 4) GENERATED ALWAYS AS (GREATEST(total_amount - allocated_amount, 0)) STORED,
    reference_no       VARCHAR(80),
    notes              TEXT,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by         UUID REFERENCES users(id),
    CONSTRAINT chk_supplier_payments_alloc CHECK (allocated_amount <= total_amount)
);

CREATE TABLE ap_payment_allocations (
    id                  UUID PRIMARY KEY,
    supplier_payment_id UUID NOT NULL REFERENCES supplier_payments(id) ON DELETE CASCADE,
    ap_ledger_id        UUID NOT NULL REFERENCES ap_ledgers(id),
    allocated_amount    NUMERIC(19, 4) NOT NULL CHECK (allocated_amount > 0),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
