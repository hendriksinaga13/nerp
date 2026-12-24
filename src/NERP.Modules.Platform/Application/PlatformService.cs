using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Platform.Domain;

namespace NERP.Modules.Platform.Application;

public interface IPlatformRepository
{
    Task<Tenant?> GetTenantByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<int> CountTenantsAsync(CancellationToken cancellationToken = default);
    Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<LegalEntity?> GetLegalEntityAsync(Guid tenantId, Guid legalEntityId, CancellationToken cancellationToken = default);
    Task AddLegalEntityAsync(LegalEntity legalEntity, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Branch>> ListBranchesAsync(Guid tenantId, Guid? legalEntityId, CancellationToken cancellationToken = default);
    Task<Branch?> GetBranchAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken = default);
    Task AddBranchAsync(Branch branch, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(Guid tenantId, Guid? branchId, CancellationToken cancellationToken = default);
    Task AddWarehouseAsync(Warehouse warehouse, CancellationToken cancellationToken = default);

    Task AppendAuditLogAsync(AuditLogEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditLogEntry>> ListAuditLogsAsync(Guid tenantId, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditLogEntry>> QueryAuditLogsAsync(Guid tenantId, AuditLogQuery query, CancellationToken cancellationToken = default);
}

public sealed record AuditLogQuery(
    string? Action = null,
    string? EntityType = null,
    string? Search = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Limit = 100);

public sealed record AuditContext(Guid TenantId, Guid? ActorUserId, string? DeviceId, string CorrelationId, string? IpAddress);

public sealed class PlatformService(IPlatformRepository repository, IClock clock)
{
    public async Task<Result<Tenant>> ProvisionTenantAsync(
        string code,
        string name,
        string createdBy,
        string isolationTier = "SHARED_RLS",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<Tenant>.Failure("PLATFORM_INVALID_TENANT", "Tenant code and name are required.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        var existing = await repository.GetTenantByCodeAsync(normalizedCode, cancellationToken);
        if (existing is not null)
        {
            return Result<Tenant>.Success(existing);
        }

        var tenant = new Tenant(
            Guid.NewGuid(),
            normalizedCode,
            name.Trim(),
            isolationTier,
            true,
            0,
            clock.UtcNow,
            string.IsNullOrWhiteSpace(createdBy) ? "system" : createdBy.Trim());

        await repository.AddTenantAsync(tenant, cancellationToken);
        return Result<Tenant>.Success(tenant);
    }

    public Task<Tenant?> ResolveTenantByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(code)
            ? Task.FromResult<Tenant?>(null)
            : repository.GetTenantByCodeAsync(code.Trim().ToUpperInvariant(), cancellationToken);

    public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        tenantId == Guid.Empty
            ? Task.FromResult<Tenant?>(null)
            : repository.GetTenantByIdAsync(tenantId, cancellationToken);

    public Task<int> CountTenantsAsync(CancellationToken cancellationToken = default) =>
        repository.CountTenantsAsync(cancellationToken);

    public async Task<Result<LegalEntity>> CreateLegalEntityAsync(
        AuditContext ctx,
        string code,
        string name,
        string? taxId,
        string baseCurrency,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        if (ctx.TenantId == Guid.Empty)
        {
            return Result<LegalEntity>.Failure("TENANT_REQUIRED", "Authenticated tenant context is required.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<LegalEntity>.Failure("PLATFORM_INVALID_LEGAL_ENTITY", "Legal entity code and name are required.");
        }

        var normalizedCurrency = string.IsNullOrWhiteSpace(baseCurrency) ? "IDR" : baseCurrency.Trim().ToUpperInvariant();
        if (normalizedCurrency.Length != 3 || !normalizedCurrency.All(char.IsAsciiLetterUpper))
        {
            return Result<LegalEntity>.Failure("PLATFORM_INVALID_CURRENCY", "Base currency must be a 3-letter ISO 4217 code.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        var existingEntities = await repository.ListLegalEntitiesAsync(ctx.TenantId, cancellationToken);
        if (existingEntities.Any(e => string.Equals(e.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<LegalEntity>.Failure("PLATFORM_DUPLICATE_LEGAL_ENTITY_CODE", $"Legal entity code '{normalizedCode}' already exists in tenant scope.");
        }

        var entity = new LegalEntity(
            Guid.NewGuid(),
            ctx.TenantId,
            normalizedCode,
            name.Trim(),
            taxId?.Trim(),
            normalizedCurrency,
            true,
            0,
            clock.UtcNow,
            string.IsNullOrWhiteSpace(createdBy) ? "system" : createdBy.Trim());

        await repository.AddLegalEntityAsync(entity, cancellationToken);
        await RecordAuditAsync(ctx, "platform.legal_entity.created", "LegalEntity", entity.Id.ToString(), null, JsonSerializer.Serialize(entity), null, cancellationToken);
        return Result<LegalEntity>.Success(entity);
    }

    public async Task<Result<Branch>> CreateBranchAsync(
        AuditContext ctx,
        Guid legalEntityId,
        string code,
        string name,
        string timezoneIana,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        if (ctx.TenantId == Guid.Empty)
        {
            return Result<Branch>.Failure("TENANT_REQUIRED", "Authenticated tenant context is required.");
        }

        if (legalEntityId == Guid.Empty || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<Branch>.Failure("PLATFORM_INVALID_BRANCH", "LegalEntityId, branch code, and name are required.");
        }

        var legalEntity = await repository.GetLegalEntityAsync(ctx.TenantId, legalEntityId, cancellationToken);
        if (legalEntity is null)
        {
            return Result<Branch>.Failure("PLATFORM_LEGAL_ENTITY_NOT_FOUND", "Legal entity not found in tenant scope.");
        }

        if (!legalEntity.IsActive)
        {
            return Result<Branch>.Failure("PLATFORM_LEGAL_ENTITY_INACTIVE", "Cannot create branch under an inactive legal entity.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        var existingBranches = await repository.ListBranchesAsync(ctx.TenantId, legalEntity.Id, cancellationToken);
        if (existingBranches.Any(b => string.Equals(b.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<Branch>.Failure("PLATFORM_DUPLICATE_BRANCH_CODE", $"Branch code '{normalizedCode}' already exists under legal entity '{legalEntity.Code}'.");
        }

        var branch = new Branch(
            Guid.NewGuid(),
            ctx.TenantId,
            legalEntity.Id,
            normalizedCode,
            name.Trim(),
            string.IsNullOrWhiteSpace(timezoneIana) ? "Asia/Jakarta" : timezoneIana.Trim(),
            true,
            0,
            clock.UtcNow,
            string.IsNullOrWhiteSpace(createdBy) ? "system" : createdBy.Trim());

        await repository.AddBranchAsync(branch, cancellationToken);
        await RecordAuditAsync(ctx, "platform.branch.created", "Branch", branch.Id.ToString(), null, JsonSerializer.Serialize(branch), null, cancellationToken);
        return Result<Branch>.Success(branch);
    }

    public async Task<Result<Warehouse>> CreateWarehouseAsync(
        AuditContext ctx,
        Guid branchId,
        string code,
        string name,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        if (ctx.TenantId == Guid.Empty)
        {
            return Result<Warehouse>.Failure("TENANT_REQUIRED", "Authenticated tenant context is required.");
        }

        if (branchId == Guid.Empty || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<Warehouse>.Failure("PLATFORM_INVALID_WAREHOUSE", "BranchId, warehouse code, and name are required.");
        }

        var branch = await repository.GetBranchAsync(ctx.TenantId, branchId, cancellationToken);
        if (branch is null)
        {
            return Result<Warehouse>.Failure("PLATFORM_BRANCH_NOT_FOUND", "Branch not found in tenant scope.");
        }

        if (!branch.IsActive)
        {
            return Result<Warehouse>.Failure("PLATFORM_BRANCH_INACTIVE", "Cannot create warehouse under an inactive branch.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        var existingWarehouses = await repository.ListWarehousesAsync(ctx.TenantId, branch.Id, cancellationToken);
        if (existingWarehouses.Any(w => string.Equals(w.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<Warehouse>.Failure("PLATFORM_DUPLICATE_WAREHOUSE_CODE", $"Warehouse code '{normalizedCode}' already exists under branch '{branch.Code}'.");
        }

        var warehouse = new Warehouse(
            Guid.NewGuid(),
            ctx.TenantId,
            branch.Id,
            normalizedCode,
            name.Trim(),
            true,
            0,
            clock.UtcNow,
            string.IsNullOrWhiteSpace(createdBy) ? "system" : createdBy.Trim());

        await repository.AddWarehouseAsync(warehouse, cancellationToken);
        await RecordAuditAsync(ctx, "platform.warehouse.created", "Warehouse", warehouse.Id.ToString(), null, JsonSerializer.Serialize(warehouse), null, cancellationToken);
        return Result<Warehouse>.Success(warehouse);
    }

    public Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        repository.ListLegalEntitiesAsync(tenantId, cancellationToken);

    public Task<IReadOnlyList<Branch>> ListBranchesAsync(Guid tenantId, Guid? legalEntityId = null, CancellationToken cancellationToken = default) =>
        repository.ListBranchesAsync(tenantId, legalEntityId, cancellationToken);

    public Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(Guid tenantId, Guid? branchId = null, CancellationToken cancellationToken = default) =>
        repository.ListWarehousesAsync(tenantId, branchId, cancellationToken);

    public Task<IReadOnlyList<AuditLogEntry>> ListAuditLogsAsync(Guid tenantId, int limit = 100, CancellationToken cancellationToken = default) =>
        repository.ListAuditLogsAsync(tenantId, Math.Clamp(limit, 1, 500), cancellationToken);

    public Task<IReadOnlyList<AuditLogEntry>> QueryAuditLogsAsync(Guid tenantId, AuditLogQuery query, CancellationToken cancellationToken = default)
    {
        var safeQuery = query with { Limit = Math.Clamp(query.Limit, 1, 500) };
        return repository.QueryAuditLogsAsync(tenantId, safeQuery, cancellationToken);
    }

    public Task RecordAuditAsync(
        AuditContext ctx,
        string action,
        string entityType,
        string entityId,
        string? beforeJson,
        string? afterJson,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var entry = new AuditLogEntry(
            Guid.NewGuid(),
            ctx.TenantId,
            ctx.ActorUserId,
            ctx.DeviceId,
            ctx.CorrelationId,
            action,
            entityType,
            entityId,
            AuditRedactor.RedactJson(beforeJson),
            AuditRedactor.RedactJson(afterJson),
            reason,
            ctx.IpAddress,
            clock.UtcNow);

        return repository.AppendAuditLogAsync(entry, cancellationToken);
    }
}
