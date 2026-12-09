# Dokumentasi NERP Enterprise

Seluruh dokumentasi teknis dan operasional NERP dipelihara sebagai *living documentation* di setiap fase pengembangan.

## Daftar Dokumen Utama

1. [SYSTEM_ARCHITECTURE.md](SYSTEM_ARCHITECTURE.md) — Arsitektur 3-lapis, Clean Architecture, batasan modul, concurrency, dan offline sync.
2. [DATABASE_SCHEMA.md](DATABASE_SCHEMA.md) — Standar PostgreSQL, ERD lintas domain, spesifikasi tabel, index, atomic numbering, dan strategi locking.
3. [API_DOCUMENTATION.md](API_DOCUMENTATION.md) — Standar REST API `/api/v1`, envelope response, error code, pagination, idempotency, dan daftar endpoint.
4. [MODULE_DOCUMENTATION.md](MODULE_DOCUMENTATION.md) — Pemetaan 12 modul utama NERP beserta status implementasi tiap fase.
5. [BUSINESS_WORKFLOW.md](BUSINESS_WORKFLOW.md) — State machine dokumen, alur P2P, O2C, Inventory Ledger FEFO/FIFO, Auto-Journaling, dan Approval Matrix.
6. [SECURITY_POLICY.md](SECURITY_POLICY.md) — Argon2id, JWT + Refresh Token Rotation, RBAC + Branch Scope, Ed25519 Licensing, Audit Trail, dan Encrypted Backup.
7. [DEPLOYMENT_GUIDE.md](DEPLOYMENT_GUIDE.md) — Packaging MSI/EXE/DEB/DMG via `jpackage`, CI/CD matrix, compatibility check, rollback, dan backup/restore.
8. [USER_MANUAL.md](USER_MANUAL.md) — Panduan penggunaan desktop, shortcut keyboard standar, dan prosedur operasional.
9. [TESTING_GUIDE.md](TESTING_GUIDE.md) — Strategi pengujian, Testcontainers PostgreSQL, dan 16 skenario acceptance test wajib.
10. [CHANGELOG.md](CHANGELOG.md) — Riwayat perubahan per fase dan rilis.

## Architecture Decision Records (ADR)

- [ADR-001: Database Access Layer (jOOQ + Flyway + PostgreSQL 16)](adr/ADR-001-database-access-layer.md)
- [ADR-002: Identitas Visual & Refactoring Design System NERP](adr/ADR-002-branding-and-design-system.md)
- [ADR-003: Kebijakan Offline Mode & Resolusi Konflik Sinkronisasi](adr/ADR-003-offline-sync-conflict-policy.md)
- [ADR-004: Concurrency Control & Atomic Document Numbering](adr/ADR-004-concurrency-and-document-numbering.md)
- [ADR-005: Arsitektur Keamanan & Lisensi Asimetris Ed25519](adr/ADR-005-licensing-and-security.md)
