# NERP Enterprise V3 — Complete AI Engineering Package

Paket ini adalah baseline instruksi dan blueprint untuk membangun NERP Enterprise V3 dengan Google Antigravity pada Windows dan VS Code.

## Isi paket

```text
NERP_Enterprise_V3_Complete_Package/
├── .agents/
│   ├── rules/nerp-architecture.md
│   └── skills/nerp-enterprise-v3-full-production/
│       ├── SKILL.md
│       └── references/
│           ├── decision-register.md
│           ├── engineering-standards.md
│           └── domain-catalog.md
├── docs/
│   ├── 00-product-blueprint.md
│   ├── 01-architecture-blueprint.md
│   ├── 02-domain-modules.md
│   ├── 03-database-blueprint.md
│   ├── 04-api-integration-blueprint.md
│   ├── 05-business-workflows.md
│   ├── 06-accounting-tax-blueprint.md
│   ├── 07-security-compliance.md
│   ├── 08-ui-ux-blueprint.md
│   ├── 09-testing-quality-gates.md
│   ├── 10-devops-hybrid-operations.md
│   ├── 11-roadmap-acceptance.md
│   └── 12-open-decisions-risk-register.md
├── prompts/
│   ├── 00-project-initialization.md
│   ├── 01-repository-audit.md
│   ├── 02-database-design.md
│   ├── 03-module-implementation.md
│   ├── 04-code-review.md
│   └── 05-release-readiness.md
└── scripts/
    ├── setup-workspace.ps1
    └── verify-package.ps1
```

## Instalasi Windows

1. Buat repository/folder proyek, misalnya `D:\PROJECTS\NERP-ENTERPRISE`.
2. Ekstrak isi paket ke folder proyek tersebut. Folder `.agents` harus berada langsung di root repository.
3. Buka folder root tersebut sebagai workspace di Antigravity.
4. Pastikan file berikut ada:
   - `.agents/skills/nerp-enterprise-v3-full-production/SKILL.md`
   - `.agents/rules/nerp-architecture.md`
5. Reload/reopen workspace jika Skill belum terdeteksi.
6. Di Antigravity, buka panel Agent → Customizations → Skills/Rules dan periksa bahwa workspace skill dan rule muncul.
7. Jalankan prompt dari `prompts/00-project-initialization.md`.
8. Untuk tahap pertama, izinkan AI melakukan audit dan membuat dokumen audit saja. Jangan izinkan refactor massal, penghapusan file, perubahan database produksi, atau deployment.

> Catatan: antarmuka Antigravity dapat berubah antarversi. Jika menu berbeda, gunakan dokumentasi resmi Antigravity dan pastikan lokasi folder workspace tetap benar.

## Menjalankan script

Buka PowerShell pada root proyek:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\scripts\verify-package.ps1
```

Script setup opsional untuk membuat struktur dasar:

```powershell
.\scripts\setup-workspace.ps1
```

Jalankan script dari root repository. Script tidak menginstal software, tidak mengubah database, dan tidak menghapus file.

## Aturan penggunaan

- Skill memberi prosedur kerja AI untuk tugas engineering yang relevan.
- Rule memberi batasan permanen proyek yang harus selalu ditaati.
- Blueprint menjelaskan target produk dan desain sistem.
- Prompt adalah instruksi operasional per tahap.
- Semua keputusan yang masih terbuka harus disetujui pemilik produk sebelum implementasi yang berdampak.

## Stack terkunci

C# WPF, ASP.NET Core, PostgreSQL, EF Core + Npgsql, modular monolith, REST/OpenAPI, hybrid deployment. Jangan mengganti stack tanpa persetujuan eksplisit.

## Peringatan penting

Paket ini adalah baseline rekayasa dan spesifikasi awal, bukan sertifikat kepatuhan hukum atau bukti sistem siap produksi. Aturan pajak, e-faktur, privasi, retensi data, dan kewajiban lokal Indonesia harus diverifikasi terhadap regulasi yang berlaku dan penasihat yang kompeten. Jangan mengklaim production-ready sebelum seluruh acceptance gate lulus.
