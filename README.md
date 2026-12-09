# NERP — Naga Enterprise Resource Planning System (`v1.0.0`)

**NERP Enterprise `v1.0.0`** adalah sistem ERP desktop kelas enterprise berbasis **Kotlin 2.1 + Compose Multiplatform Desktop + Ktor Server 3 + PostgreSQL 16** untuk perusahaan distribusi multi-cabang dan multi-gudang. Seluruh **12 modul bisnis (`M01`–`M12`)**, **7 migrasi Flyway (`V001`–`V007`)**, akuntansi *double-entry* otomatis, kontrol stok *Inventory Ledger* (FEFO/FIFO), sinkronisasi offline terkontrol (`ADR-003`), serta backup terenkripsi **AES-256-GCM** telah terverifikasi secara otomatis terhadap PostgreSQL 16 nyata.

---

## Arsitektur Utama

```text
Desktop Client (Compose Multiplatform JVM 21 + SQLDelight/SQLite)
        │  HTTPS REST API (/api/v1) + JWT Rotation + Idempotency-Key
        ▼
Backend API Server (Ktor Server 3 + jOOQ + HikariCP + Flyway + Quartz + POI/PDFBox)
        │  ACID Transactions + Row-Level Locking (SELECT ... FOR UPDATE)
        ▼
PostgreSQL 16 Database (Append-Only Audit, Inventory & Accounting Triggers)
```

> **Prinsip Keamanan Inti**: Aplikasi desktop **tidak pernah** mengakses database PostgreSQL secara langsung dan **tidak pernah** menyimpan *signing secret*, kredensial DB, maupun *backup master key*.

---

## Cakupan 12 Modul Enterprise (`v1.0.0`)

| Kode | Modul | Ringkasan Fitur Terverifikasi |
|---|---|---|
| `M01` | **Dashboard Executive** | KPI real-time (Omzet, Laba Kotor/Bersih, Valuasi Stok, AR/AP Overdue, Saldo Kas/Bank), filter 5 dimensi, grafik tren Canvas, Intelligent Alerts |
| `M02` | **Master Data** | Produk wajib minimal 3 satuan konversi (`BigDecimal`), Optimistic Locking, Mesin Resolusi Harga Bertingkat, Pelanggan/Supplier/Gudang/Salesman/Rute/Promo/CoA |
| `M03` | **Procurement & Purchasing** | PR, PO + Approval Matrix, Goods Receiving (Partial/Batch/Expired), **Three-Way Matching (PO vs GR vs PI)**, Retur Beli |
| `M04` | **Inventory & Warehouse** | *Immutable* `inventory_ledger`, FEFO/FIFO *row-locked* (`SELECT ... FOR UPDATE`), Reserved vs Available Stock, Transfer Antar Gudang/Cabang, Stock Opname |
| `M05` | **Sales Management** | SO, Taking Order, Canvas, Credit Limit & Auto-Blocking, Diskon bertingkat + Bonus, FEFO COGS, Surat Jalan (DO), Sales Invoice, Retur Jual |
| `M06` | **Account Receivable** | Piutang Pelanggan, Aging, Multi-Invoice Allocation, Partial/Overpayment, Giro Clearing & Bounce Reversal |
| `M07` | **Account Payable** | Hutang Supplier, Aging, Payment Schedule, Pembayaran Multi-Faktur & Idempotency |
| `M08` | **Finance & Accounting** | Double-Entry Bookkeeping *immutable*, **Auto-Journal Engine** terintegrasi M03–M10, Kas/Bank & Bank Reconciliation, Pajak PPN, GL/TB/BS/P&L/Cash Flow, **Period Closing Lock** |
| `M09` | **Sales Performance & KPI** | Target vs Realisasi, Achievement %, EC, OA, Strike Rate, AOV, Sales Growth, Gross Margin, **Pareto 80/20 (ABC)**, Ranking Salesman & Cabang |
| `M10` | **Human Resource Management** | Jabatan, Karyawan (Optimistic Locking + Riwayat Karir), Struktur Organisasi, Kehadiran & Lembur, Cuti, Penilaian Kinerja, **Payroll Auto-Journal** |
| `M11` | **Reporting & BI** | 12 Laporan BI terekonsiliasi 100% ke sumber transaksi, **Export Excel (`.xlsx` Apache POI)**, **Export PDF (`.pdf` Apache PDFBox)**, **Quartz Scheduled Reports** |
| `M12` | **System Administration** | Argon2id, JWT Rotation & Reuse Detection, Lockout 5x, 44 Granular Permissions + Isolasi Cabang, Audit Log JSONB, **Encrypted Backup AES-256-GCM & ACID Restore**, **Offline Sync Conflict Resolution**, Lisensi Ed25519 |

---

## Struktur Monorepo

| Modul | Tanggung Jawab |
|---|---|
| `nerp-shared` | `Money` (`BigDecimal` skala 4), `UomConverter`, `PricingCalculator`, `DoubleEntryValidator`, `KpiCalculator`, `PayrollCalculator`, `Permission`, `DocumentStateMachine`, seluruh DTO API v1 |
| `nerp-server` | Backend Ktor Server 3 Clean Architecture, migrasi Flyway `V001`–`V007`, Quartz Scheduler, Apache POI/PDFBox Export, AES-256-GCM Backup/Restore, Dockerfile produksi |
| `nerp-desktop` | Aplikasi Compose Multiplatform Desktop (`jpackage` MSI/EXE/DEB/DMG), Design System NERP Light/Dark + font Inter 4.1 + 42 ikon vector, Decompose, Ktor Client, SQLDelight cache & outbox |
| `nerp-license` | Modul lisensi asimetris **Ed25519** + OSHI hardware fingerprinting |
| `nerp-testing` | Automated test suite **Kotest + MockK + Testcontainers PostgreSQL 16** mencakup seluruh 16 skenario wajib |
| `documentation` | 10 dokumen operasional & teknis + 5 Architecture Decision Records (`ADR-001`–`ADR-005`) |

---

## Panduan Cepat (Pengembangan & Produksi)

### Prasyarat
- **JDK 21** (Eclipse Temurin / OpenJDK 21+)
- **Docker & Docker Compose** (untuk PostgreSQL 16 & Testcontainers)

### 1. Jalankan PostgreSQL Lokal
```bash
docker compose up -d postgres
```

### 2. Jalankan Seluruh Verifikasi & Automated Tests (PostgreSQL 16 Nyata)
```bash
./gradlew check --no-daemon
```

### 3. Jalankan Backend Server & Desktop Client (Dev)
```bash
./gradlew :nerp-server:run
./gradlew :nerp-desktop:run
```
Health Check: `GET http://localhost:8080/api/v1/system/health`

### 4. Deployment Produksi via Docker Compose
```bash
cp .env.example .env
# Edit .env dengan secret produksi yang kuat (DB, JWT, Backup Master Key, Ed25519 Public Key)
docker compose --profile app up -d --build
```

### 5. Build Distribusi Server & Native Desktop Installer (`jpackage`)
```bash
# Distribusi server (.tar / .zip)
./gradlew :nerp-server:installDist :nerp-server:distTar :nerp-server:distZip --no-daemon

# Runtime distributable desktop / native installer per OS
./gradlew :nerp-desktop:createDistributable --no-daemon
# Windows: ./gradlew :nerp-desktop:packageMsi
# Linux:   ./gradlew :nerp-desktop:packageDeb
# macOS:   ./gradlew :nerp-desktop:packageDmg
```

---

## Dokumentasi Lengkap

Lihat indeks dokumentasi lengkap di [documentation/README.md](documentation/README.md), panduan operator di [documentation/USER_MANUAL.md](documentation/USER_MANUAL.md), dan panduan produksi di [documentation/DEPLOYMENT_GUIDE.md](documentation/DEPLOYMENT_GUIDE.md).
