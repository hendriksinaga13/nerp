# CHANGELOG — NERP Enterprise

## [1.0.1] - 2026-12-09 (Developer License CLI, Quota Enforcement & Desktop Activation UI)
### Added
- **`nerp-license` Developer CLI ([LicenseCli.kt](nerp-license/src/main/kotlin/id/nerp/license/LicenseCli.kt))**: Tool terminal siap pakai (`./gradlew :nerp-license:run --args="keygen | issue | verify | fingerprint"`) untuk menerbitkan pasangan kunci Ed25519 vendor & menandatangani token lisensi klien.
- **`nerp-server` License Quota Enforcement**: Endpoint `GET /api/v1/license/active` ([`ActiveLicenseSummaryDto`](nerp-shared/src/main/kotlin/id/nerp/shared/dto/HrmHardeningDtos.kt)) dan penegakan otomatis batas `maxBranches` & `maxUsers` pada [`AdminService`](nerp-server/src/main/kotlin/id/nerp/server/application/AdminService.kt) (menolak `403 LICENSE_INVALID` saat kuota tercapai atau lisensi kedaluwarsa/dicabut).
- **`nerp-desktop` Panel Aktivasi Lisensi**: Kartu **Lisensi Enterprise & Aktivasi (Ed25519)** di **Administrasi Sistem → Konfigurasi & Sesi** ([HrmHardeningScreens.kt](nerp-desktop/src/jvmMain/kotlin/id/nerp/desktop/presentation/HrmHardeningScreens.kt)) lengkap dengan status kuota cabang/pengguna, Hardware Fingerprint OSHI SHA-256 yang dapat disalin, dan form aktivasi token.
- **Dokumentasi & Pengujian**: Panduan CLI penerbitan lisensi pada [DEPLOYMENT_GUIDE.md](documentation/DEPLOYMENT_GUIDE.md), unit test CLI di `LicenseCryptoTest`, serta integration test penegakan kuota di `Phase8ReleaseReadinessTest`.

## [1.0.0] - 2026-12-09 (Phase 8 — Production Release GA)
### Released
- **Rilis Produksi GA `v1.0.0`** mencakup seluruh **12 modul NERP Enterprise (`M01`–`M12`)**, **7 migrasi Flyway (`V001`–`V007`)**, dan **16 skenario pengujian wajib** terverifikasi 100% pada PostgreSQL 16 nyata.
- **Containerization & Distribution**:
  - Multi-stage production [nerp-server/Dockerfile](nerp-server/Dockerfile) (JDK 21 builder -> JRE 21 non-root runtime dengan `HEALTHCHECK`).
  - Template environment produksi [.env.example](.env.example) dan upgrade [docker-compose.yml](docker-compose.yml) dengan profil `--profile app` serta volume backup persisten.
  - Upgrade pipeline [.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml) dengan distribusi `nerp-server` + SHA-256 checksum, matrix desktop installer (`MSI`/`DEB`/`DMG`), dan publikasi otomatis **GitHub Releases** pada tag `v*`.
  - Verifikasi penuh distribusi server (`:nerp-server:installDist`, `:nerp-server:distTar`) dan native desktop `jpackage` (`:nerp-desktop:createDistributable`) versi `1.0.0`.
- **Release Acceptance E2E**: `Phase8ReleaseReadinessTest` memverifikasi keselarasan versi `1.0.0` (Server, Desktop, Compatibility Gate) dan *Golden Path* lintas seluruh 12 modul (`P2P -> FEFO -> O2C -> AR/AP -> HRM Payroll -> GL/BS/P&L -> Dashboard/KPI/BI Excel & PDF -> Encrypted Backup & Verify`) pada PostgreSQL 16 nyata.
- **Dokumentasi Produksi Final**: Finalisasi [README.md](README.md), [USER_MANUAL.md](documentation/USER_MANUAL.md), dan [DEPLOYMENT_GUIDE.md](documentation/DEPLOYMENT_GUIDE.md).

## [0.7.0] - 2026-12-09 (Phase 7 — Enterprise Hardening & HRM: Modules 10 & 12)
### Added
- **Migrasi Flyway `V007__hrm_and_hardening.sql`**: CoA `2-1600` (`Hutang Pajak PPh 21 Karyawan`), pemetaan auto-journal payroll (`PAYROLL_EXPENSE`, `PAYROLL_TAX_PAYABLE`), 8 tabel HRM (`positions`, `employees`, `employment_histories`, `attendances`, `leave_requests`, `performance_reviews`, `payroll_runs`, `payroll_items`), `backup_records`, `offline_sync_events`, serta konfigurasi retensi & sinkronisasi offline.
- **`nerp-shared`**: [`PayrollCalculator`](nerp-shared/src/main/kotlin/id/nerp/shared/domain/PayrollCalculator.kt) (`BigDecimal` skala 4 untuk gaji pokok, tunjangan, lembur 173 jam, potongan absen 22 hari, PPh 21, & THP), `JournalSourceType.HRM_PAYROLL`, 4 kode error hardening, dan [HrmHardeningDtos.kt](nerp-shared/src/main/kotlin/id/nerp/shared/dto/HrmHardeningDtos.kt).
- **`nerp-server`**:
  - [`HrmService`](nerp-server/src/main/kotlin/id/nerp/server/application/HrmService.kt) & [`AccountingService.postPayrollJournal`](nerp-server/src/main/kotlin/id/nerp/server/application/AccountingService.kt): manajemen karyawan (Optimistic Locking + riwayat pekerjaan append-only), struktur organisasi, kehadiran, cuti (validasi kuota), penilaian kinerja, serta payroll terintegrasi auto-journal ACID ke `6-1000`, `2-1600`, dan `1-1200` (mematuhi kunci periode `CLOSED`).
  - [`BackupRestoreService`](nerp-server/src/main/kotlin/id/nerp/server/application/BackupRestoreService.kt): snapshot transaksi `REPEATABLE READ` terkompresi GZIP & terenkripsi **AES-256-GCM**, verifikasi checksum **SHA-256** + deteksi modifikasi file (`422 BACKUP_INTEGRITY_FAILED`), dry-run, **Verified Full ACID Restore**, dan kebijakan retensi.
  - [`OfflineSyncService`](nerp-server/src/main/kotlin/id/nerp/server/application/OfflineSyncService.kt): mesin sinkronisasi offline sesuai **ADR-003** (`POST /api/v1/sync/push` idempotent, penolakan `REJECTED_FORBIDDEN` untuk posting finansial/stok, deteksi konflik harga/stok/kredit `CONFLICT_REVIEW` tanpa *silent overwrite*, dan resolusi eksplisit).
  - [`HardeningAdminService`](nerp-server/src/main/kotlin/id/nerp/server/application/HardeningAdminService.kt) & [HrmHardeningRoutes.kt](nerp-server/src/main/kotlin/id/nerp/server/presentation/HrmHardeningRoutes.kt): konfigurasi sistem beraudit, monitoring & pencabutan sesi aktif, riwayat login, Pusat Notifikasi, serta aktivasi & pencabutan lisensi Ed25519.
- **`nerp-desktop`**: Aktivasi modul **SDM & Payroll (M10)** dan tab admin **Backup & Sinkronisasi** serta **Konfigurasi & Sesi** di [HrmHardeningScreens.kt](nerp-desktop/src/jvmMain/kotlin/id/nerp/desktop/presentation/HrmHardeningScreens.kt) + perluasan API antrean outbox SQLDelight pada [LocalCacheStore.kt](nerp-desktop/src/jvmMain/kotlin/id/nerp/desktop/infrastructure/LocalCacheStore.kt).
- **`nerp-testing`**: `Phase7HrmHardeningIntegrationTest` memverifikasi HRM + Auto-Journal Payroll, Offline Sync & Conflict Resolution (Skenario Wajib #15), Encrypted Backup AES-256-GCM + Tamper Detection + Full ACID Restore (Skenario Wajib #16), Security Hardening (RBAC/SQLi/Session Revoke/License), dan uji beban paralel 40 coroutine pada PostgreSQL 16 nyata.

## [0.6.0] - 2026-12-09 (Phase 6 — Management, KPI & Reporting: Modules 01, 09, 11)
### Added
- **Migrasi Flyway `V006__kpi_reporting_and_alerts.sql`**: `sales_targets`, `sales_visit_logs`, `scheduled_reports`, `report_execution_logs`, serta parameter threshold intelligent alerts pada `system_configs`.
- **`nerp-shared`**: [`KpiCalculator`](nerp-shared/src/main/kotlin/id/nerp/shared/domain/KpiCalculator.kt) (Achievement %, Growth %, Strike Rate %, AOV, Gross Margin %, klasifikasi **Pareto 80/20 ABC**) dan kontrak lengkap [AnalyticsDtos.kt](nerp-shared/src/main/kotlin/id/nerp/shared/dto/AnalyticsDtos.kt).
- **`nerp-server`**:
  - [`DashboardKpiService`](nerp-server/src/main/kotlin/id/nerp/server/application/DashboardKpiService.kt): **Executive Dashboard (M01)** berbasis agregasi SQL transaksi aktual (filter Periode/Cabang/Gudang/Divisi/Salesman + tren `DAILY`/`WEEKLY`/`MONTHLY`/`YEARLY`), **Sales KPI & Pareto (M09)** (Target, EC, OA, Strike Rate, AOV, Margin, Growth, Ranking Salesman & Cabang), dan **Intelligent Alerts** (`LOW_STOCK`, `NEAR_EXPIRY`, `OVERDUE_AR`, `CREDIT_RISK`, `PENDING_APPROVAL`).
  - [`ReportExportEngine`](nerp-server/src/main/kotlin/id/nerp/server/infrastructure/export/ReportExportEngine.kt): generator biner native **Excel (`.xlsx` Apache POI 5.3.0)** & **PDF (`.pdf` Apache PDFBox 3.0.3)** bergaya korporat NERP.
  - [`ReportingBiService`](nerp-server/src/main/kotlin/id/nerp/server/application/ReportingBiService.kt): seluruh **12 Laporan BI (M11)** dengan filter/sorting dinamis, rekonsiliasi 100% ke data sumber, serta **Scheduled Reports** berbasis **Quartz Scheduler**.
  - Endpoint REST v1 di [AnalyticsRoutes.kt](nerp-server/src/main/kotlin/id/nerp/server/presentation/AnalyticsRoutes.kt).
- **`nerp-desktop`**: Komponen grafik Canvas adaptif Light/Dark di [NerpCharts.kt](nerp-desktop/src/jvmMain/kotlin/id/nerp/ui/components/NerpCharts.kt) (`NerpTrendBarChart`, `NerpHorizontalBarChart`, `NerpTargetProgressBar`) serta aktivasi penuh **Dashboard Eksekutif**, **KPI & Target**, dan **Laporan & BI** (ekspor langsung `.xlsx`/`.pdf` ke `~/NERP-Exports/`) pada [AnalyticsScreens.kt](nerp-desktop/src/jvmMain/kotlin/id/nerp/desktop/presentation/AnalyticsScreens.kt).
- **`nerp-testing`**: `Phase6AnalyticsReportingIntegrationTest` pada PostgreSQL 16 nyata via Testcontainers memverifikasi KPI multi-cabang 2-bulan, Pareto ABC, 12 laporan BI terekonsiliasi, parsing biner `.xlsx` (Apache POI) & `.pdf` (Apache PDFBox), dan Quartz Scheduled Reports.

## [0.5.0] - 2026-12-09 (Phase 5 — Finance & Accounting: Module 08)
### Added
- **Migrasi Flyway `V005__finance_and_accounting.sql`**: `accounting_periods` (`OPEN`/`CLOSED`), `account_mappings` (19 akun default auto-journal + 3 akun CoA tambahan `1-1600`, `2-1500`, `6-9000`), `journal_entries` & `journal_lines` dengan constraint keseimbangan `total_debit = total_credit` dan trigger PostgreSQL *immutability* (`trg_journal_entries_immutable`, `trg_journal_lines_immutable`), `cash_bank_accounts`, `cash_bank_transactions`, `bank_reconciliations`, `bank_reconciliation_items`, serta `tax_invoices`.
- **`nerp-shared`**: [`DoubleEntryValidator`](nerp-shared/src/main/kotlin/id/nerp/shared/domain/DoubleEntryValidator.kt), kode error finansial (`JOURNAL_UNBALANCED`, `ACCOUNTING_PERIOD_CLOSED`, `JOURNAL_ALREADY_REVERSED`, `RECONCILIATION_UNBALANCED`), dan kontrak lengkap [FinanceDtos.kt](nerp-shared/src/main/kotlin/id/nerp/shared/dto/FinanceDtos.kt).
- **`nerp-server`**:
  - [`AccountingService`](nerp-server/src/main/kotlin/id/nerp/server/application/AccountingService.kt): mesin double-entry bookkeeping, manajemen periode & **Period Closing** (jurnal penutup otomatis ke Laba Ditahan `3-2000` + kunci ketat `409 ACCOUNTING_PERIOD_CLOSED`), jurnal pembalik (*reversing journal*), konfigurasi `account_mappings`, dan **Auto-Journal Engine** terintegrasi langsung ke dalam transaksi ACID operasional Phase 4 (`GoodsReceipt`, `PurchaseInvoice` + PPN Masukan, `PurchaseReturn`, `DeliveryOrder` COGS, `SalesInvoice` + PPN Keluaran, `SalesReturn`, `StockAdjustment`, `CustomerPayment`, `Giro Cleared/Bounced`, `SupplierPayment`).
  - [`FinanceTreasuryReportService`](nerp-server/src/main/kotlin/id/nerp/server/application/FinanceTreasuryReportService.kt): manajemen akun Kas/Bank tersinkron GL, Cash In/Out/Bank Transfer (`Idempotency-Key`), **Bank Reconciliation**, manajemen Pajak PPN, serta 5 Laporan Keuangan real-time (**General Ledger**, **Trial Balance**, **Balance Sheet**, **Profit & Loss**, **Cash Flow Statement**).
  - Seluruh endpoint `/api/v1/finance/*` pada [FinanceRoutes.kt](nerp-server/src/main/kotlin/id/nerp/server/presentation/FinanceRoutes.kt).
- **`nerp-desktop`**: Modul **Keuangan & Akuntansi** aktif penuh di `FinanceScreens.kt` (5 sub-tab: Jurnal & Reversal + modal Jurnal Manual, Kas & Bank, Laporan Keuangan lengkap, Pajak PPN, dan Periode & Closing).
- **`nerp-testing`**: `Phase5FinanceIntegrationTest` pada PostgreSQL 16 nyata via Testcontainers memverifikasi auto-journal end-to-end, rekonsiliasi 100% sub-ledger vs GL, immutability trigger PostgreSQL, rekonsiliasi bank, akurasi seluruh laporan keuangan, serta Period Closing & penguncian periode tertutup.

## [0.4.0] - 2026-12-09 (Phase 4 — Operational Modules: M03–M07)
### Added
- **Migrasi Flyway `V003__inventory_and_purchasing.sql` & `V004__sales_ar_ap.sql`**: `stock_batches` (`available_qty` generated + constraint anti-negatif), `stock_reservations`, trigger immutability `trg_inventory_ledger_immutable`, P2P (`purchase_requisitions`, `purchase_orders`, `goods_receipts`, `purchase_invoices`, `purchase_returns`), O2C (`sales_orders`, `delivery_orders`, `sales_invoices`, `sales_returns`), AR (`ar_ledgers`, `customer_payments`, `ar_payment_allocations`, `giro_instruments`), dan AP (`ap_ledgers`, `supplier_payments`, `ap_payment_allocations`).
- **`nerp-shared`**: `PricingCalculator` (diskon bertingkat `disc1% -> disc2% -> flat` + PPN + bonus produk) dan kontrak lengkap [OperationalDtos.kt](nerp-shared/src/main/kotlin/id/nerp/shared/dto/OperationalDtos.kt).
- **`nerp-server`**: `IdempotencyService`, `InventoryService` (`SELECT ... FOR UPDATE` FEFO/FIFO, reservasi, transfer antar gudang, stock opname/adjustment, stock card & valuation), `PurchasingService` (PR/PO approval threshold, partial GR, **Three-Way Matching**, AP otomatis, retur beli), `SalesService` (SO/Taking Order/Canvas, credit limit auto-approval, FEFO reservation & COGS, Surat Jalan, SI + AR otomatis, retur jual), `ReceivablePayableService` (multi-invoice allocation, partial/overpayment, Giro clear/bounce reversal, AR/AP Aging, Idempotency-Key), dan `OperationalRoutes.kt`.
- **`nerp-desktop`**: Ke-5 modul operasional aktif penuh pada `OperationsScreens.kt` (Persediaan, Pembelian, Penjualan, Piutang AR, Hutang AP) terhubung ke REST API v1.
- **`nerp-testing`**: `Phase4OperationalIntegrationTest` pada PostgreSQL 16 nyata via Testcontainers termasuk stress test konkurensi 20 coroutine paralel.

## [0.3.0] - 2026-12-09 (Phase 3 — Core Master Data)
### Added
- **Migrasi Flyway `V002__master_data_core.sql`**: 18 tabel Master Data ter-normalisasi + relasi `departments.division_id` + seed standar Indonesia (8 UoM, 4 Kelompok Pelanggan, 26 akun Chart of Accounts, 4 Metode Pembayaran).
- **`nerp-shared`**: [`UomConverter`](nerp-shared/src/main/kotlin/id/nerp/shared/domain/UomConverter.kt) menegakkan minimal 3 satuan konversi konsisten berbasis `BigDecimal`, dan [MasterDtos.kt](nerp-shared/src/main/kotlin/id/nerp/shared/dto/MasterDtos.kt).
- **`nerp-server`**: `MasterCatalogService` (Produk 3-satuan, Optimistic Locking `409 CONCURRENCY_VERSION_MISMATCH`, **Mesin Resolusi Harga Bertingkat Multi-Dimensi** berdasarkan Cabang/Group/Periode/Satuan/MinQty), `MasterPartnerOrgService` (isolasi multi-cabang pada Pelanggan/Gudang/Salesman/Rute, validasi hierarki CoA header vs postable), dan seluruh endpoint `/api/v1/master/*` dengan audit log `before/after` JSONB.
- **`nerp-desktop`**: Modul **Master Data** aktif penuh (`MasterDataScreens.kt`) dengan 7 sub-tab interaktif & dialog input nyata, 4 ikon vector baru (total 42 ikon), dan perluasan **SQLDelight** cache offline (`cached_product`, `cached_customer`, `cached_warehouse`, `cached_coa`).
- **`nerp-testing`**: `Phase3MasterDataIntegrationTest` pada PostgreSQL 16 nyata via Testcontainers.

## [0.2.0] - 2026-12-09 (Phase 1 & Phase 2 Foundation)
### Added
- **Phase 1 — System Blueprint & ADR**:
  - Dokumentasi lengkap 10 file utama di `documentation/` dan 5 Architecture Decision Records (`ADR-001` s.d. `ADR-005`).
- **Phase 2 — Monorepo Foundation**:
  - Struktur Gradle 6-modul (`nerp-shared`, `nerp-server`, `nerp-desktop`, `nerp-license`, `nerp-testing`, `documentation`).
  - `nerp-shared`: `Money` (`BigDecimal`), `ApiResponse`, `ErrorCode`, `Permission`, `DocumentStatus`, `DocumentStateMachine`, DTO kontrak Auth/Admin/System.
  - `nerp-server`: Ktor Server 3, PostgreSQL 16 + Flyway `V001__core_org_and_security.sql` + HikariCP + jOOQ, Argon2id, JWT + Refresh Token Rotation & Reuse Detection, Login Rate Limiting & Account Lockout, RBAC granular + Branch Access isolation, Audit Log `before/after` JSONB, Atomic Document Numbering, Idempotency store, Health & Compatibility API.
  - `nerp-license`: Verifikasi & penandatanganan lisensi asimetris **Ed25519** + OSHI hardware fingerprinting.
  - `nerp-desktop`: Integrasi & refactoring `nerp-design.zip` (`NerpTheme` dengan `LocalNerpColors` Light/Dark penuh, `NerpButtons`, `NerpLoading` dengan keyboard-event blocking, `NerpIcons` 38 ikon Vector Drawable Compose Resources tanpa warning deprecated), aset logo transparan turunan PNG NERP, Decompose navigation, App Shell (Collapsible Sidebar, TopBar, Branch Switcher, Keyboard Shortcut Host), Ktor Client auto-refresh, dan SQLDelight local cache.
  - `nerp-testing`: Automated integration & security test suite berbasis Kotest + MockK + Testcontainers PostgreSQL 16 nyata.
  - CI/CD GitHub Actions workflow untuk pengujian & packaging lintas OS (`MSI`, `DEB`, `DMG`).
