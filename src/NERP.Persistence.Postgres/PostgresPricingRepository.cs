using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Pricing.Application;
using NERP.Modules.Pricing.Domain;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for all 14 pricing.* tables
/// (Wave PE-1..PE-5 — ADR-031, fail-closed RLS + Composite Tenant FKs).
/// </summary>
public sealed class PostgresPricingRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IPricingRepository
{
    private async Task UpsertAsync<T>(T entity, Func<NerpPostgresDbContext, DbSet<T>> setSelector, Guid tenantId, Guid id, CancellationToken ct) where T : class, ITenantScoped
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var set = setSelector(db);
        var exists = await set.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && EF.Property<Guid>(x, "Id") == id, ct);
        if (exists) set.Update(entity); else set.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task SavePriceListAsync(PricingPriceListRecord rec, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVer = await db.PricingPriceLists.AsNoTracking()
            .Where(x => x.TenantId == rec.TenantId && x.Id == rec.Id)
            .Select(x => (long?)x.Version).FirstOrDefaultAsync(ct);
        if (existingVer.HasValue)
        {
            db.PricingPriceLists.Update(rec);
            db.Entry(rec).Property(x => x.Version).OriginalValue = existingVer.Value;
        }
        else db.PricingPriceLists.Add(rec);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PricingPriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPriceLists.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PricingPriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPriceLists.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public Task SavePriceListVersionAsync(PricingPriceListVersionRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingPriceListVersions, rec.TenantId, rec.Id, ct);
    public async Task<PricingPriceListVersionRecord?> GetPriceListVersionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPriceListVersions.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }
    public async Task<IReadOnlyList<PricingPriceListVersionRecord>> ListPriceListVersionsAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPriceListVersions.AsNoTracking().Where(x => x.TenantId == tenantId && x.PriceListId == priceListId).OrderByDescending(x => x.VersionNo).ToListAsync(ct);
    }

    public Task SavePriceListLineAsync(PricingPriceListLineRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingPriceListLines, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<PricingPriceListLineRecord>> ListPriceListLinesAsync(Guid tenantId, Guid versionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPriceListLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.VersionId == versionId).ToListAsync(ct);
    }

    public Task SaveAssignmentAsync(PricingAssignmentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingAssignments, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<PricingAssignmentRecord>> ListAssignmentsAsync(Guid tenantId, Guid? priceListId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.PricingAssignments.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (priceListId.HasValue) q = q.Where(x => x.PriceListId == priceListId.Value);
        return await q.ToListAsync(ct);
    }

    public Task SaveContractPriceAsync(CustomerContractPriceRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingContractPrices, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<CustomerContractPriceRecord>> ListContractPricesAsync(Guid tenantId, Guid? customerId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.PricingContractPrices.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (customerId.HasValue) q = q.Where(x => x.CustomerId == customerId.Value);
        return await q.ToListAsync(ct);
    }

    public Task SavePolicyAsync(PricingPolicyRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingPolicies, rec.TenantId, rec.Id, ct);
    public async Task<PricingPolicyRecord?> GetPolicyByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPolicies.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }
    public async Task<IReadOnlyList<PricingPolicyRecord>> ListPoliciesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPolicies.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.VersionNo).ToListAsync(ct);
    }

    public Task SavePolicyRuleAsync(PricingPolicyRuleRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingPolicyRules, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<PricingPolicyRuleRecord>> ListPolicyRulesAsync(Guid tenantId, Guid policyId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingPolicyRules.AsNoTracking().Where(x => x.TenantId == tenantId && x.PolicyId == policyId).OrderByDescending(x => x.Priority).ToListAsync(ct);
    }

    public Task SaveRoundingPolicyAsync(RoundingPolicyRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingRoundingPolicies, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<RoundingPolicyRecord>> ListRoundingPoliciesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingRoundingPolicies.AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync(ct);
    }

    public Task SavePublicationAsync(PricingPublicationRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingPublications, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<PricingPublicationRecord>> ListPublicationsAsync(Guid tenantId, Guid? aggregateId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.PricingPublications.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (aggregateId.HasValue) q = q.Where(x => x.AggregateId == aggregateId.Value);
        return await q.OrderByDescending(x => x.PublishedAtUtc).ToListAsync(ct);
    }

    public Task SaveEvaluationAsync(PricingEvaluationRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingEvaluations, rec.TenantId, rec.Id, ct);
    public Task SaveEvaluationCandidateAsync(PricingEvaluationCandidateRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingEvaluationCandidates, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<PricingEvaluationCandidateRecord>> ListEvaluationCandidatesAsync(Guid tenantId, Guid evaluationId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingEvaluationCandidates.AsNoTracking().Where(x => x.TenantId == tenantId && x.EvaluationId == evaluationId).ToListAsync(ct);
    }

    public Task SaveOfflinePackageAsync(OfflineRulePackageRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingOfflinePackages, rec.TenantId, rec.Id, ct);
    public async Task<OfflineRulePackageRecord?> GetOfflinePackageByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingOfflinePackages.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }
    public Task SaveOfflinePackageAssignmentAsync(OfflinePackageAssignmentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingOfflinePackageAssignments, rec.TenantId, rec.Id, ct);
    public Task SaveRuleCompatibilityAsync(PricingRuleCompatibilityRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PricingRuleCompatibilities, rec.TenantId, rec.Id, ct);
    public async Task<IReadOnlyList<PricingRuleCompatibilityRecord>> ListRuleCompatibilitiesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PricingRuleCompatibilities.AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync(ct);
    }
}
