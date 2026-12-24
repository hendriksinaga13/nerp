# NERP Enterprise V3 — Database Architecture & Domain Ownership

## 1. System context

NERP Enterprise V3 is an enterprise distributor ERP for different distributor business models. It uses:
- C# WPF desktop client.
- ASP.NET Core backend.
- PostgreSQL.
- EF Core + Npgsql.
- Modular monolith.
- REST/OpenAPI.
- Hybrid central + edge deployment.

PostgreSQL is the transactional system of record. WPF must not connect directly to production PostgreSQL. Desktop communicates with backend APIs. Edge deployment, if approved, uses a controlled local service/database boundary and synchronization protocol.

## 2. Organization hierarchy

```text
Tenant
└── Legal Entity (one or more)
    └── Branch (one or more)
        └── Warehouse (one or more)
            └── Warehouse Location / Bin
```

A customer, supplier, principal, subdistributor, and branch are not interchangeable concepts. Use party/business relationship modeling. The original draft treated `subdist` as a branch type; retain that only if the business owner confirms the legal/operational meaning.

## 3. Database schema ownership

| Schema | Owns | Key dependencies |
|---|---|---|
| platform | Tenant, legal entity, branch, warehouse, location, regions, sequences | none |
| iam | Users, roles, permissions, sessions, scope assignments | platform |
| mdm | Parties, customer/supplier profiles, products, UOM, barcode | platform |
| pricing | Price lists, versions, discount and promotion rules | mdm, platform |
| procurement | PR, PO, receipt, supplier invoice, returns, match | mdm, platform, inventory contracts |
| warehouse | Receiving, putaway, pick, pack, staging, dispatch tasks | platform, mdm, sales/procurement contracts |
| inventory | Movement, ledger, balance, reservation, lot, serial, valuation | platform, mdm |
| sales | Quote, order, invoice, returns, credit notes | mdm, pricing, platform |
| logistics | Shipment, route, vehicle, POD | platform, sales |
| sfa | Sales assignments, visit, target, field activity | mdm, platform |
| crm | Customer activity and relationship | mdm |
| finance | AR/AP items, payment, allocation, cash/bank | sales, procurement, platform |
| accounting | CoA, period, journal, posting rules, dimensions, close | finance, inventory, tax |
| tax | Tax configuration, registration, tax calculation snapshots | platform |
| hr | Employee, attendance, payroll | platform, iam |
| integration | Node, outbox/inbox, checkpoint, conflict, external mappings | platform |
| audit | Business/security/access/admin audit | platform, iam |
| document | File metadata/version/link/retention | platform |
| analytics | Reporting projections and marts | read models from domains |

## 4. Ownership rules

- A domain owns writes to its authoritative tables.
- Other domains access data through application contracts or approved read models.
- Do not create multiple authoritative copies of the same business fact.
- Cross-schema FKs are permitted when they protect integrity and do not create circular ownership.
- Analytics/reporting must not become a write path into transactional tables.
- Use database views/read models for reporting where appropriate; keep operational transaction paths normalized.
- Schema separation does not require separate DbContexts for every table, but each module must have explicit persistence ownership and migrations strategy.

## 5. Recommended solution structure

```text
src/
  Nerp.Desktop.Wpf/
  Nerp.Api/
  Nerp.Application/
  Nerp.Domain/
  Nerp.Infrastructure/
  Modules/
    Platform/
    Identity/
    MasterData/
    Pricing/
    Procurement/
    Warehouse/
    Inventory/
    Sales/
    Logistics/
    Sfa/
    Crm/
    Finance/
    Accounting/
    Tax/
    Hr/
    Integration/
    Audit/
    Documents/
    Analytics/
tests/
  Nerp.UnitTests/
  Nerp.IntegrationTests/
  Nerp.ContractTests/
  Nerp.ArchitectureTests/
  Nerp.PerformanceTests/
database/
  migrations/
  seed/
  scripts/
docs/
  architecture/
  database/
  adr/
  runbooks/
```

Adapt to the existing repository; do not force a restructure without audit and approval.

## 6. Data flow principles

- Desktop → ASP.NET Core API → application/domain services → PostgreSQL.
- Background workers process outbox, scheduled jobs, integrations and reconciliation.
- Central database is system of record by default.
- Edge nodes execute only explicitly delegated workflows.
- No direct WPF writes to PostgreSQL.
- External integration uses stable contracts and idempotent commands/events.


---

## 7. Repository-Actual 12-Schema Mapping & Ecosystem Notes (Synced)

The live repository (`NERP.sln`) currently implements **12 tested PostgreSQL 16 schemas** with fail-closed `FORCE ROW LEVEL SECURITY` (`deploy/nerp-v3-portable-bootstrap.sql`, 100% portable across Supabase, AWS RDS, Neon, VPS, Docker, and Windows):

| Live Schema | Covers Logical Domains |
|---|---|
| `platform` | Tenants, legal entities, branches, warehouses, audit logs, outbox messages, document sequences, transitional module documents |
| `iam` | Users, roles, scope assignments, device sessions, refresh tokens |
| `masterdata` | UOMs, categories, brands, products, conversions, barcodes, customers, suppliers, price lists & items |
| `inventory` | Append-only stock ledger, stock balances, FIFO cost layers, 2-step stock transfers, outbox |
| `procurement` | PR, PO, GRN, supplier invoices (3-way match), purchase returns |
| `sales` | Quotations, sales orders, delivery orders, invoices, sales returns |
| `finance` | CoA, cost centers, fiscal periods, append-only GL journals, cash/bank, AR/AP subledger & settlements |
| `wms` | Zones, bins, bin stock, putaway, FEFO pick, packing slips, cycle counts |
| `distribution` | Vehicles, routes, dispatch manifests, proof of delivery (POD) |
| `sfa` | Offline sync policy, inbox events, non-LWW conflict tickets, device sync health (connected to `mobile/nerp-sfa-android/`) |
| `compliance_promo` | Indonesia effective-dated tax rules (PPN 11%/12% DPP 11/12, PPh 23), tax invoices (Coretax), promotions |
| `integrations_bi` | Outbound webhooks (HMAC-SHA256 + DLQ), inbound connectors, executive BI KPI lineage |

Additional logical schemas (`hr`, `crm`, `document`) will be added only when those bounded modules are formally approved and implemented.
