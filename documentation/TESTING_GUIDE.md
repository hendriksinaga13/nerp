# TESTING GUIDE — NERP Enterprise

## 1. Filosofi Pengujian

Fitur tidak pernah dinyatakan selesai hanya karena terkompilasi. Seluruh alur bisnis inti, kontrol keamanan, konkurensi, dan migrasi database wajib diuji secara otomatis terhadap **PostgreSQL 16 sungguhan melalui Testcontainers**.

## 2. Menjalankan Test Suite

```bash
# Jalankan seluruh unit test, API test, dan Testcontainers PostgreSQL integration test
./gradlew check

# Jalankan khusus integration test suite
./gradlew :nerp-testing:test --info
```

## 3. Matriks 16 Skenario Pengujian Wajib (`NERP.txt` #12)

| # | Skenario Wajib | Status Fase |
|---|---|---|
| 1 | Login, logout, lockout, refresh token rotation & reuse detection | **Aktif (Phase 2)** |
| 2 | Role, granular permission, & isolasi akses multi-cabang | **Aktif (Phase 2)** |
| 3 | Pembelian (PR, PO, Approval, Three-Way Matching, PI) | **Aktif (Phase 4)** |
| 4 | Penerimaan barang (Full & Partial Receiving, Batch/Expired) | **Aktif (Phase 4)** |
| 5 | Mutasi stok melalui Inventory Ledger (FEFO/FIFO, Transfer, Opname) | **Aktif (Phase 4)** |
| 6 | Penjualan (SO, Taking Order, Canvas, Credit Blocking, DO, SI) | **Aktif (Phase 4)** |
| 7 | Retur pembelian & retur penjualan | **Aktif (Phase 4)** |
| 8 | Piutang usaha (AR Aging, Collection, Multi-invoice Allocation, Giro) | **Aktif (Phase 4)** |
| 9 | Hutang usaha (AP Aging, Payment Schedule, Supplier Payment) | **Aktif (Phase 4)** |
| 10 | Pembayaran parsial & overpayment | **Aktif (Phase 4)** |
| 11 | Jurnal otomatis double-entry (`Debit == Credit`) | **Aktif (Phase 5)** |
| 12 | Laporan keuangan, 12 Laporan BI, Export Excel/PDF, KPI/Pareto & Period Closing | **Aktif (Phase 5 & 6)** |
| 13 | Isolasi & operasional multi-cabang | **Aktif (Phase 2, 4, 6)** |
| 14 | Concurrent transactions (atomic sequence & stock locking paralel) | **Aktif (Phase 2 & 4)** |
| 15 | Offline synchronization & conflict resolution | **Aktif (Phase 2, 3 & 7)** |
| 16 | Encrypted backup (AES-256-GCM) & verified ACID restore + tamper detection | **Aktif (Phase 7)** |
