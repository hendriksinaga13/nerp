# NERP Enterprise V3 — Project Audit (`PROJECT_AUDIT.md`)

- **Audit Date**: 2026-12-22
- **Repository Root**: `/home/antigravity/nerp` (branch `main`, HEAD `710de30`)
- **Scope**: Read-only repository discovery & baseline audit per `prompts/00-project-initialization.md`, `.agents/skills/nerp-enterprise-v3-full-production/SKILL.md`, and `.agents/rules/nerp-architecture.md`.
- **Evidence Policy**: Every finding is labeled `Verified`, `Suspected`, or `Unknown` with concrete repository evidence. No production data, migrations, or source code were altered during this audit.

---

## 1. Executive Summary

- **[Verified]** Repository `/home/antigravity/nerp` is an active, mature **Kotlin 2.1 + Compose Multiplatform Desktop + Ktor + jOOQ + Flyway + PostgreSQL 16** modular monolith (`id.nerp:nerp:1.0.0`), containing **5 Gradle subprojects**, **10 Flyway migrations (84 tables)**, **21 application services**, **139 REST route handlers**, **12 test suites**, **GitHub Actions CI/CD**, and **Docker Compose deployment profiles**.
- **[Verified — CRITICAL BLOCKER]** There is a **fundamental stack mismatch** between the existing codebase (Kotlin/JVM/Compose/Ktor/jOOQ) and the locked NERP Enterprise V3 rules in `.agents/rules/nerp-architecture.md` and `SKILL.md` (ADR-002 C# WPF, ADR-003 ASP.NET Core, ADR-005 EF Core + Npgsql). Zero `.sln`, `.csproj`, or `.cs` files exist in the repository.
- **[Verified]** No build/test command was re-executed during this read-only audit turn; test execution status in this turn is therefore **Unknown (Not Re-Run)** (historical CI workflow `.github/workflows/ci-cd.yml` defines `./gradlew check --no-daemon`).

---

## 2. Repository & Build Inventory

### 2.1 Subprojects & Solution Structure (`Verified`)
Evidence: `settings.gradle.kts`, `build.gradle.kts`, `gradle/libs.versions.toml`

| Subproject | Role | Stack / Key Libraries |
|---|---|---|
| `:nerp-shared` | Shared DTOs, domain value types (`Money`), RBAC `Permission` enum | Kotlin 2.1.0, `kotlinx-serialization-json` 1.7.3, `kotlinx-datetime` 0.6.1 |
| `:nerp-license` | Commercial Ed25519 offline license signing/verification & hardware fingerprint | Kotlin JVM 21, `oshi-core` 6.6.6 |
| `:nerp-server` | REST API backend, business services, persistence, exports, CLI utilities | Ktor 3.0.3 (Netty), Koin 4.0.1, jOOQ 3.19.16, HikariCP 6.2.1, Flyway 10.22.0, PostgreSQL 42.7.5, Argon2-JVM 2.11, Quartz 2.5.0, Apache POI 5.3.0, PDFBox 3.0.3 |
| `:nerp-desktop` | Cross-platform desktop UI client & local cache/Docker manager | Compose Multiplatform 1.7.3, Decompose 3.2.2, Ktor Client CIO 3.0.3, SQLDelight 2.0.2 (SQLite) |
| `:nerp-testing` | End-to-end & integration test suites against real PostgreSQL 16 | JUnit 5.11.4, Kotest 5.9.1, MockK 1.13.16, Testcontainers PostgreSQL 1.20.4 |

### 2.2 C# / .NET Artifacts (`Verified`)
- `.sln` / `.csproj` / `.cs` files: **0 files found** in `/home/antigravity/nerp`.

---

## 3. Architecture & Module Boundaries (`Verified`)

Evidence: `nerp-server/src/main/kotlin/id/nerp/server/` and `nerp-desktop/src/jvmMain/kotlin/id/nerp/desktop/`

- **Backend Layout**: Layered single-module monolith (`domain/`, `application/`, `infrastructure/`, `presentation/`) rather than isolated per-domain Gradle subprojects.
  - **21 Application Services**: `AccountingService`, `AdminService`, `AuthService`, `BackupRestoreService`, `BulkImportService`, `DashboardKpiService`, `DeskProductivityService`, `FinanceTreasuryReportService`, `HardeningAdminService`, `HrmService`, `IdempotencyService`, `InventoryService`, `MasterCatalogService`, `MasterPartnerOrgService`, `OfflineSyncService`, `PurchasingService`, `ReceivablePayableService`, `ReportingBiService`, `SalesService`, `ServiceSupport`, `SystemService`.
  - **7 Route Files (139 route handlers)** under `/api/v1/`:
    - `Routes.kt` (14): health, compatibility, auth, sequences, license verify, branches, users, roles, audit-logs
    - `MasterRoutes.kt` (35): products, categories, brands, UOMs, warehouses, customers, suppliers, org/price lists
    - `OperationalRoutes.kt` (27): inventory, stock movements, purchasing (PO/GRN), sales (SO/DO/Invoice), AR/AP
    - `FinanceRoutes.kt` (24): COA, journals, fiscal periods, treasury/cash/bank, financial reports
    - `AnalyticsRoutes.kt` (12): KPI dashboard, BI reports, exports, alerts
    - `HrmHardeningRoutes.kt` (19): employees, attendance, leave, payroll, offline sync, backup/restore, system config
    - `DeskRoutes.kt` (8): global search, print profiles, PDF print formats, timeline comments, bulk import
- **Desktop Layout**: Compose Desktop using `RootComponent.kt` (Decompose state holder) + `NerpApiClient.kt` (HTTP client) + `LocalCacheStore.kt` (SQLite cache) + `DockerStackManager.kt` + 10 screen files. Desktop does **not** connect directly to PostgreSQL (`Verified`).

---

## 4. Database Schema, Migrations & Persistence (`Verified`)

Evidence: `nerp-server/src/main/resources/db/migration/`

- **Migration Engine**: Flyway 10.22.0 (`V001` through `V010`), **84 tables total**:
  - `V001__core_org_and_security.sql` (15 tables)
  - `V002__master_data_core.sql` (17 tables)
  - `V003__inventory_and_purchasing.sql` (14 tables)
  - `V004__sales_ar_ap.sql` (13 tables)
  - `V005__finance_and_accounting.sql` (9 tables)
  - `V006__kpi_reporting_and_alerts.sql` (4 tables)
  - `V007__hrm_and_hardening.sql` (10 tables)
  - `V008__seed_default_category_brand.sql` (seed data)
  - `V009__seed_operational_defaults.sql` (seed data)
  - `V010__desk_productivity_timeline_print.sql` (2 tables)
- **Data Types & Concurrency**:
  - Zero `FLOAT`/`DOUBLE`/`REAL` SQL columns (`Verified`: grep hits were SQL comments only).
  - `TIMESTAMPTZ` used across migrations (`Verified`).
  - Optimistic concurrency column `version BIGINT NOT NULL DEFAULT 0` present on mutable core/master/operational tables (`Verified`).
  - `IdempotencyService.kt` exists (`Verified`: 12 references across code/migrations).
- **Persistence Pattern**: jOOQ `DSLContext` with explicit transactions (`JooqRepositories.kt`, `JooqMasterCatalogRepository.kt`, `JooqMasterPartnerOrgRepository.kt`, and raw jOOQ SQL in newer services).
- **Gaps Verified**:
  - `tenant_id` column: **0 occurrences** across all migrations and server Kotlin code.
  - PostgreSQL `ROW LEVEL SECURITY` policies: **0 occurrences**.
  - Transactional `outbox` / `inbox` tables: **0 occurrences**.

---

## 5. Security, Auth, Audit & Secrets (`Verified`)

Evidence: `ServerConfig.kt`, `JwtService.kt`, `PasswordHasher.kt`, `RouteHelpers.kt`, `.gitignore`, `git ls-files`

- **Password Hashing**: Argon2id via `de.mkammerer:argon2-jvm` (`PasswordHasher.kt:20`, wipes char arrays in `finally`).
- **Authentication**: JWT via `com.auth0.jwt` (`JwtService.kt:21-28`), access + refresh token endpoints in `Routes.kt`.
- **Authorization**: Fine-grained RBAC via `call.requirePermission(Permission.X)` across routes (`Verified` in `MasterRoutes`, `OperationalRoutes`, `FinanceRoutes`, `HrmHardeningRoutes`, `DeskRoutes`).
- **Proxy IP Handling**: `NERP_TRUST_PROXY_HEADERS` opt-in (`ServerConfig.kt:103`) and `resolveClientIp` in `RouteHelpers.kt`.
- **Secrets Hygiene**:
  - `.gitignore` excludes `.env`, `.env.*` (except `.env.example`), `client-server.env`, `vendor-keys/`, `*.key`, `*.lic`, `*.db`, `*.sqlite`, `data/`, `deploy/secrets/` (`Verified`).
  - `git ls-files` shows **0 tracked secret files** (`deploy/overrides/compose.secrets.yaml` is only a Docker Compose override template) (`Verified`).
  - Docker Secrets `*_FILE` pattern supported in `ServerConfig.kt` (`Verified`).
- **Audit Trail**: `appendAudit` / `audit-logs` route exists (`Routes.kt:185`).
- **Suspected / Unverified Security Areas**:
  - `[Suspected]` Branch-level / resource-level IDOR checks need per-endpoint verification across all 139 routes.
  - `[Unknown]` Desktop token storage encryption at rest in `LocalCacheStore.kt` (SQLite) was not inspected in depth during this pass.

---

## 6. Testing, CI/CD, Observability & Deployment (`Verified`)

- **Test Suites (12 files)**:
  - Unit/Config: `SharedDomainTest`, `LicenseCryptoTest`, `ServerConfigTest`, `DesktopFoundationTest`
  - Integration (PostgreSQL 16 Testcontainers): `AuditWave1RegressionTest`, `Phase2FoundationIntegrationTest`, `Phase3MasterDataIntegrationTest`, `Phase4OperationalIntegrationTest`, `Phase5FinanceIntegrationTest`, `Phase6AnalyticsReportingIntegrationTest`, `Phase7HrmHardeningIntegrationTest`, `Phase8ReleaseReadinessTest`, `PhaseBDeskProductivityIntegrationTest`
  - **Execution in this audit turn**: Not re-run (`Unknown` for current working tree; last known CI definition runs `./gradlew check --no-daemon`).
- **CI/CD (`.github/workflows/ci-cd.yml`)**:
  - Runs `./gradlew check --no-daemon` on push/PR to `main` and `v*` tags.
  - Builds server TAR/ZIP with SHA-256 checksums and native desktop installers (`.msi`, `.deb`, `.dmg`).
- **Observability**:
  - `/api/v1/system/health` exists (`Routes.kt:76`); separate `/ready` and `/live` probes **not found** (`Verified`).
  - Structured logging via Logback + `kotlin-logging`; OpenTelemetry / distributed tracing **not found** (`Verified`).
- **Deployment**:
  - `compose.yaml`, `pwd.yml`, `docker-compose.yml`, `deploy/overrides/{compose.noproxy,compose.https,compose.backup-cron,compose.bind-mount-data,compose.secrets,compose.migrator}.yaml`, `deploy/scripts/nerp-up.{sh,ps1}`.
  - No separate worker container/service for async outbox/inbox processing (`Verified`).
