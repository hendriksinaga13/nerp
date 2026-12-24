using Microsoft.EntityFrameworkCore;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresCompliancePromotionsRepository(IDbContextFactory<NerpPostgresDbContext> factory) : ICompliancePromotionsRepository
{
    public async Task SaveTaxRuleAsync(TaxRule rule, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.TaxRules.AsNoTracking().AnyAsync(x => x.Id == rule.Id, ct);
        if (exists) db.TaxRules.Update(rule);
        else db.TaxRules.Add(rule);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<TaxRule>> ListTaxRulesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.TaxRules.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.EffectiveFromUtc)
            .ToListAsync(ct);
    }

    public async Task SaveTaxInvoiceAsync(TaxInvoice invoice, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.TaxInvoices.AsNoTracking().AnyAsync(x => x.Id == invoice.Id, ct);
        if (exists) db.TaxInvoices.Update(invoice);
        else db.TaxInvoices.Add(invoice);
        await db.SaveChangesAsync(ct);
    }

    public async Task<TaxInvoice?> FindTaxInvoiceAsync(Guid tenantId, Guid invoiceId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.TaxInvoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == invoiceId, ct);
    }

    public async Task<TaxInvoice?> FindTaxInvoiceByNsfpAsync(Guid tenantId, string nsfpNumber, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(nsfpNumber)) return null;
        var normalized = nsfpNumber.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.TaxInvoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.NsfpNumber.ToUpper() == normalized, ct);
    }

    public async Task<IReadOnlyList<TaxInvoice>> ListTaxInvoicesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.TaxInvoices.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task SavePromotionAsync(PromotionRule rule, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.PromotionRules.AsNoTracking().AnyAsync(x => x.Id == rule.Id, ct);
        if (exists) db.PromotionRules.Update(rule);
        else db.PromotionRules.Add(rule);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PromotionRule?> FindPromotionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var normalized = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromotionRules.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == normalized, ct);
    }

    public async Task<IReadOnlyList<PromotionRule>> ListPromotionsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.PromotionRules.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.Code)
            .ToListAsync(ct);
    }
}
