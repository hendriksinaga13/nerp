# NERP Enterprise V3 — Database Engineering Skill

Skill siap dipasang untuk Google Antigravity dan lingkungan agent yang mendukung format `SKILL.md`.

## Isi paket
- `SKILL.md` — instruksi utama AI.
- `references/` — arsitektur, standar PostgreSQL, katalog domain, invariant, security/hybrid, decision register, roadmap, data dictionary, SQL patterns.
- `prompts/` — prompt siap pakai untuk audit, desain, implementasi, dan review.
- `templates/` — template ADR dan checklist review tabel.

## Instalasi Antigravity (workspace)

Ekstrak folder skill ini ke root proyek NERP:

```text
<NERP-ROOT>/
  .agents/
    skills/
      nerp-enterprise-v3-database-engineering/
        SKILL.md
        README.md
        references/
        prompts/
        templates/
```

Pastikan `SKILL.md` langsung berada di dalam folder skill, bukan di subfolder tambahan.

Buka root proyek tersebut di Antigravity. Periksa Customizations/Skills jika perlu, lalu panggil:

```text
/nerp-enterprise-v3-database-engineering
```

Untuk memulai dengan aman, gunakan isi `prompts/01-initialize-database-work.md`. Prompt itu memerintahkan audit read-only terlebih dahulu.

## Instalasi global (opsional)

Salin folder skill ke lokasi skill global yang didukung versi Antigravity yang digunakan. Untuk pekerjaan NERP, workspace scope lebih disarankan agar skill ikut version control bersama proyek.

## Cara penggunaan

1. Aktifkan skill.
2. Jalankan audit read-only.
3. Review hasil audit.
4. Setujui ADR dan paket domain.
5. Desain ERD/data dictionary.
6. Implementasi migration dan EF Core.
7. Jalankan tes PostgreSQL.
8. Lakukan review keamanan, performa, backup dan restore.
9. Baru ajukan production acceptance.

## Catatan penting
Paket ini adalah standar desain dan instruksi engineering, bukan bukti bahwa database telah dibuat, diuji, atau siap produksi. Keputusan OPEN/PROVISIONAL harus disetujui pemilik produk/bisnis.
