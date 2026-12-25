using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for the 6 sales.* commercial orchestration tables
/// (Waves SPI-1..SPI-6 — ADR-033, fail-closed RLS + Composite Tenant FKs).
/// </summary>
public sealed class PostgresSalesCommercialRepository(IDbContextFactory<NerpPostgresDbContext> factory) : ISalesCommercialRepository
{
    private async Task UpsertAsync<T>(T entity, Func<NerpPostgresDbContext, DbSet<T>> setSelector, Guid tenantId, Guid id, CancellationToken ct) where T : class, ITenantScoped
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var set = setSelector(db);
        var exists = await set.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && EF.Property<Guid>(x, "Id") == id, ct);
        if (exists) set.Update(entity); else set.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveCartAsync(SalesCartRecord rec, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVer = await db.SalesCarts.AsNoTracking()
            .Where(x => x.TenantId == rec.TenantId && x.Id == rec.Id)
            .Select(x => (long?)x.Version).FirstOrDefaultAsync(ct);
        if (existingVer.HasValue)
        {
            db.SalesCarts.Update(rec);
            db.Entry(rec).Property(x => x.Version).OriginalValue = existingVer.Value;
        }
        else db.SalesCarts.Add(rec);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SalesCartRecord?> GetCartByIdAsync(Guid tenantId, Guid cartId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCarts.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == cartId, ct);
    }

    public Task SaveCartLineAsync(SalesCartLineRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.SalesCartLines, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<SalesCartLineRecord>> ListCartLinesAsync(Guid tenantId, Guid cartId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCartLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.CartId == cartId).OrderBy(x => x.LineNo).ToListAsync(ct);
    }

    public Task SaveSnapshotAsync(SalesCommercialSnapshotRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.SalesCommercialSnapshots, rec.TenantId, rec.Id, ct);

    public async Task<SalesCommercialSnapshotRecord?> GetSnapshotByIdAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCommercialSnapshots.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == snapshotId, ct);
    }

    public async Task<SalesCommercialSnapshotRecord?> GetSnapshotByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCommercialSnapshots.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey, ct);
    }

    public async Task<IReadOnlyList<SalesCommercialSnapshotRecord>> ListSnapshotsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCommercialSnapshots.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public Task SaveSnapshotLineAsync(SalesCommercialSnapshotLineRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.SalesCommercialSnapshotLines, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<SalesCommercialSnapshotLineRecord>> ListSnapshotLinesAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCommercialSnapshotLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.SnapshotId == snapshotId).OrderBy(x => x.LineNo).ToListAsync(ct);
    }

    public Task SaveOverrideAsync(SalesCommercialOverrideRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.SalesCommercialOverrides, rec.TenantId, rec.Id, ct);

    public async Task<SalesCommercialOverrideRecord?> GetOverrideByIdAsync(Guid tenantId, Guid overrideId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCommercialOverrides.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == overrideId, ct);
    }

    public async Task<IReadOnlyList<SalesCommercialOverrideRecord>> ListOverridesBySnapshotAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesCommercialOverrides.AsNoTracking().Where(x => x.TenantId == tenantId && x.SnapshotId == snapshotId).OrderBy(x => x.DecidedAtUtc).ToListAsync(ct);
    }

    public Task SaveReturnLinkAsync(SalesReturnCommercialLinkRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.SalesReturnCommercialLinks, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<SalesReturnCommercialLinkRecord>> ListReturnLinksBySnapshotAsync(Guid tenantId, Guid originalSnapshotId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.SalesReturnCommercialLinks.AsNoTracking().Where(x => x.TenantId == tenantId && x.OriginalSnapshotId == originalSnapshotId).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    }
}
