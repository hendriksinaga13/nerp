# NERP SFA Android Native (Kotlin — `id.nerp.sfa`)

Aplikasi mobile **Sales Force Automation (SFA) Offline-First** untuk **NERP Enterprise V3**, dibangun dengan **Kotlin 2.x + Jetpack Compose Material 3 + Room SQLite + WorkManager + Android Keystore (`EncryptedSharedPreferences`)** mengikuti standar internasional (`OWASP MASVS v2`, `Google MAD`, `Clean Architecture`, `ADR-012/013`).

## Fitur Wave 1 (Offline-First)
1. **Login & Registrasi Perangkat Aman** (`EncryptedSharedPreferences` AES256_GCM + deteksi *Remote Device Revocation* `401`).
2. **Cache Katalog Lokal (Room SQLite)**: Customers, Products, Price Lists, dan Offline Sync Policy (`GET /api/v1/sfa/policy`).
3. **Check-In Kunjungan Toko (`SALES_VISIT_CHECKIN`)** + koordinat GPS & deteksi *Mock/Fake GPS*.
4. **Pendaftaran Outlet Baru / NOO (`OUTLET_REGISTRATION`)** — daftar toko baru langsung di lapangan (offline/online) untuk verifikasi kantor pusat.
5. **Taking Order (`DRAFT_SALES_ORDER`)** — kalkulasi `BigDecimal`-only + peringatan *Offline Order Exposure*.
6. **Penagihan Lapangan (`FIELD_COLLECTION_RECEIPT`)** — status *pending verification*.
7. **Proof of Delivery (`PROOF_OF_DELIVERY`)** — `Delivered` / `PartialRejected`.
8. **WorkManager Background Auto-Sync** (`POST /api/v1/sfa/sync/batch`, urut `localSequence ASC`, Non-LWW).

## Cara Build APK di Android Studio / PC Online
1. Buka folder `mobile/nerp-sfa-android/` di **Android Studio Ladybug (2024.2+)** (JDK 17, Android SDK 35).
2. Jalankan Unit Test:
   ```bash
   gradle testDebugUnitTest
   ```
3. Build Debug APK (untuk uji coba HP Android / Emulator):
   ```bash
   gradle assembleDebug
   ```
   Output: `app/build/outputs/apk/debug/app-debug.apk`
4. Build Release APK (dengan R8 minification & obfuscation):
   ```bash
   gradle assembleRelease
   ```
5. **Tips Koneksi Server**:
   - Emulator Android ke `NERP.Api` di PC lokal: gunakan `http://10.0.2.2:8080`.
   - HP Android fisik ke Cloud VPS HTTPS: gunakan `https://api.nerp-anda.com`.
