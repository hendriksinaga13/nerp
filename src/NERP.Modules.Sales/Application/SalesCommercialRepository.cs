using System.Collections.Concurrent;
using NERP.Modules.Sales.Domain;

namespace NERP.Modules.Sales.Application;

public interface ISalesCommercialRepository
{
    Task SaveCartAsync(SalesCartRecord rec, CancellationToken ct = default);
    Task<SalesCartRecord?> GetCartByIdAsync(Guid tenantId, Guid cartId, CancellationToken ct = default);

    Task SaveCartLineAsync(SalesCartLineRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<SalesCartLineRecord>> ListCartLinesAsync(Guid tenantId, Guid cartId, CancellationToken ct = default);

    Task SaveSnapshotAsync(SalesCommercialSnapshotRecord rec, CancellationToken ct = default);
    Task<SalesCommercialSnapshotRecord?> GetSnapshotByIdAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default);
    Task<SalesCommercialSnapshotRecord?> GetSnapshotByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task<IReadOnlyList<SalesCommercialSnapshotRecord>> ListSnapshotsAsync(Guid tenantId, CancellationToken ct = default);

    Task SaveSnapshotLineAsync(SalesCommercialSnapshotLineRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<SalesCommercialSnapshotLineRecord>> ListSnapshotLinesAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default);

    Task SaveOverrideAsync(SalesCommercialOverrideRecord rec, CancellationToken ct = default);
    Task<SalesCommercialOverrideRecord?> GetOverrideByIdAsync(Guid tenantId, Guid overrideId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesCommercialOverrideRecord>> ListOverridesBySnapshotAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default);

    Task SaveReturnLinkAsync(SalesReturnCommercialLinkRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<SalesReturnCommercialLinkRecord>> ListReturnLinksBySnapshotAsync(Guid tenantId, Guid originalSnapshotId, CancellationToken ct = default);
}

public sealed class InMemorySalesCommercialRepository : ISalesCommercialRepository
{
    private readonly ConcurrentDictionary<(Guid, Guid), SalesCartRecord> _carts = new();
    private readonly ConcurrentDictionary<(Guid, Guid), SalesCartLineRecord> _cartLines = new();
    private readonly ConcurrentDictionary<(Guid, Guid), SalesCommercialSnapshotRecord> _snaps = new();
    private readonly ConcurrentDictionary<(Guid, Guid), SalesCommercialSnapshotLineRecord> _snapLines = new();
    private readonly ConcurrentDictionary<(Guid, Guid), SalesCommercialOverrideRecord> _overrides = new();
    private readonly ConcurrentDictionary<(Guid, Guid), SalesReturnCommercialLinkRecord> _retLinks = new();

    public Task SaveCartAsync(SalesCartRecord rec, CancellationToken ct = default) { _carts[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<SalesCartRecord?> GetCartByIdAsync(Guid tenantId, Guid cartId, CancellationToken ct = default) => Task.FromResult(_carts.TryGetValue((tenantId, cartId), out var r) ? r : null);

    public Task SaveCartLineAsync(SalesCartLineRecord rec, CancellationToken ct = default) { _cartLines[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<SalesCartLineRecord>> ListCartLinesAsync(Guid tenantId, Guid cartId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SalesCartLineRecord>>(_cartLines.Values.Where(x => x.TenantId == tenantId && x.CartId == cartId).OrderBy(x => x.LineNo).ToList());

    public Task SaveSnapshotAsync(SalesCommercialSnapshotRecord rec, CancellationToken ct = default) { _snaps[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<SalesCommercialSnapshotRecord?> GetSnapshotByIdAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default) => Task.FromResult(_snaps.TryGetValue((tenantId, snapshotId), out var r) ? r : null);
    public Task<SalesCommercialSnapshotRecord?> GetSnapshotByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) => Task.FromResult(_snaps.Values.FirstOrDefault(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey));
    public Task<IReadOnlyList<SalesCommercialSnapshotRecord>> ListSnapshotsAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SalesCommercialSnapshotRecord>>(_snaps.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAtUtc).ToList());

    public Task SaveSnapshotLineAsync(SalesCommercialSnapshotLineRecord rec, CancellationToken ct = default) { _snapLines[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<SalesCommercialSnapshotLineRecord>> ListSnapshotLinesAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SalesCommercialSnapshotLineRecord>>(_snapLines.Values.Where(x => x.TenantId == tenantId && x.SnapshotId == snapshotId).OrderBy(x => x.LineNo).ToList());

    public Task SaveOverrideAsync(SalesCommercialOverrideRecord rec, CancellationToken ct = default) { _overrides[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<SalesCommercialOverrideRecord?> GetOverrideByIdAsync(Guid tenantId, Guid overrideId, CancellationToken ct = default) => Task.FromResult(_overrides.TryGetValue((tenantId, overrideId), out var r) ? r : null);
    public Task<IReadOnlyList<SalesCommercialOverrideRecord>> ListOverridesBySnapshotAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SalesCommercialOverrideRecord>>(_overrides.Values.Where(x => x.TenantId == tenantId && x.SnapshotId == snapshotId).OrderBy(x => x.DecidedAtUtc).ToList());

    public Task SaveReturnLinkAsync(SalesReturnCommercialLinkRecord rec, CancellationToken ct = default) { _retLinks[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<SalesReturnCommercialLinkRecord>> ListReturnLinksBySnapshotAsync(Guid tenantId, Guid originalSnapshotId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SalesReturnCommercialLinkRecord>>(_retLinks.Values.Where(x => x.TenantId == tenantId && x.OriginalSnapshotId == originalSnapshotId).OrderBy(x => x.CreatedAtUtc).ToList());
}
