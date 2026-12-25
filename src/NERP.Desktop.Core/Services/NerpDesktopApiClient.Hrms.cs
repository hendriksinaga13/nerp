using System.Net.Http.Json;
using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record HrTerritoryDto(
    Guid Id,
    string Code,
    string Name,
    string CountryCode,
    string RegionName,
    string CurrencyCode,
    string TimeZoneId,
    decimal MinimumWageMonthly,
    decimal StandardWeeklyHours,
    decimal OvertimeDivisor)
{
    public string DisplayLabel => $"{Code} — {Name} (UMP: {CurrencyCode} {MinimumWageMonthly:N0})";
}

public sealed record HrDepartmentDto(Guid Id, string Code, string Name, string? CostCenterCode)
{
    public string DisplayLabel => $"{Code} — {Name}";
}

public sealed record HrJobPositionDto(Guid Id, Guid DepartmentId, string Code, string Title, string GradeLevel, decimal MinSalaryMonthly, decimal MaxSalaryMonthly, bool IsCriticalRole)
{
    public string DisplayLabel => $"{Code} — {Title} ({GradeLevel})";
}

public sealed record HrEmployeeDto(
    Guid Id,
    Guid TerritoryId,
    Guid DepartmentId,
    Guid PositionId,
    string EmployeeCode,
    string FullName,
    string WorkEmail,
    string EmploymentType,
    string Status,
    string PtkpStatus,
    decimal BaseSalaryMonthly,
    string CurrencyCode)
{
    public string DisplayLabel => $"{EmployeeCode} — {FullName}";
}

public sealed record HrLeaveTypeDto(Guid Id, string Code, string Name, bool IsPaid, decimal DefaultAnnualDays)
{
    public string DisplayLabel => $"{Code} — {Name} ({(IsPaid ? "Paid" : "Unpaid")})";
}

public sealed record HrLeaveRequestDto(
    Guid Id,
    Guid EmployeeId,
    Guid LeaveTypeId,
    string StartDate,
    string EndDate,
    decimal RequestedDays,
    string Reason,
    string Status,
    string RequestedBy,
    string? DecidedBy);

public sealed record HrBenefitPlanDto(
    Guid Id,
    string Code,
    string Name,
    string PlanType,
    decimal EmployerMonthlyContribution,
    decimal EmployeeMonthlyContribution,
    bool IsTaxable,
    string CurrencyCode)
{
    public string DisplayLabel => $"{Code} — {Name} (Co: {EmployerMonthlyContribution:N0} / Emp: {EmployeeMonthlyContribution:N0})";
}

public sealed record HrPayrollPolicyDto(
    Guid Id,
    Guid TerritoryId,
    string Code,
    string Name,
    bool EnablePph21Ter,
    string SalaryExpenseAccountCode,
    string NetSalaryPayableAccountCode)
{
    public string DisplayLabel => $"{Code} — {Name}";
}

public sealed record HrPayrollRunDto(
    Guid Id,
    Guid LegalEntityId,
    Guid TerritoryId,
    Guid PolicyId,
    string PeriodCode,
    string PeriodStart,
    string PeriodEnd,
    string CurrencyCode,
    string Status,
    int EmployeeCount,
    decimal TotalGrossPay,
    decimal TotalBpjsEmployer,
    decimal TotalBpjsEmployee,
    decimal TotalPph21Tax,
    decimal TotalNetPay,
    Guid? FinanceJournalEntryId,
    string CalculatedBy,
    string? ApprovedBy)
{
    public string DisplayLabel => $"{PeriodCode} — {Status} ({EmployeeCount} emp | Net {CurrencyCode} {TotalNetPay:N0})";
}

public sealed record HrPayrollItemDto(
    Guid Id,
    Guid PayrollRunId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string PtkpStatus,
    decimal BaseSalary,
    decimal OvertimeHours,
    decimal OvertimePay,
    decimal GrossPay,
    decimal BpjsKesEmployee,
    decimal BpjsTkEmployee,
    decimal BenefitEmployee,
    string Pph21TerCategory,
    decimal Pph21TerRatePercent,
    decimal Pph21Tax,
    decimal TotalDeductions,
    decimal NetTakeHomePay);

public sealed partial class NerpDesktopApiClient
{
    private async Task<ApiCallResult<JsonElement>> HrSendAsync(HttpMethod method, string path, object? payload = null, CancellationToken ct = default)
    {
        try
        {
            using var resp = await SendWithRefreshRetryAsync(() =>
            {
                var req = new HttpRequestMessage(method, BuildUri(path));
                var tokens = _tokenStore.Load();
                if (tokens is not null && !string.IsNullOrWhiteSpace(tokens.AccessToken))
                    req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens.AccessToken);
                if (payload is not null)
                    req.Content = JsonContent.Create(payload);
                return req;
            }, ct, suppressReLoginEvent: false);

            if (!resp.IsSuccessStatusCode)
            {
                var prob = await ReadProblemAsync(resp, ct);
                ApiProblemOccurred?.Invoke(this, prob);
                return new ApiCallResult<JsonElement>(false, default, prob);
            }

            var json = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            return ApiCallResult<JsonElement>.Ok(json);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            var prob = new ApiProblem(0, "HR_API_ERROR", ex.Message, string.Empty);
            ApiProblemOccurred?.Invoke(this, prob);
            return new ApiCallResult<JsonElement>(false, default, prob);
        }
    }

    public async Task<ApiCallResult<IReadOnlyList<HrTerritoryDto>>> ListHrTerritoriesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/territories", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrTerritoryDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.GetProperty("countryCode").GetString() ?? "ID",
            e.GetProperty("regionName").GetString() ?? "",
            e.GetProperty("currencyCode").GetString() ?? "IDR",
            e.GetProperty("timeZoneId").GetString() ?? "Asia/Jakarta",
            e.GetProperty("minimumWageMonthly").GetDecimal(),
            e.GetProperty("standardWeeklyHours").GetDecimal(),
            e.GetProperty("overtimeDivisor").GetDecimal())).ToList();
        return ApiCallResult<IReadOnlyList<HrTerritoryDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrTerritoryAsync(string code, string name, string countryCode, string regionName, string currencyCode, decimal minimumWageMonthly, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/territories", new
        {
            code, name, countryCode, regionName, currencyCode, timeZoneId = "Asia/Jakarta",
            minimumWageMonthly, standardWeeklyHours = 40m, overtimeDivisor = 173m
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrDepartmentDto>>> ListHrDepartmentsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/departments", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrDepartmentDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.TryGetProperty("costCenterCode", out var cc) ? cc.GetString() : null)).ToList();
        return ApiCallResult<IReadOnlyList<HrDepartmentDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrDepartmentAsync(string code, string name, string? costCenterCode, Guid? legalEntityId, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/departments", new { legalEntityId, code, name, costCenterCode }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrJobPositionDto>>> ListHrPositionsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/positions", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrJobPositionDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("departmentId").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("title").GetString() ?? "",
            e.GetProperty("gradeLevel").GetString() ?? "",
            e.GetProperty("minSalaryMonthly").GetDecimal(),
            e.GetProperty("maxSalaryMonthly").GetDecimal(),
            e.TryGetProperty("isCriticalRole", out var cr) && cr.GetBoolean())).ToList();
        return ApiCallResult<IReadOnlyList<HrJobPositionDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrPositionAsync(Guid departmentId, string code, string title, string gradeLevel, decimal minSalary, decimal maxSalary, bool isCriticalRole, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/positions", new
        {
            departmentId, code, title, gradeLevel, minSalaryMonthly = minSalary, maxSalaryMonthly = maxSalary, isCriticalRole
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrEmployeeDto>>> ListHrEmployeesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/employees", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrEmployeeDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("territoryId").GetGuid(),
            e.GetProperty("departmentId").GetGuid(),
            e.GetProperty("positionId").GetGuid(),
            e.GetProperty("employeeCode").GetString() ?? "",
            e.GetProperty("fullName").GetString() ?? "",
            e.GetProperty("workEmail").GetString() ?? "",
            e.GetProperty("employmentType").ToString(),
            e.GetProperty("status").ToString(),
            e.GetProperty("ptkpStatus").ToString(),
            e.GetProperty("baseSalaryMonthly").GetDecimal(),
            e.GetProperty("currencyCode").GetString() ?? "IDR")).ToList();
        return ApiCallResult<IReadOnlyList<HrEmployeeDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrEmployeeAsync(
        Guid? legalEntityId, Guid? branchId, Guid territoryId, Guid departmentId, Guid positionId,
        string employeeCode, string fullName, string workEmail, decimal baseSalaryMonthly, int ptkpStatus = 1, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/employees", new
        {
            legalEntityId, branchId, territoryId, departmentId, positionId,
            employeeCode, fullName, workEmail, dateOfBirth = "1995-01-01",
            hireDate = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            employmentType = 1, ptkpStatus, baseSalaryMonthly
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrLeaveTypeDto>>> ListHrLeaveTypesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/leave-types", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrLeaveTypeDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.GetProperty("isPaid").GetBoolean(),
            e.GetProperty("defaultAnnualDays").GetDecimal())).ToList();
        return ApiCallResult<IReadOnlyList<HrLeaveTypeDto>>.Ok(list);
    }

    public async Task<ApiCallResult<IReadOnlyList<HrLeaveRequestDto>>> ListHrLeaveRequestsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/leave-requests", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrLeaveRequestDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("employeeId").GetGuid(),
            e.GetProperty("leaveTypeId").GetGuid(),
            e.GetProperty("startDate").GetString() ?? "",
            e.GetProperty("endDate").GetString() ?? "",
            e.GetProperty("requestedDays").GetDecimal(),
            e.GetProperty("reason").GetString() ?? "",
            e.GetProperty("status").ToString(),
            e.GetProperty("requestedBy").GetString() ?? "",
            e.TryGetProperty("decidedBy", out var db) ? db.GetString() : null)).ToList();
        return ApiCallResult<IReadOnlyList<HrLeaveRequestDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> HrCheckInAsync(Guid employeeId, DateOnly workDate, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/attendance/check-in", new { employeeId, workDate = workDate.ToString("yyyy-MM-dd") }, ct);

    public Task<ApiCallResult<JsonElement>> HrCheckOutAsync(Guid employeeId, DateOnly workDate, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/attendance/check-out", new { employeeId, workDate = workDate.ToString("yyyy-MM-dd") }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrBenefitPlanDto>>> ListHrBenefitPlansAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/benefits/plans", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrBenefitPlanDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.GetProperty("planType").ToString(),
            e.GetProperty("employerMonthlyContribution").GetDecimal(),
            e.GetProperty("employeeMonthlyContribution").GetDecimal(),
            e.GetProperty("isTaxable").GetBoolean(),
            e.GetProperty("currencyCode").GetString() ?? "IDR")).ToList();
        return ApiCallResult<IReadOnlyList<HrBenefitPlanDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrBenefitPlanAsync(string code, string name, int planType, decimal employerContribution, decimal employeeContribution, bool isTaxable, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/benefits/plans", new
        {
            code, name, planType, employerMonthlyContribution = employerContribution,
            employeeMonthlyContribution = employeeContribution, isTaxable, currencyCode = "IDR"
        }, ct);

    public Task<ApiCallResult<JsonElement>> EnrollHrBenefitAsync(Guid employeeId, Guid benefitPlanId, int dependentCount, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/benefits/enrollments", new
        {
            employeeId, benefitPlanId,
            effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            dependentCount
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrPayrollPolicyDto>>> ListHrPayrollPoliciesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/payroll/policies", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrPayrollPolicyDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("territoryId").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.GetProperty("enablePph21Ter").GetBoolean(),
            e.GetProperty("salaryExpenseAccountCode").GetString() ?? "5210",
            e.GetProperty("netSalaryPayableAccountCode").GetString() ?? "2150")).ToList();
        return ApiCallResult<IReadOnlyList<HrPayrollPolicyDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrPayrollPolicyAsync(Guid territoryId, string code, string name, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/payroll/policies", new { territoryId, code, name }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrPayrollRunDto>>> ListHrPayrollRunsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/payroll/runs", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(ParsePayrollRun).ToList();
        return ApiCallResult<IReadOnlyList<HrPayrollRunDto>>.Ok(list);
    }

    public async Task<ApiCallResult<(HrPayrollRunDto Run, IReadOnlyList<HrPayrollItemDto> Items)>> GetHrPayrollRunDetailAsync(Guid runId, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, $"/api/v1/hr/payroll/runs/{runId}", null, ct);
        if (!res.IsSuccess) return new(false, default, res.Problem);
        var run = ParsePayrollRun(res.Value.GetProperty("run"));
        var items = res.Value.GetProperty("items").EnumerateArray().Select(ParsePayrollItem).ToList();
        return ApiCallResult<(HrPayrollRunDto, IReadOnlyList<HrPayrollItemDto>)>.Ok((run, items));
    }

    public async Task<ApiCallResult<(HrPayrollRunDto Run, IReadOnlyList<HrPayrollItemDto> Items)>> CalculateHrPayrollRunAsync(
        Guid legalEntityId, Guid territoryId, Guid policyId, string periodCode, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/hr/payroll/runs/calculate", new
        {
            legalEntityId, territoryId, policyId, periodCode,
            periodStart = periodStart.ToString("yyyy-MM-dd"),
            periodEnd = periodEnd.ToString("yyyy-MM-dd")
        }, ct);
        if (!res.IsSuccess) return new(false, default, res.Problem);
        var run = ParsePayrollRun(res.Value.GetProperty("run"));
        var items = res.Value.GetProperty("items").EnumerateArray().Select(ParsePayrollItem).ToList();
        return ApiCallResult<(HrPayrollRunDto, IReadOnlyList<HrPayrollItemDto>)>.Ok((run, items));
    }

    public Task<ApiCallResult<JsonElement>> ApproveAndPostHrPayrollRunAsync(Guid runId, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, $"/api/v1/hr/payroll/runs/{runId}/approve-and-post", new { }, ct);

    private static HrPayrollRunDto ParsePayrollRun(JsonElement e) => new(
        e.GetProperty("id").GetGuid(),
        e.GetProperty("legalEntityId").GetGuid(),
        e.GetProperty("territoryId").GetGuid(),
        e.GetProperty("policyId").GetGuid(),
        e.GetProperty("periodCode").GetString() ?? "",
        e.GetProperty("periodStart").GetString() ?? "",
        e.GetProperty("periodEnd").GetString() ?? "",
        e.GetProperty("currencyCode").GetString() ?? "IDR",
        e.GetProperty("status").ToString(),
        e.GetProperty("employeeCount").GetInt32(),
        e.GetProperty("totalGrossPay").GetDecimal(),
        e.GetProperty("totalBpjsEmployer").GetDecimal(),
        e.GetProperty("totalBpjsEmployee").GetDecimal(),
        e.GetProperty("totalPph21Tax").GetDecimal(),
        e.GetProperty("totalNetPay").GetDecimal(),
        e.TryGetProperty("financeJournalEntryId", out var jv) && jv.ValueKind == JsonValueKind.String ? jv.GetGuid() : null,
        e.GetProperty("calculatedBy").GetString() ?? "",
        e.TryGetProperty("approvedBy", out var ab) ? ab.GetString() : null);

    private static HrPayrollItemDto ParsePayrollItem(JsonElement e) => new(
        e.GetProperty("id").GetGuid(),
        e.GetProperty("payrollRunId").GetGuid(),
        e.GetProperty("employeeId").GetGuid(),
        e.GetProperty("employeeCode").GetString() ?? "",
        e.GetProperty("employeeName").GetString() ?? "",
        e.GetProperty("ptkpStatus").ToString(),
        e.GetProperty("baseSalary").GetDecimal(),
        e.GetProperty("overtimeHours").GetDecimal(),
        e.GetProperty("overtimePay").GetDecimal(),
        e.GetProperty("grossPay").GetDecimal(),
        e.GetProperty("bpjsKesEmployee").GetDecimal(),
        e.GetProperty("bpjsTkEmployee").GetDecimal(),
        e.GetProperty("benefitEmployee").GetDecimal(),
        e.GetProperty("pph21TerCategory").GetString() ?? "A",
        e.GetProperty("pph21TerRatePercent").GetDecimal(),
        e.GetProperty("pph21Tax").GetDecimal(),
        e.GetProperty("totalDeductions").GetDecimal(),
        e.GetProperty("netTakeHomePay").GetDecimal());

    // Wave HR-3 (Pillars 8-11) Desktop API Client Methods
    public async Task<ApiCallResult<IReadOnlyList<HrJobRequisitionDto>>> ListHrRequisitionsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/recruitment/requisitions", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrJobRequisitionDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("code").GetString() ?? "",
            e.GetProperty("title").GetString() ?? "", e.GetProperty("fiscalYear").GetInt32(),
            e.GetProperty("openingsCount").GetInt32(), e.GetProperty("hiredCount").GetInt32(),
            e.GetProperty("status").ToString())).ToList();
        return ApiCallResult<IReadOnlyList<HrJobRequisitionDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrRequisitionAsync(Guid deptId, Guid terrId, Guid posId, int fy, string code, string title, int openings, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/recruitment/requisitions", new
        {
            departmentId = deptId, territoryId = terrId, positionId = posId,
            fiscalYear = fy, code, title, openingsCount = openings
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrLifecycleCaseDto>>> ListHrLifecycleCasesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/lifecycle/cases", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrLifecycleCaseDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("employeeId").GetGuid(),
            e.GetProperty("caseType").ToString(), e.GetProperty("status").ToString(),
            e.GetProperty("targetDate").GetString() ?? "", e.GetProperty("totalSeveranceAmount").GetDecimal(),
            e.GetProperty("iamAccessRevoked").GetBoolean())).ToList();
        return ApiCallResult<IReadOnlyList<HrLifecycleCaseDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrLifecycleCaseAsync(Guid employeeId, int caseType, DateOnly targetDate, string reason, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/lifecycle/cases", new
        {
            employeeId, caseType, targetDate = targetDate.ToString("yyyy-MM-dd"), reason
        }, ct);

    public Task<ApiCallResult<JsonElement>> CompleteHrLifecycleCaseAsync(Guid caseId, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, $"/api/v1/hr/lifecycle/cases/{caseId}/complete", new { }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrTrainingCourseDto>>> ListHrCoursesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/lms/courses", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrTrainingCourseDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("code").GetString() ?? "",
            e.GetProperty("title").GetString() ?? "", e.GetProperty("category").GetString() ?? "",
            e.GetProperty("isMandatory").GetBoolean(), e.GetProperty("durationHours").GetDecimal(),
            e.GetProperty("passingScore").GetDecimal())).ToList();
        return ApiCallResult<IReadOnlyList<HrTrainingCourseDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateHrCourseAsync(string code, string title, string category, bool isMandatory, decimal durationHours, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/lms/courses", new
        {
            code, title, category, isMandatory, durationHours, passingScore = 75m, certificateValidityMonths = 12
        }, ct);

    // Wave HR-4 (Pillars 12-15) Desktop API Client Methods
    public async Task<ApiCallResult<IReadOnlyList<HrTalentProfileDto>>> ListHrTalentProfilesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/talent/profiles", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrTalentProfileDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("employeeId").GetGuid(),
            e.GetProperty("nineBoxLabel").GetString() ?? "", e.GetProperty("isHiPo").GetBoolean(),
            e.GetProperty("flightRisk").ToString(), e.TryGetProperty("idpSummary", out var idp) ? idp.GetString() : null)).ToList();
        return ApiCallResult<IReadOnlyList<HrTalentProfileDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> UpsertHrTalentProfileAsync(Guid employeeId, int performanceTier, int potentialTier, int flightRisk, string idpSummary, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/talent/profiles", new
        {
            employeeId, performanceTier, potentialTier, flightRisk, idpSummary
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrKeyPositionPlanDto>>> ListHrSuccessionPlansAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/succession/plans", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrKeyPositionPlanDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("positionId").GetGuid(),
            e.GetProperty("criticality").ToString(), e.GetProperty("benchStrengthStatus").GetString() ?? "",
            e.GetProperty("reviewDate").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<HrKeyPositionPlanDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> SubmitHrAnonymousPulseAsync(string period, string deptCode, string terrCode, int wellbeing, int workload, string comment, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/wellness/pulse", new
        {
            surveyPeriod = period, departmentCode = deptCode, territoryCode = terrCode,
            wellbeingScore = wellbeing, workloadScore = workload, anonymousComment = comment
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<HrAnalyticsSnapshotDto>>> ListHrAnalyticsSnapshotsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/hr/analytics/snapshots", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new HrAnalyticsSnapshotDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("periodCode").GetString() ?? "",
            e.GetProperty("activeHeadcount").GetInt32(), e.GetProperty("turnoverRatePercent").GetDecimal(),
            e.GetProperty("totalPayrollGross").GetDecimal(), e.GetProperty("totalPph21Tax").GetDecimal(),
            e.GetProperty("avgWellbeingScore").GetDecimal(), e.GetProperty("overtimeFatigueCount").GetInt32(),
            e.GetProperty("contentSha256").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<HrAnalyticsSnapshotDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> GenerateHrAnalyticsSnapshotAsync(string periodCode, Guid? territoryId, int year, int month, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/hr/analytics/snapshots", new
        {
            periodCode, territoryId, year, month
        }, ct);
}

public sealed record HrJobRequisitionDto(Guid Id, string Code, string Title, int FiscalYear, int OpeningsCount, int HiredCount, string Status);
public sealed record HrLifecycleCaseDto(Guid Id, Guid EmployeeId, string CaseType, string Status, string TargetDate, decimal TotalSeveranceAmount, bool IamAccessRevoked);
public sealed record HrTrainingCourseDto(Guid Id, string Code, string Title, string Category, bool IsMandatory, decimal DurationHours, decimal PassingScore);
public sealed record HrTalentProfileDto(Guid Id, Guid EmployeeId, string NineBoxLabel, bool IsHiPo, string FlightRisk, string? IdpSummary);
public sealed record HrKeyPositionPlanDto(Guid Id, Guid PositionId, string Criticality, string BenchStrengthStatus, string ReviewDate);
public sealed record HrAnalyticsSnapshotDto(Guid Id, string PeriodCode, int ActiveHeadcount, decimal TurnoverRatePercent, decimal TotalPayrollGross, decimal TotalPph21Tax, decimal AvgWellbeingScore, int OvertimeFatigueCount, string ContentSha256);
