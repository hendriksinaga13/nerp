# NERP Enterprise V3 — Architecture & Implementation Gap Analysis

- **Baseline Date**: 2026-12-24 (`HEAD b650847` / `30059e8` + Wave 0 Audit Foundation)
- **Previous Gap Closed**: The legacy Phase 0 Kotlin-vs-.NET stack conflict is **CLOSED** (`legacy-kotlin/` archived, 20 C# .NET 8 projects live on `main`).

---

## 1. Current Cross-Layer Gap Matrix (`Verified`)

| Architecture Dimension | Target Standard (Locked ADRs & Skills) | Actual Current State (`Verified`) | Severity | Target Wave |
| :--- | :--- | :--- | :-: | :-: |
| **IAM & Scoped RBAC** | Per-assignment `(Role, Permissions, Scope)` enforcement + mandatory `MustChangePassword` + atomic refresh rotation | Flattened permissions detached from scopes (`SecurityPrimitives.cs:222-236`), null-scope bypass, unenforced `MustChangePassword`, refresh TOCTOU | **P0** | Wave 1 |
| **PostgreSQL 16 Live Runtime** | Clean startup, auth, CRUD, outbox, and fail-closed RLS under `nerp_app` (`NOBYPASSRLS`) | 5 P0 runtime defects: pre-auth/auth RLS outage, missing `platform.outbox_messages`, retry+tx conflict, detached `Version` concurrency error, missing `jsonb` column mapping | **P0** | Wave 1 |
| **Database Relational Parity** | 12/12 modules in direct relational tables with composite `(tenant_id, id)` FKs & immutable triggers (`ADR-DB-001..023`) | 4/12 modules relational (`Platform`, `MasterData`, `Inventory`, `ComplianceAndPromotions`); **8/12 modules still in JSONB `platform.module_documents`** (bypassing GL triggers & constraints); composite FKs on 2/12 schemas only | **P1** | Wave 4 |
| **Domain Accounting, Tax & Inventory Invariants** | Atomic ledger+balance+FIFO+GL+subledger, exact Indonesia PPN/PPh 22/23, COGS return valuation, 3-way match `Received - Returned`, strict SoD | 17 P0 domain/financial bugs & 15 P1 validation/SoD/costing bugs verified across 12 services | **P0** | Wave 2 |
| **Desktop WPF Coverage & API Contracts** | 100% Zero-GUID, Full CRUD, Zero-Crash, exact DTO parity across all modules & Admin screens | 42/126 API endpoints wired; **7 silent DTO mismatches**; `LoadLookupsAsync()` never called in live WPF; 4 tabs need raw GUIDs; 5/10 tabs stub/read-only; `AuditDiagnosticsView` added in Wave 0; Org/IAM/Approval screens missing | **P0** | Wave 3 |
| **Mobile Android Kotlin SFA** | Offline Room + WorkManager, 5 commands (incl. NOO), strict Non-LWW, OWASP MASVS v2, CI Gradle build | Wave 1 exists (17 files) but crashes on `Customer.creditLimit` `JsonObject` and maps integer `SyncEventOutcome.Status` to `APPLIED` (Non-LWW violation); no Gradle wrapper/CI compile; Waves 2–3 unimplemented | **P0** | Wave 4 |
| **Background Worker (`NERP.Worker`)** | Reliable transactional outbox dispatcher & dead-letter monitor | No-op `Task.Delay(10s)` stub; Dockerfile uses `dotnet/runtime:8.0` lacking `Microsoft.AspNetCore.App` | **P0** | Wave 4 |
| **Windows Installer & Upgrade Lifecycle** | Zero-code install + clean `NERP.Api.exe` stop on upgrade/uninstall + optional PG16 connection setup | Silent fallback to volatile InMemory; stale `NERP.Api.exe` process stays alive across upgrades; `LocalServerBootstrapper` binds `0.0.0.0` | **P1** | Wave 3 |
| **CI/CD & Test Truthfulness** | 100% green workflows + real PG16 integration tests + Android compile + Docker build checks | `.github/workflows/ci-cd.yml` fails every push calling deleted `./gradlew`; 0/85 tests hit live PostgreSQL 16; `verify-postgres-and-dr-drill.sh` omits migrations 002 & 003 | **P0** | Wave 1 |
| **Audit & Self-Diagnostics** | Repeatable audit skill, fresh `docs/audit/`, filtered append-only Audit Trail & live System Diagnostics UI | **Wave 0 closes this gap**: Skill MD + Rule + Script + `docs/audit/` refresh + `GET /api/v1/system/diagnostics` + `AuditDiagnosticsView.xaml` + `AUD-001..003` | **Closing (Wave 0)** | Wave 0 |

---

## 2. 12-Module PostgreSQL Relational Parity Breakdown

| # | Module | Current Postgres Implementation | Relational Gap |
| :-: | :--- | :--- | :--- |
| 1 | `Platform` | Direct EF Core (`5` tables) | Add `platform.outbox_messages` (Wave 1); fix `jsonb` column types |
| 2 | `MasterData` | Direct EF Core (`10` tables) | Fix detached `Version` concurrency update (Wave 1); add remaining composite FKs |
| 3 | `Inventory` | Direct EF Core (`4` tables) | Fix `EnableRetryOnFailure` + tx & `Version` update (Wave 1); atomic unit-of-work |
| 4 | `ComplianceAndPromotions` | Direct EF Core (`3` tables) | Convert synchronous methods to async; add audit logs & tax/promo math fixes |
| 5 | `Identity` | JSONB `platform.module_documents` | Migrate 6 `iam.*` tables to direct EF Core (Wave 4) |
| 6 | `Procurement` | JSONB `platform.module_documents` | Migrate 9 `procurement.*` tables to direct EF Core (Wave 4) |
| 7 | `Sales` | JSONB `platform.module_documents` | Migrate 9 `sales.*` tables to direct EF Core (Wave 4) |
| 8 | `Finance` | JSONB `platform.module_documents` | Migrate 8 `finance.*` tables to restore DB-level GL immutability triggers (Wave 4; add `module_documents` GL guard in Wave 1) |
| 9 | `Warehouse` | JSONB `platform.module_documents` | Migrate 6 `wms.*` tables to direct EF Core (Wave 4) |
| 10 | `Distribution` | JSONB `platform.module_documents` | Migrate 5 `distribution.*` tables to direct EF Core (Wave 4) |
| 11 | `SfaSync` | JSONB `platform.module_documents` | Migrate 4 `sfa.*` tables to enforce DB-level `uq_sfa_inbox_dedup` (Wave 4) |
| 12 | `IntegrationsAndBi` | JSONB `platform.module_documents` (sync-over-async) | Migrate 4 `integrations_bi.*` tables + true async (Wave 4) |
