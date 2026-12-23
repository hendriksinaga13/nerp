# ADR-001: Pemilihan Database Access Layer (`jOOQ` + `Flyway` + `PostgreSQL 16`)

- **Status**: Accepted
- **Tanggal**: 2026-12-09
- **Konteks**: `NERP.txt` membuka pilihan antara **Exposed** atau **jOOQ** di atas PostgreSQL + HikariCP + Flyway. NERP membutuhkan query analitik ERP kompleks (CTE rekursif Chart of Accounts, window function Pareto & aging, upsert atomik `ON CONFLICT ... RETURNING`, `SELECT ... FOR UPDATE`, dan kontrol presisi penuh atas tipe `NUMERIC(19,4)`).

## Keputusan
Menggunakan **jOOQ (Open Source Edition untuk PostgreSQL)** di atas **HikariCP** dan **Flyway** sebagai *single source of truth* skema DDL.

## Alasan
1. **Ekspresivitas SQL Penuh**: jOOQ mendukung sintaks PostgreSQL native (`ON CONFLICT ... DO UPDATE ... RETURNING`, `FOR UPDATE SKIP LOCKED`, `JSONB`, CTE, window functions) tanpa *raw SQL string* rentan typo.
2. **Kontrol Transaksi & Presisi Finansial**: Tidak ada *lazy-loading N+1* atau *hidden dirty-checking* khas ORM yang berisiko di sistem akuntansi dan inventory ledger.
3. **Zero Build-Time Docker Coupling**: Definisi `Table`/`Field` jOOQ ditempatkan terstruktur di `infrastructure/persistence/Tables.kt` dan diverifikasi 100% terhadap migrasi Flyway nyata oleh **Testcontainers PostgreSQL 16** pada tahap `./gradlew test`.

## Konsekuensi
- Pengembang menulis query eksplisit dan sadar performa (sangat baik untuk ERP volume besar).
- Setiap migrasi Flyway baru wajib disertai pembaruan definisi tabel jOOQ dan integration test.
