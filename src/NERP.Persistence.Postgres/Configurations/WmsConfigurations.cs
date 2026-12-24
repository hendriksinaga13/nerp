using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Warehouse.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class PickTaskRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid WarehouseId { get; set; }
    public string SourceDocId { get; set; } = string.Empty;
    public Guid ProductId { get; set; }
    public decimal RequestedQty { get; set; }
    public string AllocationsJson { get; set; } = "[]";
    public WmsTaskStatus Status { get; set; }
    public string? CompletedBy { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class WarehouseBinConfiguration : IEntityTypeConfiguration<WarehouseBin>
{
    public void Configure(EntityTypeBuilder<WarehouseBin> b)
    {
        b.ToTable("bins", "wms");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.ZoneCode).HasColumnName("zone_code").HasMaxLength(32).IsRequired();
        b.Property(x => x.BinCode).HasColumnName("bin_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.BinType).HasColumnName("bin_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class BinStockRecordConfiguration : IEntityTypeConfiguration<BinStockRecord>
{
    public void Configure(EntityTypeBuilder<BinStockRecord> b)
    {
        b.ToTable("bin_stocks", "wms");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.BinId).HasColumnName("bin_id");
        b.Property(x => x.BinCode).HasColumnName("bin_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpiryDate).HasColumnName("expiry_date");
        b.Property(x => x.QtyOnHand).HasColumnName("qty_on_hand").HasColumnType("numeric(18,6)");
        b.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class PutawayTaskRecordConfiguration : IEntityTypeConfiguration<PutawayTaskRecord>
{
    public void Configure(EntityTypeBuilder<PutawayTaskRecord> b)
    {
        b.ToTable("putaway_tasks", "wms");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.TargetBinId).HasColumnName("target_bin_id");
        b.Property(x => x.TargetBinCode).HasColumnName("target_bin_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpiryDate).HasColumnName("expiry_date");
        b.Property(x => x.Qty).HasColumnName("qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.CompletedBy).HasColumnName("completed_by").HasMaxLength(128);
        b.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
    }
}

public sealed class PickTaskRowConfiguration : IEntityTypeConfiguration<PickTaskRow>
{
    public void Configure(EntityTypeBuilder<PickTaskRow> b)
    {
        b.ToTable("pick_tasks", "wms");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.SourceDocId).HasColumnName("source_doc_id").HasMaxLength(128).IsRequired();
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.RequestedQty).HasColumnName("requested_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.AllocationsJson).HasColumnName("allocations_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.CompletedBy).HasColumnName("completed_by").HasMaxLength(128);
        b.Property(x => x.CompletedAtUtc).HasColumnName("completed_at_utc");
    }
}

public sealed class PackingSlipRecordConfiguration : IEntityTypeConfiguration<PackingSlipRecord>
{
    public void Configure(EntityTypeBuilder<PackingSlipRecord> b)
    {
        b.ToTable("packing_slips", "wms");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.PickTaskId).HasColumnName("pick_task_id");
        b.Property(x => x.PackageCode).HasColumnName("package_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.GrossWeightKg).HasColumnName("gross_weight_kg").HasColumnType("numeric(18,4)");
        b.Property(x => x.VolumeM3).HasColumnName("volume_m3").HasColumnType("numeric(18,4)");
        b.Property(x => x.PackedBy).HasColumnName("packed_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.PackedAtUtc).HasColumnName("packed_at_utc");
    }
}

public sealed class CycleCountRecordConfiguration : IEntityTypeConfiguration<CycleCountRecord>
{
    public void Configure(EntityTypeBuilder<CycleCountRecord> b)
    {
        b.ToTable("cycle_counts", "wms");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.BinId).HasColumnName("bin_id");
        b.Property(x => x.BinCode).HasColumnName("bin_code").HasMaxLength(64).IsRequired();
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpectedQty).HasColumnName("expected_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.CountedQty).HasColumnName("counted_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.VarianceQty).HasColumnName("variance_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.CountedBy).HasColumnName("counted_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CountedAtUtc).HasColumnName("counted_at_utc");
    }
}
