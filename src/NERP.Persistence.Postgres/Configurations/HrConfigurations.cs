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
