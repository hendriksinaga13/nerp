using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Inventory.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class StockTransferRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SourceWarehouseId { get; set; }
    public Guid DestinationWarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public string LotNo { get; set; } = string.Empty;
    public decimal IssuedQty { get; set; }
    public decimal ReceivedQty { get; set; }
    public decimal ShortageQty { get; set; }
    public decimal UnitCost { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public TransferStatus Status { get; set; }
    public string? ShortageReason { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset? ReceivedAtUtc { get; set; }
    public long Version { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class StockLedgerEntryConfiguration : IEntityTypeConfiguration<StockLedgerEntry>
{
    public void Configure(EntityTypeBuilder<StockLedgerEntry> b)
    {
        b.ToTable("stock_ledger_entries", "inventory");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpiryDate).HasColumnName("expiry_date");
        b.Property(x => x.SerialNo).HasColumnName("serial_no").HasMaxLength(128);
        b.Property(x => x.MovementType).HasColumnName("movement_type").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Bucket).HasColumnName("bucket").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.QtyDelta).HasColumnName("qty_delta").HasColumnType("numeric(18,6)");
        b.Property(x => x.UnitCost).HasColumnName("unit_cost").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalCost).HasColumnName("total_cost").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.CostingMethod).HasColumnName("costing_method").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.SourceDocType).HasColumnName("source_doc_type").HasMaxLength(64).IsRequired();
        b.Property(x => x.SourceDocId).HasColumnName("source_doc_id").HasMaxLength(128).IsRequired();
        b.Property(x => x.ReversesEntryId).HasColumnName("reverses_entry_id");
        b.Property(x => x.ReasonCode).HasColumnName("reason_code").HasMaxLength(128);
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128).IsRequired();
        b.Property(x => x.Actor).HasColumnName("actor").HasMaxLength(128).IsRequired();
        b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
    }
}

public sealed class StockBalanceConfiguration : IEntityTypeConfiguration<StockBalance>
{
    public void Configure(EntityTypeBuilder<StockBalance> b)
    {
        b.ToTable("stock_balances", "inventory");
        b.HasKey(x => x.Id);
        b.Ignore(x => x.AvailableQty);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpiryDate).HasColumnName("expiry_date");
        b.Property(x => x.OnHandQty).HasColumnName("on_hand_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.ReservedQty).HasColumnName("reserved_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.InTransitQty).HasColumnName("in_transit_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.DamagedQty).HasColumnName("damaged_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.AvgUnitCost).HasColumnName("avg_unit_cost").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class FifoCostLayerConfiguration : IEntityTypeConfiguration<FifoCostLayer>
{
    public void Configure(EntityTypeBuilder<FifoCostLayer> b)
    {
        b.ToTable("fifo_cost_layers", "inventory");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.LedgerEntryId).HasColumnName("ledger_entry_id");
        b.Property(x => x.OriginalQty).HasColumnName("original_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.RemainingQty).HasColumnName("remaining_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.UnitCost).HasColumnName("unit_cost").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc");
    }
}

public sealed class StockTransferRowConfiguration : IEntityTypeConfiguration<StockTransferRow>
{
    public void Configure(EntityTypeBuilder<StockTransferRow> b)
    {
        b.ToTable("stock_transfers", "inventory");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SourceWarehouseId).HasColumnName("source_warehouse_id");
        b.Property(x => x.DestinationWarehouseId).HasColumnName("destination_warehouse_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.IssuedQty).HasColumnName("issued_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.ReceivedQty).HasColumnName("received_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.ShortageQty).HasColumnName("shortage_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.UnitCost).HasColumnName("unit_cost").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ShortageReason).HasColumnName("shortage_reason");
        b.Property(x => x.IssuedAtUtc).HasColumnName("issued_at_utc");
        b.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
    }
}
