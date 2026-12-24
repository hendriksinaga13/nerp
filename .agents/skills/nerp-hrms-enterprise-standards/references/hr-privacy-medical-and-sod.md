# HR Privacy, Medical Data Protection & Segregation of Duties (SoD) Matrix

## 1. Segregation of Duties (SoD) Enforcement Rules
Every sensitive HR approval MUST reject self-approval with HTTP `403 Forbidden`:

| Workflow | Creator / Requester | Approver | Mandatory Guard |
| :--- | :--- | :--- | :--- |
| **Monthly Payroll Run** | `hr:payroll:run` | `hr:payroll:approve` | `ApproverUsername != Run.CalculatedBy` (`HR_SOD_VIOLATION`) |
| **Leave Request** | Employee / `hr:attendance:write` | `hr:leave:approve` | `ApproverUserId != Employee.UserId` and `ApproverUsername != Request.CreatedBy` |
| **Overtime Request** | Employee / `hr:attendance:write` | `hr:leave:approve` | `ApproverUserId != Employee.UserId` and `ApproverUsername != Request.CreatedBy` |
| **Job Requisition** | Hiring Manager / `hr:recruitment:manage` | `hr:wfm:manage` | Headcount budget capacity validated & `Approver != RequestedBy` |
| **Offboarding Completion** | `hr:lifecycle:manage` | `hr:lifecycle:manage` | All mandatory checklist tasks must be `Completed`; triggers automatic IAM revocation if `Employee.UserId` is linked |

---

## 2. PII, Compensation & Medical Audit Redaction (`AuditRedactor`)
Before writing any HR payload to `platform.audit_logs`, `AuditRedactor` MUST mask all values under keys matching:
- **Identity & Tax**: `nik`, `ktp`, `npwp`, `taxId`, `tax_id`, `bpjs`
- **Banking**: `bankAccount`, `bank_account`, `iban`
- **Compensation & Payroll**: `salary`, `baseSalary`, `base_salary`, `grossPay`, `gross_pay`, `netPay`, `net_pay`, `takeHomePay`, `take_home_pay`, `severance`
- **Medical & Wellness**: `medical`, `diagnosis`, `wellnessNote`, `wellness_note`

---

## 3. Anonymous Employee Wellness Pulse Survey Contract
- `hr.wellness_pulse_responses` MUST NOT have an `employee_id` or `user_id` column.
- Responses store only `(id, tenant_id, territory_id, department_id, period_code, stress_score, satisfaction_score, workload_score, submitted_at_utc)`.
- Analytics aggregation SHOULD only expose department/territory averages, preventing individual employee re-identification.

---

## 4. Restricted Data Exposure Rules
- General operational roles (Cashier, Warehouse Picker, Salesman, Driver) MUST NEVER hold `hr:payroll:read`, `hr:payroll:run`, `hr:payroll:approve`, `hr:talent:manage`, `hr:succession:manage`, or `hr:wellness:manage`.
- Statutory CSV exports (PPh 21 & BPJS) MUST escape leading formula characters (`=`, `+`, `-`, `@`, `\t`, `\r`) with a leading single quote (`'`) to prevent spreadsheet formula injection.
