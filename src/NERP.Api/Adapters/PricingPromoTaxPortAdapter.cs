using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Pricing.Domain;

namespace NERP.Api.Adapters;

/// <summary>
/// Read-only adapter bridging NERP.Modules.Pricing to ComplianceAndPromotions (Promos &amp; Indonesia PPN Tax)
/// without coupling NERP.Modules.Pricing to ComplianceAndPromotions.
/// Enforces PE-008..PE-010 (default exclusive promos unless stackable, separate bonus qty) and PE-017 (commercial discount before tax).
/// </summary>
public sealed class PricingPromoTaxPortAdapter(ICompliancePromotionsRepository complianceRepo) : IPricingPromoTaxPort
{
    public async Task<PricingPromoTaxOutcome> EvaluatePromoAndTaxAsync(
        Guid tenantId,
        decimal grossAmount,
        decimal quantity,
        bool isTaxInclusive,
        DateTimeOffset transactionAt,
        CancellationToken ct = default)
    {
        var activePromos = (await complianceRepo.ListPromotionsAsync(tenantId, ct))
            .Where(p => p.IsActive
                        && transactionAt >= p.EffectiveFromUtc
                        && transactionAt <= p.EffectiveToUtc
                        && grossAmount >= p.MinOrderAmount
                        && (p.BudgetCap <= 0m || p.BudgetUsed < p.BudgetCap))
            .OrderBy(p => p.Priority)
            .ThenBy(p => p.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        decimal totalDiscount = 0m;
        decimal totalBonusQty = 0m;
        string? appliedPromoCode = null;
        var exclusiveApplied = false;

        foreach (var promo in activePromos)
        {
            if (exclusiveApplied && !promo.IsStackable) continue;

            decimal promoDiscount = 0m;
            decimal promoBonus = 0m;

            switch (promo.PromoType)
            {
                case PromotionType.Percentage:
                    promoDiscount = Math.Round(grossAmount * (promo.DiscountValue / 100m), 4, MidpointRounding.AwayFromZero);
                    break;
                case PromotionType.FixedAmount:
                    promoDiscount = promo.DiscountValue;
                    break;
                case PromotionType.BuyXGetY:
                    if (promo.BuyQuantity > 0 && quantity >= promo.BuyQuantity && promo.FreeQuantity > 0)
                        promoBonus = Math.Floor(quantity / promo.BuyQuantity) * promo.FreeQuantity;
                    break;
            }

            if (promoDiscount <= 0m && promoBonus <= 0m) continue;

            if (promo.BudgetCap > 0m)
            {
                var remainingBudget = Math.Max(0m, promo.BudgetCap - promo.BudgetUsed);
                if (promoDiscount > remainingBudget) promoDiscount = remainingBudget;
            }

            totalDiscount += promoDiscount;
            totalBonusQty += promoBonus;
            appliedPromoCode ??= promo.Code;

            if (!promo.IsStackable)
            {
                exclusiveApplied = true;
                break;
            }
        }

        totalDiscount = Math.Clamp(totalDiscount, 0m, grossAmount);
        // PE-017: Commercial discount MUST be deducted BEFORE tax base (DPP) calculation
        var taxableBase = Math.Max(0m, grossAmount - totalDiscount);

        var ppnRule = (await complianceRepo.ListTaxRulesAsync(tenantId, ct))
            .Where(r => r.IsActive
                        && r.TaxType is TaxRuleType.PpnStandard or TaxRuleType.PpnDppNilaiLain
                        && r.EffectiveFromUtc <= transactionAt
                        && (!r.EffectiveToUtc.HasValue || transactionAt <= r.EffectiveToUtc.Value))
            .OrderByDescending(r => r.EffectiveFromUtc)
            .ThenBy(r => r.Id)
            .FirstOrDefault();

        if (ppnRule is null)
            return new PricingPromoTaxOutcome(totalDiscount, totalBonusQty, 0m, 0m, appliedPromoCode);

        decimal taxAmount;
        if (ppnRule.TaxType == TaxRuleType.PpnDppNilaiLain)
        {
            var dpp = (taxableBase * ppnRule.DppFactorNumerator) / ppnRule.DppFactorDenominator;
            taxAmount = dpp * (ppnRule.RatePercent / 100m);
        }
        else if (isTaxInclusive)
        {
            taxAmount = taxableBase - (taxableBase / (1m + (ppnRule.RatePercent / 100m)));
        }
        else
        {
            taxAmount = taxableBase * (ppnRule.RatePercent / 100m);
        }

        return new PricingPromoTaxOutcome(
            totalDiscount,
            totalBonusQty,
            ppnRule.RatePercent,
            Math.Round(Math.Max(0m, taxAmount), 4, MidpointRounding.AwayFromZero),
            appliedPromoCode);
    }
}
