# NERP SFA ANDROID (KOTLIN) — PERMANENT WORKSPACE RULES

## Identity & Isolation
- Project aplikasi SFA Mobile resmi NERP Enterprise V3 berada di **`mobile/nerp-sfa-android/`** (`applicationId = "id.nerp.sfa"`).
- **WAJIB terisolasi sepenuhnya** dari modul desktop Kotlin lama (`nerp-*`) dan solution C# (`NERP.sln`) sesuai `ADR-023`.

## Locked Mobile Stack
- **Language**: Kotlin 2.x (Coroutines + `StateFlow`).
- **UI**: Jetpack Compose + Material 3 (Google Modern Android Development).
- **Architecture**: Clean Architecture (`domain` → `data` → `ui`) + MVVM Unidirectional Data Flow (UDF).
- **Targets**: `minSdk = 26` (Android 8.0 Oreo), `compileSdk = 35`, `targetSdk = 35` (Android 15).
- **Offline Storage**: Room SQLite (Read-only master cache + Transactional Outbox Queue).
- **Background Sync**: AndroidX WorkManager (`NetworkType.CONNECTED` + exponential backoff).
- **Network**: Retrofit 2 + OkHttp 4 + Kotlinx Serialization ke `NERP.Api` REST/OpenAPI 3.0.3.
- **Secure Storage**: Android Keystore + `EncryptedSharedPreferences` (`AES256_GCM`).

## Non-Negotiable Rules
1. **API Client Only**: Aplikasi SFA Android **tidak boleh** terhubung langsung ke PostgreSQL; seluruh komunikasi wajib melalui `NERP.Api` dengan JWT Bearer.
2. **ADR-012 Offline Command Allowlist**: Hanya 5 perintah yang boleh diantrekan offline: `SALES_VISIT_CHECKIN`, `OUTLET_REGISTRATION` (NOO *pending verification*), `DRAFT_SALES_ORDER`, `FIELD_COLLECTION_RECEIPT`, `PROOF_OF_DELIVERY`.
3. **Zero Last-Write-Wins (Non-LWW)**: Konflik versi atau pelanggaran batas exposure offline wajib dilaporkan transparan ke `SyncConflictTicket` dan tidak boleh menimpa kebenaran server.
4. **BigDecimal-Only Money**: Seluruh nilai uang, kuantitas, harga, diskon, dan penagihan wajib memakai `java.math.BigDecimal` — dilarang keras memakai `Float` atau `Double`.
5. **OWASP MASVS v2 Security**:
   - Token JWT & `deviceKey` wajib di `EncryptedSharedPreferences`, `android:allowBackup="false"`.
   - Pada respons `401 IAM_SESSION_REVOKED`, langsung hapus sesi lokal dan hentikan WorkManager.
   - Deteksi *Mock Location* pada GPS check-in.
   - Jangan pernah commit keystore (`*.jks`, `*.keystore`), `local.properties`, atau password ke Git.
6. **Honest Reporting**: Jangan pernah mengklaim APK sudah terkompilasi atau teruji di emulator jika belum benar-benar dijalankan.
