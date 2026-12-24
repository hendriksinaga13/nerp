using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.ComplianceAndPromotions.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class TaxRuleConfiguration : IEntityTypeConfiguration<TaxRule>
{
    public void Configure(EntityTypeBuilder<TaxRule> b)
    {
        b.ToTable("tax_rules", "compliance_promo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code");
        b.Property(x => x.Name).HasColumnName("name");
        b.Property(x => x.TaxType).HasColumnName("tax_type").HasConversion<string>();
        b.Property(x => x.RatePercent).HasColumnName("rate_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.DppFactorNumerator).HasColumnName("dpp_factor_numerator").HasColumnType("numeric(9,4)");
        b.Property(x => x.DppFactorDenominator).HasColumnName("dpp_factor_denominator").HasColumnType("numeric(9,4)");
        b.Property(x => x.EffectiveFromUtc).HasColumnName("effective_from_utc");
        b.Property(x => x.EffectiveToUtc).HasColumnName("effective_to_utc");
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class TaxInvoiceConfiguration : IEntityTypeConfiguration<TaxInvoice>
{
    public void Configure(EntityTypeBuilder<TaxInvoice> b)
    {
        b.ToTable("tax_invoices", "compliance_promo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.NsfpNumber).HasColumnName("nsfp_number");
        b.Property(x => x.SourceInvoiceNumber).HasColumnName("source_invoice_number");
        b.Property(x => x.SellerNpwp).HasColumnName("seller_npwp");
        b.Property(x => x.BuyerNpwp).HasColumnName("buyer_npwp");
        b.Property(x => x.BuyerName).HasColumnName("buyer_name");
        b.Property(x => x.TransactionDateUtc).HasColumnName("transaction_date_utc");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code");
        b.Property(x => x.TaxBaseAmount).HasColumnName("tax_base_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.DppNilaiLainAmount).HasColumnName("dpp_nilai_lain_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.PpnRatePercent).HasColumnName("ppn_rate_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.PpnAmount).HasColumnName("ppn_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.PphCode).HasColumnName("pph_code");
        b.Property(x => x.PphAmount).HasColumnName("pph_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.TotalPayableAmount).HasColumnName("total_payable_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class PromotionRuleConfiguration : IEntityTypeConfiguration<PromotionRule>
{
    public void Configure(EntityTypeBuilder<PromotionRule> b)
    {
        b.ToTable("promotion_rules", "compliance_promo");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code");
        b.Property(x => x.Name).HasColumnName("name");
        b.Property(x => x.PromoType).HasColumnName("promo_type").HasConversion<string>();
        b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.IsStackable).HasColumnName("is_stackable");
        b.Property(x => x.DiscountValue).HasColumnName("discount_value").HasColumnType("numeric(18,4)");
        b.Property(x => x.BuyQuantity).HasColumnName("buy_quantity");
        b.Property(x => x.FreeQuantity).HasColumnName("free_quantity");
        b.Property(x => x.MinOrderAmount).HasColumnName("min_order_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.BudgetCap).HasColumnName("budget_cap").HasColumnType("numeric(18,2)");
        b.Property(x => x.BudgetUsed).HasColumnName("budget_used").HasColumnType("numeric(18,2)");
        b.Property(x => x.EffectiveFromUtc).HasColumnName("effective_from_utc");
        b.Property(x => x.EffectiveToUtc).HasColumnName("effective_to_utc");
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}
