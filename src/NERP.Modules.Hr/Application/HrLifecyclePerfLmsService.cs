using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Application;

public sealed record CreateJobRequisitionCommand(
    Guid DepartmentId,
    Guid TerritoryId,
    Guid PositionId,
    int FiscalYear,
    string Code,
    string Title,
    int OpeningsCount);

public sealed record CreateCandidateCommand(
    string FullName,
    string Email,
    string? PhoneNumber,
    string SourceChannel,
    string? ResumeSummary = null);

public sealed record CreateJobApplicationCommand(
    Guid RequisitionId,
    Guid CandidateId,
    decimal? OfferedSalaryMonthly = null,
    string? Notes = null);

public sealed record AdvanceApplicationStageCommand(
    ApplicationStage Stage,
    decimal? InterviewScore = null,
    decimal? OfferedSalaryMonthly = null,
    string? Notes = null);

public sealed record HireCandidateCommand(
    string EmployeeCode,
    DateOnly DateOfBirth,
    DateOnly HireDate,
    EmploymentType EmploymentType = EmploymentType.Permanent,
    PtkpStatus PtkpStatus = PtkpStatus.TK0,
    decimal? BaseSalaryMonthly = null,
    Guid? LegalEntityId = null,
    Guid? BranchId = null);

public sealed record HireCandidateResultDto(
    JobApplicationRecord Application,
    EmployeeRecord Employee,
    LifecycleCaseRecord OnboardingCase);

public sealed record CreateLifecycleCaseCommand(
    Guid EmployeeId,
    LifecycleCaseType CaseType,
    DateOnly TargetDate,
    string? Reason = null);

public sealed record CreatePerformanceCycleCommand(
    string Code,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate);

public sealed record SubmitPerformanceReviewCommand(
    Guid CycleId,
    Guid EmployeeId,
    IReadOnlyList<PerformanceGoalItem> Goals,
    decimal SelfScore,
    decimal ManagerScore,
    decimal? CalibratedScore = null,
    int FinalRating = 3,
    string? Comments = null);

public sealed record CreateTrainingCourseCommand(
    string Code,
    string Title,
    string Category,
    bool IsMandatory,
    decimal DurationHours,
    decimal PassingScore = 70m,
    int? CertificateValidityMonths = 12);

public sealed record EnrollTrainingCommand(Guid CourseId, Guid EmployeeId);
public sealed record CompleteTrainingCommand(decimal AssessmentScore);

public sealed class HrLifecyclePerfLmsService(
    IHrRepository repo,
    HrService coreHrService,
    IHrIdentityRevocationPort identityRevocationPort,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    // =========================================================================
    // Pillar 8: Recruitment (ATS) + WFM Headcount Budget Guard + 1-Click Hire
    // =========================================================================
    public async Task<Result<JobRequisitionRecord>> CreateJobRequisitionAsync(Guid tenantId, CreateJobRequisitionCommand cmd, string createdBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Title))
            return Result<JobRequisitionRecord>.Failure("VALIDATION_ERROR", "Requisition code and title are required.");
        if (cmd.OpeningsCount <= 0)
            return Result<JobRequisitionRecord>.Failure("VALIDATION_ERROR", "OpeningsCount must be > 0.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetJobRequisitionByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<JobRequisitionRecord>.Failure("CONFLICT", $"Job requisition '{normCode}' already exists.");
        if (await repo.GetDepartmentByIdAsync(tenantId, cmd.DepartmentId, ct) is null)
            return Result<JobRequisitionRecord>.Failure("NOT_FOUND", "Department not found.");
        if (await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct) is null)
            return Result<JobRequisitionRecord>.Failure("NOT_FOUND", "Territory not found.");
        if (await repo.GetPositionByIdAsync(tenantId, cmd.PositionId, ct) is null)
            return Result<JobRequisitionRecord>.Failure("NOT_FOUND", "Job position not found.");

        // WFM Headcount Budget Guard: if a budget exists for (Dept, Territory, FiscalYear), enforce it!
        var budget = await repo.GetHeadcountBudgetAsync(tenantId, cmd.DepartmentId, cmd.TerritoryId, cmd.FiscalYear, ct);
        if (budget is not null)
        {
            var activeHeadcount = await repo.CountActiveEmployeesInDepartmentAsync(tenantId, cmd.DepartmentId, ct);
            var openReqs = await repo.ListJobRequisitionsAsync(tenantId, cmd.DepartmentId, RequisitionStatus.Open, ct);
            var openSlots = openReqs.Where(r => r.TerritoryId == cmd.TerritoryId && r.FiscalYear == cmd.FiscalYear)
                .Sum(r => Math.Max(0, r.OpeningsCount - r.HiredCount));

            if (activeHeadcount + openSlots + cmd.OpeningsCount > budget.ApprovedHeadcount)
            {
                return Result<JobRequisitionRecord>.Failure(
                    "HR_HEADCOUNT_BUDGET_EXCEEDED",
                    $"Headcount budget exceeded for FY{cmd.FiscalYear}: active ({activeHeadcount}) + open ({openSlots}) + requested ({cmd.OpeningsCount}) > approved ({budget.ApprovedHeadcount}).");
            }
        }

        var record = new JobRequisitionRecord(
            Guid.NewGuid(), tenantId, cmd.DepartmentId, cmd.TerritoryId, cmd.PositionId, cmd.FiscalYear,
            normCode, cmd.Title.Trim(), cmd.OpeningsCount, 0, RequisitionStatus.Open, createdBy, clock.UtcNow);
        await repo.SaveJobRequisitionAsync(record, ct);
        return Result<JobRequisitionRecord>.Success(record);
    }

    public Task<IReadOnlyList<JobRequisitionRecord>> ListJobRequisitionsAsync(Guid tenantId, Guid? departmentId, RequisitionStatus? status, CancellationToken ct = default)
        => repo.ListJobRequisitionsAsync(tenantId, departmentId, status, ct);

    public async Task<Result<CandidateRecord>> CreateCandidateAsync(Guid tenantId, CreateCandidateCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.FullName) || string.IsNullOrWhiteSpace(cmd.Email))
            return Result<CandidateRecord>.Failure("VALIDATION_ERROR", "Candidate FullName and Email are required.");

        var record = new CandidateRecord(
            Guid.NewGuid(), tenantId, cmd.FullName.Trim(), cmd.Email.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(cmd.PhoneNumber) ? null : cmd.PhoneNumber.Trim(),
            string.IsNullOrWhiteSpace(cmd.SourceChannel) ? "DIRECT" : cmd.SourceChannel.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(cmd.ResumeSummary) ? null : cmd.ResumeSummary.Trim(),
            clock.UtcNow);
        await repo.SaveCandidateAsync(record, ct);
        return Result<CandidateRecord>.Success(record);
    }

    public Task<IReadOnlyList<CandidateRecord>> ListCandidatesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListCandidatesAsync(tenantId, ct);

    public async Task<Result<JobApplicationRecord>> CreateJobApplicationAsync(Guid tenantId, CreateJobApplicationCommand cmd, CancellationToken ct = default)
    {
        var req = await repo.GetJobRequisitionByIdAsync(tenantId, cmd.RequisitionId, ct);
        if (req is null) return Result<JobApplicationRecord>.Failure("NOT_FOUND", "Job requisition not found.");
        if (req.Status != RequisitionStatus.Open) return Result<JobApplicationRecord>.Failure("CONFLICT", "Job requisition is not open.");
        if (await repo.GetCandidateByIdAsync(tenantId, cmd.CandidateId, ct) is null)
            return Result<JobApplicationRecord>.Failure("NOT_FOUND", "Candidate not found.");

        var record = new JobApplicationRecord(
            Guid.NewGuid(), tenantId, cmd.RequisitionId, cmd.CandidateId, ApplicationStage.Applied,
            null, cmd.OfferedSalaryMonthly, null, cmd.Notes, clock.UtcNow);
        await repo.SaveJobApplicationAsync(record, ct);
        return Result<JobApplicationRecord>.Success(record);
    }

    public async Task<Result<JobApplicationRecord>> AdvanceApplicationStageAsync(Guid tenantId, Guid applicationId, AdvanceApplicationStageCommand cmd, CancellationToken ct = default)
    {
        var app = await repo.GetJobApplicationByIdAsync(tenantId, applicationId, ct);
        if (app is null) return Result<JobApplicationRecord>.Failure("NOT_FOUND", "Job application not found.");
        if (app.Stage == ApplicationStage.Hired) return Result<JobApplicationRecord>.Failure("CONFLICT", "Application is already Hired.");
        if (cmd.InterviewScore is < 0m or > 100m) return Result<JobApplicationRecord>.Failure("VALIDATION_ERROR", "InterviewScore must be between 0 and 100.");

        var updated = app with
        {
            Stage = cmd.Stage,
            InterviewScore = cmd.InterviewScore ?? app.InterviewScore,
            OfferedSalaryMonthly = cmd.OfferedSalaryMonthly ?? app.OfferedSalaryMonthly,
            Notes = string.IsNullOrWhiteSpace(cmd.Notes) ? app.Notes : cmd.Notes.Trim(),
            UpdatedAtUtc = clock.UtcNow
        };
        await repo.SaveJobApplicationAsync(updated, ct);
        return Result<JobApplicationRecord>.Success(updated);
    }

    /// <summary>
    /// 1-Click Hire: Converts an ATS Application into an active EmployeeRecord (with UMP/UMK guard)
    /// and automatically spawns an Onboarding LifecycleCase + default onboarding tasks.
    /// </summary>
    public async Task<Result<HireCandidateResultDto>> HireCandidateAsync(Guid tenantId, Guid applicationId, HireCandidateCommand cmd, string actor, string correlationId, CancellationToken ct = default)
    {
        var app = await repo.GetJobApplicationByIdAsync(tenantId, applicationId, ct);
        if (app is null) return Result<HireCandidateResultDto>.Failure("NOT_FOUND", "Job application not found.");
        if (app.Stage == ApplicationStage.Hired) return Result<HireCandidateResultDto>.Failure("CONFLICT", "Candidate is already hired.");

        var req = await repo.GetJobRequisitionByIdAsync(tenantId, app.RequisitionId, ct);
        var cand = await repo.GetCandidateByIdAsync(tenantId, app.CandidateId, ct);
        if (req is null || cand is null) return Result<HireCandidateResultDto>.Failure("NOT_FOUND", "Requisition or candidate missing.");

        var salary = cmd.BaseSalaryMonthly ?? app.OfferedSalaryMonthly ?? 0m;
        var empRes = await coreHrService.CreateEmployeeAsync(tenantId, new CreateEmployeeCommand(
            cmd.LegalEntityId, cmd.BranchId, req.TerritoryId, req.DepartmentId, req.PositionId,
            null, null, null, cmd.EmployeeCode, cand.FullName, cand.Email, cand.PhoneNumber,
            cmd.DateOfBirth, cmd.HireDate, cmd.EmploymentType, cmd.PtkpStatus, salary), actor, correlationId, ct);

        if (!empRes.IsSuccess)
            return Result<HireCandidateResultDto>.Failure(empRes.Error!.Code, empRes.Error.Message);

        var emp = empRes.Value!;
        var updatedApp = app with { Stage = ApplicationStage.Hired, HiredEmployeeId = emp.Id, UpdatedAtUtc = clock.UtcNow };
        await repo.SaveJobApplicationAsync(updatedApp, ct);

        var newHiredCount = req.HiredCount + 1;
        await repo.SaveJobRequisitionAsync(req with
        {
            HiredCount = newHiredCount,
            Status = newHiredCount >= req.OpeningsCount ? RequisitionStatus.Filled : req.Status
        }, ct);

        var onboardingRes = await CreateLifecycleCaseAsync(tenantId, new CreateLifecycleCaseCommand(
            emp.Id, LifecycleCaseType.Onboarding, cmd.HireDate.AddDays(14), $"Auto-spawned from ATS Hire ({req.Code})"), actor, ct);

        return Result<HireCandidateResultDto>.Success(new HireCandidateResultDto(updatedApp, emp, onboardingRes.Value!));
    }

    public Task<IReadOnlyList<JobApplicationRecord>> ListJobApplicationsAsync(Guid tenantId, Guid? requisitionId, CancellationToken ct = default)
        => repo.ListJobApplicationsAsync(tenantId, requisitionId, ct);

    // =========================================================================
    // Pillar 9: Onboarding & Offboarding (PP 35/2021 Severance + Auto-IAM Revoke)
    // =========================================================================
    public static (decimal YearsOfService, decimal SeveranceMonths, decimal UpmkMonths) CalculatePp35SeveranceMultipliers(DateOnly hireDate, DateOnly terminationDate)
    {
        var days = Math.Max(0, terminationDate.DayNumber - hireDate.DayNumber);
        var years = decimal.Round(days / 365.25m, 2, MidpointRounding.AwayFromZero);

        // PP 35/2021 Pasal 40 Ayat (2) Uang Pesangon: 1..9 months
        decimal pesangonMonths = years switch
        {
            < 1m => 1m,
            < 2m => 2m,
            < 3m => 3m,
            < 4m => 4m,
            < 5m => 5m,
            < 6m => 6m,
            < 7m => 7m,
            < 8m => 8m,
            _ => 9m
        };

        // PP 35/2021 Pasal 40 Ayat (3) Uang Penghargaan Masa Kerja (UPMK): 0..10 months
        decimal upmkMonths = years switch
        {
            < 3m => 0m,
            < 6m => 2m,
            < 9m => 3m,
            < 12m => 4m,
            < 15m => 5m,
            < 18m => 6m,
            < 21m => 7m,
            < 24m => 8m,
            _ => 10m
        };

        return (years, pesangonMonths, upmkMonths);
    }

    public async Task<Result<LifecycleCaseRecord>> CreateLifecycleCaseAsync(Guid tenantId, CreateLifecycleCaseCommand cmd, string createdBy, CancellationToken ct = default)
    {
        var emp = await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct);
        if (emp is null) return Result<LifecycleCaseRecord>.Failure("NOT_FOUND", "Employee not found.");

        decimal years = 0m, severance = 0m, upmk = 0m;
        if (cmd.CaseType == LifecycleCaseType.Offboarding)
        {
            var (y, pesM, upmkM) = CalculatePp35SeveranceMultipliers(emp.HireDate, cmd.TargetDate);
            years = y;
            severance = decimal.Round(emp.BaseSalaryMonthly * pesM, 2, MidpointRounding.AwayFromZero);
            upmk = decimal.Round(emp.BaseSalaryMonthly * upmkM, 2, MidpointRounding.AwayFromZero);
        }

        var now = clock.UtcNow;
        var lcCase = new LifecycleCaseRecord(
            Guid.NewGuid(), tenantId, cmd.EmployeeId, cmd.CaseType, LifecycleCaseStatus.InProgress,
            cmd.TargetDate, years, severance, upmk, severance + upmk, false,
            string.IsNullOrWhiteSpace(cmd.Reason) ? null : cmd.Reason.Trim(), createdBy, now, null);
        await repo.SaveLifecycleCaseAsync(lcCase, ct);

        string[] defaultTasks = cmd.CaseType == LifecycleCaseType.Onboarding
            ? ["Setup Email & Akun NERP IAM", "Penyerahan Aset & ID Card", "Orientasi K3 & SOP Perusahaan"]
            : ["Handover Pekerjaan & Aset IT", "Clearance Finance & BPJS", "Revokasi Akses IAM & Token"];

        foreach (var title in defaultTasks)
        {
            await repo.SaveLifecycleTaskAsync(new LifecycleTaskRecord(
                Guid.NewGuid(), tenantId, lcCase.Id, title, "HR_ADMIN", false, null, null), ct);
        }

        return Result<LifecycleCaseRecord>.Success(lcCase);
    }

    public async Task<Result<LifecycleCaseRecord>> CompleteLifecycleCaseAsync(Guid tenantId, Guid caseId, string completedBy, string correlationId, CancellationToken ct = default)
    {
        var lcCase = await repo.GetLifecycleCaseByIdAsync(tenantId, caseId, ct);
        if (lcCase is null) return Result<LifecycleCaseRecord>.Failure("NOT_FOUND", "Lifecycle case not found.");
        if (lcCase.Status == LifecycleCaseStatus.Completed) return Result<LifecycleCaseRecord>.Failure("CONFLICT", "Lifecycle case is already completed.");

        var now = clock.UtcNow;
        var tasks = await repo.ListLifecycleTasksAsync(tenantId, caseId, ct);
        foreach (var t in tasks.Where(x => !x.IsCompleted))
        {
            await repo.SaveLifecycleTaskAsync(t with { IsCompleted = true, CompletedBy = completedBy, CompletedAtUtc = now }, ct);
        }

        var iamRevoked = false;
        if (lcCase.CaseType == LifecycleCaseType.Offboarding)
        {
            var emp = await repo.GetEmployeeByIdAsync(tenantId, lcCase.EmployeeId, ct);
            if (emp is not null)
            {
                await repo.SaveEmployeeAsync(emp with
                {
                    Status = EmploymentStatus.Terminated,
                    TerminationDate = lcCase.TargetDate,
                    Version = emp.Version + 1
                }, ct);

                if (emp.LinkedUserId.HasValue)
                {
                    var revokeRes = await identityRevocationPort.RevokeAllUserAccessAsync(
                        tenantId, emp.LinkedUserId.Value, lcCase.Reason ?? "Employee offboarded", completedBy, ct);
                    iamRevoked = revokeRes.IsSuccess;
                }
            }
        }

        var completed = lcCase with { Status = LifecycleCaseStatus.Completed, IamAccessRevoked = iamRevoked, CompletedAtUtc = now };
        await repo.SaveLifecycleCaseAsync(completed, ct);

        await repo.AddOutboxAsync(new OutboxMessage(
            Guid.NewGuid(), tenantId,
            lcCase.CaseType == LifecycleCaseType.Offboarding ? "hr.employee.offboarded" : "hr.employee.onboarded",
            JsonSerializer.Serialize(new { completed.Id, completed.EmployeeId, completed.CaseType, completed.IamAccessRevoked }),
            correlationId, now), ct);

        return Result<LifecycleCaseRecord>.Success(completed);
    }

    public Task<IReadOnlyList<LifecycleCaseRecord>> ListLifecycleCasesAsync(Guid tenantId, Guid? employeeId, LifecycleCaseType? caseType, CancellationToken ct = default)
        => repo.ListLifecycleCasesAsync(tenantId, employeeId, caseType, ct);

    public Task<IReadOnlyList<LifecycleTaskRecord>> ListLifecycleTasksAsync(Guid tenantId, Guid caseId, CancellationToken ct = default)
        => repo.ListLifecycleTasksAsync(tenantId, caseId, ct);

    // =========================================================================
    // Pillar 10: Performance Management (Strict 100% KPI/OKR Weight Guard)
    // =========================================================================
    public async Task<Result<PerformanceCycleRecord>> CreatePerformanceCycleAsync(Guid tenantId, CreatePerformanceCycleCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<PerformanceCycleRecord>.Failure("VALIDATION_ERROR", "Cycle code and name are required.");
        if (cmd.EndDate < cmd.StartDate)
            return Result<PerformanceCycleRecord>.Failure("VALIDATION_ERROR", "EndDate must be on or after StartDate.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetPerformanceCycleByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<PerformanceCycleRecord>.Failure("CONFLICT", $"Performance cycle '{normCode}' already exists.");

        var record = new PerformanceCycleRecord(Guid.NewGuid(), tenantId, normCode, cmd.Name.Trim(), cmd.StartDate, cmd.EndDate, PerformanceCycleStatus.Open, clock.UtcNow);
        await repo.SavePerformanceCycleAsync(record, ct);
        return Result<PerformanceCycleRecord>.Success(record);
    }

    public Task<IReadOnlyList<PerformanceCycleRecord>> ListPerformanceCyclesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListPerformanceCyclesAsync(tenantId, ct);

    public async Task<Result<PerformanceReviewRecord>> SubmitPerformanceReviewAsync(Guid tenantId, SubmitPerformanceReviewCommand cmd, string reviewerUsername, CancellationToken ct = default)
    {
        if (await repo.GetPerformanceCycleByIdAsync(tenantId, cmd.CycleId, ct) is null)
            return Result<PerformanceReviewRecord>.Failure("NOT_FOUND", "Performance cycle not found.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<PerformanceReviewRecord>.Failure("NOT_FOUND", "Employee not found.");
        if (cmd.Goals is null || cmd.Goals.Count == 0)
            return Result<PerformanceReviewRecord>.Failure("HR_KPI_WEIGHT_INVALID", "At least one KPI/OKR goal is required.");

        var totalWeight = cmd.Goals.Sum(g => g.WeightPercent);
        if (totalWeight != 100m)
            return Result<PerformanceReviewRecord>.Failure("HR_KPI_WEIGHT_INVALID", $"Total KPI/OKR weight must equal exactly 100% (got {totalWeight:0.##}%).");
        if (cmd.FinalRating is < 1 or > 5)
            return Result<PerformanceReviewRecord>.Failure("VALIDATION_ERROR", "FinalRating must be between 1 and 5.");

        var calibrated = cmd.CalibratedScore ?? cmd.ManagerScore;
        var status = cmd.CalibratedScore.HasValue ? PerformanceReviewStatus.Calibrated : PerformanceReviewStatus.ManagerReviewed;
        var record = new PerformanceReviewRecord(
            Guid.NewGuid(), tenantId, cmd.CycleId, cmd.EmployeeId, reviewerUsername,
            JsonSerializer.Serialize(cmd.Goals, JsonOpts), totalWeight,
            decimal.Round(cmd.SelfScore, 2, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.ManagerScore, 2, MidpointRounding.AwayFromZero),
            decimal.Round(calibrated, 2, MidpointRounding.AwayFromZero),
            cmd.FinalRating, status, string.IsNullOrWhiteSpace(cmd.Comments) ? null : cmd.Comments.Trim(), clock.UtcNow);

        await repo.SavePerformanceReviewAsync(record, ct);
        return Result<PerformanceReviewRecord>.Success(record);
    }

    public Task<IReadOnlyList<PerformanceReviewRecord>> ListPerformanceReviewsAsync(Guid tenantId, Guid? cycleId, Guid? employeeId, CancellationToken ct = default)
        => repo.ListPerformanceReviewsAsync(tenantId, cycleId, employeeId, ct);

    // =========================================================================
    // Pillar 11: Learning & Development (LMS + Certification Expiry)
    // =========================================================================
    public async Task<Result<TrainingCourseRecord>> CreateTrainingCourseAsync(Guid tenantId, CreateTrainingCourseCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Title))
            return Result<TrainingCourseRecord>.Failure("VALIDATION_ERROR", "Course code and title are required.");
        if (cmd.DurationHours <= 0m)
            return Result<TrainingCourseRecord>.Failure("VALIDATION_ERROR", "DurationHours must be > 0.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetTrainingCourseByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<TrainingCourseRecord>.Failure("CONFLICT", $"Training course '{normCode}' already exists.");

        var record = new TrainingCourseRecord(
            Guid.NewGuid(), tenantId, normCode, cmd.Title.Trim(),
            string.IsNullOrWhiteSpace(cmd.Category) ? "GENERAL" : cmd.Category.Trim().ToUpperInvariant(),
            cmd.IsMandatory, decimal.Round(cmd.DurationHours, 2, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.PassingScore, 2, MidpointRounding.AwayFromZero),
            cmd.CertificateValidityMonths, true, clock.UtcNow);
        await repo.SaveTrainingCourseAsync(record, ct);
        return Result<TrainingCourseRecord>.Success(record);
    }

    public Task<IReadOnlyList<TrainingCourseRecord>> ListTrainingCoursesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListTrainingCoursesAsync(tenantId, ct);

    public async Task<Result<TrainingEnrollmentRecord>> EnrollTrainingAsync(Guid tenantId, EnrollTrainingCommand cmd, CancellationToken ct = default)
    {
        if (await repo.GetTrainingCourseByIdAsync(tenantId, cmd.CourseId, ct) is null)
            return Result<TrainingEnrollmentRecord>.Failure("NOT_FOUND", "Training course not found.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<TrainingEnrollmentRecord>.Failure("NOT_FOUND", "Employee not found.");

        var record = new TrainingEnrollmentRecord(
            Guid.NewGuid(), tenantId, cmd.CourseId, cmd.EmployeeId, TrainingEnrollmentStatus.Enrolled,
            null, clock.UtcNow, null, null);
        await repo.SaveTrainingEnrollmentAsync(record, ct);
        return Result<TrainingEnrollmentRecord>.Success(record);
    }

    public async Task<Result<TrainingEnrollmentRecord>> CompleteTrainingAsync(Guid tenantId, Guid enrollmentId, CompleteTrainingCommand cmd, CancellationToken ct = default)
    {
        var enr = await repo.GetTrainingEnrollmentByIdAsync(tenantId, enrollmentId, ct);
        if (enr is null) return Result<TrainingEnrollmentRecord>.Failure("NOT_FOUND", "Training enrollment not found.");
        var course = await repo.GetTrainingCourseByIdAsync(tenantId, enr.CourseId, ct);
        if (course is null) return Result<TrainingEnrollmentRecord>.Failure("NOT_FOUND", "Training course not found.");
        if (cmd.AssessmentScore is < 0m or > 100m)
            return Result<TrainingEnrollmentRecord>.Failure("VALIDATION_ERROR", "AssessmentScore must be between 0 and 100.");

        var now = clock.UtcNow;
        var passed = cmd.AssessmentScore >= course.PassingScore;
        var expiresAt = passed && course.CertificateValidityMonths.HasValue
            ? now.AddMonths(course.CertificateValidityMonths.Value)
            : (DateTimeOffset?)null;

        var updated = enr with
        {
            Status = passed ? TrainingEnrollmentStatus.Completed : TrainingEnrollmentStatus.Failed,
            AssessmentScore = decimal.Round(cmd.AssessmentScore, 2, MidpointRounding.AwayFromZero),
            CompletedAtUtc = now,
            CertificateExpiresAtUtc = expiresAt
        };
        await repo.SaveTrainingEnrollmentAsync(updated, ct);
        return Result<TrainingEnrollmentRecord>.Success(updated);
    }

    public Task<IReadOnlyList<TrainingEnrollmentRecord>> ListTrainingEnrollmentsAsync(Guid tenantId, Guid? courseId, Guid? employeeId, CancellationToken ct = default)
        => repo.ListTrainingEnrollmentsAsync(tenantId, courseId, employeeId, ct);
}
