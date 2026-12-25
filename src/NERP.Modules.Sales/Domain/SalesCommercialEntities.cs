using NERP.Domain.Shared;

namespace NERP.Modules.Sales.Domain;

// =========================================================================
// 6 Commercial Orchestration Entities in Schema sales.* (ADR-033 / NERP-SPI-BRS-001)
// =========================================================================
public sealed record SalesCartRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid BranchId,
    Guid? CustomerId,
    string SalesChannel,
    string CurrencyCode,
    Guid? ContractId,
    DateTimeOffset TransactionAt,
    int CartRevision,
    string Status,
    Guid? LastEvaluationId,
    int? LastEvaluatedRevision,
    string? LastInputHash,
    string? LastResultHash,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped, IOptimisticConcurrency;

public sealed record SalesCartLineRecord(
    Guid Id,
    Guid TenantId,
    Guid CartId,
    int LineNo,
    Guid ProductId,
    Guid UomId,
    decimal Quantity,
    decimal? OverrideUnitPrice,
    string? Notes) : ITenantScoped;

public sealed record SalesCommercialSnapshotRecord(
    Guid Id,
    Guid TenantId,
    Guid CartId,
    string DocumentType,
    Guid DocumentId,
    string DocumentStatus,
    int CartRevision,
    string IdempotencyKey,
    string InputHash,
    string ResultHash,
    string CurrencyCode,
    decimal GrossSubtotal,
    decimal TotalDiscount,
    decimal TaxableBase,
    decimal TotalTax,
    decimal NetPayable,
    decimal TotalBonusQty,
    bool IsLocked,
    DateTimeOffset? LockedAtUtc,
    string TraceJson,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record SalesCommercialSnapshotLineRecord(
    Guid Id,
    Guid TenantId,
    Guid SnapshotId,
    int LineNo,
    Guid ProductId,
    Guid UomId,
    decimal Quantity,
    decimal ConversionFactor,
    decimal BaseUnitPrice,
    string PriceSourceType,
    Guid? PriceListId,
    int? PriceListVersionNo,
    decimal GrossAmount,
    decimal AllocatedDiscount,
    decimal NetBeforeTax,
    decimal TaxRatePercent,
    decimal TaxAmount,
    decimal LineNetPayable,
    decimal BonusQty,
    Guid? RewardProductId,
    string AppliedPromoCodes) : ITenantScoped;

public sealed record SalesCommercialOverrideRecord(
    Guid Id,
    Guid TenantId,
    Guid SnapshotId,
    int LineNo,
    string OverrideType,
    decimal OriginalAmount,
    decimal RequestedAmount,
    string ReasonCode,
    string? Comment,
    string Status,
    string RequestedBy,
    string? ReviewedBy,
    DateTimeOffset DecidedAtUtc) : ITenantScoped;

public sealed record SalesReturnCommercialLinkRecord(
    Guid Id,
    Guid TenantId,
    Guid ReturnDocumentId,
    Guid OriginalSnapshotId,
    int OriginalLineNo,
    decimal ReturnedQty,
    decimal ProportionalDiscountReversal,
    decimal ProportionalTaxReversal,
    decimal ProportionalNetCredit,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

// =========================================================================
// Strict Read-Only Domain Ports (Sales NEVER duplicates Pricing/Promo/Tax)
// =========================================================================
public sealed record SalesResolvedLinePrice(
    decimal UnitPrice,
    decimal ConversionFactor,
    string SourceType,
    Guid? PriceListId,
    int? PriceListVersionNo,
    bool IsTaxInclusive);

public sealed record SalesPromoCartLineInput(int LineNo, Guid ProductId, Guid UomId, decimal Quantity, decimal UnitPrice);
public sealed record SalesPromoLineAllocation(int LineNo, decimal AllocatedDiscount, decimal BonusQty, Guid? RewardProductId, IReadOnlyList<string> AppliedPromoCodes);
public sealed record SalesPromoCartOutcome(decimal TotalDiscount, decimal TotalBonusQty, IReadOnlyList<SalesPromoLineAllocation> Allocations, string TraceJson);
public sealed record SalesTaxLineOutcome(decimal TaxRatePercent, decimal TaxAmount);

public interface ISalesPricingPort
{
    Task<Result<SalesResolvedLinePrice>> EvaluateLinePriceAsync(
        Guid tenantId, Guid legalEntityId, Guid branchId, Guid? customerId, Guid productId, Guid uomId,
        decimal quantity, string currencyCode, DateTimeOffset transactionAt, string salesChannel, Guid? contractId,
        string actor, string? correlationId, CancellationToken ct = default);
}

public interface ISalesPromotionPort
{
    Task<Result<SalesPromoCartOutcome>> EvaluateCartPromotionsAsync(
        Guid tenantId, Guid legalEntityId, Guid branchId, Guid? customerId, string salesChannel, string currencyCode,
        DateTimeOffset transactionAt, IReadOnlyList<SalesPromoCartLineInput> lines,
        string actor, string? correlationId, bool persistAudit, CancellationToken ct = default);
}

public interface ISalesTaxPort
{
    Task<Result<SalesTaxLineOutcome>> CalculateLineTaxAsync(
        Guid tenantId, decimal taxableBase, bool isTaxInclusive, DateTimeOffset transactionAt, CancellationToken ct = default);
}

// =========================================================================
// Commercial Cart Evaluation & Snapshot DTOs
// =========================================================================
public sealed record SalesCartLineEvaluationDto(
    int LineNo,
    Guid ProductId,
    Guid UomId,
    decimal Quantity,
    decimal ConversionFactor,
    decimal BaseUnitPrice,
    string PriceSourceType,
    Guid? PriceListId,
    int? PriceListVersionNo,
    decimal GrossAmount,
    decimal AllocatedDiscount,
    decimal NetBeforeTax,
    decimal TaxRatePercent,
    decimal TaxAmount,
    decimal LineNetPayable,
    decimal BonusQty,
    Guid? RewardProductId,
    IReadOnlyList<string> AppliedPromoCodes);

public sealed record SalesCartEvaluationDto(
    Guid EvaluationId,
    Guid CartId,
    int CartRevision,
    string CurrencyCode,
    string InputHash,
    string ResultHash,
    decimal GrossSubtotal,
    decimal TotalDiscount,
    decimal TaxableBase,
    decimal TotalTax,
    decimal NetPayable,
    decimal TotalBonusQty,
    IReadOnlyList<SalesCartLineEvaluationDto> Lines,
    string TraceJson);

public sealed record SalesSnapshotDetailDto(
    SalesCommercialSnapshotRecord Snapshot,
    IReadOnlyList<SalesCommercialSnapshotLineRecord> Lines);
