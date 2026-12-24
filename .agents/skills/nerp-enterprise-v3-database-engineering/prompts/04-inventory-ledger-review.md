# Prompt 04 — Inventory Ledger and Concurrency Review

Activate `/nerp-enterprise-v3-database-engineering`.

Review the inventory design/implementation for:
- tenant and warehouse scope,
- base UOM and conversion snapshots,
- lot/serial/status dimensions,
- immutable ledger,
- balance projection and rebuild,
- reservations and availability,
- transfers with in-transit state and partial receipts,
- stock count and adjustment,
- negative-stock policy,
- posting transaction atomicity,
- deterministic lock order and deadlock handling,
- idempotency and duplicate delivery,
- costing event linkage,
- outbox consistency,
- reconciliation and audit.

Produce a risk matrix and reproducible concurrency tests. Do not change costing method or negative-stock policy without owner approval.
