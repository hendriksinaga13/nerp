using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Application;

public sealed record RecordEmployeeSkillCommand(Guid EmployeeId, string SkillName, int ProficiencyLevel);

public sealed record UpsertTalentProfileCommand(
    Guid EmployeeId,
    TalentTier PerformanceTier,
    TalentTier PotentialTier,
    FlightRiskLevel FlightRisk,
    string? IdpSummary = null);

public sealed record CreateKeyPositionPlanCommand(
    Guid PositionId,
    PositionCriticality Criticality,
    Guid? IncumbentEmployeeId,
    DateOnly ReviewDate);

public sealed record AddSuccessionCandidateCommand(
    Guid KeyPositionPlanId,
    Guid CandidateEmployeeId,
    SuccessionReadiness Readiness,
    bool IsEmergencyBackup = false,
    string? DevelopmentNotes = null);

public sealed record CreateWellnessProgramCommand(
    string Code,
    string Name,
    string Category,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal BudgetAmount,
    string CurrencyCode = "IDR");

public sealed record RecordWellnessCheckupCommand(
    Guid EmployeeId,
    DateOnly CheckupDate,
    FitToWorkStatus FitToWorkStatus,
    string ProviderName,
    string? MedicalDiagnosisNote = null);

public sealed record SubmitAnonymousPulseCommand(
    string SurveyPeriod,
    string DepartmentCode,
    string TerritoryCode,
    int WellbeingScore,
    int WorkloadScore,
    string? AnonymousComment = null);

public sealed record GenerateHrAnalyticsSnapshotCommand(
    string PeriodCode,
    Guid? TerritoryId = null,
    int Year = 2026,
    int Month = 4);

public sealed class HrTalentWellnessAnalyticsService(
    IHrRepository repo,
    IClock clock)
{
    // =========================================================================
    // Pillar 12: Talent Management (Skill Matrix, 9-Box Grid, IDP)
    // =========================================================================
    public async Task<Result<EmployeeSkillRecord>> RecordEmployeeSkillAsync(Guid tenantId, RecordEmployeeSkillCommand cmd, string verifiedBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.SkillName))
            return Result<EmployeeSkillRecord>.Failure("VALIDATION_ERROR", "SkillName is required.");
        if (cmd.ProficiencyLevel is < 1 or > 5)
            return Result<EmployeeSkillRecord>.Failure("VALIDATION_ERROR", "ProficiencyLevel must be between 1 and 5.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<EmployeeSkillRecord>.Failure("NOT_FOUND", "Employee not found.");

        var record = new EmployeeSkillRecord(
            Guid.NewGuid(), tenantId, cmd.EmployeeId, cmd.SkillName.Trim(), cmd.ProficiencyLevel, verifiedBy, clock.UtcNow);
        await repo.SaveEmployeeSkillAsync(record, ct);
        return Result<EmployeeSkillRecord>.Success(record);
    }

    public Task<IReadOnlyList<EmployeeSkillRecord>> ListEmployeeSkillsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
        => repo.ListEmployeeSkillsAsync(tenantId, employeeId, ct);

    public static (string Label, bool IsHiPo) ComputeNineBox(TalentTier performance, TalentTier potential) => (performance, potential) switch
    {
        (TalentTier.High, TalentTier.High) => ("Star (High/High)", true),
        (TalentTier.Medium, TalentTier.High) => ("High Potential", true),
        (TalentTier.High, TalentTier.Medium) => ("High Performer", true),
        (TalentTier.Medium, TalentTier.Medium) => ("Core Player", false),
        (TalentTier.High, TalentTier.Low) => ("Trusted Professional", false),
        (TalentTier.Low, TalentTier.High) => ("Enigma / Rough Diamond", false),
        (TalentTier.Medium, TalentTier.Low) => ("Effective", false),
        (TalentTier.Low, TalentTier.Medium) => ("Inconsistent", false),
        _ => ("Risk / Coaching Needed", false)
    };

    public async Task<Result<TalentProfileRecord>> UpsertTalentProfileAsync(Guid tenantId, UpsertTalentProfileCommand cmd, string assessedBy, CancellationToken ct = default)
    {
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<TalentProfileRecord>.Failure("NOT_FOUND", "Employee not found.");

        var (label, isHiPo) = ComputeNineBox(cmd.PerformanceTier, cmd.PotentialTier);
        var existing = await repo.GetTalentProfileByEmployeeAsync(tenantId, cmd.EmployeeId, ct);
        var record = new TalentProfileRecord(
            existing?.Id ?? Guid.NewGuid(), tenantId, cmd.EmployeeId, cmd.PerformanceTier, cmd.PotentialTier,
            label, isHiPo, cmd.FlightRisk, string.IsNullOrWhiteSpace(cmd.IdpSummary) ? null : cmd.IdpSummary.Trim(),
            assessedBy, clock.UtcNow);
        await repo.SaveTalentProfileAsync(record, ct);
        return Result<TalentProfileRecord>.Success(record);
    }

    public Task<IReadOnlyList<TalentProfileRecord>> ListTalentProfilesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListTalentProfilesAsync(tenantId, ct);

    // =========================================================================
    // Pillar 13: Succession Planning
    // =========================================================================
    public async Task<Result<KeyPositionPlanRecord>> CreateKeyPositionPlanAsync(Guid tenantId, CreateKeyPositionPlanCommand cmd, string createdBy, CancellationToken ct = default)
    {
        if (await repo.GetPositionByIdAsync(tenantId, cmd.PositionId, ct) is null)
            return Result<KeyPositionPlanRecord>.Failure("NOT_FOUND", "Job position not found.");
        if (cmd.IncumbentEmployeeId.HasValue && await repo.GetEmployeeByIdAsync(tenantId, cmd.IncumbentEmployeeId.Value, ct) is null)
            return Result<KeyPositionPlanRecord>.Failure("NOT_FOUND", "Incumbent employee not found.");

        var plan = new KeyPositionPlanRecord(
            Guid.NewGuid(), tenantId, cmd.PositionId, cmd.Criticality, cmd.IncumbentEmployeeId,
            "AT_RISK", cmd.ReviewDate, createdBy, clock.UtcNow);
        await repo.SaveKeyPositionPlanAsync(plan, ct);
        return Result<KeyPositionPlanRecord>.Success(plan);
    }

    public async Task<Result<SuccessionCandidateRecord>> AddSuccessionCandidateAsync(Guid tenantId, AddSuccessionCandidateCommand cmd, CancellationToken ct = default)
    {
        var plan = await repo.GetKeyPositionPlanByIdAsync(tenantId, cmd.KeyPositionPlanId, ct);
        if (plan is null) return Result<SuccessionCandidateRecord>.Failure("NOT_FOUND", "Key position plan not found.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.CandidateEmployeeId, ct) is null)
            return Result<SuccessionCandidateRecord>.Failure("NOT_FOUND", "Candidate employee not found.");

        var cand = new SuccessionCandidateRecord(
            Guid.NewGuid(), tenantId, cmd.KeyPositionPlanId, cmd.CandidateEmployeeId, cmd.Readiness,
            cmd.IsEmergencyBackup, string.IsNullOrWhiteSpace(cmd.DevelopmentNotes) ? null : cmd.DevelopmentNotes.Trim(), clock.UtcNow);
        await repo.SaveSuccessionCandidateAsync(cand, ct);

        // Recompute Bench Strength Status automatically
        var allCandidates = await repo.ListSuccessionCandidatesAsync(tenantId, plan.Id, ct);
        var hasReadyNow = allCandidates.Any(c => c.Readiness == SuccessionReadiness.ReadyNow);
        var benchStatus = hasReadyNow ? "STRONG" : allCandidates.Count > 0 ? "MODERATE" : "AT_RISK";
        await repo.SaveKeyPositionPlanAsync(plan with { BenchStrengthStatus = benchStatus }, ct);

        return Result<SuccessionCandidateRecord>.Success(cand);
    }

    public Task<IReadOnlyList<KeyPositionPlanRecord>> ListKeyPositionPlansAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListKeyPositionPlansAsync(tenantId, ct);

    public Task<IReadOnlyList<SuccessionCandidateRecord>> ListSuccessionCandidatesAsync(Guid tenantId, Guid? keyPositionPlanId, CancellationToken ct = default)
        => repo.ListSuccessionCandidatesAsync(tenantId, keyPositionPlanId, ct);

    // =========================================================================
    // Pillar 14: Employee Wellness (Programs, MCU, Anonymous Pulse & Fatigue Alerts)
    // =========================================================================
    public async Task<Result<WellnessProgramRecord>> CreateWellnessProgramAsync(Guid tenantId, CreateWellnessProgramCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<WellnessProgramRecord>.Failure("VALIDATION_ERROR", "Program code and name are required.");
        if (cmd.EndDate < cmd.StartDate)
            return Result<WellnessProgramRecord>.Failure("VALIDATION_ERROR", "EndDate must be on or after StartDate.");
        if (cmd.BudgetAmount < 0m)
            return Result<WellnessProgramRecord>.Failure("VALIDATION_ERROR", "BudgetAmount cannot be negative.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetWellnessProgramByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<WellnessProgramRecord>.Failure("CONFLICT", $"Wellness program '{normCode}' already exists.");

        var record = new WellnessProgramRecord(
            Guid.NewGuid(), tenantId, normCode, cmd.Name.Trim(),
            string.IsNullOrWhiteSpace(cmd.Category) ? "PREVENTIVE" : cmd.Category.Trim().ToUpperInvariant(),
            cmd.StartDate, cmd.EndDate, decimal.Round(cmd.BudgetAmount, 4, MidpointRounding.AwayFromZero),
            string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? "IDR" : cmd.CurrencyCode.Trim().ToUpperInvariant(),
            true, clock.UtcNow);
        await repo.SaveWellnessProgramAsync(record, ct);
        return Result<WellnessProgramRecord>.Success(record);
    }

    public Task<IReadOnlyList<WellnessProgramRecord>> ListWellnessProgramsAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListWellnessProgramsAsync(tenantId, ct);

    public async Task<Result<WellnessCheckupRecord>> RecordWellnessCheckupAsync(Guid tenantId, RecordWellnessCheckupCommand cmd, string recordedBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ProviderName))
            return Result<WellnessCheckupRecord>.Failure("VALIDATION_ERROR", "ProviderName is required.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<WellnessCheckupRecord>.Failure("NOT_FOUND", "Employee not found.");

        var record = new WellnessCheckupRecord(
            Guid.NewGuid(), tenantId, cmd.EmployeeId, cmd.CheckupDate, cmd.FitToWorkStatus,
            cmd.ProviderName.Trim(), string.IsNullOrWhiteSpace(cmd.MedicalDiagnosisNote) ? null : cmd.MedicalDiagnosisNote.Trim(),
            recordedBy, clock.UtcNow);
        await repo.SaveWellnessCheckupAsync(record, ct);
        return Result<WellnessCheckupRecord>.Success(record);
    }

    public Task<IReadOnlyList<WellnessCheckupRecord>> ListWellnessCheckupsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
        => repo.ListWellnessCheckupsAsync(tenantId, employeeId, ct);

    public async Task<Result<WellnessPulseResponseRecord>> SubmitAnonymousPulseAsync(Guid tenantId, SubmitAnonymousPulseCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.SurveyPeriod))
            return Result<WellnessPulseResponseRecord>.Failure("VALIDATION_ERROR", "SurveyPeriod is required.");
        if (cmd.WellbeingScore is < 1 or > 5 || cmd.WorkloadScore is < 1 or > 5)
            return Result<WellnessPulseResponseRecord>.Failure("VALIDATION_ERROR", "WellbeingScore and WorkloadScore must be between 1 and 5.");

        var record = new WellnessPulseResponseRecord(
            Guid.NewGuid(), tenantId, cmd.SurveyPeriod.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(cmd.DepartmentCode) ? "ALL" : cmd.DepartmentCode.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(cmd.TerritoryCode) ? "ALL" : cmd.TerritoryCode.Trim().ToUpperInvariant(),
            cmd.WellbeingScore, cmd.WorkloadScore,
            string.IsNullOrWhiteSpace(cmd.AnonymousComment) ? null : cmd.AnonymousComment.Trim(),
            clock.UtcNow);
        await repo.SaveWellnessPulseResponseAsync(record, ct);
        return Result<WellnessPulseResponseRecord>.Success(record);
    }

    public Task<IReadOnlyList<WellnessPulseResponseRecord>> ListWellnessPulseResponsesAsync(Guid tenantId, string? surveyPeriod, CancellationToken ct = default)
        => repo.ListWellnessPulseResponsesAsync(tenantId, surveyPeriod, ct);

    /// <summary>
    /// Flags employees whose approved monthly overtime exceeds the statutory fatigue threshold (default 40h/month).
    /// </summary>
    public async Task<IReadOnlyList<OvertimeFatigueAlertDto>> GetOvertimeFatigueAlertsAsync(Guid tenantId, int year, int month, decimal thresholdHours = 40m, CancellationToken ct = default)
    {
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var employees = await repo.ListEmployeesAsync(tenantId, null, null, EmploymentStatus.Active, ct);
        var approvedOt = await repo.ListOvertimeRequestsAsync(tenantId, null, HrApprovalStatus.Approved, ct);

        var alerts = new List<OvertimeFatigueAlertDto>();
        foreach (var emp in employees)
        {
            var totalHours = approvedOt
                .Where(o => o.EmployeeId == emp.Id && o.WorkDate >= start && o.WorkDate <= end)
                .Sum(o => o.RequestedHours);
            if (totalHours > thresholdHours)
            {
                var risk = totalHours >= thresholdHours * 1.5m ? "CRITICAL_FATIGUE" : "HIGH_FATIGUE";
                alerts.Add(new OvertimeFatigueAlertDto(emp.Id, emp.EmployeeCode, emp.FullName, totalHours, thresholdHours, risk));
            }
        }
        return alerts.OrderByDescending(a => a.TotalMonthlyOvertimeHours).ToList();
    }

    // =========================================================================
    // Pillar 15: HR Analytics & Compliance (Governed SHA-256 Snapshot & Safe CSV)
    // =========================================================================
    public async Task<Result<HrAnalyticsSnapshotRecord>> GenerateAnalyticsSnapshotAsync(Guid tenantId, GenerateHrAnalyticsSnapshotCommand cmd, string generatedBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.PeriodCode))
            return Result<HrAnalyticsSnapshotRecord>.Failure("VALIDATION_ERROR", "PeriodCode is required.");

        var normPeriod = cmd.PeriodCode.Trim().ToUpperInvariant();
        var allEmps = await repo.ListEmployeesAsync(tenantId, null, cmd.TerritoryId, null, ct);
        var activeCount = allEmps.Count(e => e.Status is EmploymentStatus.Active or EmploymentStatus.OnLeave);
        var newHires = allEmps.Count(e => e.HireDate.Year == cmd.Year && e.HireDate.Month == cmd.Month);
        var terminations = allEmps.Count(e => e.TerminationDate.HasValue && e.TerminationDate.Value.Year == cmd.Year && e.TerminationDate.Value.Month == cmd.Month);
        var turnover = activeCount > 0 ? decimal.Round((terminations / (decimal)activeCount) * 100m, 2, MidpointRounding.AwayFromZero) : 0m;

        var runs = (await repo.ListPayrollRunsAsync(tenantId, normPeriod, ct))
            .Where(r => !cmd.TerritoryId.HasValue || r.TerritoryId == cmd.TerritoryId.Value)
            .ToList();
        var totalGross = runs.Sum(r => r.TotalGrossPay);
        var totalPph21 = runs.Sum(r => r.TotalPph21Tax);
        var totalBpjs = runs.Sum(r => r.TotalBpjsEmployer + r.TotalBpjsEmployee);

        var pulses = await repo.ListWellnessPulseResponsesAsync(tenantId, normPeriod, ct);
        var avgWellbeing = pulses.Count > 0
            ? decimal.Round(pulses.Average(p => (decimal)p.WellbeingScore), 2, MidpointRounding.AwayFromZero)
            : 0m;

        var fatigueAlerts = await GetOvertimeFatigueAlertsAsync(tenantId, cmd.Year, cmd.Month, 40m, ct);
        var canonical = $"{tenantId:N}|{normPeriod}|{cmd.TerritoryId?.ToString("N") ?? "ALL"}|{activeCount}|{newHires}|{terminations}|{turnover:F2}|{totalGross:F2}|{totalPph21:F2}|{totalBpjs:F2}|{avgWellbeing:F2}|{fatigueAlerts.Count}";
        var sha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        var snapshot = new HrAnalyticsSnapshotRecord(
            Guid.NewGuid(), tenantId, normPeriod, cmd.TerritoryId, activeCount, newHires, terminations,
            turnover, totalGross, totalPph21, totalBpjs, avgWellbeing, fatigueAlerts.Count,
            sha256, generatedBy, clock.UtcNow);
        await repo.SaveHrAnalyticsSnapshotAsync(snapshot, ct);
        return Result<HrAnalyticsSnapshotRecord>.Success(snapshot);
    }

    public Task<IReadOnlyList<HrAnalyticsSnapshotRecord>> ListAnalyticsSnapshotsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default)
        => repo.ListHrAnalyticsSnapshotsAsync(tenantId, periodCode, ct);

    /// <summary>
    /// Generates an anti-formula-injection Statutory PPh 21 TER &amp; BPJS CSV export for a Payroll Run.
    /// Neutralizes any cell beginning with =, +, -, @, \t, or \r (OWASP CSV Injection defense).
    /// </summary>
    public async Task<Result<string>> ExportStatutoryPayrollCsvAsync(Guid tenantId, Guid payrollRunId, CancellationToken ct = default)
    {
        var run = await repo.GetPayrollRunByIdAsync(tenantId, payrollRunId, ct);
        if (run is null) return Result<string>.Failure("NOT_FOUND", "Payroll run not found.");
        var items = await repo.ListPayrollItemsAsync(tenantId, payrollRunId, ct);

        var sb = new StringBuilder();
        sb.AppendLine("PeriodCode,EmployeeCode,EmployeeName,PTKP,TerCategory,TerRatePercent,GrossPay,Pph21Tax,BpjsKesEmployer,BpjsKesEmployee,BpjsTkEmployer,BpjsTkEmployee,NetTakeHomePay");
        foreach (var i in items)
        {
            sb.AppendLine(string.Join(",",
                SafeCsvCell(run.PeriodCode),
                SafeCsvCell(i.EmployeeCode),
                SafeCsvCell(i.EmployeeName),
                SafeCsvCell(i.PtkpStatus.ToString()),
                SafeCsvCell(i.Pph21TerCategory),
                i.Pph21TerRatePercent.ToString("0.00", CultureInfo.InvariantCulture),
                i.GrossPay.ToString("0.00", CultureInfo.InvariantCulture),
                i.Pph21Tax.ToString("0.00", CultureInfo.InvariantCulture),
                i.BpjsKesEmployer.ToString("0.00", CultureInfo.InvariantCulture),
                i.BpjsKesEmployee.ToString("0.00", CultureInfo.InvariantCulture),
                i.BpjsTkEmployer.ToString("0.00", CultureInfo.InvariantCulture),
                i.BpjsTkEmployee.ToString("0.00", CultureInfo.InvariantCulture),
                i.NetTakeHomePay.ToString("0.00", CultureInfo.InvariantCulture)));
        }

        return Result<string>.Success(sb.ToString());
    }

    private static string SafeCsvCell(string? raw)
    {
        var val = (raw ?? string.Empty).Trim();
        if (val.Length > 0 && (val[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
        {
            val = "'" + val;
        }
        return $"\"{val.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
