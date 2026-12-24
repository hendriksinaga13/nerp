# NERP DESKTOP WPF — PERMANENT WORKSPACE RULES

## Scope
Berlaku untuk seluruh pengembangan antarmuka Desktop Windows pada `src/NERP.Desktop.Core/` dan `src/NERP.Desktop.Wpf/`.

## Non-Negotiable Rules
1. **Zero Hardcoded Dummy Entities**: Dilarang menampilkan nama PT, cabang, gudang, atau transaksi dummy/contoh di UI produksi. Header organisasi wajib memuat data asli dari `NERP.Api` setelah login.
2. **Complete GUI Workflows**: Setiap modul inti ERP (terutama MasterData: UOM, Kategori, Brand, Produk, Customer, Supplier, Price List) wajib memiliki form input GUI langsung di Desktop WPF — pengguna tidak boleh dipaksa menggunakan API/Swagger/SQL manual untuk operasional harian.
3. **Zero-GUID UX**: Semua relasi entitas wajib memakai dropdown (`ComboBox`) berlabel manusia (`Kode — Nama`).
4. **API Client Only & Cross-Platform Core**: Seluruh ViewModel dan HTTP client tinggal di `NERP.Desktop.Core` (`net8.0`), XAML di `NERP.Desktop.Wpf` (`net8.0-windows`), tanpa akses langsung ke PostgreSQL/EF Core.
5. **Decimal-Only & Theme-Safe**: Seluruh angka uang/kuantitas wajib `decimal`, dan seluruh warna XAML wajib memakai `DynamicResource` agar Light/Dark theme konsisten.
6. **Verified Release Gate**: Setiap perubahan UI Desktop wajib lulus `NERP.Foundation.Checks` dan terkompilasi bersih di Windows (`NERP V3 Windows Installer (Inno Setup)`).
