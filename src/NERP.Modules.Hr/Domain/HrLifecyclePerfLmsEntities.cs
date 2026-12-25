using NERP.Domain.Shared;

namespace NERP.Modules.Hr.Domain;

public enum RequisitionStatus
{
    Open = 1,
    Filled = 2,
    Closed = 3
}

public enum ApplicationStage
{
    Applied = 1,
    Screening = 2,
    Interview = 3,
    Offer = 4,
    Hired = 5,
    Rejected = 6
}

public enum LifecycleCaseType
{
    Onboarding = 1,
    Offboarding = 2
}

public enum LifecycleCaseStatus
{
    InProgress = 1,
    Completed = 2,
    Cancelled = 3
}

public enum PerformanceCycleStatus
{
    Open = 1,
    Calibration = 2,
    Closed = 3
}

public enum PerformanceReviewStatus
{
    Draft = 1,
    SelfSubmitted = 2,
    ManagerReviewed = 3,
    Calibrated = 4
}

public enum TrainingEnrollmentStatus
{
    Enrolled = 1,
    InProgress = 2,
    Completed = 3,
    Failed = 4
}

// =========================================================================
// Pillar 8: Recruitment (ATS)
// =========================================================================
public sealed record JobRequisitionRecord(
    Guid Id,
    Guid TenantId,
    Guid DepartmentId,
    Guid TerritoryId,
    Guid PositionId,
    int FiscalYear,
    string Code,
    string Title,
    int OpeningsCount,
    int HiredCount,
    RequisitionStatus Status,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record CandidateRecord(
    Guid Id,
    Guid TenantId,
    string FullName,
    string Email,
    string? PhoneNumber,
    string SourceChannel,
    string? ResumeSummary,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record JobApplicationRecord(
    Guid Id,
    Guid TenantId,
    Guid RequisitionId,
    Guid CandidateId,
    ApplicationStage Stage,
    decimal? InterviewScore,
    decimal? OfferedSalaryMonthly,
    Guid? HiredEmployeeId,
    string? Notes,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 9: Onboarding & Offboarding (PP 35/2021 Severance + Auto-IAM Revoke)
// =========================================================================
public sealed record LifecycleTemplateRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    LifecycleCaseType CaseType,
    string DefaultTasksJson,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record LifecycleCaseRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    LifecycleCaseType CaseType,
    LifecycleCaseStatus Status,
    DateOnly TargetDate,
    decimal YearsOfService,
    decimal SeveranceAmount,
    decimal ServicePayUpmkAmount,
    decimal TotalSeveranceAmount,
    bool IamAccessRevoked,
    string? Reason,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc) : ITenantScoped;

public sealed record LifecycleTaskRecord(
    Guid Id,
    Guid TenantId,
    Guid CaseId,
    string Title,
    string OwnerRole,
    bool IsCompleted,
    string? CompletedBy,
    DateTimeOffset? CompletedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 10: Performance Management (KPI/OKR 100% Weight + Calibration)
// =========================================================================
public sealed record PerformanceCycleRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    PerformanceCycleStatus Status,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record PerformanceGoalItem(
    string Title,
    decimal WeightPercent,
    decimal TargetValue,
    decimal AchievedValue);

public sealed record PerformanceReviewRecord(
    Guid Id,
    Guid TenantId,
    Guid CycleId,
    Guid EmployeeId,
    string ReviewerUsername,
    string GoalsJson,
    decimal TotalWeightPercent,
    decimal SelfScore,
    decimal ManagerScore,
    decimal CalibratedScore,
    int FinalRating,
    PerformanceReviewStatus Status,
    string? Comments,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

// =========================================================================
// Pillar 11: Learning & Development (LMS)
// =========================================================================
public sealed record TrainingCourseRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Title,
    string Category,
    bool IsMandatory,
    decimal DurationHours,
    decimal PassingScore,
    int? CertificateValidityMonths,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record TrainingEnrollmentRecord(
    Guid Id,
    Guid TenantId,
    Guid CourseId,
    Guid EmployeeId,
    TrainingEnrollmentStatus Status,
    decimal? AssessmentScore,
    DateTimeOffset EnrolledAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? CertificateExpiresAtUtc) : ITenantScoped;
