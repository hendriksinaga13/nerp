using NERP.Domain.Shared;
using NERP.Modules.Hr.Domain;

namespace NERP.Modules.Hr.Application;

public interface IHrRepository
{
    // Pillar 2: Multi-Territory
    Task<HrTerritoryRecord?> GetTerritoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<HrTerritoryRecord?> GetTerritoryByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<HrTerritoryRecord>> ListTerritoriesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveTerritoryAsync(HrTerritoryRecord territory, CancellationToken ct = default);

    Task<IReadOnlyList<TerritoryHolidayRecord>> ListTerritoryHolidaysAsync(Guid tenantId, Guid? territoryId, int? year, CancellationToken ct = default);
    Task SaveTerritoryHolidayAsync(TerritoryHolidayRecord holiday, CancellationToken ct = default);

    // Pillar 1: Core HRIS
    Task<DepartmentRecord?> GetDepartmentByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<DepartmentRecord?> GetDepartmentByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<DepartmentRecord>> ListDepartmentsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveDepartmentAsync(DepartmentRecord department, CancellationToken ct = default);

    Task<JobPositionRecord?> GetPositionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<JobPositionRecord?> GetPositionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<JobPositionRecord>> ListPositionsAsync(Guid tenantId, Guid? departmentId, CancellationToken ct = default);
    Task SavePositionAsync(JobPositionRecord position, CancellationToken ct = default);

    Task<EmployeeRecord?> GetEmployeeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<EmployeeRecord?> GetEmployeeByCodeAsync(Guid tenantId, string employeeCode, CancellationToken ct = default);
    Task<IReadOnlyList<EmployeeRecord>> ListEmployeesAsync(Guid tenantId, Guid? departmentId, Guid? territoryId, EmploymentStatus? status, CancellationToken ct = default);
    Task<int> CountActiveEmployeesInDepartmentAsync(Guid tenantId, Guid departmentId, CancellationToken ct = default);
    Task SaveEmployeeAsync(EmployeeRecord employee, CancellationToken ct = default);

    Task<IReadOnlyList<EmployeeAssignmentRecord>> ListEmployeeAssignmentsAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default);
    Task SaveEmployeeAssignmentAsync(EmployeeAssignmentRecord assignment, CancellationToken ct = default);

    // Pillar 3: Workforce Management (WFM)
    Task<HeadcountBudgetRecord?> GetHeadcountBudgetAsync(Guid tenantId, Guid departmentId, Guid territoryId, int fiscalYear, CancellationToken ct = default);
    Task<IReadOnlyList<HeadcountBudgetRecord>> ListHeadcountBudgetsAsync(Guid tenantId, int? fiscalYear, CancellationToken ct = default);
    Task SaveHeadcountBudgetAsync(HeadcountBudgetRecord budget, CancellationToken ct = default);

    Task<WorkShiftRecord?> GetWorkShiftByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<WorkShiftRecord?> GetWorkShiftByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<WorkShiftRecord>> ListWorkShiftsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveWorkShiftAsync(WorkShiftRecord shift, CancellationToken ct = default);

    Task<ShiftRosterRecord?> GetShiftRosterByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<ShiftRosterRecord?> GetShiftRosterByEmployeeDateAsync(Guid tenantId, Guid employeeId, DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<ShiftRosterRecord>> ListShiftRostersAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default);
    Task SaveShiftRosterAsync(ShiftRosterRecord roster, CancellationToken ct = default);

    // Pillar 4: Time & Attendance
    Task<AttendanceRecord?> GetAttendanceByEmployeeDateAsync(Guid tenantId, Guid employeeId, DateOnly workDate, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceRecord>> ListAttendanceAsync(Guid tenantId, Guid? employeeId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default);
    Task SaveAttendanceAsync(AttendanceRecord attendance, CancellationToken ct = default);

    Task<OvertimeRequestRecord?> GetOvertimeRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<OvertimeRequestRecord>> ListOvertimeRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default);
    Task SaveOvertimeRequestAsync(OvertimeRequestRecord request, CancellationToken ct = default);

    // Pillar 5: Absence & Leave Management
    Task<LeaveTypeRecord?> GetLeaveTypeByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<LeaveTypeRecord?> GetLeaveTypeByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveTypeRecord>> ListLeaveTypesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveLeaveTypeAsync(LeaveTypeRecord leaveType, CancellationToken ct = default);

    Task<LeaveBalanceRecord?> GetLeaveBalanceAsync(Guid tenantId, Guid employeeId, Guid leaveTypeId, int year, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveBalanceRecord>> ListLeaveBalancesAsync(Guid tenantId, Guid? employeeId, int? year, CancellationToken ct = default);
    Task SaveLeaveBalanceAsync(LeaveBalanceRecord balance, CancellationToken ct = default);

    Task<LeaveRequestRecord?> GetLeaveRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveRequestRecord>> ListLeaveRequestsAsync(Guid tenantId, Guid? employeeId, HrApprovalStatus? status, CancellationToken ct = default);
    Task<bool> HasOverlappingLeaveAsync(Guid tenantId, Guid employeeId, DateOnly startDate, DateOnly endDate, Guid? excludeRequestId = null, CancellationToken ct = default);
    Task SaveLeaveRequestAsync(LeaveRequestRecord request, CancellationToken ct = default);

    // Pillar 6: Benefits Administration
    Task<BenefitPlanRecord?> GetBenefitPlanByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<BenefitPlanRecord?> GetBenefitPlanByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<BenefitPlanRecord>> ListBenefitPlansAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveBenefitPlanAsync(BenefitPlanRecord plan, CancellationToken ct = default);

    Task<IReadOnlyList<EmployeeBenefitEnrollmentRecord>> ListBenefitEnrollmentsAsync(Guid tenantId, Guid? employeeId, bool activeOnly = false, CancellationToken ct = default);
    Task SaveBenefitEnrollmentAsync(EmployeeBenefitEnrollmentRecord enrollment, CancellationToken ct = default);

    // Pillar 7: Multi-Territory Payroll
    Task<PayrollPolicyRecord?> GetPayrollPolicyByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<PayrollPolicyRecord?> GetPayrollPolicyByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<PayrollPolicyRecord>> ListPayrollPoliciesAsync(Guid tenantId, Guid? territoryId, CancellationToken ct = default);
    Task SavePayrollPolicyAsync(PayrollPolicyRecord policy, CancellationToken ct = default);

    Task<IReadOnlyList<Pph21TerBracketRecord>> ListPph21TerBracketsAsync(Guid tenantId, CancellationToken ct = default);
    Task SavePph21TerBracketAsync(Pph21TerBracketRecord bracket, CancellationToken ct = default);

    Task<PayrollRunRecord?> GetPayrollRunByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<PayrollRunRecord?> GetPayrollRunByScopeAsync(Guid tenantId, Guid legalEntityId, Guid territoryId, string periodCode, CancellationToken ct = default);
    Task<IReadOnlyList<PayrollRunRecord>> ListPayrollRunsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default);
    Task SavePayrollRunAsync(PayrollRunRecord run, CancellationToken ct = default);

    Task<IReadOnlyList<PayrollItemRecord>> ListPayrollItemsAsync(Guid tenantId, Guid payrollRunId, CancellationToken ct = default);
    Task AddPayrollItemsAsync(IReadOnlyList<PayrollItemRecord> items, CancellationToken ct = default);

    // Pillar 8: Recruitment (ATS)
    Task<JobRequisitionRecord?> GetJobRequisitionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<JobRequisitionRecord?> GetJobRequisitionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<JobRequisitionRecord>> ListJobRequisitionsAsync(Guid tenantId, Guid? departmentId, RequisitionStatus? status, CancellationToken ct = default);
    Task SaveJobRequisitionAsync(JobRequisitionRecord req, CancellationToken ct = default);

    Task<CandidateRecord?> GetCandidateByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<CandidateRecord>> ListCandidatesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveCandidateAsync(CandidateRecord candidate, CancellationToken ct = default);

    Task<JobApplicationRecord?> GetJobApplicationByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<JobApplicationRecord>> ListJobApplicationsAsync(Guid tenantId, Guid? requisitionId, CancellationToken ct = default);
    Task SaveJobApplicationAsync(JobApplicationRecord app, CancellationToken ct = default);

    // Pillar 9: Onboarding & Offboarding
    Task<LifecycleTemplateRecord?> GetLifecycleTemplateByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<LifecycleTemplateRecord>> ListLifecycleTemplatesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveLifecycleTemplateAsync(LifecycleTemplateRecord template, CancellationToken ct = default);

    Task<LifecycleCaseRecord?> GetLifecycleCaseByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<LifecycleCaseRecord>> ListLifecycleCasesAsync(Guid tenantId, Guid? employeeId, LifecycleCaseType? caseType, CancellationToken ct = default);
    Task SaveLifecycleCaseAsync(LifecycleCaseRecord lifecycleCase, CancellationToken ct = default);

    Task<IReadOnlyList<LifecycleTaskRecord>> ListLifecycleTasksAsync(Guid tenantId, Guid caseId, CancellationToken ct = default);
    Task SaveLifecycleTaskAsync(LifecycleTaskRecord task, CancellationToken ct = default);

    // Pillar 10: Performance Management
    Task<PerformanceCycleRecord?> GetPerformanceCycleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<PerformanceCycleRecord?> GetPerformanceCycleByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceCycleRecord>> ListPerformanceCyclesAsync(Guid tenantId, CancellationToken ct = default);
    Task SavePerformanceCycleAsync(PerformanceCycleRecord cycle, CancellationToken ct = default);

    Task<PerformanceReviewRecord?> GetPerformanceReviewByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceReviewRecord>> ListPerformanceReviewsAsync(Guid tenantId, Guid? cycleId, Guid? employeeId, CancellationToken ct = default);
    Task SavePerformanceReviewAsync(PerformanceReviewRecord review, CancellationToken ct = default);

    // Pillar 11: Learning & Development (LMS)
    Task<TrainingCourseRecord?> GetTrainingCourseByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<TrainingCourseRecord?> GetTrainingCourseByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<TrainingCourseRecord>> ListTrainingCoursesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveTrainingCourseAsync(TrainingCourseRecord course, CancellationToken ct = default);

    Task<TrainingEnrollmentRecord?> GetTrainingEnrollmentByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<TrainingEnrollmentRecord>> ListTrainingEnrollmentsAsync(Guid tenantId, Guid? courseId, Guid? employeeId, CancellationToken ct = default);
    Task SaveTrainingEnrollmentAsync(TrainingEnrollmentRecord enrollment, CancellationToken ct = default);

    // Pillar 12: Talent Management
    Task<IReadOnlyList<EmployeeSkillRecord>> ListEmployeeSkillsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default);
    Task SaveEmployeeSkillAsync(EmployeeSkillRecord skill, CancellationToken ct = default);

    Task<TalentProfileRecord?> GetTalentProfileByEmployeeAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default);
    Task<IReadOnlyList<TalentProfileRecord>> ListTalentProfilesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveTalentProfileAsync(TalentProfileRecord profile, CancellationToken ct = default);

    // Pillar 13: Succession Planning
    Task<KeyPositionPlanRecord?> GetKeyPositionPlanByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<KeyPositionPlanRecord>> ListKeyPositionPlansAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveKeyPositionPlanAsync(KeyPositionPlanRecord plan, CancellationToken ct = default);

    Task<IReadOnlyList<SuccessionCandidateRecord>> ListSuccessionCandidatesAsync(Guid tenantId, Guid? keyPositionPlanId, CancellationToken ct = default);
    Task SaveSuccessionCandidateAsync(SuccessionCandidateRecord candidate, CancellationToken ct = default);

    // Pillar 14: Employee Wellness
    Task<WellnessProgramRecord?> GetWellnessProgramByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<WellnessProgramRecord>> ListWellnessProgramsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveWellnessProgramAsync(WellnessProgramRecord program, CancellationToken ct = default);

    Task<IReadOnlyList<WellnessCheckupRecord>> ListWellnessCheckupsAsync(Guid tenantId, Guid? employeeId, CancellationToken ct = default);
    Task SaveWellnessCheckupAsync(WellnessCheckupRecord checkup, CancellationToken ct = default);

    Task<IReadOnlyList<WellnessPulseResponseRecord>> ListWellnessPulseResponsesAsync(Guid tenantId, string? surveyPeriod, CancellationToken ct = default);
    Task SaveWellnessPulseResponseAsync(WellnessPulseResponseRecord response, CancellationToken ct = default);

    // Pillar 15: HR Analytics & Compliance
    Task<IReadOnlyList<HrAnalyticsSnapshotRecord>> ListHrAnalyticsSnapshotsAsync(Guid tenantId, string? periodCode, CancellationToken ct = default);
    Task SaveHrAnalyticsSnapshotAsync(HrAnalyticsSnapshotRecord snapshot, CancellationToken ct = default);

    Task AddOutboxAsync(OutboxMessage message, CancellationToken ct = default);
}

public sealed record HrGlLineInput(
    string AccountCode,
    string Description,
    decimal Debit,
    decimal Credit);

public sealed record HrGlPostingRequest(
    Guid TenantId,
    Guid LegalEntityId,
    DateOnly PostingDate,
    string ReferenceNo,
    string Description,
    string CurrencyCode,
    string IdempotencyKey,
    string PostedBy,
    IReadOnlyList<HrGlLineInput> Lines);

/// <summary>
/// Decoupled port for posting balanced payroll GL journals into NERP.Modules.Finance (ARCH-013).
/// Bridged in NERP.Api/Adapters/HrPortsAdapter.cs.
/// </summary>
public interface IHrFinancePostingPort
{
    Task<Result<Guid>> PostBalancedPayrollJournalAsync(HrGlPostingRequest request, CancellationToken ct = default);
}

/// <summary>
/// Decoupled port for revoking employee IAM sessions & devices on offboarding completion (ARCH-013).
/// Bridged in NERP.Api/Adapters/HrPortsAdapter.cs.
/// </summary>
public interface IHrIdentityRevocationPort
{
    Task<Result<int>> RevokeAllUserAccessAsync(Guid tenantId, Guid userId, string reason, string revokedBy, CancellationToken ct = default);
}
