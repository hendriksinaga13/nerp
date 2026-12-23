# ADR-025: Finance, Cash/Treasury, AR/AP Subledgers, Period Controls & General Ledger Invariants

- **Date**: 2026-12-22
- **Status**: Accepted (Approved via `/grill-me Phase 7`)
- **Owner**: Product Owner

## Locked Decisions
1. **Bounded Module**: `NERP.Modules.Finance` (PostgreSQL schema `finance`, fail-closed RLS) strictly decoupled from all operational modules (`Platform`, `Identity`, `MasterData`, `Inventory`, `Procurement`, `Sales`).
2. **Chart of Accounts & Dimensions**: Hierarchical COA per `(tenant_id, legal_entity_id)` with standard types (`Asset`, `Liability`, `Equity`, `Revenue`, `Expense`) and optional `branch_id` and `cost_center_id` dimensions on every journal line.
3. **Fiscal Period Controls & Immutable GL**:
   - Periods (`Open`, `Closed`, `Locked`) per `(tenant_id, legal_entity_id)`.
   - Posting into `Closed` or `Locked` periods is rejected (`409 FIN_PERIOD_CLOSED`).
   - Reopening a `Closed` period requires explicit `finance:period:reopen` permission + mandatory audit `reason`; `Locked` periods cannot be reopened.
   - Posted journals and lines are 100% append-only (PostgreSQL triggers block `UPDATE`/`DELETE`); corrections occur exclusively via equal-and-opposite Reversal entries (`reverses_journal_id`).
4. **Double-Entry Invariant**: Every posted journal must contain >= 2 lines and satisfy `SUM(debit) == SUM(credit) > 0` in exact `decimal` (`NUMERIC(18,4)`).
5. **AR/AP Subledgers, Treasury & Reconciliation**:
   - Customer AR invoices & receipts, Supplier AP bills & payments, and Cash/Bank treasury accounts automatically post balanced double-entry journals to GL and reject over-allocation (`409`).
   - Dedicated Subledger-to-GL Reconciliation endpoint verifies exact equality between open AR/AP subledger totals and GL control account balances.
6. **Financial Statements**: Trial Balance, Profit & Loss, and Balance Sheet are derived directly from posted GL journals per legal entity and date range, asserting `TotalDebit == TotalCredit` and `Assets == Liabilities + Equity`.
