# 02 — Domain Modules

## Module delivery contract
Each module must define:
- Purpose and out-of-scope items.
- Owned aggregates and tables.
- Public application contracts.
- Events published/consumed.
- Permissions and data scopes.
- State transitions and invariants.
- API endpoints and DTOs.
- Reports and audit events.
- Unit/integration/contract tests.
- Operational metrics and failure handling.

## Core modules
1. Platform & Tenant Administration.
2. IAM and scoped authorization.
3. Organization and master data.
4. Product catalog and units of measure.
5. Sales and order-to-cash.
6. Pricing and promotions.
7. Procurement and procure-to-pay.
8. Warehouse management.
9. Inventory ledger and costing.
10. Distribution and logistics.
11. SFA and van sales.
12. CRM and customer service.
13. AR, AP, cash and treasury.
14. General ledger and financial reporting.
15. Tax and compliance.
16. BI and analytics.
17. Integration and automation.
18. HR/payroll as a separately governed phase.

## Suggested first vertical slice
Customer + product + warehouse → sales order → allocation → shipment → invoice → AR → cash receipt → GL posting → traceable report.

This slice validates module boundaries and cross-domain posting. Do not implement every screen before proving this end-to-end flow.

## Configuration model
Use feature flags and tenant configuration for supported variations. Avoid arbitrary per-customer code branches. Configuration must be typed, validated, versioned, audited, and have safe defaults.
