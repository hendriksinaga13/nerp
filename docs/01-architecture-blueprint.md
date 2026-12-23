# 01 — Architecture Blueprint

## Logical architecture

```text
WPF Desktop (MVVM) ── HTTPS/REST ── ASP.NET Core API
                                      │
                         Application / Use Cases
                                      │
                      Domain Modules / Domain Events
                                      │
                     Infrastructure / EF Core / Npgsql
                                      │
                                  PostgreSQL
                                      │
                Worker Services / Outbox-Inbox / Integrations
```

## Modular monolith
Deploy as a cohesive backend initially, while preserving module boundaries. Separate deployment is not the same as separate domain ownership. Do not split services until scaling, deployment independence, fault isolation, or team ownership justifies the operational cost.

## Layer responsibilities
- Domain: entities, value objects, domain services, invariants, domain events.
- Application: use cases, authorization orchestration, transaction coordination, DTO mapping.
- Infrastructure: EF Core mappings, external systems, messaging, file/object storage.
- API: HTTP contracts, authentication middleware, validation, versioning, OpenAPI.
- Worker: scheduled jobs, outbox dispatch, imports, notifications, reconciliation.
- Desktop: WPF views, view models, API clients, local cache, user interaction.

## Dependency rules
- Domain has no dependency on infrastructure/UI.
- Application depends on domain abstractions.
- Infrastructure implements application/domain ports.
- API and WPF depend on contracts/application interfaces, not internal persistence entities.
- Modules communicate through public contracts and events.
- Prevent circular project references with architecture tests.

## Data topology
Initial proposal: central PostgreSQL database with tenant-scoped data. Evaluate shared schema, schema-per-tenant, and database-per-tenant tiers against isolation, cost, migrations, operations, and customer requirements. Tenant isolation must not rely on UI filtering.

## Read/write patterns
Use transactional writes for critical commands. Use projections/read models for high-volume lists and dashboards. CQRS can be applied selectively; do not introduce framework complexity without clear benefit.

## Reliability patterns
- Transactional outbox for events committed with business data.
- Inbox/deduplication for consumers.
- Retry with bounded exponential backoff and jitter.
- Dead-letter queue with operator replay controls.
- Idempotent command handlers.
- Correlation IDs across API, worker, and integrations.

## Architecture decision gate
Before adding microservices, event broker, distributed cache, or local edge database, document the business need, expected load, failure modes, operational burden, security impact, and rollback plan in an ADR.
