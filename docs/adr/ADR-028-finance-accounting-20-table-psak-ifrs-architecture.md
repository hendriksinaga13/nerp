# ADR-028: Finance & Accounting 20-Table PSAK/IFRS Enterprise Architecture

- **Status**: Accepted
- **Date**: 2026-12-25
- **Extends**: `ADR-025-finance-gl-periods-subledger-and-reconciliation.md`
- **Owners**: NERP Enterprise V3 Core Architecture

## Context
NERP Enterprise V3 currently ships an 8-table `finance.*` schema (`001_finance_schema_and_rls.sql`) providing hierarchical COA, Cost Centers, Fiscal Periods, Append-Only Immutable GL (`journal_entries`, `journal_lines`), Cash/Bank Accounts, and AR/AP Subledger Documents & Settlements. To meet full enterprise Indonesian **PSAK** and international **IFRS** accounting requirements across multi-branch and multi-currency enterprises, the Finance & Accounting module requires Multi-Currency FX Revaluation (PSAK 10), Cash Flow Reporting (PSAK 2), Bank Reconciliation & Petty Cash Treasury controls, Fixed Assets & Automated Monthly Depreciation (PSAK 16), Budget vs Actual Cost Control, and Year-End Closing Checklists with cryptographic lineage.

## Decision
1. **Lock a 20-Table Direct Relational `finance.*` Schema** documented in [`docs/architecture/FINANCE_ACCOUNTING_ERD.md`](../architecture/FINANCE_ACCOUNTING_ERD.md) and governed by `.agents/skills/nerp-finance-accounting-standards/SKILL.md` and `.agents/rules/nerp-finance-accounting.md`.
2. **Preserve Zero-Regression Database & Accounting Guarantees**:
   - All 20 tables use direct relational EF Core 8 configurations (`PostgresFinanceRepository.cs`) with universal fail-closed `FORCE ROW LEVEL SECURITY` (`app.current_tenant_id`) and composite `(tenant_id, id)` foreign keys.
   - `finance.journal_entries` and `finance.journal_lines` remain strictly **append-only** (DB triggers + `REVOKE UPDATE, DELETE FROM nerp_app`).
   - Monetary columns use `NUMERIC(18,4)`; exchange rates use `NUMERIC(18,8)`; zero `float`/`double` in C# domain types.
   - Segregation of Duties (`403 FIN_SOD_VIOLATION`) enforced on Petty Cash approval, Budget approval, and Period/Year-End Closing.
3. **Deliver Incrementally in 4 Waves**:
   - **Wave FIN-0**: Permanent Skill MD, References, Workspace Rule, ERD doc, ADR-028, `FIN-000` check & `run-nerp-audit.sh` enforcement.
   - **Wave FIN-1**: Multi-Currency (`exchange_rates`), FX Revaluation (`fx_revaluation_runs`), AR/AP Aging (`due_date`), Cash Flow Report (PSAK 2).
   - **Wave FIN-2**: Bank Statements & 1-to-1 Reconciliation (`bank_statements`, `bank_statement_lines`), `cash_transfers`, `petty_cash_vouchers` (SoD).
   - **Wave FIN-3**: Fixed Assets & Monthly Depreciation (`asset_categories`, `fixed_assets`, `asset_depreciation_schedules`), Budgeting (`budgets`, `budget_lines`), Period/Year-End Closing (`period_closing_checklists` + SHA-256), and Desktop WPF `FinanceGlView.xaml` upgrade.

## Consequences
- Every new Finance feature automatically posts balanced, idempotent, auditable journals into the existing immutable GL without breaking any existing Sales, Procurement, Inventory, or HRMS Payroll integrations.
- Automated audit gate (`run-nerp-audit.sh` + `FIN-000`) permanently prevents drift from the locked 20-table ERD and PSAK/IFRS invariants.
