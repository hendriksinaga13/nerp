# Panduan Build & Distribusi Installer Windows (Inno Setup) — NERP Enterprise V3

Dokumen ini menjelaskan cara membangun file **Setup Wizard Windows (`.exe`)** untuk aplikasi Desktop **NERP Enterprise V3 (`NERP.Desktop.Wpf`)** secara *self-contained* (`win-x64`), sehingga pelanggan **tidak perlu menginstal .NET 8 Runtime terpisah**.

---

## 1. Prasyarat di PC Build (Windows 10/11 64-bit)
1. **.NET 8 SDK** (`dotnet --version` menampilkan `8.0.x`).
2. **Inno Setup 6** (install via PowerShell):
   ```powershell
   winget install JRSoftware.InnoSetup
   ```

---

## 2. Cara Build Installer (1 Perintah)
Dari folder root repository `nerp` di PowerShell:

```powershell
git pull origin main
.\scripts\build-windows-installer.ps1 -Version 3.0.0-rc.1
```

Hasil build otomatis tersimpan di folder `artifacts\installer\`:
- `NERP-Enterprise-V3-Setup-3.0.0-rc.1-win-x64.exe` (Setup Wizard siap kirim ke pelanggan)
- `NERP-Enterprise-V3-Setup-3.0.0-rc.1-win-x64.exe.sha256.txt` (Checksum integritas SHA-256)

---

## 3. Opsi Code Signing (Authenticode PFX — Opsional)
Untuk menghilangkan peringatan *Windows SmartScreen* di PC pelanggan, set environment variable berikut sebelum menjalankan script build (jangan pernah simpan file `.pfx` atau password di dalam git):

```powershell
$env:NERP_CODESIGN_PFX = "C:\secure\nerp-codesign.pfx"
$env:NERP_CODESIGN_PASSWORD = "<password-sertifikat>"
.\scripts\build-windows-installer.ps1 -Version 3.0.0-rc.1
```

---

## 4. Verifikasi Integritas di PC Pelanggan
Sebelum instalasi, tim IT pelanggan dapat memverifikasi checksum file installer:

```powershell
Get-FileHash .\NERP-Enterprise-V3-Setup-3.0.0-rc.1-win-x64.exe -Algorithm SHA256
```

Cocokkan nilai hash-nya dengan isi file `.sha256.txt`. Setelah cocok, klik ganda file `.exe` dan ikuti wizard instalasi (*per-user* atau *all-users*, sudah termasuk shortcut Desktop & Start Menu).
