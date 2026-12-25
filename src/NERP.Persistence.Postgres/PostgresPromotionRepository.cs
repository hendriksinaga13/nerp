using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Promotion.Application;
using NERP.Modules.Promotion.Domain;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for all 14 promotion.* tables
/// (Waves DPE-1..DPE-7 — ADR-032, fail-closed RLS + Composite Tenant FKs).
/// </summary>
public sealed class PostgresPromotionRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IPromotionRepository
{
    private async Task UpsertAsync<T>(T entity, Func<NerpPostgresDbContext, DbSet<T>> setSelector, Guid tenantId, Guid id, CancellationToken ct) where T : class, ITenantScoped
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var set = setSelector(db);
        var exists = await set.AsNoTracking().AnyAsync(x => x.TenantId == tenantId && EF.Property<Guid>(x, "Id") == id, ct);
        if (exists) set.Update(entity); else set.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveCampaignAsync(PromotionCampaignRecord rec, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVer = await db.PromoCampaigns.AsNoTracking()
            .Where(x => x.TenantId == rec.TenantId && x.Id == rec.Id)
            .Select(x => (long?)x.Version).FirstOrDefaultAsync(ct);
        if (existingVer.HasValue)
        {
            db.PromoCampaigns.Update(rec);
            db.Entry(rec).Property(x => x.Version).OriginalValue = existingVer.Value;
        }
        else db.PromoCampaigns.Add(rec);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PromotionCampaignRecord?> GetCampaignByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoCampaigns.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PromotionCampaignRecord>> ListCampaignsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoCampaigns.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SavePromotionAsync(PromotionHeaderRecord rec, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existingVer = await db.PromoHeaders.AsNoTracking()
            .Where(x => x.TenantId == rec.TenantId && x.Id == rec.Id)
            .Select(x => (long?)x.Version).FirstOrDefaultAsync(ct);
        if (existingVer.HasValue)
        {
            db.PromoHeaders.Update(rec);
            db.Entry(rec).Property(x => x.Version).OriginalValue = existingVer.Value;
        }
        else db.PromoHeaders.Add(rec);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PromotionHeaderRecord?> GetPromotionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoHeaders.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PromotionHeaderRecord>> ListPromotionsAsync(Guid tenantId, Guid? campaignId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.PromoHeaders.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (campaignId.HasValue) q = q.Where(x => x.CampaignId == campaignId.Value);
        return await q.OrderBy(x => x.Priority).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task SaveVersionAsync(PromotionVersionRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoVersions, rec.TenantId, rec.Id, ct);

    public async Task<PromotionVersionRecord?> GetVersionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoVersions.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PromotionVersionRecord>> ListVersionsAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoVersions.AsNoTracking().Where(x => x.TenantId == tenantId && x.PromotionId == promotionId).OrderByDescending(x => x.VersionNo).ToListAsync(ct);
    }

    public Task SaveRuleAsync(PromotionRuleRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoRules, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<PromotionRuleRecord>> ListRulesAsync(Guid tenantId, Guid versionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoRules.AsNoTracking().Where(x => x.TenantId == tenantId && x.VersionId == versionId).OrderBy(x => x.Priority).ToListAsync(ct);
    }

    public Task SaveTargetAsync(PromotionTargetRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoTargets, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<PromotionTargetRecord>> ListTargetsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoTargets.AsNoTracking().Where(x => x.TenantId == tenantId && x.VersionId == versionId).ToListAsync(ct);
    }

    public Task SaveBenefitAsync(PromotionBenefitRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoBenefits, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<PromotionBenefitRecord>> ListBenefitsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoBenefits.AsNoTracking().Where(x => x.TenantId == tenantId && x.VersionId == versionId).ToListAsync(ct);
    }

    public Task SaveApprovalAsync(PromotionApprovalRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoApprovals, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<PromotionApprovalRecord>> ListApprovalsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoApprovals.AsNoTracking().Where(x => x.TenantId == tenantId && x.VersionId == versionId).OrderBy(x => x.DecidedAtUtc).ToListAsync(ct);
    }

    public Task SaveBudgetAsync(PromotionBudgetRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoBudgets, rec.TenantId, rec.Id, ct);

    public async Task<PromotionBudgetRecord?> GetBudgetByPromotionIdAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.PromotionId == promotionId, ct);
    }

    public async Task<PromotionBudgetRecord?> GetBudgetByIdAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == budgetId, ct);
    }

    public Task SaveUsageReservationAsync(PromotionUsageReservationRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoUsageReservations, rec.TenantId, rec.Id, ct);

    public async Task<PromotionUsageReservationRecord?> GetUsageReservationByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoUsageReservations.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey, ct);
    }

    public async Task<PromotionUsageReservationRecord?> GetUsageReservationByIdAsync(Guid tenantId, Guid reservationId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoUsageReservations.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == reservationId, ct);
    }

    public async Task<IReadOnlyList<PromotionUsageReservationRecord>> ListUsageReservationsAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoUsageReservations.AsNoTracking().Where(x => x.TenantId == tenantId && x.BudgetId == budgetId).ToListAsync(ct);
    }

    public Task SaveEvaluationAsync(PromotionEvaluationRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoEvaluations, rec.TenantId, rec.Id, ct);
    public Task SaveAllocationAsync(PromotionAllocationRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoAllocations, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<PromotionAllocationRecord>> ListAllocationsByDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoAllocations.AsNoTracking().Where(x => x.TenantId == tenantId && x.DocumentId == documentId).OrderBy(x => x.LineNo).ToListAsync(ct);
    }

    public Task SaveOfflinePackageAsync(PromotionOfflinePackageRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoOfflinePackages, rec.TenantId, rec.Id, ct);

    public async Task<PromotionOfflinePackageRecord?> GetOfflinePackageByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoOfflinePackages.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public Task SaveOfflineAssignmentAsync(PromotionOfflineAssignmentRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoOfflineAssignments, rec.TenantId, rec.Id, ct);
    public Task SaveRuleCompatibilityAsync(PromotionRuleCompatibilityRecord rec, CancellationToken ct = default) => UpsertAsync(rec, d => d.PromoRuleCompatibilities, rec.TenantId, rec.Id, ct);

    public async Task<IReadOnlyList<PromotionRuleCompatibilityRecord>> ListRuleCompatibilitiesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromoRuleCompatibilities.AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync(ct);
    }
}
