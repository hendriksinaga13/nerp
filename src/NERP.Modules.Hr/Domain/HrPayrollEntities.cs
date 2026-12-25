using NERP.Domain.Shared;

namespace NERP.Modules.Hr.Domain;

public enum BenefitPlanType
{
    Health = 1,
    Dental = 2,
    Life = 3,
    Pension = 4,
    Transport = 5,
    Meal = 6,
    Other = 7
}

public enum PayrollRunStatus
{
    Draft = 1,
    Calculated = 2,
    ApprovedAndPosted = 3,
    Cancelled = 4
}

// =========================================================================
// Pillar 6: Benefits Administration
// =========================================================================
public sealed record BenefitPlanRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    BenefitPlanType PlanType,
    decimal EmployerMonthlyContribution,
    decimal EmployeeMonthlyContribution,
    bool IsTaxable,
    string CurrencyCode,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record EmployeeBenefitEnrollmentRecord(
    Guid Id,
    Guid TenantId,
    Guid EmployeeId,
    Guid BenefitPlanId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    int DependentCount,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

// =========================================================================
// Pillar 7: Multi-Territory Payroll & Statutory Compliance
// =========================================================================
public sealed record PayrollPolicyRecord(
    Guid Id,
    Guid TenantId,
    Guid TerritoryId,
    string Code,
    string Name,
    decimal BpjsKesEmployerRate,
    decimal BpjsKesEmployeeRate,
    decimal BpjsKesSalaryCap,
    decimal BpjsJhtEmployerRate,
    decimal BpjsJhtEmployeeRate,
    decimal BpjsJpEmployerRate,
    decimal BpjsJpEmployeeRate,
    decimal BpjsJpSalaryCap,
    decimal BpjsJkkEmployerRate,
    decimal BpjsJkmEmployerRate,
    decimal OvertimeFirstHourMultiplier,
    decimal OvertimeSubsequentMultiplier,
    bool EnablePph21Ter,
    string SalaryExpenseAccountCode,
    string BpjsCompanyExpenseAccountCode,
    string Pph21PayableAccountCode,
    string BpjsPayableAccountCode,
    string NetSalaryPayableAccountCode,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record Pph21TerBracketRecord(
    Guid Id,
    Guid TenantId,
    string TerCategory,
    decimal MinGrossMonthly,
    decimal? MaxGrossMonthly,
    decimal TaxRatePercent,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record PayrollRunRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid TerritoryId,
    Guid PolicyId,
    string PeriodCode,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string CurrencyCode,
    PayrollRunStatus Status,
    int EmployeeCount,
    decimal TotalGrossPay,
    decimal TotalOvertimePay,
    decimal TotalBenefitEmployer,
    decimal TotalBenefitEmployee,
    decimal TotalBpjsEmployer,
    decimal TotalBpjsEmployee,
    decimal TotalPph21Tax,
    decimal TotalNetPay,
    Guid? FinanceJournalEntryId,
    string CalculatedBy,
    DateTimeOffset CalculatedAtUtc,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc) : ITenantScoped;

public sealed record PayrollItemRecord(
    Guid Id,
    Guid TenantId,
    Guid PayrollRunId,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    PtkpStatus PtkpStatus,
    decimal BaseSalary,
    decimal OvertimeHours,
    decimal OvertimePay,
    decimal UnpaidLeaveDays,
    decimal UnpaidLeaveDeduction,
    decimal TaxableBenefits,
    decimal NonTaxableBenefits,
    decimal GrossPay,
    decimal BpjsKesEmployer,
    decimal BpjsKesEmployee,
    decimal BpjsTkEmployer,
    decimal BpjsTkEmployee,
    decimal BenefitEmployer,
    decimal BenefitEmployee,
    string Pph21TerCategory,
    decimal Pph21TerRatePercent,
    decimal Pph21Tax,
    decimal TotalDeductions,
    decimal NetTakeHomePay,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;
