using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Distribution.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class DispatchManifestRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid VehicleId { get; set; }
    public Guid RouteId { get; set; }
    public string ManifestNumber { get; set; } = string.Empty;
    public string DriverName { get; set; } = string.Empty;
    public decimal TotalWeightKg { get; set; }
    public decimal TotalVolumeM3 { get; set; }
    public string StopsJson { get; set; } = "[]";
    public ManifestStatus Status { get; set; }
    public DateTimeOffset DispatchedAtUtc { get; set; }
    public long Version { get; set; }
}

public sealed class VehicleRecordConfiguration : IEntityTypeConfiguration<VehicleRecord>
{
    public void Configure(EntityTypeBuilder<VehicleRecord> b)
    {
        b.ToTable("vehicles", "distribution");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PlateNumber).HasColumnName("plate_number").HasMaxLength(32).IsRequired();
        b.Property(x => x.VehicleType).HasColumnName("vehicle_type").HasMaxLength(64).IsRequired();
        b.Property(x => x.MaxWeightKg).HasColumnName("max_weight_kg").HasColumnType("numeric(18,4)");
        b.Property(x => x.MaxVolumeM3).HasColumnName("max_volume_m3").HasColumnType("numeric(18,4)");
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class RouteRecordConfiguration : IEntityTypeConfiguration<RouteRecord>
{
    public void Configure(EntityTypeBuilder<RouteRecord> b)
    {
        b.ToTable("routes", "distribution");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.TerritoryCode).HasColumnName("territory_code").HasMaxLength(64);
        b.Property(x => x.IsActive).HasColumnName("is_active");
    }
}

public sealed class DispatchManifestRowConfiguration : IEntityTypeConfiguration<DispatchManifestRow>
{
    public void Configure(EntityTypeBuilder<DispatchManifestRow> b)
    {
        b.ToTable("dispatch_manifests", "distribution");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.VehicleId).HasColumnName("vehicle_id");
        b.Property(x => x.RouteId).HasColumnName("route_id");
        b.Property(x => x.ManifestNumber).HasColumnName("manifest_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.DriverName).HasColumnName("driver_name").HasMaxLength(160).IsRequired();
        b.Property(x => x.TotalWeightKg).HasColumnName("total_weight_kg").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalVolumeM3).HasColumnName("total_volume_m3").HasColumnType("numeric(18,4)");
        b.Property(x => x.StopsJson).HasColumnName("stops_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.DispatchedAtUtc).HasColumnName("dispatched_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class ProofOfDeliveryRecordConfiguration : IEntityTypeConfiguration<ProofOfDeliveryRecord>
{
    public void Configure(EntityTypeBuilder<ProofOfDeliveryRecord> b)
    {
        b.ToTable("proof_of_deliveries", "distribution");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ManifestId).HasColumnName("manifest_id");
        b.Property(x => x.DeliveryOrderId).HasColumnName("delivery_order_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(160);
        b.Property(x => x.RejectionReason).HasColumnName("rejection_reason");
        b.Property(x => x.DeliveredAtUtc).HasColumnName("delivered_at_utc");
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by").HasMaxLength(128).IsRequired();
    }
}
