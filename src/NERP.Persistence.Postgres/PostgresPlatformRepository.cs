using Microsoft.EntityFrameworkCore;
using NERP.Modules.Platform.Application;
using NERP.Modules.Platform.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresPlatformRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IPlatformRepository
{
    public async Task<Tenant?> GetTenantByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Code == code, cancellationToken);
    }

    public async Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
    }

    public async Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.LegalEntities.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(cancellationToken);
    }

    public async Task<LegalEntity?> GetLegalEntityAsync(Guid tenantId, Guid legalEntityId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.LegalEntities.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == legalEntityId, cancellationToken);
    }

    public async Task AddLegalEntityAsync(LegalEntity legalEntity, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.LegalEntities.Add(legalEntity);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Branch>> ListBranchesAsync(Guid tenantId, Guid? legalEntityId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Branches.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (legalEntityId.HasValue) query = query.Where(x => x.LegalEntityId == legalEntityId.Value);
        return await query.OrderBy(x => x.Code).ToListAsync(cancellationToken);
    }

    public async Task<Branch?> GetBranchAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Branches.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == branchId, cancellationToken);
    }

    public async Task AddBranchAsync(Branch branch, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Branches.Add(branch);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(Guid tenantId, Guid? branchId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var query = db.Warehouses.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        return await query.OrderBy(x => x.Code).ToListAsync(cancellationToken);
    }

    public async Task AddWarehouseAsync(Warehouse warehouse, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AppendAuditLogAsync(AuditLogEntry entry, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.AuditLogs.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> ListAuditLogsAsync(Guid tenantId, int limit, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.AuditLogs.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(Math.Clamp(limit, 1, 500))
            .ToListAsync(cancellationToken);
    }
}
