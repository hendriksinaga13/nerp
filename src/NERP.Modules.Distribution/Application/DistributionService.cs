using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Distribution.Domain;

namespace NERP.Modules.Distribution.Application;

public interface IDistributionRepository
{
    Task<string> NextManifestNumberAsync(Guid tenantId, int year, CancellationToken ct = default);
    Task<VehicleRecord?> GetVehicleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<VehicleRecord?> GetVehicleByPlateAsync(Guid tenantId, string plateNumber, CancellationToken ct = default);
    Task<IReadOnlyList<VehicleRecord>> ListVehiclesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveVehicleAsync(VehicleRecord vehicle, CancellationToken ct = default);

    Task<RouteRecord?> GetRouteByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<RouteRecord?> GetRouteByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<RouteRecord>> ListRoutesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveRouteAsync(RouteRecord route, CancellationToken ct = default);

    Task<DispatchManifestRecord?> GetManifestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<DispatchManifestRecord>> ListManifestsAsync(Guid tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<DispatchManifestRecord>> ListActiveManifestsByVehicleAsync(Guid tenantId, Guid vehicleId, CancellationToken ct = default);
    Task SaveManifestAsync(DispatchManifestRecord manifest, CancellationToken ct = default);

    Task SavePodAsync(ProofOfDeliveryRecord pod, CancellationToken ct = default);
    Task<IReadOnlyList<ProofOfDeliveryRecord>> ListPodsByManifestAsync(Guid tenantId, Guid manifestId, CancellationToken ct = default);

    Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class DistributionService(IDistributionRepository repository, IClock clock)
{
    private readonly SemaphoreSlim[] _vehicleStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _manifestStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private SemaphoreSlim GetVehicleLock(Guid tenantId, Guid vehicleId) =>
        _vehicleStripes[(int)((uint)HashCode.Combine(tenantId, vehicleId) % (uint)_vehicleStripes.Length)];

    private SemaphoreSlim GetManifestLock(Guid tenantId, Guid manifestId) =>
        _manifestStripes[(int)((uint)HashCode.Combine(tenantId, manifestId) % (uint)_manifestStripes.Length)];

    public async Task<Result<VehicleRecord>> CreateVehicleAsync(Guid tenantId, string plateNumber, string vehicleType, decimal maxWeightKg, decimal maxVolumeM3, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<VehicleRecord>.Failure("TENANT_REQUIRED", "TenantId must be a non-empty GUID.");
        }

        if (string.IsNullOrWhiteSpace(plateNumber) || string.IsNullOrWhiteSpace(vehicleType) || maxWeightKg <= 0m || maxVolumeM3 <= 0m)
        {
            return Result<VehicleRecord>.Failure("DIST_INVALID_VEHICLE", "Plate number, vehicle type, and positive weight/volume capacities are required.");
        }

        var normalizedPlate = plateNumber.Trim().ToUpperInvariant();
        if (await repository.GetVehicleByPlateAsync(tenantId, normalizedPlate, ct) is not null)
        {
            return Result<VehicleRecord>.Failure("DIST_DUPLICATE_VEHICLE", $"Vehicle with plate '{normalizedPlate}' already exists.");
        }

        var v = new VehicleRecord(Guid.NewGuid(), tenantId, normalizedPlate, vehicleType.Trim(), maxWeightKg, maxVolumeM3, true);
        await repository.SaveVehicleAsync(v, ct);
        return Result<VehicleRecord>.Success(v);
    }

    public async Task<Result<RouteRecord>> CreateRouteAsync(Guid tenantId, string code, string name, string? territoryCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<RouteRecord>.Failure("TENANT_REQUIRED", "TenantId must be a non-empty GUID.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<RouteRecord>.Failure("DIST_INVALID_ROUTE", "Route code and name are required.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        if (await repository.GetRouteByCodeAsync(tenantId, normalizedCode, ct) is not null)
        {
            return Result<RouteRecord>.Failure("DIST_DUPLICATE_ROUTE", $"Route code '{normalizedCode}' already exists.");
        }

        var r = new RouteRecord(Guid.NewGuid(), tenantId, normalizedCode, name.Trim(), territoryCode?.Trim().ToUpperInvariant(), true);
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
        if (tenantId == Guid.Empty || warehouseId == Guid.Empty || vehicleId == Guid.Empty || routeId == Guid.Empty)
        {
            return Result<DispatchManifestRecord>.Failure("DIST_INVALID_MANIFEST", "TenantId, WarehouseId, VehicleId, and RouteId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(driverName) || stops is null || stops.Count == 0)
        {
            return Result<DispatchManifestRecord>.Failure("DIST_INVALID_MANIFEST", "Driver name and at least one delivery stop are required.");
        }

        var seenDoIds = new HashSet<Guid>();
        foreach (var stop in stops)
        {
            if (stop is null
                || stop.DeliveryOrderId == Guid.Empty
                || string.IsNullOrWhiteSpace(stop.CustomerName)
                || stop.WeightKg < 0m
                || stop.VolumeM3 < 0m)
            {
                return Result<DispatchManifestRecord>.Failure("DIST_INVALID_STOP", "Each manifest stop requires a valid DeliveryOrderId, customer name, and non-negative weight/volume.");
            }

            if (!seenDoIds.Add(stop.DeliveryOrderId))
            {
                return Result<DispatchManifestRecord>.Failure("DIST_DUPLICATE_STOP", $"Duplicate DeliveryOrderId {stop.DeliveryOrderId} in dispatch manifest stops.");
            }
        }

        var vehicleLock = GetVehicleLock(tenantId, vehicleId);
        await vehicleLock.WaitAsync(ct);
        try
        {
            var vehicle = await repository.GetVehicleByIdAsync(tenantId, vehicleId, ct);
            if (vehicle is null) return Result<DispatchManifestRecord>.Failure("DIST_VEHICLE_NOT_FOUND", "Vehicle not found in tenant scope.");
            if (!vehicle.IsActive) return Result<DispatchManifestRecord>.Failure("DIST_VEHICLE_INACTIVE", "Vehicle is inactive.");

            var route = await repository.GetRouteByIdAsync(tenantId, routeId, ct);
            if (route is null) return Result<DispatchManifestRecord>.Failure("DIST_ROUTE_NOT_FOUND", "Route not found in tenant scope.");
            if (!route.IsActive) return Result<DispatchManifestRecord>.Failure("DIST_ROUTE_INACTIVE", "Route is inactive.");

            var activeManifests = await repository.ListActiveManifestsByVehicleAsync(tenantId, vehicleId, ct);
            if (activeManifests.Count > 0)
            {
                return Result<DispatchManifestRecord>.Failure("DIST_VEHICLE_BUSY", $"Vehicle '{vehicle.PlateNumber}' is already assigned to active manifest '{activeManifests[0].ManifestNumber}'.");
            }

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
        finally
        {
            vehicleLock.Release();
        }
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
        if (tenantId == Guid.Empty || manifestId == Guid.Empty || deliveryOrderId == Guid.Empty)
        {
            return Result<ProofOfDeliveryRecord>.Failure("DIST_INVALID_POD", "TenantId, ManifestId, and DeliveryOrderId must be non-empty GUIDs.");
        }

        var manifestLock = GetManifestLock(tenantId, manifestId);
        await manifestLock.WaitAsync(ct);
        try
        {
            var manifest = await repository.GetManifestByIdAsync(tenantId, manifestId, ct);
            if (manifest is null) return Result<ProofOfDeliveryRecord>.Failure("DIST_MANIFEST_NOT_FOUND", "Dispatch manifest not found.");

            if (manifest.Status == ManifestStatus.Completed)
            {
                return Result<ProofOfDeliveryRecord>.Failure("DIST_MANIFEST_COMPLETED", $"Manifest '{manifest.ManifestNumber}' is already completed.");
            }

            if (!manifest.Stops.Any(s => s.DeliveryOrderId == deliveryOrderId))
            {
                return Result<ProofOfDeliveryRecord>.Failure("DIST_DO_NOT_ON_MANIFEST", "Delivery order is not assigned to this manifest.");
            }

            var existingPods = await repository.ListPodsByManifestAsync(tenantId, manifestId, ct);
            if (existingPods.Any(p => p.DeliveryOrderId == deliveryOrderId))
            {
                return Result<ProofOfDeliveryRecord>.Failure("DIST_DUPLICATE_POD", $"Proof of delivery has already been recorded for delivery order {deliveryOrderId}.");
            }

            // BUG-P2-11: Recipient name is mandatory whenever any goods are handed over (Delivered or PartialRejected)
            if (status is PodStatus.Delivered or PodStatus.PartialRejected && string.IsNullOrWhiteSpace(recipientName))
            {
                return Result<ProofOfDeliveryRecord>.Failure("DIST_RECIPIENT_REQUIRED", $"Recipient name is required for {status} POD.");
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
        finally
        {
            manifestLock.Release();
        }
    }

    public Task<IReadOnlyList<VehicleRecord>> ListVehiclesAsync(Guid tenantId, CancellationToken ct = default) => repository.ListVehiclesAsync(tenantId, ct);
    public Task<IReadOnlyList<RouteRecord>> ListRoutesAsync(Guid tenantId, CancellationToken ct = default) => repository.ListRoutesAsync(tenantId, ct);
    public Task<IReadOnlyList<DispatchManifestRecord>> ListManifestsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListManifestsAsync(tenantId, ct);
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

    public Task<VehicleRecord?> GetVehicleByPlateAsync(Guid tenantId, string plateNumber, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _vehicles.Values.FirstOrDefault(v => v.TenantId == tenantId && string.Equals(v.PlateNumber, plateNumber, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<VehicleRecord>> ListVehiclesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VehicleRecord>>(tenantId == Guid.Empty ? [] : _vehicles.Values.Where(v => v.TenantId == tenantId).OrderBy(v => v.PlateNumber).ToList());

    public Task SaveVehicleAsync(VehicleRecord vehicle, CancellationToken ct = default) { _vehicles[vehicle.Id] = vehicle; return Task.CompletedTask; }

    public Task<RouteRecord?> GetRouteByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _routes.TryGetValue(id, out var r) && r.TenantId == tenantId ? r : null);

    public Task<RouteRecord?> GetRouteByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _routes.Values.FirstOrDefault(r => r.TenantId == tenantId && string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<RouteRecord>> ListRoutesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RouteRecord>>(tenantId == Guid.Empty ? [] : _routes.Values.Where(r => r.TenantId == tenantId).OrderBy(r => r.Code).ToList());

    public Task SaveRouteAsync(RouteRecord route, CancellationToken ct = default) { _routes[route.Id] = route; return Task.CompletedTask; }

    public Task<DispatchManifestRecord?> GetManifestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _manifests.TryGetValue(id, out var m) && m.TenantId == tenantId ? m : null);

    public Task<IReadOnlyList<DispatchManifestRecord>> ListManifestsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DispatchManifestRecord>>(tenantId == Guid.Empty ? [] : _manifests.Values.Where(m => m.TenantId == tenantId).OrderByDescending(m => m.DispatchedAtUtc).ToList());

    public Task<IReadOnlyList<DispatchManifestRecord>> ListActiveManifestsByVehicleAsync(Guid tenantId, Guid vehicleId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DispatchManifestRecord>>(tenantId == Guid.Empty ? [] : _manifests.Values.Where(m => m.TenantId == tenantId && m.VehicleId == vehicleId && m.Status == ManifestStatus.Dispatched).ToList());

    public Task SaveManifestAsync(DispatchManifestRecord manifest, CancellationToken ct = default) { _manifests[manifest.Id] = manifest; return Task.CompletedTask; }

    public Task SavePodAsync(ProofOfDeliveryRecord pod, CancellationToken ct = default) { _pods[pod.Id] = pod; return Task.CompletedTask; }

    public Task<IReadOnlyList<ProofOfDeliveryRecord>> ListPodsByManifestAsync(Guid tenantId, Guid manifestId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ProofOfDeliveryRecord>>(tenantId == Guid.Empty ? [] : _pods.Values.Where(p => p.TenantId == tenantId && p.ManifestId == manifestId).ToList());

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default) { _outbox.Enqueue(message); return Task.CompletedTask; }

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OutboxMessage>>(tenantId == Guid.Empty ? [] : _outbox.Where(m => m.TenantId == tenantId).ToList());
}
