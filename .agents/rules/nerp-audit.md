# NERP APPLICATION AUDIT — PERMANENT WORKSPACE RULES

## Scope
Berlaku untuk seluruh proses audit kualitas, pencarian bug, verifikasi rilis, serta pengelolaan jejak audit & diagnostik di repositori NERP Enterprise V3.

## Non-Negotiable Audit Rules
1. **Skill-First Evidence-Based Auditing**: Setiap permintaan audit, review kesiapan produksi, atau investigasi bug lintas modul wajib membaca dan menerapkan `.agents/skills/nerp-enterprise-v3-application-audit/SKILL.md`.
2. **Zero Fabrication & Mandatory Labels**: Setiap temuan wajib dilabeli `Verified`, `Suspected`, atau `Unknown` dengan referensi `file:line` atau output command aktual. Dilarang mengklaim build, test PostgreSQL 16, kompilasi WPF Windows, atau build APK Android berhasil jika tidak benar-benar dijalankan.
3. **Anti-False-Confidence Gate**: Test InMemory tidak boleh diklaim membuktikan runtime PostgreSQL 16; string-grep tidak boleh diklaim membuktikan kompilasi atau round-trip DTO; dan stub UI/Worker wajib dilaporkan jujur sebagai defect terbuka.
4. **Strict P0 Release Blocker Policy**: Dilarang mengklaim aplikasi atau rilis siap produksi (*production-ready*) selama masih ada temuan **P0 (Kritis)** terbuka pada scope rilis tersebut.
5. **Immutable Audit & Secret-Free Diagnostics**: Dilarang mematikan `AuditRedactor`, melemahkan sifat *append-only* pada `platform.audit_logs`, atau membocorkan `ConnectionString`, password, token, maupun secret pada endpoint diagnostik (`/api/v1/system/diagnostics`) dan layar WPF.
6. **Living Audit Documentation**: Setiap gelombang perbaikan (`Wave 0..5`) wajib memperbarui `.agents/skills/nerp-enterprise-v3-application-audit/references/master-bug-register-p0-to-p3.md` dan `docs/audit/` agar dokumentasi audit selalu mencerminkan kondisi `HEAD` terkini.
