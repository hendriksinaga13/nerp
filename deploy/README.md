# Panduan Deployment Docker — NERP Enterprise V3 (.NET 8 + PostgreSQL 16)

NERP Enterprise V3 menggunakan arsitektur **Modular Monolith .NET 8 (`NERP.Api` + `NERP.Worker`)**, **PostgreSQL 16 (12 skema relasional + `FORCE ROW LEVEL SECURITY`)**, dan reverse proxy **Caddy 2** (TLS 1.3 Let's Encrypt otomatis).

> **Penting (Keamanan Produksi):**
> - Seluruh kredensial database dikirim lewat variabel diskrit (`NERP_DB_HOST`, `NERP_DB_PORT`, `NERP_DB_NAME`, `NERP_DB_USER`, `NERP_DB_PASSWORD`) yang dirakit aman melalui `NpgsqlConnectionStringBuilder` (anti connection-string injection).
> - Port PostgreSQL terikat ke loopback `127.0.0.1:5432` (tidak terekspos ke internet publik).
> - Container `wal-init` menyiapkan direktori WAL archive dengan kepemilikan `postgres:postgres` (`0700`) dan `archive_command` atomik (`tmp + mv`) untuk Point-in-Time Recovery (PITR).
> - Role aplikasi `nerp_app` bersifat `NOSUPERUSER NOBYPASSRLS` dan tidak memiliki hak `UPDATE`/`DELETE` pada tabel append-only (`platform.audit_logs`, `inventory.stock_ledger_entries`, `finance.journal_entries`, `finance.journal_lines`).

---

## 1. Persiapan Rahasia Lingkungan

Salin template environment dan isi rahasia unik produksi (minimal 32 karakter acak untuk `NERP_JWT_SECRET`):

```bash
cp deploy/.env.prod.example deploy/.env.prod
chmod 600 deploy/.env.prod
```

Jangan pernah menaruh `deploy/.env.prod` ke dalam Git (sudah diblokir di `.gitignore`).

---

## 2. Mode Produksi LAN / On-Premise (`docker-compose.prod.yml`)

Cocok untuk server kantor / LAN multi-PC Windows Desktop WPF + Android SFA:

- **Linux / macOS:**
  ```bash
  ./deploy/scripts/nerp-up.sh prod --build
  ```
- **Linux / macOS dengan backup logis harian & bind-mount data lokal:**
  ```bash
  ./deploy/scripts/nerp-up.sh prod --backup-cron --bind-mount --build
  ```
- **Windows PowerShell:**
  ```powershell
  .\deploy\scripts\nerp-up.ps1 -Mode prod -Build
  ```

Verifikasi kesiapan:
- Liveness: `curl http://localhost:8080/health`
- Readiness (verifikasi koneksi live PostgreSQL 16): `curl http://localhost:8080/ready`
- Info runtime & versi (`3.1.1`): `curl http://localhost:8080/api/v1/system/info`

Pada PC karyawan, instal **NERP Enterprise V3 Setup (.exe)** mode **Client Saja** dan arahkan Server URL ke `http://<IP-SERVER-LAN>:8080`.

---

## 3. Mode Cloud / VPS + HTTPS Otomatis (`docker-compose.cloud.yml` + `deploy/Caddyfile`)

Cocok untuk deployment publik VPS / Cloud dengan TLS 1.3 otomatis:

1. Arahkan DNS A-Record domain API (mis. `api.perusahaan.co.id`) ke IP publik VPS dan buka port `80` serta `443`.
2. Pastikan `NERP_API_DOMAIN=api.perusahaan.co.id` terisi pada `deploy/.env.prod`.
3. Jalankan stack cloud:
   ```bash
   ./deploy/scripts/nerp-up.sh cloud --backup-cron --build
   ```
4. Pada aplikasi **NERP Desktop WPF** dan **NERP SFA Android**, arahkan Server URL ke `https://api.perusahaan.co.id`.

> **Catatan HSTS (`deploy/Caddyfile`):** Header `Strict-Transport-Security` secara default menggunakan `max-age=31536000; includeSubDomains` **tanpa** `; preload`. Tambahkan `; preload` hanya jika Anda yakin seluruh subdomain di bawah apex domain Anda secara permanen melayani HTTPS yang valid.

---

## 4. Database Managed Cloud (Supabase / AWS RDS / Neon / Railway)

Untuk database PostgreSQL 16 eksternal tanpa Docker database:

1. Jalankan 1 file bootstrap SQL portabel yang idempoten (12 skema, 16 migrasi, `FORCE RLS`):
   ```bash
   psql "$ADMIN_DATABASE_URL" -v ON_ERROR_STOP=1 -f deploy/nerp-v3-portable-bootstrap.sql
   ```
2. Buat role aplikasi `nerp_app` (`NOSUPERUSER NOBYPASSRLS`) mengikuti instruksi header di [`deploy/nerp-v3-portable-bootstrap.sql`](nerp-v3-portable-bootstrap.sql).
3. Arahkan variabel `NERP_DB_HOST`, `NERP_DB_PORT`, `NERP_DB_NAME`, `NERP_DB_USER`, `NERP_DB_PASSWORD`, dan `NERP_DB_SSLMODE=Require` ke layanan `NERP.Api` dan `NERP.Worker`.

---

## 5. Verifikasi Migrasi, RLS & DR Drill Lokal

Jalankan verifikasi penuh 16 migrasi, idempotensi, isolasi RLS fail-closed, append-only REVOKE, dan Backup/Restore DR drill terhadap container PostgreSQL 16 sungguhan:

```bash
bash scripts/verify-postgres-and-dr-drill.sh
```
