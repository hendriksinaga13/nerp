# NERP Enterprise V3 — Hardcore Audit & Bug Elimination Roadmap (`Wave 0 → Wave 5` — COMPLETED)

- **Baseline Commit**: `HEAD b650847` / `30059e8` (42 P0, 45 P1, 28 P2, 20 P3 = **135 open defect groups**)
- **Final Release State (`v3.1.1`)**: **`0 P0, 0 P1, 0 P2, 0 P3` (`135/135 VERIFIED_FIXED`)** verified across **106/106** `NERP.Foundation.Checks`, live PostgreSQL 16 CI, Windows WPF CI, Android SFA Kotlin CI, Docker multi-stage build CI, and `run-nerp-audit.sh` (`PASS=13 | WARN=0 | FAIL=0`).

---

## Wave 0 — Hardcore Audit Foundation & In-App Audit Module (`PR #23` — `MERGED / VERIFIED`)
- Installed permanent `.agents/skills/nerp-enterprise-v3-application-audit/` (`SKILL.md`, `references/`, `templates/`, `scripts/run-nerp-audit.sh`) and `.agents/rules/nerp-audit.md`.
- Replaced stale Phase 0 files in `docs/audit/`.
- Upgraded `GET /api/v1/platform/audit-logs` with filters (`action`, `entityType`, `search`, `fromUtc`, `toUtc`, `limit`), added RBAC-protected `GET /api/v1/system/diagnostics`, added WPF tab **`Audit & Diagnostik`**, and added `AUD-001..003`.

## Wave 1 — P0 Security, IAM, RLS, PostgreSQL 16 Live Runtime & CI Gate (`PR #24` / `v3.0.3` — `MERGED / VERIFIED`)
- Closed `BUG-P0-01..12`, `BUG-P0-39`, and `BUG-P1-07..18` (`SEC-007`, `SEC-008`, `PG-001`):
  - Per-assignment `ScopedRoleGrant`, null-scope guard, `MustChangePassword` enforcement, atomic `FOR UPDATE` refresh rotation, DB-backed `FirstRunSetupGate`, webhook SSRF/redaction/HMAC replay, `AuditRedactor` `TaxId`/`nik` fixes.
  - All 5 PG16 runtime fixes (`BeginTenantScope`, Migration `004`, `CreateExecutionStrategy`, detached `Version` `OriginalValue`, `.HasColumnType("jsonb")`, real `/ready` DB probe, live `postgres:16-alpine` CI job).

## Wave 2 — P0/P1 Core Domain, Accounting, Tax, Inventory & SFA Sync Integrity (`PR #25` / `v3.0.4` — `MERGED / VERIFIED`)
- Closed `BUG-P0-13..30` and `BUG-P1-19..33` (`DOM-004..007`):
  - Multi-line rollback, persisted idempotency keys, live AR Credit Hold, lotted DO, real COGS restock, 3-way match `Received - Returned`, FX base-currency GRN/Return, MWA negative-stock recovery, strict FEFO filtering, server-side Non-LWW SFA checks, Indonesia PPh 22 `+` & exact DPP Nilai Lain & Coretax CSV formula escaping, `BuyXGetY` budget guards, and complete null/input validation across all 12 modules.

## Wave 3 — P0/P1 Desktop WPF Zero-Crash/Zero-GUID/Full-CRUD & Windows Installer (`PR #26` / `v3.0.5` — `MERGED / VERIFIED`)
- Closed `BUG-P0-31..35` and `BUG-P1-34..40` (`DESK-014..016`, `PKG-002`):
  - Fixed all 7 Desktop↔API DTO mismatches, auto-loaded Zero-GUID lookups across all 12 tabs, global crash immunity, live WMS/Distribution/Tax/SFA/BI/Admin-Approval tabs, keyboard shortcuts (`F5`/`Ctrl+S`/`Enter`), DPAPI session restore, `127.0.0.1` local API bootstrapper, Inno Setup PG16/upgrade/uninstall hardening, secure `JALANKAN-NERP.bat`, and tag-driven `windows-installer.yml`.

## Wave 4 — DB Relational Wave DB-2, Real `NERP.Worker`, Android SFA & Deploy Hardening (`PR #27` / `v3.1.0` — `MERGED / VERIFIED`)
- Closed `BUG-P0-36..38`, `BUG-P0-40..42`, and `BUG-P1-41..45` (`WRK-001`, `DB-004`, `DEPLOY-001`, `SFA-002`):
  - Migrated all 12/12 modules to direct relational EF Core 8 tables (`0` JSONB stores) + Migration `005` composite `(tenant_id, id)` FKs, tenant-leading indexes, and append-only `REVOKE UPDATE, DELETE`.
  - Implemented real multi-tenant RLS-safe `NERP.Worker` `OutboxProcessor` + `aspnet:8.0` Dockerfile.
  - Hardened Android SFA Kotlin (`Money` JsonObject parser, fail-closed Non-LWW status, JWT refresh, 401 WorkManager cancel, product picker & multi-line cart, Room `MIGRATION_1_2`, Gradle 8.9 wrapper & CI).
  - Hardened Docker/Caddy/Scripts (atomic WAL `wal-init`, loopback `127.0.0.1:5432`, discrete `NERP_DB_*`, quoted `psql -v`, Caddy limits/CSP/routes, clean V3 overrides, cert-store `/sha1` signing).

## Wave 5 — P2 & P3 Total Zero-Defect Polish (`PR #28` / `v3.1.1` — `COMPLETE`)
- Closed all 28 P2 (`BUG-P2-01..28`) and 20 P3 (`BUG-P3-01..20`) groups (`POL-001..003`):
  - `IdempotencyKeyHelper.Derive` (`<=128` SHA-256), `CorrelationIdMiddleware` regex sanitization, complete audit logs + `beforeJson`, single-pass `AuditRedactor`, timing-safe PBKDF2 + 64-stripe device lock, batched `GetRolesByIdsAsync`, O(1) `GetCustomerByIdAsync`, targeted `CountOpenConflictsByDeviceAsync`.
  - RFC 4180 CSV parser, Inventory active-lot expiry/serial `409` guards & per-lot `ReconcileAsync`, Quotation price lock & zero SO sequence burn & initial `Version = 0`, Finance `allowOverdraft = false` default guard (`409`) & live `LockPeriodAsync`, Distribution `PartialRejected` recipient check, `0` IDR Faktur guard, Outbound webhook idempotency dedupe & Inbound live HMAC-SHA256 verification.
  - Desktop port `8080` alignment, `FileClientConfigStore.LastError`, ViewModel refresh error surfacing, `ShellViewModel` `IsDirty` close guard, 0 hardcoded XAML hex brushes (`OverlayScrimBrush` / `ModalScrimStrongBrush`), CWD-safe scripts, `BUILD-INSTALLER-EXE.bat` `3.1.1` + `ISCC.exe` pre-check, V3 `deploy/README.md`, HSTS opt-in warning, and CI NuGet CVE scan.
