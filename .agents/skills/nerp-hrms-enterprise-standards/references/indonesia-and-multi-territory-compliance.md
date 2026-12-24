# Indonesia Statutory & Multi-Territory HR/Payroll Compliance Reference

All monetary computations MUST use `decimal` with `MidpointRounding.AwayFromZero` (zero `float`/`double`). All rates and wage caps MUST be stored as effective-dated configuration in `hr.territories`, `hr.payroll_policies`, and `hr.pph21_ter_brackets`.

---

## 1. Multi-Territory Workforce Configuration (`hr.territories`)
Each territory defines:
- `CountryCode` (ISO-3166 alpha-2, e.g. `ID`, `SG`, `MY`) & `RegionCode` (e.g. `ID-DKI`, `ID-JABAR`, `ID-JATIM`).
- `CurrencyCode` (ISO-4217 3-letter, e.g. `IDR`, `SGD`, `MYR`).
- `TimeZoneId` (IANA/Windows ID, e.g. `Asia/Jakarta`, `Asia/Makassar`, `Asia/Jayapura`).
- `StatutoryMinimumWage` (UMP/UMK): When `PayrollPolicy.EnforceMinimumWage = true`, base salary + fixed allowances below `StatutoryMinimumWage` is rejected (`400 HR_BELOW_MINIMUM_WAGE`) for full-time employees.
- `TerritoryHolidayRecord`: Regional & national public holidays used for attendance/overtime calculation.

---

## 2. Indonesia BPJS Kesehatan & BPJS Ketenagakerjaan Defaults (Configurable per Legal Entity)

| Program | Employee Rate | Employer Rate | Default Wage Cap (Configurable) | Taxability Note (PPh 21) |
| :--- | :-: | :-: | :--- | :--- |
| **BPJS Kesehatan** | `1.00%` | `4.00%` | `Rp 12.000.000` | Employer 4% is added to gross taxable income |
| **JHT (Jaminan Hari Tua)** | `2.00%` | `3.70%` | Uncapped | Employee 2% is deductible in annual calc |
| **JP (Jaminan Pensiun)** | `1.00%` | `2.00%` | Configurable cap (e.g. `Rp 10.547.400`) | Employee 1% is deductible in annual calc |
| **JKK (Jaminan Kecelakaan Kerja)** | `0.00%` | `0.24%` – `1.74%` (risk tier) | Uncapped | Employer contribution added to gross taxable income |
| **JKM (Jaminan Kematian)** | `0.00%` | `0.30%` | Uncapped | Employer contribution added to gross taxable income |

---

## 3. Indonesia PPh 21 TER (PP 58/2023 & PMK 168/2023)
Monthly PPh 21 withholding (`Jan–Nov`, with December reconciliation hook) uses **Tarif Efektif Rata-Rata (TER)** based on **PTKP Status**:
- **TER Category A**: `TK/0`, `TK/1`, `K/0`
- **TER Category B**: `TK/2`, `TK/3`, `K/1`, `K/2`
- **TER Category C**: `K/3`

Calculation formula:
1. `GrossTaxableIncome = BaseSalary + TaxableAllowances + OvertimePay + TaxableEmployerBenefits + EmployerBpjsKes + EmployerJkk + EmployerJkm`.
2. Lookup effective `Pph21TerBracketRecord` matching `(Category, EffectiveFrom <= PeriodEnd, MinGross <= GrossTaxableIncome <= MaxGross)`.
3. `Pph21Amount = Math.Round(GrossTaxableIncome * (TerRatePercent / 100m), 0, MidpointRounding.AwayFromZero)` (IDR whole-rupiah rounding; 2 decimals for non-IDR currencies).

---

## 4. Overtime (Kepmenaker / PP 35/2021)
- Standard hourly base rate: `HourlyRate = Math.Round(MonthlyFixedWage / OvertimeDivisor, 4, MidpointRounding.AwayFromZero)` where default `OvertimeDivisor = 173m`.
- Workday overtime default multiplier: 1st hour `1.5x`, subsequent hours `2.0x`.
- Holiday/rest-day overtime multiplier configurable per `OvertimeRequestRecord` / policy.

---

## 5. Offboarding Severance & UPMK (UU Cipta Kerja / PP 35/2021)
- **Uang Pesangon (UP)**: Based on years of service (`<1y: 1m`, `1-2y: 2m`, ..., `>=8y: 9m`), multiplied by termination reason factor (`0.5x`, `1.0x`, `1.75x`, `2.0x` per PP 35/2021).
- **Uang Penghargaan Masa Kerja (UPMK)**: `>=3y: 2m`, `>=6y: 3m`, `>=9y: 4m`, ..., `>=24y: 10m`.
- **Uang Penggantian Hak (UPH)**: Unused annual leave balance payout computed directly from `hr.leave_balances`.

---

## 6. Automated Balanced Finance GL Posting (`Dr == Cr`)
When `ApproveAndPostPayrollRunAsync` executes:
- **Debit**:
  - `SalaryExpenseAccountId`: `TotalGrossCashEarnings` (Base + Allowances + Overtime + Taxable Cash Benefits)
  - `EmployerBenefitsExpenseAccountId`: `TotalEmployerBpjs + TotalEmployerNonCashBenefits`
- **Credit**:
  - `PayrollPayableAccountId`: `TotalTakeHomePay`
  - `Pph21PayableAccountId`: `TotalPph21Withheld`
  - `BpjsAndBenefitsPayableAccountId`: `TotalEmployeeBpjs + TotalEmployerBpjs + TotalEmployeeBenefits + TotalEmployerNonCashBenefits + TotalOtherDeductions`
- Invariant: `Sum(Debit) == Sum(Credit)` strictly verified before calling `FinanceService.PostJournalAsync` with deterministic idempotency key `IdempotencyKeyHelper.Derive($"HR-PAYROLL:{run.Id}", "GL")`.
