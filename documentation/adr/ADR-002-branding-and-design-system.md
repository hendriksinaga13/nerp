# ADR-002: Identitas Visual & Refactoring Design System NERP

- **Status**: Accepted
- **Tanggal**: 2026-12-09
- **Konteks**: Audit terhadap 3 lampiran menemukan perbedaan aksen warna (`NERP.txt` menyebut Accent Green terbatas, `nerp-design.zip` mendefinisikan Navy + Orange `#F58A1F`, sedangkan logo PNG bernuansa Navy gelap + Putih/Silver) serta beberapa bug pada kode Kotlin `nerp-design.zip` (warna hardcode yang rusak di Dark Mode, `NerpLoadingOverlay` tidak mencegat keyboard event, `painterResource` JVM lama deprecated, dan folder `fonts/` kosong).

## Keputusan
1. **Palet Warna Terpusat**: Mempertahankan sistem warna terstruktur dari `nerp-design.zip`:
   - **Deep Navy (`#0A1F44`–`#14397A`)** sebagai struktur & aksi utama (`Primary`).
   - **Orange (`#F58A1F`)** terbatas hanya untuk aksi bernilai dokumen/uang (`Accent`), progress bar, dan cincin fokus keyboard.
   - **Emerald Green (`#1E8E5A`)** untuk indikator status positif/pertumbuhan/sukses.
   - Seluruh warna dikelola melalui `NerpPalette` + `CompositionLocalProvider(LocalNerpColors)` untuk tema Terang dan Gelap.
2. **Komponen & Aksesibilitas Desktop**:
   - Memperbaiki `NerpButtons.kt` dan `NerpLoading.kt` agar 100% adaptif Dark Mode, memiliki efek hover, `TooltipArea`, dan `onPreviewKeyEvent { true }` di `NerpLoadingOverlay`.
3. **Aset Ikon & Logo**:
   - Mengonversi 31 ikon SVG dari `nerp-design.zip` beserta ikon fondasi tambahan ke Android Vector Drawable XML di **Compose Multiplatform Resources (`composeResources/drawable/`)** sehingga menggunakan API resmi modern tanpa warning *deprecated* dan mewarisi `tint` secara native.
   - Menghasilkan varian transparan & ikon persegi `1:1` dari logo PNG lampiran untuk Splash Screen, Sidebar, dan `jpackage` installer.
