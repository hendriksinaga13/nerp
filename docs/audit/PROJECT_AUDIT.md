# NERP Enterprise V3 — Forensic Project Audit (`PROJECT_AUDIT.md`)

- **Audit Date**: 2026-12-24
- **Repository Root**: `/home/antigravity/nerp` (baseline `main` @ `b650847` / `30059e8`)
- **Audit Skill**: `.agents/skills/nerp-enterprise-v3-application-audit/SKILL.md`
- **Evidence Policy**: Every finding is labeled `Verified`, `Suspected`, or `Unknown` with concrete `file:line` references or literal executed command outputs. Zero fabricated test claims.

---

## 1. Executive Release Verdict

- **Production Readiness Status**: **`BLOCKED` (42 P0 groups open across Security/PG16/Domain/Desktop/SFA/CI/Deploy)**
- **Architecture Stack Alignment**: **`Verified — ALIGNED`** with locked NERP Enterprise V3 rules (`.agents/rules/nerp-architecture.md`):
  - **20 .NET 8 C# projects** (`NERP.sln`): `NERP.Api`, 12 strictly decoupled `NERP.Modules.*`, `NERP.Persistence.Postgres`, `NERP.Desktop.Core`, `NERP.Desktop.Wpf`, `NERP.Worker`, `NERP.Domain.Shared`, `NERP.BuildingBlocks.Application`, `NERP.Foundation.Checks`.
  - **Native Android Kotlin SFA**: `mobile/nerp-sfa-android/` (Wave 1 Jetpack Compose + Room + WorkManager + OWASP MASVS v2 baseline).
  - **Legacy Kotlin V1/V2**: Cleanly archived under `legacy-kotlin/` (isolated from V3 runtime).
- **Critical Finding (Anti-False-Confidence)**: While InMemory domain checks (`85/85` at baseline) are green, **0 of 85 automated checks execute against live PostgreSQL 16**, hiding **5 P0 PostgreSQL runtime failures**, **7 Desktop↔API DTO contract mismatches**, **2 Android SFA P0 crashes/Non-LWW bugs**, and a **broken `.github/workflows/ci-cd.yml`** referencing a deleted root `./gradlew`.

---

## 2. Verified Repository Inventory (`Verified`)

| Layer | Projects / Paths | Current State (`Verified`) |
| :--- | :--- | :--- |
| **Shared & Building Blocks** | `src/NERP.Domain.Shared/`, `src/NERP.BuildingBlocks.Application/` | Zero AspNetCore/EFCore/WPF refs; `decimal`-only `Money` & `Quantity`. |
| **Backend API & 12 Domain Modules** | `src/NERP.Api/`, `src/NERP.Modules.{Platform,Identity,MasterData,Inventory,Procurement,Sales,Finance,Warehouse,Distribution,SfaSync,ComplianceAndPromotions,IntegrationsAndBi}/` | 126 REST endpoints, zero cross-module compile refs (`ARCH-001..012`), PBKDF2-HMAC-SHA512 (210k), rotating refresh tokens, `AuditRedactor`. |
| **PostgreSQL 16 Persistence** | `src/NERP.Persistence.Postgres/`, 14 SQL migrations, `deploy/nerp-v3-portable-bootstrap.sql` | 4/12 modules direct relational EF Core (`Platform`, `MasterData`, `Inventory`, `ComplianceAndPromotions`); 8/12 still in JSONB `platform.module_documents`; 5 P0 live runtime bugs open. |
| **Background Worker** | `src/NERP.Worker/` | **No-op stub** (`Task.Delay(10s)`) + Dockerfile base image mismatch (`dotnet/runtime:8.0` vs `Microsoft.AspNetCore.App`). |
| **Windows Desktop Client** | `src/NERP.Desktop.Core/` (`net8.0`), `src/NERP.Desktop.Wpf/` (`net8.0-windows`) | Clean API-client MVVM split, DPAPI store, USB HID scanner buffer, First-Run Wizard, new `AuditDiagnosticsView.xaml` (Wave 0). 5/10 operational tabs still stub/read-only and 7 DTO mismatches tracked for Wave 3. |
| **Mobile Android SFA** | `mobile/nerp-sfa-android/` | Wave 1 implemented (17 files, 5 offline commands incl. NOO); 2 P0 runtime bugs & missing Gradle wrapper/CI build tracked for Wave 4. |
| **Windows Installer & Deployment** | `installer/windows/`, `docker-compose.{prod,cloud}.yml`, `deploy/`, `scripts/` | Inno Setup `win-x64` pipeline builds `.exe` in GitHub Actions; upgrade `NERP.Api.exe` stop, PG16 setup UX, WAL archive ownership, and legacy `deploy/overrides/` cleanup tracked for Waves 3–4. |
| **Governance & Skills** | `.agents/skills/` (5 skills), `.agents/rules/` (4 rules) | Full Production, Database Engineering, Desktop WPF UI, Android SFA Kotlin, and new Application Audit skill + `run-nerp-audit.sh`. |

---

## 3. Defect Census Summary (`HEAD 30059e8` Baseline)

Full line-by-line register is maintained in [`.agents/skills/nerp-enterprise-v3-application-audit/references/master-bug-register-p0-to-p3.md`](../../.agents/skills/nerp-enterprise-v3-application-audit/references/master-bug-register-p0-to-p3.md).

| Severity | Baseline Open | Primary Risk Areas |
| :--- | :-: | :--- |
| **P0 — Critical** | **42** | RBAC cross-role/null-scope escalation (`BUG-P0-01..02`), PG16 RLS auth outage + 4 EF/SQL crashes (`BUG-P0-03,08..12`), in-memory `FirstRunSetupGate` (`BUG-P0-06`), webhook SSRF (`BUG-P0-07`), FX 16,000x / COGS / 3-way match / FEFO / PPh 22 / BuyXGetY / GL atomicity (`BUG-P0-13..30`), 7 Desktop DTO & runtime bugs (`BUG-P0-31..35`), 2 Android P0 bugs (`BUG-P0-36..37`), Worker/CI/WAL/5432/Overrides (`BUG-P0-38..42`). |
| **P1 — High** | **45** | Unhandled NRE/ArgumentException 500s, missing SoD, `AuditRedactor` `TaxId` leak & `"nik"` over-redaction, password-change session revocation, `/ready` shallow probe, `UseForwardedHeaders`, 8/12 JSONB repos, Desktop Admin screens & keyboard bindings, Installer PG16 UX & upgrade locking. |
| **P2 — Medium** | **28** | `Guid.Empty`/duplicate/parent FK checks, missing audit logs/`beforeJson`, `X-Correlation-Id` & derived idempotency length overflow, RFC 4180 CSV parser, memory leak caches, sequence burn, timing side-channel, CWD-dependent scripts. |
| **P3 — Low** | **20** | Dead methods/branches, N+1/O(N) queries, minor version/rounding/tie-breaker drift, hardcoded XAML hex colors, stale script counters & `deploy/README.md`. |

---

## 4. Remediation Governance

Every open defect is assigned to a sequential, verifiable PR wave (**Wave 0 → Wave 5**) documented in [`docs/audit/IMPLEMENTATION_ROADMAP.md`](./IMPLEMENTATION_ROADMAP.md). No release may be declared production-ready until **P0 = 0** and live PostgreSQL 16 + Windows XAML + Android Gradle verification gates pass.
