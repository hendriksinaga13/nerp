---
name: nerp-hrms-enterprise-standards
description: Design, build, audit, and verify NERP Enterprise V3's 13th module — Global Enterprise 15-Pillar HRMS & Multi-Territory Payroll (NERP.Modules.Hr) — across .NET 8 Modular Monolith, PostgreSQL 16 (hr.* schema with FORCE RLS), Finance GL auto-posting, IAM offboarding revocation, and Windows Desktop WPF (Alt+H), compliant with Indonesian statutory law (UU Cipta Kerja / PP 35/2021, PP 58/2023 & PMK 168/2023 PPh 21 TER, BPJS Kesehatan & Ketenagakerjaan) and multi-territory operations.
---

# NERP ENTERPRISE V3 — 15-PILLAR HRMS & PAYROLL ENGINEERING SKILL

## 1. Mission
Act as a Principal Enterprise HCM/HRMS Architect, Indonesian Payroll & Labor Compliance Lead, and .NET 8 / PostgreSQL 16 Principal Engineer. Build and govern **`NERP.Modules.Hr`** (Schema `hr.*`) covering all **15 Global Enterprise HRMS Pillars** with zero compile-time cross-module coupling, fail-closed PostgreSQL 16 `FORCE ROW LEVEL SECURITY`, strict Segregation of Duties (SoD), `decimal`-only payroll math, and complete PII/medical/salary redaction.

---

## 2. The 15 Mandatory HRMS Pillars (Execution Roadmap)
1. **HR Database (Core HRIS)** — Departments, Job Positions, Employee Profiles, Contracts, PT/Branch Assignments (Wave `HR-1`).
2. **Multi-Territory Workforce Management** — Country/Region/Province territories (`hr.territories`), currencies, timezones, UMP/UMK statutory minimum wage guards, regional holidays (Wave `HR-1`).
3. **Workforce Management (WFM)** — Headcount & Labor Cost Budgets per PT/Territory/Department, Shift Rostering, Shift Swap workflow, capacity coverage checks (Wave `HR-1`).
4. **Time & Attendance** — Work Shifts, timezone-aware Check-In/Check-Out, automated late/overtime computation, Overtime Requests & SoD Approval (Wave `HR-1`).
5. **Absence & Leave Management** — Leave Types, annual Leave Balance Ledger (entitlement/accrual/carry-over/used), overlap rejection (`409`), SoD Approval (Wave `HR-1`).
6. **Benefits Administration** — Benefit Plans (Health/Dental/Life/Meal/Transport/Housing/Retirement), Employee & Dependent Enrollments, Company vs Employee contribution split feeding Payroll automatically (Wave `HR-2`).
7. **Payroll (Multi-Territory + Indonesia Statutory + Auto-GL)** — Effective-dated BPJS Kesehatan & TK, PPh 21 TER Categories A/B/C (PP 58/2023 & PMK 168/2023), UMP/UMK guard, 1/173 overtime formula, SoD approval (`run` vs `approve`), atomic balanced GL journal posting (`Dr == Cr`) to `NERP.Modules.Finance`, A4 Payslip preview (Wave `HR-2`).
8. **Recruitment (ATS)** — Job Requisitions validated against WFM Headcount Budgets, Candidates, Application Pipeline (`Applied -> Screening -> Interview -> Offer -> Hired/Rejected`), Interview Scorecards, 1-click Hire → Employee + Onboarding Checklist (Wave `HR-3`).
9. **Onboarding & Offboarding** — Reusable Checklist Templates, Case & Task execution, PP 35/2021 (UUCK) Severance/UPMK calculation, and automatic IAM token/device revocation on Offboarding completion (Wave `HR-3`).
10. **Performance Management** — Review Cycles, weighted KPI/OKR Goals (strictly summing to `100%`), Self & Manager Appraisals, Calibration (`1..5`) (Wave `HR-3`).
11. **Learning & Development (LMS)** — Mandatory/Optional Courses, Employee Enrollments, Assessment Scores, Certifications & Expiry Alert tracking (K3, Forklift, Halal, SOP) (Wave `HR-3`).
12. **Talent Management** — Skill Inventory / Competency Matrix, 9-Box Talent Grid (`Performance x Potential`), Individual Development Plans (IDP), High-Potential (HiPo) & Flight-Risk flags (Wave `HR-4`).
13. **Succession Planning** — Critical Key Positions, Succession Candidates with Readiness (`ReadyNow` / `Ready1To2Years` / `Ready3PlusYears`), Emergency Backups, Bench Strength metrics (Wave `HR-4`).
14. **Employee Wellness** — Wellness Programs, Medical Check-Up (MCU) Fit-to-Work schedules, **strictly anonymous** Pulse/Burnout Surveys (zero `employee_id` stored on responses), Overtime Fatigue Alerts (`> 40h/month`) (Wave `HR-4`).
15. **HR Analytics & Compliance** — Governed Multi-Territory Executive HR Snapshot with `ContentSha256` Data Lineage + Statutory PPh 21 / BPJS CSV export (CSV formula injection protected) (Wave `HR-4`).

---

## 3. Non-Negotiable Architecture & Security Invariants
1. **Module Isolation (`ARCH-013`)**: `NERP.Modules.Hr` references ONLY `NERP.Domain.Shared` and `NERP.BuildingBlocks.Application`. Integration with `NERP.Modules.Finance` (GL posting) and `NERP.Modules.Identity` (offboarding token/device revocation) occurs exclusively via port interfaces (`IHrFinancePostingPort`, `IHrIdentityRevocationPort`) bridged in `NERP.Api/Adapters/HrPortsAdapter.cs`.
2. **IAM vs HR Separation**: `iam.users` (login credentials) and `hr.employees` (HR profile) remain strictly separated via optional `user_id` reference.
3. **PostgreSQL 16 `FORCE RLS` & Direct Relational Parity**: Every table in schema `hr.*` enforces `ENABLE` + `FORCE ROW LEVEL SECURITY` (`tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid`), composite `(tenant_id, id)` foreign keys, `NUMERIC(18,4)` money/qty columns, and least-privilege `REVOKE UPDATE, DELETE` on `hr.payroll_items`.
4. **Effective-Dated Statutory Policy**: Never hardcode volatile tax brackets or BPJS caps inside business logic; store them in `hr.payroll_policies`, `hr.pph21_ter_brackets`, and `hr.territories` with effective dates.
5. **Segregation of Duties (SoD) & Immutability**:
   - Payroll `approve-and-post` requires `Approver != CalculatedBy` (`403 HR_SOD_VIOLATION`).
   - Posted `hr.payroll_runs` and `hr.payroll_items` are immutable (`409` on edit/delete); corrections require GL reversal.
   - Leave, Overtime, and Job Requisition approvals reject self-approval (`403`).
6. **PII, Salary & Medical Privacy**: All sensitive HR keys (`nik`, `ktp`, `npwp`, `bankAccount`, `bpjs`, `salary`, `baseSalary`, `grossPay`, `netPay`, `takeHomePay`, `severance`, `medical`, `diagnosis`, `wellnessNote`) MUST be redacted by `AuditRedactor` before writing to `platform.audit_logs`. Wellness pulse responses MUST remain anonymous.
7. **Desktop WPF Standards**: Tab `HRMS & Payroll` (`Alt+H`) MUST follow `.agents/rules/nerp-desktop-wpf.md` — 100% API-client-only, Zero-GUID dropdowns, 0 hardcoded hex colors (100% `{DynamicResource}`), and live `HrTabViewModel` tests.

---

## 4. Reference Pack
- `references/hrms-15-pillar-domain-catalog.md` — Full entity, table (`hr.*`), and permission catalog across all 15 pillars.
- `references/indonesia-and-multi-territory-compliance.md` — PPh 21 TER (PP 58/2023 & PMK 168/2023), BPJS Kesehatan & TK, Overtime 1/173, PP 35/2021 Severance/UPMK, and Multi-Territory UMP/UMK rules.
- `references/hr-privacy-medical-and-sod.md` — Granular RBAC matrix, SoD enforcement rules, PII/medical redaction list, and anonymous wellness survey contract.
