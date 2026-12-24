using NERP.Domain.Shared;
using NERP.Modules.Distribution.Application;
using NERP.Modules.Distribution.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresDistributionRepository(PostgresDocumentStore store) : IDistributionRepository
{
    private const string Mod = "distribution";

    public async Task<string> NextManifestNumberAsync(Guid tenantId, int year, CancellationToken ct = default)
    {
        var seq = await store.NextSequenceAsync(tenantId, $"DIST:DSP:{year}", ct);
        return $"DSP-{year}-{seq:D6}";
    }

    public Task<VehicleRecord?> GetVehicleByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<VehicleRecord>(tenantId, Mod, "vehicle", id.ToString("D"), ct);

    public Task<VehicleRecord?> GetVehicleByPlateAsync(Guid tenantId, string plateNumber, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<VehicleRecord>(tenantId, Mod, "vehicle", plateNumber.Trim().ToUpperInvariant(), ct);

    public async Task<IReadOnlyList<VehicleRecord>> ListVehiclesAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<VehicleRecord>(tenantId, Mod, "vehicle", ct)).OrderBy(v => v.PlateNumber).ToList();

    public Task SaveVehicleAsync(VehicleRecord vehicle, CancellationToken ct = default) =>
        store.UpsertAsync(vehicle.TenantId, Mod, "vehicle", vehicle.Id.ToString("D"), vehicle, naturalKey: vehicle.PlateNumber.Trim().ToUpperInvariant(), ct: ct);

    public Task<RouteRecord?> GetRouteByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<RouteRecord>(tenantId, Mod, "route", id.ToString("D"), ct);

    public Task<RouteRecord?> GetRouteByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<RouteRecord>(tenantId, Mod, "route", code.Trim().ToUpperInvariant(), ct);

    public async Task<IReadOnlyList<RouteRecord>> ListRoutesAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<RouteRecord>(tenantId, Mod, "route", ct)).OrderBy(r => r.Code).ToList();

    public Task SaveRouteAsync(RouteRecord route, CancellationToken ct = default) =>
        store.UpsertAsync(route.TenantId, Mod, "route", route.Id.ToString("D"), route, naturalKey: route.Code.Trim().ToUpperInvariant(), ct: ct);

    public Task<DispatchManifestRecord?> GetManifestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<DispatchManifestRecord>(tenantId, Mod, "manifest", id.ToString("D"), ct);

    public async Task<IReadOnlyList<DispatchManifestRecord>> ListManifestsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<DispatchManifestRecord>(tenantId, Mod, "manifest", ct)).OrderByDescending(m => m.DispatchedAtUtc).ToList();

    public async Task<IReadOnlyList<DispatchManifestRecord>> ListActiveManifestsByVehicleAsync(Guid tenantId, Guid vehicleId, CancellationToken ct = default)
    {
        var manifests = await store.ListByParentAsync<DispatchManifestRecord>(tenantId, Mod, "manifest", vehicleId.ToString("D"), ct);
        return manifests.Where(m => m.Status == ManifestStatus.Dispatched).ToList();
    }

    public Task SaveManifestAsync(DispatchManifestRecord manifest, CancellationToken ct = default) =>
        store.UpsertAsync(manifest.TenantId, Mod, "manifest", manifest.Id.ToString("D"), manifest, parentId: manifest.VehicleId.ToString("D"), ct: ct);

    public Task SavePodAsync(ProofOfDeliveryRecord pod, CancellationToken ct = default) =>
        store.UpsertAsync(pod.TenantId, Mod, "pod", pod.Id.ToString("D"), pod, parentId: pod.ManifestId.ToString("D"), ct: ct);

    public async Task<IReadOnlyList<ProofOfDeliveryRecord>> ListPodsByManifestAsync(Guid tenantId, Guid manifestId, CancellationToken ct = default) =>
        await store.ListByParentAsync<ProofOfDeliveryRecord>(tenantId, Mod, "pod", manifestId.ToString("D"), ct);

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default) =>
        store.EnqueueOutboxAsync(message, ct);

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        store.ListOutboxAsync(tenantId, ct);
}
