using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NERP.Modules.SfaSync.Application;
using NERP.Modules.SfaSync.Domain;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for sfa.* tables (Wave DB-2):
/// sfa.sync_policies, sfa.inbox_events, sfa.conflict_tickets, and sfa.device_sync_health.
/// </summary>
public sealed class PostgresSfaSyncRepository(IDbContextFactory<NerpPostgresDbContext> factory) : ISfaSyncRepository
{
    public async Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.SfaSyncPolicies.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (existing is not null) return existing;

        var defaultPolicy = new OfflineSyncPolicy(tenantId, 24, 25_000_000m, DateTimeOffset.UtcNow);
        await SavePolicyAsync(defaultPolicy, ct);
        return defaultPolicy;
    }

    public async Task SavePolicyAsync(OfflineSyncPolicy policy, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SfaSyncPolicies.AsNoTracking()
            .AnyAsync(x => x.TenantId == policy.TenantId, ct);
        if (!exists) db.SfaSyncPolicies.Add(policy);
        else db.SfaSyncPolicies.Update(policy);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SyncInboxEvent?> GetInboxEventByClientIdAsync(Guid tenantId, Guid deviceId, Guid clientEventId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SfaInboxEvents.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.DeviceId == deviceId && x.ClientEventId == clientEventId, ct);
    }

    public async Task<SyncInboxEvent?> GetInboxEventByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SfaInboxEvents.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<SyncInboxEvent>> ListInboxEventsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SfaInboxEvents.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.ReceivedAtUtc)
            .ToListAsync(ct);
    }

    public async Task SaveInboxEventAsync(SyncInboxEvent ev, CancellationToken ct = default)
    {
        var safePayload = NormalizeJsonb(ev.PayloadJson);
        var normalized = safePayload == ev.PayloadJson ? ev : ev with { PayloadJson = safePayload };

        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SfaInboxEvents.AsNoTracking()
            .AnyAsync(x => x.TenantId == normalized.TenantId && x.Id == normalized.Id, ct);
        if (!exists) db.SfaInboxEvents.Add(normalized);
        else db.SfaInboxEvents.Update(normalized);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SfaConflictTickets.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.SfaConflictTickets.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (onlyOpen.HasValue) q = q.Where(x => onlyOpen.Value ? !x.IsResolved : x.IsResolved);
        return await q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<int> CountOpenConflictsByDeviceAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || deviceId == Guid.Empty) return 0;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SfaConflictTickets.AsNoTracking()
            .CountAsync(x => x.TenantId == tenantId && x.DeviceId == deviceId && !x.IsResolved, ct);
    }

    public async Task SaveConflictAsync(SyncConflictTicket ticket, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SfaConflictTickets.AsNoTracking()
            .AnyAsync(x => x.TenantId == ticket.TenantId && x.Id == ticket.Id, ct);
        if (!exists) db.SfaConflictTickets.Add(ticket);
        else db.SfaConflictTickets.Update(ticket);
        await db.SaveChangesAsync(ct);
    }

    public async Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SfaDeviceSyncHealths.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.DeviceId == deviceId, ct);
    }

    public async Task SaveDeviceHealthAsync(DeviceSyncHealth health, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.SfaDeviceSyncHealths.AsNoTracking()
            .AnyAsync(x => x.TenantId == health.TenantId && x.DeviceId == health.DeviceId, ct);
        if (!exists) db.SfaDeviceSyncHealths.Add(health);
        else db.SfaDeviceSyncHealths.Update(health);
        await db.SaveChangesAsync(ct);
    }

    private static string NormalizeJsonb(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "{}";
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return raw;
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new { raw });
        }
    }
}
