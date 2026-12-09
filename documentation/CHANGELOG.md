# CHANGELOG — NERP Enterprise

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
