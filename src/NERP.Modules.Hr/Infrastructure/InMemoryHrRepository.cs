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

    public Task AddOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        _outbox.Enqueue(message);
        return Task.CompletedTask;
    }
}
