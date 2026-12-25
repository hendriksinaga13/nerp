using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Promotion.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class PromotionCampaignConfiguration : IEntityTypeConfiguration<PromotionCampaignRecord>
{
    public void Configure(EntityTypeBuilder<PromotionCampaignRecord> b)
    {
        b.ToTable("campaigns", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code");
        b.Property(x => x.Name).HasColumnName("name");
        b.Property(x => x.OwnerName).HasColumnName("owner_name");
        b.Property(x => x.Objective).HasColumnName("objective");
        b.Property(x => x.CostCenterRef).HasColumnName("cost_center_ref");
        b.Property(x => x.BusinessTimezone).HasColumnName("business_timezone");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by");
    }
}

public sealed class PromotionHeaderConfiguration : IEntityTypeConfiguration<PromotionHeaderRecord>
{
    public void Configure(EntityTypeBuilder<PromotionHeaderRecord> b)
    {
        b.ToTable("promotions", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CampaignId).HasColumnName("campaign_id");
        b.Property(x => x.Code).HasColumnName("code");
        b.Property(x => x.Name).HasColumnName("name");
        b.Property(x => x.PromotionType).HasColumnName("promotion_type");
        b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.ExclusivityGroup).HasColumnName("exclusivity_group");
        b.Property(x => x.IsStackable).HasColumnName("is_stackable");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by");
    }
}

public sealed class PromotionVersionConfiguration : IEntityTypeConfiguration<PromotionVersionRecord>
{
    public void Configure(EntityTypeBuilder<PromotionVersionRecord> b)
    {
        b.ToTable("promotion_versions", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PromotionId).HasColumnName("promotion_id");
        b.Property(x => x.VersionNo).HasColumnName("version_no");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        b.Property(x => x.PublishedBy).HasColumnName("published_by");
        b.Property(x => x.ContentHash).HasColumnName("content_hash");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
    }
}

public sealed class PromoEngineRuleConfiguration : IEntityTypeConfiguration<PromotionRuleRecord>
{
    public void Configure(EntityTypeBuilder<PromotionRuleRecord> b)
    {
        b.ToTable("promotion_rules", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.VersionId).HasColumnName("version_id");
        b.Property(x => x.RuleCode).HasColumnName("rule_code");
        b.Property(x => x.RuleType).HasColumnName("rule_type");
        b.Property(x => x.SchemaVersion).HasColumnName("schema_version");
        b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.ConditionJson).HasColumnName("condition_json").HasColumnType("jsonb");
    }
}

public sealed class PromotionTargetConfiguration : IEntityTypeConfiguration<PromotionTargetRecord>
{
    public void Configure(EntityTypeBuilder<PromotionTargetRecord> b)
    {
        b.ToTable("promotion_targets", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.VersionId).HasColumnName("version_id");
        b.Property(x => x.TargetType).HasColumnName("target_type");
        b.Property(x => x.TargetId).HasColumnName("target_id");
        b.Property(x => x.TargetCode).HasColumnName("target_code");
        b.Property(x => x.IsExclusion).HasColumnName("is_exclusion");
    }
}

public sealed class PromotionBenefitConfiguration : IEntityTypeConfiguration<PromotionBenefitRecord>
{
    public void Configure(EntityTypeBuilder<PromotionBenefitRecord> b)
    {
        b.ToTable("promotion_benefits", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.VersionId).HasColumnName("version_id");
        b.Property(x => x.BenefitType).HasColumnName("benefit_type");
        b.Property(x => x.DiscountPercent).HasColumnName("discount_percent").HasPrecision(9, 4);
        b.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasPrecision(18, 4);
        b.Property(x => x.MinQty).HasColumnName("min_qty").HasPrecision(18, 6);
        b.Property(x => x.MinAmount).HasColumnName("min_amount").HasPrecision(18, 4);
        b.Property(x => x.BuyQty).HasColumnName("buy_qty");
        b.Property(x => x.FreeQty).HasColumnName("free_qty");
        b.Property(x => x.RewardProductId).HasColumnName("reward_product_id");
        b.Property(x => x.RewardUomId).HasColumnName("reward_uom_id");
        b.Property(x => x.MaxDiscountCap).HasColumnName("max_discount_cap").HasPrecision(18, 4);
        b.Property(x => x.BundlePrice).HasColumnName("bundle_price").HasPrecision(18, 4);
    }
}

public sealed class PromotionApprovalConfiguration : IEntityTypeConfiguration<PromotionApprovalRecord>
{
    public void Configure(EntityTypeBuilder<PromotionApprovalRecord> b)
    {
        b.ToTable("promotion_approvals", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.VersionId).HasColumnName("version_id");
        b.Property(x => x.Action).HasColumnName("action");
        b.Property(x => x.RequestedBy).HasColumnName("requested_by");
        b.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        b.Property(x => x.Decision).HasColumnName("decision");
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.IsEmergency).HasColumnName("is_emergency");
        b.Property(x => x.DecidedAtUtc).HasColumnName("decided_at_utc");
    }
}

public sealed class PromotionBudgetConfiguration : IEntityTypeConfiguration<PromotionBudgetRecord>
{
    public void Configure(EntityTypeBuilder<PromotionBudgetRecord> b)
    {
        b.ToTable("promotion_budgets", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PromotionId).HasColumnName("promotion_id");
        b.Property(x => x.MaxBudgetAmount).HasColumnName("max_budget_amount").HasPrecision(18, 4);
        b.Property(x => x.ReservedBudgetAmount).HasColumnName("reserved_budget_amount").HasPrecision(18, 4);
        b.Property(x => x.ConsumedBudgetAmount).HasColumnName("consumed_budget_amount").HasPrecision(18, 4);
        b.Property(x => x.MaxRedemptions).HasColumnName("max_redemptions");
        b.Property(x => x.ReservedRedemptions).HasColumnName("reserved_redemptions");
        b.Property(x => x.ConsumedRedemptions).HasColumnName("consumed_redemptions");
        b.Property(x => x.PerCustomerLimit).HasColumnName("per_customer_limit");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class PromotionUsageReservationConfiguration : IEntityTypeConfiguration<PromotionUsageReservationRecord>
{
    public void Configure(EntityTypeBuilder<PromotionUsageReservationRecord> b)
    {
        b.ToTable("promotion_usage_reservations", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.BudgetId).HasColumnName("budget_id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key");
        b.Property(x => x.DocumentId).HasColumnName("document_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.ReservedAmount).HasColumnName("reserved_amount").HasPrecision(18, 4);
        b.Property(x => x.ReservedQty).HasColumnName("reserved_qty");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class PromotionEvaluationConfiguration : IEntityTypeConfiguration<PromotionEvaluationRecord>
{
    public void Configure(EntityTypeBuilder<PromotionEvaluationRecord> b)
    {
        b.ToTable("promotion_evaluations", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ContextHash).HasColumnName("context_hash");
        b.Property(x => x.ResultStatus).HasColumnName("result_status");
        b.Property(x => x.ErrorCode).HasColumnName("error_code");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code");
        b.Property(x => x.TotalDiscount).HasColumnName("total_discount").HasPrecision(18, 4);
        b.Property(x => x.TotalBonusQty).HasColumnName("total_bonus_qty").HasPrecision(18, 6);
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        b.Property(x => x.EvaluatedAtUtc).HasColumnName("evaluated_at_utc");
        b.Property(x => x.EvaluatedBy).HasColumnName("evaluated_by");
    }
}

public sealed class PromotionAllocationConfiguration : IEntityTypeConfiguration<PromotionAllocationRecord>
{
    public void Configure(EntityTypeBuilder<PromotionAllocationRecord> b)
    {
        b.ToTable("promotion_allocations", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EvaluationId).HasColumnName("evaluation_id");
        b.Property(x => x.DocumentType).HasColumnName("document_type");
        b.Property(x => x.DocumentId).HasColumnName("document_id");
        b.Property(x => x.LineNo).HasColumnName("line_no");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.PromotionVersionId).HasColumnName("promotion_version_id");
        b.Property(x => x.AllocatedDiscount).HasColumnName("allocated_discount").HasPrecision(18, 4);
        b.Property(x => x.BonusQty).HasColumnName("bonus_qty").HasPrecision(18, 6);
        b.Property(x => x.RewardProductId).HasColumnName("reward_product_id");
        b.Property(x => x.TraceHash).HasColumnName("trace_hash");
    }
}

public sealed class PromotionOfflinePackageConfiguration : IEntityTypeConfiguration<PromotionOfflinePackageRecord>
{
    public void Configure(EntityTypeBuilder<PromotionOfflinePackageRecord> b)
    {
        b.ToTable("promotion_offline_packages", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.SchemaVersion).HasColumnName("schema_version");
        b.Property(x => x.ValidFromUtc).HasColumnName("valid_from_utc");
        b.Property(x => x.ValidToUtc).HasColumnName("valid_to_utc");
        b.Property(x => x.ContentHash).HasColumnName("content_hash");
        b.Property(x => x.SignatureRef).HasColumnName("signature_ref");
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").HasColumnType("jsonb");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
    }
}

public sealed class PromotionOfflineAssignmentConfiguration : IEntityTypeConfiguration<PromotionOfflineAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<PromotionOfflineAssignmentRecord> b)
    {
        b.ToTable("promotion_offline_assignments", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PackageId).HasColumnName("package_id");
        b.Property(x => x.ScopeType).HasColumnName("scope_type");
        b.Property(x => x.ScopeId).HasColumnName("scope_id");
        b.Property(x => x.AssignedAtUtc).HasColumnName("assigned_at_utc");
        b.Property(x => x.AssignedBy).HasColumnName("assigned_by");
    }
}

public sealed class PromotionRuleCompatibilityConfiguration : IEntityTypeConfiguration<PromotionRuleCompatibilityRecord>
{
    public void Configure(EntityTypeBuilder<PromotionRuleCompatibilityRecord> b)
    {
        b.ToTable("promotion_rule_compatibility", "promotion");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.RuleType).HasColumnName("rule_type");
        b.Property(x => x.RuleVersion).HasColumnName("rule_version");
        b.Property(x => x.OfflineSupported).HasColumnName("offline_supported");
        b.Property(x => x.LimitationCode).HasColumnName("limitation_code");
    }
}
