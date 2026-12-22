# PROMPT 02 — Database Engineering

Read the skill and `docs/03-database-blueprint.md`. Inspect the existing schema before proposing changes.

For each proposed table/entity define:
- purpose and owning module,
- primary key and tenant scope,
- business key and uniqueness,
- columns/types/precision/nullability/defaults,
- foreign keys/check constraints,
- indexes based on query patterns,
- concurrency strategy,
- retention and audit requirements,
- migration/backfill/rollback or forward-fix plan.

Use PostgreSQL types deliberately, decimal for money/quantity, UTC timestamps, tenant-safe constraints, and append-only posted ledgers. Do not finalize costing, negative stock, tax, tenant topology, or offline policies without approval.

Deliver ERD (Mermaid or diagram source), data dictionary, migration plan, invariants, and test plan. Do not apply migrations to production.
