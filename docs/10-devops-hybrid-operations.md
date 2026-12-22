# 10 — DevOps & Hybrid Operations

## Environments
Development → CI → QA → Staging/UAT → Production. Use isolated credentials, databases, and data policies. Never copy production PII into lower environments without approved masking.

## CI pipeline
- Restore dependencies.
- Format/lint/analyzers.
- Build solution.
- Unit and integration tests.
- Architecture/contract tests.
- Security/dependency scanning.
- Package signed artifacts.
- Generate SBOM/release metadata where supported.

## Deployment
- Version backend, worker, desktop client, API contracts, and DB schema deliberately.
- Use backward-compatible expand/migrate/contract changes where possible.
- Deploy migrations as controlled release steps.
- Health/readiness checks before traffic.
- Canary or staged rollout where appropriate.
- Rollback plan must account for schema compatibility; database rollback is not always safe.

## Hybrid sync
- Central server owns authoritative cross-branch state.
- Edge nodes/devices have scoped data and bounded offline operations.
- Outbox/inbox, dedupe, retries, ordering, dead-letter, reconciliation.
- Monitor sync lag, conflict rate, retry count, device last-seen, and local storage health.
- Remote revoke devices and rotate credentials.
- Define data purge and recovery process for lost devices.

## Operations
- Centralized structured logs, metrics, traces.
- Alerts for API errors/latency, DB saturation, queue lag, failed posting, sync backlog, backup failure.
- Runbooks for incident triage, failed posting, stuck sync, restore, certificate rotation, and release rollback.
- RPO/RTO must be approved and restore drills performed.
