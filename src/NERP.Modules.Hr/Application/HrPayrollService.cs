using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Application;

public sealed record CreateBenefitPlanCommand(
    string Code,
    string Name,
    BenefitPlanType PlanType,
    decimal EmployerMonthlyContribution,
    decimal EmployeeMonthlyContribution,
    bool IsTaxable,
    string CurrencyCode = "IDR");

public sealed record EnrollEmployeeBenefitCommand(
    Guid EmployeeId,
    Guid BenefitPlanId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null,
    int DependentCount = 0);

public sealed record CreatePayrollPolicyCommand(
    Guid TerritoryId,
    string Code,
    string Name,
    decimal BpjsKesEmployerRate = 0.04m,
    decimal BpjsKesEmployeeRate = 0.01m,
    decimal BpjsKesSalaryCap = 12_000_000m,
    decimal BpjsJhtEmployerRate = 0.037m,
    decimal BpjsJhtEmployeeRate = 0.02m,
    decimal BpjsJpEmployerRate = 0.02m,
    decimal BpjsJpEmployeeRate = 0.01m,
    decimal BpjsJpSalaryCap = 10_547_400m,
    decimal BpjsJkkEmployerRate = 0.0024m,
    decimal BpjsJkmEmployerRate = 0.0030m,
    decimal OvertimeFirstHourMultiplier = 1.5m,
    decimal OvertimeSubsequentMultiplier = 2.0m,
    bool EnablePph21Ter = true,
    string SalaryExpenseAccountCode = "5210",
    string BpjsCompanyExpenseAccountCode = "5220",
    string Pph21PayableAccountCode = "2130",
    string BpjsPayableAccountCode = "2140",
    string NetSalaryPayableAccountCode = "2150");

public sealed record CalculatePayrollRunCommand(
    Guid LegalEntityId,
    Guid TerritoryId,
    Guid PolicyId,
    string PeriodCode,
    DateOnly PeriodStart,
    DateOnly PeriodEnd);

public sealed record PayrollRunDetailDto(
    PayrollRunRecord Run,
    IReadOnlyList<PayrollItemRecord> Items);

public sealed class HrPayrollService(
    IHrRepository repo,
    IHrFinancePostingPort financePostingPort,
    IClock clock)
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _payrollStripes = new(StringComparer.Ordinal);

    // =========================================================================
    // Pillar 6: Benefits Administration
    // =========================================================================
    public async Task<Result<BenefitPlanRecord>> CreateBenefitPlanAsync(Guid tenantId, CreateBenefitPlanCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<BenefitPlanRecord>.Failure("VALIDATION_ERROR", "Benefit plan code and name are required.");
        if (cmd.EmployerMonthlyContribution < 0m || cmd.EmployeeMonthlyContribution < 0m)
            return Result<BenefitPlanRecord>.Failure("VALIDATION_ERROR", "Benefit contributions cannot be negative.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetBenefitPlanByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<BenefitPlanRecord>.Failure("CONFLICT", $"Benefit plan '{normCode}' already exists.");

        var record = new BenefitPlanRecord(
            Guid.NewGuid(),
            tenantId,
            normCode,
            cmd.Name.Trim(),
            cmd.PlanType,
            decimal.Round(cmd.EmployerMonthlyContribution, 4, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.EmployeeMonthlyContribution, 4, MidpointRounding.AwayFromZero),
            cmd.IsTaxable,
            string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? "IDR" : cmd.CurrencyCode.Trim().ToUpperInvariant(),
            true,
            clock.UtcNow);
        await repo.SaveBenefitPlanAsync(record, ct);
        return Result<BenefitPlanRecord>.Success(record);
    }

    public Task<IReadOnlyList<BenefitPlanRecord>> ListBenefitPlansAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListBenefitPlansAsync(tenantId, ct);

    public async Task<Result<EmployeeBenefitEnrollmentRecord>> EnrollEmployeeBenefitAsync(Guid tenantId, EnrollEmployeeBenefitCommand cmd, string createdBy, CancellationToken ct = default)
    {
        if (cmd.DependentCount < 0)
            return Result<EmployeeBenefitEnrollmentRecord>.Failure("VALIDATION_ERROR", "DependentCount cannot be negative.");
        if (cmd.EffectiveTo.HasValue && cmd.EffectiveTo.Value < cmd.EffectiveFrom)
            return Result<EmployeeBenefitEnrollmentRecord>.Failure("VALIDATION_ERROR", "EffectiveTo must be on or after EffectiveFrom.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<EmployeeBenefitEnrollmentRecord>.Failure("NOT_FOUND", "Employee not found.");
        if (await repo.GetBenefitPlanByIdAsync(tenantId, cmd.BenefitPlanId, ct) is null)
            return Result<EmployeeBenefitEnrollmentRecord>.Failure("NOT_FOUND", "Benefit plan not found.");

        var record = new EmployeeBenefitEnrollmentRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.EmployeeId,
            cmd.BenefitPlanId,
            cmd.EffectiveFrom,
            cmd.EffectiveTo,
            cmd.DependentCount,
            true,
            clock.UtcNow,
            createdBy);
        await repo.SaveBenefitEnrollmentAsync(record, ct);
        return Result<EmployeeBenefitEnrollmentRecord>.Success(record);
    }

    public Task<IReadOnlyList<EmployeeBenefitEnrollmentRecord>> ListBenefitEnrollmentsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
        => repo.ListBenefitEnrollmentsAsync(tenantId, employeeId, false, ct);

    // =========================================================================
    // Pillar 7: Multi-Territory Payroll & Finance GL Integration
    // =========================================================================
    public async Task<Result<PayrollPolicyRecord>> CreatePayrollPolicyAsync(Guid tenantId, CreatePayrollPolicyCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<PayrollPolicyRecord>.Failure("VALIDATION_ERROR", "Payroll policy code and name are required.");
        if (await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct) is null)
            return Result<PayrollPolicyRecord>.Failure("NOT_FOUND", "Territory not found.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetPayrollPolicyByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<PayrollPolicyRecord>.Failure("CONFLICT", $"Payroll policy '{normCode}' already exists.");

        var record = new PayrollPolicyRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.TerritoryId,
            normCode,
            cmd.Name.Trim(),
            cmd.BpjsKesEmployerRate,
            cmd.BpjsKesEmployeeRate,
            cmd.BpjsKesSalaryCap,
            cmd.BpjsJhtEmployerRate,
            cmd.BpjsJhtEmployeeRate,
            cmd.BpjsJpEmployerRate,
            cmd.BpjsJpEmployeeRate,
            cmd.BpjsJpSalaryCap,
            cmd.BpjsJkkEmployerRate,
            cmd.BpjsJkmEmployerRate,
            cmd.OvertimeFirstHourMultiplier,
            cmd.OvertimeSubsequentMultiplier,
            cmd.EnablePph21Ter,
            cmd.SalaryExpenseAccountCode.Trim().ToUpperInvariant(),
            cmd.BpjsCompanyExpenseAccountCode.Trim().ToUpperInvariant(),
            cmd.Pph21PayableAccountCode.Trim().ToUpperInvariant(),
            cmd.BpjsPayableAccountCode.Trim().ToUpperInvariant(),
            cmd.NetSalaryPayableAccountCode.Trim().ToUpperInvariant(),
            true,
            clock.UtcNow);
        await repo.SavePayrollPolicyAsync(record, ct);
        return Result<PayrollPolicyRecord>.Success(record);
    }

    public Task<IReadOnlyList<PayrollPolicyRecord>> ListPayrollPoliciesAsync(Guid tenantId, Guid? territoryId, CancellationToken ct = default)
        => repo.ListPayrollPoliciesAsync(tenantId, territoryId, ct);

    public async Task<Result<PayrollRunDetailDto>> CalculatePayrollRunAsync(Guid tenantId, CalculatePayrollRunCommand cmd, string calculatedBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.PeriodCode))
            return Result<PayrollRunDetailDto>.Failure("VALIDATION_ERROR", "PeriodCode (e.g. 2026-04) is required.");
        if (cmd.PeriodEnd < cmd.PeriodStart)
            return Result<PayrollRunDetailDto>.Failure("VALIDATION_ERROR", "PeriodEnd must be on or after PeriodStart.");

        var territory = await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct);
        if (territory is null)
            return Result<PayrollRunDetailDto>.Failure("NOT_FOUND", "Territory not found.");

        var policy = await repo.GetPayrollPolicyByIdAsync(tenantId, cmd.PolicyId, ct);
        if (policy is null || policy.TerritoryId != cmd.TerritoryId)
            return Result<PayrollRunDetailDto>.Failure("NOT_FOUND", "Payroll policy not found for the selected territory.");

        var normPeriod = cmd.PeriodCode.Trim().ToUpperInvariant();
        var gate = _payrollStripes.GetOrAdd($"{tenantId}:{cmd.LegalEntityId}:{cmd.TerritoryId}:{normPeriod}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var existing = await repo.GetPayrollRunByScopeAsync(tenantId, cmd.LegalEntityId, cmd.TerritoryId, normPeriod, ct);
            if (existing is not null && existing.Status != PayrollRunStatus.Cancelled)
                return Result<PayrollRunDetailDto>.Failure("CONFLICT", $"Payroll run for period '{normPeriod}' already exists ({existing.Status}).");

            var employees = (await repo.ListEmployeesAsync(tenantId, null, cmd.TerritoryId, EmploymentStatus.Active, ct))
                .Where(e => !e.LegalEntityId.HasValue || e.LegalEntityId.Value == cmd.LegalEntityId)
                .ToList();
            if (employees.Count == 0)
                return Result<PayrollRunDetailDto>.Failure("VALIDATION_ERROR", "No active employees found in the selected territory/legal entity.");

            var allPlans = (await repo.ListBenefitPlansAsync(tenantId, ct)).ToDictionary(p => p.Id);
            var allEnrollments = await repo.ListBenefitEnrollmentsAsync(tenantId, null, true, ct);
            var allOvertime = await repo.ListOvertimeRequestsAsync(tenantId, null, HrApprovalStatus.Approved, ct);
            var allLeaves = await repo.ListLeaveRequestsAsync(tenantId, null, HrApprovalStatus.Approved, ct);
            var allLeaveTypes = (await repo.ListLeaveTypesAsync(tenantId, ct)).ToDictionary(t => t.Id);
            var customBrackets = await repo.ListPph21TerBracketsAsync(tenantId, ct);

            var runId = Guid.NewGuid();
            var now = clock.UtcNow;
            var items = new List<PayrollItemRecord>(employees.Count);

            foreach (var emp in employees)
            {
                var approvedOtHours = allOvertime
                    .Where(o => o.EmployeeId == emp.Id && o.WorkDate >= cmd.PeriodStart && o.WorkDate <= cmd.PeriodEnd)
                    .Sum(o => o.RequestedHours);

                var unpaidLeaveDays = allLeaves
                    .Where(l => l.EmployeeId == emp.Id
                                && l.StartDate <= cmd.PeriodEnd
                                && l.EndDate >= cmd.PeriodStart
                                && allLeaveTypes.TryGetValue(l.LeaveTypeId, out var lt)
                                && !lt.IsPaid)
                    .Sum(l => l.RequestedDays);

                decimal benefitTaxable = 0m;
                decimal benefitNonTaxable = 0m;
                decimal benefitEmployee = 0m;
                foreach (var enr in allEnrollments.Where(e =>
                             e.EmployeeId == emp.Id
                             && e.EffectiveFrom <= cmd.PeriodEnd
                             && (!e.EffectiveTo.HasValue || e.EffectiveTo.Value >= cmd.PeriodStart)))
                {
                    if (!allPlans.TryGetValue(enr.BenefitPlanId, out var plan) || !plan.IsActive) continue;
                    if (plan.IsTaxable) benefitTaxable += plan.EmployerMonthlyContribution;
                    else benefitNonTaxable += plan.EmployerMonthlyContribution;
                    benefitEmployee += plan.EmployeeMonthlyContribution;
                }

                items.Add(HrPayrollEngine.CalculateItem(
                    tenantId,
                    runId,
                    emp,
                    territory,
                    policy,
                    approvedOtHours,
                    unpaidLeaveDays,
                    benefitTaxable,
                    benefitNonTaxable,
                    benefitEmployee,
                    customBrackets,
                    now));
            }

            var run = new PayrollRunRecord(
                runId,
                tenantId,
                cmd.LegalEntityId,
                cmd.TerritoryId,
                cmd.PolicyId,
                normPeriod,
                cmd.PeriodStart,
                cmd.PeriodEnd,
                territory.CurrencyCode,
                PayrollRunStatus.Calculated,
                items.Count,
                items.Sum(i => i.GrossPay),
                items.Sum(i => i.OvertimePay),
                items.Sum(i => i.BenefitEmployer),
                items.Sum(i => i.BenefitEmployee),
                items.Sum(i => i.BpjsKesEmployer + i.BpjsTkEmployer),
                items.Sum(i => i.BpjsKesEmployee + i.BpjsTkEmployee),
                items.Sum(i => i.Pph21Tax),
                items.Sum(i => i.NetTakeHomePay),
                null,
                calculatedBy,
                now,
                null,
                null);

            await repo.SavePayrollRunAsync(run, ct);
            await repo.AddPayrollItemsAsync(items, ct);

            return Result<PayrollRunDetailDto>.Success(new PayrollRunDetailDto(run, items));
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result<PayrollRunDetailDto>> ApproveAndPostPayrollRunAsync(
        Guid tenantId,
        Guid payrollRunId,
        string approvedBy,
        string correlationId,
        CancellationToken ct = default)
    {
        var run = await repo.GetPayrollRunByIdAsync(tenantId, payrollRunId, ct);
        if (run is null)
            return Result<PayrollRunDetailDto>.Failure("NOT_FOUND", "Payroll run not found.");

        var gate = _payrollStripes.GetOrAdd($"{tenantId}:run:{payrollRunId}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            run = await repo.GetPayrollRunByIdAsync(tenantId, payrollRunId, ct);
            if (run is null)
                return Result<PayrollRunDetailDto>.Failure("NOT_FOUND", "Payroll run not found.");
            if (run.Status != PayrollRunStatus.Calculated)
                return Result<PayrollRunDetailDto>.Failure("CONFLICT", $"Payroll run must be in Calculated status to approve/post (current: {run.Status}).");

            // Segregation of Duties (SoD): Payroll runner cannot approve & post their own payroll run
            if (run.CalculatedBy.Equals(approvedBy, StringComparison.OrdinalIgnoreCase))
                return Result<PayrollRunDetailDto>.Failure("HR_SOD_VIOLATION", "Payroll calculator cannot self-approve and post the same payroll run (SoD violation).");

            var policy = await repo.GetPayrollPolicyByIdAsync(tenantId, run.PolicyId, ct);
            if (policy is null)
                return Result<PayrollRunDetailDto>.Failure("NOT_FOUND", "Payroll policy not found.");

            var items = await repo.ListPayrollItemsAsync(tenantId, payrollRunId, ct);
            if (items.Count == 0)
                return Result<PayrollRunDetailDto>.Failure("CONFLICT", "Payroll run has zero items.");

            // Build strictly balanced GL Journal (Total Debit == Total Credit):
            // Dr Salary & Benefit Expense (GrossPay)
            // Dr Employer BPJS Expense (TotalBpjsEmployer)
            //   Cr PPh 21 Tax Payable (TotalPph21Tax)
            //   Cr BPJS & Benefit Payable (TotalBpjsEmployer + TotalBpjsEmployee + TotalBenefitEmployee)
            //   Cr Net Salary Payable (TotalNetPay)
            var glLines = new List<HrGlLineInput>();
            if (run.TotalGrossPay > 0m)
                glLines.Add(new HrGlLineInput(policy.SalaryExpenseAccountCode, $"Payroll Gross Salary {run.PeriodCode}", run.TotalGrossPay, 0m));
            if (run.TotalBpjsEmployer > 0m)
                glLines.Add(new HrGlLineInput(policy.BpjsCompanyExpenseAccountCode, $"Employer BPJS {run.PeriodCode}", run.TotalBpjsEmployer, 0m));

            if (run.TotalPph21Tax > 0m)
                glLines.Add(new HrGlLineInput(policy.Pph21PayableAccountCode, $"PPh 21 TER Payable {run.PeriodCode}", 0m, run.TotalPph21Tax));
            var totalBpjsAndBenefitPayable = run.TotalBpjsEmployer + run.TotalBpjsEmployee + run.TotalBenefitEmployee;
            if (totalBpjsAndBenefitPayable > 0m)
                glLines.Add(new HrGlLineInput(policy.BpjsPayableAccountCode, $"BPJS & Benefits Payable {run.PeriodCode}", 0m, totalBpjsAndBenefitPayable));
            if (run.TotalNetPay > 0m)
                glLines.Add(new HrGlLineInput(policy.NetSalaryPayableAccountCode, $"Net Payroll Payable {run.PeriodCode}", 0m, run.TotalNetPay));

            var glRes = await financePostingPort.PostBalancedPayrollJournalAsync(new HrGlPostingRequest(
                tenantId,
                run.LegalEntityId,
                run.PeriodEnd,
                $"PAY-{run.PeriodCode}-{run.Id.ToString("N")[..8].ToUpperInvariant()}",
                $"Auto-Posted HRMS Payroll Run {run.PeriodCode} ({run.EmployeeCount} employees)",
                run.CurrencyCode,
                $"HR-PAYROLL-{run.Id:N}",
                approvedBy,
                glLines), ct);

            if (!glRes.IsSuccess)
                return Result<PayrollRunDetailDto>.Failure(glRes.Error!.Code, glRes.Error.Message);

            var now = clock.UtcNow;
            var posted = run with
            {
                Status = PayrollRunStatus.ApprovedAndPosted,
                FinanceJournalEntryId = glRes.Value,
                ApprovedBy = approvedBy,
                ApprovedAtUtc = now
            };
            await repo.SavePayrollRunAsync(posted, ct);

            await repo.AddOutboxAsync(new OutboxMessage(
                Guid.NewGuid(),
                tenantId,
                "hr.payroll.posted",
                JsonSerializer.Serialize(new
                {
                    posted.Id,
                    posted.PeriodCode,
                    posted.EmployeeCount,
                    posted.FinanceJournalEntryId,
                    posted.ApprovedAtUtc
                }),
                correlationId,
                now), ct);

            return Result<PayrollRunDetailDto>.Success(new PayrollRunDetailDto(posted, items));
        }
        finally
        {
            gate.Release();
        }
    }

    public Task<IReadOnlyList<PayrollRunRecord>> ListPayrollRunsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default)
        => repo.ListPayrollRunsAsync(tenantId, periodCode, ct);

    public async Task<PayrollRunDetailDto?> GetPayrollRunDetailAsync(Guid tenantId, Guid payrollRunId, CancellationToken ct = default)
    {
        var run = await repo.GetPayrollRunByIdAsync(tenantId, payrollRunId, ct);
        if (run is null) return null;
        var items = await repo.ListPayrollItemsAsync(tenantId, payrollRunId, ct);
        return new PayrollRunDetailDto(run, items);
    }
}
