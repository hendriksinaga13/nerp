# ADR-004: Concurrency Control & Atomic Document Numbering

- **Status**: Accepted
- **Tanggal**: 2026-12-09
- **Konteks**: Banyak pengguna pada satu atau beberapa cabang dapat memproses transaksi penjualan, penerimaan barang, dan penomoran dokumen secara bersamaan.

## Keputusan
1. **Atomic Document Numbering**:
   - Menggunakan tabel `document_sequences (branch_id, doc_type, period_ym, last_seq)` dengan operasi atomik PostgreSQL `INSERT ... ON CONFLICT DO UPDATE SET last_seq = last_seq + 1 RETURNING last_seq`.
   - Tidak pernah mengandalkan `COUNT(*)` atau perhitungan di memori aplikasi.
2. **Pessimistic Row Locking untuk Stok & Saldo**:
   - Seluruh operasi mutasi `stock_balances` / `stock_batches` mengunci baris menggunakan `SELECT ... FOR UPDATE` dalam urutan deterministik `(warehouse_id, product_id, batch_id)` untuk menghilangkan risiko *deadlock* dan *negative stock race condition*.
3. **Optimistic Locking untuk Dokumen Draft & Master Data**:
   - Setiap tabel membawa kolom `version BIGINT NOT NULL DEFAULT 0`. Update wajib menyertakan `WHERE id = :id AND version = :expectedVersion`; jika 0 row terubah, server mengembalikan `409 Conflict (CONCURRENCY_VERSION_MISMATCH)`.
4. **Idempotency Store**:
   - Semua endpoint mutasi kritis menerima header `Idempotency-Key` yang disimpan beserta hash payload & hasil responsnya untuk mencegah transaksi ganda akibat *network retry*.
