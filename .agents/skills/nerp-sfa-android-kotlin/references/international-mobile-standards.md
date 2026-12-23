# International Mobile Application Engineering Standards — NERP SFA Android

Standar internasional yang wajib dipatuhi oleh seluruh kode, arsitektur, UI/UX, keamanan, dan proses rilis **NERP SFA Android (`mobile/nerp-sfa-android/`)**.

---

## 1. Google Modern Android App Architecture (MAD) + Clean Architecture
- **Strict Layer Separation**:
  - `domain`: Pure Kotlin models, `BigDecimal` financial calculators, ADR-012 command validators, repository interfaces (zero Android framework imports).
  - `data/local`: Room SQLite database, DAOs, TypeConverters (`BigDecimal` ↔ `String`), `EncryptedSharedPreferences` session store.
  - `data/remote`: Retrofit 2 interfaces, OkHttp interceptors (`Authorization`, `X-Correlation-Id`, `User-Agent`), Kotlinx Serialization DTOs matching `NERP.Api` OpenAPI 3.0.3.
  - `sync`: `SfaRepository` + WorkManager `SfaSyncWorker` (idempotent offline outbox drain).
  - `ui`: Jetpack Compose Material 3 screens, `ViewModel` exposing single immutable `StateFlow<UiState>`, strict Unidirectional Data Flow (UDF).
- **Concurrency**: Structured concurrency via Kotlin Coroutines (`viewModelScope`, `Dispatchers.IO` for disk/network, `Dispatchers.Default` for calculations, zero `GlobalScope`, zero `runBlocking` on UI thread).

---

## 2. OWASP MASVS v2 & MASTG (Mobile Application Security Verification Standard)
| MASVS Category | Kontrol Wajib di NERP SFA Android |
| :--- | :--- |
| **MASVS-STORAGE** | Token JWT, Refresh Token, dan `deviceKey` wajib disimpan di `EncryptedSharedPreferences` backed by **Android Keystore (`AES256_GCM`)**. Dilarang menyimpan token di plain `SharedPreferences`, external storage, atau Logcat. `android:allowBackup="false"` di `AndroidManifest.xml`. |
| **MASVS-CRYPTO** | Menggunakan AndroidX Security Crypto & Android Keystore; nol algoritma lemah (MD5/SHA-1 untuk keamanan), nol hardcoded encryption key. |
| **MASVS-AUTH** | Short-lived JWT Access Token + Refresh Token Rotation; setiap perangkat memiliki `deviceKey` unik; respons `401 IAM_SESSION_REVOKED` langsung membersihkan sesi lokal & memblokir sync. |
| **MASVS-NETWORK** | Wajib HTTPS TLS 1.2/1.3 untuk produksi (`usesCleartextTraffic="false"` pada build release; cleartext hanya diizinkan pada debug/LAN lewat `network_security_config.xml`), siap *Certificate Pinning* untuk domain produksi. |
| **MASVS-PLATFORM** | *Least-privilege permissions* (hanya `INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_FINE_LOCATION` / `ACCESS_COARSE_LOCATION` saat check-in); zero exported internal activities/providers. |
| **MASVS-CODE** | Release build wajib mengaktifkan **R8/ProGuard** minification & obfuscation, debug logging dinonaktifkan di release (`BuildConfig.DEBUG`). |
| **MASVS-RESILIENCE** | Deteksi lokasi palsu (*Mock Location* / `Location.isMock` / `isFromMockProvider`) pada `SALES_VISIT_CHECKIN` untuk mencegah kecurangan absensi kunjungan sales. |

---

## 3. Offline-First & Distributed Systems Reliability
- **Local-First Durability**: Setiap transaksi sales ditulis dulu ke Room SQLite (`OutboxEventEntity`) dalam transaksi atomik sebelum UI menampilkan "Tersimpan di Antrean Offline".
- **Deterministic Ordering**: `localSequence` bertambah secara monoton per perangkat; server mengurutkan ulang batch berdasarkan `localSequence ASC` untuk ketahanan terhadap retry jaringan.
- **Exactly-Once Logical Effect**: `clientEventId` (UUID v4) dibuat sekali saat transaksi dibuat dan tidak pernah berubah saat retry → server mendeteksi duplikasi secara deterministik (`DuplicateIgnored`).
- **Battery & Network Efficiency**: Menggunakan **WorkManager** (`Constraints(requiredNetworkType = NetworkType.CONNECTED)`) + `BackoffPolicy.EXPONENTIAL` — tidak pernah melakukan *busy-polling* yang menguras baterai HP sales.

---

## 4. ISO/IEC 25010 Quality & WCAG 2.1 AA Mobile Accessibility
- **Performance SLOs**:
  - Cold start <= 2.0 detik pada perangkat kelas menengah (Android 10+, RAM 4 GB).
  - Transaksi offline (Check-In / Draft Order) tersimpan lokal <= 150 ms.
  - Crash-free sessions target >= **99.5%**.
- **Outdoor Field UX & Accessibility (WCAG 2.1 AA)**:
  - Ukuran target sentuh minimum **48dp × 48dp** untuk semua tombol aksi (nyaman digunakan satu tangan di lapangan).
  - Rasio kontras warna >= **4.5:1** agar tetap terbaca jelas di bawah sinar matahari langsung.
  - Indikator status Online/Offline, jumlah antrean pending, dan status sync (`PENDING`, `APPLIED`, `CONFLICT`, `REJECTED`) menggunakan kombinasi **warna + ikon + teks** (tidak bergantung pada warna saja).
  - Mendukung bahasa **Indonesia** secara natural dan format mata uang Rupiah (`Rp`) berbasis `BigDecimal`.
