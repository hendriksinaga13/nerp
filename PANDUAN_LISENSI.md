# Panduan Super Simpel Penerbitan Lisensi NERP (Untuk Developer)

Bayangkan sistem lisensi NERP seperti **Gembok & Kunci**:
- **Public Key (`vendor_public.key`)** = **Gembok** → dipasang 1x di server milik klien (`.env`).
- **Private Key (`vendor_private.key`)** = **Kunci Asli** → disimpan **hanya di laptop Anda** sebagai developer (sudah otomatis masuk `.gitignore` agar tidak mungkin bocor ke Git).
- **Token Lisensi (`.lic`)** = **Kartu Akses** yang Anda buat dengan kunci asli Anda, berisi nama PT klien, batas cabang, batas user, dan tanggal kedaluwarsa. Klien tidak bisa mengubah isi kartu akses ini tanpa kunci asli Anda.

---

## Cara Pakai Hanya 3 Langkah (Tanpa Hafal Perintah)

### Langkah 1 — Buka Aplikasi Penerbit Lisensi (Pilih Salah Satu)

#### Opsi A — Paling Simpel (1 File HTML, Tanpa Install JDK/Gradle, 100% Offline)
- Cukup klik 2x file **[`tools/nerp-license-generator.html`](tools/nerp-license-generator.html)** — langsung terbuka di browser (Chrome / Edge / Firefox / Safari), bisa disimpan di desktop atau flashdisk!
- Saat pertama dibuka, kunci Ed25519 otomatis dibuat dan disimpan di browser. Jangan lupa klik **"Backup Private Key"** untuk mengunduh cadangan `vendor_private.key` (dan Anda juga bisa mengimpor `vendor-keys/vendor_private.key` kapan saja di tab **3. Kunci & Riwayat**).

#### Opsi B — Aplikasi Desktop / Terminal via Repo (`vendor-keys/`)
- **Di Windows**: klik 2x file **`terbitkan-lisensi.bat`**
- **Di Linux / macOS**: jalankan **`./terbitkan-lisensi.sh`**
- Program otomatis menginisialisasi folder `vendor-keys/` berisi `vendor_private.key` (rahasia) dan `client-server.env` (`NERP_LICENSE_PUBLIC_KEY=...`).

> Kedua opsi (HTML Offline & Desktop/CLI) menggunakan kriptografi **Ed25519 PKCS#8 / X.509** yang **100% identik** — kunci dan tokennya saling kompatibel sepenuhnya dengan `nerp-server`!

---

### Langkah 2 — Pasang Public Key ke Server Klien (Cukup 1x Saat Install Server Klien)
1. Klik tombol **"Salin .env"** di jendela **NERP Vendor License Studio** (atau buka `vendor-keys/client-server.env`).
2. Tempelkan baris `NERP_LICENSE_PUBLIC_KEY=...` tersebut ke file `.env` di server klien (`nerp-server`).
3. Jalankan / restart `nerp-server`.

---

### Langkah 3 — Buat & Kirim Token Lisensi Setiap Ada Klien Baru / Perpanjangan
1. Di jendela **NERP Vendor License Studio**:
   - Isi **Nama Perusahaan Klien** (mis. `PT Maju Distribusi`).
   - Pilih **Paket Cepat** (`Trial`, `Starter`, `Business`, `Enterprise`, atau `Unlimited`) — angka cabang, user, & hari otomatis terisi (tetap bisa diubah manual).
   - Klik **"Buat Token Lisensi"**.
2. Klik **"Salin Token"** lalu kirim token tersebut ke klien (via WhatsApp / Email / Invoice).
   - Salinan file `.lic` dan rekap seluruh lisensi yang pernah Anda terbitkan otomatis tersimpan rapi di `vendor-keys/licenses/` dan `vendor-keys/issued_licenses.csv`.
3. **Di sisi klien**: Admin klien membuka aplikasi **NERP Desktop** → menu **Administrasi Sistem → Konfigurasi & Sesi → Lisensi Enterprise & Aktivasi** → tempel token → klik **"Aktivasi Lisensi"**.

**Selesai!** Kuota cabang (`maxBranches`), kuota pengguna (`maxUsers`), dan masa berlaku otomatis aktif dan dijaga oleh server.
