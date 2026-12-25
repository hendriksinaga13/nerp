using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.MasterData.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class ProductTypeConfiguration : IEntityTypeConfiguration<ProductTypeRecord>
{
    public void Configure(EntityTypeBuilder<ProductTypeRecord> b)
    {
        b.ToTable("product_types", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.IsStocked).HasColumnName("is_stocked");
        b.Property(x => x.IsBundle).HasColumnName("is_bundle");
        b.Property(x => x.IsReturnable).HasColumnName("is_returnable");
        b.Property(x => x.DefaultAllowFraction).HasColumnName("default_allow_fraction");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class ProductUomConfiguration : IEntityTypeConfiguration<ProductUomRecord>
{
    public void Configure(EntityTypeBuilder<ProductUomRecord> b)
    {
        b.ToTable("product_uoms", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.IsBase).HasColumnName("is_base");
        b.Property(x => x.AllowFraction).HasColumnName("allow_fraction");
        b.Property(x => x.DecimalPrecision).HasColumnName("decimal_precision");
        b.Property(x => x.IsPurchaseUom).HasColumnName("is_purchase_uom");
        b.Property(x => x.IsSalesUom).HasColumnName("is_sales_uom");
        b.Property(x => x.IsInventoryUom).HasColumnName("is_inventory_uom");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductPackagingConfiguration : IEntityTypeConfiguration<ProductPackagingRecord>
{
    public void Configure(EntityTypeBuilder<ProductPackagingRecord> b)
    {
        b.ToTable("product_packaging", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.UomId).HasColumnName("uom_id");
        b.Property(x => x.PackagingLevel).HasColumnName("packaging_level").HasMaxLength(40).IsRequired();
        b.Property(x => x.LengthCm).HasColumnName("length_cm").HasColumnType("numeric(18,4)");
        b.Property(x => x.WidthCm).HasColumnName("width_cm").HasColumnType("numeric(18,4)");
        b.Property(x => x.HeightCm).HasColumnName("height_cm").HasColumnType("numeric(18,4)");
        b.Property(x => x.GrossWeightKg).HasColumnName("gross_weight_kg").HasColumnType("numeric(18,4)");
        b.Property(x => x.NetWeightKg).HasColumnName("net_weight_kg").HasColumnType("numeric(18,4)");
        b.Property(x => x.VolumeCbm).HasColumnName("volume_cbm").HasColumnType("numeric(18,6)");
        b.Property(x => x.IsStackable).HasColumnName("is_stackable");
        b.Property(x => x.MaxStackLayers).HasColumnName("max_stack_layers");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductAttributeConfiguration : IEntityTypeConfiguration<ProductAttributeRecord>
{
    public void Configure(EntityTypeBuilder<ProductAttributeRecord> b)
    {
        b.ToTable("product_attributes", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        b.Property(x => x.DataType).HasColumnName("data_type").HasMaxLength(30).IsRequired();
        b.Property(x => x.IsRequired).HasColumnName("is_required");
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class ProductAttributeValueConfiguration : IEntityTypeConfiguration<ProductAttributeValueRecord>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValueRecord> b)
    {
        b.ToTable("product_attribute_values", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.AttributeId).HasColumnName("attribute_id");
        b.Property(x => x.AttributeValue).HasColumnName("attribute_value").IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImageRecord>
{
    public void Configure(EntityTypeBuilder<ProductImageRecord> b)
    {
        b.ToTable("product_images", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.FileObjectId).HasColumnName("file_object_id");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        b.Property(x => x.FileSizeBytes).HasColumnName("file_size_bytes");
        b.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.IsPrimary).HasColumnName("is_primary");
        b.Property(x => x.SortOrder).HasColumnName("sort_order");
        b.Property(x => x.UploadedAtUtc).HasColumnName("uploaded_at_utc");
        b.Property(x => x.UploadedBy).HasColumnName("uploaded_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductDocumentConfiguration : IEntityTypeConfiguration<ProductDocumentRecord>
{
    public void Configure(EntityTypeBuilder<ProductDocumentRecord> b)
    {
        b.ToTable("product_documents", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.DocumentType).HasColumnName("document_type").HasMaxLength(40).IsRequired();
        b.Property(x => x.FileObjectId).HasColumnName("file_object_id");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        b.Property(x => x.FileSizeBytes).HasColumnName("file_size_bytes");
        b.Property(x => x.ChecksumSha256).HasColumnName("checksum_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.IssuedAt).HasColumnName("issued_at");
        b.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        b.Property(x => x.UploadedAtUtc).HasColumnName("uploaded_at_utc");
        b.Property(x => x.UploadedBy).HasColumnName("uploaded_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductSupplierConfiguration : IEntityTypeConfiguration<ProductSupplierRecord>
{
    public void Configure(EntityTypeBuilder<ProductSupplierRecord> b)
    {
        b.ToTable("product_suppliers", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.SupplierId).HasColumnName("supplier_id");
        b.Property(x => x.SupplierProductCode).HasColumnName("supplier_product_code").HasMaxLength(80);
        b.Property(x => x.IsPreferred).HasColumnName("is_preferred");
        b.Property(x => x.MinOrderQty).HasColumnName("min_order_qty").HasColumnType("numeric(18,4)");
        b.Property(x => x.LeadTimeDays).HasColumnName("lead_time_days");
        b.Property(x => x.PurchaseUomId).HasColumnName("purchase_uom_id");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductWarehouseSettingConfiguration : IEntityTypeConfiguration<ProductWarehouseSettingRecord>
{
    public void Configure(EntityTypeBuilder<ProductWarehouseSettingRecord> b)
    {
        b.ToTable("product_warehouse_settings", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.MinStockQty).HasColumnName("min_stock_qty").HasColumnType("numeric(18,4)");
        b.Property(x => x.MaxStockQty).HasColumnName("max_stock_qty").HasColumnType("numeric(18,4)");
        b.Property(x => x.ReorderPointQty).HasColumnName("reorder_point_qty").HasColumnType("numeric(18,4)");
        b.Property(x => x.PutawayPreference).HasColumnName("putaway_preference").HasMaxLength(60);
        b.Property(x => x.PickingPreference).HasColumnName("picking_preference").HasMaxLength(60);
        b.Property(x => x.StorageConstraints).HasColumnName("storage_constraints");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductStatusHistoryConfiguration : IEntityTypeConfiguration<ProductStatusHistoryRecord>
{
    public void Configure(EntityTypeBuilder<ProductStatusHistoryRecord> b)
    {
        b.ToTable("product_status_history", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.OldStatus).HasColumnName("old_status").HasMaxLength(20);
        b.Property(x => x.NewStatus).HasColumnName("new_status").HasMaxLength(20).IsRequired();
        b.Property(x => x.ReasonCode).HasColumnName("reason_code").HasMaxLength(40);
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.ChangedAtUtc).HasColumnName("changed_at_utc");
        b.Property(x => x.ChangedBy).HasColumnName("changed_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductChangeLogConfiguration : IEntityTypeConfiguration<ProductChangeLogRecord>
{
    public void Configure(EntityTypeBuilder<ProductChangeLogRecord> b)
    {
        b.ToTable("product_change_logs", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.Action).HasColumnName("action").HasMaxLength(60).IsRequired();
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128);
        b.Property(x => x.BeforeJson).HasColumnName("before_json").HasColumnType("jsonb");
        b.Property(x => x.AfterJson).HasColumnName("after_json").HasColumnType("jsonb");
        b.Property(x => x.ChangedAtUtc).HasColumnName("changed_at_utc");
        b.Property(x => x.ChangedBy).HasColumnName("changed_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class ProductImportJobConfiguration : IEntityTypeConfiguration<ProductImportJobRecord>
{
    public void Configure(EntityTypeBuilder<ProductImportJobRecord> b)
    {
        b.ToTable("product_import_jobs", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        b.Property(x => x.TotalRows).HasColumnName("total_rows");
        b.Property(x => x.ValidRows).HasColumnName("valid_rows");
        b.Property(x => x.ErrorRows).HasColumnName("error_rows");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CommittedAtUtc).HasColumnName("committed_at_utc");
    }
}

public sealed class ProductImportRowConfiguration : IEntityTypeConfiguration<ProductImportRowRecord>
{
    public void Configure(EntityTypeBuilder<ProductImportRowRecord> b)
    {
        b.ToTable("product_import_rows", "masterdata");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ImportJobId).HasColumnName("import_job_id");
        b.Property(x => x.RowNumber).HasColumnName("row_number");
        b.Property(x => x.RawSku).HasColumnName("raw_sku").HasMaxLength(64);
        b.Property(x => x.RawName).HasColumnName("raw_name").HasMaxLength(240);
        b.Property(x => x.RawBaseUomCode).HasColumnName("raw_base_uom_code").HasMaxLength(32);
        b.Property(x => x.ValidationStatus).HasColumnName("validation_status").HasMaxLength(20).IsRequired();
        b.Property(x => x.ErrorMessage).HasColumnName("error_message");
    }
}
