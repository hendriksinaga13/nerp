using NERP.Modules.SfaSync.Application;
using NERP.Modules.SfaSync.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresSfaSyncRepository(PostgresDocumentStore store) : ISfaSyncRepository
{
    private const string Mod = "sfa";

    public async Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default)
    {
        var existing = await store.GetByIdAsync<OfflineSyncPolicy>(tenantId, Mod, "policy", tenantId.ToString("D"), ct);
        if (existing is not null) return existing;

        var defaultPolicy = new OfflineSyncPolicy(tenantId, 24, 25_000_000m, DateTimeOffset.UtcNow);
        await SavePolicyAsync(defaultPolicy, ct);
        return defaultPolicy;
    }

    public Task SavePolicyAsync(OfflineSyncPolicy policy, CancellationToken ct = default) =>
        store.UpsertAsync(policy.TenantId, Mod, "policy", policy.TenantId.ToString("D"), policy, ct: ct);

    public Task<SyncInboxEvent?> GetInboxEventByClientIdAsync(Guid tenantId, Guid deviceId, Guid clientEventId, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<SyncInboxEvent>(tenantId, Mod, "inbox_event", $"{deviceId:D}:{clientEventId:D}", ct);

    public Task<SyncInboxEvent?> GetInboxEventByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<SyncInboxEvent>(tenantId, Mod, "inbox_event", id.ToString("D"), ct);

    public async Task<IReadOnlyList<SyncInboxEvent>> ListInboxEventsAsync(Guid tenantId, CancellationToken ct = default) =>
        await store.ListAsync<SyncInboxEvent>(tenantId, Mod, "inbox_event", ct);

    public Task SaveInboxEventAsync(SyncInboxEvent ev, CancellationToken ct = default) =>
        store.UpsertAsync(ev.TenantId, Mod, "inbox_event", ev.Id.ToString("D"), ev, naturalKey: $"{ev.DeviceId:D}:{ev.ClientEventId:D}", parentId: ev.DeviceId.ToString("D"), ct: ct);

    public Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<SyncConflictTicket>(tenantId, Mod, "conflict", id.ToString("D"), ct);

    public async Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default)
    {
        var conflicts = await store.ListAsync<SyncConflictTicket>(tenantId, Mod, "conflict", ct);
        return conflicts.Where(c => !onlyOpen.HasValue || (onlyOpen.Value ? !c.IsResolved : c.IsResolved)).ToList();
    }

    public Task SaveConflictAsync(SyncConflictTicket ticket, CancellationToken ct = default) =>
        store.UpsertAsync(ticket.TenantId, Mod, "conflict", ticket.Id.ToString("D"), ticket, ct: ct);

    public Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default) =>
        store.GetByIdAsync<DeviceSyncHealth>(tenantId, Mod, "device_health", deviceId.ToString("D"), ct);

    public Task SaveDeviceHealthAsync(DeviceSyncHealth health, CancellationToken ct = default) =>
        store.UpsertAsync(health.TenantId, Mod, "device_health", health.DeviceId.ToString("D"), health, ct: ct);
}
