# NERP Desktop WPF — Enterprise UX & Completeness Checklist

Daftar periksa wajib setiap kali membuat atau memodifikasi layar di `src/NERP.Desktop.Wpf/` dan `src/NERP.Desktop.Core/`.

## 1. Data & Identity Integrity
- [ ] **Nol Data Dummy**: Tidak ada string perusahaan/cabang palsu (`"PT Default Nusantara"`, `"PT Distribusi Timur"`, dll.) di `ShellViewModel` atau layar mana pun.
- [ ] **Auto-Hydrate Organisasi**: Setelah Login / First-Run Setup, header otomatis memuat daftar Legal Entity & Branch asli dari `GET /api/v1/platform/legal-entities` dan `GET /api/v1/platform/branches` (dan otomatis membuat/menampilkan nama perusahaan tenant bila Legal Entity belum ada).
- [ ] **Tenant Isolation**: Semua request memakai JWT Bearer; tidak pernah mengirim spoofing `X-Tenant-Id`.

## 2. CRUD & Zero-GUID Usability
- [ ] **MasterData Lengkap**:
  - [ ] Buat **Satuan (UOM)** (`POST /api/v1/masterdata/uoms`)
  - [ ] Buat **Kategori** (`POST /api/v1/masterdata/categories`)
  - [ ] Buat **Brand** (`POST /api/v1/masterdata/brands`)
  - [ ] Tombol cepat **1-Klik Setup Default (`PCS`, `UMUM`, `STANDARD`)** untuk pengguna baru
  - [ ] Buat **Produk** (`POST /api/v1/masterdata/products`) dengan dropdown Satuan, Kategori, Brand + opsional Barcode (`POST /api/v1/masterdata/products/{id}/barcodes`)
  - [ ] Buat **Customer** (`POST /api/v1/masterdata/customers`) dengan Kode, Nama, Credit Limit, Termin
  - [ ] Buat **Supplier** (`POST /api/v1/masterdata/suppliers`) dengan Kode, Nama, Termin
  - [ ] Buat **Price List** (`POST /api/v1/masterdata/price-lists`) & **Harga Produk** (`POST /api/v1/masterdata/price-lists/{id}/items`)
- [ ] **Auto-Refresh**: Setelah berhasil menyimpan data baru, `DataGrid` dan seluruh dropdown lookup langsung diperbarui otomatis.
- [ ] **Zero-GUID**: Tidak ada input `Guid` mentah yang wajib diketik pengguna.

## 3. Ergonomics & Accessibility (Fluent / WCAG 2.1 AA)
- [ ] Label jelas dalam **Bahasa Indonesia** yang familiar bagi staf toko/distributor.
- [ ] Kontras warna mendukung **Light Theme** dan **Dark Theme** (`DynamicResource` brushes, nol hardcoded black/white text).
- [ ] Validasi input ramah di sisi klien sebelum kirim ke server + pesan sukses/error jelas di `StatusMessage`.
- [ ] Nilai uang memakai tipe `decimal` dan format `N2`.

## 4. Testing & Packaging Gate
- [ ] ViewModel diuji live terhadap `NERP.Api` melalui `NERP.Foundation.Checks`.
- [ ] XAML & `.exe` diverifikasi terkompilasi bersih di `windows-latest` (`NERP V3 Windows Installer (Inno Setup)`).
