# Prompt 06 — Hybrid Synchronization Review

Activate `/nerp-enterprise-v3-database-engineering`.

Review central/edge sync:
- node identity and capabilities,
- authoritative node by domain/operation,
- transactional outbox/inbox,
- idempotency,
- event schema version,
- aggregate ordering/version,
- retries/backoff,
- checkpoints,
- duplicate and replay safety,
- conflict cases,
- dead-letter handling,
- offline command allowlist,
- reconciliation and observability.

Never use last-write-wins for stock, payments, AR/AP or accounting. Do not assume every branch has its own database. Output an authority matrix and test plan; leave topology and offline policy open unless approved.
