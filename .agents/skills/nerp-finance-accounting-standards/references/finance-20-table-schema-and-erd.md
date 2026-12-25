# Finance & Accounting — 20-Table PostgreSQL 16 Schema & ERD Specification

## 1. Entity-Relationship Diagram (All 20 `finance.*` Tables)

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
        timestamptz created_at_utc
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
        text reopen_reason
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
        text description
        varchar source_doc_type
        varchar source_doc_id
        uuid reverses_journal_id FK
        varchar idempotency_key UK
        varchar correlation_id
        varchar posted_by
        timestamptz posted_at_utc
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
        text memo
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
        timestamptz posted_at_utc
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
        varchar settled_by
        timestamptz settled_at_utc
    }

    EXCHANGE_RATES {
        uuid id PK
        uuid tenant_id
        char from_currency
        char to_currency
        varchar rate_type "BI_MID|TAX_KMK|SPOT"
        date effective_date
        numeric rate "NUMERIC(18,8)"
        timestamptz created_at_utc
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
        varchar executed_by
        timestamptz executed_at_utc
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
        timestamptz imported_at_utc
    }

    BANK_STATEMENT_LINES {
        uuid id PK
        uuid tenant_id
        uuid bank_statement_id FK
        date value_date
        varchar reference_no
        text description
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
        varchar idempotency_key UK
    }

    PETTY_CASH_VOUCHERS {
        uuid id PK
        uuid tenant_id UK
        uuid legal_entity_id
        uuid cash_bank_account_id FK
        uuid expense_account_id FK
        uuid cost_center_id FK
        varchar voucher_no UK
        date voucher_date
        numeric amount "NUMERIC(18,4)"
        text description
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
        bigint version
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
        varchar created_by
        varchar approved_by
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
        varchar closed_by
        timestamptz closed_at_utc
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

## 2. Table Ownership & Migration Mapping

| Migration | Tables | Count |
| :--- | :--- | :---: |
| `001_finance_schema_and_rls.sql` (Live) | `accounts`, `cost_centers`, `fiscal_periods`, `journal_entries`, `journal_lines`, `cash_bank_accounts`, `subledger_documents`, `subledger_settlements` | **8** |
| `002_finance_fx_aging_rls.sql` (Wave FIN-1) | `exchange_rates`, `fx_revaluation_runs` (+ `subledger_documents.due_date`) | **2** |
| `003_finance_treasury_recon_petty_cash_rls.sql` (Wave FIN-2) | `bank_statements`, `bank_statement_lines`, `cash_transfers`, `petty_cash_vouchers` | **4** |
| `004_finance_fixed_assets_budget_closing_rls.sql` (Wave FIN-3) | `asset_categories`, `fixed_assets`, `asset_depreciation_schedules`, `budgets`, `budget_lines`, `period_closing_checklists` | **6** |
| **Total** | **All `finance.*` Direct Relational Tables (Universal `FORCE RLS`)** | **20** |

## 3. Mandatory PostgreSQL 16 Constraints & Indexes
- Every parent table exposes `UNIQUE (tenant_id, id)` and every child FK uses `FOREIGN KEY (tenant_id, <parent_id>) REFERENCES finance.<parent>(tenant_id, id)`.
- All indexes are tenant-leading: `(tenant_id, legal_entity_id, ...)`.
- `finance.journal_entries` & `finance.journal_lines`: `BEFORE UPDATE OR DELETE` trigger + `REVOKE UPDATE, DELETE ... FROM nerp_app`.
- `finance.bank_statement_lines`: partial unique index `UNIQUE (tenant_id, matched_journal_line_id) WHERE matched_journal_line_id IS NOT NULL` (strict 1-to-1 bank reconciliation).
- `finance.asset_depreciation_schedules`: `UNIQUE (tenant_id, fixed_asset_id, fiscal_period_id)` (prevents double monthly depreciation).
- `finance.fx_revaluation_runs`: `UNIQUE (tenant_id, legal_entity_id, fiscal_period_id, target_currency)` (prevents duplicate period FX revaluation).
