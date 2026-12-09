# CHANGELOG — NERP Enterprise

## [0.2.0] - 2026-12-09 (Phase 1 & Phase 2 Foundation)
### Added
- **Phase 1 — System Blueprint & ADR**:
  - Dokumentasi lengkap 10 file utama di `documentation/` dan 5 Architecture Decision Records (`ADR-001` s.d. `ADR-005`).
- **Phase 2 — Monorepo Foundation**:
  - Struktur Gradle 6-modul (`nerp-shared`, `nerp-server`, `nerp-desktop`, `nerp-license`, `nerp-testing`, `documentation`).
  - `nerp-shared`: `Money` (`BigDecimal`), `ApiResponse`, `ErrorCode`, `Permission`, `DocumentStatus`, `DocumentStateMachine`, DTO kontrak Auth/Admin/System.
  - `nerp-server`: Ktor Server 3, PostgreSQL 16 + Flyway `V001__core_org_and_security.sql` + HikariCP + jOOQ, Argon2id, JWT + Refresh Token Rotation & Reuse Detection, Login Rate Limiting & Account Lockout, RBAC granular + Branch Access isolation, Audit Log `before/after` JSONB, Atomic Document Numbering, Idempotency store, Health & Compatibility API.
  - `nerp-license`: Verifikasi & penandatanganan lisensi asimetris **Ed25519** + OSHI hardware fingerprinting.
  - `nerp-desktop`: Integrasi & refactoring `nerp-design.zip` (`NerpTheme` dengan `LocalNerpColors` Light/Dark penuh, `NerpButtons`, `NerpLoading` dengan keyboard-event blocking, `NerpIcons` 38 ikon Vector Drawable Compose Resources tanpa warning deprecated), aset logo transparan turunan PNG NERP, Decompose navigation, App Shell (Collapsible Sidebar, TopBar, Branch Switcher, Keyboard Shortcut Host), Ktor Client auto-refresh, dan SQLDelight local cache.
  - `nerp-testing`: Automated integration & security test suite berbasis Kotest + MockK + Testcontainers PostgreSQL 16 nyata.
  - CI/CD GitHub Actions workflow untuk pengujian & packaging lintas OS (`MSI`, `DEB`, `DMG`).
