# NERP Enterprise V3 — Release Readiness Evidence (Phase 11 Gate)

- **Release Candidate**: `3.0.0-rc.1`
- **Date**: 2026-12-23
- **Architecture**: .NET 8 LTS Modular Monolith (`NERP.sln` — 17 cross-platform projects; `NERP.Windows.sln` — includes `NERP.Desktop.Wpf`)
- **Legacy Coexistence**: Legacy Kotlin modules (`nerp-*`) remain untouched per ADR-023.

## 1. Automated Quality Gates (Verified in Build Environment)

| Gate (`docs/09-testing-quality-gates.md`) | Status | Evidence |
|---|---|---|
| Build passes (0 Warnings, 0 Errors, `TreatWarningsAsErrors=true`) | **VERIFIED** | `dotnet build NERP.sln --configuration Release --no-restore` |
| Architecture & Module Decoupling (`ARCH-001`..`ARCH-012`) | **VERIFIED** | Zero cross-module compile-time references; domain pure |
| Domain, Money/Decimal & Contract Invariants (`DOM-001`..`DOM-003`) | **VERIFIED** | Decimal-only `Money`/`Quantity`, `PagedRequest`, `OutboxMessage` |
| PostgreSQL RLS & Immutability SQL Migrations (`SQL-001`..`SQL-009`) | **VERIFIED** | All 11 schema migrations enforce `FORCE ROW LEVEL SECURITY` + append-only triggers |
| Security, Tenant Isolation, RBAC, Token Rotation & Device Revoke (`SEC-001`..`SEC-006`) | **VERIFIED** | Cross-tenant `403`, branch escalation `403`, refresh reuse family revoke, static secret hygiene |
| Core ERP Vertical Slices (MasterData, Inventory, Procurement, Sales O2C, Finance/GL) | **VERIFIED** | `MD-001..003`, `INV-001..004`, `PROC-001..003`, `SALES-001..003`, `FIN-001..003` |
| Extended Capabilities (WMS/FEFO, Distribution/POD, SFA Offline Sync, Tax/Coretax, Promo, Integrations, BI) | **VERIFIED** | `WMS-001..002`, `DIST-001`, `SYNC-001..003`, `TAX-001`, `PROMO-001`, `INT-001`, `BI-001` |
| Load & Concurrency SLO Benchmark (`PERF-001`, ADR-016) | **VERIFIED** | 100 concurrent authenticated HTTP requests: 0 errors, p95 ≤ 250ms, p99 ≤ 500ms |
| Outbox Worker Resilience (`OPS-001`) | **VERIFIED** | Committed outbox messages survive simulated worker restart without loss |
| Security Review, Runbooks, Monitoring & ADRs (`REL-001`) | **VERIFIED** | All Phase 11 docs and ADRs present and reviewed |
| Live PostgreSQL 16 Migrations, FORCE RLS, Append-Only Trigger & DR Restore Drill (`scripts/verify-postgres-and-dr-drill.sh`) | **VERIFIED** | 12/12 SQL migrations applied with 0 errors on `postgres:16-alpine`; non-superuser `nerp_app` fail-closed RLS (`0` rows without tenant context); `DELETE` on `platform.audit_logs` rejected by trigger; real `pg_dump` → clean DB restore completed in **4s** (target RTO ≤ 3600s) |
| Rate Limiting (`429`) & Complete Dynamic OpenAPI 3.0.3 (`API-002`) | **VERIFIED** | Sensitive endpoints rate-limited with RFC 7807 `429` + `correlationId`; `/openapi/v1.json` dynamically enumerates all Phase 1–10 routes |

## 2. Remaining Target-Environment Gates (Windows / Online NuGet)
Per engineering honesty standards, **mass-production go-live still requires completing these environment-specific gates** on a Windows / online staging host:

1. **Online NuGet Restore & EF Core Runtime Switch**: Restore `Npgsql.EntityFrameworkCore.PostgreSQL` in `src/NERP.Persistence.Postgres` and wire EF Core repositories in place of in-memory mirrors on the online staging environment, plus run `dotnet list package --vulnerable`.
2. **Windows WPF Client Build, Interactive UAT & Code Signing**: Run `scripts/build-windows-installer.ps1` on Windows 10/11 (with Authenticode PFX certificate) and verify all 6 XAML views interactively on target PCs.
3. **External Penetration Test & Product Owner UAT Sign-off**: Complete security pentest and pilot customer UAT sign-off before mass distribution.
