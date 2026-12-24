using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Application;

public sealed record CreateTerritoryCommand(
    string Code,
    string Name,
    string CountryCode,
    string RegionName,
    string CurrencyCode,
    string TimeZoneId,
    decimal MinimumWageMonthly,
    decimal StandardWeeklyHours = 40m,
    decimal OvertimeDivisor = 173m);

public sealed record CreateTerritoryHolidayCommand(
    Guid TerritoryId,
    DateOnly HolidayDate,
    string Name,
    bool IsNational = true);

public sealed record CreateDepartmentCommand(
    Guid? LegalEntityId,
    Guid? ParentDepartmentId,
    string Code,
    string Name,
    string? CostCenterCode = null);

public sealed record CreateJobPositionCommand(
    Guid DepartmentId,
    string Code,
    string Title,
    string GradeLevel,
    decimal MinSalaryMonthly,
    decimal MaxSalaryMonthly,
    bool IsCriticalRole = false);

public sealed record CreateEmployeeCommand(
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
    EmploymentType EmploymentType,
    PtkpStatus PtkpStatus,
    decimal BaseSalaryMonthly,
    string? CurrencyCode = null,
    string? Nik = null,
    string? Npwp = null,
    string? BpjsKesehatanNo = null,
    string? BpjsKetenagakerjaanNo = null,
    string? BankName = null,
    string? BankAccountNo = null);

public sealed record RecordEmployeeAssignmentCommand(
    Guid EmployeeId,
    DateOnly EffectiveDate,
    Guid TerritoryId,
    Guid DepartmentId,
    Guid PositionId,
    Guid? BranchId,
    decimal NewBaseSalaryMonthly,
    string ChangeType,
    string Reason);

public sealed record UpsertHeadcountBudgetCommand(
    Guid? LegalEntityId,
    Guid DepartmentId,
    Guid TerritoryId,
    int FiscalYear,
    int ApprovedHeadcount,
    decimal AnnualBudgetAmount,
    string CurrencyCode,
    string? Notes = null);

public sealed record CreateWorkShiftCommand(
    string Code,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int BreakMinutes = 60,
    int GraceLateMinutes = 10,
    bool IsOvernight = false);

public sealed record AssignShiftRosterCommand(
    Guid EmployeeId,
    Guid ShiftId,
    DateOnly RosterDate);

public sealed record SwapShiftRosterCommand(
    Guid TargetEmployeeId,
    string Reason);

public sealed record CheckInCommand(
    Guid EmployeeId,
    DateOnly WorkDate,
    DateTimeOffset? CheckInAtUtc = null,
    string? Notes = null);

public sealed record CheckOutCommand(
    Guid EmployeeId,
    DateOnly WorkDate,
    DateTimeOffset? CheckOutAtUtc = null,
    string? Notes = null);

public sealed record SubmitOvertimeRequestCommand(
    Guid EmployeeId,
    DateOnly WorkDate,
    decimal RequestedHours,
    string Reason);

public sealed record CreateLeaveTypeCommand(
    string Code,
    string Name,
    bool IsPaid,
    decimal DefaultAnnualDays,
    decimal MaxCarryOverDays = 0m,
    bool RequiresAttachment = false);

public sealed record UpsertLeaveBalanceCommand(
    Guid EmployeeId,
    Guid LeaveTypeId,
    int Year,
    decimal EntitledDays,
    decimal CarriedOverDays = 0m);

public sealed record SubmitLeaveRequestCommand(
    Guid EmployeeId,
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason);

public sealed class HrService(
    IHrRepository repo,
    IClock clock)
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _employeeStripes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _attendanceStripes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _leaveStripes = new(StringComparer.Ordinal);

    // =========================================================================
    // Pillar 2: Multi-Territory Workforce Management
    // =========================================================================
    public async Task<Result<HrTerritoryRecord>> CreateTerritoryAsync(Guid tenantId, CreateTerritoryCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<HrTerritoryRecord>.Failure("VALIDATION_ERROR", "Territory code and name are required.");
        if (string.IsNullOrWhiteSpace(cmd.CountryCode) || string.IsNullOrWhiteSpace(cmd.CurrencyCode))
            return Result<HrTerritoryRecord>.Failure("VALIDATION_ERROR", "CountryCode and CurrencyCode are required.");
        if (cmd.MinimumWageMonthly < 0m)
            return Result<HrTerritoryRecord>.Failure("VALIDATION_ERROR", "MinimumWageMonthly cannot be negative.");
        if (cmd.StandardWeeklyHours <= 0m || cmd.StandardWeeklyHours > 84m)
            return Result<HrTerritoryRecord>.Failure("VALIDATION_ERROR", "StandardWeeklyHours must be between 1 and 84.");
        if (cmd.OvertimeDivisor <= 0m)
            return Result<HrTerritoryRecord>.Failure("VALIDATION_ERROR", "OvertimeDivisor must be greater than zero.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetTerritoryByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<HrTerritoryRecord>.Failure("CONFLICT", $"Territory '{normCode}' already exists.");

        var record = new HrTerritoryRecord(
            Guid.NewGuid(),
            tenantId,
            normCode,
            cmd.Name.Trim(),
            cmd.CountryCode.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(cmd.RegionName) ? normCode : cmd.RegionName.Trim(),
            cmd.CurrencyCode.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(cmd.TimeZoneId) ? "Asia/Jakarta" : cmd.TimeZoneId.Trim(),
            decimal.Round(cmd.MinimumWageMonthly, 4, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.StandardWeeklyHours, 4, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.OvertimeDivisor, 4, MidpointRounding.AwayFromZero),
            true,
            clock.UtcNow);

        await repo.SaveTerritoryAsync(record, ct);
        return Result<HrTerritoryRecord>.Success(record);
    }

    public Task<IReadOnlyList<HrTerritoryRecord>> ListTerritoriesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListTerritoriesAsync(tenantId, ct);

    public async Task<Result<TerritoryHolidayRecord>> AddTerritoryHolidayAsync(Guid tenantId, CreateTerritoryHolidayCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Name))
            return Result<TerritoryHolidayRecord>.Failure("VALIDATION_ERROR", "Holiday name is required.");
        var territory = await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct);
        if (territory is null)
            return Result<TerritoryHolidayRecord>.Failure("NOT_FOUND", "Territory not found.");

        var record = new TerritoryHolidayRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.TerritoryId,
            cmd.HolidayDate,
            cmd.Name.Trim(),
            cmd.IsNational,
            clock.UtcNow);
        await repo.SaveTerritoryHolidayAsync(record, ct);
        return Result<TerritoryHolidayRecord>.Success(record);
    }

    public Task<IReadOnlyList<TerritoryHolidayRecord>> ListTerritoryHolidaysAsync(Guid tenantId, Guid? territoryId, int? year, CancellationToken ct = default)
        => repo.ListTerritoryHolidaysAsync(tenantId, territoryId, year, ct);

    // =========================================================================
    // Pillar 1: HR Database (Core HRIS)
    // =========================================================================
    public async Task<Result<DepartmentRecord>> CreateDepartmentAsync(Guid tenantId, CreateDepartmentCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<DepartmentRecord>.Failure("VALIDATION_ERROR", "Department code and name are required.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetDepartmentByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<DepartmentRecord>.Failure("CONFLICT", $"Department '{normCode}' already exists.");

        if (cmd.ParentDepartmentId.HasValue && await repo.GetDepartmentByIdAsync(tenantId, cmd.ParentDepartmentId.Value, ct) is null)
            return Result<DepartmentRecord>.Failure("NOT_FOUND", "Parent department not found.");

        var record = new DepartmentRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.LegalEntityId,
            cmd.ParentDepartmentId,
            normCode,
            cmd.Name.Trim(),
            string.IsNullOrWhiteSpace(cmd.CostCenterCode) ? null : cmd.CostCenterCode.Trim().ToUpperInvariant(),
            true,
            clock.UtcNow);
        await repo.SaveDepartmentAsync(record, ct);
        return Result<DepartmentRecord>.Success(record);
    }

    public Task<IReadOnlyList<DepartmentRecord>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListDepartmentsAsync(tenantId, ct);

    public async Task<Result<JobPositionRecord>> CreateJobPositionAsync(Guid tenantId, CreateJobPositionCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Title))
            return Result<JobPositionRecord>.Failure("VALIDATION_ERROR", "Position code and title are required.");
        if (cmd.MinSalaryMonthly < 0m || cmd.MaxSalaryMonthly < cmd.MinSalaryMonthly)
            return Result<JobPositionRecord>.Failure("VALIDATION_ERROR", "Salary range must satisfy 0 <= MinSalaryMonthly <= MaxSalaryMonthly.");

        var dept = await repo.GetDepartmentByIdAsync(tenantId, cmd.DepartmentId, ct);
        if (dept is null)
            return Result<JobPositionRecord>.Failure("NOT_FOUND", "Department not found.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetPositionByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<JobPositionRecord>.Failure("CONFLICT", $"Position '{normCode}' already exists.");

        var record = new JobPositionRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.DepartmentId,
            normCode,
            cmd.Title.Trim(),
            string.IsNullOrWhiteSpace(cmd.GradeLevel) ? "G1" : cmd.GradeLevel.Trim().ToUpperInvariant(),
            decimal.Round(cmd.MinSalaryMonthly, 4, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.MaxSalaryMonthly, 4, MidpointRounding.AwayFromZero),
            cmd.IsCriticalRole,
            true,
            clock.UtcNow);
        await repo.SavePositionAsync(record, ct);
        return Result<JobPositionRecord>.Success(record);
    }

    public Task<IReadOnlyList<JobPositionRecord>> ListPositionsAsync(Guid tenantId, Guid? departmentId, CancellationToken ct = default)
        => repo.ListPositionsAsync(tenantId, departmentId, ct);

    public async Task<Result<EmployeeRecord>> CreateEmployeeAsync(Guid tenantId, CreateEmployeeCommand cmd, string createdBy, string correlationId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.EmployeeCode) || string.IsNullOrWhiteSpace(cmd.FullName) || string.IsNullOrWhiteSpace(cmd.WorkEmail))
            return Result<EmployeeRecord>.Failure("VALIDATION_ERROR", "EmployeeCode, FullName, and WorkEmail are required.");
        if (cmd.BaseSalaryMonthly < 0m)
            return Result<EmployeeRecord>.Failure("VALIDATION_ERROR", "BaseSalaryMonthly cannot be negative.");

        var territory = await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct);
        if (territory is null)
            return Result<EmployeeRecord>.Failure("NOT_FOUND", "Territory not found.");

        var dept = await repo.GetDepartmentByIdAsync(tenantId, cmd.DepartmentId, ct);
        if (dept is null)
            return Result<EmployeeRecord>.Failure("NOT_FOUND", "Department not found.");

        var pos = await repo.GetPositionByIdAsync(tenantId, cmd.PositionId, ct);
        if (pos is null)
            return Result<EmployeeRecord>.Failure("NOT_FOUND", "Job position not found.");

        if (cmd.DefaultShiftId.HasValue && await repo.GetWorkShiftByIdAsync(tenantId, cmd.DefaultShiftId.Value, ct) is null)
            return Result<EmployeeRecord>.Failure("NOT_FOUND", "Default work shift not found.");

        if (cmd.ManagerEmployeeId.HasValue && await repo.GetEmployeeByIdAsync(tenantId, cmd.ManagerEmployeeId.Value, ct) is null)
            return Result<EmployeeRecord>.Failure("NOT_FOUND", "Manager employee not found.");

        // Statutory UMP/UMK Minimum Wage Guard for Permanent & Contract full-time employees
        if (cmd.EmploymentType is EmploymentType.Permanent or EmploymentType.Contract
            && territory.MinimumWageMonthly > 0m
            && cmd.BaseSalaryMonthly < territory.MinimumWageMonthly)
        {
            return Result<EmployeeRecord>.Failure(
                "HR_BELOW_MINIMUM_WAGE",
                $"BaseSalaryMonthly ({cmd.BaseSalaryMonthly:N2}) is below statutory UMP/UMK ({territory.MinimumWageMonthly:N2}) for territory {territory.Code}.");
        }

        var normCode = cmd.EmployeeCode.Trim().ToUpperInvariant();
        var gate = _employeeStripes.GetOrAdd($"{tenantId}:{normCode}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (await repo.GetEmployeeByCodeAsync(tenantId, normCode, ct) is not null)
                return Result<EmployeeRecord>.Failure("CONFLICT", $"Employee code '{normCode}' already exists.");

            var now = clock.UtcNow;
            var emp = new EmployeeRecord(
                Guid.NewGuid(),
                tenantId,
                cmd.LegalEntityId,
                cmd.BranchId,
                cmd.TerritoryId,
                cmd.DepartmentId,
                cmd.PositionId,
                cmd.ManagerEmployeeId,
                cmd.DefaultShiftId,
                cmd.LinkedUserId,
                normCode,
                cmd.FullName.Trim(),
                cmd.WorkEmail.Trim().ToLowerInvariant(),
                string.IsNullOrWhiteSpace(cmd.PhoneNumber) ? null : cmd.PhoneNumber.Trim(),
                cmd.DateOfBirth,
                cmd.HireDate,
                null,
                cmd.EmploymentType,
                EmploymentStatus.Active,
                cmd.PtkpStatus,
                decimal.Round(cmd.BaseSalaryMonthly, 4, MidpointRounding.AwayFromZero),
                string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? territory.CurrencyCode : cmd.CurrencyCode.Trim().ToUpperInvariant(),
                string.IsNullOrWhiteSpace(cmd.Nik) ? null : cmd.Nik.Trim(),
                string.IsNullOrWhiteSpace(cmd.Npwp) ? null : cmd.Npwp.Trim(),
                string.IsNullOrWhiteSpace(cmd.BpjsKesehatanNo) ? null : cmd.BpjsKesehatanNo.Trim(),
                string.IsNullOrWhiteSpace(cmd.BpjsKetenagakerjaanNo) ? null : cmd.BpjsKetenagakerjaanNo.Trim(),
                string.IsNullOrWhiteSpace(cmd.BankName) ? null : cmd.BankName.Trim(),
                string.IsNullOrWhiteSpace(cmd.BankAccountNo) ? null : cmd.BankAccountNo.Trim(),
                1,
                now,
                createdBy);

            await repo.SaveEmployeeAsync(emp, ct);

            await repo.AddOutboxAsync(new OutboxMessage(
                Guid.NewGuid(),
                tenantId,
                "hr.employee.hired",
                JsonSerializer.Serialize(new { emp.Id, emp.EmployeeCode, emp.DepartmentId, emp.TerritoryId, emp.HireDate }),
                correlationId,
                now), ct);

            return Result<EmployeeRecord>.Success(emp);
        }
        finally
        {
            gate.Release();
        }
    }

    public Task<EmployeeRecord?> GetEmployeeByIdAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
        => repo.GetEmployeeByIdAsync(tenantId, employeeId, ct);

    public Task<IReadOnlyList<EmployeeRecord>> ListEmployeesAsync(Guid tenantId, Guid? departmentId, Guid? territoryId, EmploymentStatus? status, CancellationToken ct = default)
        => repo.ListEmployeesAsync(tenantId, departmentId, territoryId, status, ct);

    public async Task<Result<EmployeeAssignmentRecord>> RecordEmployeeAssignmentAsync(Guid tenantId, RecordEmployeeAssignmentCommand cmd, string recordedBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ChangeType) || string.IsNullOrWhiteSpace(cmd.Reason))
            return Result<EmployeeAssignmentRecord>.Failure("VALIDATION_ERROR", "ChangeType and Reason are required.");
        if (cmd.NewBaseSalaryMonthly < 0m)
            return Result<EmployeeAssignmentRecord>.Failure("VALIDATION_ERROR", "NewBaseSalaryMonthly cannot be negative.");

        var emp = await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct);
        if (emp is null)
            return Result<EmployeeAssignmentRecord>.Failure("NOT_FOUND", "Employee not found.");

        var territory = await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct);
        if (territory is null)
            return Result<EmployeeAssignmentRecord>.Failure("NOT_FOUND", "Territory not found.");

        if (await repo.GetDepartmentByIdAsync(tenantId, cmd.DepartmentId, ct) is null)
            return Result<EmployeeAssignmentRecord>.Failure("NOT_FOUND", "Department not found.");

        if (await repo.GetPositionByIdAsync(tenantId, cmd.PositionId, ct) is null)
            return Result<EmployeeAssignmentRecord>.Failure("NOT_FOUND", "Job position not found.");

        if (emp.EmploymentType is EmploymentType.Permanent or EmploymentType.Contract
            && territory.MinimumWageMonthly > 0m
            && cmd.NewBaseSalaryMonthly < territory.MinimumWageMonthly)
        {
            return Result<EmployeeAssignmentRecord>.Failure(
                "HR_BELOW_MINIMUM_WAGE",
                $"NewBaseSalaryMonthly ({cmd.NewBaseSalaryMonthly:N2}) is below statutory UMP/UMK ({territory.MinimumWageMonthly:N2}) for territory {territory.Code}.");
        }

        var now = clock.UtcNow;
        var assignment = new EmployeeAssignmentRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.EmployeeId,
            cmd.EffectiveDate,
            cmd.TerritoryId,
            cmd.DepartmentId,
            cmd.PositionId,
            cmd.BranchId,
            decimal.Round(cmd.NewBaseSalaryMonthly, 4, MidpointRounding.AwayFromZero),
            cmd.ChangeType.Trim().ToUpperInvariant(),
            cmd.Reason.Trim(),
            recordedBy,
            now);

        var updatedEmp = emp with
        {
            TerritoryId = cmd.TerritoryId,
            DepartmentId = cmd.DepartmentId,
            PositionId = cmd.PositionId,
            BranchId = cmd.BranchId ?? emp.BranchId,
            BaseSalaryMonthly = assignment.NewBaseSalaryMonthly,
            CurrencyCode = territory.CurrencyCode,
            Version = emp.Version + 1
        };

        await repo.SaveEmployeeAssignmentAsync(assignment, ct);
        await repo.SaveEmployeeAsync(updatedEmp, ct);
        return Result<EmployeeAssignmentRecord>.Success(assignment);
    }

    public Task<IReadOnlyList<EmployeeAssignmentRecord>> ListEmployeeAssignmentsAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
        => repo.ListEmployeeAssignmentsAsync(tenantId, employeeId, ct);

    // =========================================================================
    // Pillar 3: Workforce Management (WFM)
    // =========================================================================
    public async Task<Result<HeadcountBudgetRecord>> UpsertHeadcountBudgetAsync(Guid tenantId, UpsertHeadcountBudgetCommand cmd, string createdBy, CancellationToken ct = default)
    {
        if (cmd.FiscalYear is < 2000 or > 2100)
            return Result<HeadcountBudgetRecord>.Failure("VALIDATION_ERROR", "FiscalYear must be between 2000 and 2100.");
        if (cmd.ApprovedHeadcount <= 0)
            return Result<HeadcountBudgetRecord>.Failure("VALIDATION_ERROR", "ApprovedHeadcount must be greater than zero.");
        if (cmd.AnnualBudgetAmount < 0m)
            return Result<HeadcountBudgetRecord>.Failure("VALIDATION_ERROR", "AnnualBudgetAmount cannot be negative.");
        if (await repo.GetDepartmentByIdAsync(tenantId, cmd.DepartmentId, ct) is null)
            return Result<HeadcountBudgetRecord>.Failure("NOT_FOUND", "Department not found.");
        if (await repo.GetTerritoryByIdAsync(tenantId, cmd.TerritoryId, ct) is null)
            return Result<HeadcountBudgetRecord>.Failure("NOT_FOUND", "Territory not found.");

        var existing = await repo.GetHeadcountBudgetAsync(tenantId, cmd.DepartmentId, cmd.TerritoryId, cmd.FiscalYear, ct);
        var record = new HeadcountBudgetRecord(
            existing?.Id ?? Guid.NewGuid(),
            tenantId,
            cmd.LegalEntityId,
            cmd.DepartmentId,
            cmd.TerritoryId,
            cmd.FiscalYear,
            cmd.ApprovedHeadcount,
            decimal.Round(cmd.AnnualBudgetAmount, 4, MidpointRounding.AwayFromZero),
            string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? "IDR" : cmd.CurrencyCode.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(cmd.Notes) ? null : cmd.Notes.Trim(),
            existing?.CreatedAtUtc ?? clock.UtcNow,
            existing?.CreatedBy ?? createdBy);

        await repo.SaveHeadcountBudgetAsync(record, ct);
        return Result<HeadcountBudgetRecord>.Success(record);
    }

    public Task<IReadOnlyList<HeadcountBudgetRecord>> ListHeadcountBudgetsAsync(Guid tenantId, int? fiscalYear, CancellationToken ct = default)
        => repo.ListHeadcountBudgetsAsync(tenantId, fiscalYear, ct);

    public async Task<Result<WorkShiftRecord>> CreateWorkShiftAsync(Guid tenantId, CreateWorkShiftCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<WorkShiftRecord>.Failure("VALIDATION_ERROR", "Shift code and name are required.");
        if (cmd.BreakMinutes < 0 || cmd.GraceLateMinutes < 0)
            return Result<WorkShiftRecord>.Failure("VALIDATION_ERROR", "BreakMinutes and GraceLateMinutes cannot be negative.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetWorkShiftByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<WorkShiftRecord>.Failure("CONFLICT", $"Work shift '{normCode}' already exists.");

        var record = new WorkShiftRecord(
            Guid.NewGuid(),
            tenantId,
            normCode,
            cmd.Name.Trim(),
            cmd.StartTime,
            cmd.EndTime,
            cmd.BreakMinutes,
            cmd.GraceLateMinutes,
            cmd.IsOvernight,
            true,
            clock.UtcNow);
        await repo.SaveWorkShiftAsync(record, ct);
        return Result<WorkShiftRecord>.Success(record);
    }

    public Task<IReadOnlyList<WorkShiftRecord>> ListWorkShiftsAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListWorkShiftsAsync(tenantId, ct);

    public async Task<Result<ShiftRosterRecord>> AssignShiftRosterAsync(Guid tenantId, AssignShiftRosterCommand cmd, string assignedBy, CancellationToken ct = default)
    {
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<ShiftRosterRecord>.Failure("NOT_FOUND", "Employee not found.");
        if (await repo.GetWorkShiftByIdAsync(tenantId, cmd.ShiftId, ct) is null)
            return Result<ShiftRosterRecord>.Failure("NOT_FOUND", "Work shift not found.");

        var existing = await repo.GetShiftRosterByEmployeeDateAsync(tenantId, cmd.EmployeeId, cmd.RosterDate, ct);
        var record = new ShiftRosterRecord(
            existing?.Id ?? Guid.NewGuid(),
            tenantId,
            cmd.EmployeeId,
            cmd.ShiftId,
            cmd.RosterDate,
            null,
            null,
            assignedBy,
            clock.UtcNow);
        await repo.SaveShiftRosterAsync(record, ct);
        return Result<ShiftRosterRecord>.Success(record);
    }

    public async Task<Result<ShiftRosterRecord>> SwapShiftRosterAsync(Guid tenantId, Guid rosterId, SwapShiftRosterCommand cmd, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            return Result<ShiftRosterRecord>.Failure("VALIDATION_ERROR", "Swap reason is required.");

        var roster = await repo.GetShiftRosterByIdAsync(tenantId, rosterId, ct);
        if (roster is null)
            return Result<ShiftRosterRecord>.Failure("NOT_FOUND", "Shift roster not found.");
        if (cmd.TargetEmployeeId == roster.EmployeeId)
            return Result<ShiftRosterRecord>.Failure("VALIDATION_ERROR", "Cannot swap shift with the same employee.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.TargetEmployeeId, ct) is null)
            return Result<ShiftRosterRecord>.Failure("NOT_FOUND", "Target employee not found.");

        var swapped = roster with
        {
            SwappedWithEmployeeId = cmd.TargetEmployeeId,
            SwapReason = $"{cmd.Reason.Trim()} (by {actor})"
        };
        await repo.SaveShiftRosterAsync(swapped, ct);
        return Result<ShiftRosterRecord>.Success(swapped);
    }

    public Task<IReadOnlyList<ShiftRosterRecord>> ListShiftRostersAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
        => repo.ListShiftRostersAsync(tenantId, employeeId, fromDate, toDate, ct);

    // =========================================================================
    // Pillar 4: Time & Attendance
    // =========================================================================
    public async Task<Result<AttendanceRecord>> CheckInAsync(Guid tenantId, CheckInCommand cmd, string recordedBy, CancellationToken ct = default)
    {
        var emp = await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct);
        if (emp is null)
            return Result<AttendanceRecord>.Failure("NOT_FOUND", "Employee not found.");

        var gate = _attendanceStripes.GetOrAdd($"{tenantId}:{cmd.EmployeeId}:{cmd.WorkDate:yyyyMMdd}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var existing = await repo.GetAttendanceByEmployeeDateAsync(tenantId, cmd.EmployeeId, cmd.WorkDate, ct);
            if (existing?.CheckInAtUtc is not null)
                return Result<AttendanceRecord>.Failure("CONFLICT", "Employee has already checked in for this work date.");

            var roster = await repo.GetShiftRosterByEmployeeDateAsync(tenantId, cmd.EmployeeId, cmd.WorkDate, ct);
            var shiftId = roster?.ShiftId ?? emp.DefaultShiftId;
            WorkShiftRecord? shift = shiftId.HasValue ? await repo.GetWorkShiftByIdAsync(tenantId, shiftId.Value, ct) : null;

            var checkInUtc = cmd.CheckInAtUtc ?? clock.UtcNow;
            decimal lateMinutes = 0m;
            var status = AttendanceStatus.Present;

            if (shift is not null)
            {
                var scheduledStartUtc = new DateTimeOffset(cmd.WorkDate.ToDateTime(shift.StartTime), TimeSpan.Zero);
                var diffMinutes = (decimal)(checkInUtc - scheduledStartUtc).TotalMinutes;
                if (diffMinutes > shift.GraceLateMinutes)
                {
                    lateMinutes = decimal.Round(diffMinutes, 2, MidpointRounding.AwayFromZero);
                    status = AttendanceStatus.Late;
                }
            }

            var record = new AttendanceRecord(
                existing?.Id ?? Guid.NewGuid(),
                tenantId,
                cmd.EmployeeId,
                shift?.Id,
                cmd.WorkDate,
                checkInUtc,
                existing?.CheckOutAtUtc,
                lateMinutes,
                0m,
                0m,
                status,
                string.IsNullOrWhiteSpace(cmd.Notes) ? null : cmd.Notes.Trim(),
                recordedBy,
                clock.UtcNow);

            await repo.SaveAttendanceAsync(record, ct);
            return Result<AttendanceRecord>.Success(record);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result<AttendanceRecord>> CheckOutAsync(Guid tenantId, CheckOutCommand cmd, string recordedBy, CancellationToken ct = default)
    {
        var gate = _attendanceStripes.GetOrAdd($"{tenantId}:{cmd.EmployeeId}:{cmd.WorkDate:yyyyMMdd}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var existing = await repo.GetAttendanceByEmployeeDateAsync(tenantId, cmd.EmployeeId, cmd.WorkDate, ct);
            if (existing is null || existing.CheckInAtUtc is null)
                return Result<AttendanceRecord>.Failure("CONFLICT", "Cannot check out before checking in.");
            if (existing.CheckOutAtUtc is not null)
                return Result<AttendanceRecord>.Failure("CONFLICT", "Employee has already checked out for this work date.");

            var checkOutUtc = cmd.CheckOutAtUtc ?? clock.UtcNow;
            if (checkOutUtc <= existing.CheckInAtUtc.Value)
                return Result<AttendanceRecord>.Failure("VALIDATION_ERROR", "Check-out timestamp must be after check-in timestamp.");

            WorkShiftRecord? shift = existing.ShiftId.HasValue
                ? await repo.GetWorkShiftByIdAsync(tenantId, existing.ShiftId.Value, ct)
                : null;

            var rawMinutes = (decimal)(checkOutUtc - existing.CheckInAtUtc.Value).TotalMinutes;
            var breakMinutes = shift is not null && rawMinutes > shift.BreakMinutes ? (decimal)shift.BreakMinutes : 0m;
            var workedHours = decimal.Round(Math.Max(0m, (rawMinutes - breakMinutes) / 60m), 2, MidpointRounding.AwayFromZero);

            decimal scheduledHours = 8m;
            if (shift is not null)
            {
                var startDt = cmd.WorkDate.ToDateTime(shift.StartTime);
                var endDt = (shift.IsOvernight ? cmd.WorkDate.AddDays(1) : cmd.WorkDate).ToDateTime(shift.EndTime);
                var shiftNetMin = Math.Max(0m, (decimal)(endDt - startDt).TotalMinutes - shift.BreakMinutes);
                if (shiftNetMin > 0m) scheduledHours = shiftNetMin / 60m;
            }

            var overtimeHours = workedHours > scheduledHours
                ? decimal.Round(workedHours - scheduledHours, 2, MidpointRounding.AwayFromZero)
                : 0m;

            var updated = existing with
            {
                CheckOutAtUtc = checkOutUtc,
                WorkedHours = workedHours,
                OvertimeHours = overtimeHours,
                Notes = string.IsNullOrWhiteSpace(cmd.Notes) ? existing.Notes : cmd.Notes.Trim(),
                RecordedBy = recordedBy,
                UpdatedAtUtc = clock.UtcNow
            };

            await repo.SaveAttendanceAsync(updated, ct);
            return Result<AttendanceRecord>.Success(updated);
        }
        finally
        {
            gate.Release();
        }
    }

    public Task<IReadOnlyList<AttendanceRecord>> ListAttendanceAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
        => repo.ListAttendanceAsync(tenantId, employeeId, fromDate, toDate, ct);

    public async Task<Result<OvertimeRequestRecord>> SubmitOvertimeRequestAsync(Guid tenantId, SubmitOvertimeRequestCommand cmd, string requestedBy, CancellationToken ct = default)
    {
        if (cmd.RequestedHours <= 0m || cmd.RequestedHours > 12m)
            return Result<OvertimeRequestRecord>.Failure("VALIDATION_ERROR", "RequestedHours must be > 0 and <= 12 per day.");
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            return Result<OvertimeRequestRecord>.Failure("VALIDATION_ERROR", "Overtime reason is required.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<OvertimeRequestRecord>.Failure("NOT_FOUND", "Employee not found.");

        var record = new OvertimeRequestRecord(
            Guid.NewGuid(),
            tenantId,
            cmd.EmployeeId,
            cmd.WorkDate,
            decimal.Round(cmd.RequestedHours, 2, MidpointRounding.AwayFromZero),
            cmd.Reason.Trim(),
            HrApprovalStatus.Pending,
            requestedBy,
            clock.UtcNow,
            null,
            null,
            null);
        await repo.SaveOvertimeRequestAsync(record, ct);
        return Result<OvertimeRequestRecord>.Success(record);
    }

    public async Task<Result<OvertimeRequestRecord>> DecideOvertimeRequestAsync(Guid tenantId, Guid requestId, bool approve, string decidedBy, string? notes, CancellationToken ct = default)
    {
        var req = await repo.GetOvertimeRequestByIdAsync(tenantId, requestId, ct);
        if (req is null)
            return Result<OvertimeRequestRecord>.Failure("NOT_FOUND", "Overtime request not found.");
        if (req.Status != HrApprovalStatus.Pending)
            return Result<OvertimeRequestRecord>.Failure("CONFLICT", $"Overtime request is already {req.Status}.");

        // Segregation of Duties (SoD): requester cannot approve their own overtime request
        if (approve && req.RequestedBy.Equals(decidedBy, StringComparison.OrdinalIgnoreCase))
            return Result<OvertimeRequestRecord>.Failure("HR_SOD_VIOLATION", "Requester cannot self-approve their own overtime request (SoD violation).");

        var updated = req with
        {
            Status = approve ? HrApprovalStatus.Approved : HrApprovalStatus.Rejected,
            DecidedBy = decidedBy,
            DecidedAtUtc = clock.UtcNow,
            DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
        await repo.SaveOvertimeRequestAsync(updated, ct);
        return Result<OvertimeRequestRecord>.Success(updated);
    }

    public Task<IReadOnlyList<OvertimeRequestRecord>> ListOvertimeRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default)
        => repo.ListOvertimeRequestsAsync(tenantId, employeeId, status, ct);

    // =========================================================================
    // Pillar 5: Absence & Leave Management
    // =========================================================================
    public async Task<Result<LeaveTypeRecord>> CreateLeaveTypeAsync(Guid tenantId, CreateLeaveTypeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            return Result<LeaveTypeRecord>.Failure("VALIDATION_ERROR", "LeaveType code and name are required.");
        if (cmd.DefaultAnnualDays < 0m || cmd.MaxCarryOverDays < 0m)
            return Result<LeaveTypeRecord>.Failure("VALIDATION_ERROR", "Leave day entitlements cannot be negative.");

        var normCode = cmd.Code.Trim().ToUpperInvariant();
        if (await repo.GetLeaveTypeByCodeAsync(tenantId, normCode, ct) is not null)
            return Result<LeaveTypeRecord>.Failure("CONFLICT", $"LeaveType '{normCode}' already exists.");

        var record = new LeaveTypeRecord(
            Guid.NewGuid(),
            tenantId,
            normCode,
            cmd.Name.Trim(),
            cmd.IsPaid,
            decimal.Round(cmd.DefaultAnnualDays, 2, MidpointRounding.AwayFromZero),
            decimal.Round(cmd.MaxCarryOverDays, 2, MidpointRounding.AwayFromZero),
            cmd.RequiresAttachment,
            true,
            clock.UtcNow);
        await repo.SaveLeaveTypeAsync(record, ct);
        return Result<LeaveTypeRecord>.Success(record);
    }

    public Task<IReadOnlyList<LeaveTypeRecord>> ListLeaveTypesAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListLeaveTypesAsync(tenantId, ct);

    public async Task<Result<LeaveBalanceRecord>> UpsertLeaveBalanceAsync(Guid tenantId, UpsertLeaveBalanceCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Year is < 2000 or > 2100)
            return Result<LeaveBalanceRecord>.Failure("VALIDATION_ERROR", "Year must be between 2000 and 2100.");
        if (cmd.EntitledDays < 0m || cmd.CarriedOverDays < 0m)
            return Result<LeaveBalanceRecord>.Failure("VALIDATION_ERROR", "EntitledDays and CarriedOverDays cannot be negative.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<LeaveBalanceRecord>.Failure("NOT_FOUND", "Employee not found.");
        var leaveType = await repo.GetLeaveTypeByIdAsync(tenantId, cmd.LeaveTypeId, ct);
        if (leaveType is null)
            return Result<LeaveBalanceRecord>.Failure("NOT_FOUND", "LeaveType not found.");

        var cappedCarryOver = Math.Min(cmd.CarriedOverDays, leaveType.MaxCarryOverDays);
        var existing = await repo.GetLeaveBalanceAsync(tenantId, cmd.EmployeeId, cmd.LeaveTypeId, cmd.Year, ct);
        var record = new LeaveBalanceRecord(
            existing?.Id ?? Guid.NewGuid(),
            tenantId,
            cmd.EmployeeId,
            cmd.LeaveTypeId,
            cmd.Year,
            decimal.Round(cmd.EntitledDays, 2, MidpointRounding.AwayFromZero),
            decimal.Round(cappedCarryOver, 2, MidpointRounding.AwayFromZero),
            existing?.TakenDays ?? 0m,
            existing?.PendingDays ?? 0m,
            clock.UtcNow);
        await repo.SaveLeaveBalanceAsync(record, ct);
        return Result<LeaveBalanceRecord>.Success(record);
    }

    public Task<IReadOnlyList<LeaveBalanceRecord>> ListLeaveBalancesAsync(Guid tenantId, Guid? employeeId, int? year, CancellationToken ct = default)
        => repo.ListLeaveBalancesAsync(tenantId, employeeId, year, ct);

    public async Task<Result<LeaveRequestRecord>> SubmitLeaveRequestAsync(Guid tenantId, SubmitLeaveRequestCommand cmd, string requestedBy, CancellationToken ct = default)
    {
        if (cmd.EndDate < cmd.StartDate)
            return Result<LeaveRequestRecord>.Failure("VALIDATION_ERROR", "EndDate must be on or after StartDate.");
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            return Result<LeaveRequestRecord>.Failure("VALIDATION_ERROR", "Leave reason is required.");
        if (await repo.GetEmployeeByIdAsync(tenantId, cmd.EmployeeId, ct) is null)
            return Result<LeaveRequestRecord>.Failure("NOT_FOUND", "Employee not found.");
        var leaveType = await repo.GetLeaveTypeByIdAsync(tenantId, cmd.LeaveTypeId, ct);
        if (leaveType is null)
            return Result<LeaveRequestRecord>.Failure("NOT_FOUND", "LeaveType not found.");

        var requestedDays = (decimal)(cmd.EndDate.DayNumber - cmd.StartDate.DayNumber + 1);
        var gate = _leaveStripes.GetOrAdd($"{tenantId}:{cmd.EmployeeId}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (await repo.HasOverlappingLeaveAsync(tenantId, cmd.EmployeeId, cmd.StartDate, cmd.EndDate, null, ct))
                return Result<LeaveRequestRecord>.Failure("HR_LEAVE_OVERLAP", "Leave dates overlap with an existing pending or approved leave request.");

            var balance = await repo.GetLeaveBalanceAsync(tenantId, cmd.EmployeeId, cmd.LeaveTypeId, cmd.StartDate.Year, ct);
            if (leaveType.IsPaid)
            {
                if (balance is null || balance.RemainingDays < requestedDays)
                {
                    var rem = balance?.RemainingDays ?? 0m;
                    return Result<LeaveRequestRecord>.Failure(
                        "HR_INSUFFICIENT_LEAVE_BALANCE",
                        $"Insufficient leave balance: requested {requestedDays:N1} day(s), remaining {rem:N1} day(s).");
                }

                await repo.SaveLeaveBalanceAsync(balance with
                {
                    PendingDays = decimal.Round(balance.PendingDays + requestedDays, 2, MidpointRounding.AwayFromZero),
                    UpdatedAtUtc = clock.UtcNow
                }, ct);
            }

            var req = new LeaveRequestRecord(
                Guid.NewGuid(),
                tenantId,
                cmd.EmployeeId,
                cmd.LeaveTypeId,
                cmd.StartDate,
                cmd.EndDate,
                requestedDays,
                cmd.Reason.Trim(),
                HrApprovalStatus.Pending,
                requestedBy,
                clock.UtcNow,
                null,
                null,
                null);
            await repo.SaveLeaveRequestAsync(req, ct);
            return Result<LeaveRequestRecord>.Success(req);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result<LeaveRequestRecord>> DecideLeaveRequestAsync(Guid tenantId, Guid requestId, bool approve, string decidedBy, string? notes, CancellationToken ct = default)
    {
        var req = await repo.GetLeaveRequestByIdAsync(tenantId, requestId, ct);
        if (req is null)
            return Result<LeaveRequestRecord>.Failure("NOT_FOUND", "Leave request not found.");

        var gate = _leaveStripes.GetOrAdd($"{tenantId}:{req.EmployeeId}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            req = await repo.GetLeaveRequestByIdAsync(tenantId, requestId, ct);
            if (req is null)
                return Result<LeaveRequestRecord>.Failure("NOT_FOUND", "Leave request not found.");
            if (req.Status != HrApprovalStatus.Pending)
                return Result<LeaveRequestRecord>.Failure("CONFLICT", $"Leave request is already {req.Status}.");

            // Segregation of Duties (SoD): requester cannot self-approve their own leave request
            if (approve && req.RequestedBy.Equals(decidedBy, StringComparison.OrdinalIgnoreCase))
                return Result<LeaveRequestRecord>.Failure("HR_SOD_VIOLATION", "Requester cannot self-approve their own leave request (SoD violation).");

            var leaveType = await repo.GetLeaveTypeByIdAsync(tenantId, req.LeaveTypeId, ct);
            if (leaveType is not null && leaveType.IsPaid)
            {
                var balance = await repo.GetLeaveBalanceAsync(tenantId, req.EmployeeId, req.LeaveTypeId, req.StartDate.Year, ct);
                if (balance is not null)
                {
                    var newPending = Math.Max(0m, balance.PendingDays - req.RequestedDays);
                    var newTaken = approve ? balance.TakenDays + req.RequestedDays : balance.TakenDays;
                    await repo.SaveLeaveBalanceAsync(balance with
                    {
                        PendingDays = decimal.Round(newPending, 2, MidpointRounding.AwayFromZero),
                        TakenDays = decimal.Round(newTaken, 2, MidpointRounding.AwayFromZero),
                        UpdatedAtUtc = clock.UtcNow
                    }, ct);
                }
            }

            var updated = req with
            {
                Status = approve ? HrApprovalStatus.Approved : HrApprovalStatus.Rejected,
                DecidedBy = decidedBy,
                DecidedAtUtc = clock.UtcNow,
                DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
            };
            await repo.SaveLeaveRequestAsync(updated, ct);
            return Result<LeaveRequestRecord>.Success(updated);
        }
        finally
        {
            gate.Release();
        }
    }

    public Task<IReadOnlyList<LeaveRequestRecord>> ListLeaveRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default)
        => repo.ListLeaveRequestsAsync(tenantId, employeeId, status, ct);
}
