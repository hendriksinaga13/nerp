# ADR-023: Phase 1 .NET 8 LTS Foundation & Coexistence with Legacy Kotlin Codebase

- **Date**: 2026-12-22
- **Status**: Accepted (Owner approved Option A)
- **Owner**: Product Owner

## Context
The repository `/home/antigravity/nerp` currently contains a working Kotlin 2.1 + Compose Multiplatform + Ktor + jOOQ codebase (`nerp-shared`, `nerp-license`, `nerp-server`, `nerp-desktop`, `nerp-testing`). The NERP Enterprise V3 rules (`.agents/rules/nerp-architecture.md`) and `ADR-002`/`ADR-003`/`ADR-005` lock **C# WPF + ASP.NET Core + PostgreSQL + EF Core + Npgsql**.

## Decision
1. Keep all legacy Kotlin subprojects untouched during early V3 phases so no working reference implementation is lost.
2. Build the NERP Enterprise V3 foundation under `src/` and `tests/` targeting **.NET 8.0 LTS** (`global.json`, `Directory.Build.props`, `Directory.Packages.props`, `NERP.sln`, `NERP.Windows.sln`).
3. Maintain strict layer isolation:
   - `NERP.Domain.Shared`: zero dependency on ASP.NET Core, EF Core, Npgsql, or WPF; `decimal` only for money/quantities.
   - `NERP.BuildingBlocks.Application`: application ports (`IUnitOfWork`, `IOutboxWriter`, `IIdempotencyStore`, `TenantContext`, `PagedRequest`).
   - `NERP.Api`: ASP.NET Core 8 Web API with structured JSON logging, `CorrelationIdMiddleware`, RFC 7807 Problem Details, `/live`, `/ready`, `/health`, `/api/v1/system/info`, and `/openapi/v1.json`.
   - `NERP.Worker`: background worker host with `OutboxDispatcherWorker`.
   - `NERP.Desktop.Wpf`: Windows WPF MVVM presentation shell (`net8.0-windows`) consuming `NERP.Api` over HTTP only.
4. Pin EF Core 8 (`Npgsql.EntityFrameworkCore.PostgreSQL`), `Swashbuckle.AspNetCore`, `xunit`, `Testcontainers.PostgreSql`, and `NetArchTest.Rules` in `Directory.Packages.props` for Phase 2 wiring once NuGet restore (`api.nuget.org`) is available in CI or local dev.

## Consequences
- `NERP.sln` compiles cleanly on Linux and Windows with `TreatWarningsAsErrors=true` and zero external NuGet dependency in Phase 1.
- `NERP.Windows.sln` includes `NERP.Desktop.Wpf` for Windows build/run environments.
- Phase 2 (Platform, Tenant, IAM + EF Core/Npgsql migrations) requires NuGet access to `api.nuget.org` (or a mirrored NuGet feed).
