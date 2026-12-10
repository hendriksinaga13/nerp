# Panduan Deployment Docker NERP (Pola Modular `frappe_docker`)

NERP mendukung dua pola instalasi berbasis Docker Compose tanpa perlu instalasi manual PostgreSQL maupun Java SDK:

## 1. Mode 1-Klik Lokal (PC Pelanggan)

Cocok untuk toko/kantor 1 PC atau uji coba cepat. Menggunakan `pwd.yml`:

- **Via Aplikasi Desktop NERP**: Buka NERP Desktop → klik **Docker Lokal 1-Klik** di layar Splash/Login (atau di menu **Administrasi Sistem → Kesehatan Server**).
- **Via Terminal**:
  - Windows PowerShell: `.\deploy\scripts\nerp-up.ps1 -Mode local -Build`
  - Linux / macOS: `./deploy/scripts/nerp-up.sh local --build`
  - Langsung: `docker compose -f pwd.yml up -d --build`

Akses API default: `http://localhost:8080`

## 2. Mode Produksi LAN Kantor (Multi-PC Desktop)

1. Salin `.env.example` menjadi `.env` dan isi seluruh nilai rahasia (`NERP_DB_PASSWORD`, `NERP_JWT_SECRET`, `NERP_BACKUP_MASTER_KEY`, `NERP_LICENSE_PUBLIC_KEY`).
2. Jalankan stack LAN + Backup otomatis harian + Bind-Mount data:
   ```bash
   ./deploy/scripts/nerp-up.sh lan --backup-cron --bind-mount --build
   ```
3. Pada setiap PC karyawan, buka **NERP Desktop → Atur Server → Mode LAN** dan masukkan `http://<IP-SERVER-LAN>:8080`.

## 3. Mode Produksi VPS + HTTPS Otomatis (Traefik v3 + Let's Encrypt)

1. Arahkan DNS A-Record domain (mis. `erp.perusahaan.co.id`) ke IP publik VPS dan buka port `80` serta `443`.
2. Set `NERP_DOMAIN` dan `NERP_ACME_EMAIL` pada `.env`.
3. (Disarankan) Buat 3 file rahasia Docker Secrets di `deploy/secrets/` (`db_password.txt`, `jwt_secret.txt`, `backup_master_key.txt`) dengan izin `chmod 600`.
4. Jalankan produksi penuh:
   ```bash
   ./deploy/scripts/nerp-up.sh vps --backup-cron --bind-mount --secrets --migrate --build
   ```
5. Pada NERP Desktop, pilih **Mode VPS HTTPS** dan masukkan `https://erp.perusahaan.co.id`.

## CLI Utility di dalam Container `nerp-server`

- **Migrasi Skema Saja**: `/opt/nerp/bin/nerp-server --migrate-only`
- **Backup Terenkripsi AES-256-GCM Seketika**: `/opt/nerp/bin/nerp-server --backup-now`
