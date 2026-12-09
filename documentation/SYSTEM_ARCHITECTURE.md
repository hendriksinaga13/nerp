# SYSTEM ARCHITECTURE — NERP Enterprise

## 1. Gambaran Arsitektur 3-Lapis

NERP menerapkan arsitektur **3-Tier Modular Monolith (Server) + Rich Desktop Client**:

```mermaid
flowchart LR
    subgraph Desktop["nerp-desktop (Compose Multiplatform JVM 21)"]
        UI["Presentation (Compose M3 + NerpTheme)"]
        NAV["Navigation (Decompose Stack & Tabs)"]
        APP_C["Application (Stores / Sync Engine)"]
        LOCAL[("SQLDelight / SQLite")]
        NET["Ktor Client + JWT Interceptor"]
        UI --> NAV --> APP_C
        APP_C --> LOCAL
        APP_C --> NET
    end

    subgraph Server["nerp-server (Ktor Server JVM 21)"]
        EDGE["HTTP Pipeline (RateLimit, CORS/TLS, Auth JWT, RBAC, Idempotency, StatusPages)"]
        ROUTES["REST API v1 Routes"]
        SVC["Application Services (Tx Boundary, Approval, Audit, Auto-Journal)"]
        DOM["Domain Core (Money, StateMachine, Policies)"]
        REPO["Infrastructure (jOOQ + HikariCP + Flyway + Argon2id + Quartz)"]
        EDGE --> ROUTES --> SVC --> DOM
        SVC --> REPO
    end

    subgraph Licensing["nerp-license"]
        LIC["Ed25519 Signer/Verifier + OSHI Hardware Fingerprint"]
    end

    subgraph DB["PostgreSQL 16"]
        PG[("Primary ACID Database")]
    end

    NET -->|"HTTPS JSON /api/v1"| EDGE
    REPO --> PG
    Server --> Licensing
    Desktop -->|"Public Key Verify Only"| Licensing
```

## 2. Prinsip Arsitektur Wajib

1. **Zero Direct DB Access from Desktop**: `nerp-desktop` hanya berkomunikasi melalui REST API `/api/v1`. Kredensial database, JWT signing secret, dan Ed25519 private key hanya hidup di `nerp-server` / secret manager.
2. **Clean Architecture & Dependency Inversion**:
   - `domain`: Entitas murni, *value objects* (`Money`, `Quantity`), kebijakan domain, interface repository. Tidak bergantung pada Ktor atau jOOQ.
   - `application`: Use case, orkestrasi transaksi DB, *workflow approval*, *audit logging*, dan *auto-journaling*.
   - `infrastructure`: Implementasi jOOQ repository, migrasi Flyway, Argon2id, JWT, Quartz job, penyimpanan backup terenkripsi.
   - `presentation`: Routing Ktor v1, validasi request, konversi DTO, exception mapping terpusat.
3. **Zero Circular Dependency**:
   - `nerp-shared` tidak bergantung pada modul internal lain.
   - `nerp-license` hanya bergantung pada `nerp-shared` (opsional) dan library kriptografi/OSHI.
   - `nerp-server` bergantung pada `nerp-shared` dan `nerp-license`.
   - `nerp-desktop` bergantung pada `nerp-shared` dan `nerp-license` (verifier only).
   - `nerp-testing` mengorkestrasi integration & E2E tests terhadap semua modul.
4. **Financial Accuracy**: Seluruh perhitungan uang menggunakan `BigDecimal` (`Money` di `nerp-shared`, skala internal 4 desimal `NUMERIC(19,4)`, pembulatan `RoundingMode.HALF_UP`). Penggunaan `Double`/`Float` untuk nilai uang dilarang keras.

## 3. Strategi Performance & Skalabilitas

- **Server-side Pagination, Filtering, & Sorting** pada seluruh endpoint daftar (maksimum 200 baris per permintaan).
- **HikariCP Connection Pooling** terkalibrasi + index komposit pada `(branch_id, doc_date, status)` dan `(warehouse_id, product_id, expired_date)`.
- **Desktop Virtualized Data Grid** (`LazyColumn`) agar tidak pernah memuat puluhan ribu record ke memori UI sekaligus.
- **Coroutines Structured Concurrency**: Semua operasi IO (HTTP, SQLDelight, PDF/Excel export) berjalan di `Dispatchers.IO`, menjaga UI thread tetap responsif.
