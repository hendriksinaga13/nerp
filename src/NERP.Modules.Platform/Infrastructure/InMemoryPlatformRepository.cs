using System.Collections.Concurrent;
using NERP.Modules.Platform.Application;
using NERP.Modules.Platform.Domain;

namespace NERP.Modules.Platform.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated repository mirroring PostgreSQL RLS behavior for Phase 2 verification.
/// Replaced/backed by EF Core + Npgsql DbContext with SET LOCAL app.current_tenant_id when PostgreSQL is attached.
/// </summary>
public sealed class InMemoryPlatformRepository : IPlatformRepository
{
    private readonly ConcurrentDictionary<Guid, Tenant> _tenants = new();
    private readonly ConcurrentDictionary<Guid, LegalEntity> _legalEntities = new();
    private readonly ConcurrentDictionary<Guid, Branch> _branches = new();
    private readonly ConcurrentDictionary<Guid, Warehouse> _warehouses = new();
    private readonly ConcurrentQueue<AuditLogEntry> _auditLogs = new();

    public Task<Tenant?> GetTenantByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tenants.Values.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tenants.TryGetValue(tenantId, out var t) ? t : null);

    public Task<int> CountTenantsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_tenants.Count);

    public Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken = default)
    {
        _tenants[tenant.Id] = tenant;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<IReadOnlyList<LegalEntity>>([]);
        }

        IReadOnlyList<LegalEntity> list = _legalEntities.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList();
        return Task.FromResult(list);
    }

    public Task<LegalEntity?> GetLegalEntityAsync(Guid tenantId, Guid legalEntityId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<LegalEntity?>(null);
        }

        return Task.FromResult(_legalEntities.TryGetValue(legalEntityId, out var le) && le.TenantId == tenantId ? le : null);
    }

    public Task AddLegalEntityAsync(LegalEntity legalEntity, CancellationToken cancellationToken = default)
    {
        _legalEntities[legalEntity.Id] = legalEntity;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Branch>> ListBranchesAsync(Guid tenantId, Guid? legalEntityId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<IReadOnlyList<Branch>>([]);
        }

        IReadOnlyList<Branch> list = _branches.Values
            .Where(x => x.TenantId == tenantId && (!legalEntityId.HasValue || x.LegalEntityId == legalEntityId.Value))
            .OrderBy(x => x.Code)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<Branch?> GetBranchAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<Branch?>(null);
        }

        return Task.FromResult(_branches.TryGetValue(branchId, out var b) && b.TenantId == tenantId ? b : null);
    }

    public Task AddBranchAsync(Branch branch, CancellationToken cancellationToken = default)
    {
        _branches[branch.Id] = branch;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(Guid tenantId, Guid? branchId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<IReadOnlyList<Warehouse>>([]);
        }

        IReadOnlyList<Warehouse> list = _warehouses.Values
            .Where(x => x.TenantId == tenantId && (!branchId.HasValue || x.BranchId == branchId.Value))
            .OrderBy(x => x.Code)
            .ToList();
        return Task.FromResult(list);
    }

    public Task AddWarehouseAsync(Warehouse warehouse, CancellationToken cancellationToken = default)
    {
        _warehouses[warehouse.Id] = warehouse;
        return Task.CompletedTask;
    }

    public Task AppendAuditLogAsync(AuditLogEntry entry, CancellationToken cancellationToken = default)
    {
        _auditLogs.Enqueue(entry);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditLogEntry>> ListAuditLogsAsync(Guid tenantId, int limit, CancellationToken cancellationToken = default) =>
        QueryAuditLogsAsync(tenantId, new AuditLogQuery(Limit: limit), cancellationToken);

    public Task<IReadOnlyList<AuditLogEntry>> QueryAuditLogsAsync(Guid tenantId, AuditLogQuery query, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<IReadOnlyList<AuditLogEntry>>([]);
        }

        IEnumerable<AuditLogEntry> items = _auditLogs.Where(x => x.TenantId == tenantId);

        if (query.FromUtc.HasValue)
        {
            items = items.Where(x => x.OccurredAtUtc >= query.FromUtc.Value);
        }

        if (query.ToUtc.HasValue)
        {
            items = items.Where(x => x.OccurredAtUtc <= query.ToUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var actionFilter = query.Action.Trim();
            items = items.Where(x => x.Action.Contains(actionFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            var entityFilter = query.EntityType.Trim();
            items = items.Where(x => string.Equals(x.EntityType, entityFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            items = items.Where(x =>
                x.Action.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.EntityType.Contains(search, StringComparison.OrdinalIgnoreCase)
                || x.EntityId.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(x.Reason) && x.Reason.Contains(search, StringComparison.OrdinalIgnoreCase))
                || x.CorrelationId.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        IReadOnlyList<AuditLogEntry> list = items
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(Math.Clamp(query.Limit, 1, 500))
            .ToList();
        return Task.FromResult(list);
    }
}
