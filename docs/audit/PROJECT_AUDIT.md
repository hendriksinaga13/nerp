# NERP Enterprise V3 — Forensic Project Audit (`PROJECT_AUDIT.md`)

- **Audit Date**: 2026-12-24 (Post-Wave 5 Release `v3.1.1`)
- **Repository Root**: `/home/antigravity/nerp` (Baseline `30059e8` -> Remediated across Waves 0–5, `PR #23..#28`)
- **Audit Skill**: `.agents/skills/nerp-enterprise-v3-application-audit/SKILL.md`
- **Evidence Policy**: Every claim is backed by automated checks (`NERP.Foundation.Checks` 106/106, live PostgreSQL 16 integration CI, Windows `net8.0-windows` WPF CI, Android Kotlin JUnit 4 CI, Docker multi-stage build CI, and `run-nerp-audit.sh` 13/13 PASS / 0 WARN / 0 FAIL).

---

## 1. Executive Release Verdict

- **Production Readiness Status**: **`READY FOR PRODUCTION RELEASE (v3.1.1)` — `0 P0, 0 P1, 0 P2, 0 P3` (`135/135` defect groups `VERIFIED_FIXED`)**
- **Architecture Stack Alignment**: **`Verified — ALIGNED`** with locked NERP Enterprise V3 rules (`.agents/rules/nerp-architecture.md`):
  - **20 .NET 8 C# projects** (`NERP.sln` / `NERP.Windows.sln`): `NERP.Api`, 12 strictly decoupled `NERP.Modules.*`, `NERP.Persistence.Postgres` (12/12 direct relational schemas, 0 JSONB stores), `NERP.Desktop.Core`, `NERP.Desktop.Wpf`, `NERP.Worker`, `NERP.Domain.Shared`, `NERP.BuildingBlocks.Application`, `NERP.Foundation.Checks`.
  - **Native Android Kotlin SFA**: `mobile/nerp-sfa-android/` (Jetpack Compose + Room `MIGRATION_1_2` + WorkManager + JWT refresh + multi-line cart + Gradle 8.9 wrapper + CI JUnit 4).
  - **Legacy Kotlin V1/V2**: Cleanly archived under `legacy-kotlin/` (isolated from V3 runtime & CI).

---

## 2. Verified Repository Inventory (`Post-Wave 5 / v3.1.1`)

| Layer | Projects / Paths | Current State (`Verified`) |
| :--- | :--- | :--- |
| **Shared & Building Blocks** | `src/NERP.Domain.Shared/`, `src/NERP.BuildingBlocks.Application/` | Zero AspNetCore/EFCore/WPF refs; `decimal`-only `Money` & `Quantity`; deterministic SHA-256 `IdempotencyKeyHelper.Derive`. |
| **Backend API & 12 Domain Modules** | `src/NERP.Api/`, 12 `src/NERP.Modules.*/` | All 12 modules hardened with striped locks, bounded caches, full audit logs + `beforeJson`, single-pass `AuditRedactor`, timing-safe PBKDF2, RFC 4180 CSV parser, live HMAC inbound verification, and unified version `3.1.1`. |
| **PostgreSQL 16 Persistence** | `src/NERP.Persistence.Postgres/`, 16 SQL migrations, `deploy/nerp-v3-portable-bootstrap.sql` | **12/12 modules** direct relational EF Core 8 + Npgsql (`0` JSONB repos), composite `(tenant_id, id)` FKs, `FORCE ROW LEVEL SECURITY`, append-only `REVOKE UPDATE, DELETE`, injection-safe `NpgsqlConnectionStringBuilder`, verified live on `postgres:16-alpine` CI. |
| **Background Worker** | `src/NERP.Worker/` | Real multi-tenant RLS-safe `OutboxProcessor` (`FOR UPDATE SKIP LOCKED`, fresh HMAC-SHA256 webhook dispatch, exponential backoff, DLQ) + `aspnet:8.0` Dockerfile verified in Docker CI. |
| **Windows Desktop Client** | `src/NERP.Desktop.Core/`, `src/NERP.Desktop.Wpf/` | All 12 live tabs (Master Data, Inventory, Procurement, Sales, Finance, Tax, WMS, Distribution, SFA, BI, Audit & Diagnostics, Admin & Approval), Zero-GUID lookups, crash immunity, `IsDirty` close guard, `ClientConfigStore.LastError`, 12/12 Light & Dark `DynamicResource` tokens (`0` hardcoded hex brushes). |
| **Mobile Android SFA** | `mobile/nerp-sfa-android/` | Safe `Money` JsonObject parser, fail-closed integer/string Non-LWW `SyncEventStatus`, JWT refresh rotation, WorkManager cancel on 401, searchable product picker & multi-line cart, Room `MIGRATION_1_2`, verified by `verify-android-sfa` CI job. |
| **Windows Installer & Deployment** | `installer/windows/`, `docker-compose.{prod,cloud}.yml`, `deploy/`, `scripts/` | Inno Setup `3.1.1` Dual-Mode `.exe` (optional PG16 wizard, `PrepareToInstall`/`[UninstallRun]` stop, ACL-restricted secrets, cert-store `/sha1` signing), atomic WAL `wal-init`, loopback `127.0.0.1:5432`, Caddy 2 TLS 1.3 with route allowlist & HSTS warning, CWD-safe scripts, and V3 `deploy/README.md`. |
| **Governance & Skills** | `.agents/skills/` (5 skills), `.agents/rules/` (4 rules) | Full Production, Database Engineering, Desktop WPF UI, Android SFA Kotlin, Application Audit skill + `run-nerp-audit.sh` (`PASS=13 | WARN=0 | FAIL=0`). |

---

## 3. Final Defect Census (`Baseline 30059e8` -> `Post-Wave 5 v3.1.1`)

Full register maintained in [`.agents/skills/nerp-enterprise-v3-application-audit/references/master-bug-register-p0-to-p3.md`](../../.agents/skills/nerp-enterprise-v3-application-audit/references/master-bug-register-p0-to-p3.md).

| Severity | Baseline Open | Post-Wave 5 Open | Verified Fixed | Remediation Waves |
| :--- | :-: | :-: | :-: | :--- |
| **P0 — Critical** | 42 | **0** | **42** | Waves 1–4 (`PR #24..#27`) |
| **P1 — High** | 45 | **0** | **45** | Waves 0–4 (`PR #23..#27`) |
| **P2 — Medium** | 28 | **0** | **28** | Wave 5 (`PR #28` / `v3.1.1`) |
| **P3 — Low** | 20 | **0** | **20** | Wave 5 (`PR #28` / `v3.1.1`) |
| **Total** | **135** | **0** | **135** | **100% Closed & Verified** |
