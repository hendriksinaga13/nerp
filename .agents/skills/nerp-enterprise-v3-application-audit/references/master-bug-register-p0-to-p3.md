# NERP Enterprise V3 — Master Bug & Error Register (P0 Kritis → P3 Rendah)

- **Baseline Audit Commit**: `HEAD 30059e8` (merged via PR #22 at `b650847`)
- **Audit Standard**: `.agents/skills/nerp-enterprise-v3-application-audit/SKILL.md`
- **Status Legend**: `OPEN` | `IN_PROGRESS` | `VERIFIED_FIXED`

---

## Summary Counts (Post-Wave 2)

| Severity | Open | Fixed | Target Remediation Waves |
| :--- | :-: | :-: | :--- |
| **P0 — Kritis (Blocker)** | 11 | 31 | Wave 1 (`13 FIXED`), Wave 2 (`18 FIXED`), Wave 3 (`5`), Wave 4 (`6`) |
| **P1 — Tinggi (High)** | 12 | 33 | Wave 0 (`6 FIXED`), Wave 1 (`12 FIXED`), Wave 2 (`15 FIXED`), Wave 3 (`7`), Wave 4 (`5`) |
| **P2 — Menengah (Medium)** | 28 | 0 | Wave 5 (`v3.1.1`) |
| **P3 — Rendah (Low)** | 20 | 0 | Wave 5 (`v3.1.1`) |

---

## P0 — KRITIS (42 Groups — 31 VERIFIED_FIXED across Waves 1–2)

| ID | Domain | Evidence (`file:line`) | Defect Summary | Target Wave | Status |
| :--- | :--- | :--- | :--- | :-: | :-: |
| `BUG-P0-01` | IAM/Sec | `Identity/SecurityPrimitives.cs`, `IdentityService.cs` | Cross-role permission/scope privilege escalation fixed via per-assignment `ScopedRoleGrant` (`SEC-007`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-02` | IAM/Sec | `Identity/SecurityPrimitives.cs`, `IdentityService.cs`, `PlatformIdentityEndpoints.cs` | Null target scope bypass & `TENANT_ADMIN` hijack fixed via `requireWildcardForNullTarget` + creator permission subset (`SEC-007`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-03` | RLS/PG16 | `HttpContextTenantContextAccessor.cs`, `JwtTenantAuthMiddleware.cs`, `PlatformIdentityEndpoints.cs`, `FirstRunSetupEndpoints.cs` | PostgreSQL FORCE RLS pre-auth & `ResolvePrincipalAsync` fixed via `BeginTenantScope` + tenant-prefixed refresh token (`PG-001`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-04` | IAM/Sec | `JwtTenantAuthMiddleware.cs` | `MustChangePassword = true` enforced (`403 IAM_PASSWORD_CHANGE_REQUIRED`, `SEC-007`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-05` | IAM/Sec | `IdentityService.cs`, `PostgresDocumentStore.cs`, `PostgresIdentityRepository.cs` | Atomic `TryMarkRefreshTokenUsedAsync` (`FOR UPDATE`) before issuing replacement token (`SEC-007`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-06` | Security | `FirstRunSetupEndpoints.cs`, `PlatformService.cs` | `FirstRunSetupGate` backed persistently by `CountTenantsAsync` across restarts (`PG-001`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-07` | Security | `IntegrationsBiService.cs`, `Phase10ComplianceIntegrationsBiEndpoints.cs` | Webhook HTTPS-only + SSRF private/loopback/metadata IP blocking, redacted API response, ±300s HMAC replay window (`SEC-008`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-08` | PG16/DB | `004_platform_outbox_and_hardening.sql`, `deploy/nerp-v3-portable-bootstrap.sql` | Added `platform.outbox_messages` with `FORCE ROW LEVEL SECURITY` (`PG-001`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-09` | PG16/DB | `PostgresInventoryRepository.cs`, `PostgresDocumentStore.cs` | Wrapped transactions inside `CreateExecutionStrategy().ExecuteAsync` (`PG-001`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-10` | PG16/DB | `PostgresMasterDataRepository.cs`, `PostgresInventoryRepository.cs` | Detached pre-incremented `Version` concurrency updates set `OriginalValue = existingVersion` (`PG-001`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-11` | PG16/DB | `PlatformConfigurations.cs` | Added `.HasColumnType("jsonb")` on `audit_logs.{before,after}_json` & `outbox_messages.payload_json` (`PG-001`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-12` | PG16/DB | `004_platform_outbox_and_hardening.sql`, all 12 `001_*.sql`, `deploy/nerp-v3-portable-bootstrap.sql` | Added GL `module_documents` append-only trigger, unique `natural_key` index, and idempotent `DROP POLICY IF EXISTS` (`verify-postgres-and-dr-drill.sh`). | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-13` | Sales/Fin | `SalesPortsAdapter.cs`, `FinanceService.cs`, `PostgresFinanceRepository.cs` | Wired live `FinanceService.GetCustomerOpenArExposureAsync` into Sales Credit Hold check (`DOM-005`, `PG-001`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-14` | Sales/Inv | `SalesEntities.cs`, `SalesService.cs` | Added `SalesLine.LotNo` so SO reservations and deliveries release matching lot cleanly (`DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-15` | Sales/Inv | `SalesPortsAdapter.cs`, `InventoryService.cs` | Sales return restocks at real inventory COGS (`GetCurrentUnitCostAsync`) instead of selling price (`DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-16` | Proc/Sales | `ProcurementService.cs`, `SalesService.cs` | Duplicate `ProductId` lines rejected on PO/GRN/Invoice/SQ/SO while preserving split-condition sales returns (`DOM-004`, `DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-17` | Atomicity | `InventoryService.cs`, `ProcurementService.cs`, `SalesService.cs`, adapters | Multi-line compensating rollback (`ReverseStockEntryAsync` & reservation restoration) prevents partial stock corruption (`DOM-004`, `DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-18` | Proc/Sales | `ProcurementService.cs`, `SalesService.cs` | 3-Way Match & Sales Invoicing cap at `Received/Delivered - Returned`; debit/credit notes emitted strictly on invoiced portion (`DOM-004`, `DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-19` | Idempotency | `InventoryService.cs`, `ProcurementService.cs`, `SalesService.cs`, Postgres repos | Trimmed idempotency keys before lookup and added repository idempotency on PurchaseReturn, SupplierInvoice, SalesInvoice, SalesReturn, ReleaseReservation (`DOM-004`, `DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-20` | Concurrency | `InventoryService.cs`, `ProcurementService.cs`, `SalesService.cs` | Deterministic dual-warehouse transfer locks & per-PO/SO/Customer `SemaphoreSlim` locks eliminate double-receive, over-delivery, and credit-limit races (`DOM-004`, `DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-21` | Inventory | `InventoryService.cs`, `InventoryEndpoints.cs` | `PostAdjustmentAsync` & `ReverseEntryAsync` reject negative cost/Reserved bucket/negative stock, block double-reversal & reverse-of-reversal (`409`), sync FIFO (`DOM-004`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-22` | Adapters | `InventoryProcurementPortAdapter.cs`, `SalesPortsAdapter.cs`, `MasterDataService.cs` | Adapters inject `MasterDataService` and resolve real `ProductRecord.TrackingMode` (`DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-23` | Sales | `SalesService.cs` | Negative or >100% `taxRateOverride` rejected (`400 SALES_INVALID_TAX_RATE`, `DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-24` | Procurement | `ProcurementService.cs` | Foreign currency GRN & Purchase Return post base amount in `policy.CurrencyCode` (base currency) instead of foreign currency (`DOM-004`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-25` | Finance | `FinanceService.cs`, `InMemoryFinanceRepository.cs`, `PostgresFinanceRepository.cs` | Per-LE/per-doc locks serialize journal/period/settlement ops; double-reversal blocked (`409`); AR/AP subledger idempotent by `JournalEntryId`; settlement rollback (`DOM-005`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-26` | WMS | `WarehouseService.cs`, `PostgresWarehouseRepository.cs` | Per-task/warehouse locks prevent double-putaway/pick; FEFO skips expired & Quarantine/Receiving/Packing/inactive bins; 2-phase atomic multi-bin pick (`DOM-006`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-27` | Distribution | `DistributionService.cs`, `PostgresDistributionRepository.cs` | Negative stop weight/volume rejected (`400`), duplicate stops/PODs & POD on completed manifest blocked (`409`) (`DOM-006`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-28` | SFA Sync | `SfaSyncService.cs`, `PostgresSfaSyncRepository.cs`, `SfaSyncEndpoints.cs` | Server-side Non-LWW `aggregateId`/`expectedVersion` check, future clock-skew rejection, cumulative offline exposure cap, resolved ticket lock (`409`) (`DOM-006`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-29` | Tax/Promo | `CompliancePromotionsService.cs`, `PostgresCompliancePromotionsRepository.cs` | PPh 22 collection `+` vs PPh 23 `-`, exact multiply-before-divide DPP Nilai Lain, case-insensitive PG lookups, `BuyXGetY` free-unit & zero-price budget guard (`DOM-007`, `PG-001`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-30` | Domain NRE | All 12 domain services & `IntegrationsBiService.cs` | Comprehensive null/empty/negative input guards and `SemaphoreSlim` concurrency locks across all 12 modules (`DOM-004..007`). | Wave 2 | `VERIFIED_FIXED` |
| `BUG-P0-31` | Desktop DTO | `NerpDesktopApiClient.cs` vs `MasterDataEndpoints`/`InventoryEndpoints`/`SfaSyncEntities` | 7 silent DTO mismatches: `primaryBarcode`/`barcode`/`standardPrice`/`Version=0`, `creditLimit` vs `creditLimitAmount`, PriceList `uomId` & dates, `avgUnitCost` & `sourceDoc*`, SFA `commandType`/`isResolved`, integer enums `"0"`/`"1"`. | Wave 3 | `OPEN` |
| `BUG-P0-32` | Desktop WPF | `CoreErpTabViewModels.cs:440,562,734,911`, `ShellViewModel.cs:205-222` | `LoadLookupsAsync()` never called in production WPF; operational dropdowns permanently empty. | Wave 3 | `OPEN` |
| `BUG-P0-33` | Desktop WPF | `InventoryView`, `ProcurementView`, `SalesO2cView`, `FinanceGlView` | Raw `Guid` inputs/columns required across 4 operational tabs; `ListWarehousesAsync()` missing. | Wave 3 | `OPEN` |
| `BUG-P0-34` | Desktop WPF | `ViewModelBase.cs:71`, `App.xaml.cs`, `NerpDesktopApiClient.cs:188,216,711,728,779` | Unhandled `async void` & HTTP/JSON exceptions crash WPF process fatally. | Wave 3 | `OPEN` |
| `BUG-P0-35` | Desktop WPF | `WmsView`, `DistributionView`, `IndonesiaTaxView`, `SfaConflictsView`, `ExecutiveBiView` | 5 of 10 module tabs are non-functional stubs, missing commands/resolve actions, or synthetic data. | Wave 3 | `OPEN` |
| `BUG-P0-36` | Android SFA | `mobile/nerp-sfa-android/.../SfaRepository.kt:145` | Runtime `IllegalArgumentException` parsing `CustomerRecord.creditLimit` `JsonObject` as primitive. | Wave 4 | `OPEN` |
| `BUG-P0-37` | Android SFA | `mobile/nerp-sfa-android/.../SfaApiDtos.kt:55`, `SfaRepository.kt:314-320` | Integer `SyncEventOutcome.Status` falls into `else -> APPLIED`, silently violating ADR-012 Non-LWW. | Wave 4 | `OPEN` |
| `BUG-P0-38` | Worker | `src/NERP.Worker/Program.cs:8-32`, `NERP.Worker/Dockerfile:13` | No-op stub worker + Dockerfile uses `dotnet/runtime:8.0` lacking `Microsoft.AspNetCore.App` (startup crash). | Wave 4 | `OPEN` |
| `BUG-P0-39` | CI/Tests | `.github/workflows/ci-cd.yml`, `.github/workflows/dotnet-v3-ci.yml`, `scripts/verify-postgres-and-dr-drill.sh` | Scoped `ci-cd.yml` to `legacy-kotlin/**`, added live `postgres:16-alpine` `verify-live-postgres16` CI job (`PG-001`), and updated DR drill to all 15 migrations. | Wave 1 | `VERIFIED_FIXED` |
| `BUG-P0-40` | Deploy | `docker-compose.prod.yml:21,28`, `docker-compose.cloud.yml:27,32` | WAL archive directory owned by `root:root` -> `Permission denied` fills `pg_wal` disk; non-atomic `cp`. | Wave 4 | `OPEN` |
| `BUG-P0-41` | Deploy/Sec | `docker-compose.prod.yml:24-25,49-51`, `scripts/postgres-init/00_create_nerp_app_role.sh:11-12` | Public `0.0.0.0:5432` PostgreSQL binding, connection-string password interpolation, and unquoted SQL heredoc injection. | Wave 4 | `OPEN` |
| `BUG-P0-42` | Deploy/Sec | `deploy/scripts/nerp-up.*`, `deploy/overrides/*`, `scripts/build-windows-installer.ps1:47` | Broken legacy Kotlin deployment overrides with hardcoded default passwords & `docker.sock` mount; CLI `/p $pfxPass` signing leak. | Wave 4 | `OPEN` |

---

## P1 — TINGGI (Summary Tracker — 45 Groups — 33 VERIFIED_FIXED across Waves 0–2)
- **`BUG-P1-01..06` (Wave 0 — `VERIFIED_FIXED`)**: Refreshed `docs/audit/*`, filtered Audit Trail Viewer, `/api/v1/system/diagnostics` & DB mode badge in WPF (`PR #23`).
- **`BUG-P1-07..18` (Wave 1 — `VERIFIED_FIXED`)**: `AuditRedactor` `TaxId`/NPWP + `"nik"` boundary + JSON fallback; `ChangePasswordAsync` session revocation & reuse guard; inactive tenant & `device.UserId` binding; duplicate username `409`; `/ready` real PG `CanConnectAsync`; `UseForwardedHeaders()` + CORS + security headers + expanded rate limits; `POST /finance/settlements` AP vs AR authorization (`SEC-007`, `SEC-008`, `PG-001`).
- **`BUG-P1-19..33` (Wave 2 — `VERIFIED_FIXED`)**: All null/empty/`ArgumentException`/ISO-3 currency guards across 12 modules; mandatory SoD on `ApproveInvoiceVarianceAsync`, `ApproveDiscountAsync`, `ReleaseCreditHoldAsync` + base-currency FX bypass guard; MWA negative-stock recovery fix; multi-currency balance/settlement mismatch guard (`409`); `ResolveEffectivePriceAsync(uomId)`; Procurement/Sales state machine hardening & remaining uninvoiced `OpenSalesOrderExposure`; Transfer `ExpiryDate` & `CostingMethod` preservation; Finance active accounts / non-overlapping periods / safe `TryGetValue` reports; WMS `ExpiryDate` conflict guard / `BIN|LOT` scan / duplicate packing slip block; Distribution duplicate plate/route & active vehicle busy lock; SFA bounded grace hours & `LocalSequence` validation; Indonesia Tax newest PPh rule / Coretax CSV formula injection guard & `<PPhCode>` XML + `Issued`-only export / promo validation & tie-breakers; BI granular aging bucket `ContentSha256` & true async `PostgresIntegrationsBiRepository` + `PostgresCompliancePromotionsRepository` (`PROC-003`, `SALES-001`, `DOM-004..007`, `PG-001`).
- **`BUG-P1-34..40` (Wave 3)**: Missing WPF Admin screens (Org Hierarchy, IAM Users/Devices/Change-Password, Approval Inbox); top-bar `LegalEntity`/`Branch` ID sync & non-admin 403; keyboard bindings (`F5`/`Ctrl+S`/`Enter`/`IsDefault`) & DPAPI session restore; `LocalServerBootstrapper` `127.0.0.1` binding & lifecycle cleanup; Windows Installer PostgreSQL setup UX + `PrepareToInstall`/`[UninstallRun]` stop `NERP.Api.exe`; `JALANKAN-NERP.bat` secure password & no plaintext secret leak; `windows-installer.yml` tag versioning.
- **`BUG-P1-41..45` (Wave 4)**: Relational migration Wave DB-2 for remaining 8 JSONB modules + composite `(tenant_id, id)` FKs + missing indexes + append-only `GRANT SELECT, INSERT`; Android SFA Wave 1 completion (product picker, multi-line cart, JWT refresh, WorkManager cancel on 401, Gradle wrapper + CI); Caddy limits/headers/route restriction; Docker `./src` mount & DR drill script fixes.

---

## P2 — MENENGAH (28 Groups — Wave 5) & P3 — RENDAH (20 Groups — Wave 5)
- **P2 (`BUG-P2-01..28`)**: `Guid.Empty`/duplicate/parent FK checks; complete audit logs + `beforeJson` across all modules; `X-Correlation-Id` regex & derived idempotency key SHA-256; serial/expiry tracking & per-lot reconcile; dummy PBKDF2 timing defense & `DeviceSession` race; RFC 4180 CSV parser; remove unbounded `ConcurrentDictionary` caches & pre-validation sequence burn; quotation price lock; overdraft policy; `PartialRejected` recipient check; `0` IDR Faktur Pajak guard; outbound webhook idempotency; `ClientConfigStore` port `8080` alignment & ViewModel error feedback; `IsDirty` prompt; CI CVE/Docker checks; CWD-safe scripts.
- **P3 (`BUG-P3-01..20`)**: Remove dead methods/branches (`GetTenantByIdAsync`, `ConvertQuantityAsync`, `FiscalPeriodStatus.Locked`, unused endpoints); replace N+1 `BuildPrincipalAsync` & O(N) `ListCustomersAsync`/`ListConflicts`; align SO `Version` & return rounding; deterministic tie-breakers (FIFO/FEFO/Promo); remove double-redaction; replace hardcoded XAML hex colors with `DynamicResource`; fix script migration counters & rewrite `deploy/README.md` for V3; `BUILD-INSTALLER-EXE.bat` version/ISCC check; HSTS `preload` opt-in warning.
