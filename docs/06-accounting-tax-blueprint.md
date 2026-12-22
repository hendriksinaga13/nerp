# 06 — Accounting & Tax Blueprint

## Accounting foundation
- Chart of accounts by legal entity or approved shared model.
- Fiscal calendars and controlled period close.
- Journal headers and lines with source references.
- Dimensions: legal entity, branch, department, cost center, project, channel, and other approved dimensions.
- Subledgers for AR, AP, inventory, fixed assets, and cash where in scope.
- Multi-currency policy with transaction, functional, and reporting currency rules.

## Posting matrix required
For each business event define:
- Trigger and source document.
- Debit account and credit account.
- Amount basis and tax treatment.
- Legal entity/branch/dimension derivation.
- Currency and FX treatment.
- Posting date and period validation.
- Reversal/correction process.
- Approval and audit requirements.

Do not invent account mappings. They require finance-owner approval.

## Example conceptual postings (not final policy)
- Goods receipt: inventory/GRNI depending on ownership and matching model.
- Supplier invoice: GRNI/expense or inventory, tax input, AP.
- Sales invoice: AR/revenue/output tax and cost of goods sold/inventory.
- Customer receipt: cash/bank against AR.
- Inventory adjustment: inventory against approved variance account.

Actual postings depend on accounting policy, tax rules, costing method, and local standards.

## Tax controls
- Tax code and rate effective dates.
- Tax-inclusive/exclusive price handling.
- Rounding and line-vs-document calculation.
- Exemptions, withholding, reverse charge, and special cases only where applicable.
- Preserve tax basis and calculation snapshot on posted documents.
- Verify current Indonesian tax regulations, e-Faktur/e-invoice integration, and statutory reporting requirements before production.

## Period close
Checklist: subledger close, inventory valuation, accruals, FX revaluation, depreciation (if enabled), bank reconciliation, tax reconciliation, GL trial balance, exception review, close approval, lock period, archive evidence.
