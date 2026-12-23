using NERP.Domain.Shared;

namespace NERP.Modules.Distribution.Domain;

public enum ManifestStatus
{
    Dispatched,
    Completed
}

public enum PodStatus
{
    Delivered,
    PartialRejected,
    Failed
}

public sealed record VehicleRecord(
    Guid Id,
    Guid TenantId,
    string PlateNumber,
    string VehicleType,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    bool IsActive) : ITenantScoped;

public sealed record RouteRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string? TerritoryCode,
    bool IsActive) : ITenantScoped;

public sealed record ManifestStopItem(Guid DeliveryOrderId, string CustomerName, decimal WeightKg, decimal VolumeM3);

public sealed record DispatchManifestRecord(
    Guid Id,
    Guid TenantId,
    Guid WarehouseId,
    Guid VehicleId,
    Guid RouteId,
    string ManifestNumber,
    string DriverName,
    decimal TotalWeightKg,
    decimal TotalVolumeM3,
    IReadOnlyList<ManifestStopItem> Stops,
    ManifestStatus Status,
    DateTimeOffset DispatchedAtUtc,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record ProofOfDeliveryRecord(
    Guid Id,
    Guid TenantId,
    Guid ManifestId,
    Guid DeliveryOrderId,
    PodStatus Status,
    string? RecipientName,
    string? RejectionReason,
    DateTimeOffset DeliveredAtUtc,
    string RecordedBy) : ITenantScoped;
