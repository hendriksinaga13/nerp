# NERP Enterprise V3 — 8 Audit Domains, Severity Rubric & Release Gates

## 1. Severity Classification Rubric

| Severity | Label | Strict Definition | Release Gate |
| :-: | :--- | :--- | :--- |
| **P0** | **KRITIS (Blocker)** | Authentication/RBAC/tenant RLS bypass, privilege escalation, SSRF/secret leak, financial/tax/FX/inventory data corruption, double-posting/non-atomic ledger drift, Non-LWW violation, deterministic runtime crash in primary flows, broken PostgreSQL runtime, or broken CI/deployment outage. | **MUST BE 0** before any production or customer release. |
| **P1** | **TINGGI (High)** | Unhandled HTTP 500s (`NullReferenceException`, `ArgumentException`, `KeyNotFoundException`, `OverflowException`), missing SoD, broken state transitions, missing DB persistence UX in installer, stub/read-only core UI tabs, missing Admin screens, JSONB bypass of relational tables, or severely stale audit governance docs. | **MUST BE 0** for General Availability (GA); any temporary deferral requires explicit product-owner ADR sign-off. |
| **P2** | **MENENGAH (Medium)** | Missing `Guid.Empty`/duplicate/active-flag guards, missing audit logs or `beforeJson` snapshots, unbounded correlation/idempotency string lengths, CSV parser edge cases, unbounded in-memory cache growth, timing side-channels, silent UI catch blocks, or CWD-dependent helper scripts. | Must be scheduled and closed in hardening wave before enterprise scale-out. |
| **P3** | **RENDAH (Low)** | Dead/unreachable code, N+1 or O(N) lookups on small/medium tables, minor version/rounding/tie-breaker inconsistencies, hardcoded XAML color literals outside `Themes/`, inaccurate log counters, or minor doc drift. | Cleaned in final zero-defect polish wave. |

---

## 2. The 8 Mandatory Audit Domains

### Domain 1 — Backend API, Middleware & 12 Domain Services
- Verify strict module isolation (`ARCH-001..012`), zero cross-module project references.
- Inspect `JwtTenantAuthMiddleware`, `ScopedAuthorizationEvaluator`, `CorrelationIdMiddleware`, rate limiting, `UseForwardedHeaders`, CORS, and security headers.
- Inspect every write method across all 12 services (`Platform`, `Identity`, `MasterData`, `Inventory`, `Procurement`, `Sales`, `Finance`, `Warehouse`, `Distribution`, `SfaSync`, `ComplianceAndPromotions`, `IntegrationsAndBi`) for:
  - Null/empty/negative/enum/currency/date validation (zero HTTP 500s on bad JSON).
  - Atomic multi-step writes, optimistic concurrency (`Version`), idempotency key persistence, and DB row locking.
  - Segregation of Duties (SoD), non-negative inventory/GL balance, Indonesia PPN/PPh/Coretax precision, and Non-LWW SFA conflict detection.
  - Complete append-only `AuditLog` coverage with `AuditRedactor` masking all PII/secrets (including `TaxId`/NPWP).

### Domain 2 — PostgreSQL 16 Schema, RLS, EF Core/Npgsql & Migrations
- Verify **live PostgreSQL 16 execution** under non-superuser `nerp_app` (`NOBYPASSRLS`): pre-auth login/refresh/setup, authenticated CRUD, concurrent updates (`IsConcurrencyToken`), `JSONB` columns, and `platform.outbox_messages`.
- Audit relational parity across all 12 modules (identify any module still storing core business entities in JSONB `platform.module_documents`).
- Verify `FORCE ROW LEVEL SECURITY` + fail-closed `current_setting('app.current_tenant_id', true)` on every tenant-owned table, idempotent `DROP POLICY IF EXISTS`, composite `(tenant_id, id)` FKs, append-only triggers/grants, and query/FK indexes.

### Domain 3 — Desktop WPF Client (`NERP.Desktop.Core` + `NERP.Desktop.Wpf`)
- Verify zero EF Core/Npgsql/module references in Desktop projects.
- Verify zero hardcoded dummy companies/data and complete GUI CRUD across every tab (no stub TextBlock views or dead buttons without `Command`).
- Verify `LoadLookupsAsync()` is wired in production lifecycle (not only in tests), zero raw `Guid` inputs/columns in operational views, `DynamicResource`-only theming, working keyboard shortcuts (`F5`, `Ctrl+S`, `Enter`), global `DispatcherUnhandledException` + `try/catch`, and Admin screens (`Audit & Diagnostik`, Org, IAM, Health).

### Domain 4 — Cross-Boundary API ↔ Client DTO Contracts
- Compare EVERY JSON request body and response field name, nullability, nested object shape (e.g., `Money { amount, currencyCode }`), and enum representation (`JsonStringEnumConverter` vs integer) between:
  - `NERP.Api/Endpoints/*.cs` & `Domain/*Entities.cs`
  - `NERP.Desktop.Core/Services/NerpDesktopApiClient.cs`
  - `mobile/nerp-sfa-android/**/SfaApiDtos.kt` & `SfaRepository.kt`

### Domain 5 — Mobile Android Kotlin SFA (`mobile/nerp-sfa-android/`)
- Verify OWASP MASVS v2 controls (`allowBackup=false`, cleartext blocked, `EncryptedSharedPreferences`, anti-Mock-GPS, 401 token wipe + WorkManager cancel).
- Verify 5-command allowlist (including `OUTLET_REGISTRATION` NOO), `BigDecimal`-only calculations, server-aligned Non-LWW `SyncEventOutcome` status mapping, product picker / cart UX, and real Gradle compilation in CI.

### Domain 6 — Windows Installer, Worker, Docker, Caddy & Scripts
- Verify `NERP.Desktop.Wpf.iss`, `install-local-api-service.ps1`, `LocalServerBootstrapper.cs`, and `*.bat` scripts for: clean stop of old `NERP.Api.exe` on upgrade/uninstall, loopback (`127.0.0.1`) default binding, PostgreSQL connection setup UX, and zero secret leaks in CLI/logs/plaintext files.
- Verify `NERP.Worker` real outbox dispatching + matching Docker base image (`aspnet:8.0`), `docker-compose.{prod,cloud}.yml` WAL archive permissions + internal-only port `5432`, `Caddyfile` security/limits, and injection-safe bash/PowerShell scripts.

### Domain 7 — CI/CD Workflows & Verification Tests
- Verify EVERY workflow in `.github/workflows/*.yml` references valid paths/commands and passes cleanly on push/PR/tag.
- Verify `NERP.Foundation.Checks` runs real live-PostgreSQL integration tests alongside InMemory checks and validates actual persisted outputs rather than substring greps.

### Domain 8 — Governance, Skills, Rules & Audit Registers
- Verify `.agents/skills/*/SKILL.md` and `.agents/rules/*.md` are valid, non-contradictory, and enforced.
- Verify `docs/audit/{PROJECT_AUDIT,ARCHITECTURE_GAP_ANALYSIS,TECHNICAL_RISK_REGISTER,IMPLEMENTATION_ROADMAP}.md` accurately reflect current `HEAD`.
