using NERP.Api.Middleware;
using NERP.Modules.Hr.Application;
using NERP.Modules.Hr.Domain;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record HrDecisionRequest(string? Notes = null);

public static class HrEndpoints
{
    public static void MapHrEndpoints(this RouteGroupBuilder v1)
    {
        var hr = v1.MapGroup("/hr");

        // Pillar 2: Multi-Territory Workforce Management
        hr.MapGet("/territories", async (HttpContext http, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListTerritoriesAsync(p.TenantId, ct))));

        hr.MapPost("/territories", async (HttpContext http, CreateTerritoryCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrTerritoryManage, async p =>
            {
                var res = await service.CreateTerritoryAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.territory.created", "HrTerritory", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/territories/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/territories/{territoryId:guid}/holidays", async (HttpContext http, Guid territoryId, int? year, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListTerritoryHolidaysAsync(p.TenantId, territoryId, year, ct))));

        hr.MapPost("/territories/{territoryId:guid}/holidays", async (HttpContext http, Guid territoryId, CreateTerritoryHolidayCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrTerritoryManage, async p =>
            {
                var res = await service.AddTerritoryHolidayAsync(p.TenantId, req with { TerritoryId = territoryId }, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.territory_holiday.created", "TerritoryHoliday", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/territories/{territoryId}/holidays/{res.Value.Id}", res.Value);
            }));

        // Pillar 1: HR Database (Core HRIS)
        hr.MapGet("/departments", async (HttpContext http, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListDepartmentsAsync(p.TenantId, ct))));

        hr.MapPost("/departments", async (HttpContext http, CreateDepartmentCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrEmployeeWrite, async p =>
            {
                var res = await service.CreateDepartmentAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.department.created", "Department", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/departments/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/positions", async (HttpContext http, Guid? departmentId, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListPositionsAsync(p.TenantId, departmentId, ct))));

        hr.MapPost("/positions", async (HttpContext http, CreateJobPositionCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrEmployeeWrite, async p =>
            {
                var res = await service.CreateJobPositionAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.position.created", "JobPosition", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/positions/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/employees", async (HttpContext http, Guid? departmentId, Guid? territoryId, EmploymentStatus? status, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListEmployeesAsync(p.TenantId, departmentId, territoryId, status, ct))));

        hr.MapGet("/employees/{employeeId:guid}", async (HttpContext http, Guid employeeId, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
            {
                var emp = await service.GetEmployeeByIdAsync(p.TenantId, employeeId, ct);
                return emp is null ? MapError(http, "NOT_FOUND", "Employee not found.") : Results.Ok(emp);
            }));

        hr.MapPost("/employees", async (HttpContext http, CreateEmployeeCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrEmployeeWrite, async p =>
            {
                var res = await service.CreateEmployeeAsync(p.TenantId, req, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.employee.created", "Employee", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/employees/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/employees/{employeeId:guid}/assignments", async (HttpContext http, Guid employeeId, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListEmployeeAssignmentsAsync(p.TenantId, employeeId, ct))));

        hr.MapPost("/employees/{employeeId:guid}/assignments", async (HttpContext http, Guid employeeId, RecordEmployeeAssignmentCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrEmployeeWrite, async p =>
            {
                var res = await service.RecordEmployeeAssignmentAsync(p.TenantId, req with { EmployeeId = employeeId }, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.employee.assignment_recorded", "EmployeeAssignment", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/employees/{employeeId}/assignments/{res.Value.Id}", res.Value);
            }));

        // Pillar 3: Workforce Management (WFM)
        hr.MapGet("/headcount-budgets", async (HttpContext http, int? fiscalYear, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListHeadcountBudgetsAsync(p.TenantId, fiscalYear, ct))));

        hr.MapPost("/headcount-budgets", async (HttpContext http, UpsertHeadcountBudgetCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrWfmManage, async p =>
            {
                var res = await service.UpsertHeadcountBudgetAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.headcount_budget.upserted", "HeadcountBudget", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/headcount-budgets/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/shifts", async (HttpContext http, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListWorkShiftsAsync(p.TenantId, ct))));

        hr.MapPost("/shifts", async (HttpContext http, CreateWorkShiftCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrWfmManage, async p =>
            {
                var res = await service.CreateWorkShiftAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.shift.created", "WorkShift", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/shifts/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/shift-rosters", async (HttpContext http, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListShiftRostersAsync(p.TenantId, employeeId, fromDate, toDate, ct))));

        hr.MapPost("/shift-rosters", async (HttpContext http, AssignShiftRosterCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrWfmManage, async p =>
            {
                var res = await service.AssignShiftRosterAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.shift_roster.assigned", "ShiftRoster", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/shift-rosters/{res.Value.Id}", res.Value);
            }));

        hr.MapPost("/shift-rosters/{rosterId:guid}/swap", async (HttpContext http, Guid rosterId, SwapShiftRosterCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrWfmManage, async p =>
            {
                var res = await service.SwapShiftRosterAsync(p.TenantId, rosterId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.shift_roster.swapped", "ShiftRoster", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        // Pillar 4: Time & Attendance
        hr.MapGet("/attendance", async (HttpContext http, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListAttendanceAsync(p.TenantId, employeeId, fromDate, toDate, ct))));

        hr.MapPost("/attendance/check-in", async (HttpContext http, CheckInCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrAttendanceWrite, async p =>
            {
                var res = await service.CheckInAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.attendance.checked_in", "AttendanceRecord", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/attendance/{res.Value.Id}", res.Value);
            }));

        hr.MapPost("/attendance/check-out", async (HttpContext http, CheckOutCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrAttendanceWrite, async p =>
            {
                var res = await service.CheckOutAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.attendance.checked_out", "AttendanceRecord", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        hr.MapGet("/overtime-requests", async (HttpContext http, Guid? employeeId, HrApprovalStatus? status, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListOvertimeRequestsAsync(p.TenantId, employeeId, status, ct))));

        hr.MapPost("/overtime-requests", async (HttpContext http, SubmitOvertimeRequestCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrAttendanceWrite, async p =>
            {
                var res = await service.SubmitOvertimeRequestAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.overtime.submitted", "OvertimeRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/overtime-requests/{res.Value.Id}", res.Value);
            }));

        hr.MapPost("/overtime-requests/{requestId:guid}/approve", async (HttpContext http, Guid requestId, HrDecisionRequest? req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrLeaveApprove, async p =>
            {
                var res = await service.DecideOvertimeRequestAsync(p.TenantId, requestId, true, p.Username, req?.Notes, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.overtime.approved", "OvertimeRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        hr.MapPost("/overtime-requests/{requestId:guid}/reject", async (HttpContext http, Guid requestId, HrDecisionRequest? req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrLeaveApprove, async p =>
            {
                var res = await service.DecideOvertimeRequestAsync(p.TenantId, requestId, false, p.Username, req?.Notes, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.overtime.rejected", "OvertimeRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        // Pillar 5: Absence & Leave Management
        hr.MapGet("/leave-types", async (HttpContext http, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListLeaveTypesAsync(p.TenantId, ct))));

        hr.MapPost("/leave-types", async (HttpContext http, CreateLeaveTypeCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrEmployeeWrite, async p =>
            {
                var res = await service.CreateLeaveTypeAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.leave_type.created", "LeaveType", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/leave-types/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/leave-balances", async (HttpContext http, Guid? employeeId, int? year, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListLeaveBalancesAsync(p.TenantId, employeeId, year, ct))));

        hr.MapPost("/leave-balances", async (HttpContext http, UpsertLeaveBalanceCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrEmployeeWrite, async p =>
            {
                var res = await service.UpsertLeaveBalanceAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.leave_balance.upserted", "LeaveBalance", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/leave-balances/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/leave-requests", async (HttpContext http, Guid? employeeId, HrApprovalStatus? status, HrService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await service.ListLeaveRequestsAsync(p.TenantId, employeeId, status, ct))));

        hr.MapPost("/leave-requests", async (HttpContext http, SubmitLeaveRequestCommand req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrAttendanceWrite, async p =>
            {
                var res = await service.SubmitLeaveRequestAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.leave_request.submitted", "LeaveRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/leave-requests/{res.Value.Id}", res.Value);
            }));

        hr.MapPost("/leave-requests/{requestId:guid}/approve", async (HttpContext http, Guid requestId, HrDecisionRequest? req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrLeaveApprove, async p =>
            {
                var res = await service.DecideLeaveRequestAsync(p.TenantId, requestId, true, p.Username, req?.Notes, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.leave_request.approved", "LeaveRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        hr.MapPost("/leave-requests/{requestId:guid}/reject", async (HttpContext http, Guid requestId, HrDecisionRequest? req, HrService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrLeaveApprove, async p =>
            {
                var res = await service.DecideLeaveRequestAsync(p.TenantId, requestId, false, p.Username, req?.Notes, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.leave_request.rejected", "LeaveRequest", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        // Pillar 6: Benefits Administration
        hr.MapGet("/benefits/plans", async (HttpContext http, HrPayrollService payroll, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await payroll.ListBenefitPlansAsync(p.TenantId, ct))));

        hr.MapPost("/benefits/plans", async (HttpContext http, CreateBenefitPlanCommand req, HrPayrollService payroll, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrBenefitsManage, async p =>
            {
                var res = await payroll.CreateBenefitPlanAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.benefit_plan.created", "BenefitPlan", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/benefits/plans/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/benefits/enrollments", async (HttpContext http, Guid? employeeId, HrPayrollService payroll, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrRead, async p =>
                Results.Ok(await payroll.ListBenefitEnrollmentsAsync(p.TenantId, employeeId, ct))));

        hr.MapPost("/benefits/enrollments", async (HttpContext http, EnrollEmployeeBenefitCommand req, HrPayrollService payroll, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrBenefitsManage, async p =>
            {
                var res = await payroll.EnrollEmployeeBenefitAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.benefit_enrollment.created", "EmployeeBenefitEnrollment", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/benefits/enrollments/{res.Value.Id}", res.Value);
            }));

        // Pillar 7: Multi-Territory Payroll & Finance GL Integration
        hr.MapGet("/payroll/policies", async (HttpContext http, Guid? territoryId, HrPayrollService payroll, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrPayrollRead, async p =>
                Results.Ok(await payroll.ListPayrollPoliciesAsync(p.TenantId, territoryId, ct))));

        hr.MapPost("/payroll/policies", async (HttpContext http, CreatePayrollPolicyCommand req, HrPayrollService payroll, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrPayrollRun, async p =>
            {
                var res = await payroll.CreatePayrollPolicyAsync(p.TenantId, req, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.payroll_policy.created", "PayrollPolicy", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/hr/payroll/policies/{res.Value.Id}", res.Value);
            }));

        hr.MapGet("/payroll/runs", async (HttpContext http, string? periodCode, HrPayrollService payroll, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrPayrollRead, async p =>
                Results.Ok(await payroll.ListPayrollRunsAsync(p.TenantId, periodCode, ct))));

        hr.MapGet("/payroll/runs/{runId:guid}", async (HttpContext http, Guid runId, HrPayrollService payroll, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrPayrollRead, async p =>
            {
                var detail = await payroll.GetPayrollRunDetailAsync(p.TenantId, runId, ct);
                return detail is null ? MapError(http, "NOT_FOUND", "Payroll run not found.") : Results.Ok(detail);
            }));

        hr.MapPost("/payroll/runs/calculate", async (HttpContext http, CalculatePayrollRunCommand req, HrPayrollService payroll, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrPayrollRun, async p =>
            {
                var res = await payroll.CalculatePayrollRunAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.payroll.calculated", "PayrollRun", res.Value!.Run.Id.ToString(), res.Value.Run, ct);
                return Results.Created($"/api/v1/hr/payroll/runs/{res.Value.Run.Id}", res.Value);
            }));

        hr.MapPost("/payroll/runs/{runId:guid}/approve-and-post", async (HttpContext http, Guid runId, HrPayrollService payroll, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.HrPayrollApprove, async p =>
            {
                var res = await payroll.ApproveAndPostPayrollRunAsync(p.TenantId, runId, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "hr.payroll.approved_and_posted", "PayrollRun", res.Value!.Run.Id.ToString(), res.Value.Run, ct);
                return Results.Ok(res.Value);
            }));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId))
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing permission '{permission}'.");
        return await action(principal);
    }

    private static IResult MapError(HttpContext http, string code, string message) => code switch
    {
        "NOT_FOUND" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "HR_SOD_VIOLATION" or "FORBIDDEN" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "HR_BELOW_MINIMUM_WAGE" or "HR_LEAVE_OVERLAP" or "HR_INSUFFICIENT_LEAVE_BALANCE"
            => Problem(http, StatusCodes.Status409Conflict, code, message),
        _ => Problem(http, StatusCodes.Status400BadRequest, code, message)
    };

    private static IResult Problem(HttpContext http, int status, string code, string detail) =>
        Results.Json(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status,
            detail,
            correlationId = http.TraceIdentifier
        }, statusCode: status, contentType: "application/problem+json");

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, CancellationToken ct) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action,
            entityType,
            entityId,
            null,
            System.Text.Json.JsonSerializer.Serialize(payload),
            null,
            ct);
}
