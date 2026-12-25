using NERP.Domain.Shared;

namespace NERP.Modules.Finance.Domain;

public enum AccountType
{
    Asset,
    Liability,
    Equity,
    Revenue,
    Expense
}

public enum FiscalPeriodStatus
{
    Open,
    Closed,
    Locked
}

public enum SubledgerKind
{
    ArInvoice,
    ApBill
}

public sealed record AccountRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string Code,
    string Name,
    AccountType AccountType,
    Guid? ParentAccountId,
    bool IsPostable,
    bool IsActive,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record CostCenterRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string Code,
    string Name,
    bool IsActive) : ITenantScoped;

public sealed record FiscalPeriodRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string Code,
    DateTimeOffset StartDateUtc,
    DateTimeOffset EndDateUtc,
    FiscalPeriodStatus Status,
    string? ReopenReason,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record JournalLineRecord(
    Guid Id,
    Guid AccountId,
    Guid? BranchId,
    Guid? CostCenterId,
    decimal DebitAmount,
    decimal CreditAmount,
    string? Memo);

public sealed record JournalEntryRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid FiscalPeriodId,
    string JournalNumber,
    DateTimeOffset PostingDateUtc,
    string CurrencyCode,
    string Description,
    string SourceDocType,
    string SourceDocId,
    Guid? ReversesJournalId,
    string IdempotencyKey,
    string CorrelationId,
    IReadOnlyList<JournalLineRecord> Lines,
    string PostedBy,
    DateTimeOffset PostedAtUtc) : ITenantScoped;

public sealed record CashBankAccountRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid GlAccountId,
    string Code,
    string Name,
    string CurrencyCode,
    decimal CurrentBalance,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record SubledgerDocumentRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    SubledgerKind Kind,
    Guid PartyId,
    Guid ControlAccountId,
    string SourceDocNo,
    string CurrencyCode,
    decimal TotalAmount,
    decimal SettledAmount,
    Guid JournalEntryId,
    DateTimeOffset PostedAtUtc,
    long Version,
    DateOnly? DueDate = null) : ITenantScoped, IOptimisticConcurrency
{
    public decimal OpenAmount => TotalAmount - SettledAmount;
}

public sealed record SubledgerSettlementRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid SubledgerDocumentId,
    Guid CashBankAccountId,
    decimal Amount,
    Guid JournalEntryId,
    string IdempotencyKey,
    string SettledBy,
    DateTimeOffset SettledAtUtc) : ITenantScoped;

public sealed record SubledgerReconciliationReport(
    Guid TenantId,
    Guid LegalEntityId,
    SubledgerKind Kind,
    Guid ControlAccountId,
    decimal SubledgerOpenTotal,
    decimal GlControlBalance,
    bool IsReconciled,
    DateTimeOffset CheckedAtUtc);

public sealed record TrialBalanceLine(Guid AccountId, string AccountCode, string AccountName, AccountType AccountType, decimal TotalDebit, decimal TotalCredit, decimal NetBalance);

public sealed record TrialBalanceReport(
    Guid TenantId,
    Guid LegalEntityId,
    DateTimeOffset AsOfUtc,
    IReadOnlyList<TrialBalanceLine> Lines,
    decimal TotalDebit,
    decimal TotalCredit,
    bool IsBalanced);

public sealed record ProfitAndLossReport(
    Guid TenantId,
    Guid LegalEntityId,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    decimal TotalRevenue,
    decimal TotalExpense,
    decimal NetIncome);

public sealed record BalanceSheetReport(
    Guid TenantId,
    Guid LegalEntityId,
    DateTimeOffset AsOfUtc,
    decimal TotalAssets,
    decimal TotalLiabilities,
    decimal TotalEquity,
    decimal CurrentNetIncome,
    bool IsBalanced);
