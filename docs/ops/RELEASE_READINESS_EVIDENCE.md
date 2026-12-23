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

## 2. Target-Environment Gates (Pending Live Infrastructure Execution)
Per engineering honesty standards, **production go-live requires completing these gates on the target Staging/CI environment** (not executable inside this offline Linux sandbox):

1. **Online NuGet Restore & Live PostgreSQL 16 Integration**: Restore `Npgsql.EntityFrameworkCore.PostgreSQL` & `Testcontainers.PostgreSql` (pinned in `Directory.Packages.props`), execute all 11 SQL migrations against live PostgreSQL 16, and run `dotnet list package --vulnerable`.
2. **Windows WPF Client Build & Code Signing**: Execute `NERP.Windows.sln` on `windows-latest` CI runner (`.github/workflows/dotnet-v3-ci.yml`) and sign desktop installer artifacts.
3. **Live Staging DR Restore Drill**: Execute **Runbook 4** against real PostgreSQL 16 WAL archive/PITR and record actual measured RPO (≤ 15m) and RTO (≤ 1h).
4. **External Penetration Test & UAT Sign-off**: Complete security pentest and Product Owner UAT sign-off on Staging.
