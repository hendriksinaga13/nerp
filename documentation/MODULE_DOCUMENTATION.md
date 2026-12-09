# MODULE DOCUMENTATION — NERP Enterprise

Pemetaan menyeluruh 12 modul NERP Enterprise, ruang lingkup fungsional, ketergantungan antar-modul, dan status fase implementasi.

| Kode | Nama Modul | Ketergantungan Inti | Status |
|---|---|---|---|
| `M01` | Dashboard Executive | M03, M04, M05, M06, M07, M08, M09 | **Completed (Phase 6)** |
| `M02` | Master Data | M12 (Cabang, RBAC, Audit) | **Completed (Phase 3)** |
| `M03` | Procurement & Purchasing | M02, M04, M07, M08 | **Completed (Phase 4)** |
| `M04` | Inventory & Warehouse | M02, M12 | **Completed (Phase 4)** |
| `M05` | Sales Management | M02, M04, M06, M08 | **Completed (Phase 4)** |
| `M06` | Account Receivable | M02, M05, M08 | **Completed (Phase 4)** |
| `M07` | Account Payable | M02, M03, M08 | **Completed (Phase 4)** |
| `M08` | Finance & Accounting | M02, M03–M07 | **Completed (Phase 5)** |
| `M09` | Sales Performance & KPI | M02, M05, M06 | **Completed (Phase 6)** |
| `M10` | Human Resource Management | M02, M08, M12 | **Completed (Phase 7)** |
| `M11` | Reporting & BI | M02–M10 | **Completed (Phase 6)** |
| `M12` | System Administration | Core Foundation + Hardening | **Completed (Phase 2 & 7)** |

## Standar Definition of Done Per Modul

Setiap modul baru hanya dinyatakan selesai bila memenuhi seluruh kriteria:
1. Skema migrasi Flyway + index + constraint teruji pada PostgreSQL nyata.
2. Domain & Application service menggunakan `BigDecimal` dan transaksi ACID.
3. REST API v1 dengan validasi input, pagination/filter/sort, RBAC granular, branch scope, dan audit log `before/after`.
4. UI Compose Desktop terintegrasi dengan Design System NERP (Light & Dark mode, keyboard shortcut, skeleton/loading overlay, validasi form, tanpa data dummy).
5. Automated tests (unit + Testcontainers integration) lulus 100% dan dokumentasi diperbarui.
