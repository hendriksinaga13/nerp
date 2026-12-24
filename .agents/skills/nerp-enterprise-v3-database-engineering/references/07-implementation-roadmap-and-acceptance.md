# NERP Enterprise V3 — Database Implementation Roadmap

## Phase DB-00 — Repository and baseline audit
Deliverables:
- repository and solution inventory,
- PostgreSQL/EF Core/Npgsql version report,
- current schema and migration inventory,
- existing data compatibility report,
- architecture gap analysis,
- technical risk register,
- proposed phased implementation plan.
No destructive changes.

## Phase DB-01 — Platform and IAM
Implement:
- tenants, legal entities, branches, warehouses, locations,
- tenant-safe relationships,
- users, roles, permissions, scopes,
- audit foundation,
- document numbering foundation.
Acceptance:
- tenant isolation tests pass,
- cross-tenant FK rejected,
- scope authorization tests pass,
- numbering concurrency test passes.

## Phase DB-02 — Master data
Implement:
- parties, customers, suppliers, principals,
- products, categories, brands,
- UOM and conversions,
- barcode, customer sites, supplier sites,
- product branch settings.
Acceptance:
- duplicate/business key rules pass,
- conversion and rounding tests pass,
- master lifecycle and historical snapshot tests pass.

## Phase DB-03 — Inventory foundation
Implement:
- stock movement and immutable ledger,
- balance projection,
- reservations,
- lot/serial/status,
- transfer, count, adjustment,
- reconciliation.
Acceptance:
- concurrency tests,
- duplicate posting tests,
- balance rebuild/reconciliation,
- transfer partial receipt tests,
- negative stock policy tests.

## Phase DB-04 — Costing
Implement approved costing method(s), valuation book, layers or moving average, landed cost, returns, backdating and revaluation.
Acceptance:
- deterministic test vectors approved by finance,
- recalculation repeatability,
- subledger valuation reconciliation.

## Phase DB-05 — Procurement and WMS
Implement PR/PO/receipt/invoice/return/matching and warehouse tasks.
Acceptance:
- partial receipts,
- discrepancy approvals,
- three-way matching,
- landed cost allocation,
- inventory integration.

## Phase DB-06 — Sales and logistics
Implement pricing, order, reservation, pick/pack, delivery, invoice, returns, POD.
Acceptance:
- pricing snapshots,
- credit checks/override audit,
- partial delivery,
- delivery failures/returns,
- sales/stock/AR integration.

## Phase DB-07 — Finance and accounting
Implement AR/AP, allocations, cash/bank, journals, periods, close and reconciliation.
Acceptance:
- many-to-many allocations,
- unapplied payment handling,
- balanced journal posting,
- immutable posted journal,
- period lock,
- subledger-to-GL reconciliation.

## Phase DB-08 — Hybrid synchronization
Implement node identity/capabilities, outbox/inbox, idempotency, schema versions, checkpoints, conflicts and dead letters.
Acceptance:
- duplicate/replay tests,
- out-of-order event tests,
- offline retry tests,
- conflict workflow,
- reconciliation evidence.

## Phase DB-09 — Hardening and production readiness
Implement performance/index tuning, security, backup/PITR, observability, runbooks, DR.
Acceptance:
- measured workload targets,
- restore drill,
- security review,
- migration rehearsal,
- operational sign-off.

## Definition of Done
No phase is complete based solely on code generation. Require:
- reviewed design,
- implementation and migration,
- tests with results,
- data migration/backfill evidence if applicable,
- security and tenant scope review,
- observability and runbook where operational,
- known limitations,
- approval of open business policy.
