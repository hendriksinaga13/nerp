using NERP.Domain.Shared;

namespace NERP.Modules.Pricing.Domain;

// =========================================================================
// 14 Relational Entities in Schema pricing.* (ADR-031)
// =========================================================================
public sealed record PricingPriceListRecord(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string Code,
    string Name,
    string CurrencyCode,
    bool IsTaxInclusive,
    string Status,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped, IOptimisticConcurrency;

public sealed record PricingPriceListVersionRecord(
    Guid Id,
    Guid TenantId,
    Guid PriceListId,
    int VersionNo,
    string Status,
    DateTimeOffset? PublishedAtUtc,
    string? PublishedBy,
    string? ContentHash,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record PricingPriceListLineRecord(
    Guid Id,
    Guid TenantId,
    Guid VersionId,
    Guid ProductId,
    Guid UomId,
    decimal UnitPrice,
    decimal MinQty,
    decimal? MaxQty,
    string LineStatus) : ITenantScoped;

public sealed record PricingAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid PriceListId,
    string ScopeType,
    Guid? ScopeId,
    int Priority,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    string Status) : ITenantScoped;

public sealed record CustomerContractPriceRecord(
    Guid Id,
    Guid TenantId,
    Guid ContractId,
    Guid CustomerId,
    Guid ProductId,
    Guid UomId,
    string CurrencyCode,
    decimal UnitPrice,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    string Status,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record PricingPolicyRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    int VersionNo,
    string Status,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    DateTimeOffset? PublishedAtUtc,
    string? PublishedBy) : ITenantScoped;

public sealed record PricingPolicyRuleRecord(
    Guid Id,
    Guid TenantId,
    Guid PolicyId,
    string RuleCode,
    int Priority,
    string ConditionType,
    string ActionType,
    string ConfigJson) : ITenantScoped;

public sealed record RoundingPolicyRecord(
    Guid Id,
    Guid TenantId,
    string CurrencyCode,
    int Scale,
    string RoundingMode,
    string Scope,
    bool IsActive) : ITenantScoped;

public sealed record PricingPublicationRecord(
    Guid Id,
    Guid TenantId,
    string AggregateType,
    Guid AggregateId,
    Guid VersionId,
    string ContentHash,
    DateTimeOffset PublishedAtUtc,
    string ActorId) : ITenantScoped;

public sealed record PricingEvaluationRecord(
    Guid Id,
    Guid TenantId,
    string ContextHash,
    Guid? PolicyVersionId,
    string ResultStatus,
    string? ErrorCode,
    string CurrencyCode,
    decimal? UnitPrice,
    decimal? NetAmount,
    string? CorrelationId,
    DateTimeOffset EvaluatedAtUtc,
    string EvaluatedBy) : ITenantScoped;

public sealed record PricingEvaluationCandidateRecord(
    Guid Id,
    Guid TenantId,
    Guid EvaluationId,
    string SourceType,
    Guid SourceId,
    decimal CandidatePrice,
    int Priority,
    string Decision,
    string ReasonCode) : ITenantScoped;

public sealed record OfflineRulePackageRecord(
    Guid Id,
    Guid TenantId,
    string Version,
    string SchemaVersion,
    DateTimeOffset ValidFromUtc,
    DateTimeOffset ValidToUtc,
    string ContentHash,
    string SignatureRef,
    string PayloadJson,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record OfflinePackageAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid PackageId,
    string ScopeType,
    Guid ScopeId,
    DateTimeOffset AssignedAtUtc,
    string AssignedBy) : ITenantScoped;

public sealed record PricingRuleCompatibilityRecord(
    Guid Id,
    Guid TenantId,
    string RuleType,
    string RuleVersion,
    bool OfflineSupported,
    string? LimitationCode) : ITenantScoped;

// =========================================================================
// Deterministic Evaluator Contracts & Read-Only MasterData Port
// =========================================================================
public sealed record PricingProductSnapshot(Guid ProductId, Guid BaseUomId, bool IsSellable, decimal RequestedToBaseFactor);
public sealed record PricingCustomerSnapshot(Guid CustomerId, Guid? CustomerGroupId, Guid? CustomerChannelId);

public interface IPricingMasterDataPort
{
    Task<PricingProductSnapshot?> ResolveProductAndUomAsync(Guid tenantId, Guid productId, Guid requestedUomId, CancellationToken ct = default);
    Task<PricingCustomerSnapshot?> ResolveCustomerContextAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
}

public sealed record PricingEvaluateRequest(
    Guid LegalEntityId,
    Guid BranchId,
    Guid? CustomerId,
    Guid ProductId,
    Guid UomId,
    decimal Quantity,
    string CurrencyCode,
    DateTimeOffset TransactionAt,
    string SalesChannel = "DESKTOP",
    Guid? ContractId = null);

public sealed record PricingPriceBreakdownDto(string CurrencyCode, decimal UnitPrice, decimal GrossAmount, decimal DiscountAmount, decimal NetAmount, decimal BaseQuantity, decimal ConversionFactor, bool IsTaxInclusive);
public sealed record PricingSourceInfoDto(string SourceType, Guid SourceId, Guid? PriceListId, int? PriceListVersionNo, Guid? PolicyVersionId);
public sealed record PricingCandidateTraceDto(string SourceType, Guid SourceId, decimal NormalizedUnitPrice, int Priority, string Decision, string ReasonCode);
public sealed record PricingEvaluationResultDto(
    string Status,
    Guid EvaluationId,
    PricingPriceBreakdownDto Price,
    PricingSourceInfoDto Source,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<PricingCandidateTraceDto> Trace);
