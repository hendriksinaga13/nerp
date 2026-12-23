using System.Collections.Concurrent;
using System.Globalization;
using System.Security;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.ComplianceAndPromotions.Domain;

namespace NERP.Modules.ComplianceAndPromotions.Application;

public interface ICompliancePromotionsRepository
{
    void SaveTaxRule(TaxRule rule);
    IReadOnlyList<TaxRule> ListTaxRules(Guid tenantId);
    void SaveTaxInvoice(TaxInvoice invoice);
    TaxInvoice? FindTaxInvoice(Guid tenantId, Guid invoiceId);
    TaxInvoice? FindTaxInvoiceByNsfp(Guid tenantId, string nsfpNumber);
    IReadOnlyList<TaxInvoice> ListTaxInvoices(Guid tenantId);

    void SavePromotion(PromotionRule rule);
    PromotionRule? FindPromotionByCode(Guid tenantId, string code);
    IReadOnlyList<PromotionRule> ListPromotions(Guid tenantId);
}

public sealed class InMemoryCompliancePromotionsRepository : ICompliancePromotionsRepository
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TaxRule> _taxRules = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TaxInvoice> _taxInvoices = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PromotionRule> _promotions = new();

    public void SaveTaxRule(TaxRule rule) => _taxRules[(rule.TenantId, rule.Id)] = rule;

    public IReadOnlyList<TaxRule> ListTaxRules(Guid tenantId) =>
        _taxRules.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.EffectiveFromUtc).ToList();

    public void SaveTaxInvoice(TaxInvoice invoice) => _taxInvoices[(invoice.TenantId, invoice.Id)] = invoice;

    public TaxInvoice? FindTaxInvoice(Guid tenantId, Guid invoiceId) =>
        _taxInvoices.TryGetValue((tenantId, invoiceId), out var inv) ? inv : null;

    public TaxInvoice? FindTaxInvoiceByNsfp(Guid tenantId, string nsfpNumber) =>
        _taxInvoices.Values.FirstOrDefault(x =>
            x.TenantId == tenantId &&
            x.NsfpNumber.Equals(nsfpNumber, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<TaxInvoice> ListTaxInvoices(Guid tenantId) =>
        _taxInvoices.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList();

    public void SavePromotion(PromotionRule rule) => _promotions[(rule.TenantId, rule.Id)] = rule;

    public PromotionRule? FindPromotionByCode(Guid tenantId, string code) =>
        _promotions.Values.FirstOrDefault(x =>
            x.TenantId == tenantId &&
            x.Code.Equals(code, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<PromotionRule> ListPromotions(Guid tenantId) =>
        _promotions.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Priority).ThenBy(x => x.Code).ToList();
}

public sealed class CompliancePromotionsService
{
    private readonly ICompliancePromotionsRepository _repo;
    private readonly object _budgetLock = new();

    public CompliancePromotionsService(ICompliancePromotionsRepository repo)
    {
        _repo = repo;
    }

    public Result<TaxRule> CreateTaxRule(
        Guid tenantId,
        string code,
        string name,
        TaxRuleType taxType,
        decimal ratePercent,
        decimal dppFactorNumerator,
        decimal dppFactorDenominator,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result<TaxRule>.Failure("tax.code_required", "Tax rule code is required.");
        if (ratePercent < 0m || ratePercent > 100m)
            return Result<TaxRule>.Failure("tax.invalid_rate", "Tax rate must be between 0 and 100.");
        if (dppFactorNumerator <= 0m || dppFactorDenominator <= 0m)
            return Result<TaxRule>.Failure("tax.invalid_dpp_factor", "DPP factor numerator and denominator must be positive.");
        if (effectiveToUtc.HasValue && effectiveToUtc.Value < effectiveFromUtc)
            return Result<TaxRule>.Failure("tax.invalid_window", "EffectiveToUtc cannot precede EffectiveFromUtc.");

        var rule = new TaxRule(
            Guid.NewGuid(),
            tenantId,
            code.Trim().ToUpperInvariant(),
            name.Trim(),
            taxType,
            ratePercent,
            dppFactorNumerator,
            dppFactorDenominator,
            effectiveFromUtc,
            effectiveToUtc,
            true);

        _repo.SaveTaxRule(rule);
        return Result<TaxRule>.Success(rule);
    }

    public Result<TaxCalculationResult> CalculateIndonesiaTax(
        Guid tenantId,
        decimal taxBaseAmount,
        DateTimeOffset transactionDateUtc,
        string? pphRuleCode = null)
    {
        if (taxBaseAmount < 0m)
            return Result<TaxCalculationResult>.Failure("tax.invalid_base", "Tax base amount cannot be negative.");

        var activeRules = _repo.ListTaxRules(tenantId)
            .Where(r => r.IsActive
                        && r.EffectiveFromUtc <= transactionDateUtc
                        && (!r.EffectiveToUtc.HasValue || transactionDateUtc <= r.EffectiveToUtc.Value))
            .ToList();

        var ppnRule = activeRules
            .Where(r => r.TaxType is TaxRuleType.PpnStandard or TaxRuleType.PpnDppNilaiLain)
            .OrderByDescending(r => r.EffectiveFromUtc)
            .FirstOrDefault();

        if (ppnRule is null)
            return Result<TaxCalculationResult>.Failure("tax.ppn_rule_not_found", $"No active PPN rule found for {transactionDateUtc:yyyy-MM-dd}.");

        var dppNilaiLain = ppnRule.TaxType == TaxRuleType.PpnDppNilaiLain
            ? Math.Round(taxBaseAmount * (ppnRule.DppFactorNumerator / ppnRule.DppFactorDenominator), 0, MidpointRounding.AwayFromZero)
            : Math.Round(taxBaseAmount, 0, MidpointRounding.AwayFromZero);

        var ppnAmount = Math.Round(dppNilaiLain * (ppnRule.RatePercent / 100m), 0, MidpointRounding.AwayFromZero);

        decimal pphAmount = 0m;
        string? appliedPphCode = null;
        if (!string.IsNullOrWhiteSpace(pphRuleCode))
        {
            var pphRule = activeRules.FirstOrDefault(r =>
                r.Code.Equals(pphRuleCode.Trim(), StringComparison.OrdinalIgnoreCase) &&
                r.TaxType is TaxRuleType.Pph22 or TaxRuleType.Pph23);

            if (pphRule is null)
                return Result<TaxCalculationResult>.Failure("tax.pph_rule_not_found", $"Active PPh rule '{pphRuleCode}' not found.");

            appliedPphCode = pphRule.Code;
            pphAmount = Math.Round(taxBaseAmount * (pphRule.RatePercent / 100m), 0, MidpointRounding.AwayFromZero);
        }

        // Net payable: DPP + PPN - PPh withholding
        var netPayable = Math.Round(taxBaseAmount + ppnAmount - pphAmount, 0, MidpointRounding.AwayFromZero);

        return Result<TaxCalculationResult>.Success(new TaxCalculationResult(
            ppnRule.Code,
            taxBaseAmount,
            dppNilaiLain,
            ppnRule.RatePercent,
            ppnAmount,
            appliedPphCode,
            pphAmount,
            netPayable));
    }

    public Result<TaxInvoice> IssueFakturPajak(
        Guid tenantId,
        string nsfpNumber,
        string sourceInvoiceNumber,
        string sellerNpwp,
        string buyerNpwp,
        string buyerName,
        decimal taxBaseAmount,
        DateTimeOffset transactionDateUtc,
        string? pphRuleCode = null)
    {
        if (string.IsNullOrWhiteSpace(nsfpNumber))
            return Result<TaxInvoice>.Failure("tax.nsfp_required", "NSFP number is required.");
        if (_repo.FindTaxInvoiceByNsfp(tenantId, nsfpNumber.Trim()) is not null)
            return Result<TaxInvoice>.Failure("tax.duplicate_nsfp", $"NSFP '{nsfpNumber}' already issued.");

        var calc = CalculateIndonesiaTax(tenantId, taxBaseAmount, transactionDateUtc, pphRuleCode);
        if (!calc.IsSuccess || calc.Value is null)
            return Result<TaxInvoice>.Failure(calc.Error?.Code ?? "tax.calc_failed", calc.Error?.Message ?? "Tax calculation failed.");

        var inv = new TaxInvoice(
            Guid.NewGuid(),
            tenantId,
            nsfpNumber.Trim(),
            sourceInvoiceNumber.Trim(),
            sellerNpwp.Trim(),
            buyerNpwp.Trim(),
            buyerName.Trim(),
            transactionDateUtc,
            "IDR",
            calc.Value.TaxBaseAmount,
            calc.Value.DppNilaiLainAmount,
            calc.Value.PpnRatePercent,
            calc.Value.PpnAmount,
            calc.Value.PphRuleCode,
            calc.Value.PphAmount,
            calc.Value.NetPayableAmount,
            TaxInvoiceStatus.Issued,
            DateTimeOffset.UtcNow);

        _repo.SaveTaxInvoice(inv);
        return Result<TaxInvoice>.Success(inv);
    }

    public Result<string> ExportCoretaxCsv(Guid tenantId)
    {
        var invoices = _repo.ListTaxInvoices(tenantId);
        var sb = new StringBuilder();
        sb.AppendLine("NSFP,SourceInvoice,TransactionDate,SellerNPWP,BuyerNPWP,BuyerName,TaxBase,DPPNilaiLain,PPNRate,PPN,PPhCode,PPh,TotalPayable,Status");
        foreach (var i in invoices)
        {
            sb.AppendLine(string.Join(',',
                EscapeCsv(i.NsfpNumber),
                EscapeCsv(i.SourceInvoiceNumber),
                i.TransactionDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EscapeCsv(i.SellerNpwp),
                EscapeCsv(i.BuyerNpwp),
                EscapeCsv(i.BuyerName),
                i.TaxBaseAmount.ToString("0.00", CultureInfo.InvariantCulture),
                i.DppNilaiLainAmount.ToString("0.00", CultureInfo.InvariantCulture),
                i.PpnRatePercent.ToString("0.00", CultureInfo.InvariantCulture),
                i.PpnAmount.ToString("0.00", CultureInfo.InvariantCulture),
                EscapeCsv(i.PphCode ?? string.Empty),
                i.PphAmount.ToString("0.00", CultureInfo.InvariantCulture),
                i.TotalPayableAmount.ToString("0.00", CultureInfo.InvariantCulture),
                i.Status.ToString()));
        }

        return Result<string>.Success(sb.ToString());
    }

    public Result<string> ExportCoretaxXml(Guid tenantId)
    {
        var invoices = _repo.ListTaxInvoices(tenantId);
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<TaxInvoiceBulk xmlns=\"urn:id:go:pajak:coretax:faktur:v1\">");
        foreach (var i in invoices)
        {
            sb.AppendLine("  <TaxInvoice>");
            sb.AppendLine($"    <NSFP>{SecurityElement.Escape(i.NsfpNumber)}</NSFP>");
            sb.AppendLine($"    <SourceInvoice>{SecurityElement.Escape(i.SourceInvoiceNumber)}</SourceInvoice>");
            sb.AppendLine($"    <TransactionDate>{i.TransactionDateUtc:yyyy-MM-dd}</TransactionDate>");
            sb.AppendLine($"    <SellerNPWP>{SecurityElement.Escape(i.SellerNpwp)}</SellerNPWP>");
            sb.AppendLine($"    <BuyerNPWP>{SecurityElement.Escape(i.BuyerNpwp)}</BuyerNPWP>");
            sb.AppendLine($"    <BuyerName>{SecurityElement.Escape(i.BuyerName)}</BuyerName>");
            sb.AppendLine($"    <TaxBase>{i.TaxBaseAmount.ToString("0.00", CultureInfo.InvariantCulture)}</TaxBase>");
            sb.AppendLine($"    <DPPNilaiLain>{i.DppNilaiLainAmount.ToString("0.00", CultureInfo.InvariantCulture)}</DPPNilaiLain>");
            sb.AppendLine($"    <PPNRate>{i.PpnRatePercent.ToString("0.00", CultureInfo.InvariantCulture)}</PPNRate>");
            sb.AppendLine($"    <PPN>{i.PpnAmount.ToString("0.00", CultureInfo.InvariantCulture)}</PPN>");
            sb.AppendLine($"    <PPh>{i.PphAmount.ToString("0.00", CultureInfo.InvariantCulture)}</PPh>");
            sb.AppendLine($"    <TotalPayable>{i.TotalPayableAmount.ToString("0.00", CultureInfo.InvariantCulture)}</TotalPayable>");
            sb.AppendLine("  </TaxInvoice>");
        }
        sb.AppendLine("</TaxInvoiceBulk>");
        return Result<string>.Success(sb.ToString());
    }

    public Result<PromotionRule> CreatePromotion(
        Guid tenantId,
        string code,
        string name,
        PromotionType promoType,
        int priority,
        bool isStackable,
        decimal discountValue,
        int buyQuantity,
        int freeQuantity,
        decimal minOrderAmount,
        decimal budgetCap,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset effectiveToUtc)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result<PromotionRule>.Failure("promo.code_required", "Promotion code is required.");
        if (_repo.FindPromotionByCode(tenantId, code.Trim()) is not null)
            return Result<PromotionRule>.Failure("promo.duplicate_code", $"Promotion '{code}' already exists.");
        if (budgetCap <= 0m)
            return Result<PromotionRule>.Failure("promo.invalid_budget", "BudgetCap must be positive.");
        if (effectiveToUtc < effectiveFromUtc)
            return Result<PromotionRule>.Failure("promo.invalid_window", "EffectiveToUtc must be >= EffectiveFromUtc.");

        var rule = new PromotionRule(
            Guid.NewGuid(),
            tenantId,
            code.Trim().ToUpperInvariant(),
            name.Trim(),
            promoType,
            priority,
            isStackable,
            discountValue,
            buyQuantity,
            freeQuantity,
            minOrderAmount,
            budgetCap,
            0m,
            effectiveFromUtc,
            effectiveToUtc,
            true);

        _repo.SavePromotion(rule);
        return Result<PromotionRule>.Success(rule);
    }

    public Result<PromotionEvaluationResult> EvaluateAndApplyPromotions(
        Guid tenantId,
        decimal unitPrice,
        int quantity,
        DateTimeOffset orderDateUtc,
        bool commitBudgetUsage = true)
    {
        if (unitPrice < 0m || quantity <= 0)
            return Result<PromotionEvaluationResult>.Failure("promo.invalid_order", "UnitPrice must be >= 0 and Quantity > 0.");

        var grossAmount = Math.Round(unitPrice * quantity, 2, MidpointRounding.AwayFromZero);

        lock (_budgetLock)
        {
            var activePromos = _repo.ListPromotions(tenantId)
                .Where(p => p.IsActive && p.EffectiveFromUtc <= orderDateUtc && orderDateUtc <= p.EffectiveToUtc)
                .ToList();

            var candidates = new List<(PromotionRule Rule, decimal Discount, int FreeUnits, string? RejectReason)>();

            foreach (var p in activePromos)
            {
                if (grossAmount < p.MinOrderAmount)
                {
                    candidates.Add((p, 0m, 0, "Below minimum order amount"));
                    continue;
                }

                decimal discount = 0m;
                int freeUnits = 0;

                switch (p.PromoType)
                {
                    case PromotionType.Percentage:
                        discount = Math.Round(grossAmount * (p.DiscountValue / 100m), 2, MidpointRounding.AwayFromZero);
                        break;
                    case PromotionType.FixedAmount:
                        discount = Math.Min(grossAmount, p.DiscountValue);
                        break;
                    case PromotionType.BuyXGetY:
                        if (p.BuyQuantity > 0 && p.FreeQuantity > 0 && quantity >= p.BuyQuantity)
                        {
                            var bundles = quantity / p.BuyQuantity;
                            freeUnits = bundles * p.FreeQuantity;
                            discount = Math.Round(freeUnits * unitPrice, 2, MidpointRounding.AwayFromZero);
                        }
                        break;
                }

                var remainingBudget = p.BudgetCap - p.BudgetUsed;
                if (discount <= 0m && freeUnits <= 0)
                {
                    candidates.Add((p, 0m, 0, "Condition not met"));
                }
                else if (discount > remainingBudget)
                {
                    candidates.Add((p, discount, freeUnits, "Budget cap exceeded"));
                }
                else
                {
                    candidates.Add((p, discount, freeUnits, null));
                }
            }

            var eligible = candidates.Where(c => c.RejectReason is null).ToList();
            var breakdown = new List<PromotionEvaluationItem>();

            foreach (var rejected in candidates.Where(c => c.RejectReason is not null))
            {
                breakdown.Add(new PromotionEvaluationItem(
                    rejected.Rule.Code,
                    rejected.Rule.Name,
                    rejected.Rule.PromoType,
                    0m,
                    0,
                    false,
                    rejected.RejectReason!));
            }

            // ADR-015: Non-stackable by default — pick single best non-stackable by Priority asc, then Discount desc
            var selected = new List<(PromotionRule Rule, decimal Discount, int FreeUnits)>();

            var nonStackable = eligible.Where(e => !e.Rule.IsStackable)
                .OrderBy(e => e.Rule.Priority)
                .ThenByDescending(e => e.Discount)
                .ToList();

            if (nonStackable.Count > 0)
            {
                var winner = nonStackable[0];
                selected.Add((winner.Rule, winner.Discount, winner.FreeUnits));
                foreach (var loser in nonStackable.Skip(1))
                {
                    breakdown.Add(new PromotionEvaluationItem(
                        loser.Rule.Code,
                        loser.Rule.Name,
                        loser.Rule.PromoType,
                        0m,
                        0,
                        false,
                        $"Superseded by higher-priority non-stackable promo {winner.Rule.Code}"));
                }
            }

            foreach (var stackable in eligible.Where(e => e.Rule.IsStackable).OrderBy(e => e.Rule.Priority))
            {
                selected.Add((stackable.Rule, stackable.Discount, stackable.FreeUnits));
            }

            decimal totalDiscount = 0m;
            int totalFreeUnits = 0;

            foreach (var item in selected)
            {
                var cappedDiscount = Math.Min(item.Discount, Math.Max(0m, grossAmount - totalDiscount));
                totalDiscount += cappedDiscount;
                totalFreeUnits += item.FreeUnits;

                if (commitBudgetUsage && cappedDiscount > 0m)
                {
                    var updated = item.Rule with { BudgetUsed = item.Rule.BudgetUsed + cappedDiscount };
                    _repo.SavePromotion(updated);
                }

                breakdown.Add(new PromotionEvaluationItem(
                    item.Rule.Code,
                    item.Rule.Name,
                    item.Rule.PromoType,
                    cappedDiscount,
                    item.FreeUnits,
                    true,
                    "Applied"));
            }

            var netAmount = Math.Max(0m, grossAmount - totalDiscount);
            return Result<PromotionEvaluationResult>.Success(new PromotionEvaluationResult(
                grossAmount,
                totalDiscount,
                netAmount,
                totalFreeUnits,
                breakdown));
        }
    }

    public IReadOnlyList<TaxInvoice> ListTaxInvoices(Guid tenantId) => _repo.ListTaxInvoices(tenantId);
    public IReadOnlyList<PromotionRule> ListPromotions(Guid tenantId) => _repo.ListPromotions(tenantId);

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
