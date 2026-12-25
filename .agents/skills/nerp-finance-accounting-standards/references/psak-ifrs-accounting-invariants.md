# PSAK / IFRS Accounting & Control Invariants

## 1. Double-Entry & Trial Balance Equation (PSAK 1 / IAS 1)
- Every `JournalEntryRecord` MUST satisfy:
  $$\sum \text{DebitAmount} = \sum \text{CreditAmount} > 0$$
- Balance Sheet Equation MUST hold at every point in time:
  $$\text{Assets} = \text{Liabilities} + \text{Equity} + (\text{Revenue} - \text{Expense})$$
- Posting to non-postable header accounts (`is_postable = false`) or inactive accounts (`is_active = false`) MUST be rejected (`400` / `409`).
- Posting to `CLOSED` or `LOCKED` fiscal periods MUST be rejected (`409 FIN_PERIOD_CLOSED`).

## 2. Subledger Reconciliation & AR/AP Aging
- Open AR (`AR_INVOICE`) MUST reconcile with the GL AR Control Account balance (`SubledgerOpenTotal == GlControlBalance`).
- Open AP (`AP_BILL`) MUST reconcile with the GL AP Control Account balance.
- AR/AP Aging buckets are computed deterministically from `subledger_documents.due_date` against `asOfDate`:
  - `Current` (not yet due)
  - `1-30 Days`, `31-60 Days`, `61-90 Days`, `> 90 Days`
- Cash/Bank disbursement (`AP Settlement`, `Cash Transfer`, `Petty Cash`) MUST default to `allowOverdraft = false` (`409 FIN_CASH_OVERDRAFT`).

## 3. Multi-Currency & FX Revaluation (PSAK 10 / IAS 21)
- Monetary balances denominated in foreign currency (`currency_code != legal_entity.base_currency_code`) are revalued at period-end using the closing `BI_MID` rate from `finance.exchange_rates`.
- Unrealized Gain/Loss = `(ForeignBalance * ClosingRate) - BookedBaseAmount`.
- Auto-posts a balanced GL journal to `Unrealized FX Gain` / `Unrealized FX Loss` and links `fx_revaluation_runs.journal_entry_id`.

## 4. Cash Flow Statement (PSAK 2 / IAS 7)
- Direct/Indirect classification of cash movements across `finance.cash_bank_accounts` grouped into:
  1. **Operating Activities** (AR receipts, AP payments, Payroll, Petty Cash, Taxes)
  2. **Investing Activities** (Fixed Asset acquisitions & disposals)
  3. **Financing Activities** (Equity injections, Loans, Dividends)
- Ending Cash in Cash Flow Statement MUST equal the sum of `Cash & Bank` GL account balances as of period end.

## 5. Treasury, Bank Reconciliation & Petty Cash SoD
- **Bank Reconciliation**: Every `bank_statement_line` can match at most ONE `journal_line` (enforced by partial unique index). Statement status transitions `IMPORTED -> RECONCILED` only when `opening_balance + SUM(lines.amount) == closing_balance` and all lines are matched/accounted for.
- **Cash Transfer**: `from_cash_bank_id != to_cash_bank_id`. Posts balanced `Dr Target Cash/Bank / Cr Source Cash/Bank` (with FX Gain/Loss line if currencies differ).
- **Petty Cash SoD**: `approved_by` MUST NOT equal `requested_by` (`403 FIN_SOD_VIOLATION`). Approval atomically posts `Dr Expense Account / Cr Petty Cash Account`.

## 6. Fixed Assets & Automated Depreciation (PSAK 16 / IAS 16)
- `salvage_value >= 0` and `salvage_value <= acquisition_cost`.
- **Straight-Line Monthly Depreciation**:
  $$\text{MonthlyDepr} = \text{Round}\left(\frac{\text{AcquisitionCost} - \text{SalvageValue}}{\text{UsefulLifeMonths}}, 4\right)$$
- **Declining-Balance Monthly Depreciation**:
  $$\text{MonthlyDepr} = \text{Round}\left(\text{CurrentNBV} \times \frac{2}{\text{UsefulLifeMonths}}, 4\right)$$
- Final month is capped so `accumulated_depreciation` NEVER exceeds `acquisition_cost - salvage_value` (status automatically transitions to `FULLY_DEPRECIATED`).
- Posting monthly depreciation is idempotent per `(fixed_asset_id, fiscal_period_id)` and auto-posts `Dr Depreciation Expense / Cr Accumulated Depreciation`.

## 7. Budgeting & Year-End Closing
- **Budget vs Actual**: Compares `budget_lines.budget_amount` against `SUM(journal_lines)` for the matching `(account_id, cost_center_id, branch_id, fiscal_period_id)` and computes `Variance = Budget - Actual` and `UtilizationPercent`.
- **Year-End Closing**: Closes all `Revenue` and `Expense` accounts to `Retained Earnings` (`Laba Ditahan`) via a single balanced `closing_journal_entry_id`, records `financial_statement_sha256` (64-char SHA-256 lineage), and transitions the period to `LOCKED`.
