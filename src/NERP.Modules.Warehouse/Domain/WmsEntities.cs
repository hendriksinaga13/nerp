using NERP.Domain.Shared;

namespace NERP.Modules.Warehouse.Domain;

public enum BinType
{
    Receiving,
    Storage,
    Picking,
    Packing,
    Quarantine
}

public enum WmsTaskStatus
{
    Open,
    Completed
}

public sealed record WarehouseBin(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    string ZoneCode,
    string BinCode,
    BinType BinType,
    bool IsActive) : ITenantScoped;

public sealed record BinStockRecord(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid BinId,
    string BinCode,
    Guid ProductId,
    string LotNo,
    DateOnly? ExpiryDate,
    decimal QtyOnHand,
    DateTimeOffset ReceivedAtUtc,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record PutawayTaskRecord(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid TargetBinId,
    string TargetBinCode,
    Guid ProductId,
    string LotNo,
    DateOnly? ExpiryDate,
    decimal Qty,
    WmsTaskStatus Status,
    string? CompletedBy,
    DateTimeOffset? CompletedAtUtc) : ITenantScoped;

public sealed record PickAllocationLine(Guid BinId, string BinCode, string LotNo, DateOnly? ExpiryDate, decimal AllocatedQty);

public sealed record PickTaskRecord(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    string SourceDocId,
    Guid ProductId,
    decimal RequestedQty,
    IReadOnlyList<PickAllocationLine> Allocations,
    WmsTaskStatus Status,
    string? CompletedBy,
    DateTimeOffset? CompletedAtUtc) : ITenantScoped;

public sealed record PackingSlipRecord(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid PickTaskId,
    string PackageCode,
    decimal GrossWeightKg,
    decimal VolumeM3,
    string PackedBy,
    DateTimeOffset PackedAtUtc) : ITenantScoped;

public sealed record CycleCountRecord(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid BinId,
    string BinCode,
    Guid ProductId,
    string LotNo,
    decimal ExpectedQty,
    decimal CountedQty,
    decimal VarianceQty,
    string CountedBy,
    DateTimeOffset CountedAtUtc) : ITenantScoped;
