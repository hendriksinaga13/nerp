using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Pricing.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class PricingPriceListConfiguration : IEntityTypeConfiguration<PricingPriceListRecord>
{
    public void Configure(EntityTypeBuilder<PricingPriceListRecord> b)
    {
        b.ToTable("price_lists", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(180).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.IsTaxInclusive).HasColumnName("is_tax_inclusive");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PricingPriceListVersionConfiguration : IEntityTypeConfiguration<PricingPriceListVersionRecord>
{
    public void Configure(EntityTypeBuilder<PricingPriceListVersionRecord> b)
    {
        b.ToTable("price_list_versions", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id");
        b.Property(x => x.VersionNo).HasColumnName("version_no");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        b.Property(x => x.PublishedBy).HasColumnName("published_by").HasMaxLength(128);
        b.Property(x => x.ContentHash).HasColumnName("content_hash").HasMaxLength(64);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PricingPriceListLineConfiguration : IEntityTypeConfiguration<PricingPriceListLineRecord>
{
    public void Configure(EntityTypeBuilder<PricingPriceListLineRecord> b)
    {
        b.ToTable("price_list_lines", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.VersionId).HasColumnName("version_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.MinQty).HasColumnName("min_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.MaxQty).HasColumnName("max_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.LineStatus).HasColumnName("line_status").HasMaxLength(20).IsRequired();
    }
}

public sealed class PricingAssignmentConfiguration : IEntityTypeConfiguration<PricingAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<PricingAssignmentRecord> b)
    {
        b.ToTable("price_assignments", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id");
        b.Property(x => x.ScopeType).HasColumnName("scope_type").HasMaxLength(32).IsRequired();
        b.Property(x => x.ScopeId).HasColumnName("scope_id");
        b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
    }
}

public sealed class CustomerContractPriceConfiguration : IEntityTypeConfiguration<CustomerContractPriceRecord>
{
    public void Configure(EntityTypeBuilder<CustomerContractPriceRecord> b)
    {
        b.ToTable("customer_contract_prices", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PricingPolicyConfiguration : IEntityTypeConfiguration<PricingPolicyRecord>
{
    public void Configure(EntityTypeBuilder<PricingPolicyRecord> b)
    {
        b.ToTable("pricing_policies", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(180).IsRequired();
        b.Property(x => x.VersionNo).HasColumnName("version_no");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        b.Property(x => x.PublishedBy).HasColumnName("published_by").HasMaxLength(128);
    }
}

public sealed class PricingPolicyRuleConfiguration : IEntityTypeConfiguration<PricingPolicyRuleRecord>
{
    public void Configure(EntityTypeBuilder<PricingPolicyRuleRecord> b)
    {
        b.ToTable("pricing_policy_rules", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PolicyId).HasColumnName("policy_id");
        b.Property(x => x.RuleCode).HasColumnName("rule_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.ConditionType).HasColumnName("condition_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.ActionType).HasColumnName("action_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.ConfigJson).HasColumnName("config_json").HasColumnType("jsonb").IsRequired();
    }
}

public sealed class RoundingPolicyConfiguration : IEntityTypeConfiguration<RoundingPolicyRecord>
{
    public void Configure(EntityTypeBuilder<RoundingPolicyRecord> b)
    {
        b.ToTable("rounding_policies", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.Scale).HasColumnName("scale");
        b.Property(x => x.RoundingMode).HasColumnName("rounding_mode").HasMaxLength(32).IsRequired();
        b.Property(x => x.Scope).HasColumnName("scope").HasMaxLength(32).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class PricingPublicationConfiguration : IEntityTypeConfiguration<PricingPublicationRecord>
{
    public void Configure(EntityTypeBuilder<PricingPublicationRecord> b)
    {
        b.ToTable("pricing_publications", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.AggregateId).HasColumnName("aggregate_id");
        b.Property(x => x.VersionId).HasColumnName("version_id");
        b.Property(x => x.ContentHash).HasColumnName("content_hash").HasMaxLength(64).IsRequired();
        b.Property(x => x.PublishedAtUtc).HasColumnName("published_at_utc");
        b.Property(x => x.ActorId).HasColumnName("actor_id").HasMaxLength(128).IsRequired();
    }
}

public sealed class PricingEvaluationConfiguration : IEntityTypeConfiguration<PricingEvaluationRecord>
{
    public void Configure(EntityTypeBuilder<PricingEvaluationRecord> b)
    {
        b.ToTable("pricing_evaluations", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ContextHash).HasColumnName("context_hash").HasMaxLength(64).IsRequired();
        b.Property(x => x.PolicyVersionId).HasColumnName("policy_version_id");
        b.Property(x => x.ResultStatus).HasColumnName("result_status").HasMaxLength(32).IsRequired();
        b.Property(x => x.ErrorCode).HasColumnName("error_code").HasMaxLength(64);
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.NetAmount).HasColumnName("net_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128);
        b.Property(x => x.EvaluatedAtUtc).HasColumnName("evaluated_at_utc");
        b.Property(x => x.EvaluatedBy).HasColumnName("evaluated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PricingEvaluationCandidateConfiguration : IEntityTypeConfiguration<PricingEvaluationCandidateRecord>
{
    public void Configure(EntityTypeBuilder<PricingEvaluationCandidateRecord> b)
    {
        b.ToTable("pricing_evaluation_candidates", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EvaluationId).HasColumnName("evaluation_id");
        b.Property(x => x.SourceType).HasColumnName("source_type").HasMaxLength(32).IsRequired();
        b.Property(x => x.SourceId).HasColumnName("source_id");
        b.Property(x => x.CandidatePrice).HasColumnName("candidate_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.Decision).HasColumnName("decision").HasMaxLength(20).IsRequired();
        b.Property(x => x.ReasonCode).HasColumnName("reason_code").HasMaxLength(64).IsRequired();
    }
}

public sealed class OfflineRulePackageConfiguration : IEntityTypeConfiguration<OfflineRulePackageRecord>
{
    public void Configure(EntityTypeBuilder<OfflineRulePackageRecord> b)
    {
        b.ToTable("offline_rule_packages", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Version).HasColumnName("version").HasMaxLength(40).IsRequired();
        b.Property(x => x.SchemaVersion).HasColumnName("schema_version").HasMaxLength(20).IsRequired();
        b.Property(x => x.ValidFromUtc).HasColumnName("valid_from_utc");
        b.Property(x => x.ValidToUtc).HasColumnName("valid_to_utc");
        b.Property(x => x.ContentHash).HasColumnName("content_hash").HasMaxLength(64).IsRequired();
        b.Property(x => x.SignatureRef).HasColumnName("signature_ref").HasMaxLength(128).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class OfflinePackageAssignmentConfiguration : IEntityTypeConfiguration<OfflinePackageAssignmentRecord>
{
    public void Configure(EntityTypeBuilder<OfflinePackageAssignmentRecord> b)
    {
        b.ToTable("offline_package_assignments", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PackageId).HasColumnName("package_id");
        b.Property(x => x.ScopeType).HasColumnName("scope_type").HasMaxLength(32).IsRequired();
        b.Property(x => x.ScopeId).HasColumnName("scope_id");
        b.Property(x => x.AssignedAtUtc).HasColumnName("assigned_at_utc");
        b.Property(x => x.AssignedBy).HasColumnName("assigned_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PricingRuleCompatibilityConfiguration : IEntityTypeConfiguration<PricingRuleCompatibilityRecord>
{
    public void Configure(EntityTypeBuilder<PricingRuleCompatibilityRecord> b)
    {
        b.ToTable("pricing_rule_compatibility", "pricing");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.RuleType).HasColumnName("rule_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.RuleVersion).HasColumnName("rule_version").HasMaxLength(20).IsRequired();
        b.Property(x => x.OfflineSupported).HasColumnName("offline_supported");
        b.Property(x => x.LimitationCode).HasColumnName("limitation_code").HasMaxLength(64);
    }
}
