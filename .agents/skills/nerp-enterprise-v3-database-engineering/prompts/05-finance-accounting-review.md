# Prompt 05 — Finance and Accounting Integrity Review

Activate `/nerp-enterprise-v3-database-engineering`.

Review AR, AP, payments, allocations, cash/bank, journals, tax and period close.

Verify:
- open-item model,
- many-to-many allocations,
- unapplied receipts/payments,
- overpayment/advance handling,
- reversals and credit/debit notes,
- source-to-journal traceability,
- debit/credit balance before posting,
- period locks,
- immutable posted journals,
- FX and rounding policy,
- subledger-to-GL reconciliation,
- idempotent posting and integration.

Identify missing owner decisions. Do not invent Indonesian tax rates, statutory rules, or retention periods. Produce test vectors for finance approval.
