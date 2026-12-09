# NERP — Naga Enterprise Resource Planning System

**NERP** adalah aplikasi ERP desktop kelas enterprise berbasis **Kotlin + Compose Multiplatform Desktop + Ktor Server + PostgreSQL** yang dirancang untuk perusahaan distribusi multi-cabang dan multi-gudang dengan integritas transaksi, akuntansi *double-entry*, kontrol persediaan berbasis *inventory ledger*, keamanan berlapis, dan dukungan operasional offline terkontrol.

## Arsitektur Utama

```text
Desktop Client (Compose Multiplatform JVM + SQLDelight)
        │  HTTPS REST API (/api/v1) + JWT + Idempotency-Key
        ▼
Backend API Server (Ktor Server + jOOQ + HikariCP + Flyway + Quartz)
        │  ACID Transactions + Row-Level Locking
        ▼
PostgreSQL 16 Database
```

Aplikasi desktop **tidak pernah** mengakses database produksi secara langsung.

## Struktur Proyek Modular

| Modul | Tanggung Jawab |
|---|---|
| `nerp-shared` | Kontrak DTO API, `Money` (`BigDecimal`), validasi domain bersama, enum granular `Permission`, state machine dokumen |
| `nerp-server` | REST API v1 Ktor Server, Clean Architecture (`domain`/`application`/`infrastructure`/`presentation`), Flyway, jOOQ, Argon2id, JWT rotation, RBAC, Audit Log, Quartz |
| `nerp-desktop` | Aplikasi Desktop Compose Multiplatform (Windows MSI/EXE, Linux DEB, macOS DMG), Design System NERP (`NerpTheme`, `NerpButtons`, `NerpLoading`, `NerpIcons`), Decompose navigation, Ktor Client, SQLDelight cache |
| `nerp-license` | Modul lisensi asimetris **Ed25519** + OSHI hardware fingerprinting (aktivasi, grace period, pencabutan) |
| `nerp-testing` | Harness pengujian otomatis berbasis **Kotest + MockK + Testcontainers PostgreSQL 16** |
| `documentation` | Blueprint sistem, skema database, spesifikasi API, workflow bisnis, kebijakan keamanan, panduan deploy/testing, dan ADR |

## Menjalankan Proyek (Pengembangan Lokal)

### Prasyarat
- JDK 21 (OpenJDK 21+)
- Docker (untuk PostgreSQL 16 lokal & Testcontainers)

### 1. Jalankan PostgreSQL Lokal
```bash
docker compose up -d postgres
```

### 2. Build & Jalankan Seluruh Automated Test (Termasuk Testcontainers PostgreSQL)
```bash
./gradlew check
```

### 3. Jalankan Backend Server (`nerp-server`)
```bash
./gradlew :nerp-server:run
```
Health check: `GET http://localhost:8080/api/v1/system/health`

### 4. Jalankan Desktop Client (`nerp-desktop`)
```bash
./gradlew :nerp-desktop:run
```

## Dokumentasi Lengkap

Lihat indeks dokumentasi di [documentation/README.md](documentation/README.md).
