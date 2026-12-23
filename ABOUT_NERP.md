# Tentang NERP Enterprise V3 (`ABOUT_NERP.md`)

> **Platform ERP Enterprise Multi-Cabang, Multi-Gudang, Siap Pajak Indonesia (PPN 11%/12% & Coretax), dengan Aplikasi Desktop Windows Cepat dan Kebebasan Hosting 100% Tanpa Vendor Lock-In.**

---

## 1. Ringkasan Eksekutif (Brosur Produk)

### Apa Itu NERP Enterprise V3?
**NERP Enterprise V3** adalah sistem **Enterprise Resource Planning (ERP)** modern yang dirancang khusus untuk perusahaan distribusi, ritel grosir, manufaktur ringan, dan bisnis multi-cabang di Indonesia.

NERP menggabungkan **kecepatan operasional aplikasi desktop Windows native** (keyboard-first, barcode scanner USB HID, cetak nota A4/Half-A4 instan) dengan **kekuatan server API & database PostgreSQL 16 berstandar enterprise** — sehingga perusahaan dapat berkembang dari **1 toko di 1 PC** hingga **puluhan cabang secara online/cloud** tanpa harus mengganti sistem.

### Masalah Bisnis yang Diselesaikan NERP
| Tantangan Operasional | Solusi di NERP Enterprise V3 |
| :--- | :--- |
| **Stok sering selisih / oversell saat ramai** | *Concurrency-safe reservation* + buku besar stok *append-only* (tidak bisa dihapus diam-diam) + metode HPP **Moving Weighted Average** & **FIFO**. |
| **Kebocoran diskon & piutang macet** | Harga otoritatif berbasis *Effective-Dated Price List*, *Discount Approval*, serta *Credit Limit Hold* otomatis yang hanya bisa dilepas dengan izin khusus + alasan audit. |
| **Pembelian tidak terkontrol (markup / barang fiktif)** | Alur **PR → PO → GRN → 3-Way Match** dengan *Segregation of Duties* (pembuat PO tidak bisa menyetujui PO sendiri) dan batas toleransi selisih harga. |
| **Laporan keuangan lambat & tidak cocok dengan subledger** | Jurnal *double-entry* otomatis seimbang, kunci periode akuntansi (*Fiscal Period Lock*), rekonsiliasi AR/AP ke GL, serta **Trial Balance, Laba Rugi (P&L), dan Neraca (Balance Sheet)** real-time. |
| **Aturan pajak Indonesia yang dinamis (PPN 12% & Coretax)** | Kalkulasi pajak berbasis tanggal berlaku (*effective-dated*): **PPN 11%**, **PPN 12% DPP Nilai Lain (`11/12`)**, **PPh 23**, anti-duplikasi NSFP, dan export **Coretax CSV/XML**. |
| **Sales lapangan (SFA) sering kehilangan sinyal** | Sinkronisasi *hybrid offline* dengan deduplikasi inbox, batas *grace period*, dan antrean resolusi konflik (*non-LWW Conflict Review*) agar data tidak saling menimpa. |
| **Pelanggan kesulitan instalasi teknis** | Installer Windows `.exe` **Zero-Code** (*self-contained*, tanpa perlu instal .NET/coding) + **First-Run Setup Wizard** berbasis GUI. |
| **Takut terkunci di satu penyedia cloud/hosting** | File SQL 100% portabel PostgreSQL 16 — bisa jalan di **PC Lokal, VPS Linux, Supabase, AWS RDS, Neon, maupun Railway** dan pindah kapan saja tanpa ubah kode. |

---

## 2. Arsitektur Tingkat Tinggi

NERP Enterprise V3 dibangun dengan arsitektur **Modular Monolith** berbasis **.NET 8** dan **PostgreSQL 16**, di mana aplikasi Desktop Windows hanya bertindak sebagai **API Client** (tidak pernah mengakses database secara langsung).

```mermaid
flowchart LR
    subgraph Clients["Lapisan Klien"]
        WPF["NERP.Desktop.Wpf\n(C# WPF Windows Native\nAPI Client Only)"]
        SFA["SFA Mobile / Field\n(Hybrid Offline Sync)"]
    end

    subgraph Edge["Keamanan & Gateway"]
        Caddy["Caddy Reverse Proxy\n(HTTPS Otomatis TLS 1.3 + HSTS\nPort 80/443 Saja)"]
    end

    subgraph Core["Server Aplikasi (.NET 8)"]
        API["NERP.Api\n(ASP.NET Core 8 Modular Monolith\nJWT + RBAC + Rate Limiter + OpenAPI 3.0.3)"]
        Worker["NERP.Worker\n(Outbox Background Processor)"]
    end

    subgraph Data["Lapisan Persistensi & Database"]
        EFCore["NERP.Persistence.Postgres\n(EF Core 8 + Npgsql\nTenantRlsConnectionInterceptor)"]
        PG["PostgreSQL 16\n(12 Domain Schemas + FORCE RLS\nSupabase / RDS / Neon / VPS / Lokal)"]
    end

    WPF -->|"HTTPS REST + JWT"| Caddy
    SFA -->|"HTTPS Batch Sync"| Caddy
    Caddy -->|"Internal :8080"| API
    API --> EFCore
    Worker --> EFCore
    EFCore -->|"set_config('app.current_tenant_id')"| PG
```

---

## 3. Cakupan Lengkap 12 Modul Bisnis

Seluruh 12 modul bisnis berada dalam batas domain yang terisolasi (*strict module decoupling*, diverifikasi otomatis oleh test `ARCH-001` s/d `ARCH-012`) dan seluruhnya mendukung penyimpanan permanen PostgreSQL 16.

| No | Modul | Project | Kapabilitas Bisnis Utama |
| :-: | :--- | :--- | :--- |
| **1** | **Platform & Multi-Tenancy** | `NERP.Modules.Platform` | Struktur hirarki **Tenant → Legal Entity (PT/CV) → Branch (Cabang) → Warehouse (Gudang)**, *Append-Only Audit Log* dengan redaksi otomatis data sensitif, dan *Transactional Outbox*. |
| **2** | **Identity & Access (IAM)** | `NERP.Modules.Identity` | Autentikasi JWT + *Refresh Token Rotation* dengan deteksi *token reuse* (otomatis mencabut seluruh *token family*), **Scoped RBAC** per cabang/gudang, serta **Remote Device Revocation** seketika. |
| **3** | **Master Data** | `NERP.Modules.MasterData` | Satuan (UOM) & konversi multi-satuan, Kategori, Brand, Produk, multi-Barcode, Customer (termasuk limit kredit & termin), Supplier, *Effective-Dated Price List*, *Optimistic Concurrency*, dan **CSV Bulk Import** dengan laporan error per baris. |
| **4** | **Inventory & Costing** | `NERP.Modules.Inventory` | *Append-only Stock Ledger*, HPP **Moving Weighted Average** & **FIFO**, reservasi stok anti-oversell (teruji 10 transaksi paralel), blokir stok minus dengan *controlled override* (izin + alasan wajib), pelacakan **Lot / Expiry / Serial Number**, dan transfer antar gudang 2-tahap (*InTransit* + selisih). |
| **5** | **Procurement (P2P)** | `NERP.Modules.Procurement` | *Purchase Requisition (PR)* → *Purchase Order (PO)*, aturan ambang batas persetujuan + **Segregation of Duties (SoD)**, *Partial Goods Receipt (GRN)* terhubung langsung ke Inventory, **3-Way Match** (cek kuantitas & varians harga PO vs GRN vs Invoice), dan *Purchase Return*. |
| **6** | **Sales (O2C)** | `NERP.Modules.Sales` | *Sales Quotation* (masa berlaku & konversi sekali pakai) → *Sales Order (SO)*, harga otoritatif & persetujuan diskon, **Credit Hold** otomatis saat melampaui *Credit Limit*, *Partial Delivery Order (DO)*, Invoice anti-overbill, dan *Sales Return* (Restock / Rusak). |
| **7** | **Finance & General Ledger** | `NERP.Modules.Finance` | *Chart of Accounts (CoA)*, *Cost Center*, *Fiscal Period* (tutup buku & buka kembali terkontrol), *Append-Only Balanced Journal* & *Reversal*, Kas/Bank, *AR/AP Subledger Settlement* & rekonsiliasi otomatis ke GL, serta laporan **Trial Balance, P&L, dan Balance Sheet**. |
| **8** | **Warehouse (WMS)** | `NERP.Modules.Warehouse` | Manajemen *Zone & Bin*, **Scan-Verified Putaway** (menolak scan lokasi salah), alokasi **FEFO Picking** (*First Expired, First Out*), *Packing Slip*, dan *Cycle Count* dengan kalkulasi varians otomatis. |
| **9** | **Distribution & Fleet** | `NERP.Modules.Distribution` | Master Kendaraan dengan penjagaan kapasitas berat (kg) & volume (m³), Rute & Wilayah, *Dispatch Manifest*, dan **Proof of Delivery (POD)** termasuk pencatatan penolakan parsial. |
| **10** | **SFA Offline Sync** | `NERP.Modules.SfaSync` | Sinkronisasi batch offline dari perangkat lapangan, deduplikasi *inbox event*, aturan *offline grace period* (>24 jam ditolak), antrean **Conflict Review** (non-LWW) untuk keputusan operator, dan pemantauan *Device Sync Health*. |
| **11** | **Indonesia Tax & Promotions** | `NERP.Modules.ComplianceAndPromotions` | Mesin pajak Indonesia berbasis tanggal berlaku (**PPN 11%**, **PPN 12% DPP Nilai Lain `11/12`**, **PPh 23**), validasi anti-duplikat **NSFP**, export **Coretax CSV & XML**, serta mesin promo (prioritas *non-stackable*, *Buy-X-Get-Y*, dan *hard Budget Cap*). |
| **12** | **Integrations & Executive BI** | `NERP.Modules.IntegrationsAndBi` | *Outbound Webhook* bertanda tangan **HMAC-SHA256** dengan *exponential backoff retry*, **Dead-Letter Queue (DLQ)** & *Replay*, *Idempotent Inbound Connector*, serta **Executive KPI Snapshot** lengkap dengan *Data Lineage SHA-256*. |

---

## 4. Pengalaman Aplikasi Desktop Windows (`NERP.Desktop.Wpf`)

Dirancang untuk kecepatan operasional kasir, admin gudang, staf keuangan, hingga direksi di Windows 10/11:
- **10 Modul Layar XAML Aktif**: `MasterData`, `Inventory`, `Procurement`, `SalesO2C`, `FinanceGL`, `IndonesiaTax`, `WMS`, `Distribution`, `SfaConflicts`, dan `ExecutiveBI`.
- **Multi-Tab Workspace & RBAC Sidebar**: Membuka banyak layar sekaligus dalam tab; menu otomatis menyesuaikan hak akses user.
- **Zero-GUID UX**: Dropdown pencarian otomatis untuk Produk, Customer, Supplier, Price List, dan Akun CoA — pengguna tidak perlu mengetik UUID/ID teknis.
- **USB HID Barcode Scanner Buffer**: Membedakan otomatis input cepat dari scanner barcode vs ketikan keyboard manual.
- **Cetak Dokumen Siap Pakai**: Pratinjau cetak **A4** dan **Half-A4** untuk Faktur Penjualan & Faktur Pajak.
- **Keamanan Klien**: Penyimpanan token terenkripsi Windows **DPAPI**, negosiasi versi server (`/api/v1/system/info`), banner *ProblemDetails* + `CorrelationId` untuk bantuan cepat, modal **Re-Login tanpa menutup tab kerja**, dan **Mandatory Reason Modal** untuk aksi sensitif.
- **First-Run Setup Wizard**: Membuat perusahaan & akun Admin pertama langsung dari GUI saat pertama kali dibuka.

---

## 5. Standar Keamanan & Integritas Data (Security by Design)

1. **Multi-Tenant Fail-Closed `FORCE ROW LEVEL SECURITY` (ADR-009)**
   - Seluruh tabel bisnis di 12 schema PostgreSQL 16 (termasuk `platform.module_documents` dan `platform.document_sequences`) mengaktifkan `ENABLE` + `FORCE ROW LEVEL SECURITY`.
   - User database aplikasi (`nerp_app`) berjalan dengan hak `NOSUPERUSER NOBYPASSRLS`. Tanpa konteks `app.current_tenant_id` yang sah dari JWT, database mengembalikan **0 baris** (*fail-closed*).
   - Header spoofing `X-Tenant-Id` ditolak dengan `403 Forbidden`.
2. **Integritas Finansial & Audit**
   - Seluruh nilai uang dan kuantitas menggunakan tipe `decimal` (`numeric(18,2)` / `numeric(9,4)` di PostgreSQL) — **nol penggunaan `float`/`double`**.
   - Trigger database PostgreSQL mencegah `UPDATE`/`DELETE` pada tabel *append-only* (`audit_logs`, `stock_ledger_entries`, `journal_entries`, `journal_lines`).
3. **Perlindungan API & Rahasia**
   - *Rate Limiting* aktif (`429 Too Many Requests` + `ProblemDetails` pada endpoint sensitif).
   - **Zero Hardcoded Secrets**: Secret JWT dan password database selalu disuntikkan melalui environment variable atau file rahasia mesin lokal yang dibuat acak per instalasi (`server-secrets.json`).

---

## 6. Fleksibilitas Deployment & Zero Vendor Lock-In

NERP Enterprise V3 mendukung **4 pola deployment** dari satu basis kode yang sama:

1. **All-in-One (1 PC Windows)**: Pelanggan cukup klik `Next → Finish` pada `NERP-Enterprise-V3-Setup.exe`. Installer otomatis mendaftarkan Windows Service `NerpV3Api`, membuat JWT secret acak 48-byte, dan membuka port LAN `:8080`.
2. **LAN Kantor (Multi-PC)**: 1 PC sebagai Server+Client, PC lainnya memilih mode **Client Saja**.
3. **Cloud VPS (Multi-Cabang via Internet)**: Menggunakan [`docker-compose.cloud.yml`](docker-compose.cloud.yml) + [`deploy/Caddyfile`](deploy/Caddyfile) yang hanya membuka port `80`/`443` (HTTPS otomatis TLS 1.3 + HSTS), sementara PostgreSQL `5432` dan API `8080` tertutup di jaringan internal.
4. **Cloud Managed PostgreSQL (Supabase, AWS RDS, Neon, Railway)**: Cukup jalankan satu file portabel [`deploy/nerp-v3-portable-bootstrap.sql`](deploy/nerp-v3-portable-bootstrap.sql) (1.590 baris, 13 migrasi) lalu isi `NERP_DB_CONNECTION_STRING` — seluruh **12/12 modul** otomatis aktif di **EF Core 8 + Npgsql**.

Untuk panduan langkah demi langkah setiap mode di atas, lihat [`INSTALLATION.md`](INSTALLATION.md).

---

## 7. Struktur Solution & Teknologi Inti

| Komponen | Teknologi | Jumlah / Detail |
| :--- | :--- | :--- |
| **Desktop Client** | C# WPF + MVVM (.NET 8) | `NERP.Desktop.Core` + `NERP.Desktop.Wpf` (10 Views XAML) |
| **Backend API & Worker** | ASP.NET Core 8 Minimal APIs + Worker | `NERP.Api` (>= 45 endpoint OpenAPI 3.0.3) + `NERP.Worker` |
| **Domain Modules** | C# .NET 8 Modular Monolith | 12 project `NERP.Modules.*` terisolasi penuh |
| **Persistence** | EF Core 8 + Npgsql + PostgreSQL 16 | `NERP.Persistence.Postgres` (12/12 repositori + RLS Interceptor) |
| **Shared & Testing** | C# .NET 8 | `NERP.Domain.Shared`, `NERP.BuildingBlocks.Application`, `NERP.Foundation.Checks` |
| **Packaging & Infra** | Inno Setup 6, Docker, Caddy | Self-contained `win-x64` `.exe` + SHA-256 + `docker-compose.cloud.yml` |

> **Catatan Koeksistensi Legacy (ADR-023)**: Modul Kotlin lama (`legacy-kotlin/nerp-*`) dipisahkan ke folder khusus `legacy-kotlin/` sebagai arsip referensi sesuai keputusan arsitektur [`ADR-023`](docs/adr/ADR-023-phase1-foundation-and-coexistence.md), sementara aplikasi mobile **NERP SFA Android (Kotlin Native)** aktif berada di `mobile/nerp-sfa-android/`.

---

## 8. Status Verifikasi Nyata & Transparansi Kesiapan

Kami menjaga transparansi penuh antara apa yang **sudah terverifikasi otomatis** dan apa yang **perlu dijalankan di mesin target**:

### Sudah Diverifikasi Nyata
- **82 / 82 Automated Checks Lulus** (`tests/NERP.Foundation.Checks`, **0 Warnings, 0 Errors**): mencakup isolasi arsitektur 12 modul, keamanan JWT/RBAC/RLS, seluruh alur transaksi P2P/O2C/Inventory/GL/WMS/Distribution/SFA/Tax/Promo/BI, UI Desktop ViewModel, First-Run Setup Lock, Cloud hardening, serta kontrak switch 12/12 modul EF Core/Npgsql.
- **Uji LIVE PostgreSQL 16 (`postgres:16-alpine`)**:
  - Seluruh 13 migrasi & `deploy/nerp-v3-portable-bootstrap.sql` dieksekusi dengan **0 error**.
  - Isolasi *fail-closed* RLS sebagai `nerp_app` (`NOSUPERUSER NOBYPASSRLS`) terbukti nyata (`OWN_TENANT_DOCS=1`, `OTHER_TENANT_DOCS=0`, `NO_TENANT_DOCS=0`).
  - Trigger *append-only* terbukti menolak `DELETE` dan drill backup/restore (`pg_dump` → `pg_restore`) selesai dalam ~4 detik.

### Langkah Final di Lingkungan Target Sebelum Go-Live Massal
1. **Build & Uji Fisik `.exe` di Mesin Windows 10/11**: Menjalankan `scripts/build-windows-installer.ps1` (yang sekaligus merestore paket NuGet `Npgsql.EntityFrameworkCore.PostgreSQL` secara online) dan menguji instalasi `.exe` langsung di Windows + uji cetak printer fisik / barcode scanner USB.
2. **UAT Pilot & Penandatanganan Sertifikat**: Mengisi [`docs/ops/WAVE_B_PILOT_UAT_CHECKLIST.md`](docs/ops/WAVE_B_PILOT_UAT_CHECKLIST.md) pada 1 cabang/pelanggan pilot dan (opsional) menambahkan sertifikat Authenticode (`NERP_CODESIGN_PFX`) agar bebas peringatan Windows SmartScreen.

---

## 9. Peta Dokumentasi Repository

| Dokumen | Kegunaan |
| :--- | :--- |
| [`INSTALLATION.md`](INSTALLATION.md) | Panduan instalasi lengkap end-to-end (Windows `.exe`, Supabase, PostgreSQL 16, Cloud VPS HTTPS, Developer Build, DR & Troubleshooting). |
| [`docs/ops/PORTABLE_POSTGRES_HOSTING_GUIDE.md`](docs/ops/PORTABLE_POSTGRES_HOSTING_GUIDE.md) | Panduan detail hosting database portabel (Supabase, AWS RDS, Neon, VPS, Windows). |
| [`docs/ops/WINDOWS_INSTALLER_GUIDE.md`](docs/ops/WINDOWS_INSTALLER_GUIDE.md) | Panduan packaging Inno Setup 6, Code Signing, dan checksum SHA-256. |
| [`docs/ops/OPERATIONAL_RUNBOOKS.md`](docs/ops/OPERATIONAL_RUNBOOKS.md) | Prosedur operasional harian, penanganan insiden, dan pemulihan bencana (DR). |
| [`docs/ops/SECURITY_REVIEW_AND_THREAT_MODEL.md`](docs/ops/SECURITY_REVIEW_AND_THREAT_MODEL.md) | Kajian keamanan STRIDE dan kontrol mitigasi. |
| [`docs/ops/WAVE_B_PILOT_UAT_CHECKLIST.md`](docs/ops/WAVE_B_PILOT_UAT_CHECKLIST.md) | Daftar periksa UAT Pilot sebelum rilis massal ke pelanggan. |
| [`docs/adr/`](docs/adr/) | 10 *Architecture Decision Records* (`ADR-009` s/d `ADR-026`) yang mengunci keputusan desain kritis. |
| [`docs/00-product-blueprint.md`](docs/00-product-blueprint.md) – [`docs/12-open-decisions-risk-register.md`](docs/12-open-decisions-risk-register.md) | Blueprint lengkap produk, domain, database, API, akuntansi/pajak, keamanan, UI/UX, dan DevOps. |
