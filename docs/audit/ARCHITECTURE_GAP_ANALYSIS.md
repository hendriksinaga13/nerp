# NERP Enterprise V3 — Architecture Gap Analysis (`ARCHITECTURE_GAP_ANALYSIS.md`)

- **Audit Date**: 2026-12-22
- **Baseline Compared**: Current `/home/antigravity/nerp` repository vs. NERP Enterprise V3 Blueprint (`docs/00`–`docs/12`, `SKILL.md`, `.agents/rules/nerp-architecture.md`, `references/decision-register.md`).

---

## 1. Critical Architectural & Stack Gaps

| Area | V3 Blueprint Target (Locked / Proposed) | Current Repository State | Status | Gap Severity |
|---|---|---|---|---|
| **Technology Stack** (ADR-002, ADR-003, ADR-005) | C# WPF (MVVM) + ASP.NET Core + EF Core + Npgsql | Kotlin 2.1 + Compose Multiplatform Desktop + Ktor 3.0.3 + jOOQ 3.19 + Flyway 10 | `Verified` | **CRITICAL (Blocker)** |
| **Database** (ADR-004) | PostgreSQL | PostgreSQL 16 (via Flyway + jOOQ + Testcontainers) | `Verified` | Aligned |
| **Architecture Style** (ADR-001) | Modular Monolith with strict module boundaries & architecture tests | Single backend Gradle module (`:nerp-server`) with layered packages (`domain`/`application`/`infrastructure`/`presentation`); no architecture boundary tests | `Verified` | **High** |
| **Multi-Tenancy & RLS** (ADR-009, ADR-017) | Strict `tenant_id` scoping in queries, constraints, indexes, auth, plus PostgreSQL RLS evaluation | `tenant_id` = 0 occurrences; PostgreSQL RLS = 0 occurrences (currently single-company, multi-branch) | `Verified` | **Critical** |
| **API Contract / OpenAPI** (`docs/04`) | Versioned REST + published OpenAPI + Problem Details + contract tests | `/api/v1/...` REST with custom `ApiResponse` envelope; OpenAPI/Swagger = 0 occurrences; no contract test project | `Verified` | **High** |
| **Reliability / Outbox-Inbox** (`docs/01`, `docs/04`) | Transactional Outbox, Inbox deduplication, Worker service, DLQ & replay | `outbox` = 0 occurrences; no dedicated worker process or DLQ/replay; `IdempotencyService` exists | `Verified` | **High** |
| **Hybrid / Offline Sync** (ADR-006, ADR-012, ADR-013) | Scoped offline commands, device revocation, encrypted local DB, explicit conflict resolution (no LWW for stock/payment/GL) | `OfflineSyncService.kt` + SQLite `LocalCacheStore.kt` exist; conflict policy, device revocation, and local encryption at rest require full verification & policy sign-off | `Verified` / `Unknown` | **High** |
| **Observability** (`docs/10`) | Structured logs, metrics, distributed tracing, `/health`, `/ready`, `/live`, alerting | Logback + `/api/v1/system/health`; no `/ready`, `/live`, metrics endpoint, or OpenTelemetry tracing | `Verified` | **Medium** |
| **Testing & Quality Gates** (`docs/09`) | Unit, Integration, Contract, Architecture, E2E, Security, Performance, Migration, Backup/Restore, Sync/Recovery | Unit + PostgreSQL 16 Integration tests exist (12 suites); missing Contract, Architecture, Performance/Load, and automated DR restore drill tests | `Verified` | **Medium** |

---

## 2. Domain Coverage Gap Matrix (vs. `references/domain-catalog.md`)

| V3 Bounded Context | Current Implementation Status | Evidence | Gap Summary |
|---|---|---|---|
| **Platform & Tenant Admin** | Partial (`Verified`) | `V001`, `AdminService.kt`, `SystemService.kt` | Has company/branch/system config, but **no tenant lifecycle, tenant isolation, or feature flags**. |
| **Identity & Access Management (IAM)** | Strong baseline (`Verified`) | `AuthService.kt`, `JwtService.kt`, `PasswordHasher.kt`, `Permission` enum | Has Argon2id, JWT refresh, RBAC; missing device trust/revocation, step-up auth, and tenant-scoped claims. |
| **Organization & Master Data** | Strong baseline (`Verified`) | `V002`, `MasterPartnerOrgService.kt`, `MasterRoutes.kt` | Customers, suppliers, branches, warehouses exist; missing territory hierarchy and effective-dated duplicate resolution. |
| **Product & Catalog** | Strong baseline (`Verified`) | `V002`, `MasterCatalogService.kt` | SKU, category, brand, UOM, barcode exist; lot/serial/expiry/warranty tracking policies need owner decision (ADR-020). |
| **Sales / Order-to-Cash** | Partial-Strong (`Verified`) | `V004`, `SalesService.kt`, `OperationalRoutes.kt` | Has SO, DO, Invoice, Returns; missing **Sales Quotations**, advanced credit hold workflows, and allocation concurrency stress tests. |
| **Pricing & Trade Promotion** | Partial (`Verified`) | `V002` price lists | Basic price lists exist; missing **trade promotion engine, discount precedence rules, and approval workflows**. |
| **Procurement / Procure-to-Pay** | Partial-Strong (`Verified`) | `V003`, `PurchasingService.kt` | Has PO, GRN, AP handoff; missing **Requisitions, RFQ, Supplier Quotations, and strict 3-way match variance workflow**. |
| **Warehouse Management (WMS)** | Missing / Minimal (`Verified`) | `V002`/`V003` warehouses | Warehouses exist, but **no bins/locations, putaway, picking, packing, or cycle count workflows**. |
| **Inventory & Costing** | Partial-Strong (`Verified`) | `V003`, `InventoryService.kt` | Stock ledger/movements/transfers exist; **costing policy (ADR-010) and negative stock policy (ADR-011) are still Open**. |
| **Distribution & Logistics** | Missing (`Verified`) | No route/fleet/POD tables in `V001`–`V010` | **No routes, vehicles, dispatch planning, or Proof of Delivery (POD)**. |
| **Sales Force Automation (SFA)** | Missing (`Verified`) | No visit/van-sales tables in `V001`–`V010` | **No sales visits, van sales, stock-on-van, or territory field collection**. |
| **CRM & Customer Service** | Missing (`Verified`) | No CRM tables in `V001`–`V010` | **No leads, opportunities, cases, or customer service history**. |
| **AR / AP / Treasury / GL** | Strong baseline (`Verified`) | `V004`, `V005`, `ReceivablePayableService.kt`, `AccountingService.kt`, `FinanceTreasuryReportService.kt` | Double-entry GL, COA, periods, AR/AP allocations, treasury exist; missing **Cost Centers, Budgets, formal posting matrix doc, and bank reconciliation automation**. |
| **Tax & Compliance (Indonesia)** | Partial / Unverified (`Suspected`) | Tax fields in sales/purchasing/finance | **No verified Indonesia e-Faktur / statutory tax compliance engine** (ADR-015 Open). |
| **HR & Payroll** | Baseline exists (`Verified`) | `V007`, `HrmService.kt` | Employees, attendance, leave, payroll exist; requires local Indonesian labor/BPJS/PPh21 compliance verification. |
| **BI & Analytics** | Baseline exists (`Verified`) | `V006`, `DashboardKpiService.kt`, `ReportingBiService.kt` | Dashboards and exports exist; missing semantic layer and read-replica isolation for enterprise load. |
| **Integration & Automation** | Minimal (`Verified`) | `BulkImportService.kt`, `DeskRoutes.kt` | Excel/CSV bulk import exists; **no webhooks, connector hub, transactional outbox/inbox, or DLQ**. |

---

## 3. Architectural Decision Gate (Must Resolve Before Any Code Changes)

Per `.agents/rules/nerp-architecture.md` Rule #1 ("Jangan mengganti stack atau arsitektur tanpa persetujuan eksplisit pemilik produk") and `SKILL.md` Section 2:

There are only **two valid paths forward**, and **implementation MUST NOT begin** until the product owner approves one:

1. **Option A — Rebuild / New Solution on Locked V3 Stack (C# WPF + ASP.NET Core + EF Core + Npgsql + PostgreSQL)**
   - Follows ADR-002, ADR-003, ADR-005 strictly.
   - Means starting a new `.NET` solution (`src/NERP.*`, `tests/NERP.*`) — either in a fresh repository/branch or alongside the legacy Kotlin codebase while migrating domain concepts cleanly.
   - **Trade-off**: Rebuilds 84 tables, 139 endpoints, and desktop UI from scratch; preserves strict compliance with V3 locked rules.
2. **Option B — Supersede ADR-002 / ADR-003 / ADR-005 via Approved ADR to Keep Existing Kotlin Stack**
   - Keeps the existing working Kotlin 2.1 + Compose Desktop + Ktor + jOOQ + Flyway + PostgreSQL 16 codebase and closes the V3 enterprise gaps (multi-tenancy/RLS, OpenAPI, outbox/worker, modular boundaries, WMS/Distribution/CRM/Quotations/Tax) incrementally.
   - **Trade-off**: Requires formal Product Owner approval to supersede ADR-002, ADR-003, and ADR-005 and update `.agents/rules/nerp-architecture.md`.
