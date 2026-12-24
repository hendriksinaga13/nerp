# NERP Enterprise V3 — Hardcore Audit & Bug Elimination Roadmap (`Wave 0 → Wave 5`)

- **Baseline Commit**: `HEAD b650847` / `30059e8` (42 P0, 45 P1, 28 P2, 20 P3 open groups verified)
- **Target End-State**: **0 P0, 0 P1, 0 P2, 0 P3** verified with live PostgreSQL 16 CI, real Windows `net8.0-windows` `.exe` build, real Android Gradle compile, and clean `run-nerp-audit.sh`.

---

## Wave 0 — Hardcore Audit Foundation & In-App Audit Module (`PR #23`, Active)
- Install permanent `.agents/skills/nerp-enterprise-v3-application-audit/` (`SKILL.md`, `references/`, `templates/`, `scripts/run-nerp-audit.sh`) and `.agents/rules/nerp-audit.md`.
- Replace all 4 stale Phase 0 files in `docs/audit/`.
- Upgrade `GET /api/v1/platform/audit-logs` with filters (`action`, `entityType`, `search`, `fromUtc`, `toUtc`, `limit`).
- Add RBAC-protected, secret-free `GET /api/v1/system/diagnostics`.
- Add Desktop WPF tab **`Audit & Diagnostik`** (`AuditDiagnosticsView.xaml` + `AuditDiagnosticsTabViewModel`) & sidebar **Database Mode Badge**.
- Add `AUD-001..003` checks to `NERP.Foundation.Checks` (88/88 checks).

## Wave 1 — P0 Security, IAM, RLS, PostgreSQL 16 Live Runtime & CI Gate (`PR #24` / `v3.0.3`)
- Close `BUG-P0-01..12`, `BUG-P0-39`, and `BUG-P1-07..18`:
  - Fix cross-role permission/scope escalation, null-scope bypass, `MustChangePassword` enforcement, atomic refresh rotation, DB-backed `FirstRunSetupGate`, webhook SSRF + encrypted secrets + HMAC replay window, `AuditRedactor` (`TaxId`/NPWP + word-boundary `nik` + valid JSON).
  - Fix all 5 PG16 runtime blockers: ambient tenant context for pre-auth/auth RLS, migration `004` (`platform.outbox_messages`, unique `natural_key`, idempotent `DROP POLICY IF EXISTS`, GL immutability guard), `CreateExecutionStrategy().ExecuteAsync`, detached `Version` concurrency handling, `.HasColumnType("jsonb")`, real DB probe on `/ready`.
  - Add `UseForwardedHeaders()`, CORS, HTTP security headers, expanded rate limits, and fix `POST /finance/settlements` AP authorization.
  - Fix `.github/workflows/ci-cd.yml` and add a **live `postgres:16-alpine` integration test job** in `.github/workflows/dotnet-v3-ci.yml`.

## Wave 2 — P0/P1 Core Domain, Accounting, Tax, Inventory & SFA Sync Integrity (`PR #25` / `v3.0.4`)
- Close `BUG-P0-13..30` and `BUG-P1-19..33`:
  - Wrap multi-step Finance, Inventory, WMS, Distribution, Procurement, Sales, and SFA mutations in atomic transactions with row locks / persisted idempotency keys.
  - Fix FX 16,000x PO/GRN/Return valuation, Sales Return COGS valuation, 3-way match `Received - Returned` + invoiced-only credit/debit notes, duplicate `ProductId` line handling, lot reservation mismatch, real AR exposure + `OpenSalesOrderExposure`, `taxRateOverride` bounds, SoD on all 4 approvals/overrides, and real `TrackingMode`/`CostingMethod` adapters.
  - Fix MWA negative-stock recovery, FEFO expired/quarantine/inactive filtering, negative stop weight overload bypass, server-side SFA version conflict check + clock-skew + cumulative exposure cap, Indonesia PPh 22 (`+`) & DPP Nilai Lain precision + Coretax CSV formula escaping, and `BuyXGetY` / promo budget caps.
  - Eliminate all unhandled NRE & `ArgumentException` HTTP 500s across all 12 domain services.

## Wave 3 — P0/P1 Desktop WPF Zero-Crash/Zero-GUID/Full-CRUD & Windows Installer (`PR #26` / `v3.0.5`)
- Close `BUG-P0-31..35` and `BUG-P1-34..40`:
  - Fix all 7 Desktop↔API DTO mismatches (`primaryBarcode`/`barcode`/`standardPrice`/`Version >= 1`, `creditLimitAmount`, PriceList `uomId`+dates, `avgUnitCost`+`sourceDoc*`, SFA `commandType`/`isResolved`, `JsonStringEnumConverter`).
  - Auto-call `LoadLookupsAsync()`, add `ListWarehousesAsync()`, propagate real `LegalEntityId`/`BranchId`/`WarehouseId` across tabs (zero raw GUIDs!), add Org Auto-Heal.
  - Add global `DispatcherUnhandledException` + `try/catch` in `AsyncRelayCommand` & `NerpDesktopApiClient`.
  - Implement real functional UIs for `WmsView`, `DistributionView`, `IndonesiaTaxView`, `SfaConflictsView` (Resolve + Policy), `ExecutiveBiView` (real data), `WpfA4PrintService`, keyboard shortcuts (`F5`/`Ctrl+S`/`Enter`), and Admin screens (Org Hierarchy, IAM Users/Devices/Password).
  - Fix `NERP.Desktop.Wpf.iss` (`PrepareToInstall`/`[UninstallRun]` stop `NERP.Api.exe`, optional PG16 connection UX), `LocalServerBootstrapper` (`127.0.0.1` binding + lifecycle cleanup), `JALANKAN-NERP.bat`, and `windows-installer.yml` tag versioning.

## Wave 4 — DB Relational Wave DB-2, Real `NERP.Worker`, Android SFA & Deploy Hardening (`PR #27` / `v3.1.0`)
- Close `BUG-P0-36..38`, `BUG-P0-40..42`, and `BUG-P1-41..45`:
  - Migrate remaining 8 JSONB modules (`IAM`, `Procurement`, `Sales`, `Finance`, `WMS`, `Distribution`, `SFA`, `IntegrationsBI`) to direct relational EF Core tables + composite `(tenant_id, id)` FKs + missing indexes + append-only `GRANT SELECT, INSERT`.
  - Implement real `OutboxDispatcherWorker` in `NERP.Worker` & fix `NERP.Worker/Dockerfile` (`aspnet:8.0`).
  - Fix 2 Android SFA P0 bugs (`CreditLimit` `JsonObject` parser & Non-LWW `SyncEventOutcome` status mapping) + Wave 1 gaps (product picker, multi-line cart, JWT refresh, WorkManager cancel on 401, Gradle wrapper + CI compile).
  - Fix Docker WAL archive ownership & atomic `cp/mv`, remove public `5432:5432`, secure `00_create_nerp_app_role.sh`, harden `Caddyfile`, purge broken legacy `deploy/overrides/` & `nerp-up.*`, fix `verify-postgres-and-dr-drill.sh` & `build-windows-installer.ps1`.

## Wave 5 — P2 & P3 Total Zero-Defect Polish (`PR #28` / `v3.1.1`)
- Close all 28 P2 (`BUG-P2-01..28`) and 20 P3 (`BUG-P3-01..20`) items:
  - Complete remaining validations/audit logs/`beforeJson`, `X-Correlation-Id`/derived idempotency limits, RFC 4180 CSV parser, memory leak removal, timing defense, CWD-safe scripts.
  - Delete all dead code, fix N+1/O(N) queries, normalize `DynamicResource` XAML brushes (0 hardcoded hex), fix script counters & rewrite `deploy/README.md` for V3.
  - Run final full audit gate (`P0 = 0`, `P1 = 0`, `P2 = 0`, `P3 = 0`) and publish final Release Readiness Evidence.
