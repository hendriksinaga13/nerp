# NERP Enterprise V3 — Finance & Accounting Architecture, 20-Table Catalog & ERD

Dokumen ini adalah spesifikasi arsitektur resmi dan permanen untuk modul **Finance & Accounting (`NERP.Modules.Finance`)** pada **NERP Enterprise V3** (standar **PSAK / IFRS**, PostgreSQL 16 Direct Relational + Fail-Closed `FORCE RLS`).

---

## 1. Entity-Relationship Diagram (ERD — 20 Tabel `finance.*`)

```mermaid
erDiagram
    ACCOUNTS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        varchar code UK
        varchar name
        varchar account_type "Asset|Liability|Equity|Revenue|Expense"
        uuid parent_account_id FK
        boolean is_postable
        boolean is_active
    }

    COST_CENTERS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        varchar code UK
        varchar name
        boolean is_active
    }

    FISCAL_PERIODS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        varchar code UK
        timestamptz start_date_utc
        timestamptz end_date_utc
        varchar status "OPEN|CLOSED|LOCKED"
        bigint version
    }

    JOURNAL_ENTRIES {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid fiscal_period_id FK
        varchar journal_number UK
        timestamptz posting_date_utc
        char currency_code
        varchar source_doc_type
        varchar source_doc_id
        uuid reverses_journal_id FK
        varchar idempotency_key UK
    }

    JOURNAL_LINES {
        uuid id PK
        uuid tenant_id
        uuid journal_entry_id FK
        uuid account_id FK
        uuid branch_id
        uuid cost_center_id FK
        numeric debit_amount "NUMERIC(18,4)"
        numeric credit_amount "NUMERIC(18,4)"
        int line_order
    }

    CASH_BANK_ACCOUNTS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid gl_account_id FK
        varchar code UK
        varchar name
        char currency_code
        numeric current_balance "NUMERIC(18,4)"
        bigint version
    }

    SUBLEDGER_DOCUMENTS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        varchar doc_kind "AR_INVOICE|AP_BILL"
        uuid party_id
        uuid control_account_id FK
        varchar source_doc_no
        char currency_code
        numeric total_amount "NUMERIC(18,4)"
        numeric settled_amount "NUMERIC(18,4)"
        date due_date
        uuid journal_entry_id FK
        bigint version
    }

    SUBLEDGER_SETTLEMENTS {
        uuid id PK
        uuid tenant_id
        uuid legal_entity_id
        uuid subledger_document_id FK
        uuid cash_bank_account_id FK
        numeric amount "NUMERIC(18,4)"
        uuid journal_entry_id FK
        varchar idempotency_key UK
    }

    EXCHANGE_RATES {
        uuid id PK
        uuid tenant_id
        char from_currency
        char to_currency
        varchar rate_type "BI_MID|TAX_KMK|SPOT"
        date effective_date
        numeric rate "NUMERIC(18,8)"
    }

    FX_REVALUATION_RUNS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid fiscal_period_id FK
        char target_currency
        numeric closing_rate "NUMERIC(18,8)"
        numeric total_unrealized_gain_loss "NUMERIC(18,4)"
        uuid journal_entry_id FK
    }

    BANK_STATEMENTS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid cash_bank_account_id FK
        varchar statement_no UK
        date period_start
        date period_end
        numeric opening_balance "NUMERIC(18,4)"
        numeric closing_balance "NUMERIC(18,4)"
        varchar status "IMPORTED|RECONCILED"
    }

    BANK_STATEMENT_LINES {
        uuid id PK
        uuid tenant_id
        uuid bank_statement_id FK
        date value_date
        varchar reference_no
        numeric amount "NUMERIC(18,4)"
        varchar match_status "UNMATCHED|MATCHED|RECONCILED"
        uuid matched_journal_line_id FK
    }

    CASH_TRANSFERS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        varchar transfer_no UK
        uuid from_cash_bank_id FK
        uuid to_cash_bank_id FK
        numeric source_amount "NUMERIC(18,4)"
        numeric target_amount "NUMERIC(18,4)"
        numeric fx_rate "NUMERIC(18,8)"
        uuid journal_entry_id FK
        varchar status "POSTED|REVERSED"
    }

    PETTY_CASH_VOUCHERS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid cash_bank_account_id FK
        uuid expense_account_id FK
        uuid cost_center_id FK
        varchar voucher_no UK
        numeric amount "NUMERIC(18,4)"
        varchar status "DRAFT|APPROVED|POSTED|REJECTED"
        uuid journal_entry_id FK
        varchar requested_by
        varchar approved_by
    }

    ASSET_CATEGORIES {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        varchar code UK
        varchar name
        varchar depreciation_method "STRAIGHT_LINE|DECLINING_BALANCE"
        int useful_life_months
        uuid asset_account_id FK
        uuid accum_depr_account_id FK
        uuid depr_expense_account_id FK
    }

    FIXED_ASSETS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid category_id FK
        uuid branch_id
        uuid cost_center_id FK
        varchar asset_code UK
        varchar name
        date acquisition_date
        numeric acquisition_cost "NUMERIC(18,4)"
        numeric salvage_value "NUMERIC(18,4)"
        numeric accumulated_depreciation "NUMERIC(18,4)"
        varchar status "ACTIVE|FULLY_DEPRECIATED|DISPOSED"
    }

    ASSET_DEPRECIATION_SCHEDULES {
        uuid id PK
        uuid tenant_id
        uuid fixed_asset_id FK
        uuid fiscal_period_id FK
        numeric depreciation_amount "NUMERIC(18,4)"
        numeric ending_book_value "NUMERIC(18,4)"
        varchar status "SCHEDULED|POSTED"
        uuid journal_entry_id FK
    }

    BUDGETS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        int fiscal_year
        varchar code UK
        varchar name
        varchar status "DRAFT|APPROVED|LOCKED"
    }

    BUDGET_LINES {
        uuid id PK
        uuid tenant_id
        uuid budget_id FK
        uuid account_id FK
        uuid cost_center_id FK
        uuid fiscal_period_id FK
        uuid branch_id
        numeric budget_amount "NUMERIC(18,4)"
        numeric encumbered_amount "NUMERIC(18,4)"
        numeric actual_amount "NUMERIC(18,4)"
    }

    PERIOD_CLOSING_CHECKLISTS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid fiscal_period_id FK
        boolean subledger_reconciled
        boolean bank_reconciled
        boolean depreciation_posted
        boolean fx_revalued
        uuid closing_journal_entry_id FK
        char financial_statement_sha256
    }

    ACCOUNTS ||--o{ ACCOUNTS : "parent_account_id"
    FISCAL_PERIODS ||--o{ JOURNAL_ENTRIES : "fiscal_period_id"
    JOURNAL_ENTRIES ||--o{ JOURNAL_ENTRIES : "reverses_journal_id"
    JOURNAL_ENTRIES ||--|{ JOURNAL_LINES : "journal_entry_id"
    ACCOUNTS ||--o{ JOURNAL_LINES : "account_id"
    COST_CENTERS ||--o{ JOURNAL_LINES : "cost_center_id"
    ACCOUNTS ||--o{ CASH_BANK_ACCOUNTS : "gl_account_id"
    ACCOUNTS ||--o{ SUBLEDGER_DOCUMENTS : "control_account_id"
    JOURNAL_ENTRIES ||--o{ SUBLEDGER_DOCUMENTS : "journal_entry_id"
    SUBLEDGER_DOCUMENTS ||--o{ SUBLEDGER_SETTLEMENTS : "subledger_document_id"
    CASH_BANK_ACCOUNTS ||--o{ SUBLEDGER_SETTLEMENTS : "cash_bank_account_id"
    JOURNAL_ENTRIES ||--o{ SUBLEDGER_SETTLEMENTS : "journal_entry_id"
    CASH_BANK_ACCOUNTS ||--o{ BANK_STATEMENTS : "cash_bank_account_id"
    BANK_STATEMENTS ||--|{ BANK_STATEMENT_LINES : "bank_statement_id"
    JOURNAL_LINES ||--o| BANK_STATEMENT_LINES : "matched_journal_line_id"
    CASH_BANK_ACCOUNTS ||--o{ CASH_TRANSFERS : "from_to_cash_bank_id"
    JOURNAL_ENTRIES ||--o| CASH_TRANSFERS : "journal_entry_id"
    CASH_BANK_ACCOUNTS ||--o{ PETTY_CASH_VOUCHERS : "cash_bank_account_id"
    ACCOUNTS ||--o{ PETTY_CASH_VOUCHERS : "expense_account_id"
    COST_CENTERS ||--o{ PETTY_CASH_VOUCHERS : "cost_center_id"
    JOURNAL_ENTRIES ||--o| PETTY_CASH_VOUCHERS : "journal_entry_id"
    FISCAL_PERIODS ||--o{ FX_REVALUATION_RUNS : "fiscal_period_id"
    JOURNAL_ENTRIES ||--o| FX_REVALUATION_RUNS : "journal_entry_id"
    ACCOUNTS ||--o{ ASSET_CATEGORIES : "coa_mapping"
    ASSET_CATEGORIES ||--o{ FIXED_ASSETS : "category_id"
    COST_CENTERS ||--o{ FIXED_ASSETS : "cost_center_id"
    FIXED_ASSETS ||--o{ ASSET_DEPRECIATION_SCHEDULES : "fixed_asset_id"
    FISCAL_PERIODS ||--o{ ASSET_DEPRECIATION_SCHEDULES : "fiscal_period_id"
    JOURNAL_ENTRIES ||--o| ASSET_DEPRECIATION_SCHEDULES : "journal_entry_id"
    BUDGETS ||--|{ BUDGET_LINES : "budget_id"
    ACCOUNTS ||--o{ BUDGET_LINES : "account_id"
    COST_CENTERS ||--o{ BUDGET_LINES : "cost_center_id"
    FISCAL_PERIODS ||--o{ BUDGET_LINES : "fiscal_period_id"
    FISCAL_PERIODS ||--o| PERIOD_CLOSING_CHECKLISTS : "fiscal_period_id"
    JOURNAL_ENTRIES ||--o| PERIOD_CLOSING_CHECKLISTS : "closing_journal_entry_id"
```

---

## 2. Alur Auto-GL Posting Lintas Modul (Decoupled Ports/Adapters)

```mermaid
flowchart LR
    SALES["Sales O2C\n(Invoice / Retur)"] -->|"Dr Piutang AR / Cr Penjualan & PPN\nDr HPP / Cr Persediaan"| GL["finance.journal_entries\n& finance.journal_lines\n(APPEND-ONLY IMMUTABLE)"]
    PROC["Procurement P2P\n(GRN / AP Bill)"] -->|"Dr Persediaan / Cr GRNI\nDr GRNI & PPN Masukan / Cr Hutang AP"| GL
    INV["Inventory\n(Adjustment / Transfer)"] -->|"Dr/Cr Selisih Stok & Persediaan"| GL
    HR["HRMS Payroll\n(Approve & Post)"] -->|"Dr Beban Gaji & BPJS\nCr Hutang Gaji, PPh 21, BPJS"| GL
    FA["Fixed Assets\n(Penyusutan Bulanan)"] -->|"Dr Beban Penyusutan\nCr Akumulasi Penyusutan"| GL
    TREAS["Treasury\n(AR/AP Settlement, Kas Kecil, FX)"] -->|"Dr/Cr Kas-Bank, AR/AP, Selisih Kurs"| GL

    GL --> RPT1["Trial Balance\n(Neraca Saldo)"]
    GL --> RPT2["Profit & Loss\n(Laba Rugi — PSAK 1)"]
    GL --> RPT3["Balance Sheet\n(Neraca — PSAK 1)"]
    GL --> RPT4["Cash Flow\n(Arus Kas — PSAK 2)"]
    GL --> RPT5["AR/AP Aging &\nBudget vs Actual"]
```

---

## 3. Katalog 20 Tabel `finance.*`

| # | Tabel | Status | Sub-Domain |
| :--- | :--- | :--- | :--- |
| 1 | `finance.accounts` | Live (`001`) | Core GL — Chart of Accounts (COA) Hierarkis |
| 2 | `finance.cost_centers` | Live (`001`) | Core GL — Pusat Biaya |
| 3 | `finance.fiscal_periods` | Live (`001`) | Core GL — Periode Fiskal (`OPEN`/`CLOSED`/`LOCKED`) |
| 4 | `finance.journal_entries` | Live (`001`) | Core GL — Header Jurnal (**Append-Only Immutable**) |
| 5 | `finance.journal_lines` | Live (`001`) | Core GL — Baris Jurnal (**Append-Only Immutable**) |
| 6 | `finance.cash_bank_accounts` | Live (`001`) | Treasury — Master Kas & Bank |
| 7 | `finance.subledger_documents` | Live (`001`) | AR/AP — Kartu Piutang & Hutang (+ `due_date` Aging) |
| 8 | `finance.subledger_settlements` | Live (`001`) | AR/AP — Pelunasan Piutang & Hutang |
| 9 | `finance.exchange_rates` | Wave FIN-1 | Multi-Currency — Kurs Harian BI/KMK/Spot (`NUMERIC(18,8)`) |
| 10 | `finance.fx_revaluation_runs` | Wave FIN-1 | Multi-Currency — Revaluasi Selisih Kurs (PSAK 10) |
| 11 | `finance.bank_statements` | Wave FIN-2 | Treasury — Header Rekening Koran Bank |
| 12 | `finance.bank_statement_lines` | Wave FIN-2 | Treasury — Baris Mutasi & 1-to-1 Rekonsiliasi Bank |
| 13 | `finance.cash_transfers` | Wave FIN-2 | Treasury — Transfer Antar Kas/Bank & Valas |
| 14 | `finance.petty_cash_vouchers` | Wave FIN-2 | Treasury — Kas Kecil dengan Approval SoD |
| 15 | `finance.asset_categories` | Wave FIN-3 | Fixed Assets — Kategori, Masa Manfaat & Mapping 3 COA |
| 16 | `finance.fixed_assets` | Wave FIN-3 | Fixed Assets — Register Aset Tetap (PSAK 16) |
| 17 | `finance.asset_depreciation_schedules` | Wave FIN-3 | Fixed Assets — Jadwal & Auto-GL Penyusutan Bulanan |
| 18 | `finance.budgets` | Wave FIN-3 | Budgeting — Header Anggaran Tahunan (SoD) |
| 19 | `finance.budget_lines` | Wave FIN-3 | Budgeting — Alokasi Anggaran per Akun/CC/Cabang/Periode |
| 20 | `finance.period_closing_checklists` | Wave FIN-3 | Closing — Checklist Tutup Buku + Year-End Retained Earnings + SHA-256 |
