# ADR-027: NERP Enterprise V3 — 15-Pillar HRMS, Multi-Territory Payroll & Finance GL Integration

- **Status**: Accepted
- **Date**: 2026-12-24
- **Deciders**: Product Owner & Principal Architecture Team
- **Related ADRs**: `ADR-009` (Tenant RLS & IAM), `ADR-023` (Coexistence), `ADR-025` (Finance GL & Subledger)

---

## Context
NERP Enterprise V3 (`v3.1.1`) has achieved zero-defect parity across its first 12 business modules (`Platform`, `Identity`, `MasterData`, `Inventory`, `Procurement`, `Sales`, `Finance`, `Warehouse`, `Distribution`, `SfaSync`, `ComplianceAndPromotions`, `IntegrationsAndBi`). As outlined in `docs/02-domain-modules.md` ("HR/payroll as a separately governed phase"), enterprise distributors operating across multiple regions/territories now require a unified, auditable **15-Pillar HRMS** suite covering:

1. HR Database (Core HRIS)
2. Multi-Territory Workforce Management (UMP/UMK, TZ, Holidays, Currency)
3. Workforce Management (Headcount Budgeting & Shift Rostering)
4. Time & Attendance
5. Absence & Leave Management (Balance Ledger)
6. Benefits Administration
7. Multi-Territory Payroll (Indonesia BPJS Kesehatan/TK + PPh 21 TER A/B/C + Lembur 1/173 + Auto-GL + Slip Gaji A4)
8. Recruitment (ATS)
9. Onboarding & Offboarding (PP 35/2021 Severance/UPMK + Auto-IAM Revocation)
10. Performance Management (KPI/OKR)
11. Learning & Development (LMS & Certification Expiry)
12. Talent Management (Skill Matrix, 9-Box Grid, IDP)
13. Succession Planning (Key Positions & Bench Strength)
14. Employee Wellness (Programs, MCU Fit-to-Work, Anonymous Pulse Surveys, Overtime Fatigue Alerts)
15. HR Analytics & Compliance (Governed SHA-256 Snapshot & Statutory CSV Export)

---

## Decision
1. **13th Strictly Decoupled Module (`NERP.Modules.Hr`)**:
   - Create `src/NERP.Modules.Hr/` referencing ONLY `NERP.Domain.Shared` and `NERP.BuildingBlocks.Application` (enforced by `ARCH-013`).
   - Provision dedicated PostgreSQL 16 schema **`hr`** with direct relational EF Core 8 tables (`PostgresHrRepository` + `HrConfigurations`), zero JSONB document store usage, universal `FORCE ROW LEVEL SECURITY` (`app.current_tenant_id`), composite `(tenant_id, id)` FKs, `NUMERIC(18,4)` money/qty columns, and `REVOKE UPDATE, DELETE` on `hr.payroll_items`.
2. **Port-Adapter Cross-Module Orchestration (`NERP.Api/Adapters/HrPortsAdapter.cs`)**:
   - `IHrFinancePostingPort` posts balanced (`Dr == Cr`) idempotent payroll journals directly into `FinanceService.PostJournalAsync` using `IdempotencyKeyHelper.Derive($"HR-PAYROLL:{run.Id}", "GL")`.
   - `IHrIdentityRevocationPort` revokes linked IAM user tokens and active device sessions automatically when an employee's Offboarding case completes.
3. **Privacy, SoD & Effective-Dated Compliance**:
   - Separate `iam.users` from `hr.employees` (optional `user_id` link).
   - Enforce granular RBAC (`hr:payroll:*`, `hr:talent:*`, `hr:succession:*`, `hr:wellness:*` restricted from general branch roles) and strict SoD (`Approver != Creator` on Payroll, Leave, Overtime, Job Requisitions).
   - Expand `AuditRedactor` with HR salary, BPJS, severance, and medical keywords; store Wellness Pulse survey responses anonymously without `employee_id`.
4. **Phased 5-Wave Rollout (`Wave HR-0 → Wave HR-4`)**:
   - `HR-0` (PR #30): Skill MD, Workspace Rule, ADR-027, Audit Gate update.
   - `HR-1` (PR #31): Pillars 1–5 + Migration `001` + EF Core + REST API + `ARCH-013`/`SQL-010`/`HR-001`/`HR-002`.
   - `HR-2` (PR #32): Pillars 6–7 + Migration `002` + Auto-GL + Slip Gaji A4 + Desktop WPF Phase 1 + `HR-003`/`DESK-017`.
   - `HR-3` (PR #33): Pillars 8–11 + Migration `003` + Auto-IAM Revoke + Desktop WPF Phase 2 + `HR-004`/`DESK-018`.
   - `HR-4` (PR #34): Pillars 12–15 + Migration `004` + Governed Analytics SHA-256 + Desktop WPF Phase 3 + `HR-005`/`DESK-019`.

---

## Consequences
- **Positive**: Complete 15-pillar HCM/HRMS integrated natively with NERP Finance GL and IAM security, with zero cross-module spaghetti and 100% live PostgreSQL 16 RLS verification.
- **Trade-offs**: Adds 4 ordered SQL migrations (total 20 migrations across 13 schemas) and 18 granular HR permission codes; mitigated by keeping `deploy/nerp-v3-portable-bootstrap.sql` auto-generated and tested on every PR.
