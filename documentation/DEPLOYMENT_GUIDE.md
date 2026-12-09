# DEPLOYMENT GUIDE — NERP Enterprise (`v1.0.0`)

Panduan instalasi, konfigurasi produksi, packaging multi-OS, upgrade, backup/restore, dan prosedur rollback untuk **NERP Enterprise `v1.0.0`**.

---

## 1. Komponen Distribusi Produksi

| Komponen | Artefak Distribusi | Lingkungan Target |
|---|---|---|
| **Database** | PostgreSQL `16-alpine` (atau managed PostgreSQL 16+) | Linux Server / Docker / Managed DB |
| **Backend Server (`nerp-server`)** | Docker image (`nerp-server/Dockerfile`, non-root JRE 21) atau arsip `./gradlew :nerp-server:distTar` / `distZip` | Linux Server di belakang reverse proxy **HTTPS/TLS 1.3** |
| **Desktop Client (`nerp-desktop`)** | Installer native via Compose Gradle Plugin + JDK 21 `jpackage`:<br>• Windows: `.msi` / `.exe` (`:nerp-desktop:packageMsi`)<br>• Linux: `.deb` (`:nerp-desktop:packageDeb`)<br>• macOS: `.dmg` (`:nerp-desktop:packageDmg`) | Workstation Pengguna (Windows 10/11, Ubuntu/Debian, macOS) |

---

## 2. Konfigurasi Environment Wajib (`nerp-server`)

Gunakan template [.env.example](../.env.example). Seluruh secret **wajib** disuntikkan via *secret manager* (Vault / KMS / environment server) dan **dilarang** disimpan di dalam repository atau binary `nerp-desktop`.

| Variable | Wajib | Deskripsi | Catatan Produksi |
|---|---|---|---|
| `NERP_DB_URL` | Ya | JDBC URL PostgreSQL 16 | `jdbc:postgresql://db-host:5432/nerp?sslmode=require` |
| `NERP_DB_USER` | Ya | Role database aplikasi (pemilik skema Flyway) | `nerp_app` |
| `NERP_DB_PASSWORD` | Ya | Password database | Minimal 24 karakter acak |
| `NERP_DB_POOL_SIZE` | Opsional | Ukuran pool HikariCP (default `16`) | Rekomendasi produksi: `20`–`40` |
| `NERP_JWT_SECRET` | Ya | Secret penandatanganan HMAC JWT (min. 32 byte) | Minimal 64 karakter acak kriptografis |
| `NERP_JWT_ISSUER` | Opsional | Issuer JWT (default `nerp-server`) | Konsisten antar replika |
| `NERP_JWT_AUDIENCE` | Opsional | Audience JWT (default `nerp-desktop`) | Konsisten dengan client |
| `NERP_ACCESS_TTL_SEC` | Opsional | Masa berlaku access token detik (default `900`) | 15 menit |
| `NERP_REFRESH_TTL_DAYS` | Opsional | Masa berlaku refresh token hari (default `14`) | 7–14 hari |
| `NERP_LOGIN_RATE_LIMIT` | Opsional | Batas percobaan login/menit per IP (default `30`) | Sesuaikan beban NAT kantor |
| `NERP_SEED_ADMIN_PASSWORD` | Ya (init) | Password awal user `admin` saat DB kosong | Segera ganti setelah login pertama |
| `NERP_BACKUP_MASTER_KEY` | Ya | Kunci master enkripsi **AES-256-GCM** backup | Simpan salinan aman *offsite* (tanpa kunci ini backup tidak bisa didekripsi!) |
| `NERP_BACKUP_DIR` | Ya | Direktori penyimpanan file `.nerpbak.enc` | Mount volume persisten (`/var/lib/nerp/backups`) + replikasi offsite |
| `NERP_LICENSE_PUBLIC_KEY` | Ya | Kunci publik **Ed25519** (Base64 X.509) | Kunci privat Ed25519 hanya di server penerbit lisensi |

---

## 3. Deployment Server Produksi (Docker + TLS Reverse Proxy)

### A. Menjalankan Stack Server & PostgreSQL
```bash
cp .env.example .env
# Isi seluruh secret produksi pada .env
docker compose --profile app up -d --build

# Verifikasi kesehatan server & versi skema Flyway (harus status=UP, version=1.0.0, schemaVersion=007)
curl -fsS http://127.0.0.1:8080/api/v1/system/health
```

### B. Contoh Reverse Proxy HTTPS (Caddy / Nginx)
Backend Ktor berjalan pada port internal `8080`. Di produksi, wajib gunakan reverse proxy TLS 1.3:
```caddy
erp.perusahaan.co.id {
    reverse_proxy 127.0.0.1:8080
    header {
        Strict-Transport-Security "max-age=31536000; includeSubDomains"
        X-Content-Type-Options "nosniff"
        X-Frame-Options "DENY"
    }
}
```

---

## 4. Packaging & Distribusi Desktop Client (`jpackage` + CI/CD)

### Build Lokal
```bash
# 1. Pastikan seluruh 43 automated test lulus 100%
./gradlew check --no-daemon

# 2. Build runtime distributable (lintas OS saat ini)
./gradlew :nerp-desktop:createDistributable --no-daemon

# 3. Build installer spesifik platform (dijalankan di OS target atau GitHub Actions matrix)
./gradlew :nerp-desktop:packageMsi --no-daemon   # Windows MSI
./gradlew :nerp-desktop:packageDeb --no-daemon   # Linux DEB
./gradlew :nerp-desktop:packageDmg --no-daemon   # macOS DMG
```

### Otomatisasi GitHub Actions & Rilis Ber-Tag
Workflow [.github/workflows/ci-cd.yml](../.github/workflows/ci-cd.yml) otomatis:
1. Menjalankan `./gradlew check --no-daemon` terhadap **PostgreSQL 16 Testcontainers**.
2. Mempaketkan distribusi `nerp-server` (`.tar`, `.zip`, & `SHA256SUMS.txt`).
3. Mempaketkan installer desktop secara paralel di `windows-latest` (`.msi`), `ubuntu-latest` (`.deb`), dan `macos-latest` (`.dmg`).
4. Saat tag `v*` (mis. `v1.0.0`) di-push, seluruh artefak otomatis diterbitkan ke **GitHub Releases**.

> **Code Signing Produksi**: Sebelum distribusi massal ke workstation pengguna, tanda tangani `.msi` memakai sertifikat Authenticode (`signtool.exe`) dan `.dmg` dengan Apple Developer ID + `notarytool` agar terbebas dari peringatan SmartScreen/Gatekeeper.

---

## 5. Prosedur Upgrade & Compatibility Gate

1. **Pre-Upgrade Encrypted Backup**: Jalankan `POST /api/v1/admin/backups`, lalu `POST /api/v1/admin/backups/{id}/verify` dan `POST /api/v1/admin/backups/{id}/restore` dengan `dryRunOnly: true`.
2. **Deploy Server Baru**: Flyway menjalankan migrasi database secara otomatis dan atomik saat startup `nerp-server`.
3. **Verifikasi Compatibility Endpoint**:
   `GET https://erp.perusahaan.co.id/api/v1/system/compatibility?clientVersion=1.0.0`
4. Jika rilis baru mengubah kontrak minimum client, perbarui `min_supported_client_version` melalui `PUT /api/v1/admin/configs/min_supported_client_version`. Client lama otomatis menolak masuk mode transaksi dan meminta pembaruan.

---

## 6. Prosedur Disaster Recovery & Rollback

1. Hentikan instance `nerp-server` yang bermasalah (atau turunkan ke image versi sebelumnya jika rollback aplikasi).
2. Pastikan file backup `.nerpbak.enc` dan `NERP_BACKUP_MASTER_KEY` tersedia.
3. Jalankan verifikasi integritas (`POST /api/v1/admin/backups/{id}/verify`) — sistem memvalidasi **SHA-256 checksum** dan **AES-256-GCM auth tag** sebelum menyentuh tabel produksi.
4. Jalankan pemulihan ACID (`POST /api/v1/admin/backups/{id}/restore` dengan `confirmRestore: true`).
5. Verifikasi `GET /api/v1/system/health` serta cek keseimbangan **Trial Balance** & **Balance Sheet** sebelum membuka akses pengguna.

---

## 7. Panduan Penerbitan Lisensi untuk Developer (`nerp-license` CLI)

NERP menyediakan tool CLI mandiri pada modul `nerp-license` agar developer dapat membuat kunci master vendor dan menerbitkan token lisensi **Ed25519** bagi setiap klien secara aman.

### Langkah 1 — Buat Pasangan Kunci Master Vendor (1x di Mesin Developer)
```bash
./gradlew :nerp-license:run --args="keygen --out-dir ./vendor-keys"
```
- Simpan `./vendor-keys/vendor_private.key` (chmod `600`) secara rahasia di vault developer — **jangan pernah di-commit ke Git atau dikirim ke klien**.
- Salin nilai `NERP_LICENSE_PUBLIC_KEY` (dari `./vendor-keys/vendor_public.key`) ke file `.env` milik `nerp-server` klien.

### Langkah 2 — Terbitkan Token Lisensi untuk Klien Baru
```bash
./gradlew :nerp-license:run --args="issue --company 'PT Maju Distribusi' --branches 10 --users 50 --days 365 --key-file ./vendor-keys/vendor_private.key --out ./pt-maju.lic"
```
> Tambahkan `--hw <SHA256_FINGERPRINT>` (yang tampil pada layar **Administrasi Sistem → Konfigurasi & Sesi** milik klien atau lewat perintah `./gradlew :nerp-license:run --args="fingerprint"`) jika ingin mengunci lisensi ke satu perangkat fisik.

### Langkah 3 — Verifikasi Token Sebelum Dikirim ke Klien
```bash
./gradlew :nerp-license:run --args="verify --token-file ./pt-maju.lic --pub-file ./vendor-keys/vendor_public.key"
```

### Langkah 4 — Aktivasi & Penegakan Kuota di Klien
1. Admin klien membuka **Administrasi Sistem → Konfigurasi & Sesi → Lisensi Enterprise & Aktivasi (Ed25519)** di NERP Desktop, menempelkan `SIGNED_LICENSE_TOKEN`, lalu klik **Aktivasi Lisensi**.
2. Server otomatis menegakkan batas `maxBranches` (saat membuat cabang baru) dan `maxUsers` (saat membuat pengguna baru) dengan menolak `403 LICENSE_INVALID` jika kuota tercapai atau lisensi kedaluwarsa/dicabut.
3. Untuk mewajibkan lisensi aktif sejak hari pertama di produksi, atur `require_active_license=true` via `PUT /api/v1/admin/configs/require_active_license`.
