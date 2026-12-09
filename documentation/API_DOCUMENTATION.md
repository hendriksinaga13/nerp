# API DOCUMENTATION — NERP Enterprise (`/api/v1`)

## 1. Standar Kontrak REST API

- **Base URL**: `https://<host>/api/v1` (pengembangan lokal: `http://localhost:8080/api/v1`).
- **Format**: `application/json; charset=utf-8` (ISO-8601 UTC timestamp, angka uang dikirim sebagai string desimal untuk menghindari kehilangan presisi IEEE-754 JSON parser).
- **Autentikasi**: `Authorization: Bearer <JWT_ACCESS_TOKEN>`.
- **Idempotency**: Header wajib `Idempotency-Key: <uuid>` pada operasi mutasi finansial/stok dan sinkronisasi offline.
- **Optimistic Locking**: Field `version` wajib disertakan saat `PUT`/`PATCH` entitas.

## 2. Format Response Konsisten

### Sukses (Single / Paginated)
```json
{
  "success": true,
  "data": { "id": "..." },
  "meta": {
    "page": 1,
    "pageSize": 50,
    "totalItems": 120,
    "totalPages": 3,
    "sort": "createdAt:desc",
    "requestId": "req-7c2f..."
  },
  "error": null
}
```

### Error Terstandar
```json
{
  "success": false,
  "data": null,
  "meta": { "requestId": "req-7c2f..." },
  "error": {
    "code": "AUTH_ACCOUNT_LOCKED",
    "message": "Akun terkunci sementara karena percobaan login gagal berulang.",
    "details": []
  }
}
```

## 3. Daftar Endpoint Phase 2 (Foundation)

| Method | Path | Akses | Deskripsi |
|---|---|---|---|
| `GET` | `/api/v1/system/health` | Publik | Status server, koneksi DB, versi schema Flyway |
| `GET` | `/api/v1/system/compatibility?clientVersion=1.0.0` | Publik | Validasi kompatibilitas versi Desktop Client terhadap API & DB |
| `POST` | `/api/v1/auth/login` | Publik (Rate-Limited) | Login username/password (Argon2id), mengembalikan access token + refresh token + profil RBAC |
| `POST` | `/api/v1/auth/refresh` | Publik (Refresh Token) | Rotasi refresh token; deteksi reuse langsung mencabut seluruh family session |
| `POST` | `/api/v1/auth/logout` | Authenticated | Mencabut refresh token aktif & mencatat histori logout |
| `GET` | `/api/v1/auth/me` | Authenticated | Profil pengguna aktif, roles, granular permissions, dan daftar cabang yang diizinkan |
| `GET` | `/api/v1/admin/branches` | `admin:branch:view` | Daftar cabang (paginated, filter, scoped akses cabang user) |
| `POST` | `/api/v1/admin/branches` | `admin:branch:create` | Tambah cabang baru + catat audit log |
| `GET` | `/api/v1/admin/users` | `admin:user:view` | Daftar pengguna (paginated, search, filter cabang/status) |
| `POST` | `/api/v1/admin/users` | `admin:user:create` | Buat pengguna baru (password di-hash Argon2id) + assignment role & cabang |
| `GET` | `/api/v1/admin/roles` | `admin:role:view` | Daftar role beserta granular permissions |
| `GET` | `/api/v1/admin/audit-logs` | `admin:audit:view` | Query audit trail (filter module, action, user, tanggal, documentId) |
| `POST` | `/api/v1/system/sequences/next` | Authenticated | Endpoint internal/admin uji & generator nomor dokumen atomik per cabang |
| `POST` | `/api/v1/license/verify` | Authenticated | Verifikasi status lisensi ter-sign Ed25519 dan batas seat/cabang |

## 4. Daftar Endpoint Phase 3 (Master Data — `/api/v1/master`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET/POST` | `/api/v1/master/categories` | `master:product:view/create` | Kategori produk (hierarkis) |
| `GET/POST` | `/api/v1/master/brands` | `master:product:view/create` | Brand produk |
| `GET/POST` | `/api/v1/master/uoms` | `master:product:view/create` | Satuan (seed: PCS, PACK, BOX, LSN, CTN, KG, GR, LTR) |
| `GET/POST/PUT` | `/api/v1/master/products` & `/{id}` | `master:product:view/create/edit` | Produk wajib min. 3 satuan konversi konsisten + Optimistic Locking (`version`) |
| `GET/POST` | `/api/v1/master/products/{id}/prices` & `/prices` | `master:product:view/edit` | Aturan harga jual/beli bertingkat per cabang, group pelanggan, periode, satuan, & `minQty` |
| `POST` | `/api/v1/master/prices/resolve` | `master:product:view` | Mesin resolusi harga multi-dimensi (presisi `BigDecimal`) |
| `GET/POST` | `/api/v1/master/customer-groups` | `master:customer:view/manage` | Kelompok pelanggan (seed: GENERAL, RETAIL, WHOLESALE, MODERN_TRADE) |
| `GET/POST` | `/api/v1/master/customers` | `master:customer:view/manage` | Pelanggan (branch-scoped, limit kredit, tempo kredit, NPWP/PKP) |
| `GET/POST` | `/api/v1/master/suppliers` | `master:supplier:view/manage` | Pemasok / Supplier beserta termin & rekening bank |
| `GET/POST` | `/api/v1/master/warehouses` | `admin:branch:view/edit` | Gudang per cabang (`MAIN`, `TRANSIT`, `CANVAS`, `RETURN`, branch-scoped) |
| `GET/POST` | `/api/v1/master/divisions` & `/departments` | `admin:branch:view/edit` | Struktur divisi & departemen |
| `GET/POST` | `/api/v1/master/salesmen` & `/routes` | `master:customer:view/manage` | Salesman (Taking Order/Canvas/Hybrid) & rute distribusi outlet |
| `GET/POST` | `/api/v1/master/promo-groups` | `master:product:view/edit` | Kelompok promo (`DISCOUNT_PERCENT`, `DISCOUNT_AMOUNT`, `BONUS_PRODUCT`, `BUNDLE`) |
| `GET/POST` | `/api/v1/master/payment-methods` | `master:coa:view/manage` | Metode pembayaran (`CASH`, `BANK_TRANSFER`, `GIRO`, `CREDIT`) tertaut ke CoA |
| `GET/POST` | `/api/v1/master/coa` | `master:coa:view/manage` | Chart of Accounts hierarkis (26 akun standar distribusi Indonesia, validasi parent header) |

## 5. Daftar Endpoint Phase 4 (Operational Modules M03–M07)

### Module 04 — Inventory & Warehouse (`/api/v1/inventory`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET` | `/api/v1/inventory/batches` | `inventory:stock:view` | Daftar batch stok per gudang/produk (on-hand, reserved, available, expired) |
| `GET` | `/api/v1/inventory/stock-card` | `inventory:stock:view` | Kartu stok (*append-only* `inventory_ledger`, paginated per gudang & produk) |
| `GET` | `/api/v1/inventory/valuation` | `inventory:stock:view` | Ringkasan valuasi persediaan (berdasarkan HPP / FIFO / FEFO per gudang) |
| `POST` | `/api/v1/inventory/transfers` | `inventory:mutation:post` | Transfer stok antar gudang/cabang dengan alokasi FEFO/FIFO & `SELECT ... FOR UPDATE` |
| `POST` | `/api/v1/inventory/adjustments` | `inventory:mutation:post` | Stock opname & penyesuaian persediaan (plus/minus) tercatat ke `inventory_ledger` |

### Module 03 — Procurement & Purchasing (`/api/v1/purchasing`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `POST` | `/api/v1/purchasing/requisitions` | `purchasing:order:create` | Buat Purchase Requisition (PR) |
| `POST` | `/api/v1/purchasing/requisitions/{id}/approve` | `purchasing:order:approve` | Approval Purchase Requisition |
| `GET/POST` | `/api/v1/purchasing/orders` | `purchasing:order:view/create` | Daftar & buat Purchase Order (PO) dengan threshold approval otomatis |
| `POST` | `/api/v1/purchasing/orders/{id}/approve` | `purchasing:order:approve` | Approval Purchase Order |
| `POST` | `/api/v1/purchasing/goods-receipts` | `inventory:mutation:post` | Penerimaan barang parsial/penuh (GR) — membentuk batch stok & `inventory_ledger` |
| `POST` | `/api/v1/purchasing/invoices` | `purchasing:invoice:post` | Faktur pembelian dengan validasi ketat **Three-Way Matching (PO vs GR vs Invoice)** & entri AP |
| `POST` | `/api/v1/purchasing/returns` | `purchasing:invoice:post` | Retur pembelian — mengurangi stok batch & saldo hutang supplier (AP) |

### Module 05 — Sales Management & Delivery (`/api/v1/sales`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET/POST` | `/api/v1/sales/orders` | `sales:order:view/create` | Daftar & buat Sales Order (Taking Order / Canvas), diskon bertingkat + bonus, validasi Credit Limit (auto-routing `PENDING_APPROVAL`) & FEFO reservation |
| `POST` | `/api/v1/sales/orders/{id}/approve` | `sales:order:approve` | Approval Sales Order (override batas kredit / batas persetujuan) |
| `POST` | `/api/v1/sales/deliveries` | `inventory:mutation:post` | Surat Jalan / Delivery Order — konsumsi reservasi stok FEFO & perhitungan COGS |
| `POST` | `/api/v1/sales/invoices` | `sales:invoice:post` | Faktur penjualan (PPN 11%) & pencatatan piutang otomatis ke `ar_ledgers` |
| `POST` | `/api/v1/sales/returns` | `sales:invoice:cancel` | Retur penjualan — mengembalikan stok ke batch/ledger & memotong saldo piutang AR |

### Module 06 — Account Receivable & Giro (`/api/v1/ar`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET` | `/api/v1/ar/ledgers` | `ar:receivable:view` | Daftar kartu piutang pelanggan (outstanding, paid, overdue, branch-scoped) |
| `GET` | `/api/v1/ar/aging` | `ar:receivable:view` | Laporan Aging Piutang (`Current`, `1-30`, `31-60`, `61-90`, `>90` hari) per `asOfDate` |
| `POST` | `/api/v1/ar/payments` | `ar:payment:post` | Penerimaan pembayaran pelanggan (multi-invoice, parsial, overpayment, giro mundur; mendukung header `Idempotency-Key`) |
| `POST` | `/api/v1/ar/giros/{id}/clear` | `ar:payment:post` | Kliring/pencairan Giro pelanggan (`CLEARED`) |
| `POST` | `/api/v1/ar/giros/{id}/bounce` | `ar:payment:post` | Penolakan/tolakan Giro (`BOUNCED`) beserta reversal otomatis alokasi piutang |

### Module 07 — Account Payable (`/api/v1/ap`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET` | `/api/v1/ap/ledgers` | `ap:payable:view` | Daftar kartu hutang supplier (outstanding, paid, status) |
| `GET` | `/api/v1/ap/aging` | `ap:payable:view` | Laporan Aging Hutang (`Current`, `1-30`, `31-60`, `61-90`, `>90` hari) per `asOfDate` |
| `POST` | `/api/v1/ap/payments` | `ap:payment:post` | Pembayaran hutang supplier (multi-invoice, parsial, overpayment; mendukung header `Idempotency-Key`) |

## 6. Daftar Endpoint Phase 5 (Finance & Accounting — `/api/v1/finance`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET/POST` | `/api/v1/finance/periods` | `finance:journal:view` / `finance:period:close` | Daftar & buat periode akuntansi (`YYYY-MM`, `OPEN`/`CLOSED`) |
| `POST` | `/api/v1/finance/periods/{code}/close` | `finance:period:close` | **Period Closing**: buat jurnal penutup ke Laba Ditahan (`3-2000`) & kunci permanen periode (`CLOSED`) |
| `GET` | `/api/v1/finance/account-mappings` | `finance:journal:view` | Daftar pemetaan akun otomatis (*Auto-Journal Engine*, 19 kunci standar distribusi) |
| `PUT` | `/api/v1/finance/account-mappings/{key}` | `master:coa:manage` | Ubah pemetaan akun CoA untuk auto-journaling (tercatat audit `before/after`) |
| `GET/POST` | `/api/v1/finance/journals` | `finance:journal:view` / `finance:journal:post` | Daftar & posting Jurnal Umum Double-Entry (`SUM(debit) == SUM(credit)`, tolak `422 JOURNAL_UNBALANCED` & `409 ACCOUNTING_PERIOD_CLOSED`) |
| `GET` | `/api/v1/finance/journals/{id}` | `finance:journal:view` | Detail header & seluruh baris jurnal double-entry |
| `POST` | `/api/v1/finance/journals/{id}/reverse` | `finance:journal:post` | Buat **Jurnal Pembalik (Reversing Journal)** tanpa memodifikasi jurnal `POSTED` (*immutable*) |
| `GET/POST` | `/api/v1/finance/cash-accounts` | `finance:journal:view` / `finance:journal:post` | Master akun Kas & Bank per cabang dengan saldo buku real-time tersinkron GL |
| `GET/POST` | `/api/v1/finance/cash-transactions` | `finance:journal:view` / `finance:journal:post` | Transaksi `CASH_IN`, `CASH_OUT`, dan `BANK_TRANSFER` (auto-journal + `Idempotency-Key`) |
| `GET` | `/api/v1/finance/cash-accounts/{id}/unreconciled-lines` | `finance:journal:view` | Daftar baris jurnal Kas/Bank yang belum direkonsiliasi s/d `asOfDate` |
| `GET/POST` | `/api/v1/finance/reconciliations` | `finance:journal:view` / `finance:journal:post` | **Bank Reconciliation** (cocokkan rekening koran vs buku, tolak `422 RECONCILIATION_UNBALANCED` bila selisih != 0 saat finalisasi) |
| `GET/POST` | `/api/v1/finance/tax/invoices` | `finance:journal:view` / `finance:journal:post` | Daftar & input Faktur Pajak (`INPUT_VAT` / `OUTPUT_VAT`, terisi otomatis dari PI & SI) |
| `GET` | `/api/v1/finance/tax/summary` | `finance:journal:view` | Ringkasan PPN Masukan vs PPN Keluaran & Kurang/Lebih Bayar PPN terekonsiliasi dengan GL `1-1500` & `2-1300` |
| `GET` | `/api/v1/finance/reports/general-ledger` | `finance:journal:view` | **Buku Besar (General Ledger)** per CoA dengan saldo awal & running balance |
| `GET` | `/api/v1/finance/reports/trial-balance` | `finance:journal:view` | **Neraca Saldo (Trial Balance)** (Opening, Period, Ending Dr/Cr + validasi keseimbangan) |
| `GET` | `/api/v1/finance/reports/balance-sheet` | `finance:journal:view` | **Neraca (Balance Sheet)** per `asOfDate` (`Total Assets == Total Liabilities + Equity + Current Net Income`) |
| `GET` | `/api/v1/finance/reports/profit-loss` | `finance:journal:view` | **Laporan Laba Rugi (Profit & Loss)** (Net Revenue, COGS, Gross Profit/Margin %, Beban, Laba Bersih) |
| `GET` | `/api/v1/finance/reports/cash-flow` | `finance:journal:view` | **Laporan Arus Kas (Cash Flow Statement — Metode Langsung)** (Operasi, Investasi, Pendanaan + rekonsiliasi GL Kas/Bank) |

## 7. Daftar Endpoint Phase 6 (Dashboard, KPI & BI Reporting — Modules 01, 09, 11)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET` | `/api/v1/dashboard/executive` | `dashboard:executive:view` | **Dashboard Eksekutif** real-time (filter `dateFrom`, `dateTo`, `granularity=DAILY\|WEEKLY\|MONTHLY\|YEARLY`, `branchId`, `warehouseId`, `divisionId`, `salesmanId`) |
| `GET` | `/api/v1/dashboard/alerts` | `dashboard:executive:view` | **Intelligent Alerts** (`LOW_STOCK`, `NEAR_EXPIRY`, `OVERDUE_AR`, `CREDIT_RISK`, `PENDING_APPROVAL`) |
| `GET` | `/api/v1/kpi/sales` | `kpi:sales:view` | **Sales KPI & Pareto 80/20**: Target, Achievement %, Omzet, EC, OA, Strike Rate %, AOV, Growth %, Gross Margin %, Ranking Salesman & Cabang, Product & Customer Pareto ABC |
| `GET/POST` | `/api/v1/kpi/targets` | `kpi:sales:view` / `sales:order:approve` | Daftar & upsert Target Penjualan per cabang/salesman/divisi/periode |
| `POST` | `/api/v1/kpi/visits` | `sales:order:create` | Catat kunjungan lapangan salesman (visit & effective call) untuk kalkulasi Strike Rate |
| `GET` | `/api/v1/reports/{reportType}` | `report:all:view` | 12 Laporan BI (`SALES_REPORT`, `PURCHASE_REPORT`, `INVENTORY_REPORT`, `FINANCE_REPORT`, `PROFITABILITY_REPORT`, `RECEIVABLE_REPORT`, `PAYABLE_REPORT`, `TAX_REPORT`, `BRANCH_REPORT`, `SALESMAN_REPORT`, `PRODUCT_PERFORMANCE`, `CUSTOMER_PERFORMANCE`) dengan filter/sort dinamis & rekonsiliasi data sumber |
| `GET` | `/api/v1/reports/{reportType}/export` | `report:all:export` | Ekspor biner native **Excel (`.xlsx` Apache POI)** atau **PDF (`.pdf` Apache PDFBox)** (`?format=EXCEL\|PDF`) |
| `GET/POST` | `/api/v1/reports/schedules` | `report:all:view` / `report:all:export` | Manajemen **Scheduled Reports** berbasis ekspresi Cron **Quartz Scheduler** |
| `POST` | `/api/v1/reports/schedules/{id}/run` | `report:all:export` | Eksekusi langsung jadwal laporan & catat histori ke `report_execution_logs` |
| `GET` | `/api/v1/reports/executions` | `report:all:view` | Riwayat eksekusi ekspor & laporan terjadwal (jumlah baris, ukuran file, status) |

## 8. Daftar Endpoint Phase 7 (HRM, Offline Sync, Encrypted Backup & Hardening — Modules 10 & 12)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET/POST` | `/api/v1/hrm/positions` | `hrm:employee:view` / `hrm:employee:manage` | Daftar & tambah master jabatan beserta grade & rentang gaji |
| `GET/POST` | `/api/v1/hrm/employees` | `hrm:employee:view` / `hrm:employee:manage` | Daftar (isolasi cabang + pencarian) & registrasi karyawan baru (append `employment_histories`) |
| `GET/PUT` | `/api/v1/hrm/employees/{id}` | `hrm:employee:view` / `hrm:employee:manage` | Detail & pembaruan karyawan dengan **Optimistic Locking** (`409 CONCURRENCY_VERSION_MISMATCH`) + riwayat karir otomatis |
| `GET` | `/api/v1/hrm/employees/{id}/histories` | `hrm:employee:view` | Riwayat pekerjaan append-only (`HIRED`, `PROMOTED`, `TRANSFERRED`, `SALARY_ADJUSTED`, `STATUS_CHANGED`) |
| `GET` | `/api/v1/hrm/org-structure` | `hrm:employee:view` | Pohon struktur organisasi Cabang → Departemen → Karyawan |
| `GET/POST` | `/api/v1/hrm/attendances` | `hrm:employee:view` / `hrm:employee:manage` | Daftar & pencatatan kehadiran + jam lembur karyawan |
| `GET/POST` | `/api/v1/hrm/leaves` | `hrm:employee:view` / `hrm:employee:manage` | Daftar & pengajuan cuti (validasi otomatis sisa kuota cuti tahunan) |
| `POST` | `/api/v1/hrm/leaves/{id}/decide` | `hrm:employee:manage` | Persetujuan / penolakan cuti (otomatis mengisi kehadiran `LEAVE` saat disetujui) |
| `GET/POST` | `/api/v1/hrm/reviews` | `hrm:employee:view` / `hrm:employee:manage` | Penilaian kinerja berkala karyawan |
| `GET/POST` | `/api/v1/hrm/payrolls` | `hrm:employee:view` / `hrm:employee:manage` | Daftar & kalkulasi draft payroll bulanan berbasis `PayrollCalculator` (`BigDecimal`) |
| `POST` | `/api/v1/hrm/payrolls/{id}/post` | `hrm:employee:manage` | Posting payroll (`Idempotency-Key`) + **Auto-Journal ACID** (`Dr 6-1000 Beban Gaji / Cr 2-1600 PPh 21 & Cr 1-1200 Bank`, tunduk pada kunci periode `CLOSED`) |
| `GET` | `/api/v1/sync/events` | Authenticated | Daftar log sinkronisasi offline & konflik per cabang |
| `POST` | `/api/v1/sync/push` | `sales:order:create` | Batch push outbox offline (ADR-003): idempotent, tolak posting terlarang (`REJECTED_FORBIDDEN`), deteksi konflik harga/stok/kredit (`CONFLICT_REVIEW`) |
| `POST` | `/api/v1/sync/events/{id}/resolve` | `sales:order:create` | Resolusi konflik eksplisit (`ACCEPT_SERVER_PRICE`, `ACCEPT_AVAILABLE_QTY`, `DISCARD_LOCAL`) |
| `GET/POST` | `/api/v1/admin/backups` | `admin:system:config` | Daftar & buat **Backup Terenkripsi AES-256-GCM** + checksum SHA-256 & retensi |
| `POST` | `/api/v1/admin/backups/{id}/verify` | `admin:system:config` | Verifikasi integritas SHA-256, tag autentikasi AES-256-GCM, & kompatibilitas skema (tolak `422 BACKUP_INTEGRITY_FAILED` jika korup/dimodifikasi) |
| `POST` | `/api/v1/admin/backups/{id}/restore` | `admin:system:config` | Dry-run atau **Full ACID Restore** terverifikasi seluruh tabel bisnis PostgreSQL |
| `POST` | `/api/v1/admin/backups/purge-expired` | `admin:system:config` | Bersihkan file backup melewati kebijakan retensi |
| `GET/PUT` | `/api/v1/admin/configs` | `admin:system:config` | Manajemen `system_configs` beraudit `before/after` JSONB |
| `GET` | `/api/v1/admin/sessions` | `admin:user:view` | Daftar sesi refresh token aktif |
| `POST` | `/api/v1/admin/sessions/{familyId}/revoke` | `admin:user:edit` | Pencabutan paksa sesi pengguna secara jarak jauh |
| `GET` | `/api/v1/admin/login-history` | `admin:audit:view` | Riwayat seluruh upaya login berhasil maupun gagal |
| `GET` | `/api/v1/admin/notifications` | Authenticated | Pusat Notifikasi agregasi Intelligent Alerts, konflik sinkronisasi offline, & persetujuan cuti |
| `GET` | `/api/v1/license/active` | Authenticated | Status lisensi Ed25519 aktif beserta kuota `currentBranches/maxBranches` & `currentUsers/maxUsers` |
| `POST` | `/api/v1/license/activate` | `admin:system:config` | Aktivasi lisensi Ed25519 terverifikasi ke database |
| `POST` | `/api/v1/license/{licenseId}/revoke` | `admin:system:config` | Pencabutan lisensi secara permanen |



