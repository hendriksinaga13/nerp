using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Distribution.Domain;

namespace NERP.Modules.Distribution.Application;

public interface IDistributionRepository
{
    Task<string> NextManifestNumberAsync(Guid tenantId, int year, CancellationToken ct = default);
    Task<VehicleRecord?> GetVehicleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveVehicleAsync(VehicleRecord vehicle, CancellationToken ct = default);

    Task<RouteRecord?> GetRouteByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveRouteAsync(RouteRecord route, CancellationToken ct = default);

    Task<DispatchManifestRecord?> GetManifestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveManifestAsync(DispatchManifestRecord manifest, CancellationToken ct = default);

    Task SavePodAsync(ProofOfDeliveryRecord pod, CancellationToken ct = default);
    Task<IReadOnlyList<ProofOfDeliveryRecord>> ListPodsByManifestAsync(Guid tenantId, Guid manifestId, CancellationToken ct = default);

    Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class DistributionService(IDistributionRepository repository, IClock clock)
{
    public async Task<Result<VehicleRecord>> CreateVehicleAsync(Guid tenantId, string plateNumber, string vehicleType, decimal maxWeightKg, decimal maxVolumeM3, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(plateNumber) || maxWeightKg <= 0m || maxVolumeM3 <= 0m)
        {
            return Result<VehicleRecord>.Failure("DIST_INVALID_VEHICLE", "Plate number and positive weight/volume capacities are required.");
        }

        var v = new VehicleRecord(Guid.NewGuid(), tenantId, plateNumber.Trim().ToUpperInvariant(), vehicleType.Trim(), maxWeightKg, maxVolumeM3, true);
        await repository.SaveVehicleAsync(v, ct);
        return Result<VehicleRecord>.Success(v);
    }

    public async Task<Result<RouteRecord>> CreateRouteAsync(Guid tenantId, string code, string name, string? territoryCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<RouteRecord>.Failure("DIST_INVALID_ROUTE", "Route code and name are required.");
        }

        var r = new RouteRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), territoryCode?.Trim().ToUpperInvariant(), true);
        await repository.SaveRouteAsync(r, ct);
        return Result<RouteRecord>.Success(r);
    }

    public async Task<Result<DispatchManifestRecord>> CreateDispatchManifestAsync(
        Guid tenantId,
        Guid warehouseId,
        Guid vehicleId,
        Guid routeId,
        string driverName,
        IReadOnlyList<ManifestStopItem> stops,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(driverName) || stops.Count == 0)
        {
            return Result<DispatchManifestRecord>.Failure("DIST_INVALID_MANIFEST", "Driver name and at least one delivery stop are required.");
        }

        var vehicle = await repository.GetVehicleByIdAsync(tenantId, vehicleId, ct);
        if (vehicle is null) return Result<DispatchManifestRecord>.Failure("DIST_VEHICLE_NOT_FOUND", "Vehicle not found in tenant scope.");

        var route = await repository.GetRouteByIdAsync(tenantId, routeId, ct);
        if (route is null) return Result<DispatchManifestRecord>.Failure("DIST_ROUTE_NOT_FOUND", "Route not found in tenant scope.");

        var totalWeight = stops.Sum(s => s.WeightKg);
        var totalVolume = stops.Sum(s => s.VolumeM3);
        if (totalWeight > vehicle.MaxWeightKg || totalVolume > vehicle.MaxVolumeM3)
        {
            return Result<DispatchManifestRecord>.Failure("DIST_VEHICLE_OVERLOAD",
                $"Vehicle capacity exceeded: load ({totalWeight}kg, {totalVolume}m3) > max ({vehicle.MaxWeightKg}kg, {vehicle.MaxVolumeM3}m3).");
        }

        var manifestNo = await repository.NextManifestNumberAsync(tenantId, clock.UtcNow.Year, ct);
        var manifest = new DispatchManifestRecord(
            Guid.NewGuid(), tenantId, warehouseId, vehicleId, routeId, manifestNo, driverName.Trim(),
            totalWeight, totalVolume, stops, ManifestStatus.Dispatched, clock.UtcNow, 0);

        await repository.SaveManifestAsync(manifest, ct);
        return Result<DispatchManifestRecord>.Success(manifest);
    }

    public async Task<Result<ProofOfDeliveryRecord>> RecordPodAsync(
        Guid tenantId,
        Guid manifestId,
        Guid deliveryOrderId,
        PodStatus status,
        string? recipientName,
        string? rejectionReason,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        var manifest = await repository.GetManifestByIdAsync(tenantId, manifestId, ct);
        if (manifest is null) return Result<ProofOfDeliveryRecord>.Failure("DIST_MANIFEST_NOT_FOUND", "Dispatch manifest not found.");

        if (!manifest.Stops.Any(s => s.DeliveryOrderId == deliveryOrderId))
        {
            return Result<ProofOfDeliveryRecord>.Failure("DIST_DO_NOT_ON_MANIFEST", "Delivery order is not assigned to this manifest.");
        }

        if (status == PodStatus.Delivered && string.IsNullOrWhiteSpace(recipientName))
        {
            return Result<ProofOfDeliveryRecord>.Failure("DIST_RECIPIENT_REQUIRED", "Recipient name is required for Delivered POD.");
        }

        if (status is PodStatus.PartialRejected or PodStatus.Failed && string.IsNullOrWhiteSpace(rejectionReason))
        {
            return Result<ProofOfDeliveryRecord>.Failure("DIST_REASON_REQUIRED", "Rejection/failure reason is mandatory for PartialRejected or Failed POD.");
        }

        var pod = new ProofOfDeliveryRecord(Guid.NewGuid(), tenantId, manifestId, deliveryOrderId, status, recipientName?.Trim(), rejectionReason?.Trim(), clock.UtcNow, actor);
        await repository.SavePodAsync(pod, ct);

        await repository.EnqueueOutboxAsync(new OutboxMessage(
            Guid.NewGuid(),
            tenantId,
            "distribution.pod.recorded",
            JsonSerializer.Serialize(new { pod.Id, pod.ManifestId, pod.DeliveryOrderId, Status = pod.Status.ToString(), pod.RecipientName, pod.RejectionReason, pod.DeliveredAtUtc }),
            correlationId,
            clock.UtcNow), ct);

        var recordedPods = await repository.ListPodsByManifestAsync(tenantId, manifestId, ct);
        if (manifest.Stops.All(s => recordedPods.Any(p => p.DeliveryOrderId == s.DeliveryOrderId)))
        {
            await repository.SaveManifestAsync(manifest with { Status = ManifestStatus.Completed, Version = manifest.Version + 1 }, ct);
        }

        return Result<ProofOfDeliveryRecord>.Success(pod);
    }

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) => repository.ListOutboxAsync(tenantId, ct);
}

public sealed class InMemoryDistributionRepository : IDistributionRepository
{
    private readonly ConcurrentDictionary<string, long> _sequences = new();
    private readonly ConcurrentDictionary<Guid, VehicleRecord> _vehicles = new();
    private readonly ConcurrentDictionary<Guid, RouteRecord> _routes = new();
    private readonly ConcurrentDictionary<Guid, DispatchManifestRecord> _manifests = new();
    private readonly ConcurrentDictionary<Guid, ProofOfDeliveryRecord> _pods = new();
    private readonly ConcurrentQueue<OutboxMessage> _outbox = new();

    public Task<string> NextManifestNumberAsync(Guid tenantId, int year, CancellationToken ct = default)
    {
        var seq = _sequences.AddOrUpdate($"{tenantId}:DSP:{year}", 1, (_, c) => c + 1);
        return Task.FromResult($"DSP-{year}-{seq:D6}");
    }

    public Task<VehicleRecord?> GetVehicleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _vehicles.TryGetValue(id, out var v) && v.TenantId == tenantId ? v : null);

    public Task SaveVehicleAsync(VehicleRecord vehicle, CancellationToken ct = default) { _vehicles[vehicle.Id] = vehicle; return Task.CompletedTask; }

    public Task<RouteRecord?> GetRouteByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _routes.TryGetValue(id, out var r) && r.TenantId == tenantId ? r : null);

    public Task SaveRouteAsync(RouteRecord route, CancellationToken ct = default) { _routes[route.Id] = route; return Task.CompletedTask; }

    public Task<DispatchManifestRecord?> GetManifestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _manifests.TryGetValue(id, out var m) && m.TenantId == tenantId ? m : null);

    public Task SaveManifestAsync(DispatchManifestRecord manifest, CancellationToken ct = default) { _manifests[manifest.Id] = manifest; return Task.CompletedTask; }

    public Task SavePodAsync(ProofOfDeliveryRecord pod, CancellationToken ct = default) { _pods[pod.Id] = pod; return Task.CompletedTask; }

    public Task<IReadOnlyList<ProofOfDeliveryRecord>> ListPodsByManifestAsync(Guid tenantId, Guid manifestId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProofOfDeliveryRecord>>(tenantId == Guid.Empty ? [] : _pods.Values.Where(p => p.TenantId == tenantId && p.ManifestId == manifestId).ToList());

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default) { _outbox.Enqueue(message); return Task.CompletedTask; }

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OutboxMessage>>(tenantId == Guid.Empty ? [] : _outbox.Where(m => m.TenantId == tenantId).ToList());
}
