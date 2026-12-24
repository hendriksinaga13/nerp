# NERP Enterprise V3 — 15-Pillar HRMS Domain, Table (`hr.*`) & Permission Catalog

## 1. Schema Ownership
- **PostgreSQL Schema**: `hr` (13th NERP Enterprise V3 schema)
- **Module Assembly**: `src/NERP.Modules.Hr/NERP.Modules.Hr.csproj`
- **EF Core Persistence**: `src/NERP.Persistence.Postgres/PostgresHrRepository.cs` + `Configurations/HrConfigurations.cs`
- **Cross-Module Adapters**: `src/NERP.Api/Adapters/HrPortsAdapter.cs` (`IHrFinancePostingPort`, `IHrIdentityRevocationPort`)

---

## 2. Pillar-to-Table & Migration Map (36 Relational Tables across 4 Migrations)

| Migration | Pillars | Tables (`hr.*`) | Special Constraints |
| :--- | :--- | :--- | :--- |
| `001_hr_core_wfm_attendance_leave_rls.sql` | 1–5 (Core HRIS, Multi-Territory, WFM, Attendance, Leave) | `territories`, `territory_holidays`, `departments`, `job_positions`, `employees`, `employee_assignments`, `headcount_budgets`, `work_shifts`, `shift_rosters`, `attendance_records`, `overtime_requests`, `leave_types`, `leave_balances`, `leave_requests` | `FORCE RLS`, composite `(tenant_id, id)` FKs, `UNIQUE (tenant_id, employee_code)`, `UNIQUE (tenant_id, employee_id, work_date)` on attendance |
| `002_hr_payroll_benefits_rls.sql` | 6–7 (Benefits, Multi-Territory Payroll) | `benefit_plans`, `employee_benefit_enrollments`, `payroll_policies`, `payroll_components`, `pph21_ter_brackets`, `payroll_runs`, `payroll_items` | `FORCE RLS`, `NUMERIC(18,4)`, `UNIQUE (tenant_id, legal_entity_id, period_code)` on active runs, `REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app` |
| `003_hr_recruitment_lifecycle_perf_lms_rls.sql` | 8–11 (Recruitment/ATS, Onboarding/Offboarding, Performance, LMS) | `job_requisitions`, `candidates`, `job_applications`, `lifecycle_templates`, `lifecycle_cases`, `lifecycle_tasks`, `performance_cycles`, `performance_reviews`, `training_courses`, `training_enrollments` | `FORCE RLS`, composite FKs, unique `(tenant_id, requisition_id, candidate_id)` |
| `004_hr_talent_succession_wellness_analytics_rls.sql` | 12–15 (Talent 9-Box, Succession, Wellness, HR Analytics) | `employee_skills`, `talent_profiles`, `key_position_plans`, `succession_candidates`, `wellness_programs`, `wellness_checkups`, `wellness_pulse_responses`, `hr_analytics_snapshots` | `FORCE RLS`, `wellness_pulse_responses` intentionally omits `employee_id` for strict anonymity, `hr_analytics_snapshots.content_sha256` |

---

## 3. Granular RBAC Permission Codes (`PermissionCodes`)

| Permission Code | Scope | Purpose |
| :--- | :--- | :--- |
| `hr:read` | Tenant / LE / Branch | View non-sensitive HR directory, org structure, shifts, holidays |
| `hr:territory:manage` | Tenant | Configure territories, UMP/UMK minimum wages, regional holidays |
| `hr:employee:write` | Tenant / LE / Branch | Create/update departments, positions, employees, assignments |
| `hr:wfm:manage` | Tenant / LE / Branch | Manage headcount budgets, shift rosters, shift swaps |
| `hr:attendance:write` | Tenant / LE / Branch | Record check-in/out, submit overtime & leave requests |
| `hr:leave:approve` | Tenant / LE / Branch | Approve/reject leave & overtime requests (SoD enforced) |
| `hr:benefits:manage` | Tenant / LE | Configure benefit plans & employee/dependent enrollments |
| `hr:payroll:read` | Tenant / LE (**Restricted**) | View payroll policies, runs, items, and A4 payslips |
| `hr:payroll:run` | Tenant / LE (**Restricted**) | Calculate draft/calculated payroll runs |
| `hr:payroll:approve` | Tenant / LE (**Restricted**) | Approve & post payroll GL journals (SoD: `Approver != CalculatedBy`) |
| `hr:recruitment:manage` | Tenant / LE / Branch | Manage job requisitions, candidates, ATS pipeline & 1-click Hire |
| `hr:lifecycle:manage` | Tenant / LE / Branch | Manage onboarding/offboarding checklists, PP 35/2021 severance & IAM revoke |
| `hr:performance:manage` | Tenant / LE / Branch | Manage performance cycles, KPI/OKR goals, reviews & calibration |
| `hr:lms:manage` | Tenant / LE / Branch | Manage courses, enrollments, assessments & certification expiry |
| `hr:talent:manage` | Tenant / LE (**Restricted**) | Manage skill matrices, 9-Box talent grid & IDPs |
| `hr:succession:manage` | Tenant / LE (**Restricted**) | Manage critical key positions & succession bench strength |
| `hr:wellness:manage` | Tenant / LE (**Restricted**) | Manage wellness programs, MCU fit-to-work & aggregated pulse analytics |
| `hr:analytics:read` | Tenant / LE (**Restricted**) | Generate governed HR Executive Snapshots & statutory compliance exports |
