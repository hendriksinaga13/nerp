# NERP SFA Android — World-Class Feature Matrix (Wave 1 – Wave 3)

Peta fitur lengkap aplikasi **NERP SFA Android (`id.nerp.sfa`)** yang disusun bertahap mengikuti standar aplikasi SFA distributor internasional.

---

## Wave 1 — Core Field Operations (MVP Produksi, Patuh Penuh ADR-012 / ADR-013)

| Modul / Fitur | Perintah Sync / API | Deskripsi Fungsional | Offline? |
| :--- | :--- | :--- | :---: |
| **1. Login & Registrasi Perangkat** | `POST /api/v1/auth/login` | Login dengan Server URL, Tenant Code, Username, Password, dan Nama HP; registrasi `deviceKey` unik & penyimpanan token terenkripsi (`EncryptedSharedPreferences`). | Online (awal) |
| **2. Download & Cache Katalog Lokal** | `GET /api/v1/masterdata/{customers,products,price-lists}` & `GET /api/v1/sfa/policy` | Mengunduh master pelanggan, katalog produk, daftar harga, dan kebijakan offline (`MaxOfflineGraceHours`, `MaxOfflineOrderExposure`) ke Room SQLite (*read-only cache*). | Online → Read Offline |
| **3. Beranda Sales & Status Sync** | `GET /api/v1/sfa/health/{deviceId}` | Ringkasan status Online/Offline, jumlah antrean pending, progress bar *Offline Order Exposure* vs batas kebijakan tenant, sisa *grace period*, tombol **Sync Sekarang** & **Refresh Katalog**. | ✅ Ya |
| **4. Check-In Kunjungan Toko (GPS)** | `SALES_VISIT_CHECKIN` | Pilih toko dari cache offline, ambil koordinat **GPS** real-time (dengan deteksi *mock location*), isi catatan kunjungan & waktu lokal UTC. | ✅ Ya |
| **5. Pendaftaran Outlet Baru (NOO)** | `OUTLET_REGISTRATION` | Daftarkan toko/pelanggan baru langsung di lapangan (*New Outlet Opening*): Nama Outlet, Nama Pemilik/PIC, No. HP, Alamat, Kategori/Channel, Koordinat GPS (*anti-mock*), dan catatan — masuk status *pending verification* kantor pusat. | ✅ Ya |
| **6. Taking Order (Draft Sales Order)** | `DRAFT_SALES_ORDER` | Pilih pelanggan, tambah beberapa produk + kuantitas + harga satuan (`BigDecimal`-only), estimasi subtotal, peringatan real-time jika total melampaui `MaxOfflineOrderExposure`. | ✅ Ya |
| **7. Penagihan Lapangan (Collection)** | `FIELD_COLLECTION_RECEIPT` | Catat pembayaran dari pelanggan (referensi nomor faktur, nominal `BigDecimal`, metode Tunai/Transfer/Giro, catatan) berstatus *pending verification* di kantor pusat. | ✅ Ya |
| **8. Proof of Delivery (POD)** | `PROOF_OF_DELIVERY` | Konfirmasi serah terima barang oleh pengemudi/sales (No. Surat Jalan/Manifest, status `Delivered` / `PartialRejected`, nama penerima, catatan selisih). | ✅ Ya |
| **9. Outbox Queue & WorkManager Auto-Sync** | `POST /api/v1/sfa/sync/batch` | Antrean transparan per transaksi (`PENDING`, `APPLIED`, `DUPLICATE_IGNORED`, `CONFLICT_REVIEW`, `REJECTED_POLICY`) + alasan server; auto-sync otomatis saat internet kembali. | ✅ Ya |
| **10. Remote Device Revocation Guard** | `401 IAM_SESSION_REVOKED` | Jika admin mencabut akses HP dari kantor pusat, aplikasi langsung menghentikan sync, membersihkan token lokal, dan mengunci kembali ke layar Login. | ✅ Otomatis |

---

## Wave 2 — Enterprise Field Controls & Anti-Fraud (Rencana Tahap Berikutnya)

| Fitur | Deskripsi |
| :--- | :--- |
| **Geofencing Radius Toko** | Validasi jarak GPS sales terhadap titik koordinat master pelanggan (misal maksimal 100 meter) dengan alasan wajib jika di luar radius. |
| **Foto Bukti Kunjungan & POD + E-Signature** | Kamera terintegrasi (kompresi gambar + watermark waktu/GPS) dan tanda tangan digital penerima di layar HP. |
| **Scan Barcode Kamera (ML Kit / CameraX)** | Scan barcode SKU produk langsung lewat kamera HP saat *taking order* atau cek stok toko. |
| **Rencana Kunjungan Harian (Beat Plan / Call Plan)** | Daftar jadwal kunjungan harian per sales, persentase *Effective Call (EC)*, dan *Call Compliance*. |
| **Bluetooth Thermal Printer (58mm / 80mm)** | Cetak struk tanda terima sementara (*draft order* / tanda terima penagihan) langsung ke printer thermal Bluetooth ESC/POS. |

---

## Wave 3 — Advanced FMCG, Van Sales & Analytics (Skala Enterprise Lanjut)

| Fitur | Deskripsi |
| :--- | :--- |
| **Van Sales / Canvas Stock** | Pengelolaan stok di dalam mobil kanvas (Load → Sell → Unload/Reconcile) terintegrasi dengan modul `Distribution` & `Inventory`. |
| **Optimasi Rute & Peta Pelanggan** | Urutan rute kunjungan optimal untuk efisiensi BBM dan waktu tempuh sales. |
| **Target & KPI Sales Real-Time** | Dashboard pencapaian omzet bulanan, *SKU active outlet*, dan insentif sales langsung di HP. |
| **Biometric Unlock & Certificate Pinning** | Kunci aplikasi dengan sidik jari/FaceID serta *SSL Certificate Pinning* ketat untuk domain cloud produksi. |
