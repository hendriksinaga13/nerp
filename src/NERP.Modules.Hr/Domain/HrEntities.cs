using NERP.Domain.Shared;

namespace NERP.Modules.Hr.Domain;

public enum EmploymentType
{
    Permanent = 1,
    Contract = 2,
    Probation = 3,
    Internship = 4,
    Outsourced = 5
}

public enum EmploymentStatus
{
    Active = 1,
    OnLeave = 2,
    Suspended = 3,
    Resigned = 4,
    Terminated = 5
}

public enum PtkpStatus
{
    TK0 = 1,
    TK1 = 2,
    TK2 = 3,
    TK3 = 4,
    K0 = 5,
    K1 = 6,
    K2 = 7,
    K3 = 8
}

public enum AttendanceStatus
{
    Present = 1,
    Late = 2,
    HalfDay = 3,
    Absent = 4,
    Leave = 5,
    Holiday = 6
}

public enum HrApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

// =========================================================================
// Pillar 2: Multi-Territory Workforce Management
// =========================================================================
public sealed record HrTerritoryRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string CountryCode,
    string RegionName,
    string CurrencyCode,
    string TimeZoneId,
    decimal MinimumWageMonthly,
    decimal StandardWeeklyHours,
    decimal OvertimeDivisor,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record TerritoryHolidayRecord(
    Guid Id,
    Guid TenantId,
    Guid TerritoryId,
    DateOnly HolidayDate,
    string Name,
    bool IsNational,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 1: HR Database (Core HRIS)
// =========================================================================
public sealed record DepartmentRecord(
    Guid Id,
    Guid TenantId,
    Guid? LegalEntityId,
    Guid? ParentDepartmentId,
    string Code,
    string Name,
    string? CostCenterCode,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record JobPositionRecord(
    Guid Id,
    Guid TenantId,
    Guid DepartmentId,
    string Code,
    string Title,
    string GradeLevel,
    decimal MinSalaryMonthly,
    decimal MaxSalaryMonthly,
    bool IsCriticalRole,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record EmployeeRecord(
    Guid Id,
    Guid TenantId,
    Guid? LegalEntityId,
    Guid? BranchId,
    Guid TerritoryId,
    Guid DepartmentId,
    Guid PositionId,
    Guid? ManagerEmployeeId,
    Guid? DefaultShiftId,
    Guid? LinkedUserId,
    string EmployeeCode,
    string FullName,
    string WorkEmail,
    string? PhoneNumber,
    DateOnly DateOfBirth,
    DateOnly HireDate,
    DateOnly? TerminationDate,
    EmploymentType EmploymentType,
    EmploymentStatus Status,
    PtkpStatus PtkpStatus,
    decimal BaseSalaryMonthly,
    string CurrencyCode,
    string? Nik,
    string? Npwp,
    string? BpjsKesehatanNo,
    string? BpjsKetenagakerjaanNo,
    string? BankName,
    string? BankAccountNo,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record EmployeeAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    DateOnly EffectiveDate,
    Guid TerritoryId,
    Guid DepartmentId,
    Guid PositionId,
    Guid? BranchId,
    decimal NewBaseSalaryMonthly,
    string ChangeType,
    string Reason,
    string RecordedBy,
    DateTimeOffset RecordedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 3: Workforce Management (WFM)
// =========================================================================
public sealed record HeadcountBudgetRecord(
    Guid Id,
    Guid TenantId,
    Guid? LegalEntityId,
    Guid DepartmentId,
    Guid TerritoryId,
    int FiscalYear,
    int ApprovedHeadcount,
    decimal AnnualBudgetAmount,
    string CurrencyCode,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record WorkShiftRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int BreakMinutes,
    int GraceLateMinutes,
    bool IsOvernight,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record ShiftRosterRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    Guid ShiftId,
    DateOnly RosterDate,
    Guid? SwappedWithEmployeeId,
    string? SwapReason,
    string AssignedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 4: Time & Attendance
// =========================================================================
public sealed record AttendanceRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    Guid? ShiftId,
    DateOnly WorkDate,
    DateTimeOffset? CheckInAtUtc,
    DateTimeOffset? CheckOutAtUtc,
    decimal LateMinutes,
    decimal WorkedHours,
    decimal OvertimeHours,
    AttendanceStatus Status,
    string? Notes,
    string RecordedBy,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

public sealed record OvertimeRequestRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    DateOnly WorkDate,
    decimal RequestedHours,
    string Reason,
    HrApprovalStatus Status,
    string RequestedBy,
    DateTimeOffset RequestedAtUtc,
    string? DecidedBy,
    DateTimeOffset? DecidedAtUtc,
    string? DecisionNotes) : ITenantScoped;

// =========================================================================
// Pillar 5: Absence & Leave Management
// =========================================================================
public sealed record LeaveTypeRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsPaid,
    decimal DefaultAnnualDays,
    decimal MaxCarryOverDays,
    bool RequiresAttachment,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record LeaveBalanceRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    Guid LeaveTypeId,
    int Year,
    decimal EntitledDays,
    decimal CarriedOverDays,
    decimal TakenDays,
    decimal PendingDays,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped
{
    public decimal RemainingDays => EntitledDays + CarriedOverDays - TakenDays - PendingDays;
}

public sealed record LeaveRequestRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal RequestedDays,
    string Reason,
    HrApprovalStatus Status,
    string RequestedBy,
    DateTimeOffset RequestedAtUtc,
    string? DecidedBy,
    DateTimeOffset? DecidedAtUtc,
    string? DecisionNotes) : ITenantScoped;
