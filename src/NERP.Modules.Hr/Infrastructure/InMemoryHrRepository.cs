using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.Hr.Application;
using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Infrastructure;

public sealed class InMemoryHrRepository : IHrRepository
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), HrTerritoryRecord> _territories = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TerritoryHolidayRecord> _holidays = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), DepartmentRecord> _departments = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), JobPositionRecord> _positions = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), EmployeeRecord> _employees = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), EmployeeAssignmentRecord> _assignments = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), HeadcountBudgetRecord> _headcountBudgets = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WorkShiftRecord> _shifts = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), ShiftRosterRecord> _rosters = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), AttendanceRecord> _attendance = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), OvertimeRequestRecord> _overtimeRequests = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), LeaveTypeRecord> _leaveTypes = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), LeaveBalanceRecord> _leaveBalances = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), LeaveRequestRecord> _leaveRequests = new();
    private readonly ConcurrentQueue<OutboxMessage> _outbox = new();

    public Task<HrTerritoryRecord?> GetTerritoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_territories.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<HrTerritoryRecord?> GetTerritoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_territories.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<HrTerritoryRecord>> ListTerritoriesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<HrTerritoryRecord>>(_territories.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveTerritoryAsync(HrTerritoryRecord territory, CancellationToken ct = default)
    {
        _territories[(territory.TenantId, territory.Id)] = territory;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TerritoryHolidayRecord>> ListTerritoryHolidaysAsync(Guid tenantId, Guid? territoryId, int? year, CancellationToken ct = default)
    {
        var q = _holidays.Values.Where(x => x.TenantId == tenantId);
        if (territoryId.HasValue) q = q.Where(x => x.TerritoryId == territoryId.Value);
        if (year.HasValue) q = q.Where(x => x.HolidayDate.Year == year.Value);
        return Task.FromResult<IReadOnlyList<TerritoryHolidayRecord>>(q.OrderBy(x => x.HolidayDate).ToList());
    }

    public Task SaveTerritoryHolidayAsync(TerritoryHolidayRecord holiday, CancellationToken ct = default)
    {
        _holidays[(holiday.TenantId, holiday.Id)] = holiday;
        return Task.CompletedTask;
    }

    public Task<DepartmentRecord?> GetDepartmentByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_departments.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<DepartmentRecord?> GetDepartmentByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_departments.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<DepartmentRecord>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DepartmentRecord>>(_departments.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveDepartmentAsync(DepartmentRecord department, CancellationToken ct = default)
    {
        _departments[(department.TenantId, department.Id)] = department;
        return Task.CompletedTask;
    }

    public Task<JobPositionRecord?> GetPositionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_positions.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<JobPositionRecord?> GetPositionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_positions.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<JobPositionRecord>> ListPositionsAsync(Guid tenantId, Guid? departmentId, CancellationToken ct = default)
    {
        var q = _positions.Values.Where(x => x.TenantId == tenantId);
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId.Value);
        return Task.FromResult<IReadOnlyList<JobPositionRecord>>(q.OrderBy(x => x.Code).ToList());
    }

    public Task SavePositionAsync(JobPositionRecord position, CancellationToken ct = default)
    {
        _positions[(position.TenantId, position.Id)] = position;
        return Task.CompletedTask;
    }

    public Task<EmployeeRecord?> GetEmployeeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_employees.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<EmployeeRecord?> GetEmployeeByCodeAsync(Guid tenantId, string employeeCode, CancellationToken ct = default)
        => Task.FromResult(_employees.Values.FirstOrDefault(x => x.TenantId == tenantId && x.EmployeeCode.Equals(employeeCode, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<EmployeeRecord>> ListEmployeesAsync(Guid tenantId, Guid? departmentId, Guid? territoryId, EmploymentStatus? status, CancellationToken ct = default)
    {
        var q = _employees.Values.Where(x => x.TenantId == tenantId);
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId.Value);
        if (territoryId.HasValue) q = q.Where(x => x.TerritoryId == territoryId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return Task.FromResult<IReadOnlyList<EmployeeRecord>>(q.OrderBy(x => x.EmployeeCode).ToList());
    }

    public Task<int> CountActiveEmployeesInDepartmentAsync(Guid tenantId, Guid departmentId, CancellationToken ct = default)
    {
        var count = _employees.Values.Count(x =>
            x.TenantId == tenantId
            && x.DepartmentId == departmentId
            && x.Status is EmploymentStatus.Active or EmploymentStatus.OnLeave);
        return Task.FromResult(count);
    }

    public Task SaveEmployeeAsync(EmployeeRecord employee, CancellationToken ct = default)
    {
        _employees[(employee.TenantId, employee.Id)] = employee;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EmployeeAssignmentRecord>> ListEmployeeAssignmentsAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<EmployeeAssignmentRecord>>(
            _assignments.Values.Where(x => x.TenantId == tenantId && x.EmployeeId == employeeId)
                .OrderByDescending(x => x.EffectiveDate)
                .ThenByDescending(x => x.RecordedAtUtc)
                .ToList());

    public Task SaveEmployeeAssignmentAsync(EmployeeAssignmentRecord assignment, CancellationToken ct = default)
    {
        _assignments[(assignment.TenantId, assignment.Id)] = assignment;
        return Task.CompletedTask;
    }

    public Task<HeadcountBudgetRecord?> GetHeadcountBudgetAsync(Guid tenantId, Guid departmentId, Guid territoryId, int fiscalYear, CancellationToken ct = default)
        => Task.FromResult(_headcountBudgets.Values.FirstOrDefault(x =>
            x.TenantId == tenantId && x.DepartmentId == departmentId && x.TerritoryId == territoryId && x.FiscalYear == fiscalYear));

    public Task<IReadOnlyList<HeadcountBudgetRecord>> ListHeadcountBudgetsAsync(Guid tenantId, int? fiscalYear, CancellationToken ct = default)
    {
        var q = _headcountBudgets.Values.Where(x => x.TenantId == tenantId);
        if (fiscalYear.HasValue) q = q.Where(x => x.FiscalYear == fiscalYear.Value);
        return Task.FromResult<IReadOnlyList<HeadcountBudgetRecord>>(q.OrderByDescending(x => x.FiscalYear).ToList());
    }

    public Task SaveHeadcountBudgetAsync(HeadcountBudgetRecord budget, CancellationToken ct = default)
    {
        _headcountBudgets[(budget.TenantId, budget.Id)] = budget;
        return Task.CompletedTask;
    }

    public Task<WorkShiftRecord?> GetWorkShiftByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_shifts.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<WorkShiftRecord?> GetWorkShiftByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_shifts.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<WorkShiftRecord>> ListWorkShiftsAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<WorkShiftRecord>>(_shifts.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveWorkShiftAsync(WorkShiftRecord shift, CancellationToken ct = default)
    {
        _shifts[(shift.TenantId, shift.Id)] = shift;
        return Task.CompletedTask;
    }

    public Task<ShiftRosterRecord?> GetShiftRosterByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_rosters.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<ShiftRosterRecord?> GetShiftRosterByEmployeeDateAsync(Guid tenantId, Guid employeeId, DateOnly date, CancellationToken ct = default)
        => Task.FromResult(_rosters.Values.FirstOrDefault(x => x.TenantId == tenantId && x.EmployeeId == employeeId && x.RosterDate == date));

    public Task<IReadOnlyList<ShiftRosterRecord>> ListShiftRostersAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
    {
        var q = _rosters.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (fromDate.HasValue) q = q.Where(x => x.RosterDate >= fromDate.Value);
        if (toDate.HasValue) q = q.Where(x => x.RosterDate <= toDate.Value);
        return Task.FromResult<IReadOnlyList<ShiftRosterRecord>>(q.OrderBy(x => x.RosterDate).ToList());
    }

    public Task SaveShiftRosterAsync(ShiftRosterRecord roster, CancellationToken ct = default)
    {
        _rosters[(roster.TenantId, roster.Id)] = roster;
        return Task.CompletedTask;
    }

    public Task<AttendanceRecord?> GetAttendanceByEmployeeDateAsync(Guid tenantId, Guid employeeId, DateOnly workDate, CancellationToken ct = default)
        => Task.FromResult(_attendance.Values.FirstOrDefault(x => x.TenantId == tenantId && x.EmployeeId == employeeId && x.WorkDate == workDate));

    public Task<IReadOnlyList<AttendanceRecord>> ListAttendanceAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
    {
        var q = _attendance.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (fromDate.HasValue) q = q.Where(x => x.WorkDate >= fromDate.Value);
        if (toDate.HasValue) q = q.Where(x => x.WorkDate <= toDate.Value);
        return Task.FromResult<IReadOnlyList<AttendanceRecord>>(q.OrderByDescending(x => x.WorkDate).ToList());
    }

    public Task SaveAttendanceAsync(AttendanceRecord attendance, CancellationToken ct = default)
    {
        _attendance[(attendance.TenantId, attendance.Id)] = attendance;
        return Task.CompletedTask;
    }

    public Task<OvertimeRequestRecord?> GetOvertimeRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_overtimeRequests.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<OvertimeRequestRecord>> ListOvertimeRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default)
    {
        var q = _overtimeRequests.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return Task.FromResult<IReadOnlyList<OvertimeRequestRecord>>(q.OrderByDescending(x => x.RequestedAtUtc).ToList());
    }

    public Task SaveOvertimeRequestAsync(OvertimeRequestRecord request, CancellationToken ct = default)
    {
        _overtimeRequests[(request.TenantId, request.Id)] = request;
        return Task.CompletedTask;
    }

    public Task<LeaveTypeRecord?> GetLeaveTypeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_leaveTypes.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<LeaveTypeRecord?> GetLeaveTypeByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_leaveTypes.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<LeaveTypeRecord>> ListLeaveTypesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<LeaveTypeRecord>>(_leaveTypes.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveLeaveTypeAsync(LeaveTypeRecord leaveType, CancellationToken ct = default)
    {
        _leaveTypes[(leaveType.TenantId, leaveType.Id)] = leaveType;
        return Task.CompletedTask;
    }

    public Task<LeaveBalanceRecord?> GetLeaveBalanceAsync(Guid tenantId, Guid employeeId, Guid leaveTypeId, int year, CancellationToken ct = default)
        => Task.FromResult(_leaveBalances.Values.FirstOrDefault(x =>
            x.TenantId == tenantId && x.EmployeeId == employeeId && x.LeaveTypeId == leaveTypeId && x.Year == year));

    public Task<IReadOnlyList<LeaveBalanceRecord>> ListLeaveBalancesAsync(Guid tenantId, Guid? employeeId, int? year, CancellationToken ct = default)
    {
        var q = _leaveBalances.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (year.HasValue) q = q.Where(x => x.Year == year.Value);
        return Task.FromResult<IReadOnlyList<LeaveBalanceRecord>>(q.OrderByDescending(x => x.Year).ToList());
    }

    public Task SaveLeaveBalanceAsync(LeaveBalanceRecord balance, CancellationToken ct = default)
    {
        _leaveBalances[(balance.TenantId, balance.Id)] = balance;
        return Task.CompletedTask;
    }

    public Task<LeaveRequestRecord?> GetLeaveRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_leaveRequests.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<LeaveRequestRecord>> ListLeaveRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default)
    {
        var q = _leaveRequests.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return Task.FromResult<IReadOnlyList<LeaveRequestRecord>>(q.OrderByDescending(x => x.RequestedAtUtc).ToList());
    }

    public Task<bool> HasOverlappingLeaveAsync(Guid tenantId, Guid employeeId, DateOnly startDate, DateOnly endDate, Guid? excludeRequestId = null, CancellationToken ct = default)
    {
        var overlap = _leaveRequests.Values.Any(x =>
            x.TenantId == tenantId
            && x.EmployeeId == employeeId
            && (!excludeRequestId.HasValue || x.Id != excludeRequestId.Value)
            && x.Status is HrApprovalStatus.Pending or HrApprovalStatus.Approved
            && x.StartDate <= endDate
            && x.EndDate >= startDate);
        return Task.FromResult(overlap);
    }

    public Task SaveLeaveRequestAsync(LeaveRequestRecord request, CancellationToken ct = default)
    {
        _leaveRequests[(request.TenantId, request.Id)] = request;
        return Task.CompletedTask;
    }

    // Pillar 6: Benefits Administration
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), BenefitPlanRecord> _benefitPlans = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), EmployeeBenefitEnrollmentRecord> _benefitEnrollments = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PayrollPolicyRecord> _payrollPolicies = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), Pph21TerBracketRecord> _terBrackets = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PayrollRunRecord> _payrollRuns = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PayrollItemRecord> _payrollItems = new();

    public Task<BenefitPlanRecord?> GetBenefitPlanByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_benefitPlans.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<BenefitPlanRecord?> GetBenefitPlanByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_benefitPlans.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<BenefitPlanRecord>> ListBenefitPlansAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BenefitPlanRecord>>(_benefitPlans.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveBenefitPlanAsync(BenefitPlanRecord plan, CancellationToken ct = default)
    {
        _benefitPlans[(plan.TenantId, plan.Id)] = plan;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EmployeeBenefitEnrollmentRecord>> ListBenefitEnrollmentsAsync(Guid tenantId, Guid? employeeId, bool activeOnly = false, CancellationToken ct = default)
    {
        var q = _benefitEnrollments.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return Task.FromResult<IReadOnlyList<EmployeeBenefitEnrollmentRecord>>(q.OrderByDescending(x => x.EffectiveFrom).ToList());
    }

    public Task SaveBenefitEnrollmentAsync(EmployeeBenefitEnrollmentRecord enrollment, CancellationToken ct = default)
    {
        _benefitEnrollments[(enrollment.TenantId, enrollment.Id)] = enrollment;
        return Task.CompletedTask;
    }

    public Task<PayrollPolicyRecord?> GetPayrollPolicyByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_payrollPolicies.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<PayrollPolicyRecord?> GetPayrollPolicyByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_payrollPolicies.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<PayrollPolicyRecord>> ListPayrollPoliciesAsync(Guid tenantId, Guid? territoryId, CancellationToken ct = default)
    {
        var q = _payrollPolicies.Values.Where(x => x.TenantId == tenantId);
        if (territoryId.HasValue) q = q.Where(x => x.TerritoryId == territoryId.Value);
        return Task.FromResult<IReadOnlyList<PayrollPolicyRecord>>(q.OrderBy(x => x.Code).ToList());
    }

    public Task SavePayrollPolicyAsync(PayrollPolicyRecord policy, CancellationToken ct = default)
    {
        _payrollPolicies[(policy.TenantId, policy.Id)] = policy;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Pph21TerBracketRecord>> ListPph21TerBracketsAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Pph21TerBracketRecord>>(
            _terBrackets.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.TerCategory).ThenBy(x => x.MinGrossMonthly).ToList());

    public Task SavePph21TerBracketAsync(Pph21TerBracketRecord bracket, CancellationToken ct = default)
    {
        _terBrackets[(bracket.TenantId, bracket.Id)] = bracket;
        return Task.CompletedTask;
    }

    public Task<PayrollRunRecord?> GetPayrollRunByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_payrollRuns.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<PayrollRunRecord?> GetPayrollRunByScopeAsync(Guid tenantId, Guid legalEntityId, Guid territoryId, string periodCode, CancellationToken ct = default)
        => Task.FromResult(_payrollRuns.Values.FirstOrDefault(x =>
            x.TenantId == tenantId
            && x.LegalEntityId == legalEntityId
            && x.TerritoryId == territoryId
            && x.PeriodCode.Equals(periodCode, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<PayrollRunRecord>> ListPayrollRunsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default)
    {
        var q = _payrollRuns.Values.Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(periodCode)) q = q.Where(x => x.PeriodCode.Equals(periodCode.Trim(), StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<PayrollRunRecord>>(q.OrderByDescending(x => x.CalculatedAtUtc).ToList());
    }

    public Task SavePayrollRunAsync(PayrollRunRecord run, CancellationToken ct = default)
    {
        _payrollRuns[(run.TenantId, run.Id)] = run;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PayrollItemRecord>> ListPayrollItemsAsync(Guid tenantId, Guid payrollRunId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PayrollItemRecord>>(
            _payrollItems.Values.Where(x => x.TenantId == tenantId && x.PayrollRunId == payrollRunId).OrderBy(x => x.EmployeeCode).ToList());

    public Task AddPayrollItemsAsync(IReadOnlyList<PayrollItemRecord> items, CancellationToken ct = default)
    {
        foreach (var item in items)
        {
            _payrollItems[(item.TenantId, item.Id)] = item;
        }
        return Task.CompletedTask;
    }

    // Pillar 8-11 InMemory Stores
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), JobRequisitionRecord> _jobReqs = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), CandidateRecord> _candidates = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), JobApplicationRecord> _applications = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), LifecycleTemplateRecord> _lifecycleTemplates = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), LifecycleCaseRecord> _lifecycleCases = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), LifecycleTaskRecord> _lifecycleTasks = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PerformanceCycleRecord> _perfCycles = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PerformanceReviewRecord> _perfReviews = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TrainingCourseRecord> _courses = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TrainingEnrollmentRecord> _courseEnrollments = new();

    public Task<JobRequisitionRecord?> GetJobRequisitionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_jobReqs.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<JobRequisitionRecord?> GetJobRequisitionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_jobReqs.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<JobRequisitionRecord>> ListJobRequisitionsAsync(Guid tenantId, Guid? departmentId, RequisitionStatus? status, CancellationToken ct = default)
    {
        var q = _jobReqs.Values.Where(x => x.TenantId == tenantId);
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return Task.FromResult<IReadOnlyList<JobRequisitionRecord>>(q.OrderByDescending(x => x.CreatedAtUtc).ToList());
    }

    public Task SaveJobRequisitionAsync(JobRequisitionRecord req, CancellationToken ct = default)
    {
        _jobReqs[(req.TenantId, req.Id)] = req;
        return Task.CompletedTask;
    }

    public Task<CandidateRecord?> GetCandidateByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_candidates.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<CandidateRecord>> ListCandidatesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<CandidateRecord>>(_candidates.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAtUtc).ToList());

    public Task SaveCandidateAsync(CandidateRecord candidate, CancellationToken ct = default)
    {
        _candidates[(candidate.TenantId, candidate.Id)] = candidate;
        return Task.CompletedTask;
    }

    public Task<JobApplicationRecord?> GetJobApplicationByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_applications.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<JobApplicationRecord>> ListJobApplicationsAsync(Guid tenantId, Guid? requisitionId, CancellationToken ct = default)
    {
        var q = _applications.Values.Where(x => x.TenantId == tenantId);
        if (requisitionId.HasValue) q = q.Where(x => x.RequisitionId == requisitionId.Value);
        return Task.FromResult<IReadOnlyList<JobApplicationRecord>>(q.OrderByDescending(x => x.UpdatedAtUtc).ToList());
    }

    public Task SaveJobApplicationAsync(JobApplicationRecord app, CancellationToken ct = default)
    {
        _applications[(app.TenantId, app.Id)] = app;
        return Task.CompletedTask;
    }

    public Task<LifecycleTemplateRecord?> GetLifecycleTemplateByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_lifecycleTemplates.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<LifecycleTemplateRecord>> ListLifecycleTemplatesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<LifecycleTemplateRecord>>(_lifecycleTemplates.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveLifecycleTemplateAsync(LifecycleTemplateRecord template, CancellationToken ct = default)
    {
        _lifecycleTemplates[(template.TenantId, template.Id)] = template;
        return Task.CompletedTask;
    }

    public Task<LifecycleCaseRecord?> GetLifecycleCaseByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_lifecycleCases.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<LifecycleCaseRecord>> ListLifecycleCasesAsync(Guid tenantId, Guid? employeeId, LifecycleCaseType? caseType, CancellationToken ct = default)
    {
        var q = _lifecycleCases.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (caseType.HasValue) q = q.Where(x => x.CaseType == caseType.Value);
        return Task.FromResult<IReadOnlyList<LifecycleCaseRecord>>(q.OrderByDescending(x => x.CreatedAtUtc).ToList());
    }

    public Task SaveLifecycleCaseAsync(LifecycleCaseRecord lifecycleCase, CancellationToken ct = default)
    {
        _lifecycleCases[(lifecycleCase.TenantId, lifecycleCase.Id)] = lifecycleCase;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LifecycleTaskRecord>> ListLifecycleTasksAsync(Guid tenantId, Guid caseId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<LifecycleTaskRecord>>(_lifecycleTasks.Values.Where(x => x.TenantId == tenantId && x.CaseId == caseId).ToList());

    public Task SaveLifecycleTaskAsync(LifecycleTaskRecord task, CancellationToken ct = default)
    {
        _lifecycleTasks[(task.TenantId, task.Id)] = task;
        return Task.CompletedTask;
    }

    public Task<PerformanceCycleRecord?> GetPerformanceCycleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_perfCycles.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<PerformanceCycleRecord?> GetPerformanceCycleByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_perfCycles.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<PerformanceCycleRecord>> ListPerformanceCyclesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PerformanceCycleRecord>>(_perfCycles.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.StartDate).ToList());

    public Task SavePerformanceCycleAsync(PerformanceCycleRecord cycle, CancellationToken ct = default)
    {
        _perfCycles[(cycle.TenantId, cycle.Id)] = cycle;
        return Task.CompletedTask;
    }

    public Task<PerformanceReviewRecord?> GetPerformanceReviewByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_perfReviews.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<PerformanceReviewRecord>> ListPerformanceReviewsAsync(Guid tenantId, Guid? cycleId, Guid? employeeId, CancellationToken ct = default)
    {
        var q = _perfReviews.Values.Where(x => x.TenantId == tenantId);
        if (cycleId.HasValue) q = q.Where(x => x.CycleId == cycleId.Value);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return Task.FromResult<IReadOnlyList<PerformanceReviewRecord>>(q.OrderByDescending(x => x.UpdatedAtUtc).ToList());
    }

    public Task SavePerformanceReviewAsync(PerformanceReviewRecord review, CancellationToken ct = default)
    {
        _perfReviews[(review.TenantId, review.Id)] = review;
        return Task.CompletedTask;
    }

    public Task<TrainingCourseRecord?> GetTrainingCourseByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_courses.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<TrainingCourseRecord?> GetTrainingCourseByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_courses.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<TrainingCourseRecord>> ListTrainingCoursesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<TrainingCourseRecord>>(_courses.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveTrainingCourseAsync(TrainingCourseRecord course, CancellationToken ct = default)
    {
        _courses[(course.TenantId, course.Id)] = course;
        return Task.CompletedTask;
    }

    public Task<TrainingEnrollmentRecord?> GetTrainingEnrollmentByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_courseEnrollments.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<TrainingEnrollmentRecord>> ListTrainingEnrollmentsAsync(Guid tenantId, Guid? courseId, Guid? employeeId, CancellationToken ct = default)
    {
        var q = _courseEnrollments.Values.Where(x => x.TenantId == tenantId);
        if (courseId.HasValue) q = q.Where(x => x.CourseId == courseId.Value);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return Task.FromResult<IReadOnlyList<TrainingEnrollmentRecord>>(q.OrderByDescending(x => x.EnrolledAtUtc).ToList());
    }

    public Task SaveTrainingEnrollmentAsync(TrainingEnrollmentRecord enrollment, CancellationToken ct = default)
    {
        _courseEnrollments[(enrollment.TenantId, enrollment.Id)] = enrollment;
        return Task.CompletedTask;
    }

    // Pillar 12-15 InMemory Stores
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), EmployeeSkillRecord> _skills = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TalentProfileRecord> _talentProfiles = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), KeyPositionPlanRecord> _keyPositions = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), SuccessionCandidateRecord> _successors = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WellnessProgramRecord> _wellnessPrograms = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WellnessCheckupRecord> _wellnessCheckups = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WellnessPulseResponseRecord> _wellnessPulses = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), HrAnalyticsSnapshotRecord> _analyticsSnapshots = new();

    public Task<IReadOnlyList<EmployeeSkillRecord>> ListEmployeeSkillsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
    {
        var q = _skills.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return Task.FromResult<IReadOnlyList<EmployeeSkillRecord>>(q.OrderBy(x => x.SkillName).ToList());
    }

    public Task SaveEmployeeSkillAsync(EmployeeSkillRecord skill, CancellationToken ct = default)
    {
        _skills[(skill.TenantId, skill.Id)] = skill;
        return Task.CompletedTask;
    }

    public Task<TalentProfileRecord?> GetTalentProfileByEmployeeAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
        => Task.FromResult(_talentProfiles.Values.FirstOrDefault(x => x.TenantId == tenantId && x.EmployeeId == employeeId));

    public Task<IReadOnlyList<TalentProfileRecord>> ListTalentProfilesAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<TalentProfileRecord>>(_talentProfiles.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.UpdatedAtUtc).ToList());

    public Task SaveTalentProfileAsync(TalentProfileRecord profile, CancellationToken ct = default)
    {
        _talentProfiles[(profile.TenantId, profile.Id)] = profile;
        return Task.CompletedTask;
    }

    public Task<KeyPositionPlanRecord?> GetKeyPositionPlanByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_keyPositions.TryGetValue((tenantId, id), out var v) ? v : null);

    public Task<IReadOnlyList<KeyPositionPlanRecord>> ListKeyPositionPlansAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<KeyPositionPlanRecord>>(_keyPositions.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.Criticality).ToList());

    public Task SaveKeyPositionPlanAsync(KeyPositionPlanRecord plan, CancellationToken ct = default)
    {
        _keyPositions[(plan.TenantId, plan.Id)] = plan;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SuccessionCandidateRecord>> ListSuccessionCandidatesAsync(Guid tenantId, Guid? keyPositionPlanId, CancellationToken ct = default)
    {
        var q = _successors.Values.Where(x => x.TenantId == tenantId);
        if (keyPositionPlanId.HasValue) q = q.Where(x => x.KeyPositionPlanId == keyPositionPlanId.Value);
        return Task.FromResult<IReadOnlyList<SuccessionCandidateRecord>>(q.OrderBy(x => x.Readiness).ToList());
    }

    public Task SaveSuccessionCandidateAsync(SuccessionCandidateRecord candidate, CancellationToken ct = default)
    {
        _successors[(candidate.TenantId, candidate.Id)] = candidate;
        return Task.CompletedTask;
    }

    public Task<WellnessProgramRecord?> GetWellnessProgramByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
        => Task.FromResult(_wellnessPrograms.Values.FirstOrDefault(x => x.TenantId == tenantId && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<WellnessProgramRecord>> ListWellnessProgramsAsync(Guid tenantId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<WellnessProgramRecord>>(_wellnessPrograms.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SaveWellnessProgramAsync(WellnessProgramRecord program, CancellationToken ct = default)
    {
        _wellnessPrograms[(program.TenantId, program.Id)] = program;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<WellnessCheckupRecord>> ListWellnessCheckupsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
    {
        var q = _wellnessCheckups.Values.Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return Task.FromResult<IReadOnlyList<WellnessCheckupRecord>>(q.OrderByDescending(x => x.CheckupDate).ToList());
    }

    public Task SaveWellnessCheckupAsync(WellnessCheckupRecord checkup, CancellationToken ct = default)
    {
        _wellnessCheckups[(checkup.TenantId, checkup.Id)] = checkup;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<WellnessPulseResponseRecord>> ListWellnessPulseResponsesAsync(Guid tenantId, string? surveyPeriod, CancellationToken ct = default)
    {
        var q = _wellnessPulses.Values.Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(surveyPeriod)) q = q.Where(x => x.SurveyPeriod.Equals(surveyPeriod.Trim(), StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<WellnessPulseResponseRecord>>(q.OrderByDescending(x => x.SubmittedAtUtc).ToList());
    }

    public Task SaveWellnessPulseResponseAsync(WellnessPulseResponseRecord response, CancellationToken ct = default)
    {
        _wellnessPulses[(response.TenantId, response.Id)] = response;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<HrAnalyticsSnapshotRecord>> ListHrAnalyticsSnapshotsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default)
    {
        var q = _analyticsSnapshots.Values.Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(periodCode)) q = q.Where(x => x.PeriodCode.Equals(periodCode.Trim(), StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<HrAnalyticsSnapshotRecord>>(q.OrderByDescending(x => x.GeneratedAtUtc).ToList());
    }

    public Task SaveHrAnalyticsSnapshotAsync(HrAnalyticsSnapshotRecord snapshot, CancellationToken ct = default)
    {
        _analyticsSnapshots[(snapshot.TenantId, snapshot.Id)] = snapshot;
        return Task.CompletedTask;
    }

    public Task AddOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        _outbox.Enqueue(message);
        return Task.CompletedTask;
    }
}
