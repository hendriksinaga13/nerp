namespace NERP.Modules.ComplianceAndPromotions.Domain;

public enum TaxRuleType
{
    PpnStandard,
    PpnDppNilaiLain,
    Pph22,
    Pph23
}

public enum TaxInvoiceStatus
{
    Draft,
    Issued,
    Cancelled
}

public enum PromotionType
{
    Percentage,
    FixedAmount,
    BuyXGetY
}

public sealed record TaxRule(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    TaxRuleType TaxType,
    decimal RatePercent,
    decimal DppFactorNumerator,
    decimal DppFactorDenominator,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    bool IsActive);

public sealed record TaxCalculationResult(
    string PpnRuleCode,
    decimal TaxBaseAmount,
    decimal DppNilaiLainAmount,
    decimal PpnRatePercent,
    decimal PpnAmount,
    string? PphRuleCode,
    decimal PphAmount,
    decimal NetPayableAmount);

public sealed record TaxInvoice(
    Guid Id,
    Guid TenantId,
    string NsfpNumber,
    string SourceInvoiceNumber,
    string SellerNpwp,
    string BuyerNpwp,
    string BuyerName,
    DateTimeOffset TransactionDateUtc,
    string CurrencyCode,
    decimal TaxBaseAmount,
    decimal DppNilaiLainAmount,
    decimal PpnRatePercent,
    decimal PpnAmount,
    string? PphCode,
    decimal PphAmount,
    decimal TotalPayableAmount,
    TaxInvoiceStatus Status,
    DateTimeOffset CreatedAtUtc);

public sealed record PromotionRule(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    PromotionType PromoType,
    int Priority,
    bool IsStackable,
    decimal DiscountValue,
    int BuyQuantity,
    int FreeQuantity,
    decimal MinOrderAmount,
    decimal BudgetCap,
    decimal BudgetUsed,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset EffectiveToUtc,
    bool IsActive);

public sealed record PromotionEvaluationItem(
    string PromotionCode,
    string PromotionName,
    PromotionType PromoType,
    decimal DiscountAmount,
    int FreeUnitsAwarded,
    bool Applied,
    string Reason);

public sealed record PromotionEvaluationResult(
    decimal GrossAmount,
    decimal TotalDiscountAmount,
    decimal NetAmount,
    int TotalFreeUnits,
    IReadOnlyList<PromotionEvaluationItem> Breakdown);
