# DATABASE SCHEMA — NERP Enterprise

## 1. Standar Database Engineering (PostgreSQL 16)

- **Primary Key**: `UUID` pada seluruh entitas utama (menghindari prediksi ID & mendukung sinkronisasi offline dengan client-generated UUID).
- **Presisi Numerik**:
  - Nilai uang, harga, pajak, diskon, saldo: `NUMERIC(19, 4) NOT NULL DEFAULT 0`.
  - Kuantitas & faktor konversi satuan: `NUMERIC(19, 6) NOT NULL DEFAULT 0`.
- **Audit Columns Wajib**: `created_at TIMESTAMPTZ`, `updated_at TIMESTAMPTZ`, `created_by UUID`, `updated_by UUID`, `version BIGINT NOT NULL DEFAULT 0`.
- **Soft Delete**: `deleted_at TIMESTAMPTZ NULL` khusus master data (`branches`, `products`, `customers`, dll.). Tabel ledger (`inventory_ledger`, `journal_entries`, `journal_lines`, `audit_logs`) bersifat **immutable / append-only**.
- **Migrasi Terversi**: Dikelola penuh oleh **Flyway** (`nerp-server/src/main/resources/db/migration/V###__description.sql`).

## 2. Entity Relationship Diagram (Ringkasan Inti)

```mermaid
erDiagram
    branches ||--o{ departments : has
    branches ||--o{ warehouses : owns
    users ||--o{ user_roles : assigned
    roles ||--o{ user_roles : assigned
    roles ||--o{ role_permissions : grants
    permissions ||--o{ role_permissions : granted_in
    users ||--o{ user_branch_access : scoped_to
    branches ||--o{ user_branch_access : accessible_by
    users ||--o{ refresh_tokens : holds
    users ||--o{ login_histories : logs
    users ||--o{ audit_logs : performs
```

## 3. Spesifikasi Tabel Phase 2 (`V001__core_org_and_security.sql`)

| Tabel | Fungsi Utama | Constraint & Index Kunci |
|---|---|---|
| `branches` | Master cabang perusahaan | `UNIQUE(code)`, index aktif (`deleted_at IS NULL`) |
| `departments` | Departemen/divisi per cabang | `FK branch_id`, `UNIQUE(branch_id, code)` |
| `users` | Akun pengguna dengan hash Argon2id | `UNIQUE(username)`, `UNIQUE(email)`, `failed_login_attempts`, `locked_until` |
| `roles` | Peran RBAC (`SUPER_ADMIN`, `BRANCH_MANAGER`, dll.) | `UNIQUE(code)` |
| `permissions` | Daftar izin granular (`module:resource:action`) | `UNIQUE(code)` |
| `role_permissions` | Relasi many-to-many role ke permission | `PK(role_id, permission_id)` |
| `user_roles` | Relasi many-to-many user ke role | `PK(user_id, role_id)` |
| `user_branch_access` | Isolasi akses data multi-cabang per user | `PK(user_id, branch_id)`, `is_default` |
| `refresh_tokens` | Token rotasi dengan `family_id` & `token_hash` SHA-256 | `UNIQUE(token_hash)`, `INDEX(family_id)`, `revoked_at`, `replaced_by_id` |
| `login_histories` | Riwayat login/logout & perangkat OSHI | `INDEX(user_id, occurred_at DESC)` |
| `audit_logs` | Jejak audit *immutable* (`before_value`, `after_value` JSONB) | `INDEX(module, document_id)`, `INDEX(occurred_at DESC)` |
| `document_sequences` | Penomoran dokumen atomik per `(branch_id, doc_type, period_ym)` | `PK(branch_id, doc_type, period_ym)`, `CHECK(last_seq >= 0)` |
| `idempotency_keys` | Pencegahan transaksi ganda akibat retry/sync | `PK(idempotency_key)`, `request_hash`, `response_status`, `response_body` |
| `system_configs` | Konfigurasi sistem & kebijakan (lockout, format nomor, mata uang) | `PK(config_key)` |
| `license_activations` | Status lisensi & perangkat aktif | `UNIQUE(license_key, hardware_hash)` |

## 4. Strategi Penomoran Dokumen Atomik & Concurrency

Penomoran tidak pernah menggunakan `COUNT(*)`. Operasi menggunakan upsert atomik PostgreSQL:

```sql
INSERT INTO document_sequences (branch_id, doc_type, period_ym, last_seq, updated_at)
VALUES (:branchId, :docType, :periodYm, 1, NOW())
ON CONFLICT (branch_id, doc_type, period_ym)
DO UPDATE SET last_seq = document_sequences.last_seq + 1, updated_at = NOW()
RETURNING last_seq;
```

Format nomor dokumen standar: `<DOC_TYPE>/<BRANCH_CODE>/<YYYYMM>/<000001>` (mis. `SO/JKT/202612/000001`).

## 5. Riwayat Migrasi Flyway Terimplementasi & Lanjutan

- `V002__master_data_core.sql` (**Completed — Phase 3**): 18 tabel master data (`divisions`, `categories`, `brands`, `uoms`, `products`, `product_uoms`, `product_prices`, `customer_groups`, `warehouses`, `salesmen`, `customers`, `suppliers`, `distribution_routes`, `route_customers`, `promo_groups`, `chart_of_accounts`, `payment_methods`) + seed distribusi Indonesia.
- `V003__inventory_and_purchasing.sql` (**Completed — Phase 4**): `stock_batches` (`available_qty` generated + constraint `reserved_qty <= on_hand_qty`), `stock_reservations`, `inventory_ledger` (*append-only* via `trg_inventory_ledger_immutable`), `stock_transfers`, `stock_adjustments`, serta P2P (`purchase_requisitions`, `purchase_orders`, `goods_receipts`, `purchase_invoices`, `purchase_returns`).
- `V004__sales_ar_ap.sql` (**Completed — Phase 4**): O2C (`sales_orders`, `delivery_orders`, `sales_invoices`, `sales_returns`), AR (`ar_ledgers`, `customer_payments`, `ar_payment_allocations`, `giro_instruments`), dan AP (`ap_ledgers`, `supplier_payments`, `ap_payment_allocations`).
- `V005__finance_and_accounting.sql` (**Completed — Phase 5**): `accounting_periods` (`OPEN`/`CLOSED`), `account_mappings` (19 pemetaan akun auto-journal), `journal_entries` (`CHECK (total_debit = total_credit AND total_debit > 0)` + trigger `trg_journal_entries_immutable`), `journal_lines` (trigger `trg_journal_lines_immutable`), `cash_bank_accounts`, `cash_bank_transactions`, `bank_reconciliations`, `bank_reconciliation_items`, dan `tax_invoices`.
- `V006__kpi_reporting_and_alerts.sql` (**Completed — Phase 6**): `sales_targets`, `sales_visit_logs`, `scheduled_reports` (Quartz Cron), `report_execution_logs`, dan konfigurasi threshold alert (`alert_near_expiry_days`, `alert_credit_utilization_pct`).
- `V007__hrm_and_hardening.sql` (**Completed — Phase 7**): CoA `2-1600` (`Hutang Pajak PPh 21`) & 2 account mapping payroll (`PAYROLL_EXPENSE`, `PAYROLL_TAX_PAYABLE`), 8 tabel HRM (`positions`, `employees`, `employment_histories`, `attendances`, `leave_requests`, `performance_reviews`, `payroll_runs`, `payroll_items`), `backup_records` (AES-256-GCM + SHA-256), `offline_sync_events` (ADR-003), serta konfigurasi retensi & toleransi sinkronisasi.
