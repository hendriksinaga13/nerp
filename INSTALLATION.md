# Panduan Instalasi Lengkap — NERP Enterprise V3

Dokumen ini adalah panduan instalasi end-to-end resmi untuk **NERP Enterprise V3** (C# WPF Desktop + ASP.NET Core 8 Modular Monolith + PostgreSQL 16 `FORCE ROW LEVEL SECURITY` + EF Core 8 / Npgsql).

---

## Daftar Isi

1. [Gambaran Arsitektur & Pilihan Mode Deployment](#1-gambaran-arsitektur--pilihan-mode-deployment)
2. [Prasyarat Sistem](#2-prasyarat-sistem)
3. [Skenario 1 — Instalasi Zero-Code di PC Pelanggan (Windows `.exe`)](#3-skenario-1--instalasi-zero-code-di-pc-pelanggan-windows-exe)
4. [Skenario 2 — Setup Database PostgreSQL 16 (Supabase, RDS, Neon, VPS, Docker)](#4-skenario-2--setup-database-postgresql-16-supabase-rds-neon-vps-docker)
5. [Skenario 3 — Deployment Server Cloud VPS (HTTPS Otomatis via Caddy + Docker)](#5-skenario-3--deployment-server-cloud-vps-https-otomatis-via-caddy--docker)
6. [Skenario 4 — Build Installer Windows (`.exe`) untuk Developer](#6-skenario-4--build-installer-windows-exe-untuk-developer)
7. [Skenario 5 — Backup, Restore & Migrasi Antar Hosting](#7-skenario-5--backup-restore--migrasi-antar-hosting)
8. [Daftar Environment Variables Penting](#8-daftar-environment-variables-penting)
9. [Verifikasi Kesehatan & Troubleshooting](#9-verifikasi-kesehatan--troubleshooting)

---

## 1. Gambaran Arsitektur & Pilihan Mode Deployment

NERP Enterprise V3 menggunakan arsitektur **Client-Server**:
- **Aplikasi Desktop Windows (`NERP.Desktop.Wpf`)** hanya bertindak sebagai **API Client** (tidak pernah mengakses database secara langsung).
- **Server API (`NERP.Api`)** mengelola autentikasi JWT, RBAC, validasi bisnis, dan penyimpanan data ke **PostgreSQL 16** melalui **EF Core 8 + Npgsql** dengan isolasi multi-tenant **fail-closed `FORCE ROW LEVEL SECURITY` (RLS)**.

Anda dapat memilih 4 pola instalasi sesuai kebutuhan pelanggan:

| Mode | Cocok Untuk | Yang Diinstal di PC Pelanggan | Database |
| :--- | :--- | :--- | :--- |
| **A. All-in-One (1 PC)** | Toko / UMKM 1 komputer | Installer `.exe` → pilih **Server + Client** | PostgreSQL 16 lokal atau Supabase |
| **B. LAN Kantor (Multi-PC)** | Kantor 2–50 PC satu jaringan | 1 PC pilih **Server + Client**, PC lain pilih **Client Saja** | PostgreSQL 16 lokal / server LAN |
| **C. Cloud VPS (Multi-Cabang)** | Banyak cabang via internet | Semua PC pilih **Client Saja** (URL Cloud pre-filled) | PostgreSQL 16 di Docker VPS |
| **D. Cloud Managed DB (Supabase / RDS / Neon)** | Tanpa kelola server DB sendiri | PC **Client Saja** → API di VPS/Cloud | Supabase / AWS RDS / Neon (SQL portabel) |

---

## 2. Prasyarat Sistem

### A. Untuk PC Pelanggan (End-User)
- **OS**: Windows 10 (64-bit) atau Windows 11 (64-bit).
- **RAM**: Minimal 4 GB (rekomendasi 8 GB untuk mode All-in-One).
- **Penyimpanan**: Minimal 500 MB ruang kosong.
- **Tanpa Prasyarat Tambahan**: Pelanggan **tidak perlu** menginstal .NET Runtime, Visual Studio, atau menjalankan perintah terminal apa pun karena installer `.exe` bersifat **self-contained (`win-x64`)**.

### B. Untuk Server Cloud / VPS (Linux)
- Ubuntu 22.04 / 24.04 LTS atau Debian 12 (minimal 2 vCPU, 2–4 GB RAM, 20 GB SSD).
- **Docker Engine** & **Docker Compose v2** (`docker compose version`).
- Domain/Subdomain yang sudah diarahkan (DNS `A Record`) ke IP publik VPS (untuk HTTPS otomatis).

### C. Untuk PC Developer (Build Installer `.exe`)
- Windows 10/11 64-bit.
- **.NET 8 SDK** (`dotnet --version` → `8.0.x`).
- **Inno Setup 6** (`ISCC.exe`, default di `C:\Program Files (x86)\Inno Setup 6\`).

---

## 3. Skenario 1 — Instalasi Zero-Code di PC Pelanggan (Windows `.exe`)

### Langkah 1 — Jalankan Installer
1. Klik dua kali file `NERP-Enterprise-V3-Setup-<versi>-win-x64.exe`.
2. Ikuti wizard **Next** sampai layar **Select Components**.

### Langkah 2 — Pilih Mode Instalasi
- **Mode 1: All-in-One (PC Server Utama / 1 PC)**
  - Centang komponen **Client Desktop** dan **Local API Server (`NerpV3Api`)**.
  - Installer otomatis:
    1. Mendaftarkan Windows Service **`NerpV3Api`** (`installer/windows/install-local-api-service.ps1`).
    2. Membuat secret JWT acak 48-byte unik per mesin di `%ProgramData%\NERP.Enterprise.V3\server-secrets.json` (tanpa password hardcoded).
    3. Membuka aturan Windows Firewall lokal untuk port **`8080`** agar PC lain di jaringan LAN bisa terhubung.
    4. Menyimpan URL server default ke `%LocalAppData%\NERP.Enterprise.V3\client-config.json`.
- **Mode 2: Client Saja (PC Kasir / Admin / Gudang / Cabang)**
  - Pilih hanya **Client Desktop**.
  - Masukkan alamat Server API (contoh: `http://192.168.1.10:8080` untuk LAN, atau `https://api.nerp-anda.com` untuk Cloud — jika installer sudah di-build dengan `-DefaultServerUrl`, kolom ini otomatis terisi).

### Langkah 3 — First-Run Setup Wizard (Hanya Sekali di Awal)
1. Buka aplikasi **NERP Enterprise V3** dari Shortcut Desktop / Start Menu.
2. Pada server yang masih baru (`GET /api/v1/setup/status` → `isInitialized: false`), layar **First-Run Setup Wizard** akan tampil otomatis.
3. Isi data perusahaan & akun Admin pertama:
   - **Kode Perusahaan (Tenant Code)**: misal `PTMAJU`
   - **Nama Perusahaan**: misal `PT Maju Bersama`
   - **Username Admin**: misal `admin`
   - **Email Admin**: misal `admin@perusahaan.com`
   - **Password Admin**: minimal 12 karakter (kombinasi huruf besar, kecil, angka, simbol)
4. Klik **Selesaikan Setup**.
   - Endpoint `POST /api/v1/setup/bootstrap` membuat Tenant & Admin pertama lalu **mengunci diri secara permanen** (panggilan ulang akan selalu ditolak dengan `409 Conflict`).
5. Anda langsung diarahkan ke layar **Login** dengan Tenant Code & Username sudah terisi — masukkan password lalu klik **Login**.

---

## 4. Skenario 2 — Setup Database PostgreSQL 16 (Supabase, RDS, Neon, VPS, Docker)

File SQL [`deploy/nerp-v3-portable-bootstrap.sql`](deploy/nerp-v3-portable-bootstrap.sql) (**1.590 baris, 13 migrasi, 12 schema**) 100% **vendor-neutral PostgreSQL 16** tanpa ketergantungan ekstensi khusus penyedia cloud. Anda bisa pindah hosting kapan saja tanpa mengubah kode.

### Opsi 2A — Menggunakan Supabase (Cloud Managed PostgreSQL)
1. Buat project baru di [Supabase](https://supabase.com/) (pilih region terdekat, misal `Southeast Asia (Singapore)`).
2. Buka menu **SQL Editor** → **New query**.
3. Copy-paste seluruh isi file [`deploy/nerp-v3-portable-bootstrap.sql`](deploy/nerp-v3-portable-bootstrap.sql) lalu klik **Run**.
4. Jalankan perintah berikut di SQL Editor untuk membuat role runtime **least-privilege** (wajib `NOSUPERUSER NOBYPASSRLS` agar Row-Level Security aktif penuh):
   ```sql
   CREATE ROLE nerp_app LOGIN PASSWORD 'GANTI_PASSWORD_KUAT_MIN_32_KARAKTER' NOSUPERUSER NOBYPASSRLS;
   GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
   GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
   ALTER DEFAULT PRIVILEGES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi
       GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO nerp_app;
   ```
5. Ambil Host & Port PostgreSQL dari **Project Settings → Database** (gunakan **Session Pooler** atau **Direct Connection** IPv4/IPv6 yang didukung server Anda).
6. Format `NERP_DB_CONNECTION_STRING` untuk Supabase:
   ```text
   Host=db.<PROJECT-REF>.supabase.co;Port=5432;Database=postgres;Username=nerp_app;Password=GANTI_PASSWORD_KUAT_MIN_32_KARAKTER;SSL Mode=Require;Trust Server Certificate=true
   ```

### Opsi 2B — PostgreSQL 16 di VPS Linux / AWS RDS / Neon / Railway / Windows
Jalankan via CLI `psql`:
```bash
psql "$ADMIN_DATABASE_URL" -v ON_ERROR_STOP=1 -f deploy/nerp-v3-portable-bootstrap.sql
```
Lalu jalankan blok `CREATE ROLE nerp_app ... GRANT ...` seperti pada Opsi 2A di atas.

### Opsi 2C — Docker Zero-Touch (Otomatis 100%)
Jika memakai `docker-compose.prod.yml` atau `docker-compose.cloud.yml`, folder `scripts/postgres-init/` otomatis menjalankan:
1. `00_create_nerp_app_role.sh` — membuat role `nerp_app` (`NOSUPERUSER NOBYPASSRLS`).
2. `01_apply_all_migrations.sh` — menerapkan seluruh 13 migrasi SQL & memberikan hak akses ke `nerp_app`.

### Aktivasi Switch Otomatis InMemory → EF Core 8 + Npgsql (12/12 Modul)
Secara default, `NERP.Api` langsung mengaktifkan **EF Core 8 + Npgsql** untuk **seluruh 12 modul** begitu environment variable `NERP_DB_CONNECTION_STRING` (atau `Nerp__Database__ConnectionString`) terisi.
- Cek status aktif di endpoint `GET /api/v1/system/info` → pastikan field `persistenceMode` bernilai `"Postgres (EF Core 8 / Npgsql + RLS)"`.
- Jika `NERP_DB_CONNECTION_STRING` kosong (misal untuk demo cepat atau unit test offline), server otomatis fallback ke mode `InMemory`.

---

## 5. Skenario 3 — Deployment Server Cloud VPS (HTTPS Otomatis via Caddy + Docker)

Stack Cloud ([`docker-compose.cloud.yml`](docker-compose.cloud.yml)) dirancang dengan keamanan produksi:
- Hanya port **`80`** dan **`443`** yang terbuka ke publik (melalui **Caddy** dengan sertifikat Let's Encrypt otomatis + TLS 1.3 + header HSTS).
- **PostgreSQL 16 (`5432`)** dan **API (`8080`)** bersifat **internal-only** (tidak terekspos ke internet).

### Langkah Deployment di VPS Linux
1. **Clone repository & siapkan file environment**:
   ```bash
   git clone https://github.com/hendriksinaga13/nerp.git
   cd nerp
   cp deploy/.env.prod.example deploy/.env.prod
   ```
2. **Generate secret acak & isi `deploy/.env.prod`** (JANGAN pernah commit file ini ke Git):
   ```bash
   # Generate JWT secret 48-byte (Base64):
   openssl rand -base64 48
   ```
   Edit `deploy/.env.prod`:
   ```env
   NERP_DB_NAME=nerp_v3
   NERP_DB_ADMIN_USER=nerp_admin
   NERP_DB_ADMIN_PASSWORD=<PASSWORD_ADMIN_KUAT_32_KARAKTER>
   NERP_DB_APP_USER=nerp_app
   NERP_DB_APP_PASSWORD=<PASSWORD_APP_KUAT_32_KARAKTER>
   NERP_JWT_SECRET=<HASIL_OPENSSL_RAND_BASE64_48>
   NERP_API_DOMAIN=api.nerp-anda.com
   ```
3. **Pastikan DNS & Firewall VPS**:
   - Arahkan DNS `A Record` untuk `api.nerp-anda.com` ke IP publik VPS.
   - Buka hanya port `22` (SSH), `80` (HTTP redirect), dan `443` (HTTPS):
     ```bash
     sudo ufw allow 22/tcp
     sudo ufw allow 80/tcp
     sudo ufw allow 443/tcp
     sudo ufw enable
     ```
4. **Jalankan stack Cloud**:
   ```bash
   docker compose --env-file deploy/.env.prod -f docker-compose.cloud.yml up -d --build
   ```
5. **Verifikasi server Cloud sudah hidup & HTTPS aktif**:
   ```bash
   curl -fsS https://api.nerp-anda.com/ready
   curl -fsS https://api.nerp-anda.com/api/v1/system/info
   ```

---

## 6. Skenario 4 — Build Installer Windows (`.exe`) untuk Developer

Jalankan PowerShell di PC Windows yang sudah terpasang **.NET 8 SDK** dan **Inno Setup 6**.

### A. Build Standar (All-in-One / LAN, Default `http://localhost:8080`)
```powershell
.\scripts\build-windows-installer.ps1 -Version "3.0.0"
```

### B. Build Khusus Cloud (URL Server Pelanggan Otomatis Terisi)
```powershell
.\scripts\build-windows-installer.ps1 `
    -Version "3.0.0" `
    -DefaultServerUrl "https://api.nerp-anda.com"
```

### C. Opsional: Code Signing Authenticode (Menghilangkan Peringatan SmartScreen)
```powershell
$env:NERP_CODESIGN_PFX = "C:\certs\nerp-codesign.pfx"
$env:NERP_CODESIGN_PASSWORD = "<PASSWORD_PFX>"
.\scripts\build-windows-installer.ps1 -Version "3.0.0" -DefaultServerUrl "https://api.nerp-anda.com"
```

### Output Build
Hasil installer tersimpan di folder `artifacts\installer\`:
- `NERP-Enterprise-V3-Setup-<versi>-win-x64.exe`
- `NERP-Enterprise-V3-Setup-<versi>-win-x64.exe.sha256` (checksum SHA-256 untuk verifikasi integritas)

---

## 7. Skenario 5 — Backup, Restore & Migrasi Antar Hosting

Karena seluruh data berada di PostgreSQL 16 standar, Anda dapat melakukan backup atau pindah hosting (misal dari **Supabase → VPS Docker** atau **VPS → AWS RDS**) dalam 2 langkah:

### Backup (Export)
```bash
pg_dump "$SOURCE_ADMIN_DATABASE_URL" --format=custom --no-owner --no-acl -f nerp_backup_$(date +%Y%m%d_%H%M%S).dump
```

### Restore (Import ke Server Tujuan)
```bash
# 1. Pastikan schema sudah dibuat di server tujuan:
psql "$TARGET_ADMIN_DATABASE_URL" -v ON_ERROR_STOP=1 -f deploy/nerp-v3-portable-bootstrap.sql

# 2. Restore data:
pg_restore --dbname="$TARGET_ADMIN_DATABASE_URL" --data-only --disable-triggers nerp_backup_YYYYMMDD_HHMMSS.dump
```

Untuk uji Disaster Recovery otomatis lokal di Docker, jalankan:
```bash
bash scripts/verify-postgres-and-dr-drill.sh
```

---

## 8. Daftar Environment Variables Penting

| Variable | Wajib di Produksi? | Keterangan |
| :--- | :---: | :--- |
| `NERP_DB_CONNECTION_STRING` | **Ya** | Connection string Npgsql PostgreSQL 16 (mengaktifkan EF Core 8 + Npgsql untuk 12/12 modul) |
| `Nerp__Security__JwtSecret` (atau `NERP_JWT_SECRET` di Docker) | **Ya** | Secret penandatanganan JWT minimal 48 byte acak (jangan pernah di-commit) |
| `Nerp__Security__OperatorApiKey` | Opsional | Kunci operator untuk provisioning multi-tenant via `/api/v1/platform/tenants` |
| `NERP_API_DOMAIN` | Ya (Cloud) | Domain publik untuk HTTPS otomatis Caddy (`docker-compose.cloud.yml`) |
| `Nerp__Security__SensitiveRateLimitPerMinute` | Opsional | Batas rate-limit endpoint sensitif (login/refresh) per menit (default produksi aktif) |
| `ASPNETCORE_URLS` | Opsional | Alamat bind HTTP server (default Docker `http://+:8080`) |

---

## 9. Verifikasi Kesehatan & Troubleshooting

### Endpoint Diagnostik Bawaan
| Endpoint | Fungsi |
| :--- | :--- |
| `GET /live` | Cek proses server hidup (*liveness probe*) |
| `GET /ready` | Cek kesiapan server (*readiness probe*, dipakai tombol **Test Connection** di Desktop) |
| `GET /health` | Status kesehatan menyeluruh |
| `GET /api/v1/system/info` | Versi server (`3.0.0-rc.1`), mode persistensi (`Postgres` vs `InMemory`), kapabilitas |
| `GET /openapi/v1.json` | Spesifikasi dinamis OpenAPI 3.0.3 seluruh endpoint API |

### Troubleshooting Umum

1. **PC Client di LAN tidak bisa terhubung ke PC Server (`http://<IP-SERVER>:8080`)**
   - Pastikan service **`NerpV3Api`** berstatus *Running* di `services.msc` pada PC Server.
   - Pastikan jaringan Windows di PC Server disetel ke **Private Network** dan port TCP `8080` diizinkan di Windows Defender Firewall.
   - Uji dari browser PC Client: buka `http://<IP-SERVER>:8080/ready`.

2. **Error `409 Conflict` saat mengakses `/api/v1/setup/bootstrap`**
   - Ini adalah perilaku keamanan normal: First-Run Setup Wizard otomatis terkunci permanen setelah Tenant & Admin pertama selesai dibuat. Gunakan layar **Login** untuk masuk, atau gunakan akun Operator/Admin untuk menambah user baru.

3. **Data kosong saat query langsung ke PostgreSQL menggunakan user `nerp_app`**
   - Ini bukti bahwa **fail-closed `FORCE ROW LEVEL SECURITY` bekerja dengan benar**. Setiap query harus menetapkan konteks tenant terlebih dahulu:
     ```sql
     SELECT set_config('app.current_tenant_id', '<TENANT_UUID>', false);
     ```
   - Pada aplikasi `NERP.Api`, hal ini dijalankan otomatis oleh `TenantRlsConnectionInterceptor` berdasarkan JWT user yang login.

4. **Build offline tanpa akses internet (`api.nuget.org`) gagal restore Npgsql**
   - Untuk kompilasi offline di lingkungan tanpa internet, gunakan flag override:
     ```bash
     dotnet build NERP.sln -c Release -p:UsePostgresPersistence=false
     ```
   - Pada mesin online (Windows PC / Docker / VPS), biarkan default (`UsePostgresPersistence=true`) agar EF Core 8 + Npgsql otomatis terpasang.

5. **Melihat Referensi Dokumentasi Operasional Lainnya**
   - [`docs/ops/PORTABLE_POSTGRES_HOSTING_GUIDE.md`](docs/ops/PORTABLE_POSTGRES_HOSTING_GUIDE.md) — Panduan detail Supabase, AWS RDS, Neon & VPS.
   - [`docs/ops/WINDOWS_INSTALLER_GUIDE.md`](docs/ops/WINDOWS_INSTALLER_GUIDE.md) — Panduan detail packaging Inno Setup & Code Signing.
   - [`docs/ops/WAVE_B_PILOT_UAT_CHECKLIST.md`](docs/ops/WAVE_B_PILOT_UAT_CHECKLIST.md) — Checklist UAT Pilot sebelum go-live pelanggan.
