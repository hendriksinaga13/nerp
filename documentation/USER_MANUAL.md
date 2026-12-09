# USER MANUAL — NERP Enterprise Desktop Application (`v1.0.0`)

Panduan operasional lengkap untuk pengguna **NERP Enterprise Desktop** di seluruh **12 modul bisnis (`M01`–`M12`)**.

---

## 1. Memulai Aplikasi & Autentikasi

1. **Splash Screen & Compatibility Check**: Saat dijalankan, aplikasi memeriksa cache lokal SQLite (SQLDelight) lalu memanggil `GET /api/v1/system/compatibility?clientVersion=1.0.0`. Jika versi aplikasi di bawah batas minimum server, sistem akan menampilkan pesan pembaruan sebelum login.
2. **Login Aman**: Masukkan **Username** dan **Password**. Setelah 5 kali kegagalan berturut-turut, akun terkunci otomatis selama 15 menit (kebijakan brute-force lockout).
3. **Branch Switcher**: Pengguna dengan akses multi-cabang dapat mengganti cabang aktif kapan saja pada pemilih cabang di **Top Bar**. Seluruh layar operasional, dashboard, dan laporan otomatis mengikuti lingkup cabang aktif.
4. **Tema Terang / Gelap**: Klik ikon matahari/bulan pada Top Bar untuk beralih antara Light Mode dan Dark Mode (tersimpan otomatis pada preferensi SQLite lokal).

---

## 2. Navigasi, Identitas Visual & Shortcut Keyboard

- **Sidebar Modular (Kiri)**: Menampilkan modul sesuai *granular permission* akun. Klik logo NERP untuk *collapse/expand* sidebar.
- **Status Bar (Bawah)**: Menampilkan versi aplikasi (`v1.0.0`), status koneksi (**Terhubung ke API v1** / **Mode Offline Terkontrol**), serta jumlah antrean outbox sinkronisasi lokal.

| Shortcut | Fungsi |
|---|---|
| `F2` | Fokus ke Pencarian Global di Top Bar |
| `F3` | Buka / Tutup Panel Filter |
| `F5` | Muat ulang (*Refresh*) data pada layar aktif |
| `Ctrl+N` | Buka form dokumen / master baru pada modul aktif |
| `Ctrl+S` | Simpan perubahan aktif |
| `Ctrl+P` | Cetak dokumen aktif |
| `Esc` | Tutup modal dialog atau batalkan aksi |

> **Proteksi Transaksi Kritis**: Saat proses posting faktur, payroll, closing periode, atau backup berjalan (*Loading Overlay*), seluruh input keyboard diblokir sementara agar tidak terjadi pengiriman ganda.

---

## 3. Panduan Operasional 12 Modul

### M01 — Dashboard Eksekutif
- Pilih granularitas tren (**Harian / Mingguan / Bulanan / Tahunan**) dan cabang aktif.
- Pantau 8 KPI finansial & operasional aktual (Omzet, Laba Kotor/Bersih, Nilai Persediaan, Piutang/Hutang Jatuh Tempo, Saldo Kas/Bank, Target vs Realisasi), grafik tren penjualan, top produk, serta panel **Intelligent Alerts** (`LOW_STOCK`, `NEAR_EXPIRY`, `OVERDUE_AR`, `CREDIT_RISK`, `PENDING_APPROVAL`).

### M02 — Master Data
- **Produk & 3-Satuan**: Setiap produk baru wajib memiliki minimal **3 satuan konversi konsisten** (mis. `PCS` = 1, `BOX` = 12, `CTN` = 144). Pembaruan menggunakan *Optimistic Locking* — jika data berubah oleh pengguna lain, muat ulang sebelum menyimpan.
- **Pelanggan, Supplier, Gudang, Salesman, Rute, Promo, & CoA**: Kelola batas kredit pelanggan, termin pembayaran, aturan harga bertingkat, serta struktur *Chart of Accounts* (header vs akun *postable*).

### M03 — Pembelian (Procurement & P2P)
- Buat **Purchase Order (PO)**; PO melewati nominal batas memerlukan persetujuan supervisor (**Approve**).
- Terima barang melalui **Goods Receiving (GR)** dengan nomor batch dan tanggal kedaluwarsa (*expired date*).
- Posting **Purchase Invoice (PI)**: Sistem menjalankan **Three-Way Matching** (PO vs GR vs PI) secara otomatis dan membentuk hutang AP + jurnal otomatis.

### M04 — Persediaan & Gudang
- Pantau stok real-time per gudang dan batch (**On Hand**, **Reserved**, **Available**) serta valuasi persediaan.
- Seluruh mutasi (Penerimaan, Pengeluaran FEFO/FIFO, Transfer Antar Gudang, Stock Opname) tercatat pada **Inventory Ledger** yang bersifat *append-only* (tidak dapat dihapus).

### M05 — Penjualan (Sales & O2C)
- Buat **Sales Order / Taking Order / Canvas**. Sistem otomatis memvalidasi harga bertingkat, diskon bertingkat, stok tersedia, dan limit kredit pelanggan.
- Proses **Delivery Order (Surat Jalan)** memotong stok berdasarkan **FEFO** dan menjurnal HPP (COGS), dilanjutkan **Sales Invoice** yang memposting pendapatan, PPN Keluaran, dan piutang AR.

### M06 & M07 — Piutang (AR) & Hutang (AP)
- Pantau saldo jatuh tempo dan laporan umur (*Aging* `0–30`, `31–60`, `61–90`, `>90` hari).
- Alokasikan satu pembayaran (Tunai, Transfer Bank, atau Giro) ke satu atau beberapa faktur sekaligus (mendukung pembayaran parsial & lebih bayar). Untuk Giro, gunakan aksi **Cairkan (Clear)** atau **Tolak/Tolak Giro (Bounce)** dengan pembalikan otomatis piutang & jurnal.

### M08 — Keuangan & Akuntansi
- **Jurnal & Reversal**: Tinjau seluruh jurnal otomatis dari modul operasional atau buat **Jurnal Umum Manual** (sistem menolak jurnal tidak seimbang). Koreksi jurnal `POSTED` dilakukan lewat tombol **Reverse** (*Reversing Journal*).
- **Kas & Bank / Rekonsiliasi**: Catat kas masuk/keluar/transfer bank dan lakukan rekonsiliasi terhadap rekening koran.
- **Laporan Keuangan & Pajak**: Buka **General Ledger**, **Trial Balance**, **Balance Sheet**, **Profit & Loss**, **Cash Flow**, dan ringkasan **PPN Masukan/Keluaran** secara real-time.
- **Periode & Closing**: Tutup periode bulanan untuk memindahkan laba bersih ke **Laba Ditahan (`3-2000`)** dan mengunci periode secara permanen dari perubahan transaksi apa pun.

### M09 — KPI & Target Penjualan
- Tetapkan target bulanan per cabang/salesman dan catat kunjungan lapangan (*visit log*).
- Evaluasi **Achievement %**, **Effective Call (EC)**, **Outlet Active (OA)**, **Strike Rate %**, **AOV**, **Gross Margin %**, ranking salesman/cabang, serta klasifikasi **Pareto 80/20 (A/B/C)** produk dan pelanggan.

### M10 — SDM & Payroll (HRM)
- Kelola master jabatan, data karyawan (beserta riwayat promosi/mutasi otomatis), struktur organisasi, absensi & jam lembur, pengajuan/persetujuan cuti, dan penilaian kinerja.
- Pada tab **Payroll & Jurnal**, klik **Buat Payroll Bulan Ini** untuk menghitung gaji/lembur/potongan/PPh 21 presisi `BigDecimal`, lalu klik **Posting GL** untuk membentuk jurnal gaji otomatis (`Dr 6-1000 / Cr 2-1600 & Cr 1-1200`).

### M11 — Laporan & Business Intelligence (BI)
- Pilih salah satu dari **12 Laporan BI** (Penjualan, Pembelian, Persediaan, Keuangan, Profitabilitas, Piutang, Hutang, Pajak, Cabang, Salesman, Performa Produk, Performa Pelanggan) dengan pencarian/sorting dinamis.
- Klik **Export Excel (`.xlsx`)** atau **Export PDF (`.pdf`)**: file biner asli tersimpan otomatis ke direktori **`~/NERP-Exports/`**.

### M12 — Administrasi Sistem, Backup & Sinkronisasi Offline
- **Cabang, Pengguna, Role & Audit Log**: Kelola akses multi-cabang, 44 izin granular, dan telusuri jejak audit *before/after*.
- **Backup & Sinkronisasi**:
  - Buat **Backup Terenkripsi AES-256-GCM**, klik **Verifikasi** (uji checksum SHA-256 & dekripsi) dan **Dry-Run** untuk memastikan kesiapan pemulihan.
  - Pada tabel **Log Sinkronisasi Offline**, tinjau setiap draft Taking Order offline berstatus `CONFLICT_REVIEW` (perubahan harga server atau keterbatasan stok) dan pilih keputusan eksplisit: **Harga Server** (`ACCEPT_SERVER_PRICE`) atau **Buang** (`DISCARD_LOCAL`).
- **Konfigurasi & Sesi**: Pantau `system_configs`, cabut sesi aktif perangkat lain secara jarak jauh (**Cabut Sesi**), dan tinjau **Pusat Notifikasi**.
