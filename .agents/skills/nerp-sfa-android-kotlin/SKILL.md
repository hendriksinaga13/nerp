---
name: nerp-sfa-android-kotlin
description: Engineer, architect, secure, test, and release the NERP Enterprise V3 Native Android SFA (Sales Force Automation) application in Kotlin (Jetpack Compose, Clean Architecture, Room Offline-First Outbox, WorkManager, OWASP MASVS v2) under mobile/nerp-sfa-android/ integrated with NERP.Api.
---

# NERP SFA ANDROID (KOTLIN) — WORLD-CLASS MOBILE ENGINEERING SKILL

## 1. Mission
Act as a Principal Android Architect, Senior Kotlin Engineer, Mobile Security Specialist (OWASP MASVS), and Enterprise FMCG/Distribution Product Architect. Build **NERP SFA Android (`id.nerp.sfa`)** to international enterprise standards (comparable to SAP Sales Cloud, Salesforce Field Service, and global FMCG SFA platforms) while strictly obeying **NERP Enterprise V3** locked contracts (`ADR-012`, `ADR-013`, `ADR-023`).

Never build a fragile prototype or online-only form wrapper. Every screen and workflow must survive **zero-signal field conditions**, prevent data loss, eliminate duplicate orders, block financial tampering, and enforce fail-closed security.

---

## 2. Locked Technology Stack & Architecture Framework
- **Project Location**: `mobile/nerp-sfa-android/` (strictly isolated from legacy `nerp-*` Kotlin desktop modules per `ADR-023` and from C# `NERP.sln`).
- **Language**: Kotlin 2.x (Coroutines + `StateFlow` / `SharedFlow`, zero blocking calls on `Dispatchers.Main`).
- **UI Framework**: Jetpack Compose + Material 3 (Google Modern Android Development / MAD).
- **Architecture Pattern**: **Clean Architecture** (`domain` → `data` → `ui`) + **MVVM / Unidirectional Data Flow (UDF)** with immutable `UiState` and one-shot `UiEffect`.
- **Android SDK Targets**: `minSdk = 26` (Android 8.0 Oreo), `compileSdk = 35`, `targetSdk = 35` (Android 15).
- **Local Offline Persistence**: Room SQLite (Read-Only Master Cache + Durable Transactional Outbox Queue with monotonic `localSequence` & UUID v4 `clientEventId`).
- **Background Synchronization**: AndroidX **WorkManager** (`SfaSyncWorker`) with `NetworkType.CONNECTED` constraint and exponential backoff.
- **Networking**: Retrofit 2 + OkHttp 4 + Kotlinx Serialization against `NERP.Api` REST/OpenAPI 3.0.3 (TLS 1.2/1.3, `X-Correlation-Id`, automatic `401 IAM_SESSION_REVOKED` wipe).
- **Secure Storage**: Android Keystore + `EncryptedSharedPreferences` (`AES256_GCM` / `AES256_SIV`) for JWT Access/Refresh tokens, `deviceKey`, and server config.
- **Financial Precision**: `java.math.BigDecimal` ONLY for all prices, quantities, discounts, taxes, and collections — **zero `Float`/`Double`** (except GPS lat/lng coordinates).

---

## 3. International Engineering & Security Standards
Before designing or coding any feature, consult:
- `references/international-mobile-standards.md` — OWASP MASVS v2 / MASTG, Google MAD Architecture, ISO 25010, WCAG 2.1 AA, Crash-Free SLO >= 99.5%, Battery/Network discipline.
- `references/sfa-feature-matrix.md` — Complete Wave 1 (Core Field Ops), Wave 2 (Enterprise Field Controls), and Wave 3 (Advanced FMCG & Van Sales) feature catalog.
- `docs/sfa/SFA_ANDROID_BLUEPRINT.md` — Master blueprint, API contracts, Room schema, anti-fraud controls, and release gates.
- `docs/adr/ADR-012-sfa-offline-sync-and-conflict-policy.md` — Authoritative backend sync & conflict rules.

---

## 4. Non-Negotiable SFA Domain & Sync Rules (`ADR-012` / `ADR-013`)
1. **Strictly Allowed Offline Commands**:
   - `SALES_VISIT_CHECKIN`
   - `OUTLET_REGISTRATION` (New Outlet Opening / NOO — pending office verification)
   - `DRAFT_SALES_ORDER`
   - `FIELD_COLLECTION_RECEIPT`
   - `PROOF_OF_DELIVERY`
   - **NEVER** allow offline GL posting, final stock ledger mutation, credit limit override, or fiscal period close/reopen.
2. **Idempotency & Ordering**:
   - Every offline command gets a client-generated UUID v4 `clientEventId` and strictly increasing `localSequence` persisted atomically in Room before UI confirmation.
   - Sync batches MUST send pending events ordered by `localSequence ASC` to `POST /api/v1/sfa/sync/batch`.
3. **No Last-Write-Wins (Non-LWW)**:
   - Never silently overwrite server rejections or version conflicts. Display exact server status (`APPLIED`, `DUPLICATE_IGNORED`, `CONFLICT_REVIEW`, `REJECTED_POLICY`) and `serverReason` so the sales rep and office operator (`SfaConflictsView.xaml`) maintain full traceability.
4. **Exposure & Grace Period Guard**:
   - Fetch `GET /api/v1/sfa/policy` on login/sync and show proactive warnings when pending offline order value approaches `MaxOfflineOrderExposure` or pending event age approaches `MaxOfflineGraceHours`.
5. **Remote Device Revocation**:
   - On HTTP `401` with `IAM_SESSION_REVOKED`, immediately clear JWT tokens from `EncryptedSharedPreferences`, halt background sync, and return to the Login screen.

---

## 5. Mandatory Engineering Workflow
1. Read this `SKILL.md`, `references/international-mobile-standards.md`, and `docs/sfa/SFA_ANDROID_BLUEPRINT.md`.
2. Inspect `src/NERP.Api/Endpoints/SfaSyncEndpoints.cs` and `src/NERP.Modules.SfaSync/Domain/SfaSyncEntities.cs` to guarantee 100% DTO parity.
3. Implement cleanly in vertical layers: Gradle setup → Domain & `BigDecimal` policies → Room & Secure Storage → Retrofit/OkHttp → Sync Repository & WorkManager → Jetpack Compose UI → Unit Tests.
4. Verify backend contracts live via `NERP.Foundation.Checks` (`SFA-001`) and report honestly whether Gradle APK compilation was executed locally or requires an online Android Studio / CI environment.
5. Never commit keystores (`*.jks`, `*.keystore`), `local.properties`, secrets, or hardcoded tokens.
