using System.Collections.Concurrent;
using System.Globalization;
using System.Security;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.ComplianceAndPromotions.Domain;

namespace NERP.Modules.ComplianceAndPromotions.Application;

public interface ICompliancePromotionsRepository
{
    Task SaveTaxRuleAsync(TaxRule rule, CancellationToken ct = default);
    Task<IReadOnlyList<TaxRule>> ListTaxRulesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveTaxInvoiceAsync(TaxInvoice invoice, CancellationToken ct = default);
    Task<TaxInvoice?> FindTaxInvoiceAsync(Guid tenantId, Guid invoiceId, CancellationToken ct = default);
    Task<TaxInvoice?> FindTaxInvoiceByNsfpAsync(Guid tenantId, string nsfpNumber, CancellationToken ct = default);
    Task<IReadOnlyList<TaxInvoice>> ListTaxInvoicesAsync(Guid tenantId, CancellationToken ct = default);

    Task SavePromotionAsync(PromotionRule rule, CancellationToken ct = default);
    Task<PromotionRule?> FindPromotionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionRule>> ListPromotionsAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class InMemoryCompliancePromotionsRepository : ICompliancePromotionsRepository
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TaxRule> _taxRules = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), TaxInvoice> _taxInvoices = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PromotionRule> _promotions = new();

    public Task SaveTaxRuleAsync(TaxRule rule, CancellationToken ct = default)
    {
        _taxRules[(rule.TenantId, rule.Id)] = rule;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TaxRule>> ListTaxRulesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<TaxRule>>(tenantId == Guid.Empty ? [] : _taxRules.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.EffectiveFromUtc).ToList());

    public Task SaveTaxInvoiceAsync(TaxInvoice invoice, CancellationToken ct = default)
    {
        _taxInvoices[(invoice.TenantId, invoice.Id)] = invoice;
        return Task.CompletedTask;
    }

    public Task<TaxInvoice?> FindTaxInvoiceAsync(Guid tenantId, Guid invoiceId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _taxInvoices.TryGetValue((tenantId, invoiceId), out var inv) ? inv : null);

    public Task<TaxInvoice?> FindTaxInvoiceByNsfpAsync(Guid tenantId, string nsfpNumber, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _taxInvoices.Values.FirstOrDefault(x =>
            x.TenantId == tenantId &&
            x.NsfpNumber.Equals(nsfpNumber.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<TaxInvoice>> ListTaxInvoicesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<TaxInvoice>>(tenantId == Guid.Empty ? [] : _taxInvoices.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList());

    public Task SavePromotionAsync(PromotionRule rule, CancellationToken ct = default)
    {
        _promotions[(rule.TenantId, rule.Id)] = rule;
        return Task.CompletedTask;
    }

    public Task<PromotionRule?> FindPromotionByCodeAsync(Guid tenantId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _promotions.Values.FirstOrDefault(x =>
            x.TenantId == tenantId &&
            x.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task<IReadOnlyList<PromotionRule>> ListPromotionsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PromotionRule>>(tenantId == Guid.Empty ? [] : _promotions.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Priority).ThenBy(x => x.Code).ToList());
}

public sealed class CompliancePromotionsService
{
    private readonly ICompliancePromotionsRepository _repo;
    private readonly SemaphoreSlim[] _promoStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _taxStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public CompliancePromotionsService(ICompliancePromotionsRepository repo)
    {
        _repo = repo;
    }

    private SemaphoreSlim GetPromoLock(Guid tenantId) =>
        _promoStripes[(int)((uint)tenantId.GetHashCode() % (uint)_promoStripes.Length)];

    private SemaphoreSlim GetTaxLock(Guid tenantId) =>
        _taxStripes[(int)((uint)tenantId.GetHashCode() % (uint)_taxStripes.Length)];

    public async Task<Result<TaxRule>> CreateTaxRuleAsync(
        Guid tenantId,
        string code,
        string name,
        TaxRuleType taxType,
        decimal ratePercent,
        decimal dppFactorNumerator,
        decimal dppFactorDenominator,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return Result<TaxRule>.Failure("tax.tenant_required", "Tenant ID is required.");
        if (string.IsNullOrWhiteSpace(code))
            return Result<TaxRule>.Failure("tax.code_required", "Tax rule code is required.");
        if (string.IsNullOrWhiteSpace(name))
            return Result<TaxRule>.Failure("tax.name_required", "Tax rule name is required.");
        if (ratePercent < 0m || ratePercent > 100m)
            return Result<TaxRule>.Failure("tax.invalid_rate", "Tax rate must be between 0 and 100.");
        if (dppFactorNumerator <= 0m || dppFactorDenominator <= 0m)
            return Result<TaxRule>.Failure("tax.invalid_dpp_factor", "DPP factor numerator and denominator must be positive.");
        if (effectiveToUtc.HasValue && effectiveToUtc.Value < effectiveFromUtc)
            return Result<TaxRule>.Failure("tax.invalid_window", "EffectiveToUtc cannot precede EffectiveFromUtc.");

        var normalizedCode = code.Trim().ToUpperInvariant();
        var rule = new TaxRule(
            Guid.NewGuid(),
            tenantId,
            normalizedCode,
            name.Trim(),
            taxType,
            ratePercent,
            dppFactorNumerator,
            dppFactorDenominator,
            effectiveFromUtc,
            effectiveToUtc,
            true);

        await _repo.SaveTaxRuleAsync(rule, ct);
        return Result<TaxRule>.Success(rule);
    }

    public async Task<Result<TaxCalculationResult>> CalculateIndonesiaTaxAsync(
        Guid tenantId,
        decimal taxBaseAmount,
        DateTimeOffset transactionDateUtc,
        string? pphRuleCode = null,
        CancellationToken ct = default)
    {
        if (taxBaseAmount < 0m)
            return Result<TaxCalculationResult>.Failure("tax.invalid_base", "Tax base amount cannot be negative.");

        var activeRules = (await _repo.ListTaxRulesAsync(tenantId, ct))
            .Where(r => r.IsActive
                        && r.EffectiveFromUtc <= transactionDateUtc
                        && (!r.EffectiveToUtc.HasValue || transactionDateUtc <= r.EffectiveToUtc.Value))
            .ToList();

        var ppnRule = activeRules
            .Where(r => r.TaxType is TaxRuleType.PpnStandard or TaxRuleType.PpnDppNilaiLain)
            .OrderByDescending(r => r.EffectiveFromUtc)
            .ThenBy(r => r.Id)
            .FirstOrDefault();

        if (ppnRule is null)
            return Result<TaxCalculationResult>.Failure("tax.ppn_rule_not_found", $"No active PPN rule found for {transactionDateUtc:yyyy-MM-dd}.");

        // Multiply before dividing to avoid repeating decimal drift on 11/12 DPP Nilai Lain
        var dppNilaiLain = ppnRule.TaxType == TaxRuleType.PpnDppNilaiLain
            ? Math.Round((taxBaseAmount * ppnRule.DppFactorNumerator) / ppnRule.DppFactorDenominator, 0, MidpointRounding.AwayFromZero)
            : Math.Round(taxBaseAmount, 0, MidpointRounding.AwayFromZero);

        var ppnAmount = Math.Round((dppNilaiLain * ppnRule.RatePercent) / 100m, 0, MidpointRounding.AwayFromZero);

        decimal pphAmount = 0m;
        string? appliedPphCode = null;
        TaxRuleType? appliedPphType = null;
        if (!string.IsNullOrWhiteSpace(pphRuleCode))
        {
            var trimmedPphCode = pphRuleCode.Trim();
            var pphRule = activeRules
                .Where(r => r.Code.Equals(trimmedPphCode, StringComparison.OrdinalIgnoreCase)
                            && r.TaxType is TaxRuleType.Pph22 or TaxRuleType.Pph23)
                .OrderByDescending(r => r.EffectiveFromUtc)
                .ThenBy(r => r.Id)
                .FirstOrDefault();

            if (pphRule is null)
                return Result<TaxCalculationResult>.Failure("tax.pph_rule_not_found", $"Active PPh rule '{pphRuleCode}' not found.");

            appliedPphCode = pphRule.Code;
            appliedPphType = pphRule.TaxType;
            pphAmount = Math.Round((taxBaseAmount * pphRule.RatePercent) / 100m, 0, MidpointRounding.AwayFromZero);
        }

        // Indonesia tax rules:
        // - PPh 22 is a tax collection (pungutan) ADDED to invoice payable (+ pphAmount)
        // - PPh 23 is a tax withholding (pemotongan) DEDUCTED from invoice payable (- pphAmount)
        var signedPphEffect = appliedPphType == TaxRuleType.Pph22 ? pphAmount : -pphAmount;
        var netPayable = Math.Round(taxBaseAmount + ppnAmount + signedPphEffect, 0, MidpointRounding.AwayFromZero);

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

    public async Task<Result<TaxInvoice>> IssueFakturPajakAsync(
        Guid tenantId,
        string nsfpNumber,
        string sourceInvoiceNumber,
        string sellerNpwp,
        string buyerNpwp,
        string buyerName,
        decimal taxBaseAmount,
        DateTimeOffset transactionDateUtc,
        string? pphRuleCode = null,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return Result<TaxInvoice>.Failure("tax.tenant_required", "Tenant ID is required.");
        if (taxBaseAmount <= 0m)
            return Result<TaxInvoice>.Failure("tax.invalid_base", "Faktur Pajak tax base amount must be greater than zero.");
        if (string.IsNullOrWhiteSpace(nsfpNumber))
            return Result<TaxInvoice>.Failure("tax.nsfp_required", "NSFP number is required.");
        if (string.IsNullOrWhiteSpace(sourceInvoiceNumber)
            || string.IsNullOrWhiteSpace(sellerNpwp)
            || string.IsNullOrWhiteSpace(buyerNpwp)
            || string.IsNullOrWhiteSpace(buyerName))
        {
            return Result<TaxInvoice>.Failure("tax.required_fields_missing", "SourceInvoiceNumber, SellerNpwp, BuyerNpwp, and BuyerName are required.");
        }

        var normalizedNsfp = nsfpNumber.Trim().ToUpperInvariant();
        var taxLock = GetTaxLock(tenantId);
        await taxLock.WaitAsync(ct);
        try
        {
            if (await _repo.FindTaxInvoiceByNsfpAsync(tenantId, normalizedNsfp, ct) is not null)
                return Result<TaxInvoice>.Failure("tax.duplicate_nsfp", $"NSFP '{normalizedNsfp}' already issued.");

            var calc = await CalculateIndonesiaTaxAsync(tenantId, taxBaseAmount, transactionDateUtc, pphRuleCode, ct);
            if (!calc.IsSuccess || calc.Value is null)
                return Result<TaxInvoice>.Failure(calc.Error?.Code ?? "tax.calc_failed", calc.Error?.Message ?? "Tax calculation failed.");

            var inv = new TaxInvoice(
                Guid.NewGuid(),
                tenantId,
                normalizedNsfp,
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

            await _repo.SaveTaxInvoiceAsync(inv, ct);
            return Result<TaxInvoice>.Success(inv);
        }
        finally
        {
            taxLock.Release();
        }
    }

    public async Task<Result<string>> ExportCoretaxCsvAsync(Guid tenantId, CancellationToken ct = default)
    {
        var invoices = (await _repo.ListTaxInvoicesAsync(tenantId, ct))
            .Where(i => i.Status == TaxInvoiceStatus.Issued)
            .ToList();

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

    public async Task<Result<string>> ExportCoretaxXmlAsync(Guid tenantId, CancellationToken ct = default)
    {
        var invoices = (await _repo.ListTaxInvoicesAsync(tenantId, ct))
            .Where(i => i.Status == TaxInvoiceStatus.Issued)
            .ToList();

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
            sb.AppendLine($"    <PPhCode>{SecurityElement.Escape(i.PphCode ?? string.Empty)}</PPhCode>");
            sb.AppendLine($"    <PPh>{i.PphAmount.ToString("0.00", CultureInfo.InvariantCulture)}</PPh>");
            sb.AppendLine($"    <TotalPayable>{i.TotalPayableAmount.ToString("0.00", CultureInfo.InvariantCulture)}</TotalPayable>");
            sb.AppendLine("  </TaxInvoice>");
        }
        sb.AppendLine("</TaxInvoiceBulk>");
        return Result<string>.Success(sb.ToString());
    }

    public async Task<Result<PromotionRule>> CreatePromotionAsync(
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
        DateTimeOffset effectiveToUtc,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result<PromotionRule>.Failure("promo.code_required", "Promotion code is required.");
        if (string.IsNullOrWhiteSpace(name))
            return Result<PromotionRule>.Failure("promo.name_required", "Promotion name is required.");
        if (discountValue < 0m)
            return Result<PromotionRule>.Failure("promo.invalid_discount", "DiscountValue cannot be negative.");
        if (promoType == PromotionType.Percentage && (discountValue <= 0m || discountValue > 100m))
            return Result<PromotionRule>.Failure("promo.invalid_discount", "Percentage discount must be between 0 (exclusive) and 100.");
        if (promoType == PromotionType.FixedAmount && discountValue <= 0m)
            return Result<PromotionRule>.Failure("promo.invalid_discount", "FixedAmount discount must be positive.");
        if (promoType == PromotionType.BuyXGetY && (buyQuantity <= 0 || freeQuantity <= 0))
            return Result<PromotionRule>.Failure("promo.invalid_bxgy", "BuyXGetY requires positive BuyQuantity and FreeQuantity.");
        if (minOrderAmount < 0m)
            return Result<PromotionRule>.Failure("promo.invalid_min_order", "MinOrderAmount cannot be negative.");
        if (budgetCap <= 0m)
            return Result<PromotionRule>.Failure("promo.invalid_budget", "BudgetCap must be positive.");
        if (effectiveToUtc < effectiveFromUtc)
            return Result<PromotionRule>.Failure("promo.invalid_window", "EffectiveToUtc must be >= EffectiveFromUtc.");

        var normalizedCode = code.Trim().ToUpperInvariant();
        var promoLock = GetPromoLock(tenantId);
        await promoLock.WaitAsync(ct);
        try
        {
            if (await _repo.FindPromotionByCodeAsync(tenantId, normalizedCode, ct) is not null)
                return Result<PromotionRule>.Failure("promo.duplicate_code", $"Promotion '{normalizedCode}' already exists.");

            var rule = new PromotionRule(
                Guid.NewGuid(),
                tenantId,
                normalizedCode,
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

            await _repo.SavePromotionAsync(rule, ct);
            return Result<PromotionRule>.Success(rule);
        }
        finally
        {
            promoLock.Release();
        }
    }

    public async Task<Result<PromotionEvaluationResult>> EvaluateAndApplyPromotionsAsync(
        Guid tenantId,
        decimal unitPrice,
        int quantity,
        DateTimeOffset orderDateUtc,
        bool commitBudgetUsage = true,
        CancellationToken ct = default)
    {
        if (unitPrice < 0m || quantity <= 0)
            return Result<PromotionEvaluationResult>.Failure("promo.invalid_order", "UnitPrice must be >= 0 and Quantity > 0.");

        var grossAmount = Math.Round(unitPrice * quantity, 2, MidpointRounding.AwayFromZero);

        var promoLock = GetPromoLock(tenantId);
        await promoLock.WaitAsync(ct);
        try
        {
            var activePromos = (await _repo.ListPromotionsAsync(tenantId, ct))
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
                        if (unitPrice <= 0m)
                        {
                            candidates.Add((p, 0m, 0, "BuyXGetY requires positive unit price for budget valuation"));
                            continue;
                        }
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

            // ADR-015: Non-stackable by default — pick single best non-stackable by Priority asc, Discount desc, Code asc
            var selected = new List<(PromotionRule Rule, decimal Discount, int FreeUnits)>();

            var nonStackable = eligible.Where(e => !e.Rule.IsStackable)
                .OrderBy(e => e.Rule.Priority)
                .ThenByDescending(e => e.Discount)
                .ThenBy(e => e.Rule.Code, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Rule.Id)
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

            foreach (var stackable in eligible.Where(e => e.Rule.IsStackable)
                         .OrderBy(e => e.Rule.Priority)
                         .ThenBy(e => e.Rule.Code, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(e => e.Rule.Id))
            {
                selected.Add((stackable.Rule, stackable.Discount, stackable.FreeUnits));
            }

            decimal totalDiscount = 0m;
            int totalFreeUnits = 0;

            foreach (var item in selected)
            {
                var remainingOrderRoom = Math.Max(0m, grossAmount - totalDiscount);
                var cappedDiscount = Math.Min(item.Discount, remainingOrderRoom);
                var awardedFreeUnits = item.FreeUnits;

                // Prevent free goods from being awarded when remaining order room cannot cover their valued cost
                if (item.Rule.PromoType == PromotionType.BuyXGetY)
                {
                    awardedFreeUnits = unitPrice > 0m
                        ? Math.Min(item.FreeUnits, (int)Math.Floor(cappedDiscount / unitPrice))
                        : 0;
                    cappedDiscount = Math.Round(awardedFreeUnits * unitPrice, 2, MidpointRounding.AwayFromZero);

                    if (awardedFreeUnits <= 0 || cappedDiscount <= 0m)
                    {
                        breakdown.Add(new PromotionEvaluationItem(
                            item.Rule.Code,
                            item.Rule.Name,
                            item.Rule.PromoType,
                            0m,
                            0,
                            false,
                            "No remaining order value for free goods"));
                        continue;
                    }
                }
                else if (cappedDiscount <= 0m)
                {
                    breakdown.Add(new PromotionEvaluationItem(
                        item.Rule.Code,
                        item.Rule.Name,
                        item.Rule.PromoType,
                        0m,
                        0,
                        false,
                        "No remaining order value for discount"));
                    continue;
                }

                totalDiscount += cappedDiscount;
                totalFreeUnits += awardedFreeUnits;

                if (commitBudgetUsage && cappedDiscount > 0m)
                {
                    var updated = item.Rule with { BudgetUsed = item.Rule.BudgetUsed + cappedDiscount };
                    await _repo.SavePromotionAsync(updated, ct);
                }

                breakdown.Add(new PromotionEvaluationItem(
                    item.Rule.Code,
                    item.Rule.Name,
                    item.Rule.PromoType,
                    cappedDiscount,
                    awardedFreeUnits,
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
        finally
        {
            promoLock.Release();
        }
    }

    public Task<IReadOnlyList<TaxRule>> ListTaxRulesAsync(Guid tenantId, CancellationToken ct = default) => _repo.ListTaxRulesAsync(tenantId, ct);
    public Task<TaxInvoice?> FindTaxInvoiceAsync(Guid tenantId, Guid invoiceId, CancellationToken ct = default) =>
        tenantId == Guid.Empty || invoiceId == Guid.Empty ? Task.FromResult<TaxInvoice?>(null) : _repo.FindTaxInvoiceAsync(tenantId, invoiceId, ct);
    public Task<IReadOnlyList<TaxInvoice>> ListTaxInvoicesAsync(Guid tenantId, CancellationToken ct = default) => _repo.ListTaxInvoicesAsync(tenantId, ct);
    public Task<IReadOnlyList<PromotionRule>> ListPromotionsAsync(Guid tenantId, CancellationToken ct = default) => _repo.ListPromotionsAsync(tenantId, ct);

    private static string EscapeCsv(string? value)
    {
        var safe = value ?? string.Empty;
        // Neutralize spreadsheet CSV formula injection (CWE-1236)
        if (safe.Length > 0 && safe[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            safe = "'" + safe;
        }

        if (safe.Contains(',') || safe.Contains('"') || safe.Contains('\n') || safe.Contains('\r'))
            return $"\"{safe.Replace("\"", "\"\"")}\"";
        return safe;
    }
}
