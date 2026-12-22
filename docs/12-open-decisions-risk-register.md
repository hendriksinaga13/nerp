# 12 — Open Decisions & Risk Register

## Decisions requiring product-owner approval
1. Tenant isolation tier: shared schema, schema per tenant, or database per tenant.
2. Negative stock: blocked, warning, or controlled override.
3. Costing: FIFO, moving weighted average, standard cost, or per-item/legal-entity policy.
4. Offline operations: exact permitted commands and monetary/credit limits.
5. Edge topology: device-only cache, branch edge service, or local database.
6. RPO/RTO and availability targets.
7. Legal entity, branch, fiscal period, numbering and currency policies.
8. Tax and statutory integrations for Indonesia and any other target jurisdiction.
9. Product traceability: lot, serial, expiry, warranty, recall.
10. Approval thresholds and segregation-of-duties matrix.
11. Data retention, privacy, archive, and anonymization.
12. Expected workload: users, branches, SKUs, orders/day, lines/order, peak concurrency, integrations.
13. Multi-currency and FX source/revaluation.
14. Supported OS, desktop update channel, and backward compatibility policy.

## Risk format
For each risk record: ID, description, probability, impact, owner, mitigation, trigger, contingency, status, due date.

## Initial high risks
- R-001: unclear costing policy may corrupt stock valuation and COGS.
- R-002: tenant isolation defects may expose customer data.
- R-003: offline conflict policy may duplicate or lose financial/stock events.
- R-004: unapproved tax assumptions may produce noncompliant documents.
- R-005: migration design may create locks or data loss at enterprise scale.
- R-006: broad module implementation before vertical slice may create coupling and rework.
- R-007: untested backup/restore may make recovery objectives fictional.
- R-008: excessive desktop-side business logic may diverge from server rules.

Do not close risks by wording alone; require evidence and owner acceptance.
