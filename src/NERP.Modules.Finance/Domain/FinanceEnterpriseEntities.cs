using NERP.Domain.Shared;

namespace NERP.Modules.Finance.Domain;

// =========================================================================
// Wave FIN-1: Multi-Currency, FX Revaluation (PSAK 10), Aging & Cash Flow (PSAK 2)
// =========================================================================
public enum ExchangeRateType { BiMid = 1, TaxKmk = 2, Spot = 3 }

public sealed record ExchangeRateRecord(
    Guid Id,
    Guid TenantId,
    string FromCurrency,
    string ToCurrency,
    ExchangeRateType RateType,
    DateOnly EffectiveDate,
    decimal Rate,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record FxRevaluationRunRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid FiscalPeriodId,
    string TargetCurrency,
    decimal ClosingRate,
    decimal TotalUnrealizedGainLoss,
    Guid? JournalEntryId,
    string ExecutedBy,
    DateTimeOffset ExecutedAtUtc) : ITenantScoped;

public sealed record AgingBucketDto(
    Guid SubledgerDocumentId,
    string SourceDocNo,
    Guid PartyId,
    string CurrencyCode,
    DateOnly DueDate,
    int DaysPastDue,
    string Bucket,
    decimal OpenAmount);

public sealed record SubledgerAgingReport(
    Guid TenantId,
    Guid LegalEntityId,
    SubledgerKind Kind,
    DateOnly AsOfDate,
    decimal CurrentAmount,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90Days,
    decimal TotalOpenAmount,
    IReadOnlyList<AgingBucketDto> Details);

public sealed record CashFlowStatementReport(
    Guid TenantId,
    Guid LegalEntityId,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    decimal OperatingCashFlow,
    decimal InvestingCashFlow,
    decimal FinancingCashFlow,
    decimal NetCashChange,
    decimal EndingCashBalance);

// =========================================================================
// Wave FIN-2: Treasury — Bank Reconciliation, Cash Transfers & Petty Cash SoD
// =========================================================================
public enum BankStatementStatus { Imported = 1, Reconciled = 2 }
public enum BankLineMatchStatus { Unmatched = 1, Matched = 2, Reconciled = 3 }
public enum CashTransferStatus { Posted = 1, Reversed = 2 }
public enum PettyCashStatus { Draft = 1, Approved = 2, Posted = 3, Rejected = 4 }

public sealed record BankStatementRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid CashBankAccountId,
    string StatementNo,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal OpeningBalance,
    decimal ClosingBalance,
    BankStatementStatus Status,
    DateTimeOffset ImportedAtUtc) : ITenantScoped;

public sealed record BankStatementLineRecord(
    Guid Id,
    Guid TenantId,
    Guid BankStatementId,
    DateOnly ValueDate,
    string ReferenceNo,
    string Description,
    decimal Amount,
    BankLineMatchStatus MatchStatus,
    Guid? MatchedJournalLineId) : ITenantScoped;

public sealed record CashTransferRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string TransferNo,
    Guid FromCashBankId,
    Guid ToCashBankId,
    decimal SourceAmount,
    decimal TargetAmount,
    decimal FxRate,
    Guid JournalEntryId,
    CashTransferStatus Status,
    string IdempotencyKey,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record PettyCashVoucherRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid CashBankAccountId,
    Guid ExpenseAccountId,
    Guid? CostCenterId,
    string VoucherNo,
    DateOnly VoucherDate,
    decimal Amount,
    string Description,
    PettyCashStatus Status,
    Guid? JournalEntryId,
    string RequestedBy,
    string? ApprovedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

// =========================================================================
// Wave FIN-3: Fixed Assets (PSAK 16), Budgeting & Period/Year-End Closing
// =========================================================================
public enum DepreciationMethod { StraightLine = 1, DecliningBalance = 2 }
public enum FixedAssetStatus { Active = 1, FullyDepreciated = 2, Disposed = 3 }
public enum DepreciationScheduleStatus { Scheduled = 1, Posted = 2 }
public enum BudgetStatus { Draft = 1, Approved = 2, Locked = 3 }

public sealed record AssetCategoryRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string Code,
    string Name,
    DepreciationMethod DepreciationMethod,
    int UsefulLifeMonths,
    Guid AssetAccountId,
    Guid AccumDeprAccountId,
    Guid DeprExpenseAccountId) : ITenantScoped;

public sealed record FixedAssetRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid CategoryId,
    Guid? BranchId,
    Guid? CostCenterId,
    string AssetCode,
    string Name,
    DateOnly AcquisitionDate,
    decimal AcquisitionCost,
    decimal SalvageValue,
    decimal AccumulatedDepreciation,
    FixedAssetStatus Status,
    long Version) : ITenantScoped, IOptimisticConcurrency
{
    public decimal NetBookValue => AcquisitionCost - AccumulatedDepreciation;
}

public sealed record AssetDepreciationScheduleRecord(
    Guid Id,
    Guid TenantId,
    Guid FixedAssetId,
    Guid FiscalPeriodId,
    decimal DepreciationAmount,
    decimal EndingBookValue,
    DepreciationScheduleStatus Status,
    Guid? JournalEntryId,
    DateTimeOffset PostedAtUtc) : ITenantScoped;

public sealed record BudgetRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    int FiscalYear,
    string Code,
    string Name,
    BudgetStatus Status,
    string CreatedBy,
    string? ApprovedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record BudgetLineRecord(
    Guid Id,
    Guid TenantId,
    Guid BudgetId,
    Guid AccountId,
    Guid? CostCenterId,
    Guid FiscalPeriodId,
    Guid? BranchId,
    decimal BudgetAmount,
    decimal EncumberedAmount,
    decimal ActualAmount) : ITenantScoped;

public sealed record BudgetVsActualLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    Guid FiscalPeriodId,
    Guid? CostCenterId,
    decimal BudgetAmount,
    decimal ActualAmount,
    decimal VarianceAmount,
    decimal UtilizationPercent);

public sealed record BudgetVsActualReport(
    Guid TenantId,
    Guid LegalEntityId,
    Guid BudgetId,
    int FiscalYear,
    decimal TotalBudget,
    decimal TotalActual,
    decimal TotalVariance,
    IReadOnlyList<BudgetVsActualLineDto> Lines);

public sealed record PeriodClosingChecklistRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid FiscalPeriodId,
    bool SubledgerReconciled,
    bool BankReconciled,
    bool DepreciationPosted,
    bool FxRevalued,
    Guid? ClosingJournalEntryId,
    string FinancialStatementSha256,
    string ClosedBy,
    DateTimeOffset ClosedAtUtc) : ITenantScoped;
