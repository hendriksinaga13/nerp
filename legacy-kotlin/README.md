# NERP Legacy Kotlin (V1/V2 — Arsip Koeksistensi)

Folder ini menyimpan modul-modul **Kotlin Desktop/Server versi lama (V1/V2)** (`nerp-desktop`, `nerp-server`, `nerp-shared`, `nerp-license`, `nerp-testing`) yang dipisahkan dari root repository agar struktur project tetap bersih dan rapi sesuai [`ADR-023`](../docs/adr/ADR-023-phase1-foundation-and-coexistence.md).

## Peta Struktur Utama Repository
- **Root (`src/`, `tests/`, `NERP.sln`, `NERP.Windows.sln`)** — **NERP Enterprise V3 (C# .NET 8 + WPF + ASP.NET Core 8 + EF Core 8/Npgsql + PostgreSQL 16 RLS)** *(Aktif & Produksi)*.
- **`mobile/nerp-sfa-android/`** — **NERP SFA Android Native (Kotlin 2.x + Jetpack Compose + Room + WorkManager)** *(Aktif — Aplikasi Sales Lapangan)*.
- **`legacy-kotlin/`** — **Arsip NERP Kotlin Desktop/Server lama (V1/V2)** *(Dibekukan / hanya sebagai referensi)*.
