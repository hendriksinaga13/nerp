# 09 — Testing & Quality Gates

## Test layers
- Unit: domain invariants, calculations, state transitions.
- Integration: PostgreSQL, EF mappings, transactions, constraints.
- Contract: OpenAPI and module/integration contracts.
- Architecture: dependency direction and module boundaries.
- End-to-end: business workflows through API and WPF where practical.
- Security: tenant isolation, authorization, injection, upload/import, secrets.
- Performance: representative data, concurrency, p95/p99, query plans.
- Resilience: retries, outbox, worker restart, network loss.
- Migration: fresh install, upgrade path, backfill, rollback/forward-fix.
- Recovery: backup restore, PITR, edge resync, dead-letter replay.

## Critical test scenarios
1. Duplicate idempotency key does not double-post.
2. Two users cannot allocate the same available stock beyond policy.
3. Partial shipment leaves correct remaining quantity.
4. Transfer correctly represents in-transit stock.
5. Reversal preserves original posted transaction and creates compensating entries.
6. Tenant A cannot read/write Tenant B data.
7. Branch/warehouse scope is enforced server-side.
8. Closed period rejects unauthorized posting.
9. AR/AP subledger reconciles to GL.
10. Offline duplicate and out-of-order events are safely handled.
11. Worker restart does not lose committed outbox messages.
12. Migration preserves data and constraints.
13. Restore produces a usable environment within approved RTO.

## Quality gates
- Build passes.
- Unit/integration/contract tests pass.
- Static analysis and dependency scan reviewed.
- No secrets or critical vulnerabilities.
- Migration reviewed and tested.
- Tenant isolation tests pass.
- Business owner acceptance passed.
- Operational dashboards and alerts exist.
- Backup/restore drill evidence exists.
- Known limitations and rollback plan documented.

A gate may be marked Not Applicable only with written rationale and owner approval.
