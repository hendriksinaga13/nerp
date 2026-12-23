# Rencana Eksekusi Resmi (Locked) — NERP SFA Android Native (Kotlin)

- **Status**: **Accepted / Locked**
- **Tanggal**: 2026-12-23
- **Lokasi Project**: `mobile/nerp-sfa-android/` (`applicationId = "id.nerp.sfa"`)
- **Referensi Terkunci**:
  - Skill: [`.agents/skills/nerp-sfa-android-kotlin/SKILL.md`](../../.agents/skills/nerp-sfa-android-kotlin/SKILL.md)
  - Standar Internasional: [`international-mobile-standards.md`](../../.agents/skills/nerp-sfa-android-kotlin/references/international-mobile-standards.md)
  - Matriks Fitur: [`sfa-feature-matrix.md`](../../.agents/skills/nerp-sfa-android-kotlin/references/sfa-feature-matrix.md)
  - Workspace Rules: [`.agents/rules/nerp-sfa-android.md`](../../.agents/rules/nerp-sfa-android.md)
  - Blueprint Arsitektur: [`SFA_ANDROID_BLUEPRINT.md`](SFA_ANDROID_BLUEPRINT.md)
  - ADR Backend: [`ADR-012`](../adr/ADR-012-sfa-offline-sync-and-conflict-policy.md) & [`ADR-023`](../adr/ADR-023-phase1-foundation-and-coexistence.md)

---

## 1. Keputusan Arsitektur Terkunci

1. **Platform**: Android Native berbahasa **Kotlin 2.x** + **Jetpack Compose Material 3** (bukan PWA).
2. **SDK Target**: `minSdk = 26` (Android 8.0 Oreo), `compileSdk = 35`, `targetSdk = 35` (Android 15).
3. **Isolasi Repo**: Project Gradle mandiri di `mobile/nerp-sfa-android/` — tidak menyentuh folder legacy Kotlin (`nerp-*`) dan terpisah rapi dari solution C# (`NERP.sln`).
4. **Arsitektur**: Clean Architecture (`domain` → `data` → `sync` → `ui`) + MVVM Unidirectional Data Flow (`StateFlow`) + **Room SQLite** (Read-Only Cache + Durable Outbox) + **WorkManager** Auto-Sync + **Android Keystore (`EncryptedSharedPreferences`)**.
5. **5 Perintah Offline Resmi (`ADR-012`)**:
   - `SALES_VISIT_CHECKIN` — Check-In Kunjungan Toko + GPS (*anti-mock location*)
   - `OUTLET_REGISTRATION` — Pendaftaran Outlet Baru / NOO (*pending verification* kantor pusat)
   - `DRAFT_SALES_ORDER` — Taking Order multi-item (`BigDecimal`-only + *Offline Exposure Guard*)
   - `FIELD_COLLECTION_RECEIPT` — Penagihan Lapangan (*pending verification*)
   - `PROOF_OF_DELIVERY` — Bukti Serah Terima Pengiriman (`Delivered` / `PartialRejected`)

---

## 2. Tahapan Eksekusi (Wave 1 – Wave 3)

### Wave 1 — Backend Contract + MVP Produksi Android Native (Prioritas Eksekusi Pertama)

#### A. Backend Enhancement (`NERP.Modules.SfaSync` & `NERP.Api`)
1. **`src/NERP.Modules.SfaSync/Domain/SfaSyncEntities.cs`**
   - Menambahkan `AllowedOfflineCommands.OutletRegistration = "OUTLET_REGISTRATION"` ke allowlist resmi `ADR-012`.
2. **`src/NERP.Api/Endpoints/SfaSyncEndpoints.cs`**
   - Menambahkan endpoint `GET /api/v1/sfa/policy` (izin `sfa:sync:read` / `sfa:sync:submit`) agar SFA Android dapat membaca `MaxOfflineGraceHours` (24 jam) dan `MaxOfflineOrderExposure` (Rp 25.000.000).
3. **`tests/NERP.Foundation.Checks/Program.cs`**
   - Menambahkan check baru **`SFA-001`** (total **83/83 checks**):
     - Uji live `GET /api/v1/sfa/policy`.
     - Uji live `POST /api/v1/sfa/sync/batch` mengirim seluruh **5 perintah resmi ADR-012** (`SALES_VISIT_CHECKIN`, `OUTLET_REGISTRATION`, `DRAFT_SALES_ORDER`, `FIELD_COLLECTION_RECEIPT`, `PROOF_OF_DELIVERY`) → verifikasi `AppliedCount == 5` & `GET /api/v1/sfa/health/{deviceId}`.
     - Verifikasi struktur & keamanan project Kotlin `mobile/nerp-sfa-android/` (`allowBackup="false"`, `EncryptedSharedPreferences`, `SfaSyncWorker`, zero `Float`/`Double` pada kalkulasi moneter).

#### B. Project Android Kotlin (`mobile/nerp-sfa-android/`)
```text
mobile/nerp-sfa-android/
├── settings.gradle.kts
├── build.gradle.kts
├── gradle.properties
├── README.md
└── app/
    ├── build.gradle.kts
    ├── proguard-rules.pro
    └── src/
        ├── main/
        │   ├── AndroidManifest.xml
        │   ├── res/xml/network_security_config.xml
        │   └── java/id/nerp/sfa/
        │       ├── domain/
        │       │   ├── SfaDomainModels.kt          # AllowedOfflineCommands (5), BigDecimal calculators, ExposureGuard
        │       │   └── SfaPayloads.kt              # CheckIn, OutletRegistration (NOO), DraftOrder, Collection, POD
        │       ├── data/local/
        │       │   ├── SfaEntities.kt              # Room entities (Catalog Cache + OutboxEventEntity)
        │       │   ├── SfaDao.kt                   # Atomic localSequence + Outbox queries
        │       │   ├── SfaDatabase.kt              # Room DB v1 + BigDecimal TypeConverters
        │       │   └── SecureSessionStore.kt       # Android Keystore EncryptedSharedPreferences (AES256_GCM)
        │       ├── data/remote/
        │       │   ├── SfaApiDtos.kt               # 100% parity dengan NERP.Api JSON contract
        │       │   ├── NerpSfaApiService.kt        # Retrofit 2 endpoints
        │       │   └── NerpApiClientFactory.kt     # OkHttp + JWT Bearer + X-Correlation-Id + 401 Revocation Guard
        │       ├── sync/
        │       │   ├── SfaRepository.kt            # Login, Catalog Hydration, 5 Enqueue Actions, Batch Sync
        │       │   └── SfaSyncWorker.kt            # WorkManager CoroutineWorker (NetworkType.CONNECTED + Backoff)
        │       └── ui/
        │           ├── SfaTheme.kt                 # Material 3 WCAG 2.1 AA outdoor-readable theme
        │           ├── SfaViewModel.kt             # Immutable StateFlow<SfaUiState> + UDF
        │           ├── SfaScreens.kt               # Login, Beranda, Check-In & Daftar Outlet (NOO), Order, Tagih/POD/Sync
        │           └── MainActivity.kt             # Entry point + GPS permission + WorkManager scheduler
        └── test/java/id/nerp/sfa/
            └── SfaDomainPolicyTest.kt              # JUnit 4 unit tests (BigDecimal, 5-command allowlist, exposure guard)
```

---

### Wave 2 — Enterprise Field Controls & Anti-Fraud (Setelah Wave 1 Stabil)
- Geofencing radius toko (validasi jarak GPS ke koordinat outlet).
- Kamera terintegrasi untuk foto bukti kunjungan, foto outlet baru (NOO), foto POD + **E-Signature** penerima.
- Scan barcode produk via kamera HP (**CameraX + ML Kit**).
- *Beat Plan / Call Plan* harian & laporan *Effective Call (EC)*.
- Cetak struk thermal Bluetooth **58mm / 80mm** (ESC/POS).

---

### Wave 3 — Advanced FMCG, Van Sales & Hardening (Skala Enterprise Lanjut)
- **Van Sales / Canvas Stock** (Load → Sell → Unload/Reconcile).
- Optimasi rute kunjungan & peta pelanggan.
- Dashboard target & KPI sales real-time.
- *Biometric Unlock* (Sidik Jari / FaceID) & *SSL Certificate Pinning* produksi.

---

## 3. Rencana Verifikasi & Definition of Done (Wave 1)

1. **Automated Backend & Contract Gate**:
   ```bash
   mkdir -p /tmp/empty-nuget && dotnet restore NERP.sln --source /tmp/empty-nuget -p:UsePostgresPersistence=false && dotnet build NERP.sln --configuration Release --no-restore -p:UsePostgresPersistence=false && dotnet run --project tests/NERP.Foundation.Checks/NERP.Foundation.Checks.csproj --configuration Release --no-build
   ```
   Target wajib: **0 Warnings, 0 Errors, 83 passed / 0 failed** (termasuk `SFA-001`).
2. **Android Studio / CI Build Gate (Mesin Online)**:
   - Buka `mobile/nerp-sfa-android/` di Android Studio atau jalankan `./gradlew testDebugUnitTest assembleDebug`.
   - Uji mode pesawat (offline) pada HP Android fisik: buat Check-In + Daftar Outlet Baru (NOO) + Draft Sales Order + Penagihan + POD → matikan mode pesawat → verifikasi WorkManager auto-sync sukses & konflik dapat ditinjau di Desktop Windows (`SfaConflictsView.xaml`).
