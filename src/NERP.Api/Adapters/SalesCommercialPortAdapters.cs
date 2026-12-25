using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Pricing.Application;
using NERP.Modules.Pricing.Domain;
using NERP.Modules.Promotion.Application;
using NERP.Modules.Promotion.Domain;
using NERP.Modules.Sales.Domain;

namespace NERP.Api.Adapters;

/// <summary>
/// Read-only adapters bridging NERP.Modules.Sales orchestration to Pricing Engine V3,
/// Discount &amp; Promotion Engine V3, and Tax Engine without coupling or algorithm duplication (ADR-033).
/// </summary>
public sealed class SalesPricingPortAdapter(PricingEngineService pricingService) : ISalesPricingPort
{
    public async Task<Result<SalesResolvedLinePrice>> EvaluateLinePriceAsync(
        Guid tenantId, Guid legalEntityId, Guid branchId, Guid? customerId, Guid productId, Guid uomId,
        decimal quantity, string currencyCode, DateTimeOffset transactionAt, string salesChannel, Guid? contractId,
        string actor, string? correlationId, CancellationToken ct = default)
    {
        var res = await pricingService.EvaluateAsync(
            tenantId,
            new PricingEvaluateRequest(legalEntityId, branchId, customerId, productId, uomId, quantity, currencyCode, transactionAt, salesChannel, contractId),
            actor, correlationId, persistAudit: false, ct);
        if (!res.IsSuccess)
            return Result<SalesResolvedLinePrice>.Failure(res.Error!.Code, res.Error.Message);

        var r = res.Value!;
        return Result<SalesResolvedLinePrice>.Success(new SalesResolvedLinePrice(
            r.Price.UnitPrice, r.Price.ConversionFactor, r.Source.SourceType, r.Source.PriceListId, r.Source.PriceListVersionNo, r.Price.IsTaxInclusive));
    }
}

public sealed class SalesPromotionPortAdapter(PromotionEngineService promotionService) : ISalesPromotionPort
{
    public async Task<Result<SalesPromoCartOutcome>> EvaluateCartPromotionsAsync(
        Guid tenantId, Guid legalEntityId, Guid branchId, Guid? customerId, string salesChannel, string currencyCode,
        DateTimeOffset transactionAt, IReadOnlyList<SalesPromoCartLineInput> lines,
        string actor, string? correlationId, bool persistAudit, CancellationToken ct = default)
    {
        var req = new PromotionEvaluateCartRequest(
            legalEntityId, branchId, customerId, salesChannel, currencyCode, transactionAt,
            lines.Select(l => new PromotionCartLineInput(l.LineNo, l.ProductId, l.UomId, l.Quantity, l.UnitPrice)).ToList());
        var res = await promotionService.EvaluateCartAsync(tenantId, req, actor, correlationId, persistAudit, ct);
        if (!res.IsSuccess)
            return Result<SalesPromoCartOutcome>.Failure(res.Error!.Code, res.Error.Message);

        var r = res.Value!;
        var allocs = r.LineAllocations.Select(a =>
        {
            var bonus = r.BonusInstructions.FirstOrDefault(b => b.SourceLineNo == a.LineNo);
            return new SalesPromoLineAllocation(a.LineNo, a.AllocatedDiscount, bonus?.BonusQty ?? 0m, bonus?.RewardProductId, a.AppliedPromotionCodes);
        }).ToList();

        return Result<SalesPromoCartOutcome>.Success(new SalesPromoCartOutcome(
            r.TotalDiscount, r.TotalBonusQty, allocs, JsonSerializer.Serialize(r.Trace)));
    }
}

public sealed class SalesTaxPortAdapter(ICompliancePromotionsRepository complianceRepo) : ISalesTaxPort
{
    public async Task<Result<SalesTaxLineOutcome>> CalculateLineTaxAsync(
        Guid tenantId, decimal taxableBase, bool isTaxInclusive, DateTimeOffset transactionAt, CancellationToken ct = default)
    {
        if (taxableBase <= 0m)
            return Result<SalesTaxLineOutcome>.Success(new SalesTaxLineOutcome(0m, 0m));

        var ppnRule = (await complianceRepo.ListTaxRulesAsync(tenantId, ct))
            .Where(r => r.IsActive
                        && r.TaxType is TaxRuleType.PpnStandard or TaxRuleType.PpnDppNilaiLain
                        && r.EffectiveFromUtc <= transactionAt
                        && (!r.EffectiveToUtc.HasValue || transactionAt <= r.EffectiveToUtc.Value))
            .OrderByDescending(r => r.EffectiveFromUtc)
            .ThenBy(r => r.Id)
            .FirstOrDefault();

        if (ppnRule is null)
            return Result<SalesTaxLineOutcome>.Success(new SalesTaxLineOutcome(0m, 0m));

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

        return Result<SalesTaxLineOutcome>.Success(new SalesTaxLineOutcome(
            ppnRule.RatePercent, Math.Round(Math.Max(0m, taxAmount), 4, MidpointRounding.AwayFromZero)));
    }
}
