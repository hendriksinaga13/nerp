# NERP ENTERPRISE V3 — PERMANENT WORKSPACE RULES

## Product identity
Repository ini khusus untuk NERP Enterprise V3, platform ERP/distribution untuk berbagai tipe distributor.

## Locked technology decisions
- Desktop client: C# WPF.
- Backend: ASP.NET Core.
- Database: PostgreSQL.
- ORM/data access: Entity Framework Core + Npgsql.
- Architecture: Modular Monolith.
- API: REST + OpenAPI.
- Deployment: Hybrid (central platform plus controlled edge/offline capability).
- Scale target: Enterprise.
- Target market: All distributor types.

## Non-negotiable engineering rules
1. Jangan mengganti stack atau arsitektur tanpa persetujuan eksplisit pemilik produk.
2. Jangan mencampur NERP dengan produk NAGA POS atau keputusan stack proyek lain.
3. WPF adalah presentation client; business rules dan otorisasi utama berada di backend/domain.
4. Desktop client tidak boleh terhubung langsung ke database produksi.
5. Semua tenant-owned data wajib memiliki tenant boundary yang dapat ditegakkan.
6. Transaksi kritis wajib atomic, konsisten, idempotent, dan dapat diaudit.
7. Ledger stok dan jurnal akuntansi yang sudah posted tidak boleh diedit atau dihapus; koreksi menggunakan reversal/adjustment yang terlacak.
8. Semua perubahan skema wajib melalui migration yang direview dan diuji.
9. Jangan menyimpan secret, password, token, private key, atau connection string sensitif di source control.
10. Jangan mengarang kebijakan bisnis, costing, pajak, pembulatan, atau akuntansi.
11. Jangan mengklaim build/test/security scan berhasil jika belum benar-benar dijalankan.
12. Jangan mengklaim production-ready tanpa seluruh release gate yang ditetapkan.
13. Inspeksi repository dan pola yang sudah ada sebelum mengubah kode.
14. Pertahankan fungsi yang berjalan; perubahan harus bertahap, terukur, dan dapat direview.
15. Hindari destructive command, data migration produksi, dan deployment tanpa persetujuan eksplisit.
16. Gunakan decimal/numeric untuk uang dan kuantitas; jangan gunakan floating point untuk nilai finansial.
17. Semua API harus memvalidasi input, otorisasi, tenant scope, concurrency, dan idempotency sesuai kebutuhan.
18. Jangan menggunakan last-write-wins untuk konflik stok, pembayaran, atau jurnal keuangan.
19. Setiap keputusan penting dicatat sebagai ADR dengan status Accepted/Proposed/Deprecated.
20. Jika informasi tidak cukup, nyatakan asumsi dan ajukan satu pertanyaan paling penting; jangan menyamarkan asumsi sebagai fakta.

## Work discipline
- Read the NERP skill before substantial engineering work.
- Inspect → summarize evidence → plan → implement small increments → build/test → review → document.
- Jangan melakukan implementasi besar sebelum audit dan persetujuan rencana.
- Laporkan file yang diubah, alasan, risiko, command yang dijalankan, hasil aktual, dan pekerjaan tersisa.

## Definition of done
Pekerjaan selesai hanya jika acceptance criteria spesifik terpenuhi, build/test yang relevan dijalankan, hasilnya dilaporkan secara jujur, dokumentasi diperbarui, dan tidak ada risiko kritis yang disembunyikan.
