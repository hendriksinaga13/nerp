# ADR-003: Kebijakan Offline Mode & Resolusi Konflik Sinkronisasi

- **Status**: Accepted
- **Tanggal**: 2026-12-09
- **Konteks**: NERP mendukung operasional offline terkontrol menggunakan SQLDelight/SQLite lokal, tetapi `NERP.txt` (#8) melarang pendekatan naive *last-write-wins* dan melarang penimpaan stok maupun saldo secara diam-diam.

## Keputusan
Menggunakan arsitektur **Local Cache + Outbox Queue + Policy-by-Entity-Type**:

| Jenis Data / Transaksi | Mode Offline | Kebijakan Sinkronisasi & Konflik |
|---|---|---|
| Master Data (Produk, Harga, Pelanggan, Cabang) | Read-only cache lokal (SQLDelight) | **Server-Authoritative**: client menarik delta terbaru; edit master hanya dilakukan saat online. |
| Taking Order / Draft Sales Order | Boleh dibuat offline dengan client-generated UUID + `Idempotency-Key` | Masuk status `PENDING_SYNC`. Saat online dikirim ke server; server memvalidasi ulang harga berlaku, stok tersedia, dan limit kredit. Jika konflik (stok kurang / limit terlampaui / harga berubah), ditandai `CONFLICT_REVIEW` di *Synchronization Log* untuk keputusan pengguna — **tidak pernah ditimpa diam-diam**. |
| Posting Faktur, Mutasi Stok, Pembayaran, Jurnal, Closing | **Dilarang offline** (ditahan sampai server tersedia) | Wajib validasi real-time server + transaksi ACID PostgreSQL. |

## Konsekuensi
- Integritas stok dan laporan keuangan tetap 100% terjaga tanpa potensi *split-brain*.
- Desktop menampilkan indikator koneksi **Online / Offline** dan penghitung antrean sinkronisasi secara persisten di Top Bar & Status Bar.
