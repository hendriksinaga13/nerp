# Blueprint Resmi — NERP SFA Android (Kotlin Native, Standar Internasional)

> **Dokumen Arsitektur, Kerangka Kerja Standar Internasional, Peta Fitur, Kontrak API, dan Quality Gates untuk Aplikasi Mobile Sales Force Automation (`mobile/nerp-sfa-android/`).**
>
> **Rencana Eksekusi Terkunci (Locked)**: Lihat [`SFA_IMPLEMENTATION_PLAN.md`](SFA_IMPLEMENTATION_PLAN.md).

---

## 1. Visi & Posisi dalam Ekosistem NERP Enterprise V3

**NERP SFA Android (`id.nerp.sfa`)** adalah aplikasi mobile **Android Native berbahasa Kotlin** yang dirancang khusus untuk tim sales lapangan, kanvaser, dan pengemudi pengiriman pada perusahaan distributor.

Berbeda dari aplikasi web biasa yang bergantung pada sinyal internet, NERP SFA Android dibangun dengan prinsip **Offline-First Distributed Systems**: seluruh aktivitas inti lapangan tetap berjalan cepat dan aman di area *blank spot*, lalu disinkronkan secara deterministik ke server pusat [`NERP.Api`](../../src/NERP.Api/Endpoints/SfaSyncEndpoints.cs) dan dipantau oleh kantor pusat melalui aplikasi Desktop Windows ([`SfaConflictsView.xaml`](../../src/NERP.Desktop.Wpf/Views/SfaConflictsView.xaml)).

---

## 2. Kerangka Kerja Standar Aplikasi Internasional

NERP SFA Android mengadopsi 5 standar rekayasa perangkat lunak mobile kelas dunia:

| Standar Internasional | Penerapan Nyata di `mobile/nerp-sfa-android/` |
| :--- | :--- |
| **1. Google Modern Android Development (MAD)** | Kotlin 2.x + Jetpack Compose Material 3 + Coroutines/Flow + Room + WorkManager + ViewModel UDF. |
| **2. Clean Architecture (Uncle Bob / Enterprise Mobile)** | Pemisahan tegas `domain` (pure Kotlin, `BigDecimal`, validasi ADR-012) → `data` (Room SQLite + Retrofit/OkHttp + Keystore) → `sync` (Repository + WorkManager) → `ui` (Compose + `StateFlow`). |
| **3. OWASP MASVS v2 & MASTG** | `EncryptedSharedPreferences` (Android Keystore `AES256_GCM`), `allowBackup="false"`, TLS 1.2/1.3, R8 obfuscation, deteksi *Mock Location*, dan *Remote Device Revocation* (`401 IAM_SESSION_REVOKED`). |
| **4. Offline-First Outbox & Idempotency Pattern** | Penyimpanan atomik ke Room SQLite sebelum konfirmasi UI, `clientEventId` (UUID v4) anti-duplikat, `localSequence` monoton, dan kebijakan **Non-LWW** (tidak ada timpa-menimpa diam-diam). |
| **5. ISO/IEC 25010 & WCAG 2.1 AA Mobile UX** | Cold start <= 2 detik, transaksi offline <= 150 ms, crash-free target >= 99.5%, target sentuh minimum `48dp × 48dp`, kontras >= `4.5:1` (*outdoor readable*), dan format Rupiah `BigDecimal`. |

---

## 3. Arsitektur Lapisan & Alur Data (Mermaid)

```mermaid
flowchart TB
    subgraph Presentation["Presentation Layer (Jetpack Compose Material 3)"]
        Screens["Layar Mobile\nLogin | Beranda | Check-In & Daftar Outlet (NOO) | Taking Order | Tagih, POD & Sync"]
        VM["SfaViewModel\n(Immutable StateFlow + UDF)"]
    end

    subgraph Domain["Domain Layer (Pure Kotlin — Zero Android Imports)"]
        Policy["SfaDomainPolicy\n(ADR-012 5-Command Allowlist + BigDecimal Exposure Guard)"]
        Models["Domain Models\n(VisitCheckIn, OutletRegistration, DraftOrderLine, FieldCollection, PodPayload)"]
    end

    subgraph Data["Data & Sync Layer"]
        Repo["SfaRepository\n(Orchestrator Cache & Outbox)"]
        Room["Room SQLite (SfaDatabase)\nRead-Only Catalog Cache + Durable OutboxEventEntity"]
        Keystore["SecureSessionStore\n(Android Keystore EncryptedSharedPreferences)"]
        Retrofit["NerpSfaApiService\n(Retrofit 2 + OkHttp + CorrelationId + Revocation Guard)"]
        WM["WorkManager (SfaSyncWorker)\nAuto-Sync saat NetworkType.CONNECTED + Exponential Backoff"]
    end

    subgraph Backend["NERP Enterprise V3 Server (ASP.NET Core 8 + PostgreSQL 16 RLS)"]
        API["NERP.Api\n/auth/login | /masterdata/* | /sfa/policy | /sfa/sync/batch | /sfa/health/{deviceId}"]
    end

    Screens <--> VM
    VM --> Policy
    VM --> Repo
    Repo <--> Room
    Repo <--> Keystore
    Repo <--> Retrofit
    WM --> Repo
    Retrofit -->|"HTTPS TLS 1.3 + JWT Bearer"| API
```

---

## 4. Katalog Fitur Bertahap (Wave 1 – Wave 3)

Detail lengkap tersedia di [`.agents/skills/nerp-sfa-android-kotlin/references/sfa-feature-matrix.md`](../../.agents/skills/nerp-sfa-android-kotlin/references/sfa-feature-matrix.md).

### Wave 1 — Core Field Operations (MVP Produksi)
1. **Login & Registrasi Perangkat Aman**: Koneksi ke Server URL (LAN/Cloud HTTPS), Tenant Code, Username, Password, Nama HP, dengan `deviceKey` unik terenkripsi.
2. **Download & Cache Katalog Offline**: Sinkronisasi read-only `Customers`, `Products`, `PriceLists`, dan `OfflineSyncPolicy` ke Room SQLite.
3. **Beranda Sales & Exposure Monitor**: Status Online/Offline, jumlah antrean pending, indikator *Offline Order Exposure* vs batas `MaxOfflineOrderExposure`, sisa *grace period*, tombol **Sync Sekarang** & **Refresh Katalog**.
4. **Check-In Kunjungan Toko (`SALES_VISIT_CHECKIN`)**: Pilih toko offline + koordinat GPS real-time + deteksi *Mock Location* + catatan kunjungan.
5. **Pendaftaran Outlet Baru / NOO (`OUTLET_REGISTRATION`)**: Sales dapat mendaftarkan toko/pelanggan baru langsung di lapangan (offline/online): Nama Outlet, Nama Pemilik/PIC, No. HP, Alamat lengkap, Kategori/Channel (`General Trade`, `Modern Trade`, `Grosir`, `Horeca`), Koordinat GPS (*anti-mock*), dan catatan — masuk antrean *pending verification* kantor pusat agar tidak membypass kebijakan *Credit Limit*.
6. **Taking Order (`DRAFT_SALES_ORDER`)**: Multi-item produk dari katalog offline, kalkulasi `BigDecimal`, peringatan otomatis jika melebihi batas exposure.
7. **Penagihan Lapangan (`FIELD_COLLECTION_RECEIPT`)**: Pencatatan penerimaan pembayaran (Tunai/Transfer/Giro, nomor faktur referensi, nominal `BigDecimal`, status *pending verification*).
8. **Proof of Delivery (`PROOF_OF_DELIVERY`)**: Konfirmasi penerimaan barang (`Delivered` / `PartialRejected`, nama penerima, catatan selisih).
9. **Outbox Queue & WorkManager Auto-Sync**: Daftar transparan seluruh transaksi (`PENDING`, `APPLIED`, `DUPLICATE_IGNORED`, `CONFLICT_REVIEW`, `REJECTED_POLICY`) + auto-sync otomatis di latar belakang.

### Wave 2 — Enterprise Field Controls
- Geofencing radius toko, foto bukti kunjungan/POD terkompresi + E-Signature, scan barcode kamera (CameraX/ML Kit), *Beat Plan / Call Plan*, dan cetak struk Bluetooth Thermal Printer (58mm/80mm).

### Wave 3 — Advanced FMCG & Van Sales
- Van Sales (*Canvas Stock Load/Sell/Unload*), optimasi rute & peta pelanggan, dashboard target/KPI sales real-time, *Biometric Unlock*, dan *SSL Certificate Pinning*.

---

## 5. Kontrak Integrasi API (`NERP.Api`)

Seluruh endpoint berikut berjalan di `NERP.Api` dengan isolasi multi-tenant PostgreSQL 16 `FORCE ROW LEVEL SECURITY`:

| Method & Endpoint | Izin RBAC | Fungsi di SFA Android |
| :--- | :--- | :--- |
| `POST /api/v1/auth/login` | Publik | Login sales + registrasi `deviceKey` → mengembalikan `accessToken`, `refreshToken`, `deviceId`. |
| `POST /api/v1/auth/refresh` | Token | Rotasi refresh token; mendeteksi *reuse* dan *revoked device*. |
| `GET /api/v1/masterdata/customers` | `masterdata:read` | Mengunduh daftar pelanggan ke Room cache lokal. |
| `GET /api/v1/masterdata/products` | `masterdata:read` | Mengunduh katalog produk ke Room cache lokal. |
| `GET /api/v1/masterdata/price-lists` | `masterdata:read` | Mengunduh daftar harga aktif ke Room cache lokal. |
| `GET /api/v1/sfa/policy` | `sfa:sync:read` / `sfa:sync:submit` | Membaca `maxOfflineGraceHours` (default 24 jam) & `maxOfflineOrderExposure` (default Rp 25.000.000). |
| `POST /api/v1/sfa/sync/batch` | `sfa:sync:submit` | Mengirim batch antrean offline terurut `localSequence ASC` → menerima `SyncBatchResponse` per event. |
| `GET /api/v1/sfa/health/{deviceId}` | `sfa:sync:read` | Membaca checkpoint sync terakhir & jumlah konflik terbuka pada perangkat. |

---

## 6. Desain Skema Room SQLite Lokal (`SfaDatabase`)

1. **`cached_customers`**: `id (PK)`, `code`, `name`, `creditLimitStr`, `paymentTermsDays`, `syncedAtUtc`.
2. **`cached_products`**: `id (PK)`, `sku`, `name`, `baseUomId`, `isActive`, `syncedAtUtc`.
3. **`cached_price_lists`**: `id (PK)`, `code`, `name`, `currencyCode`, `isDefault`, `syncedAtUtc`.
4. **`cached_sync_policy`**: `id (PK = 1)`, `maxOfflineGraceHours`, `maxOfflineOrderExposureStr`, `updatedAtUtc`.
5. **`outbox_events`**:
   - `clientEventId (PK, UUID v4)`
   - `localSequence (UNIQUE, Long, monotonic)`
   - `commandType (String: 4 perintah ADR-012)`
   - `payloadJson (String)`
   - `monetaryAmountStr (String / BigDecimal)`
   - `clientCreatedAtUtc (String ISO-8601)`
   - `syncStatus (PENDING | APPLIED | DUPLICATE_IGNORED | CONFLICT_REVIEW | REJECTED_POLICY)`
   - `serverReason (String?)`
   - `conflictTicketId (String?)`

---

## 7. Release Quality Gates (Definisi Siap Produksi)

Sebelum APK didistribusikan ke tim sales lapangan, seluruh gerbang berikut wajib lulus:
1. **Backend & Contract Gate**: `NERP.Foundation.Checks` lulus **100%** (termasuk `SYNC-001..003` dan `SFA-001`).
2. **Unit Test Gate**: `./gradlew testDebugUnitTest` lulus 100% (validasi `BigDecimal`, allowlist 4 perintah ADR-012, pengurutan `localSequence`).
3. **Security Gate (OWASP MASVS)**: Verifikasi `allowBackup="false"`, zero plaintext token, R8 aktif di release, dan uji *Remote Device Revocation* (`401 IAM_SESSION_REVOKED`).
4. **Field Airplane-Mode UAT**: Uji nyata di HP Android fisik dalam mode pesawat → buat 4 jenis transaksi → nyalakan internet → verifikasi auto-sync WorkManager + review konflik di Desktop Windows (`SfaConflictsView`).
