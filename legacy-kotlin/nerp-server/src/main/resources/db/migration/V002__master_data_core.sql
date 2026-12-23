-- =============================================================================
-- NERP Enterprise — V002: Core Master Data (Module 02)
-- Target Database: PostgreSQL 16+
-- Covers: Divisions, Departments (link), Categories, Brands, UoMs, Products,
-- Product UoMs (>=3 levels), Product Prices (Tiered/Branch/Group/Period/UoM),
-- Customer Groups, Warehouses, Salesmen, Customers, Suppliers, Distribution
-- Routes, Route Customers, Promo Groups, Chart of Accounts, Payment Methods.
-- =============================================================================

CREATE TABLE divisions (
    id          UUID PRIMARY KEY,
    code        VARCHAR(32) NOT NULL UNIQUE,
    name        VARCHAR(150) NOT NULL,
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID,
    deleted_at  TIMESTAMPTZ
);

ALTER TABLE departments
    ADD COLUMN IF NOT EXISTS division_id UUID REFERENCES divisions(id);

CREATE TABLE categories (
    id          UUID PRIMARY KEY,
    code        VARCHAR(32) NOT NULL UNIQUE,
    name        VARCHAR(150) NOT NULL,
    parent_id   UUID REFERENCES categories(id),
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID,
    deleted_at  TIMESTAMPTZ
);

CREATE TABLE brands (
    id          UUID PRIMARY KEY,
    code        VARCHAR(32) NOT NULL UNIQUE,
    name        VARCHAR(150) NOT NULL,
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID,
    deleted_at  TIMESTAMPTZ
);

CREATE TABLE uoms (
    id          UUID PRIMARY KEY,
    code        VARCHAR(24) NOT NULL UNIQUE,
    name        VARCHAR(80) NOT NULL,
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID,
    deleted_at  TIMESTAMPTZ
);

CREATE TABLE products (
    id                 UUID PRIMARY KEY,
    sku                VARCHAR(64) NOT NULL UNIQUE,
    name               VARCHAR(220) NOT NULL,
    description        TEXT,
    category_id        UUID NOT NULL REFERENCES categories(id),
    brand_id           UUID NOT NULL REFERENCES brands(id),
    default_buy_price  NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (default_buy_price >= 0),
    default_sell_price NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (default_sell_price >= 0),
    tax_rate_percent   NUMERIC(7, 4) NOT NULL DEFAULT 11.0000 CHECK (tax_rate_percent >= 0 AND tax_rate_percent <= 100),
    track_batch        BOOLEAN NOT NULL DEFAULT TRUE,
    track_expired      BOOLEAN NOT NULL DEFAULT TRUE,
    min_stock_qty      NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (min_stock_qty >= 0),
    max_stock_qty      NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (max_stock_qty >= 0),
    reorder_point_qty  NUMERIC(19, 6) NOT NULL DEFAULT 0 CHECK (reorder_point_qty >= 0),
    is_active          BOOLEAN NOT NULL DEFAULT TRUE,
    version            BIGINT NOT NULL DEFAULT 0,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by         UUID,
    updated_by         UUID,
    deleted_at         TIMESTAMPTZ
);

CREATE INDEX idx_products_cat_brand ON products (category_id, brand_id) WHERE deleted_at IS NULL;
CREATE INDEX idx_products_name ON products (name) WHERE deleted_at IS NULL;

CREATE TABLE product_uoms (
    id              UUID PRIMARY KEY,
    product_id      UUID NOT NULL REFERENCES products(id) ON DELETE CASCADE,
    uom_id          UUID NOT NULL REFERENCES uoms(id),
    level           INT NOT NULL CHECK (level >= 1),
    base_multiplier NUMERIC(19, 6) NOT NULL CHECK (base_multiplier > 0),
    is_base         BOOLEAN NOT NULL DEFAULT FALSE,
    barcode         VARCHAR(64),
    CONSTRAINT uq_product_uoms_product_uom UNIQUE (product_id, uom_id),
    CONSTRAINT uq_product_uoms_product_level UNIQUE (product_id, level),
    CONSTRAINT chk_product_uoms_base_mult CHECK (NOT is_base OR base_multiplier = 1)
);

CREATE UNIQUE INDEX uq_product_uoms_single_base
    ON product_uoms (product_id) WHERE is_base = TRUE;
CREATE UNIQUE INDEX uq_product_uoms_barcode
    ON product_uoms (barcode) WHERE barcode IS NOT NULL;

CREATE TABLE customer_groups (
    id                       UUID PRIMARY KEY,
    code                     VARCHAR(32) NOT NULL UNIQUE,
    name                     VARCHAR(150) NOT NULL,
    default_discount_percent NUMERIC(7, 4) NOT NULL DEFAULT 0 CHECK (default_discount_percent >= 0 AND default_discount_percent <= 100),
    is_active                BOOLEAN NOT NULL DEFAULT TRUE,
    version                  BIGINT NOT NULL DEFAULT 0,
    created_at               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by               UUID,
    updated_by               UUID,
    deleted_at               TIMESTAMPTZ
);

CREATE TABLE warehouses (
    id             UUID PRIMARY KEY,
    branch_id      UUID NOT NULL REFERENCES branches(id),
    code           VARCHAR(32) NOT NULL,
    name           VARCHAR(150) NOT NULL,
    warehouse_type VARCHAR(24) NOT NULL DEFAULT 'MAIN' CHECK (warehouse_type IN ('MAIN', 'TRANSIT', 'CANVAS', 'RETURN')),
    address        TEXT,
    is_active      BOOLEAN NOT NULL DEFAULT TRUE,
    version        BIGINT NOT NULL DEFAULT 0,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     UUID,
    updated_by     UUID,
    deleted_at     TIMESTAMPTZ,
    CONSTRAINT uq_warehouses_branch_code UNIQUE (branch_id, code)
);

CREATE INDEX idx_warehouses_branch ON warehouses (branch_id) WHERE deleted_at IS NULL;

CREATE TABLE salesmen (
    id          UUID PRIMARY KEY,
    code        VARCHAR(32) NOT NULL UNIQUE,
    name        VARCHAR(150) NOT NULL,
    branch_id   UUID NOT NULL REFERENCES branches(id),
    division_id UUID REFERENCES divisions(id),
    user_id     UUID REFERENCES users(id),
    phone       VARCHAR(40),
    sales_type  VARCHAR(24) NOT NULL DEFAULT 'TAKING_ORDER' CHECK (sales_type IN ('TAKING_ORDER', 'CANVAS', 'HYBRID')),
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID,
    deleted_at  TIMESTAMPTZ
);

CREATE INDEX idx_salesmen_branch ON salesmen (branch_id) WHERE deleted_at IS NULL;

CREATE TABLE customers (
    id                UUID PRIMARY KEY,
    code              VARCHAR(40) NOT NULL UNIQUE,
    name              VARCHAR(200) NOT NULL,
    customer_group_id UUID NOT NULL REFERENCES customer_groups(id),
    branch_id         UUID NOT NULL REFERENCES branches(id),
    salesman_id       UUID REFERENCES salesmen(id),
    address           TEXT,
    city              VARCHAR(100),
    phone             VARCHAR(40),
    email             VARCHAR(180),
    npwp              VARCHAR(32),
    is_pkp            BOOLEAN NOT NULL DEFAULT FALSE,
    credit_limit      NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (credit_limit >= 0),
    credit_days       INT NOT NULL DEFAULT 0 CHECK (credit_days >= 0),
    is_credit_blocked BOOLEAN NOT NULL DEFAULT FALSE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID,
    updated_by        UUID,
    deleted_at        TIMESTAMPTZ
);

CREATE INDEX idx_customers_branch_group ON customers (branch_id, customer_group_id) WHERE deleted_at IS NULL;

CREATE TABLE suppliers (
    id                UUID PRIMARY KEY,
    code              VARCHAR(40) NOT NULL UNIQUE,
    name              VARCHAR(200) NOT NULL,
    address           TEXT,
    city              VARCHAR(100),
    phone             VARCHAR(40),
    email             VARCHAR(180),
    npwp              VARCHAR(32),
    is_pkp            BOOLEAN NOT NULL DEFAULT FALSE,
    payment_term_days INT NOT NULL DEFAULT 30 CHECK (payment_term_days >= 0),
    bank_name         VARCHAR(100),
    bank_account_no   VARCHAR(64),
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID,
    updated_by        UUID,
    deleted_at        TIMESTAMPTZ
);

-- Multi-dimensional Tiered Pricing: Product + UoM + PriceType + Branch? + CustomerGroup? + MinQty + Effective Period
CREATE TABLE product_prices (
    id                UUID PRIMARY KEY,
    product_id        UUID NOT NULL REFERENCES products(id) ON DELETE CASCADE,
    uom_id            UUID NOT NULL REFERENCES uoms(id),
    price_type        VARCHAR(16) NOT NULL CHECK (price_type IN ('SELL', 'BUY')),
    branch_id         UUID REFERENCES branches(id),
    customer_group_id UUID REFERENCES customer_groups(id),
    min_qty           NUMERIC(19, 6) NOT NULL DEFAULT 1 CHECK (min_qty >= 1),
    unit_price        NUMERIC(19, 4) NOT NULL CHECK (unit_price >= 0),
    effective_from    DATE NOT NULL,
    effective_to      DATE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID,
    updated_by        UUID,
    CONSTRAINT chk_product_prices_period CHECK (effective_to IS NULL OR effective_to >= effective_from)
);

CREATE INDEX idx_product_prices_lookup
    ON product_prices (product_id, uom_id, price_type, effective_from, effective_to)
    WHERE is_active = TRUE;

CREATE TABLE distribution_routes (
    id          UUID PRIMARY KEY,
    code        VARCHAR(32) NOT NULL UNIQUE,
    name        VARCHAR(150) NOT NULL,
    branch_id   UUID NOT NULL REFERENCES branches(id),
    salesman_id UUID REFERENCES salesmen(id),
    visit_day   VARCHAR(16) NOT NULL CHECK (visit_day IN ('MONDAY','TUESDAY','WEDNESDAY','THURSDAY','FRIDAY','SATURDAY','SUNDAY')),
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID,
    deleted_at  TIMESTAMPTZ
);

CREATE TABLE route_customers (
    route_id    UUID NOT NULL REFERENCES distribution_routes(id) ON DELETE CASCADE,
    customer_id UUID NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    stop_order  INT NOT NULL DEFAULT 1 CHECK (stop_order >= 1),
    PRIMARY KEY (route_id, customer_id)
);

CREATE TABLE promo_groups (
    id             UUID PRIMARY KEY,
    code           VARCHAR(32) NOT NULL UNIQUE,
    name           VARCHAR(150) NOT NULL,
    promo_type     VARCHAR(24) NOT NULL CHECK (promo_type IN ('DISCOUNT_PERCENT', 'DISCOUNT_AMOUNT', 'BONUS_PRODUCT', 'BUNDLE')),
    discount_value NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (discount_value >= 0),
    effective_from DATE NOT NULL,
    effective_to   DATE,
    is_active      BOOLEAN NOT NULL DEFAULT TRUE,
    version        BIGINT NOT NULL DEFAULT 0,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     UUID,
    updated_by     UUID,
    deleted_at     TIMESTAMPTZ,
    CONSTRAINT chk_promo_groups_period CHECK (effective_to IS NULL OR effective_to >= effective_from)
);

CREATE TABLE chart_of_accounts (
    id             UUID PRIMARY KEY,
    code           VARCHAR(32) NOT NULL UNIQUE,
    name           VARCHAR(180) NOT NULL,
    account_type   VARCHAR(24) NOT NULL CHECK (account_type IN ('ASSET', 'LIABILITY', 'EQUITY', 'REVENUE', 'COGS', 'EXPENSE')),
    normal_balance VARCHAR(12) NOT NULL CHECK (normal_balance IN ('DEBIT', 'CREDIT')),
    parent_id      UUID REFERENCES chart_of_accounts(id),
    is_postable    BOOLEAN NOT NULL DEFAULT TRUE,
    is_active      BOOLEAN NOT NULL DEFAULT TRUE,
    version        BIGINT NOT NULL DEFAULT 0,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by     UUID,
    updated_by     UUID,
    deleted_at     TIMESTAMPTZ
);

CREATE INDEX idx_coa_type_parent ON chart_of_accounts (account_type, parent_id) WHERE deleted_at IS NULL;

CREATE TABLE payment_methods (
    id                UUID PRIMARY KEY,
    code              VARCHAR(32) NOT NULL UNIQUE,
    name              VARCHAR(120) NOT NULL,
    method_type       VARCHAR(24) NOT NULL CHECK (method_type IN ('CASH', 'BANK_TRANSFER', 'GIRO', 'CREDIT')),
    coa_id            UUID REFERENCES chart_of_accounts(id),
    requires_clearing BOOLEAN NOT NULL DEFAULT FALSE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    version           BIGINT NOT NULL DEFAULT 0,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID,
    updated_by        UUID,
    deleted_at        TIMESTAMPTZ
);

-- =============================================================================
-- Standard Reference Seeds (UoMs, Customer Groups, Indonesian Distribution CoA, Payment Methods)
-- =============================================================================

INSERT INTO uoms (id, code, name) VALUES
    ('00000000-0000-4000-a000-000000000001', 'PCS', 'Pieces'),
    ('00000000-0000-4000-a000-000000000002', 'PACK', 'Pack'),
    ('00000000-0000-4000-a000-000000000003', 'BOX', 'Box'),
    ('00000000-0000-4000-a000-000000000004', 'LSN', 'Lusin'),
    ('00000000-0000-4000-a000-000000000005', 'CTN', 'Karton'),
    ('00000000-0000-4000-a000-000000000006', 'KG', 'Kilogram'),
    ('00000000-0000-4000-a000-000000000007', 'GR', 'Gram'),
    ('00000000-0000-4000-a000-000000000008', 'LTR', 'Liter');

INSERT INTO customer_groups (id, code, name, default_discount_percent) VALUES
    ('00000000-0000-4000-b000-000000000001', 'GENERAL', 'Pelanggan Umum', 0.0000),
    ('00000000-0000-4000-b000-000000000002', 'RETAIL', 'Toko Retail / GT', 2.0000),
    ('00000000-0000-4000-b000-000000000003', 'WHOLESALE', 'Grosir / Agen', 5.0000),
    ('00000000-0000-4000-b000-000000000004', 'MODERN_TRADE', 'Modern Trade / Supermarket', 7.5000);

INSERT INTO chart_of_accounts (id, code, name, account_type, normal_balance, parent_id, is_postable) VALUES
    ('00000000-0000-4000-c000-000000001000', '1-0000', 'ASET', 'ASSET', 'DEBIT', NULL, FALSE),
    ('00000000-0000-4000-c000-000000001100', '1-1000', 'Aset Lancar', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001000', FALSE),
    ('00000000-0000-4000-c000-000000001110', '1-1100', 'Kas Kecil & Kas Operasional', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),
    ('00000000-0000-4000-c000-000000001120', '1-1200', 'Bank Operasional', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),
    ('00000000-0000-4000-c000-000000001130', '1-1300', 'Piutang Usaha', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),
    ('00000000-0000-4000-c000-000000001135', '1-1350', 'Giro Mundur Masuk', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),
    ('00000000-0000-4000-c000-000000001140', '1-1400', 'Persediaan Barang Dagang', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),
    ('00000000-0000-4000-c000-000000001150', '1-1500', 'PPN Masukan', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),

    ('00000000-0000-4000-c000-000000002000', '2-0000', 'LIABILITAS', 'LIABILITY', 'CREDIT', NULL, FALSE),
    ('00000000-0000-4000-c000-000000002110', '2-1100', 'Hutang Usaha', 'LIABILITY', 'CREDIT', '00000000-0000-4000-c000-000000002000', TRUE),
    ('00000000-0000-4000-c000-000000002120', '2-1200', 'Hutang Penerimaan Belum Ditagih (GR/IR)', 'LIABILITY', 'CREDIT', '00000000-0000-4000-c000-000000002000', TRUE),
    ('00000000-0000-4000-c000-000000002130', '2-1300', 'PPN Keluaran', 'LIABILITY', 'CREDIT', '00000000-0000-4000-c000-000000002000', TRUE),
    ('00000000-0000-4000-c000-000000002140', '2-1400', 'Giro Mundur Keluar', 'LIABILITY', 'CREDIT', '00000000-0000-4000-c000-000000002000', TRUE),

    ('00000000-0000-4000-c000-000000003000', '3-0000', 'EKUITAS', 'EQUITY', 'CREDIT', NULL, FALSE),
    ('00000000-0000-4000-c000-000000003100', '3-1000', 'Modal Disetor', 'EQUITY', 'CREDIT', '00000000-0000-4000-c000-000000003000', TRUE),
    ('00000000-0000-4000-c000-000000003200', '3-2000', 'Laba Ditahan', 'EQUITY', 'CREDIT', '00000000-0000-4000-c000-000000003000', TRUE),

    ('00000000-0000-4000-c000-000000004000', '4-0000', 'PENDAPATAN', 'REVENUE', 'CREDIT', NULL, FALSE),
    ('00000000-0000-4000-c000-000000004100', '4-1000', 'Penjualan Barang Dagang', 'REVENUE', 'CREDIT', '00000000-0000-4000-c000-000000004000', TRUE),
    ('00000000-0000-4000-c000-000000004200', '4-2000', 'Retur Penjualan', 'REVENUE', 'DEBIT', '00000000-0000-4000-c000-000000004000', TRUE),
    ('00000000-0000-4000-c000-000000004300', '4-3000', 'Diskon Penjualan', 'REVENUE', 'DEBIT', '00000000-0000-4000-c000-000000004000', TRUE),

    ('00000000-0000-4000-c000-000000005000', '5-0000', 'HARGA POKOK PENJUALAN', 'COGS', 'DEBIT', NULL, FALSE),
    ('00000000-0000-4000-c000-000000005100', '5-1000', 'Harga Pokok Penjualan (COGS)', 'COGS', 'DEBIT', '00000000-0000-4000-c000-000000005000', TRUE),
    ('00000000-0000-4000-c000-000000005200', '5-2000', 'Selisih Penyesuaian Persediaan', 'COGS', 'DEBIT', '00000000-0000-4000-c000-000000005000', TRUE),

    ('00000000-0000-4000-c000-000000006000', '6-0000', 'BEBAN OPERASIONAL', 'EXPENSE', 'DEBIT', NULL, FALSE),
    ('00000000-0000-4000-c000-000000006100', '6-1000', 'Beban Gaji & Tunjangan', 'EXPENSE', 'DEBIT', '00000000-0000-4000-c000-000000006000', TRUE),
    ('00000000-0000-4000-c000-000000006200', '6-2000', 'Beban Distribusi & Logistik', 'EXPENSE', 'DEBIT', '00000000-0000-4000-c000-000000006000', TRUE);

INSERT INTO payment_methods (id, code, name, method_type, coa_id, requires_clearing) VALUES
    ('00000000-0000-4000-d000-000000000001', 'CASH', 'Tunai / Kas', 'CASH', '00000000-0000-4000-c000-000000001110', FALSE),
    ('00000000-0000-4000-d000-000000000002', 'BANK_TRF', 'Transfer Bank', 'BANK_TRANSFER', '00000000-0000-4000-c000-000000001120', FALSE),
    ('00000000-0000-4000-d000-000000000003', 'GIRO', 'Giro Mundur', 'GIRO', '00000000-0000-4000-c000-000000001135', TRUE),
    ('00000000-0000-4000-d000-000000000004', 'CREDIT', 'Kredit / Tempo', 'CREDIT', '00000000-0000-4000-c000-000000001130', FALSE);
