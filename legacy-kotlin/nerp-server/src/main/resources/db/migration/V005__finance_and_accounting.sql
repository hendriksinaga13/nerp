-- =============================================================================
-- NERP Enterprise — Flyway Migration V005
-- Module 08: Finance & Accounting (Double-Entry Bookkeeping, Auto-Journal
-- Account Mappings, Accounting Periods & Closing, Cash/Bank Management,
-- Bank Reconciliation, and Tax Management / PPN)
-- =============================================================================

-- 1. Additional Indonesian Distribution Standard CoA Accounts
INSERT INTO chart_of_accounts (id, code, name, account_type, normal_balance, parent_id, is_postable) VALUES
    ('00000000-0000-4000-c000-000000001160', '1-1600', 'Uang Muka & Lebih Bayar Supplier', 'ASSET', 'DEBIT', '00000000-0000-4000-c000-000000001100', TRUE),
    ('00000000-0000-4000-c000-000000002150', '2-1500', 'Uang Muka & Lebih Bayar Pelanggan', 'LIABILITY', 'CREDIT', '00000000-0000-4000-c000-000000002000', TRUE),
    ('00000000-0000-4000-c000-000000006900', '6-9000', 'Beban Administrasi Bank & Umum', 'EXPENSE', 'DEBIT', '00000000-0000-4000-c000-000000006000', TRUE)
ON CONFLICT (code) DO NOTHING;

-- 2. Accounting Periods (Period Control & Closing Lock)
CREATE TABLE accounting_periods (
    id                 UUID PRIMARY KEY,
    period_code        VARCHAR(16) NOT NULL UNIQUE, -- e.g. '2026-04'
    fiscal_year        INT NOT NULL CHECK (fiscal_year BETWEEN 2000 AND 2100),
    period_month       INT NOT NULL CHECK (period_month BETWEEN 1 AND 12),
    start_date         DATE NOT NULL,
    end_date           DATE NOT NULL,
    status             VARCHAR(16) NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN', 'CLOSED')),
    closed_at          TIMESTAMPTZ,
    closed_by          UUID REFERENCES users(id),
    closing_journal_id UUID,
    notes              TEXT,
    created_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_accounting_periods_ym UNIQUE (fiscal_year, period_month),
    CONSTRAINT chk_accounting_periods_dates CHECK (end_date >= start_date)
);

CREATE INDEX idx_accounting_periods_dates ON accounting_periods (start_date, end_date);

-- 3. Configurable Account Mappings for Auto-Journaling Engine
CREATE TABLE account_mappings (
    mapping_key VARCHAR(48) PRIMARY KEY,
    description VARCHAR(200) NOT NULL,
    coa_id      UUID NOT NULL REFERENCES chart_of_accounts(id),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by  UUID REFERENCES users(id)
);

INSERT INTO account_mappings (mapping_key, description, coa_id) VALUES
    ('CASH_DEFAULT',       'Akun Kas Operasional Default',                       '00000000-0000-4000-c000-000000001110'),
    ('BANK_DEFAULT',       'Akun Bank Operasional Default',                      '00000000-0000-4000-c000-000000001120'),
    ('AR_TRADE',           'Piutang Usaha Pelanggan',                            '00000000-0000-4000-c000-000000001130'),
    ('GIRO_IN',            'Giro Mundur Masuk (Belum Cair)',                     '00000000-0000-4000-c000-000000001135'),
    ('INVENTORY',          'Persediaan Barang Dagang',                           '00000000-0000-4000-c000-000000001140'),
    ('PPN_INPUT',          'PPN Masukan (Pembelian)',                            '00000000-0000-4000-c000-000000001150'),
    ('SUPPLIER_ADVANCE',   'Uang Muka & Lebih Bayar Supplier',                   '00000000-0000-4000-c000-000000001160'),
    ('AP_TRADE',           'Hutang Usaha Supplier',                              '00000000-0000-4000-c000-000000002110'),
    ('GR_IR',              'Hutang Penerimaan Belum Ditagih (GR/IR Clearing)',   '00000000-0000-4000-c000-000000002120'),
    ('PPN_OUTPUT',         'PPN Keluaran (Penjualan)',                           '00000000-0000-4000-c000-000000002130'),
    ('GIRO_OUT',           'Giro Mundur Keluar',                                 '00000000-0000-4000-c000-000000002140'),
    ('CUSTOMER_ADVANCE',   'Uang Muka & Lebih Bayar Pelanggan',                  '00000000-0000-4000-c000-000000002150'),
    ('OPENING_EQUITY',     'Modal Disetor / Saldo Awal Ekuitas',                 '00000000-0000-4000-c000-000000003100'),
    ('RETAINED_EARNINGS',  'Laba Ditahan (Tujuan Period Closing)',               '00000000-0000-4000-c000-000000003200'),
    ('SALES_REVENUE',      'Penjualan Barang Dagang',                            '00000000-0000-4000-c000-000000004100'),
    ('SALES_RETURN',       'Retur Penjualan (Kontra Pendapatan)',                '00000000-0000-4000-c000-000000004200'),
    ('SALES_DISCOUNT',     'Diskon Penjualan (Kontra Pendapatan)',               '00000000-0000-4000-c000-000000004300'),
    ('COGS',               'Harga Pokok Penjualan (COGS)',                       '00000000-0000-4000-c000-000000005100'),
    ('INVENTORY_VARIANCE', 'Selisih Penyesuaian / Opname Persediaan',            '00000000-0000-4000-c000-000000005200')
ON CONFLICT (mapping_key) DO NOTHING;

-- 4. Double-Entry Journal Entries & Lines (Immutable Ledger)
CREATE TABLE journal_entries (
    id                     UUID PRIMARY KEY,
    journal_no             VARCHAR(48) NOT NULL UNIQUE,
    branch_id              UUID NOT NULL REFERENCES branches(id),
    period_id              UUID NOT NULL REFERENCES accounting_periods(id),
    entry_date             DATE NOT NULL,
    source_type            VARCHAR(32) NOT NULL,
    source_id              UUID,
    source_no              VARCHAR(64),
    cash_flow_category     VARCHAR(16) NOT NULL DEFAULT 'OPERATING' CHECK (cash_flow_category IN ('OPERATING', 'INVESTING', 'FINANCING')),
    description            TEXT NOT NULL,
    status                 VARCHAR(16) NOT NULL DEFAULT 'POSTED' CHECK (status IN ('POSTED', 'REVERSED')),
    total_debit            NUMERIC(19, 4) NOT NULL,
    total_credit           NUMERIC(19, 4) NOT NULL,
    reversed_journal_id    UUID REFERENCES journal_entries(id),
    reversed_by_journal_id UUID REFERENCES journal_entries(id),
    created_at             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by             UUID REFERENCES users(id),
    CONSTRAINT chk_journal_balanced CHECK (total_debit = total_credit AND total_debit > 0)
);

CREATE INDEX idx_journal_entries_branch_date ON journal_entries (branch_id, entry_date DESC);
CREATE INDEX idx_journal_entries_source ON journal_entries (source_type, source_id);
CREATE INDEX idx_journal_entries_period ON journal_entries (period_id, entry_date);

ALTER TABLE accounting_periods
    ADD CONSTRAINT fk_accounting_periods_closing_journal
    FOREIGN KEY (closing_journal_id) REFERENCES journal_entries(id);

CREATE TABLE journal_lines (
    id               UUID PRIMARY KEY,
    journal_entry_id UUID NOT NULL REFERENCES journal_entries(id),
    line_no          INT NOT NULL CHECK (line_no >= 1),
    coa_id           UUID NOT NULL REFERENCES chart_of_accounts(id),
    description      TEXT,
    debit            NUMERIC(19, 4) NOT NULL DEFAULT 0,
    credit           NUMERIC(19, 4) NOT NULL DEFAULT 0,
    is_reconciled    BOOLEAN NOT NULL DEFAULT FALSE,
    reconciled_at    TIMESTAMPTZ,
    CONSTRAINT uq_journal_lines_no UNIQUE (journal_entry_id, line_no),
    CONSTRAINT chk_journal_line_single_side CHECK (
        debit >= 0 AND credit >= 0 AND (
            (debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)
        )
    )
);

CREATE INDEX idx_journal_lines_coa ON journal_lines (coa_id, journal_entry_id);
CREATE INDEX idx_journal_lines_unreconciled ON journal_lines (coa_id, is_reconciled) WHERE is_reconciled = FALSE;

-- Enforce immutability of POSTED journals at PostgreSQL engine level
CREATE OR REPLACE FUNCTION fn_guard_journal_entries_immutable()
RETURNS TRIGGER AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'journal_entries bersifat immutable dan tidak dapat dihapus. Gunakan jurnal pembalik (reversing journal).';
    END IF;
    IF TG_OP = 'UPDATE' THEN
        IF OLD.status = 'POSTED'
           AND NEW.status = 'REVERSED'
           AND NEW.reversed_by_journal_id IS NOT NULL
           AND OLD.journal_no = NEW.journal_no
           AND OLD.branch_id = NEW.branch_id
           AND OLD.period_id = NEW.period_id
           AND OLD.entry_date = NEW.entry_date
           AND OLD.source_type = NEW.source_type
           AND OLD.source_id IS NOT DISTINCT FROM NEW.source_id
           AND OLD.source_no IS NOT DISTINCT FROM NEW.source_no
           AND OLD.description = NEW.description
           AND OLD.total_debit = NEW.total_debit
           AND OLD.total_credit = NEW.total_credit THEN
            RETURN NEW;
        END IF;
        RAISE EXCEPTION 'journal_entries yang telah POSTED tidak boleh diubah. Gunakan jurnal pembalik.';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_journal_entries_immutable
    BEFORE UPDATE OR DELETE ON journal_entries
    FOR EACH ROW EXECUTE FUNCTION fn_guard_journal_entries_immutable();

CREATE OR REPLACE FUNCTION fn_guard_journal_lines_immutable()
RETURNS TRIGGER AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'journal_lines bersifat immutable dan tidak dapat dihapus.';
    END IF;
    IF TG_OP = 'UPDATE' THEN
        IF OLD.journal_entry_id = NEW.journal_entry_id
           AND OLD.line_no = NEW.line_no
           AND OLD.coa_id = NEW.coa_id
           AND OLD.description IS NOT DISTINCT FROM NEW.description
           AND OLD.debit = NEW.debit
           AND OLD.credit = NEW.credit THEN
            RETURN NEW;
        END IF;
        RAISE EXCEPTION 'Nilai debit/kredit atau akun pada journal_lines tidak dapat diubah.';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_journal_lines_immutable
    BEFORE UPDATE OR DELETE ON journal_lines
    FOR EACH ROW EXECUTE FUNCTION fn_guard_journal_lines_immutable();

-- 5. Cash & Bank Management
CREATE TABLE cash_bank_accounts (
    id              UUID PRIMARY KEY,
    branch_id       UUID NOT NULL REFERENCES branches(id),
    code            VARCHAR(32) NOT NULL UNIQUE,
    name            VARCHAR(150) NOT NULL,
    account_type    VARCHAR(16) NOT NULL CHECK (account_type IN ('CASH', 'BANK')),
    bank_name       VARCHAR(120),
    account_number  VARCHAR(64),
    coa_id          UUID NOT NULL REFERENCES chart_of_accounts(id),
    opening_balance NUMERIC(19, 4) NOT NULL DEFAULT 0,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID REFERENCES users(id)
);

CREATE INDEX idx_cash_bank_accounts_branch ON cash_bank_accounts (branch_id, account_type);

CREATE TABLE cash_bank_transactions (
    id                   UUID PRIMARY KEY,
    tx_no                VARCHAR(48) NOT NULL UNIQUE,
    branch_id            UUID NOT NULL REFERENCES branches(id),
    tx_type              VARCHAR(20) NOT NULL CHECK (tx_type IN ('CASH_IN', 'CASH_OUT', 'BANK_TRANSFER')),
    cash_bank_account_id UUID NOT NULL REFERENCES cash_bank_accounts(id),
    counter_account_id   UUID REFERENCES cash_bank_accounts(id),
    counter_coa_id       UUID NOT NULL REFERENCES chart_of_accounts(id),
    tx_date              DATE NOT NULL,
    amount               NUMERIC(19, 4) NOT NULL CHECK (amount > 0),
    cash_flow_category   VARCHAR(16) NOT NULL DEFAULT 'OPERATING' CHECK (cash_flow_category IN ('OPERATING', 'INVESTING', 'FINANCING')),
    reference_no         VARCHAR(64),
    description          TEXT NOT NULL,
    journal_entry_id     UUID NOT NULL REFERENCES journal_entries(id),
    created_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by           UUID REFERENCES users(id)
);

CREATE INDEX idx_cash_bank_tx_branch_date ON cash_bank_transactions (branch_id, tx_date DESC);

-- 6. Bank Reconciliation
CREATE TABLE bank_reconciliations (
    id                      UUID PRIMARY KEY,
    reconciliation_no       VARCHAR(48) NOT NULL UNIQUE,
    branch_id               UUID NOT NULL REFERENCES branches(id),
    cash_bank_account_id    UUID NOT NULL REFERENCES cash_bank_accounts(id),
    statement_date          DATE NOT NULL,
    statement_balance       NUMERIC(19, 4) NOT NULL,
    book_balance            NUMERIC(19, 4) NOT NULL,
    cleared_balance         NUMERIC(19, 4) NOT NULL,
    outstanding_deposits    NUMERIC(19, 4) NOT NULL DEFAULT 0,
    outstanding_withdrawals NUMERIC(19, 4) NOT NULL DEFAULT 0,
    difference              NUMERIC(19, 4) NOT NULL DEFAULT 0,
    status                  VARCHAR(16) NOT NULL CHECK (status IN ('DRAFT', 'RECONCILED')),
    notes                   TEXT,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by              UUID REFERENCES users(id)
);

CREATE TABLE bank_reconciliation_items (
    id                UUID PRIMARY KEY,
    reconciliation_id UUID NOT NULL REFERENCES bank_reconciliations(id) ON DELETE CASCADE,
    journal_line_id   UUID NOT NULL REFERENCES journal_lines(id),
    amount_signed     NUMERIC(19, 4) NOT NULL,
    CONSTRAINT uq_bank_recon_line UNIQUE (reconciliation_id, journal_line_id)
);

-- 7. Tax Management (PPN Masukan / PPN Keluaran / Faktur Pajak)
CREATE TABLE tax_invoices (
    id               UUID PRIMARY KEY,
    tax_invoice_no   VARCHAR(64) NOT NULL,
    tax_type         VARCHAR(16) NOT NULL CHECK (tax_type IN ('INPUT_VAT', 'OUTPUT_VAT')),
    branch_id        UUID NOT NULL REFERENCES branches(id),
    partner_name     VARCHAR(180) NOT NULL,
    partner_npwp     VARCHAR(32),
    source_type      VARCHAR(32) NOT NULL,
    source_id        UUID,
    source_no        VARCHAR(64) NOT NULL,
    tax_date         DATE NOT NULL,
    dpp_amount       NUMERIC(19, 4) NOT NULL CHECK (dpp_amount >= 0),
    ppn_rate_percent NUMERIC(6, 2) NOT NULL DEFAULT 11.00,
    ppn_amount       NUMERIC(19, 4) NOT NULL CHECK (ppn_amount >= 0),
    status           VARCHAR(16) NOT NULL DEFAULT 'RECORDED' CHECK (status IN ('RECORDED', 'REPORTED', 'CREDITED')),
    created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       UUID REFERENCES users(id)
);

CREATE INDEX idx_tax_invoices_branch_date ON tax_invoices (branch_id, tax_type, tax_date);
