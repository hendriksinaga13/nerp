# NERP Enterprise V3 — Security, Hybrid, Operations

## 1. Security boundary
- WPF client communicates with ASP.NET Core API; no direct database credentials in desktop client.
- Authenticate using approved OIDC/OAuth2-compatible identity approach.
- Authorize every command and query server-side.
- Never trust tenant_id, branch_id, warehouse_id, price, tax, discount, or user identity supplied by the client without server-side resolution and validation.
- Enforce tenant and data scopes at application layer and database constraints; evaluate RLS as additional protection.
- Runtime database role must not own schema or have superuser privileges.
- Separate migration credentials and runtime credentials.
- Secrets belong in managed secret storage/environment configuration, not source control.

## 2. Sensitive data
Classify at minimum:
- authentication secrets/tokens,
- personal identity data,
- bank account details,
- payroll and compensation,
- customer financial data,
- precise visit/location data.
Apply least privilege, encryption, masking/redaction, retention, access logging and legal review. Do not place secrets or sensitive values in logs.

## 3. Hybrid node model
Possible node roles:
- central node,
- branch edge,
- warehouse edge,
- mobile/offline client (not automatically a database node).
The actual topology is an open architecture decision. Do not assume every branch requires its own PostgreSQL instance.

## 4. Sync protocol
Recommended components:
- transactional outbox,
- durable inbox,
- idempotency records,
- event schema registry/version table,
- checkpoint/watermark,
- retry schedule,
- dead-letter queue,
- conflict case,
- external ID mapping,
- node identity and capabilities.

Delivery semantics: assume at-least-once. Ensure idempotent business effects. Avoid claims of exactly-once transport.

## 5. Authority matrix
Before enabling offline writes, define per aggregate/operation:
- authoritative node,
- permitted edge command,
- data scope,
- reservation/sequence behavior,
- conflict policy,
- maximum offline duration,
- replay/reconciliation owner.

Stock, payment, AR/AP, cash and journals require explicit domain policy. Never resolve financial or inventory conflicts with last-write-wins.

## 6. Reliability and recovery
Set service tiers and approve:
- RPO,
- RTO,
- backup frequency,
- PITR window,
- retention,
- encryption,
- restore testing cadence,
- cross-region/secondary strategy where applicable,
- disaster recovery owner.
Do not invent RPO/RTO values.

## 7. Observability
Capture:
- database health and connection pool,
- slow queries and lock waits,
- deadlocks,
- transaction failures,
- migration status,
- replication/backup health where used,
- outbox backlog,
- inbox failure/retry,
- sync lag,
- reconciliation exceptions,
- storage growth.
Use correlation IDs across API, worker, events and audit.

## 8. Deployment
Environments: Dev, QA, Staging, Production.
- Validate migration against realistic data volume.
- Use expand/contract migrations for compatibility.
- Do not automatically migrate production on application startup.
- Run smoke tests and health checks.
- Have rollback or forward-fix plan.
- Record release and migration evidence.
