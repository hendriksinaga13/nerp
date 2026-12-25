using NERP.Domain.Shared;

namespace NERP.Modules.Hr.Domain;

public enum TalentTier
{
    Low = 1,
    Medium = 2,
    High = 3
}

public enum FlightRiskLevel
{
    Low = 1,
    Medium = 2,
    High = 3
}

public enum PositionCriticality
{
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum SuccessionReadiness
{
    ReadyNow = 1,
    Ready1To2Years = 2,
    Ready3PlusYears = 3
}

public enum FitToWorkStatus
{
    Fit = 1,
    FitWithNotes = 2,
    TemporarilyUnfit = 3
}

// =========================================================================
// Pillar 12: Talent Management (Skill Matrix, 9-Box Grid, IDP)
// =========================================================================
public sealed record EmployeeSkillRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    string SkillName,
    int ProficiencyLevel,
    string? VerifiedBy,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

public sealed record TalentProfileRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    TalentTier PerformanceTier,
    TalentTier PotentialTier,
    string NineBoxLabel,
    bool IsHiPo,
    FlightRiskLevel FlightRisk,
    string? IdpSummary,
    string AssessedBy,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 13: Succession Planning
// =========================================================================
public sealed record KeyPositionPlanRecord(
    Guid Id,
    Guid TenantId,
    Guid PositionId,
    PositionCriticality Criticality,
    Guid? IncumbentEmployeeId,
    string BenchStrengthStatus,
    DateOnly ReviewDate,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record SuccessionCandidateRecord(
    Guid Id,
    Guid TenantId,
    Guid KeyPositionPlanId,
    Guid CandidateEmployeeId,
    SuccessionReadiness Readiness,
    bool IsEmergencyBackup,
    string? DevelopmentNotes,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 14: Employee Wellness (Programs, MCU, Strictly Anonymous Pulse)
// =========================================================================
public sealed record WellnessProgramRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string Category,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal BudgetAmount,
    string CurrencyCode,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record WellnessCheckupRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    DateOnly CheckupDate,
    FitToWorkStatus FitToWorkStatus,
    string ProviderName,
    string? MedicalDiagnosisNote,
    string RecordedBy,
    DateTimeOffset RecordedAtUtc) : ITenantScoped;

/// <summary>
/// Strictly anonymous pulse survey response: intentionally omits EmployeeId and UserId
/// so individual employee responses can never be de-anonymized.
/// </summary>
public sealed record WellnessPulseResponseRecord(
    Guid Id,
    Guid TenantId,
    string SurveyPeriod,
    string DepartmentCode,
    string TerritoryCode,
    int WellbeingScore,
    int WorkloadScore,
    string? AnonymousComment,
    DateTimeOffset SubmittedAtUtc) : ITenantScoped;

public sealed record OvertimeFatigueAlertDto(
    Guid EmployeeId,
    string EmployeeCode,
    string FullName,
    decimal TotalMonthlyOvertimeHours,
    decimal ThresholdHours,
    string RiskLevel);

// =========================================================================
// Pillar 15: HR Analytics & Compliance (Governed Snapshot + SHA-256 Lineage)
// =========================================================================
public sealed record HrAnalyticsSnapshotRecord(
    Guid Id,
    Guid TenantId,
    string PeriodCode,
    Guid? TerritoryId,
    int ActiveHeadcount,
    int NewHiresCount,
    int TerminationsCount,
    decimal TurnoverRatePercent,
    decimal TotalPayrollGross,
    decimal TotalPph21Tax,
    decimal TotalBpjsContribution,
    decimal AvgWellbeingScore,
    int OvertimeFatigueCount,
    string ContentSha256,
    string GeneratedBy,
    DateTimeOffset GeneratedAtUtc) : ITenantScoped;
