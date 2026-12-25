using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Sales.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class SalesCartConfiguration : IEntityTypeConfiguration<SalesCartRecord>
{
    public void Configure(EntityTypeBuilder<SalesCartRecord> b)
    {
        b.ToTable("sales_carts", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.SalesChannel).HasColumnName("sales_channel");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code");
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.TransactionAt).HasColumnName("transaction_at");
        b.Property(x => x.CartRevision).HasColumnName("cart_revision");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.LastEvaluationId).HasColumnName("last_evaluation_id");
        b.Property(x => x.LastEvaluatedRevision).HasColumnName("last_evaluated_revision");
        b.Property(x => x.LastInputHash).HasColumnName("last_input_hash");
        b.Property(x => x.LastResultHash).HasColumnName("last_result_hash");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by");
    }
}

public sealed class SalesCartLineConfiguration : IEntityTypeConfiguration<SalesCartLineRecord>
{
    public void Configure(EntityTypeBuilder<SalesCartLineRecord> b)
    {
        b.ToTable("sales_cart_lines", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CartId).HasColumnName("cart_id");
        b.Property(x => x.LineNo).HasColumnName("line_no");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.Quantity).HasColumnName("quantity").HasPrecision(18, 6);
        b.Property(x => x.OverrideUnitPrice).HasColumnName("override_unit_price").HasPrecision(18, 4);
        b.Property(x => x.Notes).HasColumnName("notes");
    }
}

public sealed class SalesCommercialSnapshotConfiguration : IEntityTypeConfiguration<SalesCommercialSnapshotRecord>
{
    public void Configure(EntityTypeBuilder<SalesCommercialSnapshotRecord> b)
    {
        b.ToTable("sales_commercial_snapshots", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.CartId).HasColumnName("cart_id");
        b.Property(x => x.DocumentType).HasColumnName("document_type");
        b.Property(x => x.DocumentId).HasColumnName("document_id");
        b.Property(x => x.DocumentStatus).HasColumnName("document_status");
        b.Property(x => x.CartRevision).HasColumnName("cart_revision");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key");
        b.Property(x => x.InputHash).HasColumnName("input_hash");
        b.Property(x => x.ResultHash).HasColumnName("result_hash");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code");
        b.Property(x => x.GrossSubtotal).HasColumnName("gross_subtotal").HasPrecision(18, 4);
        b.Property(x => x.TotalDiscount).HasColumnName("total_discount").HasPrecision(18, 4);
        b.Property(x => x.TaxableBase).HasColumnName("taxable_base").HasPrecision(18, 4);
        b.Property(x => x.TotalTax).HasColumnName("total_tax").HasPrecision(18, 4);
        b.Property(x => x.NetPayable).HasColumnName("net_payable").HasPrecision(18, 4);
        b.Property(x => x.TotalBonusQty).HasColumnName("total_bonus_qty").HasPrecision(18, 6);
        b.Property(x => x.IsLocked).HasColumnName("is_locked");
        b.Property(x => x.LockedAtUtc).HasColumnName("locked_at_utc");
        b.Property(x => x.TraceJson).HasColumnName("trace_json").HasColumnType("jsonb");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
    }
}

public sealed class SalesCommercialSnapshotLineConfiguration : IEntityTypeConfiguration<SalesCommercialSnapshotLineRecord>
{
    public void Configure(EntityTypeBuilder<SalesCommercialSnapshotLineRecord> b)
    {
        b.ToTable("sales_commercial_snapshot_lines", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SnapshotId).HasColumnName("snapshot_id");
        b.Property(x => x.LineNo).HasColumnName("line_no");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.Quantity).HasColumnName("quantity").HasPrecision(18, 6);
        b.Property(x => x.ConversionFactor).HasColumnName("conversion_factor").HasPrecision(18, 6);
        b.Property(x => x.BaseUnitPrice).HasColumnName("base_unit_price").HasPrecision(18, 4);
        b.Property(x => x.PriceSourceType).HasColumnName("price_source_type");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id");
        b.Property(x => x.PriceListVersionNo).HasColumnName("price_list_version_no");
        b.Property(x => x.GrossAmount).HasColumnName("gross_amount").HasPrecision(18, 4);
        b.Property(x => x.AllocatedDiscount).HasColumnName("allocated_discount").HasPrecision(18, 4);
        b.Property(x => x.NetBeforeTax).HasColumnName("net_before_tax").HasPrecision(18, 4);
        b.Property(x => x.TaxRatePercent).HasColumnName("tax_rate_percent").HasPrecision(9, 4);
        b.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasPrecision(18, 4);
        b.Property(x => x.LineNetPayable).HasColumnName("line_net_payable").HasPrecision(18, 4);
        b.Property(x => x.BonusQty).HasColumnName("bonus_qty").HasPrecision(18, 6);
        b.Property(x => x.RewardProductId).HasColumnName("reward_product_id");
        b.Property(x => x.AppliedPromoCodes).HasColumnName("applied_promo_codes");
    }
}

public sealed class SalesCommercialOverrideConfiguration : IEntityTypeConfiguration<SalesCommercialOverrideRecord>
{
    public void Configure(EntityTypeBuilder<SalesCommercialOverrideRecord> b)
    {
        b.ToTable("sales_commercial_overrides", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SnapshotId).HasColumnName("snapshot_id");
        b.Property(x => x.LineNo).HasColumnName("line_no");
        b.Property(x => x.OverrideType).HasColumnName("override_type");
        b.Property(x => x.OriginalAmount).HasColumnName("original_amount").HasPrecision(18, 4);
        b.Property(x => x.RequestedAmount).HasColumnName("requested_amount").HasPrecision(18, 4);
        b.Property(x => x.ReasonCode).HasColumnName("reason_code");
        b.Property(x => x.Comment).HasColumnName("comment");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.RequestedBy).HasColumnName("requested_by");
        b.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        b.Property(x => x.DecidedAtUtc).HasColumnName("decided_at_utc");
    }
}

public sealed class SalesReturnCommercialLinkConfiguration : IEntityTypeConfiguration<SalesReturnCommercialLinkRecord>
{
    public void Configure(EntityTypeBuilder<SalesReturnCommercialLinkRecord> b)
    {
        b.ToTable("sales_return_commercial_links", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ReturnDocumentId).HasColumnName("return_document_id");
        b.Property(x => x.OriginalSnapshotId).HasColumnName("original_snapshot_id");
        b.Property(x => x.OriginalLineNo).HasColumnName("original_line_no");
        b.Property(x => x.ReturnedQty).HasColumnName("returned_qty").HasPrecision(18, 6);
        b.Property(x => x.ProportionalDiscountReversal).HasColumnName("proportional_discount_reversal").HasPrecision(18, 4);
        b.Property(x => x.ProportionalTaxReversal).HasColumnName("proportional_tax_reversal").HasPrecision(18, 4);
        b.Property(x => x.ProportionalNetCredit).HasColumnName("proportional_net_credit").HasPrecision(18, 4);
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
    }
}
