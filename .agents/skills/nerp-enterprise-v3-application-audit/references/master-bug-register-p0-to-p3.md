# NERP Enterprise V3 — Master Bug & Error Register (P0 Kritis → P3 Rendah)

- **Baseline Audit Commit**: `HEAD 30059e8` (merged via PR #22 at `b650847`)
- **Audit Standard**: `.agents/skills/nerp-enterprise-v3-application-audit/SKILL.md`
- **Status Legend**: `OPEN` | `IN_PROGRESS` | `VERIFIED_FIXED`

---

## Summary Counts (Baseline)

| Severity | Open | Fixed | Target Remediation Waves |
| :--- | :-: | :-: | :--- |
| **P0 — Kritis (Blocker)** | 42 | 0 | Wave 1 (`v3.0.3`), Wave 2 (`v3.0.4`), Wave 3 (`v3.0.5`), Wave 4 (`v3.1.0`) |
| **P1 — Tinggi (High)** | 45 | 0 | Wave 0 (Docs/Audit UI), Wave 1–4 |
| **P2 — Menengah (Medium)** | 28 | 0 | Wave 1–5 (`v3.1.1`) |
| **P3 — Rendah (Low)** | 20 | 0 | Wave 5 (`v3.1.1`) |

---

## P0 — KRITIS (42 Groups)

| ID | Domain | Evidence (`file:line`) | Defect Summary | Target Wave | Status |
| :--- | :--- | :--- | :--- | :-: | :-: |
| `BUG-P0-01` | IAM/Sec | `Identity/SecurityPrimitives.cs:222-236`, `IdentityService.cs:333-357` | Cross-role permission/scope privilege escalation (flattened permissions detached from scopes). | Wave 1 | `OPEN` |
| `BUG-P0-02` | IAM/Sec | `Identity/SecurityPrimitives.cs:232-236`, `IdentityService.cs:123-134` | Null target scope bypass allows scoped user to mint tenant-wide admin or attach `TENANT_ADMIN`. | Wave 1 | `OPEN` |
| `BUG-P0-03` | RLS/PG16 | `JwtTenantAuthMiddleware.cs:46-54`, `HttpContextTenantContextAccessor.cs:11-21`, `NerpPostgresDbContext.cs:17-61` | PostgreSQL FORCE RLS blocks 100% of authenticated requests (`ResolvePrincipalAsync` before principal stored) and pre-auth login/refresh/setup under `nerp_app`. | Wave 1 | `OPEN` |
| `BUG-P0-04` | IAM/Sec | `JwtTenantAuthMiddleware.cs:46-57` | `MustChangePassword = true` never enforced on protected API routes. | Wave 1 | `OPEN` |
| `BUG-P0-05` | IAM/Sec | `IdentityService.cs:212-258` | Refresh token rotation TOCTOU race issues replacement pair before marking old token used. | Wave 1 | `OPEN` |
| `BUG-P0-06` | Security | `FirstRunSetupEndpoints.cs:13-22,43-63` | `FirstRunSetupGate` is in-memory only; restarts re-open anonymous `/api/v1/setup/bootstrap`. | Wave 1 | `OPEN` |
| `BUG-P0-07` | Security | `IntegrationsBiService.cs:85-91,104-124` | Webhook SSRF (loopback/metadata/RFC1918 allowed), plaintext `SigningSecret` leak/storage, no HMAC timestamp replay window. | Wave 1 | `OPEN` |
| `BUG-P0-08` | PG16/DB | `PlatformConfigurations.cs:106`, `PostgresDocumentStore.cs:226-240`, `deploy/nerp-v3-portable-bootstrap.sql` | `platform.outbox_messages` missing from all SQL migrations (`PG 42P01` on every posting). | Wave 1 | `OPEN` |
| `BUG-P0-09` | PG16/DB | `PostgresPersistenceServiceCollectionExtensions.cs:42-46`, `PostgresInventoryRepository.cs:76-100` | `EnableRetryOnFailure` + manual `BeginTransactionAsync` throws `InvalidOperationException`. | Wave 1 | `OPEN` |
| `BUG-P0-10` | PG16/DB | `MasterDataConfigurations.cs:106`, `InventoryConfigurations.cs:78,124`, `PostgresMasterDataRepository.cs:131`, `PostgresInventoryRepository.cs:96,150` | Detached `DbSet.Update()` with pre-incremented `Version` concurrency token always throws `DbUpdateConcurrencyException`. | Wave 1 | `OPEN` |
| `BUG-P0-11` | PG16/DB | `PlatformConfigurations.cs:94-95,111` | `audit_logs.{before,after}_json` & `outbox_messages.payload_json` missing `.HasColumnType("jsonb")` (`PG 42804`). | Wave 1 | `OPEN` |
| `BUG-P0-12` | PG16/DB | `deploy/nerp-v3-portable-bootstrap.sql:145-212` | GL immutability bypassed in `platform.module_documents`, non-unique `natural_key`, non-idempotent `CREATE POLICY`. | Wave 1 | `OPEN` |
| `BUG-P0-13` | Sales/Fin | `SalesPortsAdapter.cs:33` | `CurrentArExposure` hardcoded to `0m` — unpaid AR invoices ignored during Credit Hold check. | Wave 2 | `OPEN` |
| `BUG-P0-14` | Sales/Inv | `SalesService.cs:532` vs `:348-350` | Reservation uses `lotNo: null` while delivery releases `line.LotNo` — lotted deliveries always fail. | Wave 2 | `OPEN` |
| `BUG-P0-15` | Sales/Inv | `SalesService.cs:467,475-477`, `SalesPortsAdapter.cs:60-75` | Sales return restocks inventory at customer selling price instead of COGS. | Wave 2 | `OPEN` |
| `BUG-P0-16` | Proc/Sales | `ProcurementService.cs:144,287,366,473`, `SalesService.cs:198,328,396,457,528` | Duplicate `ProductId` lines break GRN/Delivery/Invoicing/Returns (`FindIndex` hits only line 0). | Wave 2 | `OPEN` |
| `BUG-P0-17` | Atomicity | `InventoryService.cs:163-597`, `ProcurementService.cs:309-513`, `SalesService.cs:144-547` | Non-atomic multi-write & multi-line loops corrupt balances/ledger/reservations without rollback. | Wave 2 | `OPEN` |
| `BUG-P0-18` | Proc/Sales | `ProcurementService.cs:374,477,506-513`, `SalesService.cs:400,461,486-492` | 3-Way Match & Sales Invoicing ignore returned qty; returns emit phantom debit/credit notes on un-invoiced qty. | Wave 2 | `OPEN` |
| `BUG-P0-19` | Idempotency | `InventoryService.cs:117,142,208,278-338`, `ProcurementService.cs:337-515`, `SalesService.cs:373-494` | Missing/in-memory/untrimmed idempotency causes duplicate stock moves, invoices, and credit/debit notes. | Wave 2 | `OPEN` |
| `BUG-P0-20` | Concurrency | `InventoryService.cs:116,352-579`, `ProcurementService.cs`, `SalesService.cs` | Missing transactional DB locks/OCC causes double-receive, over-delivery, double-invoice, credit-limit race. | Wave 2 | `OPEN` |
| `BUG-P0-21` | Inventory | `InventoryService.cs:505-605` | `PostAdjustmentAsync` & `ReverseEntryAsync` bypass negative stock/reserved qty, allow infinite double-reversal, corrupt buckets/FIFO. | Wave 2 | `OPEN` |
| `BUG-P0-22` | Adapters | `InventoryProcurementPortAdapter.cs:31,56`, `SalesPortsAdapter.cs:55,72` | Adapters hardcode `MovingWeightedAverage` and `ItemTrackingRequirement.None`. | Wave 2 | `OPEN` |
| `BUG-P0-23` | Sales | `SalesService.cs:107,188-191` | Negative `taxRateOverride` creates 0/negative totals and bypasses credit limit. | Wave 2 | `OPEN` |
| `BUG-P0-24` | Procurement | `ProcurementService.cs:301-314,483,501-502` | Foreign currency PO multiplies by `ExchangeRate` then tags base IDR amount with foreign `CurrencyCode` (16,000x corruption). | Wave 2 | `OPEN` |
| `BUG-P0-25` | Finance | `FinanceService.cs:139-330` | GL idempotency/period-close race, double-reversal, duplicate AR/AP subledger on retry, non-atomic 4-step settlement. | Wave 2 | `OPEN` |
| `BUG-P0-26` | WMS | `WarehouseService.cs:60-140` | Double-putaway race, FEFO allocates expired/quarantine/inactive bins first, non-atomic multi-bin pick deduction. | Wave 2 | `OPEN` |
| `BUG-P0-27` | Distribution | `DistributionService.cs:73-137` | Negative stop weight bypasses vehicle overload guard; duplicate POD/outbox on completed manifest. | Wave 2 | `OPEN` |
| `BUG-P0-28` | SFA Sync | `SfaSyncService.cs:31,70-177` | Client-controlled `HasVersionConflict` bypasses Non-LWW; future timestamp bypasses grace period; split orders bypass exposure cap; resolved conflict overwrite. | Wave 2 | `OPEN` |
| `BUG-P0-29` | Tax/Promo | `CompliancePromotionsService.cs:129-155,277-430` | PPh 22 sign inverted (`-` vs `+`), DPP Nilai Lain precision/rounding drift, case-sensitive duplicate crash `23505`, `BuyXGetY` double benefit & infinite free-goods budget bypass. | Wave 2 | `OPEN` |
| `BUG-P0-30` | Domain NRE | `FinanceService.cs:145,163,191`, `WarehouseService.cs:64,110,122`, `DistributionService.cs:36,62,73`, `SfaSyncService.cs:74,89`, `CompliancePromotionsService.cs:93,188,290`, `IntegrationsBiService.cs:108-305` | NullReferenceException crashes + inbound dedup/delivery attempt concurrency races. | Wave 2 | `OPEN` |
| `BUG-P0-31` | Desktop DTO | `NerpDesktopApiClient.cs` vs `MasterDataEndpoints`/`InventoryEndpoints`/`SfaSyncEntities` | 7 silent DTO mismatches: `primaryBarcode`/`barcode`/`standardPrice`/`Version=0`, `creditLimit` vs `creditLimitAmount`, PriceList `uomId` & dates, `avgUnitCost` & `sourceDoc*`, SFA `commandType`/`isResolved`, integer enums `"0"`/`"1"`. | Wave 3 | `OPEN` |
| `BUG-P0-32` | Desktop WPF | `CoreErpTabViewModels.cs:440,562,734,911`, `ShellViewModel.cs:205-222` | `LoadLookupsAsync()` never called in production WPF; operational dropdowns permanently empty. | Wave 3 | `OPEN` |
| `BUG-P0-33` | Desktop WPF | `InventoryView`, `ProcurementView`, `SalesO2cView`, `FinanceGlView` | Raw `Guid` inputs/columns required across 4 operational tabs; `ListWarehousesAsync()` missing. | Wave 3 | `OPEN` |
| `BUG-P0-34` | Desktop WPF | `ViewModelBase.cs:71`, `App.xaml.cs`, `NerpDesktopApiClient.cs:188,216,711,728,779` | Unhandled `async void` & HTTP/JSON exceptions crash WPF process fatally. | Wave 3 | `OPEN` |
| `BUG-P0-35` | Desktop WPF | `WmsView`, `DistributionView`, `IndonesiaTaxView`, `SfaConflictsView`, `ExecutiveBiView` | 5 of 10 module tabs are non-functional stubs, missing commands/resolve actions, or synthetic data. | Wave 3 | `OPEN` |
| `BUG-P0-36` | Android SFA | `mobile/nerp-sfa-android/.../SfaRepository.kt:145` | Runtime `IllegalArgumentException` parsing `CustomerRecord.creditLimit` `JsonObject` as primitive. | Wave 4 | `OPEN` |
| `BUG-P0-37` | Android SFA | `mobile/nerp-sfa-android/.../SfaApiDtos.kt:55`, `SfaRepository.kt:314-320` | Integer `SyncEventOutcome.Status` falls into `else -> APPLIED`, silently violating ADR-012 Non-LWW. | Wave 4 | `OPEN` |
| `BUG-P0-38` | Worker | `src/NERP.Worker/Program.cs:8-32`, `NERP.Worker/Dockerfile:13` | No-op stub worker + Dockerfile uses `dotnet/runtime:8.0` lacking `Microsoft.AspNetCore.App` (startup crash). | Wave 4 | `OPEN` |
| `BUG-P0-39` | CI/Tests | `.github/workflows/ci-cd.yml`, `tests/NERP.Foundation.Checks/Program.cs`, `scripts/verify-postgres-and-dr-drill.sh` | `ci-cd.yml` fails every push referencing deleted root `./gradlew`; 0/85 checks run against live PG16; DR script omits migrations 002 & 003. | Wave 1 | `OPEN` |
| `BUG-P0-40` | Deploy | `docker-compose.prod.yml:21,28`, `docker-compose.cloud.yml:27,32` | WAL archive directory owned by `root:root` -> `Permission denied` fills `pg_wal` disk; non-atomic `cp`. | Wave 4 | `OPEN` |
| `BUG-P0-41` | Deploy/Sec | `docker-compose.prod.yml:24-25,49-51`, `scripts/postgres-init/00_create_nerp_app_role.sh:11-12` | Public `0.0.0.0:5432` PostgreSQL binding, connection-string password interpolation, and unquoted SQL heredoc injection. | Wave 4 | `OPEN` |
| `BUG-P0-42` | Deploy/Sec | `deploy/scripts/nerp-up.*`, `deploy/overrides/*`, `scripts/build-windows-installer.ps1:47` | Broken legacy Kotlin deployment overrides with hardcoded default passwords & `docker.sock` mount; CLI `/p $pfxPass` signing leak. | Wave 4 | `OPEN` |

---

## P1 — TINGGI (Summary Tracker — 45 Groups)
- **`BUG-P1-01..06` (Wave 0 — In Progress)**: Outdated Phase 0 `docs/audit/*`, missing In-App Audit Trail Viewer & filter query, missing `/api/v1/system/diagnostics` & DB mode badge in WPF.
- **`BUG-P1-07..18` (Wave 1)**: `AuditRedactor` `TaxId` NPWP leak + `"nik"` over-redaction + invalid JSON fallback; `ChangePasswordAsync` session revocation & password reuse; inactive tenant & unbound device-user; duplicate username; `/ready` real PG ping; `UseForwardedHeaders()` + CORS + security headers + extended rate limits; `POST /finance/settlements` AP permission check; IAM list/logout & query filters.
- **`BUG-P1-19..33` (Wave 2)**: All 18 remaining NRE/`ArgumentException` guards across 12 modules; SoD on all 4 approval/override flows + base-currency FX bypass; MWA negative-stock recovery inflation; multi-currency mixing; `ResolveEffectivePriceAsync(uomId)`; Procurement/Sales state machine fixes & `OpenSalesOrderExposure`; Transfer `ExpiryDate` & costing; Finance active accounts / non-overlapping periods / `KeyNotFoundException`; WMS `ExpiryDate` overwrite / lot scan / duplicate packing slip; Distribution duplicate plate/route & double-booked vehicle; SFA grace `OverflowException` & `LocalSequence`; Tax PPh newest rule / Coretax CSV formula injection & XML schema / exclusive non-stackable promos; BI aging hash & async repo.
- **`BUG-P1-34..40` (Wave 3)**: Missing WPF Admin screens (Org Hierarchy, IAM Users/Devices/Change-Password, Approval Inbox); top-bar `LegalEntity`/`Branch` ID sync & non-admin 403; keyboard bindings (`F5`/`Ctrl+S`/`Enter`/`IsDefault`) & DPAPI session restore; `LocalServerBootstrapper` `127.0.0.1` binding & lifecycle cleanup; Windows Installer PostgreSQL setup UX + `PrepareToInstall`/`[UninstallRun]` stop `NERP.Api.exe`; `JALANKAN-NERP.bat` secure password & no plaintext secret leak; `windows-installer.yml` tag versioning.
- **`BUG-P1-41..45` (Wave 4)**: Relational migration Wave DB-2 for remaining 8 JSONB modules + composite `(tenant_id, id)` FKs + missing indexes + append-only `GRANT SELECT, INSERT`; Android SFA Wave 1 completion (product picker, multi-line cart, JWT refresh, WorkManager cancel on 401, Gradle wrapper + CI); Caddy limits/headers/route restriction; Docker `./src` mount & DR drill script fixes.

---

## P2 — MENENGAH (28 Groups — Wave 5) & P3 — RENDAH (20 Groups — Wave 5)
- **P2 (`BUG-P2-01..28`)**: `Guid.Empty`/duplicate/parent FK checks; complete audit logs + `beforeJson` across all modules; `X-Correlation-Id` regex & derived idempotency key SHA-256; serial/expiry tracking & per-lot reconcile; dummy PBKDF2 timing defense & `DeviceSession` race; RFC 4180 CSV parser; remove unbounded `ConcurrentDictionary` caches & pre-validation sequence burn; quotation price lock; overdraft policy; `PartialRejected` recipient check; `0` IDR Faktur Pajak guard; outbound webhook idempotency; `ClientConfigStore` port `8080` alignment & ViewModel error feedback; `IsDirty` prompt; CI CVE/Docker checks; CWD-safe scripts.
- **P3 (`BUG-P3-01..20`)**: Remove dead methods/branches (`GetTenantByIdAsync`, `ConvertQuantityAsync`, `FiscalPeriodStatus.Locked`, unused endpoints); replace N+1 `BuildPrincipalAsync` & O(N) `ListCustomersAsync`/`ListConflicts`; align SO `Version` & return rounding; deterministic tie-breakers (FIFO/FEFO/Promo); remove double-redaction; replace hardcoded XAML hex colors with `DynamicResource`; fix script migration counters & rewrite `deploy/README.md` for V3; `BUILD-INSTALLER-EXE.bat` version/ISCC check; HSTS `preload` opt-in warning.
