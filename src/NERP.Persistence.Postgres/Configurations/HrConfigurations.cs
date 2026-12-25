using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Hr.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class HrTerritoryRecordConfiguration : IEntityTypeConfiguration<HrTerritoryRecord>
{
    public void Configure(EntityTypeBuilder<HrTerritoryRecord> b)
    {
        b.ToTable("territories", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.CountryCode).HasColumnName("country_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.RegionName).HasColumnName("region_name").HasMaxLength(128).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.TimeZoneId).HasColumnName("time_zone_id").HasMaxLength(64).IsRequired();
        b.Property(x => x.MinimumWageMonthly).HasColumnName("minimum_wage_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.StandardWeeklyHours).HasColumnName("standard_weekly_hours").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimeDivisor).HasColumnName("overtime_divisor").HasColumnType("numeric(18,4)");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class TerritoryHolidayRecordConfiguration : IEntityTypeConfiguration<TerritoryHolidayRecord>
{
    public void Configure(EntityTypeBuilder<TerritoryHolidayRecord> b)
    {
        b.ToTable("territory_holidays", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.HolidayDate).HasColumnName("holiday_date");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.IsNational).HasColumnName("is_national");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class DepartmentRecordConfiguration : IEntityTypeConfiguration<DepartmentRecord>
{
    public void Configure(EntityTypeBuilder<DepartmentRecord> b)
    {
        b.ToTable("departments", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.ParentDepartmentId).HasColumnName("parent_department_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.CostCenterCode).HasColumnName("cost_center_code").HasMaxLength(32);
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class JobPositionRecordConfiguration : IEntityTypeConfiguration<JobPositionRecord>
{
    public void Configure(EntityTypeBuilder<JobPositionRecord> b)
    {
        b.ToTable("job_positions", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
        b.Property(x => x.GradeLevel).HasColumnName("grade_level").HasMaxLength(32).IsRequired();
        b.Property(x => x.MinSalaryMonthly).HasColumnName("min_salary_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.MaxSalaryMonthly).HasColumnName("max_salary_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.IsCriticalRole).HasColumnName("is_critical_role");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class WorkShiftRecordConfiguration : IEntityTypeConfiguration<WorkShiftRecord>
{
    public void Configure(EntityTypeBuilder<WorkShiftRecord> b)
    {
        b.ToTable("work_shifts", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(128).IsRequired();
        b.Property(x => x.StartTime).HasColumnName("start_time");
        b.Property(x => x.EndTime).HasColumnName("end_time");
        b.Property(x => x.BreakMinutes).HasColumnName("break_minutes");
        b.Property(x => x.GraceLateMinutes).HasColumnName("grace_late_minutes");
        b.Property(x => x.IsOvernight).HasColumnName("is_overnight");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class EmployeeRecordConfiguration : IEntityTypeConfiguration<EmployeeRecord>
{
    public void Configure(EntityTypeBuilder<EmployeeRecord> b)
    {
        b.ToTable("employees", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.PositionId).HasColumnName("position_id");
        b.Property(x => x.ManagerEmployeeId).HasColumnName("manager_employee_id");
        b.Property(x => x.DefaultShiftId).HasColumnName("default_shift_id");
        b.Property(x => x.LinkedUserId).HasColumnName("linked_user_id");
        b.Property(x => x.EmployeeCode).HasColumnName("employee_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.WorkEmail).HasColumnName("work_email").HasMaxLength(200).IsRequired();
        b.Property(x => x.PhoneNumber).HasColumnName("phone_number").HasMaxLength(40);
        b.Property(x => x.DateOfBirth).HasColumnName("date_of_birth");
        b.Property(x => x.HireDate).HasColumnName("hire_date");
        b.Property(x => x.TerminationDate).HasColumnName("termination_date");
        b.Property(x => x.EmploymentType).HasColumnName("employment_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.PtkpStatus).HasColumnName("ptkp_status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.BaseSalaryMonthly).HasColumnName("base_salary_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.Nik).HasColumnName("nik").HasMaxLength(64);
        b.Property(x => x.Npwp).HasColumnName("npwp").HasMaxLength(64);
        b.Property(x => x.BpjsKesehatanNo).HasColumnName("bpjs_kesehatan_no").HasMaxLength(64);
        b.Property(x => x.BpjsKetenagakerjaanNo).HasColumnName("bpjs_ketenagakerjaan_no").HasMaxLength(64);
        b.Property(x => x.BankName).HasColumnName("bank_name").HasMaxLength(100);
        b.Property(x => x.BankAccountNo).HasColumnName("bank_account_no").HasMaxLength(64);
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class EmployeeAssignmentRecordConfiguration : IEntityTypeConfiguration<EmployeeAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<EmployeeAssignmentRecord> b)
    {
        b.ToTable("employee_assignments", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.EffectiveDate).HasColumnName("effective_date");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.PositionId).HasColumnName("position_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.NewBaseSalaryMonthly).HasColumnName("new_base_salary_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.ChangeType).HasColumnName("change_type").HasMaxLength(32).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").IsRequired();
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.RecordedAtUtc).HasColumnName("recorded_at_utc");
    }
}

public sealed class HeadcountBudgetRecordConfiguration : IEntityTypeConfiguration<HeadcountBudgetRecord>
{
    public void Configure(EntityTypeBuilder<HeadcountBudgetRecord> b)
    {
        b.ToTable("headcount_budgets", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.FiscalYear).HasColumnName("fiscal_year");
        b.Property(x => x.ApprovedHeadcount).HasColumnName("approved_headcount");
        b.Property(x => x.AnnualBudgetAmount).HasColumnName("annual_budget_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ShiftRosterRecordConfiguration : IEntityTypeConfiguration<ShiftRosterRecord>
{
    public void Configure(EntityTypeBuilder<ShiftRosterRecord> b)
    {
        b.ToTable("shift_rosters", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.ShiftId).HasColumnName("shift_id");
        b.Property(x => x.RosterDate).HasColumnName("roster_date");
        b.Property(x => x.SwappedWithEmployeeId).HasColumnName("swapped_with_employee_id");
        b.Property(x => x.SwapReason).HasColumnName("swap_reason");
        b.Property(x => x.AssignedBy).HasColumnName("assigned_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> b)
    {
        b.ToTable("attendance_records", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.ShiftId).HasColumnName("shift_id");
        b.Property(x => x.WorkDate).HasColumnName("work_date");
        b.Property(x => x.CheckInAtUtc).HasColumnName("check_in_at_utc");
        b.Property(x => x.CheckOutAtUtc).HasColumnName("check_out_at_utc");
        b.Property(x => x.LateMinutes).HasColumnName("late_minutes").HasColumnType("numeric(18,4)");
        b.Property(x => x.WorkedHours).HasColumnName("worked_hours").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimeHours).HasColumnName("overtime_hours").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class OvertimeRequestRecordConfiguration : IEntityTypeConfiguration<OvertimeRequestRecord>
{
    public void Configure(EntityTypeBuilder<OvertimeRequestRecord> b)
    {
        b.ToTable("overtime_requests", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.WorkDate).HasColumnName("work_date");
        b.Property(x => x.RequestedHours).HasColumnName("requested_hours").HasColumnType("numeric(18,4)");
        b.Property(x => x.Reason).HasColumnName("reason").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.RequestedBy).HasColumnName("requested_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.RequestedAtUtc).HasColumnName("requested_at_utc");
        b.Property(x => x.DecidedBy).HasColumnName("decided_by").HasMaxLength(128);
        b.Property(x => x.DecidedAtUtc).HasColumnName("decided_at_utc");
        b.Property(x => x.DecisionNotes).HasColumnName("decision_notes");
    }
}

public sealed class LeaveTypeRecordConfiguration : IEntityTypeConfiguration<LeaveTypeRecord>
{
    public void Configure(EntityTypeBuilder<LeaveTypeRecord> b)
    {
        b.ToTable("leave_types", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(128).IsRequired();
        b.Property(x => x.IsPaid).HasColumnName("is_paid");
        b.Property(x => x.DefaultAnnualDays).HasColumnName("default_annual_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.MaxCarryOverDays).HasColumnName("max_carry_over_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.RequiresAttachment).HasColumnName("requires_attachment");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class LeaveBalanceRecordConfiguration : IEntityTypeConfiguration<LeaveBalanceRecord>
{
    public void Configure(EntityTypeBuilder<LeaveBalanceRecord> b)
    {
        b.ToTable("leave_balances", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.LeaveTypeId).HasColumnName("leave_type_id");
        b.Property(x => x.Year).HasColumnName("year");
        b.Property(x => x.EntitledDays).HasColumnName("entitled_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.CarriedOverDays).HasColumnName("carried_over_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.TakenDays).HasColumnName("taken_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.PendingDays).HasColumnName("pending_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Ignore(x => x.RemainingDays);
    }
}

public sealed class LeaveRequestRecordConfiguration : IEntityTypeConfiguration<LeaveRequestRecord>
{
    public void Configure(EntityTypeBuilder<LeaveRequestRecord> b)
    {
        b.ToTable("leave_requests", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.LeaveTypeId).HasColumnName("leave_type_id");
        b.Property(x => x.StartDate).HasColumnName("start_date");
        b.Property(x => x.EndDate).HasColumnName("end_date");
        b.Property(x => x.RequestedDays).HasColumnName("requested_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.Reason).HasColumnName("reason").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.RequestedBy).HasColumnName("requested_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.RequestedAtUtc).HasColumnName("requested_at_utc");
        b.Property(x => x.DecidedBy).HasColumnName("decided_by").HasMaxLength(128);
        b.Property(x => x.DecidedAtUtc).HasColumnName("decided_at_utc");
        b.Property(x => x.DecisionNotes).HasColumnName("decision_notes");
    }
}

public sealed class BenefitPlanRecordConfiguration : IEntityTypeConfiguration<BenefitPlanRecord>
{
    public void Configure(EntityTypeBuilder<BenefitPlanRecord> b)
    {
        b.ToTable("benefit_plans", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.PlanType).HasColumnName("plan_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.EmployerMonthlyContribution).HasColumnName("employer_monthly_contribution").HasColumnType("numeric(18,4)");
        b.Property(x => x.EmployeeMonthlyContribution).HasColumnName("employee_monthly_contribution").HasColumnType("numeric(18,4)");
        b.Property(x => x.IsTaxable).HasColumnName("is_taxable");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class EmployeeBenefitEnrollmentRecordConfiguration : IEntityTypeConfiguration<EmployeeBenefitEnrollmentRecord>
{
    public void Configure(EntityTypeBuilder<EmployeeBenefitEnrollmentRecord> b)
    {
        b.ToTable("employee_benefit_enrollments", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.BenefitPlanId).HasColumnName("benefit_plan_id");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.DependentCount).HasColumnName("dependent_count");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PayrollPolicyRecordConfiguration : IEntityTypeConfiguration<PayrollPolicyRecord>
{
    public void Configure(EntityTypeBuilder<PayrollPolicyRecord> b)
    {
        b.ToTable("payroll_policies", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.BpjsKesEmployerRate).HasColumnName("bpjs_kes_employer_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsKesEmployeeRate).HasColumnName("bpjs_kes_employee_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsKesSalaryCap).HasColumnName("bpjs_kes_salary_cap").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJhtEmployerRate).HasColumnName("bpjs_jht_employer_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJhtEmployeeRate).HasColumnName("bpjs_jht_employee_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJpEmployerRate).HasColumnName("bpjs_jp_employer_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJpEmployeeRate).HasColumnName("bpjs_jp_employee_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJpSalaryCap).HasColumnName("bpjs_jp_salary_cap").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJkkEmployerRate).HasColumnName("bpjs_jkk_employer_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsJkmEmployerRate).HasColumnName("bpjs_jkm_employer_rate").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimeFirstHourMultiplier).HasColumnName("overtime_first_hour_multiplier").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimeSubsequentMultiplier).HasColumnName("overtime_subsequent_multiplier").HasColumnType("numeric(18,4)");
        b.Property(x => x.EnablePph21Ter).HasColumnName("enable_pph21_ter");
        b.Property(x => x.SalaryExpenseAccountCode).HasColumnName("salary_expense_account_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.BpjsCompanyExpenseAccountCode).HasColumnName("bpjs_company_expense_account_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Pph21PayableAccountCode).HasColumnName("pph21_payable_account_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.BpjsPayableAccountCode).HasColumnName("bpjs_payable_account_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.NetSalaryPayableAccountCode).HasColumnName("net_salary_payable_account_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class Pph21TerBracketRecordConfiguration : IEntityTypeConfiguration<Pph21TerBracketRecord>
{
    public void Configure(EntityTypeBuilder<Pph21TerBracketRecord> b)
    {
        b.ToTable("pph21_ter_brackets", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.TerCategory).HasColumnName("ter_category").HasMaxLength(8).IsRequired();
        b.Property(x => x.MinGrossMonthly).HasColumnName("min_gross_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.MaxGrossMonthly).HasColumnName("max_gross_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.TaxRatePercent).HasColumnName("tax_rate_percent").HasColumnType("numeric(18,4)");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class PayrollRunRecordConfiguration : IEntityTypeConfiguration<PayrollRunRecord>
{
    public void Configure(EntityTypeBuilder<PayrollRunRecord> b)
    {
        b.ToTable("payroll_runs", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.PolicyId).HasColumnName("policy_id");
        b.Property(x => x.PeriodCode).HasColumnName("period_code").HasMaxLength(16).IsRequired();
        b.Property(x => x.PeriodStart).HasColumnName("period_start");
        b.Property(x => x.PeriodEnd).HasColumnName("period_end");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.EmployeeCount).HasColumnName("employee_count");
        b.Property(x => x.TotalGrossPay).HasColumnName("total_gross_pay").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalOvertimePay).HasColumnName("total_overtime_pay").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalBenefitEmployer).HasColumnName("total_benefit_employer").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalBenefitEmployee).HasColumnName("total_benefit_employee").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalBpjsEmployer).HasColumnName("total_bpjs_employer").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalBpjsEmployee).HasColumnName("total_bpjs_employee").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalPph21Tax).HasColumnName("total_pph21_tax").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalNetPay).HasColumnName("total_net_pay").HasColumnType("numeric(18,4)");
        b.Property(x => x.FinanceJournalEntryId).HasColumnName("finance_journal_entry_id");
        b.Property(x => x.CalculatedBy).HasColumnName("calculated_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CalculatedAtUtc).HasColumnName("calculated_at_utc");
        b.Property(x => x.ApprovedBy).HasColumnName("approved_by").HasMaxLength(128);
        b.Property(x => x.ApprovedAtUtc).HasColumnName("approved_at_utc");
    }
}

public sealed class PayrollItemRecordConfiguration : IEntityTypeConfiguration<PayrollItemRecord>
{
    public void Configure(EntityTypeBuilder<PayrollItemRecord> b)
    {
        b.ToTable("payroll_items", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PayrollRunId).HasColumnName("payroll_run_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.EmployeeCode).HasColumnName("employee_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.EmployeeName).HasColumnName("employee_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.PtkpStatus).HasColumnName("ptkp_status").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.BaseSalary).HasColumnName("base_salary").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimeHours).HasColumnName("overtime_hours").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimePay).HasColumnName("overtime_pay").HasColumnType("numeric(18,4)");
        b.Property(x => x.UnpaidLeaveDays).HasColumnName("unpaid_leave_days").HasColumnType("numeric(18,4)");
        b.Property(x => x.UnpaidLeaveDeduction).HasColumnName("unpaid_leave_deduction").HasColumnType("numeric(18,4)");
        b.Property(x => x.TaxableBenefits).HasColumnName("taxable_benefits").HasColumnType("numeric(18,4)");
        b.Property(x => x.NonTaxableBenefits).HasColumnName("non_taxable_benefits").HasColumnType("numeric(18,4)");
        b.Property(x => x.GrossPay).HasColumnName("gross_pay").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsKesEmployer).HasColumnName("bpjs_kes_employer").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsKesEmployee).HasColumnName("bpjs_kes_employee").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsTkEmployer).HasColumnName("bpjs_tk_employer").HasColumnType("numeric(18,4)");
        b.Property(x => x.BpjsTkEmployee).HasColumnName("bpjs_tk_employee").HasColumnType("numeric(18,4)");
        b.Property(x => x.BenefitEmployer).HasColumnName("benefit_employer").HasColumnType("numeric(18,4)");
        b.Property(x => x.BenefitEmployee).HasColumnName("benefit_employee").HasColumnType("numeric(18,4)");
        b.Property(x => x.Pph21TerCategory).HasColumnName("pph21_ter_category").HasMaxLength(8).IsRequired();
        b.Property(x => x.Pph21TerRatePercent).HasColumnName("pph21_ter_rate_percent").HasColumnType("numeric(18,4)");
        b.Property(x => x.Pph21Tax).HasColumnName("pph21_tax").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalDeductions).HasColumnName("total_deductions").HasColumnType("numeric(18,4)");
        b.Property(x => x.NetTakeHomePay).HasColumnName("net_take_home_pay").HasColumnType("numeric(18,4)");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class JobRequisitionRecordConfiguration : IEntityTypeConfiguration<JobRequisitionRecord>
{
    public void Configure(EntityTypeBuilder<JobRequisitionRecord> b)
    {
        b.ToTable("job_requisitions", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.PositionId).HasColumnName("position_id");
        b.Property(x => x.FiscalYear).HasColumnName("fiscal_year");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(160).IsRequired();
        b.Property(x => x.OpeningsCount).HasColumnName("openings_count");
        b.Property(x => x.HiredCount).HasColumnName("hired_count");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class CandidateRecordConfiguration : IEntityTypeConfiguration<CandidateRecord>
{
    public void Configure(EntityTypeBuilder<CandidateRecord> b)
    {
        b.ToTable("candidates", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.Email).HasColumnName("email").HasMaxLength(200).IsRequired();
        b.Property(x => x.PhoneNumber).HasColumnName("phone_number").HasMaxLength(40);
        b.Property(x => x.SourceChannel).HasColumnName("source_channel").HasMaxLength(64).IsRequired();
        b.Property(x => x.ResumeSummary).HasColumnName("resume_summary");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class JobApplicationRecordConfiguration : IEntityTypeConfiguration<JobApplicationRecord>
{
    public void Configure(EntityTypeBuilder<JobApplicationRecord> b)
    {
        b.ToTable("job_applications", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.RequisitionId).HasColumnName("requisition_id");
        b.Property(x => x.CandidateId).HasColumnName("candidate_id");
        b.Property(x => x.Stage).HasColumnName("stage").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.InterviewScore).HasColumnName("interview_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.OfferedSalaryMonthly).HasColumnName("offered_salary_monthly").HasColumnType("numeric(18,4)");
        b.Property(x => x.HiredEmployeeId).HasColumnName("hired_employee_id");
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class LifecycleTemplateRecordConfiguration : IEntityTypeConfiguration<LifecycleTemplateRecord>
{
    public void Configure(EntityTypeBuilder<LifecycleTemplateRecord> b)
    {
        b.ToTable("lifecycle_templates", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.CaseType).HasColumnName("case_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.DefaultTasksJson).HasColumnName("default_tasks_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class LifecycleCaseRecordConfiguration : IEntityTypeConfiguration<LifecycleCaseRecord>
{
    public void Configure(EntityTypeBuilder<LifecycleCaseRecord> b)
    {
        b.ToTable("lifecycle_cases", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.CaseType).HasColumnName("case_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.TargetDate).HasColumnName("target_date");
        b.Property(x => x.YearsOfService).HasColumnName("years_of_service").HasColumnType("numeric(18,4)");
        b.Property(x => x.SeveranceAmount).HasColumnName("severance_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.ServicePayUpmkAmount).HasColumnName("service_pay_upmk_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalSeveranceAmount).HasColumnName("total_severance_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.IamAccessRevoked).HasColumnName("iam_access_revoked");
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
    }
}

public sealed class LifecycleTaskRecordConfiguration : IEntityTypeConfiguration<LifecycleTaskRecord>
{
    public void Configure(EntityTypeBuilder<LifecycleTaskRecord> b)
    {
        b.ToTable("lifecycle_tasks", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CaseId).HasColumnName("case_id");
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.OwnerRole).HasColumnName("owner_role").HasMaxLength(64).IsRequired();
        b.Property(x => x.IsCompleted).HasColumnName("is_completed");
        b.Property(x => x.CompletedBy).HasColumnName("completed_by").HasMaxLength(128);
        b.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
    }
}

public sealed class PerformanceCycleRecordConfiguration : IEntityTypeConfiguration<PerformanceCycleRecord>
{
    public void Configure(EntityTypeBuilder<PerformanceCycleRecord> b)
    {
        b.ToTable("performance_cycles", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.StartDate).HasColumnName("start_date");
        b.Property(x => x.EndDate).HasColumnName("end_date");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class PerformanceReviewRecordConfiguration : IEntityTypeConfiguration<PerformanceReviewRecord>
{
    public void Configure(EntityTypeBuilder<PerformanceReviewRecord> b)
    {
        b.ToTable("performance_reviews", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CycleId).HasColumnName("cycle_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.ReviewerUsername).HasColumnName("reviewer_username").HasMaxLength(128).IsRequired();
        b.Property(x => x.GoalsJson).HasColumnName("goals_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.TotalWeightPercent).HasColumnName("total_weight_percent").HasColumnType("numeric(18,4)");
        b.Property(x => x.SelfScore).HasColumnName("self_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.ManagerScore).HasColumnName("manager_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.CalibratedScore).HasColumnName("calibrated_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.FinalRating).HasColumnName("final_rating");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Comments).HasColumnName("comments");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class TrainingCourseRecordConfiguration : IEntityTypeConfiguration<TrainingCourseRecord>
{
    public void Configure(EntityTypeBuilder<TrainingCourseRecord> b)
    {
        b.ToTable("training_courses", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
        b.Property(x => x.Category).HasColumnName("category").HasMaxLength(64).IsRequired();
        b.Property(x => x.IsMandatory).HasColumnName("is_mandatory");
        b.Property(x => x.DurationHours).HasColumnName("duration_hours").HasColumnType("numeric(18,4)");
        b.Property(x => x.PassingScore).HasColumnName("passing_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.CertificateValidityMonths).HasColumnName("certificate_validity_months");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class TrainingEnrollmentRecordConfiguration : IEntityTypeConfiguration<TrainingEnrollmentRecord>
{
    public void Configure(EntityTypeBuilder<TrainingEnrollmentRecord> b)
    {
        b.ToTable("training_enrollments", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CourseId).HasColumnName("course_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.AssessmentScore).HasColumnName("assessment_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.EnrolledAtUtc).HasColumnName("enrolled_at_utc");
        b.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
        b.Property(x => x.CertificateExpiresAtUtc).HasColumnName("certificate_expires_at_utc");
    }
}

public sealed class EmployeeSkillRecordConfiguration : IEntityTypeConfiguration<EmployeeSkillRecord>
{
    public void Configure(EntityTypeBuilder<EmployeeSkillRecord> b)
    {
        b.ToTable("employee_skills", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.SkillName).HasColumnName("skill_name").HasMaxLength(128).IsRequired();
        b.Property(x => x.ProficiencyLevel).HasColumnName("proficiency_level");
        b.Property(x => x.VerifiedBy).HasColumnName("verified_by").HasMaxLength(128);
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class TalentProfileRecordConfiguration : IEntityTypeConfiguration<TalentProfileRecord>
{
    public void Configure(EntityTypeBuilder<TalentProfileRecord> b)
    {
        b.ToTable("talent_profiles", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.PerformanceTier).HasColumnName("performance_tier").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.PotentialTier).HasColumnName("potential_tier").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.NineBoxLabel).HasColumnName("nine_box_label").HasMaxLength(64).IsRequired();
        b.Property(x => x.IsHiPo).HasColumnName("is_hipo");
        b.Property(x => x.FlightRisk).HasColumnName("flight_risk").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.IdpSummary).HasColumnName("idp_summary");
        b.Property(x => x.AssessedBy).HasColumnName("assessed_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class KeyPositionPlanRecordConfiguration : IEntityTypeConfiguration<KeyPositionPlanRecord>
{
    public void Configure(EntityTypeBuilder<KeyPositionPlanRecord> b)
    {
        b.ToTable("key_position_plans", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PositionId).HasColumnName("position_id");
        b.Property(x => x.Criticality).HasColumnName("criticality").HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.IncumbentEmployeeId).HasColumnName("incumbent_employee_id");
        b.Property(x => x.BenchStrengthStatus).HasColumnName("bench_strength_status").HasMaxLength(32).IsRequired();
        b.Property(x => x.ReviewDate).HasColumnName("review_date");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class SuccessionCandidateRecordConfiguration : IEntityTypeConfiguration<SuccessionCandidateRecord>
{
    public void Configure(EntityTypeBuilder<SuccessionCandidateRecord> b)
    {
        b.ToTable("succession_candidates", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.KeyPositionPlanId).HasColumnName("key_position_plan_id");
        b.Property(x => x.CandidateEmployeeId).HasColumnName("candidate_employee_id");
        b.Property(x => x.Readiness).HasColumnName("readiness").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.IsEmergencyBackup).HasColumnName("is_emergency_backup");
        b.Property(x => x.DevelopmentNotes).HasColumnName("development_notes");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class WellnessProgramRecordConfiguration : IEntityTypeConfiguration<WellnessProgramRecord>
{
    public void Configure(EntityTypeBuilder<WellnessProgramRecord> b)
    {
        b.ToTable("wellness_programs", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.Category).HasColumnName("category").HasMaxLength(64).IsRequired();
        b.Property(x => x.StartDate).HasColumnName("start_date");
        b.Property(x => x.EndDate).HasColumnName("end_date");
        b.Property(x => x.BudgetAmount).HasColumnName("budget_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(8).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class WellnessCheckupRecordConfiguration : IEntityTypeConfiguration<WellnessCheckupRecord>
{
    public void Configure(EntityTypeBuilder<WellnessCheckupRecord> b)
    {
        b.ToTable("wellness_checkups", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EmployeeId).HasColumnName("employee_id");
        b.Property(x => x.CheckupDate).HasColumnName("checkup_date");
        b.Property(x => x.FitToWorkStatus).HasColumnName("fit_to_work_status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ProviderName).HasColumnName("provider_name").HasMaxLength(160).IsRequired();
        b.Property(x => x.MedicalDiagnosisNote).HasColumnName("medical_diagnosis_note");
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.RecordedAtUtc).HasColumnName("recorded_at_utc");
    }
}

public sealed class WellnessPulseResponseRecordConfiguration : IEntityTypeConfiguration<WellnessPulseResponseRecord>
{
    public void Configure(EntityTypeBuilder<WellnessPulseResponseRecord> b)
    {
        b.ToTable("wellness_pulse_responses", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SurveyPeriod).HasColumnName("survey_period").HasMaxLength(16).IsRequired();
        b.Property(x => x.DepartmentCode).HasColumnName("department_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.TerritoryCode).HasColumnName("territory_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.WellbeingScore).HasColumnName("wellbeing_score");
        b.Property(x => x.WorkloadScore).HasColumnName("workload_score");
        b.Property(x => x.AnonymousComment).HasColumnName("anonymous_comment");
        b.Property(x => x.SubmittedAtUtc).HasColumnName("submitted_at_utc");
    }
}

public sealed class HrAnalyticsSnapshotRecordConfiguration : IEntityTypeConfiguration<HrAnalyticsSnapshotRecord>
{
    public void Configure(EntityTypeBuilder<HrAnalyticsSnapshotRecord> b)
    {
        b.ToTable("hr_analytics_snapshots", "hr");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PeriodCode).HasColumnName("period_code").HasMaxLength(16).IsRequired();
        b.Property(x => x.TerritoryId).HasColumnName("territory_id");
        b.Property(x => x.ActiveHeadcount).HasColumnName("active_headcount");
        b.Property(x => x.NewHiresCount).HasColumnName("new_hires_count");
        b.Property(x => x.TerminationsCount).HasColumnName("terminations_count");
        b.Property(x => x.TurnoverRatePercent).HasColumnName("turnover_rate_percent").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalPayrollGross).HasColumnName("total_payroll_gross").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalPph21Tax).HasColumnName("total_pph21_tax").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalBpjsContribution).HasColumnName("total_bpjs_contribution").HasColumnType("numeric(18,4)");
        b.Property(x => x.AvgWellbeingScore).HasColumnName("avg_wellbeing_score").HasColumnType("numeric(18,4)");
        b.Property(x => x.OvertimeFatigueCount).HasColumnName("overtime_fatigue_count");
        b.Property(x => x.ContentSha256).HasColumnName("content_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.GeneratedBy).HasColumnName("generated_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.GeneratedAtUtc).HasColumnName("generated_at_utc");
    }
}
