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
| 3 | Pembelian (PR, PO, Approval, Three-Way Matching, PI) | Phase 4 |
| 4 | Penerimaan barang (Full & Partial Receiving, Batch/Expired) | Phase 4 |
| 5 | Mutasi stok melalui Inventory Ledger (FEFO/FIFO, Transfer, Opname) | Phase 4 |
| 6 | Penjualan (SO, Taking Order, Canvas, Credit Blocking, DO, SI) | Phase 4 |
| 7 | Retur pembelian & retur penjualan | Phase 4 |
| 8 | Piutang usaha (AR Aging, Collection, Multi-invoice Allocation, Giro) | Phase 4 |
| 9 | Hutang usaha (AP Aging, Payment Schedule, Supplier Payment) | Phase 4 |
| 10 | Pembayaran parsial & overpayment | Phase 4 |
| 11 | Jurnal otomatis double-entry (`Debit == Credit`) | Phase 5 |
| 12 | Laporan keuangan & rekonsiliasi sumber transaksi + Period Closing | Phase 5–6 |
| 13 | Isolasi & operasional multi-cabang | **Fondasi Aktif (Phase 2)** + Phase 4 |
| 14 | Concurrent transactions (atomic sequence & stock locking paralel) | **Sequence Aktif (Phase 2)** + Stok Phase 4 |
| 15 | Offline synchronization & conflict resolution | **Local Cache Phase 2** + Full Sync Phase 7 |
| 16 | Encrypted backup & verified restore | Phase 7 |
