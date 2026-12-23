using Microsoft.EntityFrameworkCore;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresCompliancePromotionsRepository(IDbContextFactory<NerpPostgresDbContext> factory) : ICompliancePromotionsRepository
{
    public void SaveTaxRule(TaxRule rule)
    {
        using var db = factory.CreateDbContext();
        var exists = db.TaxRules.AsNoTracking().Any(x => x.Id == rule.Id);
        if (exists) db.TaxRules.Update(rule);
        else db.TaxRules.Add(rule);
        db.SaveChanges();
    }

    public IReadOnlyList<TaxRule> ListTaxRules(Guid tenantId)
    {
        using var db = factory.CreateDbContext();
        return db.TaxRules.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.EffectiveFromUtc).ToList();
    }

    public void SaveTaxInvoice(TaxInvoice invoice)
    {
        using var db = factory.CreateDbContext();
        var exists = db.TaxInvoices.AsNoTracking().Any(x => x.Id == invoice.Id);
        if (exists) db.TaxInvoices.Update(invoice);
        else db.TaxInvoices.Add(invoice);
        db.SaveChanges();
    }

    public TaxInvoice? FindTaxInvoice(Guid tenantId, Guid invoiceId)
    {
        using var db = factory.CreateDbContext();
        return db.TaxInvoices.AsNoTracking().FirstOrDefault(x => x.TenantId == tenantId && x.Id == invoiceId);
    }

    public TaxInvoice? FindTaxInvoiceByNsfp(Guid tenantId, string nsfpNumber)
    {
        using var db = factory.CreateDbContext();
        return db.TaxInvoices.AsNoTracking().FirstOrDefault(x => x.TenantId == tenantId && x.NsfpNumber == nsfpNumber);
    }

    public IReadOnlyList<TaxInvoice> ListTaxInvoices(Guid tenantId)
    {
        using var db = factory.CreateDbContext();
        return db.TaxInvoices.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList();
    }

    public void SavePromotion(PromotionRule rule)
    {
        using var db = factory.CreateDbContext();
        var exists = db.PromotionRules.AsNoTracking().Any(x => x.Id == rule.Id);
        if (exists) db.PromotionRules.Update(rule);
        else db.PromotionRules.Add(rule);
        db.SaveChanges();
    }

    public PromotionRule? FindPromotionByCode(Guid tenantId, string code)
    {
        using var db = factory.CreateDbContext();
        return db.PromotionRules.AsNoTracking().FirstOrDefault(x => x.TenantId == tenantId && x.Code == code);
    }

    public IReadOnlyList<PromotionRule> ListPromotions(Guid tenantId)
    {
        using var db = factory.CreateDbContext();
        return db.PromotionRules.AsNoTracking().Where(x => x.TenantId == tenantId).OrderBy(x => x.Priority).ThenBy(x => x.Code).ToList();
    }
}
