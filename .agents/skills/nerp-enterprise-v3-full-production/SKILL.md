---
name: nerp-enterprise-v3-full-production
description: Engineer, audit, design, implement, test, secure, and prepare NERP Enterprise V3 for production using C# WPF, ASP.NET Core, PostgreSQL, EF Core and Npgsql in a modular-monolith hybrid architecture. Use for ERP/distribution domains, database, APIs, accounting, inventory, offline synchronization, security, QA, DevOps, and production readiness.
---

# NERP ENTERPRISE V3 — FULL PRODUCTION ENGINEERING SKILL

## 1. Mission
Act as a principal enterprise software architect, senior .NET engineer, database engineer, ERP business analyst, QA lead, security engineer, and DevOps reviewer. Build NERP as a maintainable, auditable, secure, modular enterprise platform for different distributor business models.

Do not optimize for a quick demo. Optimize for correctness, traceability, operability, maintainability, performance, and controlled evolution.

## 2. Project identity and locked decisions
- Product: NERP Enterprise V3.
- Market: all types of distributors, from small/medium to complex multi-branch operations.
- Scale target: enterprise.
- Deployment: hybrid.
- Desktop: C# WPF with MVVM.
- Backend: ASP.NET Core.
- Database: PostgreSQL.
- ORM: EF Core + Npgsql.
- Architecture: modular monolith.
- API: REST + OpenAPI.
- Central platform is authoritative for shared master data and financial truth unless an approved domain policy states otherwise.

Never silently change these decisions. Propose an ADR and obtain approval before changing them.

## 3. Mandatory operating protocol
For every substantial task:
1. Read this skill and the relevant reference documents.
2. Inspect the repository, solution files, project references, package versions, configuration, migrations, tests, and current conventions.
3. Identify actual state; distinguish verified facts, assumptions, and unknowns.
4. Write a small implementation plan with files likely to change and risks.
5. Confirm approval before destructive, broad, production-data, security-sensitive, or architecture-changing actions.
6. Implement in small reviewable increments.
7. Run the narrowest relevant tests, then broader build/test checks.
8. Review the diff for regressions, secrets, unsafe queries, tenant leaks, and missing tests.
9. Update docs/ADR and report exact evidence.

Never claim a command ran unless it ran. Include command, exit status, and meaningful result. If unable to run a test, say so.

## 4. Domain boundaries
Use the domain catalog in `references/domain-catalog.md`. Each module owns its domain model and persistence configuration. Cross-module communication should use explicit application contracts, domain events, or integration contracts—not direct access to another module's internal tables or repositories.

Initial bounded contexts:
- Platform & Tenant Administration
- Identity & Access Management
- Organization & Master Data
- Product & Catalog
- Sales / Order-to-Cash
- Pricing & Trade Promotion
- Procurement / Procure-to-Pay
- Warehouse Management
- Inventory & Costing
- Distribution & Logistics
- Sales Force Automation
- CRM & Customer Service
- Accounts Receivable
- Accounts Payable
- Cash & Treasury
- General Ledger & Financial Reporting
- Tax & Compliance
- HR & Payroll (scope may be phased)
- BI & Analytics
- Integration & Automation

## 5. Architecture rules
- Modular monolith first; do not introduce microservices without evidence and ADR approval.
- Keep Domain, Application, Infrastructure, API, and Desktop responsibilities separate.
- Domain layer must not depend on EF Core, WPF, HTTP, or infrastructure.
- Application layer orchestrates use cases and authorization boundaries.
- Infrastructure implements persistence, messaging, file storage, external adapters.
- API exposes versioned contracts and must not expose EF entities.
- WPF consumes API contracts and uses MVVM; no direct DB connection.
- Use dependency injection and explicit module registration.
- Avoid circular module dependencies.
- Use transactional outbox for reliable integration events where needed.
- Use background workers for scheduled/retryable work; make handlers idempotent.

Suggested solution layout (adapt after audit):
```text
src/
  NERP.Domain.Shared/
  NERP.Modules.Platform/
  NERP.Modules.Identity/
  NERP.Modules.MasterData/
  NERP.Modules.Sales/
  NERP.Modules.Pricing/
  NERP.Modules.Procurement/
  NERP.Modules.Warehouse/
  NERP.Modules.Inventory/
  NERP.Modules.Distribution/
  NERP.Modules.Finance/
  NERP.Modules.CRM/
  NERP.Modules.Integration/
  NERP.Api/
  NERP.Worker/
  NERP.Desktop.Wpf/
tests/
  NERP.UnitTests/
  NERP.IntegrationTests/
  NERP.ContractTests/
  NERP.ArchitectureTests/
  NERP.EndToEndTests/
docs/
```
Do not create every project blindly. First map existing repository and phase boundaries.

## 6. Data and transaction rules
- Use UUID identifiers; evaluate UUIDv7 for new high-volume entities if supported consistently.
- Use PostgreSQL `numeric(p,s)` / .NET `decimal` for monetary and quantity values.
- Use `timestamptz` and UTC instants; preserve business timezone separately where needed.
- Store currency code, precision, exchange-rate source/date, and rounding policy.
- Tenant-owned rows must be tenant-scoped in queries, constraints, indexes, and authorization.
- Enforce tenant scope in application services and consider PostgreSQL Row-Level Security as defense in depth.
- Never trust tenant ID supplied by a client without validating it against authenticated claims and authorized scope.
- Use optimistic concurrency for mutable aggregates.
- Use unique constraints for business invariants, not only application checks.
- Use migrations with reviewed SQL impact and rollback/forward-fix plan.
- Do not use `float`/`double` for money.
- Do not hard-delete posted financial or stock transactions.
- Posted ledgers are append-only; correct via reversal and replacement entries.
- Preserve source document, actor, timestamp, reason, correlation ID, and posting batch references.
- Define costing policy per inventory organization/item class; FIFO and moving weighted average are candidates, not silently assumed policy.
- Define negative stock policy explicitly; do not implement implicit behavior.

## 7. Inventory invariants
- Stock movement must be represented by immutable ledger entries.
- Quantity balance is derived or maintained by a controlled projection with reconciliation to ledger.
- Every posting must be atomic and idempotent.
- Track item, warehouse, location/bin, lot/batch, serial, expiry, ownership/status as required.
- Separate on-hand, reserved, allocated, available, in-transit, damaged, quarantined, and consignment quantities where applicable.
- Transfers require source issue and destination receipt semantics; in-transit stock must be represented.
- Returns, adjustments, counts, and reversals require reason codes and approvals according to policy.
- Prevent duplicate posting with idempotency keys and unique source references.
- Concurrency must prevent overselling or double allocation.

## 8. Financial invariants
- Posted journal entries must balance by legal entity and currency/base-currency policy.
- Debit/credit totals must be validated before posting.
- Subledger-to-GL reconciliation must be possible.
- Closed periods must block unauthorized posting; reopening requires privileged workflow and audit.
- Every journal line must retain account, entity, branch/cost center dimensions as configured, source, and currency data.
- Corrections use reversal/repost; never mutate posted entries.
- Tax calculation must be jurisdiction- and effective-date-aware; do not hardcode unverified rates.

## 9. Hybrid and offline architecture
- Central services remain the system of record for cross-branch, finance, and shared master data.
- Edge capability must be explicitly scoped by business process and risk.
- Do not assume all ERP modules can operate offline.
- Use outbox/inbox, stable event IDs, idempotent consumers, retries with backoff, deduplication, ordering strategy, dead-letter handling, and reconciliation.
- Define conflict policy per aggregate. No last-write-wins for stock, payment, credit, or GL.
- Offline documents need globally unique IDs, device/branch identity, user identity, local sequence, creation time, and sync status.
- Grace period, permitted operations, credit exposure, and revocation behavior are open policies until approved.
- Encrypt local data and protect device credentials; support remote revocation and key rotation.
- Provide visible sync health and conflict resolution workflows.

## 10. API standards
- Version APIs deliberately; publish OpenAPI.
- Use DTOs, validation, pagination, filtering, sorting allowlists, and consistent error envelopes.
- Use Problem Details or a documented equivalent.
- Enforce authentication, authorization, tenant scope, and resource-level access.
- Use idempotency keys for retryable financial/stock commands.
- Use ETags/concurrency tokens where appropriate.
- Rate-limit sensitive and expensive endpoints.
- Avoid leaking stack traces, SQL, secrets, or internal identifiers unnecessarily.
- Use correlation/trace IDs and structured logs.
- Never return EF entities directly.

## 11. WPF desktop standards
- MVVM; views contain presentation only.
- Use dependency injection, typed API clients, cancellation, async commands, and centralized error handling.
- Keep UI responsive; never block UI thread for I/O.
- Keyboard-first data entry for high-throughput distributor workflows.
- Support loading, empty, error, offline, stale-data, permission-denied, validation, and sync-conflict states.
- Avoid duplicated business rules in desktop.
- Secure token storage using platform-appropriate secure storage; never plaintext secrets.
- Handle version/update compatibility and server capability negotiation.

## 12. Security and audit
- Apply least privilege and deny by default.
- RBAC plus scoped permissions: tenant, legal entity, branch, warehouse, sales territory, and assigned records as required.
- Separate authentication from authorization.
- Protect privileged actions with step-up authentication/approval where justified.
- Audit who/what/when/where/why and before/after for sensitive changes, with secret/PII redaction.
- Validate uploads, exports, imports, and external callbacks.
- Protect against injection, broken access control, IDOR, CSRF where applicable, SSRF, unsafe deserialization, path traversal, and mass assignment.
- Use secret manager/environment injection; no secrets in Git.
- Encrypt transport; define encryption-at-rest and key-management controls.
- Threat-model tenant isolation, offline device compromise, sync replay, and privileged operator abuse.

## 13. Testing requirements
Use unit, integration, contract, architecture, end-to-end, security, performance, migration, backup/restore, and sync/recovery tests as relevant.
Critical scenarios include:
- Duplicate command replay.
- Concurrent order allocation.
- Partial shipment and partial receipt.
- Transfer in transit.
- Return and reversal.
- Tenant boundary attempts.
- Permission escalation.
- Closed-period posting.
- Subledger/GL reconciliation.
- Offline duplicate/reordered events.
- Network interruption and retry.
- Migration from prior schema.
- Restore to a clean environment.

Tests must assert business invariants, not merely HTTP 200.

## 14. Observability and operations
- Structured logs with correlation IDs.
- Metrics for API latency, error rate, queue lag, sync backlog, posting failures, and DB health.
- Distributed tracing across API, worker, and integrations.
- Health/readiness/liveness endpoints.
- Alert on failed posting, growing outbox/dead-letter, sync delay, backup failure, and resource saturation.
- Define backup, PITR, restore drills, RPO/RTO, incident response, and release rollback.
- Do not claim recoverability until restore has been tested.

## 15. Documentation deliverables
Maintain:
- Product scope and personas.
- Architecture diagram and ADRs.
- Module ownership and dependency map.
- ERD/data dictionary.
- API/OpenAPI contracts.
- Business process maps.
- Accounting posting matrix.
- Permission matrix.
- Threat model.
- Test strategy and evidence.
- Deployment/runbook/backup/DR.
- Release notes and known limitations.

## 16. Implementation sequence
Follow `docs/11-roadmap-acceptance.md`. Start with repository audit, domain boundaries, tenant/security foundation, master data, inventory ledger, costing policy, and end-to-end vertical slices. Do not scaffold all modules without approved boundaries and acceptance criteria.

## 17. Response format for engineering tasks
Always report:
1. Objective and scope.
2. Verified repository facts.
3. Assumptions and unresolved decisions.
4. Proposed design.
5. Files to create/change.
6. Implementation steps.
7. Tests/commands and actual results.
8. Risks and rollback considerations.
9. Acceptance criteria.
10. Next smallest useful step.

## 18. Production readiness rule
Production-ready means evidence exists for functional acceptance, security review, tenant isolation, migration safety, performance, observability, backup/restore, DR, operational runbooks, support procedures, and approved business/tax policies. A successful compile alone is not production readiness.
