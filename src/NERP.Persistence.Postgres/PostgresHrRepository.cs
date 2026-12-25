using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Hr.Application;
using NERP.Modules.Hr.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for hr.* tables (Wave HR-1 Pillars 1-5):
/// territories, territory_holidays, departments, job_positions, work_shifts, employees,
/// employee_assignments, headcount_budgets, shift_rosters, attendance_records,
/// overtime_requests, leave_types, leave_balances, leave_requests, and platform.outbox_messages.
/// </summary>
public sealed class PostgresHrRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IHrRepository
{
    public async Task<HrTerritoryRecord?> GetTerritoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTerritories.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<HrTerritoryRecord?> GetTerritoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTerritories.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<HrTerritoryRecord>> ListTerritoriesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTerritories.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task SaveTerritoryAsync(HrTerritoryRecord territory, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrTerritories.AsNoTracking()
            .AnyAsync(x => x.TenantId == territory.TenantId && x.Id == territory.Id, ct);
        if (!exists) db.HrTerritories.Add(territory);
        else db.HrTerritories.Update(territory);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TerritoryHolidayRecord>> ListTerritoryHolidaysAsync(Guid tenantId, Guid? territoryId, int? year, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrTerritoryHolidays.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (territoryId.HasValue) q = q.Where(x => x.TerritoryId == territoryId.Value);
        if (year.HasValue) q = q.Where(x => x.HolidayDate.Year == year.Value);
        return await q.OrderBy(x => x.HolidayDate).ToListAsync(ct);
    }

    public async Task SaveTerritoryHolidayAsync(TerritoryHolidayRecord holiday, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrTerritoryHolidays.AsNoTracking()
            .AnyAsync(x => x.TenantId == holiday.TenantId && x.Id == holiday.Id, ct);
        if (!exists) db.HrTerritoryHolidays.Add(holiday);
        else db.HrTerritoryHolidays.Update(holiday);
        await db.SaveChangesAsync(ct);
    }

    public async Task<DepartmentRecord?> GetDepartmentByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrDepartments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<DepartmentRecord?> GetDepartmentByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrDepartments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<DepartmentRecord>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrDepartments.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task SaveDepartmentAsync(DepartmentRecord department, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrDepartments.AsNoTracking()
            .AnyAsync(x => x.TenantId == department.TenantId && x.Id == department.Id, ct);
        if (!exists) db.HrDepartments.Add(department);
        else db.HrDepartments.Update(department);
        await db.SaveChangesAsync(ct);
    }

    public async Task<JobPositionRecord?> GetPositionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrJobPositions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<JobPositionRecord?> GetPositionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrJobPositions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<JobPositionRecord>> ListPositionsAsync(Guid tenantId, Guid? departmentId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrJobPositions.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId.Value);
        return await q.OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SavePositionAsync(JobPositionRecord position, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrJobPositions.AsNoTracking()
            .AnyAsync(x => x.TenantId == position.TenantId && x.Id == position.Id, ct);
        if (!exists) db.HrJobPositions.Add(position);
        else db.HrJobPositions.Update(position);
        await db.SaveChangesAsync(ct);
    }

    public async Task<EmployeeRecord?> GetEmployeeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrEmployees.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<EmployeeRecord?> GetEmployeeByCodeAsync(Guid tenantId, string employeeCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(employeeCode)) return null;
        var norm = employeeCode.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrEmployees.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.EmployeeCode.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<EmployeeRecord>> ListEmployeesAsync(Guid tenantId, Guid? departmentId, Guid? territoryId, EmploymentStatus? status, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrEmployees.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId.Value);
        if (territoryId.HasValue) q = q.Where(x => x.TerritoryId == territoryId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return await q.OrderBy(x => x.EmployeeCode).ToListAsync(ct);
    }

    public async Task<int> CountActiveEmployeesInDepartmentAsync(Guid tenantId, Guid departmentId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return 0;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrEmployees.AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId
                             && x.DepartmentId == departmentId
                             && (x.Status == EmploymentStatus.Active || x.Status == EmploymentStatus.OnLeave), ct);
    }

    public async Task SaveEmployeeAsync(EmployeeRecord employee, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.HrEmployees.AsNoTracking()
            .Select(x => new { x.TenantId, x.Id, x.Version })
            .FirstOrDefaultAsync(x => x.TenantId == employee.TenantId && x.Id == employee.Id, ct);
        if (existing is null)
        {
            db.HrEmployees.Add(employee);
        }
        else
        {
            db.HrEmployees.Update(employee);
            db.Entry(employee).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<EmployeeAssignmentRecord>> ListEmployeeAssignmentsAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrEmployeeAssignments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.EmployeeId == employeeId)
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.RecordedAtUtc)
            .ToListAsync(ct);
    }

    public async Task SaveEmployeeAssignmentAsync(EmployeeAssignmentRecord assignment, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.HrEmployeeAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
    }

    public async Task<HeadcountBudgetRecord?> GetHeadcountBudgetAsync(Guid tenantId, Guid departmentId, Guid territoryId, int fiscalYear, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrHeadcountBudgets.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId
                                      && x.DepartmentId == departmentId
                                      && x.TerritoryId == territoryId
                                      && x.FiscalYear == fiscalYear, ct);
    }

    public async Task<IReadOnlyList<HeadcountBudgetRecord>> ListHeadcountBudgetsAsync(Guid tenantId, int? fiscalYear, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrHeadcountBudgets.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (fiscalYear.HasValue) q = q.Where(x => x.FiscalYear == fiscalYear.Value);
        return await q.OrderByDescending(x => x.FiscalYear).ToListAsync(ct);
    }

    public async Task SaveHeadcountBudgetAsync(HeadcountBudgetRecord budget, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrHeadcountBudgets.AsNoTracking()
            .AnyAsync(x => x.TenantId == budget.TenantId && x.Id == budget.Id, ct);
        if (!exists) db.HrHeadcountBudgets.Add(budget);
        else db.HrHeadcountBudgets.Update(budget);
        await db.SaveChangesAsync(ct);
    }

    public async Task<WorkShiftRecord?> GetWorkShiftByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrWorkShifts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<WorkShiftRecord?> GetWorkShiftByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrWorkShifts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<WorkShiftRecord>> ListWorkShiftsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrWorkShifts.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task SaveWorkShiftAsync(WorkShiftRecord shift, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrWorkShifts.AsNoTracking()
            .AnyAsync(x => x.TenantId == shift.TenantId && x.Id == shift.Id, ct);
        if (!exists) db.HrWorkShifts.Add(shift);
        else db.HrWorkShifts.Update(shift);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ShiftRosterRecord?> GetShiftRosterByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrShiftRosters.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<ShiftRosterRecord?> GetShiftRosterByEmployeeDateAsync(Guid tenantId, Guid employeeId, DateOnly date, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrShiftRosters.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.EmployeeId == employeeId && x.RosterDate == date, ct);
    }

    public async Task<IReadOnlyList<ShiftRosterRecord>> ListShiftRostersAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrShiftRosters.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (fromDate.HasValue) q = q.Where(x => x.RosterDate >= fromDate.Value);
        if (toDate.HasValue) q = q.Where(x => x.RosterDate <= toDate.Value);
        return await q.OrderBy(x => x.RosterDate).ToListAsync(ct);
    }

    public async Task SaveShiftRosterAsync(ShiftRosterRecord roster, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrShiftRosters.AsNoTracking()
            .AnyAsync(x => x.TenantId == roster.TenantId && x.Id == roster.Id, ct);
        if (!exists) db.HrShiftRosters.Add(roster);
        else db.HrShiftRosters.Update(roster);
        await db.SaveChangesAsync(ct);
    }

    public async Task<AttendanceRecord?> GetAttendanceByEmployeeDateAsync(Guid tenantId, Guid employeeId, DateOnly workDate, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrAttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.EmployeeId == employeeId && x.WorkDate == workDate, ct);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> ListAttendanceAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrAttendanceRecords.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (fromDate.HasValue) q = q.Where(x => x.WorkDate >= fromDate.Value);
        if (toDate.HasValue) q = q.Where(x => x.WorkDate <= toDate.Value);
        return await q.OrderByDescending(x => x.WorkDate).ToListAsync(ct);
    }

    public async Task SaveAttendanceAsync(AttendanceRecord attendance, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrAttendanceRecords.AsNoTracking()
            .AnyAsync(x => x.TenantId == attendance.TenantId && x.Id == attendance.Id, ct);
        if (!exists) db.HrAttendanceRecords.Add(attendance);
        else db.HrAttendanceRecords.Update(attendance);
        await db.SaveChangesAsync(ct);
    }

    public async Task<OvertimeRequestRecord?> GetOvertimeRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrOvertimeRequests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<OvertimeRequestRecord>> ListOvertimeRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrOvertimeRequests.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return await q.OrderByDescending(x => x.RequestedAtUtc).ToListAsync(ct);
    }

    public async Task SaveOvertimeRequestAsync(OvertimeRequestRecord request, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrOvertimeRequests.AsNoTracking()
            .AnyAsync(x => x.TenantId == request.TenantId && x.Id == request.Id, ct);
        if (!exists) db.HrOvertimeRequests.Add(request);
        else db.HrOvertimeRequests.Update(request);
        await db.SaveChangesAsync(ct);
    }

    public async Task<LeaveTypeRecord?> GetLeaveTypeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLeaveTypes.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<LeaveTypeRecord?> GetLeaveTypeByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLeaveTypes.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<LeaveTypeRecord>> ListLeaveTypesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLeaveTypes.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task SaveLeaveTypeAsync(LeaveTypeRecord leaveType, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrLeaveTypes.AsNoTracking()
            .AnyAsync(x => x.TenantId == leaveType.TenantId && x.Id == leaveType.Id, ct);
        if (!exists) db.HrLeaveTypes.Add(leaveType);
        else db.HrLeaveTypes.Update(leaveType);
        await db.SaveChangesAsync(ct);
    }

    public async Task<LeaveBalanceRecord?> GetLeaveBalanceAsync(Guid tenantId, Guid employeeId, Guid leaveTypeId, int year, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLeaveBalances.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId
                                      && x.EmployeeId == employeeId
                                      && x.LeaveTypeId == leaveTypeId
                                      && x.Year == year, ct);
    }

    public async Task<IReadOnlyList<LeaveBalanceRecord>> ListLeaveBalancesAsync(Guid tenantId, Guid? employeeId, int? year, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrLeaveBalances.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (year.HasValue) q = q.Where(x => x.Year == year.Value);
        return await q.OrderByDescending(x => x.Year).ToListAsync(ct);
    }

    public async Task SaveLeaveBalanceAsync(LeaveBalanceRecord balance, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrLeaveBalances.AsNoTracking()
            .AnyAsync(x => x.TenantId == balance.TenantId && x.Id == balance.Id, ct);
        if (!exists) db.HrLeaveBalances.Add(balance);
        else db.HrLeaveBalances.Update(balance);
        await db.SaveChangesAsync(ct);
    }

    public async Task<LeaveRequestRecord?> GetLeaveRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLeaveRequests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<LeaveRequestRecord>> ListLeaveRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrLeaveRequests.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return await q.OrderByDescending(x => x.RequestedAtUtc).ToListAsync(ct);
    }

    public async Task<bool> HasOverlappingLeaveAsync(Guid tenantId, Guid employeeId, DateOnly startDate, DateOnly endDate, Guid? excludeRequestId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return false;
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrLeaveRequests.AsNoTracking()
            .Where(x => x.TenantId == tenantId
                        && x.EmployeeId == employeeId
                        && (x.Status == HrApprovalStatus.Pending || x.Status == HrApprovalStatus.Approved)
                        && x.StartDate <= endDate
                        && x.EndDate >= startDate);
        if (excludeRequestId.HasValue) q = q.Where(x => x.Id != excludeRequestId.Value);
        return await q.AnyAsync(ct);
    }

    public async Task SaveLeaveRequestAsync(LeaveRequestRecord request, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrLeaveRequests.AsNoTracking()
            .AnyAsync(x => x.TenantId == request.TenantId && x.Id == request.Id, ct);
        if (!exists) db.HrLeaveRequests.Add(request);
        else db.HrLeaveRequests.Update(request);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 6: Benefits Administration
    public async Task<BenefitPlanRecord?> GetBenefitPlanByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrBenefitPlans.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<BenefitPlanRecord?> GetBenefitPlanByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrBenefitPlans.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<BenefitPlanRecord>> ListBenefitPlansAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrBenefitPlans.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveBenefitPlanAsync(BenefitPlanRecord plan, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrBenefitPlans.AsNoTracking().AnyAsync(x => x.TenantId == plan.TenantId && x.Id == plan.Id, ct);
        if (!exists) db.HrBenefitPlans.Add(plan);
        else db.HrBenefitPlans.Update(plan);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<EmployeeBenefitEnrollmentRecord>> ListBenefitEnrollmentsAsync(Guid tenantId, Guid? employeeId, bool activeOnly = false, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrBenefitEnrollments.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (activeOnly) q = q.Where(x => x.IsActive);
        return await q.OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct);
    }

    public async Task SaveBenefitEnrollmentAsync(EmployeeBenefitEnrollmentRecord enrollment, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrBenefitEnrollments.AsNoTracking().AnyAsync(x => x.TenantId == enrollment.TenantId && x.Id == enrollment.Id, ct);
        if (!exists) db.HrBenefitEnrollments.Add(enrollment);
        else db.HrBenefitEnrollments.Update(enrollment);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 7: Multi-Territory Payroll
    public async Task<PayrollPolicyRecord?> GetPayrollPolicyByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPayrollPolicies.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<PayrollPolicyRecord?> GetPayrollPolicyByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPayrollPolicies.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<PayrollPolicyRecord>> ListPayrollPoliciesAsync(Guid tenantId, Guid? territoryId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrPayrollPolicies.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (territoryId.HasValue) q = q.Where(x => x.TerritoryId == territoryId.Value);
        return await q.OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SavePayrollPolicyAsync(PayrollPolicyRecord policy, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrPayrollPolicies.AsNoTracking().AnyAsync(x => x.TenantId == policy.TenantId && x.Id == policy.Id, ct);
        if (!exists) db.HrPayrollPolicies.Add(policy);
        else db.HrPayrollPolicies.Update(policy);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Pph21TerBracketRecord>> ListPph21TerBracketsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPph21TerBrackets.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.TerCategory)
            .ThenBy(x => x.MinGrossMonthly)
            .ToListAsync(ct);
    }

    public async Task SavePph21TerBracketAsync(Pph21TerBracketRecord bracket, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.HrPph21TerBrackets.Add(bracket);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PayrollRunRecord?> GetPayrollRunByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPayrollRuns.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<PayrollRunRecord?> GetPayrollRunByScopeAsync(Guid tenantId, Guid legalEntityId, Guid territoryId, string periodCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(periodCode)) return null;
        var norm = periodCode.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPayrollRuns.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId
                                      && x.LegalEntityId == legalEntityId
                                      && x.TerritoryId == territoryId
                                      && x.PeriodCode.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<PayrollRunRecord>> ListPayrollRunsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrPayrollRuns.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(periodCode))
        {
            var norm = periodCode.Trim().ToUpperInvariant();
            q = q.Where(x => x.PeriodCode.ToUpper() == norm);
        }
        return await q.OrderByDescending(x => x.CalculatedAtUtc).ToListAsync(ct);
    }

    public async Task SavePayrollRunAsync(PayrollRunRecord run, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrPayrollRuns.AsNoTracking().AnyAsync(x => x.TenantId == run.TenantId && x.Id == run.Id, ct);
        if (!exists) db.HrPayrollRuns.Add(run);
        else db.HrPayrollRuns.Update(run);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PayrollItemRecord>> ListPayrollItemsAsync(Guid tenantId, Guid payrollRunId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPayrollItems.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PayrollRunId == payrollRunId)
            .OrderBy(x => x.EmployeeCode)
            .ToListAsync(ct);
    }

    public async Task AddPayrollItemsAsync(IReadOnlyList<PayrollItemRecord> items, CancellationToken ct = default)
    {
        if (items.Count == 0) return;
        await using var db = await factory.CreateDbContextAsync(ct);
        db.HrPayrollItems.AddRange(items);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 8: Recruitment (ATS)
    public async Task<JobRequisitionRecord?> GetJobRequisitionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrJobRequisitions.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<JobRequisitionRecord?> GetJobRequisitionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrJobRequisitions.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<JobRequisitionRecord>> ListJobRequisitionsAsync(Guid tenantId, Guid? departmentId, RequisitionStatus? status, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrJobRequisitions.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId.Value);
        if (status.HasValue) q = q.Where(x => x.Status == status.Value);
        return await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task SaveJobRequisitionAsync(JobRequisitionRecord req, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrJobRequisitions.AsNoTracking().AnyAsync(x => x.TenantId == req.TenantId && x.Id == req.Id, ct);
        if (!exists) db.HrJobRequisitions.Add(req);
        else db.HrJobRequisitions.Update(req);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CandidateRecord?> GetCandidateByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrCandidates.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<CandidateRecord>> ListCandidatesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrCandidates.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task SaveCandidateAsync(CandidateRecord candidate, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrCandidates.AsNoTracking().AnyAsync(x => x.TenantId == candidate.TenantId && x.Id == candidate.Id, ct);
        if (!exists) db.HrCandidates.Add(candidate);
        else db.HrCandidates.Update(candidate);
        await db.SaveChangesAsync(ct);
    }

    public async Task<JobApplicationRecord?> GetJobApplicationByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrJobApplications.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<JobApplicationRecord>> ListJobApplicationsAsync(Guid tenantId, Guid? requisitionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrJobApplications.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (requisitionId.HasValue) q = q.Where(x => x.RequisitionId == requisitionId.Value);
        return await q.OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
    }

    public async Task SaveJobApplicationAsync(JobApplicationRecord app, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrJobApplications.AsNoTracking().AnyAsync(x => x.TenantId == app.TenantId && x.Id == app.Id, ct);
        if (!exists) db.HrJobApplications.Add(app);
        else db.HrJobApplications.Update(app);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 9: Onboarding & Offboarding
    public async Task<LifecycleTemplateRecord?> GetLifecycleTemplateByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLifecycleTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<LifecycleTemplateRecord>> ListLifecycleTemplatesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLifecycleTemplates.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveLifecycleTemplateAsync(LifecycleTemplateRecord template, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrLifecycleTemplates.AsNoTracking().AnyAsync(x => x.TenantId == template.TenantId && x.Id == template.Id, ct);
        if (!exists) db.HrLifecycleTemplates.Add(template);
        else db.HrLifecycleTemplates.Update(template);
        await db.SaveChangesAsync(ct);
    }

    public async Task<LifecycleCaseRecord?> GetLifecycleCaseByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLifecycleCases.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<LifecycleCaseRecord>> ListLifecycleCasesAsync(Guid tenantId, Guid? employeeId, LifecycleCaseType? caseType, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrLifecycleCases.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        if (caseType.HasValue) q = q.Where(x => x.CaseType == caseType.Value);
        return await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task SaveLifecycleCaseAsync(LifecycleCaseRecord lifecycleCase, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrLifecycleCases.AsNoTracking().AnyAsync(x => x.TenantId == lifecycleCase.TenantId && x.Id == lifecycleCase.Id, ct);
        if (!exists) db.HrLifecycleCases.Add(lifecycleCase);
        else db.HrLifecycleCases.Update(lifecycleCase);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<LifecycleTaskRecord>> ListLifecycleTasksAsync(Guid tenantId, Guid caseId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrLifecycleTasks.AsNoTracking().Where(x => x.TenantId == tenantId && x.CaseId == caseId).ToListAsync(ct);
    }

    public async Task SaveLifecycleTaskAsync(LifecycleTaskRecord task, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrLifecycleTasks.AsNoTracking().AnyAsync(x => x.TenantId == task.TenantId && x.Id == task.Id, ct);
        if (!exists) db.HrLifecycleTasks.Add(task);
        else db.HrLifecycleTasks.Update(task);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 10: Performance Management
    public async Task<PerformanceCycleRecord?> GetPerformanceCycleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPerformanceCycles.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<PerformanceCycleRecord?> GetPerformanceCycleByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPerformanceCycles.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<PerformanceCycleRecord>> ListPerformanceCyclesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPerformanceCycles.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.StartDate).ToListAsync(ct);
    }

    public async Task SavePerformanceCycleAsync(PerformanceCycleRecord cycle, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrPerformanceCycles.AsNoTracking().AnyAsync(x => x.TenantId == cycle.TenantId && x.Id == cycle.Id, ct);
        if (!exists) db.HrPerformanceCycles.Add(cycle);
        else db.HrPerformanceCycles.Update(cycle);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PerformanceReviewRecord?> GetPerformanceReviewByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrPerformanceReviews.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PerformanceReviewRecord>> ListPerformanceReviewsAsync(Guid tenantId, Guid? cycleId, Guid? employeeId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrPerformanceReviews.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (cycleId.HasValue) q = q.Where(x => x.CycleId == cycleId.Value);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return await q.OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
    }

    public async Task SavePerformanceReviewAsync(PerformanceReviewRecord review, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrPerformanceReviews.AsNoTracking().AnyAsync(x => x.TenantId == review.TenantId && x.Id == review.Id, ct);
        if (!exists) db.HrPerformanceReviews.Add(review);
        else db.HrPerformanceReviews.Update(review);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 11: Learning & Development (LMS)
    public async Task<TrainingCourseRecord?> GetTrainingCourseByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTrainingCourses.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<TrainingCourseRecord?> GetTrainingCourseByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTrainingCourses.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<TrainingCourseRecord>> ListTrainingCoursesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTrainingCourses.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveTrainingCourseAsync(TrainingCourseRecord course, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrTrainingCourses.AsNoTracking().AnyAsync(x => x.TenantId == course.TenantId && x.Id == course.Id, ct);
        if (!exists) db.HrTrainingCourses.Add(course);
        else db.HrTrainingCourses.Update(course);
        await db.SaveChangesAsync(ct);
    }

    public async Task<TrainingEnrollmentRecord?> GetTrainingEnrollmentByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTrainingEnrollments.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<TrainingEnrollmentRecord>> ListTrainingEnrollmentsAsync(Guid tenantId, Guid? courseId, Guid? employeeId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrTrainingEnrollments.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (courseId.HasValue) q = q.Where(x => x.CourseId == courseId.Value);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return await q.OrderByDescending(x => x.EnrolledAtUtc).ToListAsync(ct);
    }

    public async Task SaveTrainingEnrollmentAsync(TrainingEnrollmentRecord enrollment, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrTrainingEnrollments.AsNoTracking().AnyAsync(x => x.TenantId == enrollment.TenantId && x.Id == enrollment.Id, ct);
        if (!exists) db.HrTrainingEnrollments.Add(enrollment);
        else db.HrTrainingEnrollments.Update(enrollment);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 12: Talent Management
    public async Task<IReadOnlyList<EmployeeSkillRecord>> ListEmployeeSkillsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrEmployeeSkills.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return await q.OrderBy(x => x.SkillName).ToListAsync(ct);
    }

    public async Task SaveEmployeeSkillAsync(EmployeeSkillRecord skill, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrEmployeeSkills.AsNoTracking().AnyAsync(x => x.TenantId == skill.TenantId && x.Id == skill.Id, ct);
        if (!exists) db.HrEmployeeSkills.Add(skill);
        else db.HrEmployeeSkills.Update(skill);
        await db.SaveChangesAsync(ct);
    }

    public async Task<TalentProfileRecord?> GetTalentProfileByEmployeeAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTalentProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.EmployeeId == employeeId, ct);
    }

    public async Task<IReadOnlyList<TalentProfileRecord>> ListTalentProfilesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrTalentProfiles.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
    }

    public async Task SaveTalentProfileAsync(TalentProfileRecord profile, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrTalentProfiles.AsNoTracking().AnyAsync(x => x.TenantId == profile.TenantId && x.Id == profile.Id, ct);
        if (!exists) db.HrTalentProfiles.Add(profile);
        else db.HrTalentProfiles.Update(profile);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 13: Succession Planning
    public async Task<KeyPositionPlanRecord?> GetKeyPositionPlanByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrKeyPositionPlans.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<KeyPositionPlanRecord>> ListKeyPositionPlansAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrKeyPositionPlans.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.Criticality).ToListAsync(ct);
    }

    public async Task SaveKeyPositionPlanAsync(KeyPositionPlanRecord plan, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrKeyPositionPlans.AsNoTracking().AnyAsync(x => x.TenantId == plan.TenantId && x.Id == plan.Id, ct);
        if (!exists) db.HrKeyPositionPlans.Add(plan);
        else db.HrKeyPositionPlans.Update(plan);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SuccessionCandidateRecord>> ListSuccessionCandidatesAsync(Guid tenantId, Guid? keyPositionPlanId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrSuccessionCandidates.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (keyPositionPlanId.HasValue) q = q.Where(x => x.KeyPositionPlanId == keyPositionPlanId.Value);
        return await q.OrderBy(x => x.Readiness).ToListAsync(ct);
    }

    public async Task SaveSuccessionCandidateAsync(SuccessionCandidateRecord candidate, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrSuccessionCandidates.AsNoTracking().AnyAsync(x => x.TenantId == candidate.TenantId && x.Id == candidate.Id, ct);
        if (!exists) db.HrSuccessionCandidates.Add(candidate);
        else db.HrSuccessionCandidates.Update(candidate);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 14: Employee Wellness
    public async Task<WellnessProgramRecord?> GetWellnessProgramByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrWellnessPrograms.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<IReadOnlyList<WellnessProgramRecord>> ListWellnessProgramsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.HrWellnessPrograms.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveWellnessProgramAsync(WellnessProgramRecord program, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.HrWellnessPrograms.AsNoTracking().AnyAsync(x => x.TenantId == program.TenantId && x.Id == program.Id, ct);
        if (!exists) db.HrWellnessPrograms.Add(program);
        else db.HrWellnessPrograms.Update(program);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<WellnessCheckupRecord>> ListWellnessCheckupsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrWellnessCheckups.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (employeeId.HasValue) q = q.Where(x => x.EmployeeId == employeeId.Value);
        return await q.OrderByDescending(x => x.CheckupDate).ToListAsync(ct);
    }

    public async Task SaveWellnessCheckupAsync(WellnessCheckupRecord checkup, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.HrWellnessCheckups.Add(checkup);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<WellnessPulseResponseRecord>> ListWellnessPulseResponsesAsync(Guid tenantId, string? surveyPeriod, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrWellnessPulseResponses.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(surveyPeriod))
        {
            var norm = surveyPeriod.Trim().ToUpperInvariant();
            q = q.Where(x => x.SurveyPeriod.ToUpper() == norm);
        }
        return await q.OrderByDescending(x => x.SubmittedAtUtc).ToListAsync(ct);
    }

    public async Task SaveWellnessPulseResponseAsync(WellnessPulseResponseRecord response, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.HrWellnessPulseResponses.Add(response);
        await db.SaveChangesAsync(ct);
    }

    // Pillar 15: HR Analytics & Compliance
    public async Task<IReadOnlyList<HrAnalyticsSnapshotRecord>> ListHrAnalyticsSnapshotsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.HrAnalyticsSnapshots.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(periodCode))
        {
            var norm = periodCode.Trim().ToUpperInvariant();
            q = q.Where(x => x.PeriodCode.ToUpper() == norm);
        }
        return await q.OrderByDescending(x => x.GeneratedAtUtc).ToListAsync(ct);
    }

    public async Task SaveHrAnalyticsSnapshotAsync(HrAnalyticsSnapshotRecord snapshot, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.HrAnalyticsSnapshots.Add(snapshot);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.OutboxMessages.Add(new OutboxRecordEntity(
            message.Id,
            message.TenantId,
            message.EventType,
            message.PayloadJson,
            message.CorrelationId,
            message.OccurredAtUtc,
            message.AttemptCount,
            null,
            null));
        await db.SaveChangesAsync(ct);
    }
}
