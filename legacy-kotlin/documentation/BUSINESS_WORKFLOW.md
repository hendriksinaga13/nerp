# BUSINESS WORKFLOW — NERP Enterprise

## 1. Prinsip Business Process Engine

Seluruh transaksi operasional dikendalikan oleh **State Machine Tervalidasi** di `nerp-shared` (`DocumentStateMachine`) yang ditegakkan ulang oleh backend. Lompatan status ilegal (misalnya `DRAFT` langsung ke `POSTED` saat approval diwajibkan, atau `POSTED` kembali ke `DRAFT`) ditolak dengan error `WORKFLOW_INVALID_TRANSITION`.

## 2. Alur Bisnis Inti

### A. Procure-to-Pay (P2P)
`Purchase Requisition (DRAFT -> PENDING_APPROVAL -> APPROVED)` -> `Purchase Order` -> `Goods Receiving (Partial/Full + Batch/Exp)` -> `Three-Way Matching (PO qty/price vs GR qty vs Invoice)` -> `Purchase Invoice (POSTED)` -> `Account Payable` -> `Supplier Payment (Multi-invoice Allocation)` -> `Auto Accounting Journal`.

### B. Order-to-Cash (O2C)
`Sales Order / Taking Order / Canvas` -> `Validasi Harga, Diskon Bertingkat, Promo, Stok, Credit Limit` -> `(Jika melampaui batas/diskon) Approval Matrix` -> `Stock Reservation (FEFO/FIFO)` -> `Delivery Order / Surat Jalan` -> `Stock Deduction (Inventory Ledger OUT)` -> `Sales Invoice` -> `Account Receivable` -> `Collection / Payment (Cash/Transfer/Giro)` -> `Auto Accounting Journal`.

### C. Inventory & Valuation
Setiap pergerakan barang (Receiving, Delivery, Transfer Gudang/Cabang, Retur, Stock Opname/Adjustment) **wajib** menghasilkan baris baru pada `inventory_ledger` (*append-only*) dan memperbarui `stock_balances` dalam satu transaksi database dengan *row-level lock*.

### D. Approval Matrix
Aturan persetujuan bersifat data-driven berdasarkan kombinasi:
- Jenis dokumen (`PO`, `SO`, `ADJ`, `PAYMENT`, `DISCOUNT_OVERRIDE`).
- Rentang nominal transaksi (`min_amount`, `max_amount`).
- Cabang / divisi.
- Jabatan / role pemberi persetujuan (multi-level berurutan).

### E. Period Closing & Immutability
Transaksi yang berada pada tanggal dalam periode berstatus `CLOSED` ditolak di level domain & database. Koreksi atas dokumen `POSTED` wajib melalui dokumen retur atau jurnal pembalik pada periode terbuka aktif.
