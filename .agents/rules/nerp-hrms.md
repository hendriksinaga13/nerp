# NERP HRMS ENTERPRISE (15 PILLARS) — PERMANENT WORKSPACE RULES

## Identity & Module Ownership
- Modul HRMS resmi NERP Enterprise V3 berada di **`src/NERP.Modules.Hr/`** dengan skema PostgreSQL 16 **`hr`** (skema ke-13) dan tab Desktop WPF **`HRMS & Payroll` (`Alt+H`)**.
- Referensi standar wajib: **`.agents/skills/nerp-hrms-enterprise-standards/SKILL.md`** dan **`docs/adr/ADR-027-hrms-enterprise-15-pillar-and-gl-integration.md`**.

## Non-Negotiable Engineering & Compliance Rules
1. **Strict Modular Monolith Isolation (`ARCH-013`)**: `NERP.Modules.Hr` hanya boleh mereferensikan `NERP.Domain.Shared` dan `NERP.BuildingBlocks.Application`. Komunikasi ke `NERP.Modules.Finance` (posting Jurnal GL) dan `NERP.Modules.Identity` (revokasi akun/device saat offboarding) wajib melalui port interface di `NERP.Modules.Hr.Application` yang dijembatani di `NERP.Api/Adapters/HrPortsAdapter.cs`.
2. **Pemisahan IAM vs HR**: Akun login (`iam.users`) dan profil karyawan (`hr.employees`) wajib terpisah (tautan opsional `user_id` saja). Role operasional cabang umum tidak boleh diberi akses `hr:payroll:*`, `hr:talent:*`, `hr:succession:*`, atau `hr:wellness:*`.
3. **Decimal-Only Money & Time Calculations**: Seluruh gaji, tunjangan, lembur, BPJS, PPh 21 TER, benefit, dan pesangon wajib menggunakan `decimal` (`NUMERIC(18,4)` di PostgreSQL). Dilarang keras memakai `float` atau `double`.
4. **Effective-Dated Statutory Policy**: Tarif BPJS Kesehatan/TK, bracket PPh 21 TER A/B/C, UMP/UMK wilayah, dan divisor lembur tidak boleh di-hardcode sebagai konstanta kaku di logika bisnis — wajib dibaca dari kebijakan efektif per Legal Entity/Territory.
5. **Segregation of Duties (SoD) & Immutability**:
   - Creator Payroll (`hr:payroll:run`) dilarang menyetujui/posting Payroll yang sama (`hr:payroll:approve` → `403 HR_SOD_VIOLATION`).
   - `hr.payroll_runs` berstatus `Posted` dan seluruh `hr.payroll_items` bersifat immutable (`REVOKE UPDATE, DELETE` untuk `nerp_app`).
   - Pengaju cuti, lembur, dan job requisition dilarang menyetujui pengajuannya sendiri (`403`).
6. **PII, Salary & Medical Privacy**: `AuditRedactor` wajib menyensor `nik`, `ktp`, `npwp`, `bankAccount`, `bpjs`, `salary`, `baseSalary`, `grossPay`, `netPay`, `takeHomePay`, `severance`, `medical`, dan `diagnosis`. Survei pulse wellness (`hr.wellness_pulse_responses`) wajib 100% anonim (tanpa kolom `employee_id`).
7. **Universal PostgreSQL 16 `FORCE RLS`**: Seluruh tabel `hr.*` wajib memiliki `ENABLE` + `FORCE ROW LEVEL SECURITY` fail-closed berbasis `app.current_tenant_id` dan diverifikasi live pada CI `verify-live-postgres16` dengan role `nerp_app (NOBYPASSRLS)`.
8. **Desktop WPF Zero-GUID & Theme Safety**: `HrView.xaml` dan `HrTabViewModel` wajib 100% API-client-only, bebas GUID mentah, bebas data dummy, dan 0 warna hex hardcode (100% `{DynamicResource}`).
