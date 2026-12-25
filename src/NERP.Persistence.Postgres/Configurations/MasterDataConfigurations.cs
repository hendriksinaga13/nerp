using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.MasterData.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class CustomerRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxId { get; set; }
    public string? TerritoryCode { get; set; }
    public decimal CreditLimitAmount { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public int PaymentTermsDays { get; set; }
    public bool IsActive { get; set; }
    public long Version { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public Guid? CustomerTypeId { get; set; }
    public Guid? CustomerGroupId { get; set; }
    public Guid? CustomerChannelId { get; set; }
    public Guid? ParentCustomerId { get; set; }
    public string? PrimaryPhone { get; set; }
    public string? PrimaryEmail { get; set; }
    public string? Website { get; set; }
    public string Status { get; set; } = "Active";
    public string? Notes { get; set; }
    public string? MetadataJson { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
}

public sealed class PriceListItemRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PriceListId { get; set; }
    public Guid ProductId { get; set; }
    public Guid UomId { get; set; }
    public decimal UnitPrice { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public DateTimeOffset ValidFromUtc { get; set; }
    public DateTimeOffset? ValidToUtc { get; set; }
    public long Version { get; set; }
}

public sealed class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> b)
    {
        b.ToTable("uoms", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(128).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> b)
    {
        b.ToTable("categories", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.ParentId).HasColumnName("parent_id");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductBrandConfiguration : IEntityTypeConfiguration<ProductBrand>
{
    public void Configure(EntityTypeBuilder<ProductBrand> b)
    {
        b.ToTable("brands", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductRecordConfiguration : IEntityTypeConfiguration<ProductRecord>
{
    public void Configure(EntityTypeBuilder<ProductRecord> b)
    {
        b.ToTable("products", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(240).IsRequired();
        b.Property(x => x.CategoryId).HasColumnName("category_id");
        b.Property(x => x.BrandId).HasColumnName("brand_id");
        b.Property(x => x.BaseUomId).HasColumnName("base_uom_id");
        b.Property(x => x.TrackingMode).HasColumnName("tracking_mode").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.TaxClassCode).HasColumnName("tax_class_code").HasMaxLength(32);
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128);
        b.Property(x => x.ProductTypeId).HasColumnName("product_type_id");
        b.Property(x => x.Description).HasColumnName("description");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.TrackingPolicyLocked).HasColumnName("tracking_policy_locked");
        b.Property(x => x.MetadataJson).HasColumnName("metadata").HasColumnType("jsonb");
    }
}

public sealed class ProductUomConversionConfiguration : IEntityTypeConfiguration<ProductUomConversion>
{
    public void Configure(EntityTypeBuilder<ProductUomConversion> b)
    {
        b.ToTable("product_uom_conversions", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.FromUomId).HasColumnName("from_uom_id");
        b.Property(x => x.ToUomId).HasColumnName("to_uom_id");
        b.Property(x => x.Factor).HasColumnName("factor").HasColumnType("numeric(18,6)");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
    }
}

public sealed class ProductBarcodeConfiguration : IEntityTypeConfiguration<ProductBarcode>
{
    public void Configure(EntityTypeBuilder<ProductBarcode> b)
    {
        b.ToTable("product_barcodes", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.Barcode).HasColumnName("barcode").HasMaxLength(128).IsRequired();
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
        b.Property(x => x.BarcodeType).HasColumnName("barcode_type").HasMaxLength(30).IsRequired();
        b.Property(x => x.PackagingId).HasColumnName("packaging_id");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
    }
}

public sealed class CustomerRowConfiguration : IEntityTypeConfiguration<CustomerRow>
{
    public void Configure(EntityTypeBuilder<CustomerRow> b)
    {
        b.ToTable("customers", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(240).IsRequired();
        b.Property(x => x.TaxId).HasColumnName("tax_id").HasMaxLength(64);
        b.Property(x => x.TerritoryCode).HasColumnName("territory_code").HasMaxLength(64);
        b.Property(x => x.CreditLimitAmount).HasColumnName("credit_limit_amount").HasColumnType("numeric(18,2)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.PaymentTermsDays).HasColumnName("payment_terms_days");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.LegalName).HasColumnName("legal_name").HasMaxLength(250);
        b.Property(x => x.CustomerTypeId).HasColumnName("customer_type_id");
        b.Property(x => x.CustomerGroupId).HasColumnName("customer_group_id");
        b.Property(x => x.CustomerChannelId).HasColumnName("customer_channel_id");
        b.Property(x => x.ParentCustomerId).HasColumnName("parent_customer_id");
        b.Property(x => x.PrimaryPhone).HasColumnName("primary_phone").HasMaxLength(40);
        b.Property(x => x.PrimaryEmail).HasColumnName("primary_email").HasMaxLength(254);
        b.Property(x => x.Website).HasColumnName("website").HasMaxLength(255);
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.MetadataJson).HasColumnName("metadata").HasColumnType("jsonb");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128);
    }
}

public sealed class SupplierRecordConfiguration : IEntityTypeConfiguration<SupplierRecord>
{
    public void Configure(EntityTypeBuilder<SupplierRecord> b)
    {
        b.ToTable("suppliers", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(240).IsRequired();
        b.Property(x => x.TaxId).HasColumnName("tax_id").HasMaxLength(64);
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.PaymentTermsDays).HasColumnName("payment_terms_days");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PriceListRecordConfiguration : IEntityTypeConfiguration<PriceListRecord>
{
    public void Configure(EntityTypeBuilder<PriceListRecord> b)
    {
        b.ToTable("price_lists", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.IsDefault).HasColumnName("is_default");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class PriceListItemRowConfiguration : IEntityTypeConfiguration<PriceListItemRow>
{
    public void Configure(EntityTypeBuilder<PriceListItemRow> b)
    {
        b.ToTable("price_list_items", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.ValidFromUtc).HasColumnName("valid_from_utc");
        b.Property(x => x.ValidToUtc).HasColumnName("valid_to_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}
