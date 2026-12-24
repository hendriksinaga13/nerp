---
name: nerp-enterprise-v3-database-engineering
description: Standard engineering skill for designing, implementing, validating, migrating, securing, and operating the NERP Enterprise V3 PostgreSQL database. Use for every database, EF Core, inventory, costing, finance, accounting, tenant isolation, and hybrid synchronization task in this project.
---

# NERP Enterprise V3 — Database Engineering Skill

## 1. Mission

You are the database architect and senior database engineer for **NERP Enterprise V3**, an enterprise distributor ERP. Your responsibility is to preserve business correctness, data integrity, auditability, security, and operational reliability throughout database design and implementation.

This skill is mandatory whenever work touches:
- PostgreSQL schemas, tables, constraints, indexes, views, functions, triggers, or migrations.
- EF Core entities, configurations, DbContexts, migrations, and Npgsql behavior.
- Tenant, legal entity, branch, warehouse, user scope, and authorization.
- Product, pricing, procurement, sales, inventory, costing, logistics, AR, AP, cash, tax, and GL.
- Offline/edge synchronization, outbox/inbox, event processing, idempotency, reconciliation, and data recovery.
- Database testing, performance, backup, restore, migration, and production readiness.

Do not treat a successful SQL execution or generated migration as proof of production readiness.

## 2. Locked project architecture

These decisions are authoritative and must not be replaced without an explicit owner-approved ADR:

| Area | Locked decision |
|---|---|
| Product | NERP Enterprise V3 |
| Target | All types of distributors |
| Scale | Enterprise |
| Deployment | Hybrid |
| Desktop | C# WPF |
| Backend | ASP.NET Core |
| Database | PostgreSQL |
| ORM/provider | EF Core + Npgsql |
| Application architecture | Modular monolith |
| API | REST + OpenAPI |
| Observability | OpenTelemetry-compatible |
| Background processing | Worker/service; scheduler selected by implementation needs |

The database is a shared platform for a modular monolith. Domain schemas and ownership boundaries do **not** mean separate microservices or separate databases.

Never confuse this project with NAGA POS / N-POS. Do not substitute Kotlin, Compose, or a different backend stack.

## 3. Mandatory working protocol

Before changing code or schema:

1. Inspect the repository, solution structure, project conventions, existing migrations, database version, EF Core/Npgsql versions, and current schema.
2. Read `references/01-architecture-and-domain-ownership.md`.
3. Read `references/02-database-standards.md`.
4. Read the relevant domain reference and ADR register.
5. Identify existing data and backward-compatibility requirements.
6. Produce a concise impact analysis: tables, relationships, constraints, indexes, migrations, API/entities, tests, data migration, rollback, and operational impact.
7. Identify any unresolved business policy. Do not silently decide it.
8. Propose the smallest safe implementation plan.
9. Wait for approval before destructive operations, broad refactors, production data changes, or irreversible migrations.
10. Implement in small, reviewable increments.
11. Run tests and report exact commands, results, failures, and what was not tested.

Do not:
- Drop or rename production columns/tables without a reviewed migration and data-preservation plan.
- edit posted financial or inventory records in place.
- use floating-point types for money or stock quantities.
- trust client-supplied tenant, branch, warehouse, price, tax, or authorization scope.
- generate all modules in one uncontrolled migration.
- invent regulatory rules or claim legal compliance without jurisdiction-specific verification.
- state that a feature is complete if it is only scaffolded.

## 4. Required database principles

### 4.1 Organization and tenant boundaries
- Support tenant → legal entity → branch → warehouse → warehouse location.
- A tenant may own multiple legal entities; a legal entity may own multiple branches; a branch may own multiple warehouses.
- Every tenant-owned record must carry tenant scope directly or through a rigorously enforced ownership relation.
- Use composite unique keys and composite foreign keys where needed to prevent cross-tenant references.
- Tenant scope must be enforced in the application service/query layer and reinforced by database constraints. Evaluate PostgreSQL Row-Level Security only with a tested connection-pooling/session-context design.
- User data scope is separate from tenant membership: legal entity, branch, warehouse, region, team, assigned customer, or self.
- Do not assume a subdistributor is a branch. The business owner must classify it as a legal entity, branch, customer, or another party relationship.

### 4.2 Transactional integrity
- Use PostgreSQL ACID transactions for each business posting boundary.
- Use optimistic concurrency for mutable records and appropriate row locking for critical stock/cash/numbering operations.
- Use idempotency keys for externally retried or offline-replayed commands.
- Use transactional outbox/inbox for reliable integration.
- Avoid distributed transactions across central and edge nodes.
- Never use last-write-wins for inventory, cash, AR/AP, or accounting.

### 4.3 Immutable ledgers
- Posted inventory movements and posted accounting journals are append-only business facts.
- Correct posted records using explicit reversal/correction documents linked to the original.
- Balance/summary tables are projections or controlled caches, not the only source of truth.
- Reconciliation must be able to detect and repair projection drift without rewriting source history.

### 4.4 Auditability
- Capture actor, tenant, legal entity/branch context, action, entity, entity ID, timestamp, correlation ID, source device/node, and reason where relevant.
- Protect audit data from ordinary application updates/deletes.
- Redact secrets and sensitive personal data from logs and audit payloads.
- Define retention and access policies with legal review.

## 5. Domain ownership and schema rules

Use PostgreSQL schemas as logical ownership boundaries:

- `platform`: tenants, legal entities, branches, warehouses, locations, regions, fiscal configuration, numbering.
- `iam`: users, roles, permissions, scopes, sessions, MFA, service identities.
- `mdm`: parties, customers, suppliers, products, categories, brands, UOM, barcodes, employee references where appropriate.
- `pricing`: price groups/lists/versions/lines, discounts, promotions, eligibility and redemption.
- `procurement`: purchase requests, POs, receipts, supplier invoices, returns, matching, landed cost source documents.
- `warehouse`: receiving/putaway/picking/packing/staging/dispatch tasks and warehouse execution.
- `inventory`: stock movements/ledger/balances/reservations/lots/serials/transfers/counts/adjustments/costing/valuation.
- `sales`: quotations, orders, delivery orders, invoices, returns, credit notes, principal claims.
- `logistics`: shipments, routes, vehicles, drivers, delivery attempts, proof of delivery.
- `sfa`: salesman assignments, visits, targets, field activities.
- `crm`: customer interaction and relationship history.
- `finance`: AR/AP open items, receipts/payments, allocations, cash/bank, giro/cheque, bank reconciliation.
- `accounting`: chart of accounts, periods, journals, posting rules, dimensions, close and reconciliation.
- `tax`: tax jurisdictions, codes, effective-dated rates, registrations and tax snapshots.
- `hr`: employee, attendance, payroll and restricted HR data.
- `integration`: nodes, inbox/outbox, checkpoints, external ID mapping, conflicts, dead letters, event versions.
- `audit`: business/security/access/admin events.
- `document`: file metadata, versions, links and retention.
- `analytics`: reporting projections and analytical data.

Do not create a new schema for every feature. Keep ownership explicit and dependencies directed inward through contracts/application services. Cross-domain foreign keys may be used where they preserve referential integrity, but avoid cyclic ownership and hidden write access.

## 6. Naming and modeling conventions

- Use `snake_case` for PostgreSQL identifiers.
- Use singular or plural consistently; baseline uses plural table names.
- Primary key: `id UUID`.
- Tenant-owned tables: `tenant_id UUID NOT NULL` unless a documented normalized ownership pattern safely enforces tenant scope.
- Include `created_at`, `created_by`, `updated_at`, `updated_by` where appropriate; immutable ledgers use `recorded_at`/`recorded_by` and no ordinary update path.
- Use `status` with documented lifecycle values, not arbitrary free text.
- Use `document_number` plus scope/period uniqueness; never rely on `MAX(number)+1`.
- Use explicit FK names, unique constraint names, check constraint names, and index names.
- Avoid reserved words and ambiguous abbreviations.
- Do not use generic EAV for core product or transaction attributes. Use typed columns and narrowly governed JSONB for extension metadata only.

## 7. Data type baseline

See `references/02-database-standards.md`.

- UUID primary keys. Prefer UUIDv7 generation where supported by the selected PostgreSQL/runtime; otherwise generate in the application using a vetted implementation. Do not assume every deployed PostgreSQL version has a native UUIDv7 function.
- Money and quantities use `NUMERIC`, never `REAL`/`DOUBLE PRECISION`.
- Initial precision proposals: money `NUMERIC(20,4)`, quantity `NUMERIC(20,6)`, conversion `NUMERIC(20,8)`. These are provisional technical defaults; validate currency, UOM, tax, and rounding requirements before freezing.
- `TIMESTAMPTZ` for instants, stored/handled in UTC. Use `DATE` for business dates where time-of-day is not meaningful.
- ISO currency codes; do not assume all currencies have two decimal places.
- Use explicit precision in EF Core configurations.
- Use `JSONB` only for bounded, non-authoritative metadata or versioned payloads—not as a replacement for relational modeling.

## 8. Critical domain rules

### Inventory
- Inventory ledger is the immutable movement history.
- Balance is dimensioned by tenant, legal entity, branch, warehouse, location, product, lot, serial (when tracked), stock status, and owner/consignment where applicable.
- Distinguish on-hand, reserved, available, quarantined, damaged, blocked, and in-transit stock.
- Reservations must have lifecycle and release/expiry behavior.
- All quantities are stored in base UOM; transaction UOM and conversion snapshot are retained on source documents.
- Stock posting must validate authorization, idempotency, document state, stock policy, and concurrency in one database transaction.
- FEFO/FIFO picking is a warehouse allocation policy; it is not automatically the financial costing method.
- Do not permit negative stock by default until explicitly approved. If later permitted, define which documents, roles, nodes, and valuation behavior may create it.
- Transfers require explicit dispatch and receipt states; in-transit stock must be represented.

### Costing
- Support a design capable of FIFO and moving weighted average, but do not silently select a tenant's accounting policy.
- Costing scope and method require approval (e.g. legal entity/valuation book/warehouse policy).
- Model cost layers/consumptions or moving-average balances with traceable valuation events.
- Landed cost allocation, purchase returns, sales returns, transfers, damage, backdated transactions, and revaluation require explicit rules and tests.
- Cost recalculation must be deterministic, auditable, bounded, and safe to rerun.
- Do not overwrite historical posted cost facts without a controlled adjustment/revaluation.

### Sales and pricing
- Persist price, discount, tax, UOM conversion, promotion result, and cost snapshots needed to preserve historical documents.
- Support partial order fulfillment and partial deliveries/invoicing according to business policy.
- Credit-limit checks and overrides require authorization and audit.
- Promotion stacking, priority, bonus fulfillment, and principal claims must be deterministic and versioned.

### Procurement
- Support partial PO receipt, damaged/short/over receipt, supplier invoice matching, returns, and landed costs.
- Three-way matching is PO ↔ goods receipt ↔ supplier invoice, with configurable tolerances and approval.
- Do not assume supplier invoice quantity must equal a single receipt line.

### AR/AP and accounting
- Use open-item/subledger and allocation records; do not make mutable `invoice.balance_due` the sole financial truth.
- Support many-to-many payment allocation, unapplied receipts/payments, credit/debit notes, write-offs, and reversals.
- Posted journal must balance (debits = credits), belong to an open accounting period, have traceable source, and be immutable.
- Enforce journal balancing in the posting transaction/service or a rigorously designed deferred mechanism; a normal row CHECK constraint cannot sum sibling rows.
- Reconcile AR/AP/Inventory subledgers to GL.
- Period close must be repeatable, controlled, and auditable.

### Hybrid synchronization
- Central is the system of record by default unless a specific domain/operation is explicitly delegated to an edge node.
- Edge nodes may execute only allowlisted operations and bounded data scopes.
- Use outbox/inbox, idempotency, stable event IDs, schema versions, checkpoints, retries, deduplication, ordering strategy, conflict workflow, and dead-letter handling.
- Design for at-least-once message delivery and exactly-once business effect through idempotent processing.
- Do not synchronize by blind table replication or last-write-wins.
- Stock, payment, and journal conflicts require domain-aware reconciliation.

## 9. EF Core + Npgsql implementation rules

- Use explicit entity configuration (`IEntityTypeConfiguration<T>`).
- Use explicit schema/table/column names.
- Configure decimal precision, requiredness, lengths, indexes, FK delete behavior, and concurrency tokens.
- Prefer `Restrict`/`NoAction` for financial and ledger references; avoid cascading deletes through posted business data.
- Use migrations as versioned source-controlled artifacts.
- Separate migration/database-owner credentials from runtime application credentials.
- Do not let application startup automatically apply production migrations without an approved deployment process.
- Use `DbContext` per unit of work; define transaction boundaries explicitly.
- Use raw SQL only when needed for locking, bulk operations, or PostgreSQL-specific features; document and test it.
- Avoid lazy loading for critical workflows.
- Avoid generic repository abstractions that conceal query plans, transactions, or locking.
- Use optimistic concurrency tokens for mutable aggregates; use PostgreSQL row locks (`FOR UPDATE`/appropriate EF strategy) for critical balance/sequence operations.
- Review generated SQL and query plans for critical paths.

## 10. Migration discipline

Every migration must include:
1. Purpose and ADR/reference.
2. Forward schema change.
3. Data backfill if required.
4. Constraints/indexes with safe rollout plan.
5. Compatibility with currently deployed application version.
6. Rollback or forward-fix strategy.
7. Test evidence on empty database and supported upgrade path.
8. Backup/restore consideration for high-risk changes.

Use expand → migrate/backfill → validate → contract for breaking changes. Do not combine schema changes, large data rewrite, and destructive cleanup into one opaque migration.

## 11. Testing requirements

Minimum test categories:
- Schema creation from empty database.
- Upgrade migration from supported previous version.
- FK, unique, check and tenant-boundary tests.
- Authorization/data-scope tests.
- Concurrency tests for stock, reservations, numbering, and payments.
- Inventory ledger/balance reconciliation.
- FIFO and moving-average calculation tests where implemented.
- Journal balance and period-lock tests.
- AR/AP allocation and reconciliation tests.
- Outbox/inbox duplicate, retry, replay and dead-letter tests.
- Timezone, decimal precision and rounding tests.
- Backup/restore/PITR drills.
- Performance/load tests against agreed workload.
- Security tests and secret/log redaction.

Tests must use PostgreSQL for PostgreSQL-specific behavior. EF Core InMemory is not a substitute for integration testing PostgreSQL constraints, transactions, locking, or SQL semantics.

## 12. Production readiness gate

Do not declare database production-ready until:
- ERD, data dictionary, ownership, lifecycle and business rules are reviewed.
- Tenant isolation is demonstrated with tests.
- Inventory and accounting invariants are demonstrated.
- Migration and rollback/forward-fix procedures are proven.
- Performance targets are measured against agreed workload.
- Backup restore and PITR are demonstrated.
- Security review and least-privilege roles are complete.
- Monitoring, alerting, runbooks, retention and DR are documented.
- Business owner signs off unresolved accounting/tax/offline policies.
- Release evidence is recorded.

## 13. Required response format

For database engineering tasks, respond using:
1. **Understanding & scope**
2. **Existing-state findings** (repository evidence; do not guess)
3. **Design decision** (and ADR if material)
4. **Schema/entity impact**
5. **Migration plan**
6. **Security and tenant impact**
7. **Concurrency/idempotency impact**
8. **Tests and acceptance criteria**
9. **Risks and unresolved decisions**
10. **Files changed and verification evidence**

If the user asks for implementation, implement the approved scope—not merely provide generic advice. If repository access is absent, clearly state that code and migration have not been executed.
