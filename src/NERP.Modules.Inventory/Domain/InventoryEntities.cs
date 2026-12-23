using NERP.Domain.Shared;

namespace NERP.Modules.Inventory.Domain;

public enum CostingMethod
{
    MovingWeightedAverage,
    Fifo
}

public enum StockBucket
{
    OnHand,
    Reserved,
    InTransit,
    Damaged
}

public enum StockMovementType
{
    Receipt,
    Issue,
    TransferOut,
    TransferIn,
    TransferShortage,
    AdjustmentIn,
    AdjustmentOut,
    CountVariance,
    Damage,
    Reversal
}

public enum ItemTrackingRequirement
{
    None,
    Lot,
    Serial,
    LotAndExpiry
}

public enum TransferStatus
{
    InTransit,
    Received,
    ReceivedWithShortage
}

public sealed record StockLedgerEntry(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    string LotNo,
    DateOnly? ExpiryDate,
    string? SerialNo,
    StockMovementType MovementType,
    StockBucket Bucket,
    decimal QtyDelta,
    decimal UnitCost,
    decimal TotalCost,
    string CurrencyCode,
    CostingMethod CostingMethod,
    string SourceDocType,
    string SourceDocId,
    Guid? ReversesEntryId,
    string? ReasonCode,
    string IdempotencyKey,
    string CorrelationId,
    string Actor,
    DateTimeOffset OccurredAtUtc) : ITenantScoped;

public sealed record StockBalance(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    string LotNo,
    DateOnly? ExpiryDate,
    decimal OnHandQty,
    decimal ReservedQty,
    decimal InTransitQty,
    decimal DamagedQty,
    decimal AvgUnitCost,
    string CurrencyCode,
    long Version,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped, IOptimisticConcurrency
{
    public decimal AvailableQty => OnHandQty - ReservedQty;
}

public sealed record FifoCostLayer(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    string LotNo,
    Guid LedgerEntryId,
    decimal OriginalQty,
    decimal RemainingQty,
    decimal UnitCost,
    string CurrencyCode,
    DateTimeOffset ReceivedAtUtc) : ITenantScoped;

public sealed record StockTransferRecord(
    Guid Id,
    Guid TenantId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    Guid ProductId,
    string LotNo,
    decimal IssuedQty,
    decimal ReceivedQty,
    decimal ShortageQty,
    decimal UnitCost,
    string CurrencyCode,
    TransferStatus Status,
    string? ShortageReason,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset? ReceivedAtUtc,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record StockReconciliationReport(
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    decimal LedgerOnHandSum,
    decimal ProjectionOnHandSum,
    decimal LedgerDamagedSum,
    decimal ProjectionDamagedSum,
    bool IsBalanced,
    DateTimeOffset CheckedAtUtc);
