# NERP V3 — Decision Register

Status meanings: Accepted = locked; Proposed = recommendation pending approval; Open = requires business/technical decision; Deprecated = no longer valid.

| ID | Decision | Status | Notes |
|---|---|---|---|
| ADR-001 | Modular monolith | Accepted | No microservices by default. |
| ADR-002 | Desktop C# WPF | Accepted | MVVM, API client only. |
| ADR-003 | Backend ASP.NET Core | Accepted | Modular API + workers. |
| ADR-004 | PostgreSQL | Accepted | Central transactional database. |
| ADR-005 | EF Core + Npgsql | Accepted | Migrations controlled and reviewed. |
| ADR-006 | Hybrid deployment | Accepted | Central authority plus bounded edge operations. |
| ADR-007 | All distributor types | Accepted | Configurable capabilities and workflows. |
| ADR-008 | Enterprise scale target | Accepted | Requires measurable NFRs and load profiles. |
| ADR-009 | Shared database/schema with tenant key | Proposed | Dedicated database option for isolation tier; validate RLS and operations. |
| ADR-010 | FIFO and moving weighted average | Proposed | Choose by legal entity/item class and accounting policy. |
| ADR-011 | Negative stock | Open | Define block/warn/override by role and transaction. |
| ADR-012 | Offline grace and allowed operations | Open | Define by module, device, role, and risk. |
| ADR-013 | Edge topology | Open | Local DB, local service, or queue-only client. |
| ADR-014 | RPO/RTO | Open | Business impact analysis required. |
| ADR-015 | Indonesia tax/legal rules | Open | Verify current regulations and effective dates. |
| ADR-016 | Workload sizing | Open | Need users, branches, SKUs, transactions/day, peak concurrency. |
| ADR-017 | Tenant topology | Open | Shared schema vs schema/database per tenant by tier. |
| ADR-018 | Currency and FX policy | Open | Functional currency, rate source, revaluation, rounding. |
| ADR-019 | Numbering policy | Open | Scope by entity/branch/document type/fiscal period. |
| ADR-020 | Product tracking | Open | Lot, serial, expiry, warranty, barcode requirements. |
| ADR-021 | Approval matrix | Open | Amount thresholds, separation of duties, delegation. |
| ADR-022 | Retention and privacy | Open | Retention schedule and deletion/anonymization rules. |

## Change process
1. State the problem and alternatives.
2. Describe impacts on data, API, UI, security, accounting, operations, and migration.
3. Recommend one option with evidence.
4. Obtain product-owner approval.
5. Record decision, date, owner, status, and superseded ADR.
6. Update affected blueprint and tests.
