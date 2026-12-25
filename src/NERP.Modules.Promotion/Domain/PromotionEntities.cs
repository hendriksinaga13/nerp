using NERP.Domain.Shared;

namespace NERP.Modules.Promotion.Domain;

// =========================================================================
// 14 Relational Entities in Schema promotion.* (ADR-032 / NERP-DPE-BRS-001)
// =========================================================================
public sealed record PromotionCampaignRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string OwnerName,
    string? Objective,
    string? CostCenterRef,
    string BusinessTimezone,
    string Status,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped, IOptimisticConcurrency;

public sealed record PromotionHeaderRecord(
    Guid Id,
    Guid TenantId,
    Guid CampaignId,
    string Code,
    string Name,
    string PromotionType,
    int Priority,
    string ExclusivityGroup,
    bool IsStackable,
    string Status,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped, IOptimisticConcurrency;

public sealed record PromotionVersionRecord(
    Guid Id,
    Guid TenantId,
    Guid PromotionId,
    int VersionNo,
    string Status,
    DateTimeOffset? PublishedAtUtc,
    string? PublishedBy,
    string? ContentHash,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record PromotionRuleRecord(
    Guid Id,
    Guid TenantId,
    Guid VersionId,
    string RuleCode,
    string RuleType,
    string SchemaVersion,
    int Priority,
    string ConditionJson) : ITenantScoped;

public sealed record PromotionTargetRecord(
    Guid Id,
    Guid TenantId,
    Guid VersionId,
    string TargetType,
    Guid? TargetId,
    string? TargetCode,
    bool IsExclusion) : ITenantScoped;

public sealed record PromotionBenefitRecord(
    Guid Id,
    Guid TenantId,
    Guid VersionId,
    string BenefitType,
    decimal? DiscountPercent,
    decimal? DiscountAmount,
    decimal? MinQty,
    decimal? MinAmount,
    int? BuyQty,
    int? FreeQty,
    Guid? RewardProductId,
    Guid? RewardUomId,
    decimal? MaxDiscountCap,
    decimal? BundlePrice) : ITenantScoped;

public sealed record PromotionApprovalRecord(
    Guid Id,
    Guid TenantId,
    Guid VersionId,
    string Action,
    string RequestedBy,
    string? ReviewedBy,
    string Decision,
    string? Reason,
    bool IsEmergency,
    DateTimeOffset DecidedAtUtc) : ITenantScoped;

public sealed record PromotionBudgetRecord(
    Guid Id,
    Guid TenantId,
    Guid PromotionId,
    decimal? MaxBudgetAmount,
    decimal ReservedBudgetAmount,
    decimal ConsumedBudgetAmount,
    int? MaxRedemptions,
    int ReservedRedemptions,
    int ConsumedRedemptions,
    int? PerCustomerLimit,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

public sealed record PromotionUsageReservationRecord(
    Guid Id,
    Guid TenantId,
    Guid BudgetId,
    string IdempotencyKey,
    Guid DocumentId,
    Guid? CustomerId,
    string Status,
    decimal ReservedAmount,
    int ReservedQty,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

public sealed record PromotionEvaluationRecord(
    Guid Id,
    Guid TenantId,
    string ContextHash,
    string ResultStatus,
    string? ErrorCode,
    string CurrencyCode,
    decimal TotalDiscount,
    decimal TotalBonusQty,
    string? CorrelationId,
    DateTimeOffset EvaluatedAtUtc,
    string EvaluatedBy) : ITenantScoped;

public sealed record PromotionAllocationRecord(
    Guid Id,
    Guid TenantId,
    Guid EvaluationId,
    string DocumentType,
    Guid DocumentId,
    int LineNo,
    Guid ProductId,
    Guid PromotionVersionId,
    decimal AllocatedDiscount,
    decimal BonusQty,
    Guid? RewardProductId,
    string TraceHash) : ITenantScoped;

public sealed record PromotionOfflinePackageRecord(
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

public sealed record PromotionOfflineAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid PackageId,
    string ScopeType,
    Guid ScopeId,
    DateTimeOffset AssignedAtUtc,
    string AssignedBy) : ITenantScoped;

public sealed record PromotionRuleCompatibilityRecord(
    Guid Id,
    Guid TenantId,
    string RuleType,
    string RuleVersion,
    bool OfflineSupported,
    string? LimitationCode) : ITenantScoped;

// =========================================================================
// Read-Only Ports (Decoupled from MasterData & Pricing)
// =========================================================================
public sealed record PromoProductContext(Guid ProductId, Guid CategoryId, Guid BrandId, Guid BaseUomId, decimal RequestedToBaseFactor);
public sealed record PromoCustomerContext(Guid CustomerId, Guid? CustomerTypeId, Guid? CustomerGroupId, Guid? CustomerChannelId);

public interface IPromotionMasterDataPort
{
    Task<PromoProductContext?> ResolveProductAsync(Guid tenantId, Guid productId, Guid uomId, CancellationToken ct = default);
    Task<PromoCustomerContext?> ResolveCustomerAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
}

// =========================================================================
// Deterministic Cart Evaluation & Pro-Rata Allocation Contracts
// =========================================================================
public sealed record PromotionCartLineInput(
    int LineNo,
    Guid ProductId,
    Guid UomId,
    decimal Quantity,
    decimal UnitPrice);

public sealed record PromotionEvaluateCartRequest(
    Guid LegalEntityId,
    Guid BranchId,
    Guid? CustomerId,
    string SalesChannel,
    string CurrencyCode,
    DateTimeOffset TransactionAt,
    IReadOnlyList<PromotionCartLineInput> Lines);

public sealed record PromotionLineAllocationDto(
    int LineNo,
    Guid ProductId,
    decimal GrossAmount,
    decimal AllocatedDiscount,
    decimal NetBeforeTax,
    IReadOnlyList<string> AppliedPromotionCodes);

public sealed record PromotionBonusInstructionDto(
    Guid PromotionVersionId,
    string PromotionCode,
    Guid RewardProductId,
    Guid? RewardUomId,
    decimal BonusQty,
    int SourceLineNo);

public sealed record PromotionRuleDecisionTraceDto(
    Guid PromotionId,
    Guid VersionId,
    string PromotionCode,
    int Priority,
    string Decision,
    string ReasonCode,
    decimal DiscountAmount,
    decimal BonusQty);

public sealed record PromotionCartEvaluationResultDto(
    string Status,
    Guid EvaluationId,
    string CurrencyCode,
    decimal GrossSubtotal,
    decimal TotalDiscount,
    decimal NetSubtotalBeforeTax,
    decimal TotalBonusQty,
    IReadOnlyList<PromotionLineAllocationDto> LineAllocations,
    IReadOnlyList<PromotionBonusInstructionDto> BonusInstructions,
    IReadOnlyList<PromotionRuleDecisionTraceDto> Trace);

// =========================================================================
// Wave DPE-6 & DPE-7: Allocation Snapshot & Signed Offline SFA DTOs
// =========================================================================
public sealed record PromoAllocationSnapshotResultDto(
    Guid EvaluationId,
    string DocumentType,
    Guid DocumentId,
    decimal TotalDiscount,
    IReadOnlyList<PromotionAllocationRecord> Allocations);

public sealed record PromoOfflinePackageBuildRequest(
    string Version,
    DateTimeOffset ValidFromUtc,
    DateTimeOffset ValidToUtc,
    IReadOnlyList<string>? IncludedRuleTypes = null);

public sealed record PromoOfflineRevalidationRequest(
    Guid PackageId,
    PromotionEvaluateCartRequest Cart,
    decimal OfflineTotalDiscount,
    DateTimeOffset CapturedAtUtc);

public sealed record PromoOfflineRevalidationResultDto(
    string Status,
    string? ErrorCode,
    decimal OfflineTotalDiscount,
    decimal? ServerTotalDiscount,
    decimal? DriftAmount,
    Guid? EvaluationId,
    string Message);
