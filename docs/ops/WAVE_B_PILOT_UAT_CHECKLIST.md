# Wave B — Panduan Eksekusi Windows, Staging Online & Pilot UAT Checklist

Dokumen ini adalah panduan eksekusi **Wave B** di lingkungan target Anda (**PC Windows 10/11** & **Server Staging Linux/Docker online**) setelah **PR #6** di-merge ke `main`.

---

## Bagian 1 — Eksekusi di PC Windows 10/11 (1 Perintah)
Prasyarat: **.NET 8 SDK** + **Inno Setup 6** (`winget install JRSoftware.InnoSetup`) + koneksi internet (untuk restore `Npgsql.EntityFrameworkCore.PostgreSQL`).

```powershell
git checkout main
git pull origin main
.\scripts\run-wave-b-windows.ps1 -Version 3.0.0-rc.1
```

Script di atas otomatis menjalankan:
1. `dotnet restore` & `dotnet build NERP.Windows.sln -c Release` (termasuk `NERP.Desktop.Wpf`).
2. `dotnet restore` & `dotnet build src/NERP.Persistence.Postgres` (EF Core 8 + Npgsql online).
3. `dotnet list NERP.Windows.sln package --vulnerable --include-transitive`.
4. 76 automated checks (`NERP.Foundation.Checks`).
5. Build installer self-contained `artifacts\installer\NERP-Enterprise-V3-Setup-3.0.0-rc.1-win-x64.exe` + `.sha256.txt` + bukti `artifacts\wave-b-windows-evidence.txt`.

*(Opsional Authenticode Signing: set `$env:NERP_CODESIGN_PFX` dan `$env:NERP_CODESIGN_PASSWORD` sebelum menjalankan script.)*

---

## Bagian 2 — Eksekusi di Server Staging Online (1 Perintah)
```bash
git pull origin main
cp deploy/.env.prod.example deploy/.env.prod
# Edit deploy/.env.prod dan isi password kuat + NERP_JWT_SECRET acak (>= 64 karakter)
bash scripts/run-wave-b-staging.sh
```
Docker Compose akan otomatis membuat role non-superuser `nerp_app` (`NOBYPASSRLS`), menjalankan **12 migrasi PostgreSQL 16**, dan menyalakan `NERP.Api` di port `8080`.

---

## Bagian 3 — Checklist Pilot UAT (Desktop WPF di Windows)
- [ ] **Instalasi**: Jalankan `NERP-Enterprise-V3-Setup-3.0.0-rc.1-win-x64.exe` di PC Windows bersih tanpa .NET 8 terpasang; pastikan shortcut Desktop & Start Menu terbuat.
- [ ] **Login & Version Check**: Pilih profil server → klik **Test (/ready)** → pastikan muncul `Terhubung (/ready OK) — Server v3.0.0-rc.1 (Kompatibel)`.
- [ ] **Theme & Keyboard**: Uji `Ctrl+Shift+T` (Light ↔ Dark), `Alt+1..0` pindah 10 modul, dan `Enter` pindah kolom.
- [ ] **Master Data & Barcode**: Buat produk baru + scan barcode dengan USB HID scanner.
- [ ] **Inventory**: Pilih produk dari `ComboBox` lookup → Post Receipt → pastikan saldo muncul di `DataGrid`.
- [ ] **Procurement**: Pilih Supplier & Produk dari `ComboBox` → Buat PO → uji SoD approval.
- [ ] **Sales O2C & Print**: Pilih Customer, Price List, Produk → Buat SO → uji preview **A4** dan **Half-A4**.
- [ ] **Finance GL**: Uji blokir jurnal tidak seimbang (`Dr != Cr`) → Post jurnal seimbang → muat **Trial Balance**.
- [ ] **Pajak & Coretax**: Terbitkan Faktur Pajak (DPP Nilai Lain 11/12) → Export **Coretax CSV & XML**.
- [ ] **Executive BI**: Generate Executive KPI Snapshot → verifikasi Gross Margin % dan SHA-256 Lineage.
