# DEPLOYMENT GUIDE — NERP Enterprise

## 1. Komponen Distribusi

- **Backend Server (`nerp-server`)**: Fat JAR / Docker container (`eclipse-temurin:21-jre`) di belakang reverse proxy TLS (Nginx/Caddy/Traefik), terhubung ke PostgreSQL 16.
- **Desktop Client (`nerp-desktop`)**: Installer native via Compose Gradle Plugin + `jpackage`:
  - **Windows (Utama)**: `.msi` / `.exe` (`./gradlew :nerp-desktop:packageMsi` pada runner Windows)
  - **Linux**: `.deb` (`./gradlew :nerp-desktop:packageDeb` pada runner Linux)
  - **macOS**: `.dmg` (`./gradlew :nerp-desktop:packageDmg` pada runner macOS)

## 2. Konfigurasi Environment Wajib (`nerp-server`)

| Variable | Deskripsi | Contoh / Catatan |
|---|---|---|
| `NERP_DB_URL` | JDBC URL PostgreSQL | `jdbc:postgresql://localhost:5432/nerp` |
| `NERP_DB_USER` | Username DB | `nerp_app` |
| `NERP_DB_PASSWORD` | Password DB | Wajib via secret manager di produksi |
| `NERP_JWT_SECRET` | Secret signing JWT (min. 32 byte) | Wajib acak kuat di produksi |
| `NERP_JWT_ISSUER` | Issuer JWT | `nerp-server` |
| `NERP_JWT_AUDIENCE` | Audience JWT | `nerp-desktop` |
| `NERP_SERVER_PORT` | Port HTTP internal | `8080` |
| `NERP_SEED_ADMIN_PASSWORD` | Password awal SuperAdmin (hanya jika DB baru) | Segera ganti setelah login pertama |

## 3. Update & Compatibility Check

Sebelum instalasi update desktop maupun saat aplikasi dimulai, Desktop Client memanggil:
`GET /api/v1/system/compatibility?clientVersion=<version>`

Server membandingkan versi client terhadap `minSupportedClientVersion`, versi API, dan versi migrasi Flyway aktif. Jika tidak kompatibel, client menolak masuk mode transaksi dan mengarahkan pengguna ke paket pembaruan resmi terverifikasi (signed).

## 4. Strategi Backup, Verifikasi, & Rollback

1. Sebelum upgrade server + migrasi Flyway baru, jalankan backup terenkripsi + verifikasi checksum SHA-256.
2. Uji restore backup pada staging/test container.
3. Jika upgrade gagal, hentikan container versi baru, pulihkan snapshot PostgreSQL terverifikasi, dan jalankan image server versi sebelumnya.
