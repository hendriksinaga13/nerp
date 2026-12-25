using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Promotion.Domain;

namespace NERP.Modules.Promotion.Application;

public sealed class PromotionEngineService(
    IPromotionRepository repo,
    IPromotionMasterDataPort masterData,
    IClock clock)
{
    private readonly SemaphoreSlim[] _budgetStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private static readonly byte[] EphemeralPromoHmacKey = ResolveSigningKey();

    private SemaphoreSlim GetBudgetLock(Guid tenantId, Guid key)
        => _budgetStripes[(int)((uint)HashCode.Combine(tenantId, key) % (uint)_budgetStripes.Length)];

    private static byte[] ResolveSigningKey()
    {
        var configured = Environment.GetEnvironmentVariable("NERP_PROMO_HMAC_KEY");
        return !string.IsNullOrWhiteSpace(configured)
            ? SHA256.HashData(Encoding.UTF8.GetBytes(configured))
            : RandomNumberGenerator.GetBytes(32);
    }

    private static readonly HashSet<string> SupportedBenefitTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PERCENTAGE", "FIXED_AMOUNT", "QUANTITY_TIER", "VALUE_TIER",
        "BUY_X_GET_Y", "BUNDLE", "MIX_AND_MATCH", "CART_THRESHOLD"
    };

    // =========================================================================
    // Wave DPE-1: Campaign & Promotion Draft Lifecycle
    // =========================================================================
    public async Task<Result<PromotionCampaignRecord>> CreateCampaignAsync(
        Guid tenantId, string code, string name, string ownerName, string? objective, string? costCenterRef,
        string businessTimezone, DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<PromotionCampaignRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Campaign code and name are required.");
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            return Result<PromotionCampaignRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "EffectiveTo must be strictly > EffectiveFrom.");

        var normCode = code.Trim().ToUpperInvariant();
        if ((await repo.ListCampaignsAsync(tenantId, ct)).Any(c => c.Code.Equals(normCode, StringComparison.OrdinalIgnoreCase)))
            return Result<PromotionCampaignRecord>.Failure("CONFLICT", $"Campaign code '{normCode}' already exists.");

        var now = clock.UtcNow;
        var camp = new PromotionCampaignRecord(
            Guid.NewGuid(), tenantId, normCode, name.Trim(),
            string.IsNullOrWhiteSpace(ownerName) ? actor : ownerName.Trim(),
            string.IsNullOrWhiteSpace(objective) ? null : objective.Trim(),
            string.IsNullOrWhiteSpace(costCenterRef) ? null : costCenterRef.Trim(),
            string.IsNullOrWhiteSpace(businessTimezone) ? "Asia/Jakarta" : businessTimezone.Trim(),
            "Active", effectiveFrom, effectiveTo, 0, now, actor, now, actor);
        await repo.SaveCampaignAsync(camp, ct);
        return Result<PromotionCampaignRecord>.Success(camp);
    }

    public async Task<Result<(PromotionHeaderRecord Promotion, PromotionVersionRecord InitialVersion)>> CreatePromotionDraftAsync(
        Guid tenantId, Guid campaignId, string code, string name, string promotionType, int priority,
        string? exclusivityGroup, bool isStackable, DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo, string actor, CancellationToken ct = default)
    {
        var camp = await repo.GetCampaignByIdAsync(tenantId, campaignId, ct);
        if (camp is null)
            return Result<(PromotionHeaderRecord, PromotionVersionRecord)>.Failure("NOT_FOUND", "Campaign not found.");
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<(PromotionHeaderRecord, PromotionVersionRecord)>.Failure("PROMOTION_CONFIGURATION_INVALID", "Promotion code and name are required.");
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            return Result<(PromotionHeaderRecord, PromotionVersionRecord)>.Failure("PROMOTION_CONFIGURATION_INVALID", "EffectiveTo must be strictly > EffectiveFrom.");

        var normCode = code.Trim().ToUpperInvariant();
        if ((await repo.ListPromotionsAsync(tenantId, null, ct)).Any(p => p.Code.Equals(normCode, StringComparison.OrdinalIgnoreCase)))
            return Result<(PromotionHeaderRecord, PromotionVersionRecord)>.Failure("CONFLICT", $"Promotion code '{normCode}' already exists.");

        var now = clock.UtcNow;
        var promo = new PromotionHeaderRecord(
            Guid.NewGuid(), tenantId, campaignId, normCode, name.Trim(),
            string.IsNullOrWhiteSpace(promotionType) ? "PERCENTAGE" : promotionType.Trim().ToUpperInvariant(),
            priority,
            string.IsNullOrWhiteSpace(exclusivityGroup) ? "DEFAULT" : exclusivityGroup.Trim().ToUpperInvariant(),
            isStackable, "Draft", effectiveFrom, effectiveTo, 0, now, actor, now, actor);
        var v1 = new PromotionVersionRecord(Guid.NewGuid(), tenantId, promo.Id, 1, "Draft", null, null, null, now, actor);

        await repo.SavePromotionAsync(promo, ct);
        await repo.SaveVersionAsync(v1, ct);
        return Result<(PromotionHeaderRecord, PromotionVersionRecord)>.Success((promo, v1));
    }

    public async Task<Result<PromotionVersionRecord>> CreateNewDraftVersionAsync(Guid tenantId, Guid promotionId, string actor, CancellationToken ct = default)
    {
        var promo = await repo.GetPromotionByIdAsync(tenantId, promotionId, ct);
        if (promo is null) return Result<PromotionVersionRecord>.Failure("NOT_FOUND", "Promotion not found.");
        var versions = await repo.ListVersionsAsync(tenantId, promotionId, ct);
        var nextNo = versions.Count == 0 ? 1 : versions.Max(v => v.VersionNo) + 1;
        var draft = new PromotionVersionRecord(Guid.NewGuid(), tenantId, promotionId, nextNo, "Draft", null, null, null, clock.UtcNow, actor);
        await repo.SaveVersionAsync(draft, ct);
        return Result<PromotionVersionRecord>.Success(draft);
    }

    public async Task<Result<PromotionTargetRecord>> AddTargetToDraftVersionAsync(
        Guid tenantId, Guid versionId, string targetType, Guid? targetId, string? targetCode, bool isExclusion = false, CancellationToken ct = default)
    {
        var ver = await repo.GetVersionByIdAsync(tenantId, versionId, ct);
        if (ver is null) return Result<PromotionTargetRecord>.Failure("NOT_FOUND", "Promotion version not found.");
        if (!ver.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<PromotionTargetRecord>.Failure("PROMOTION_IMMUTABLE", $"Version {ver.VersionNo} ({ver.Status}) is immutable; create a new draft version.");
        if (string.IsNullOrWhiteSpace(targetType))
            return Result<PromotionTargetRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "TargetType is required.");

        var rec = new PromotionTargetRecord(Guid.NewGuid(), tenantId, versionId, targetType.Trim().ToUpperInvariant(), targetId, targetCode?.Trim(), isExclusion);
        await repo.SaveTargetAsync(rec, ct);
        return Result<PromotionTargetRecord>.Success(rec);
    }

    public async Task<Result<PromotionBenefitRecord>> AddBenefitToDraftVersionAsync(
        Guid tenantId, Guid versionId, string benefitType, decimal? discountPercent, decimal? discountAmount,
        decimal? minQty, decimal? minAmount, int? buyQty, int? freeQty, Guid? rewardProductId, Guid? rewardUomId,
        decimal? maxDiscountCap, decimal? bundlePrice, CancellationToken ct = default)
    {
        var ver = await repo.GetVersionByIdAsync(tenantId, versionId, ct);
        if (ver is null) return Result<PromotionBenefitRecord>.Failure("NOT_FOUND", "Promotion version not found.");
        if (!ver.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<PromotionBenefitRecord>.Failure("PROMOTION_IMMUTABLE", $"Version {ver.VersionNo} ({ver.Status}) is immutable; create a new draft version.");

        var normType = benefitType?.Trim().ToUpperInvariant() ?? "";
        if (!SupportedBenefitTypes.Contains(normType))
            return Result<PromotionBenefitRecord>.Failure("PROMOTION_RULE_UNSUPPORTED", $"Unsupported benefit type '{benefitType}'.");
        if (discountPercent is < 0m or > 100m)
            return Result<PromotionBenefitRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "DiscountPercent must be between 0 and 100.");
        if (discountAmount is < 0m || maxDiscountCap is < 0m || bundlePrice is < 0m)
            return Result<PromotionBenefitRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Monetary benefit values cannot be negative.");
        if (normType == "BUY_X_GET_Y" && (buyQty is not > 0 || freeQty is not > 0))
            return Result<PromotionBenefitRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "BUY_X_GET_Y requires BuyQty > 0 and FreeQty > 0.");

        var rec = new PromotionBenefitRecord(
            Guid.NewGuid(), tenantId, versionId, normType,
            discountPercent, discountAmount, minQty, minAmount,
            buyQty, freeQty, rewardProductId, rewardUomId, maxDiscountCap, bundlePrice);
        await repo.SaveBenefitAsync(rec, ct);
        return Result<PromotionBenefitRecord>.Success(rec);
    }

    // =========================================================================
    // Wave DPE-2: Maker-Checker Approval (SoD), Immutable Publish & Lifecycle
    // =========================================================================
    public async Task<Result<PromotionVersionRecord>> SubmitVersionForApprovalAsync(Guid tenantId, Guid versionId, string actor, string? reason, CancellationToken ct = default)
    {
        var ver = await repo.GetVersionByIdAsync(tenantId, versionId, ct);
        if (ver is null) return Result<PromotionVersionRecord>.Failure("NOT_FOUND", "Promotion version not found.");
        if (!ver.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<PromotionVersionRecord>.Failure("CONFLICT", $"Only Draft versions can be submitted (current: {ver.Status}).");

        var benefits = await repo.ListBenefitsAsync(tenantId, versionId, ct);
        if (benefits.Count == 0)
            return Result<PromotionVersionRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Cannot submit a promotion version without at least one benefit.");

        var pending = ver with { Status = "PendingApproval" };
        await repo.SaveVersionAsync(pending, ct);
        await repo.SaveApprovalAsync(new PromotionApprovalRecord(Guid.NewGuid(), tenantId, versionId, "SUBMIT", actor, null, "Pending", reason, false, clock.UtcNow), ct);
        return Result<PromotionVersionRecord>.Success(pending);
    }

    public async Task<Result<PromotionVersionRecord>> ReviewVersionApprovalAsync(Guid tenantId, Guid versionId, bool approve, string reviewerActor, string? reason, CancellationToken ct = default)
    {
        var ver = await repo.GetVersionByIdAsync(tenantId, versionId, ct);
        if (ver is null) return Result<PromotionVersionRecord>.Failure("NOT_FOUND", "Promotion version not found.");
        if (!ver.Status.Equals("PendingApproval", StringComparison.OrdinalIgnoreCase))
            return Result<PromotionVersionRecord>.Failure("CONFLICT", $"Version is not PendingApproval (current: {ver.Status}).");

        var approvals = await repo.ListApprovalsAsync(tenantId, versionId, ct);
        var submitter = approvals.LastOrDefault(a => a.Action == "SUBMIT")?.RequestedBy ?? ver.CreatedBy;
        if (reviewerActor.Equals(submitter, StringComparison.OrdinalIgnoreCase))
            return Result<PromotionVersionRecord>.Failure("PROMO_SOD_VIOLATION", "Creator/submitter cannot approve or reject their own promotion (Segregation of Duties).");

        var nextStatus = approve ? "Approved" : "Draft";
        var updated = ver with { Status = nextStatus };
        await repo.SaveVersionAsync(updated, ct);
        await repo.SaveApprovalAsync(new PromotionApprovalRecord(
            Guid.NewGuid(), tenantId, versionId, approve ? "APPROVE" : "REJECT", submitter, reviewerActor,
            approve ? "Approved" : "Rejected", reason, false, clock.UtcNow), ct);
        return Result<PromotionVersionRecord>.Success(updated);
    }

    public async Task<Result<PromotionVersionRecord>> PublishVersionAsync(Guid tenantId, Guid promotionId, Guid? versionId, string actor, bool isEmergency = false, string? emergencyReason = null, CancellationToken ct = default)
    {
        var promo = await repo.GetPromotionByIdAsync(tenantId, promotionId, ct);
        if (promo is null) return Result<PromotionVersionRecord>.Failure("NOT_FOUND", "Promotion not found.");

        var versions = await repo.ListVersionsAsync(tenantId, promotionId, ct);
        var target = versionId.HasValue
            ? versions.FirstOrDefault(v => v.Id == versionId.Value)
            : versions.FirstOrDefault(v => v.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase)
                                           || (isEmergency && v.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase)));
        if (target is null)
            return Result<PromotionVersionRecord>.Failure("NOT_FOUND", "No eligible Approved version found to publish.");

        if (!target.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase))
        {
            if (!isEmergency || !target.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
                return Result<PromotionVersionRecord>.Failure("CONFLICT", $"Version {target.VersionNo} must be Approved before publishing (current: {target.Status}).");
            if (string.IsNullOrWhiteSpace(emergencyReason))
                return Result<PromotionVersionRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Emergency publication requires an explicit audit reason.");
        }

        var benefits = await repo.ListBenefitsAsync(tenantId, target.Id, ct);
        if (benefits.Count == 0)
            return Result<PromotionVersionRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Cannot publish a promotion version without benefits.");

        var targets = await repo.ListTargetsAsync(tenantId, target.Id, ct);
        var canonical = string.Join("|",
            benefits.OrderBy(b => b.BenefitType).ThenBy(b => b.MinQty ?? 0m).ThenBy(b => b.MinAmount ?? 0m)
                .Select(b => $"{b.BenefitType}:{b.DiscountPercent}:{b.DiscountAmount}:{b.MinQty}:{b.MinAmount}:{b.BuyQty}:{b.FreeQty}:{b.RewardProductId}:{b.MaxDiscountCap}:{b.BundlePrice}"))
            + "||" + string.Join("|", targets.OrderBy(t => t.TargetType).ThenBy(t => t.TargetId).Select(t => $"{t.TargetType}:{t.TargetId}:{t.TargetCode}:{t.IsExclusion}"));
        var contentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}|{promotionId}|v{target.VersionNo}|{canonical}"))).ToLowerInvariant();
        var now = clock.UtcNow;

        foreach (var prev in versions.Where(v => v.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)))
            await repo.SaveVersionAsync(prev with { Status = "Superseded" }, ct);

        var published = target with { Status = "Published", PublishedAtUtc = now, PublishedBy = actor, ContentHash = contentHash };
        await repo.SaveVersionAsync(published, ct);
        await repo.SavePromotionAsync(promo with { Status = "Published", Version = promo.Version + 1, UpdatedAtUtc = now, UpdatedBy = actor }, ct);
        if (isEmergency)
            await repo.SaveApprovalAsync(new PromotionApprovalRecord(Guid.NewGuid(), tenantId, target.Id, "EMERGENCY_PUBLISH", actor, actor, "EmergencyPublished", emergencyReason, true, now), ct);

        return Result<PromotionVersionRecord>.Success(published);
    }

    public async Task<Result<PromotionHeaderRecord>> SuspendOrRetirePromotionAsync(Guid tenantId, Guid promotionId, string newStatus, string actor, CancellationToken ct = default)
    {
        var promo = await repo.GetPromotionByIdAsync(tenantId, promotionId, ct);
        if (promo is null) return Result<PromotionHeaderRecord>.Failure("NOT_FOUND", "Promotion not found.");
        var updated = promo with { Status = newStatus, Version = promo.Version + 1, UpdatedAtUtc = clock.UtcNow, UpdatedBy = actor };
        await repo.SavePromotionAsync(updated, ct);
        return Result<PromotionHeaderRecord>.Success(updated);
    }

    // =========================================================================
    // Waves DPE-3..DPE-5: Deterministic Cart Evaluator, Conflict & Pro-Rata Allocator
    // =========================================================================
    public async Task<Result<PromotionCartEvaluationResultDto>> EvaluateCartAsync(
        Guid tenantId, PromotionEvaluateCartRequest req, string actor, string? correlationId, bool persistAudit = true, CancellationToken ct = default)
    {
        if (req.Lines is null || req.Lines.Count == 0)
            return Result<PromotionCartEvaluationResultDto>.Failure("PROMOTION_CONTEXT_INVALID", "At least one cart line is required.");
        if (string.IsNullOrWhiteSpace(req.CurrencyCode) || req.CurrencyCode.Trim().Length != 3)
            return Result<PromotionCartEvaluationResultDto>.Failure("PROMOTION_CONTEXT_INVALID", "Valid 3-letter ISO currencyCode is required.");
        if (req.Lines.Any(l => l.Quantity <= 0m || l.UnitPrice < 0m))
            return Result<PromotionCartEvaluationResultDto>.Failure("PROMOTION_CONTEXT_INVALID", "Line quantity must be > 0 and unitPrice >= 0.");

        var normCurrency = req.CurrencyCode.Trim().ToUpperInvariant();
        var scale = normCurrency == "IDR" ? 0 : 2;
        PromoCustomerContext? custCtx = req.CustomerId.HasValue
            ? await masterData.ResolveCustomerAsync(tenantId, req.CustomerId.Value, ct)
            : null;

        var resolvedLines = new List<ResolvedCartLine>(req.Lines.Count);
        foreach (var line in req.Lines.OrderBy(l => l.LineNo))
        {
            var prodCtx = await masterData.ResolveProductAsync(tenantId, line.ProductId, line.UomId, ct);
            var factor = prodCtx?.RequestedToBaseFactor ?? 1m;
            var baseQty = decimal.Round(line.Quantity * factor, 6, MidpointRounding.AwayFromZero);
            var gross = decimal.Round(line.Quantity * line.UnitPrice, scale, MidpointRounding.AwayFromZero);
            resolvedLines.Add(new ResolvedCartLine(line, prodCtx, baseQty, gross));
        }

        var grossSubtotal = resolvedLines.Sum(l => l.GrossAmount);
        var campaigns = (await repo.ListCampaignsAsync(tenantId, ct))
            .Where(c => c.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) && IsEffective(req.TransactionAt, c.EffectiveFrom, c.EffectiveTo))
            .ToDictionary(c => c.Id);

        var activePromos = (await repo.ListPromotionsAsync(tenantId, null, ct))
            .Where(p => p.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)
                        && campaigns.ContainsKey(p.CampaignId)
                        && IsEffective(req.TransactionAt, p.EffectiveFrom, p.EffectiveTo))
            .ToList();

        var candidates = new List<PromoCandidate>();
        var traces = new List<PromotionRuleDecisionTraceDto>();

        foreach (var promo in activePromos)
        {
            var pubVer = (await repo.ListVersionsAsync(tenantId, promo.Id, ct))
                .FirstOrDefault(v => v.Status.Equals("Published", StringComparison.OrdinalIgnoreCase));
            if (pubVer is null) continue;

            var targets = await repo.ListTargetsAsync(tenantId, pubVer.Id, ct);
            var benefits = await repo.ListBenefitsAsync(tenantId, pubVer.Id, ct);
            if (benefits.Count == 0) continue;

            if (!ContextMatchesTargets(targets, req, custCtx))
            {
                traces.Add(new PromotionRuleDecisionTraceDto(promo.Id, pubVer.Id, promo.Code, promo.Priority, "SKIPPED", "CONTEXT_NOT_ELIGIBLE", 0m, 0m));
                continue;
            }

            var eligibleLines = resolvedLines.Where(l => LineMatchesTargets(targets, l)).ToList();
            if (eligibleLines.Count == 0)
            {
                traces.Add(new PromotionRuleDecisionTraceDto(promo.Id, pubVer.Id, promo.Code, promo.Priority, "SKIPPED", "NO_ELIGIBLE_LINES", 0m, 0m));
                continue;
            }

            var evalBenefit = ComputeCandidateBenefit(promo, pubVer, benefits, eligibleLines, scale);
            if (evalBenefit.TotalDiscount <= 0m && evalBenefit.Bonuses.Count == 0)
            {
                traces.Add(new PromotionRuleDecisionTraceDto(promo.Id, pubVer.Id, promo.Code, promo.Priority, "SKIPPED", "THRESHOLD_NOT_MET", 0m, 0m));
                continue;
            }

            candidates.Add(evalBenefit);
        }

        var evalId = Guid.NewGuid();
        var ctxHash = ComputeContextHash(tenantId, req);

        // Conflict & Stacking Resolution per ExclusivityGroup (DPE-OD-002..005)
        var selected = new List<PromoCandidate>();
        foreach (var grp in candidates.GroupBy(c => c.Promo.ExclusivityGroup, StringComparer.OrdinalIgnoreCase))
        {
            var ordered = grp.OrderBy(c => c.Promo.Priority).ThenBy(c => c.Promo.Code, StringComparer.OrdinalIgnoreCase).ToList();
            var topPriority = ordered[0].Promo.Priority;
            var topNonStackable = ordered.Where(c => c.Promo.Priority == topPriority && !c.Promo.IsStackable).ToList();

            if (topNonStackable.Count > 1)
            {
                if (persistAudit)
                    await repo.SaveEvaluationAsync(new PromotionEvaluationRecord(evalId, tenantId, ctxHash, "Conflict", "PROMOTION_CONFLICT", normCurrency, 0m, 0m, correlationId, clock.UtcNow, actor), ct);
                return Result<PromotionCartEvaluationResultDto>.Failure("PROMOTION_CONFLICT",
                    $"Ambiguous equal-priority ({topPriority}) non-stackable promotions in group '{grp.Key}': {string.Join(", ", topNonStackable.Select(x => x.Promo.Code))}.");
            }

            var exclusiveApplied = false;
            foreach (var cand in ordered)
            {
                if (exclusiveApplied && !cand.Promo.IsStackable)
                {
                    traces.Add(new PromotionRuleDecisionTraceDto(cand.Promo.Id, cand.Version.Id, cand.Promo.Code, cand.Promo.Priority, "REJECTED", "EXCLUDED_BY_HIGHER_PRIORITY", cand.TotalDiscount, cand.TotalBonusQty));
                    continue;
                }

                selected.Add(cand);
                traces.Add(new PromotionRuleDecisionTraceDto(cand.Promo.Id, cand.Version.Id, cand.Promo.Code, cand.Promo.Priority, "APPLIED", "MATCHED_PRIORITY_POLICY", cand.TotalDiscount, cand.TotalBonusQty));
                if (!cand.Promo.IsStackable) exclusiveApplied = true;
            }
        }

        // Eligible-Only Deterministic Pro-Rata Allocation (DPE-OD-012)
        var lineDiscountMap = resolvedLines.ToDictionary(l => l.Input.LineNo, _ => 0m);
        var linePromoCodes = resolvedLines.ToDictionary(l => l.Input.LineNo, _ => new List<string>());
        var allBonuses = new List<PromotionBonusInstructionDto>();

        foreach (var win in selected)
        {
            allBonuses.AddRange(win.Bonuses);
            if (win.TotalDiscount <= 0m) continue;

            var remainingPerLine = win.EligibleLines.ToDictionary(
                l => l.Input.LineNo,
                l => Math.Max(0m, l.GrossAmount - lineDiscountMap[l.Input.LineNo]));
            var totalEligibleRemaining = remainingPerLine.Values.Sum();
            if (totalEligibleRemaining <= 0m) continue;

            var cappedDiscount = Math.Min(win.TotalDiscount, totalEligibleRemaining);
            var allocatedSum = 0m;
            var perLineAlloc = new Dictionary<int, decimal>();

            foreach (var l in win.EligibleLines)
            {
                var rem = remainingPerLine[l.Input.LineNo];
                var share = decimal.Round(cappedDiscount * (rem / totalEligibleRemaining), scale, MidpointRounding.AwayFromZero);
                share = Math.Min(share, rem);
                perLineAlloc[l.Input.LineNo] = share;
                allocatedSum += share;
            }

            // Deterministic residual allocation onto highest-remaining eligible line (tie-broken by LineNo)
            var residual = cappedDiscount - allocatedSum;
            if (residual != 0m)
            {
                var targetLine = win.EligibleLines
                    .OrderByDescending(l => remainingPerLine[l.Input.LineNo] - perLineAlloc[l.Input.LineNo])
                    .ThenBy(l => l.Input.LineNo)
                    .First();
                var maxAdditional = remainingPerLine[targetLine.Input.LineNo] - perLineAlloc[targetLine.Input.LineNo];
                var adj = residual > 0m ? Math.Min(residual, maxAdditional) : Math.Max(residual, -perLineAlloc[targetLine.Input.LineNo]);
                perLineAlloc[targetLine.Input.LineNo] += adj;
            }

            foreach (var kv in perLineAlloc.Where(x => x.Value > 0m))
            {
                lineDiscountMap[kv.Key] += kv.Value;
                linePromoCodes[kv.Key].Add(win.Promo.Code);
            }
        }

        var allocations = resolvedLines.Select(l =>
        {
            var disc = lineDiscountMap[l.Input.LineNo];
            return new PromotionLineAllocationDto(l.Input.LineNo, l.Input.ProductId, l.GrossAmount, disc, Math.Max(0m, l.GrossAmount - disc), linePromoCodes[l.Input.LineNo]);
        }).ToList();

        var totalDiscount = allocations.Sum(a => a.AllocatedDiscount);
        var totalBonusQty = allBonuses.Sum(b => b.BonusQty);
        var netSubtotal = Math.Max(0m, grossSubtotal - totalDiscount);

        if (persistAudit)
            await repo.SaveEvaluationAsync(new PromotionEvaluationRecord(evalId, tenantId, ctxHash, "Success", null, normCurrency, totalDiscount, totalBonusQty, correlationId, clock.UtcNow, actor), ct);

        return Result<PromotionCartEvaluationResultDto>.Success(new PromotionCartEvaluationResultDto(
            "success", evalId, normCurrency, grossSubtotal, totalDiscount, netSubtotal, totalBonusQty, allocations, allBonuses, traces));
    }

    // =========================================================================
    // Wave DPE-6: Concurrency-Safe Idempotent Budget/Quota & Allocation Snapshots
    // =========================================================================
    public async Task<Result<PromotionBudgetRecord>> ConfigureBudgetAsync(
        Guid tenantId, Guid promotionId, decimal? maxBudgetAmount, int? maxRedemptions, int? perCustomerLimit, CancellationToken ct = default)
    {
        if (await repo.GetPromotionByIdAsync(tenantId, promotionId, ct) is null)
            return Result<PromotionBudgetRecord>.Failure("NOT_FOUND", "Promotion not found.");
        if (maxBudgetAmount is < 0m || maxRedemptions is < 0 || perCustomerLimit is < 0)
            return Result<PromotionBudgetRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Budget/quota caps cannot be negative.");

        var gate = GetBudgetLock(tenantId, promotionId);
        await gate.WaitAsync(ct);
        try
        {
            var existing = await repo.GetBudgetByPromotionIdAsync(tenantId, promotionId, ct);
            var rec = existing is not null
                ? existing with { MaxBudgetAmount = maxBudgetAmount, MaxRedemptions = maxRedemptions, PerCustomerLimit = perCustomerLimit, UpdatedAtUtc = clock.UtcNow }
                : new PromotionBudgetRecord(Guid.NewGuid(), tenantId, promotionId, maxBudgetAmount, 0m, 0m, maxRedemptions, 0, 0, perCustomerLimit, clock.UtcNow);
            await repo.SaveBudgetAsync(rec, ct);
            return Result<PromotionBudgetRecord>.Success(rec);
        }
        finally { gate.Release(); }
    }

    public async Task<Result<PromotionUsageReservationRecord>> ReserveUsageAsync(
        Guid tenantId, Guid promotionId, string idempotencyKey, Guid documentId, Guid? customerId, decimal amount, int qty = 1, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || documentId == Guid.Empty || amount < 0m || qty <= 0)
            return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_CONTEXT_INVALID", "IdempotencyKey, DocumentId, non-negative amount, and qty > 0 are required.");

        var normKey = idempotencyKey.Trim();
        var gate = GetBudgetLock(tenantId, promotionId);
        await gate.WaitAsync(ct);
        try
        {
            // Strictly idempotent per (tenant_id, idempotency_key) — DPE-FR-063
            var existing = await repo.GetUsageReservationByIdempotencyKeyAsync(tenantId, normKey, ct);
            if (existing is not null)
                return Result<PromotionUsageReservationRecord>.Success(existing);

            var budget = await repo.GetBudgetByPromotionIdAsync(tenantId, promotionId, ct);
            if (budget is null)
                return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Promotion budget is not configured.");

            if (budget.MaxBudgetAmount.HasValue && (budget.ReservedBudgetAmount + budget.ConsumedBudgetAmount + amount) > budget.MaxBudgetAmount.Value)
                return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_BUDGET_EXCEEDED", $"Monetary budget cap ({budget.MaxBudgetAmount.Value}) exceeded.");

            if (budget.MaxRedemptions.HasValue && (budget.ReservedRedemptions + budget.ConsumedRedemptions + qty) > budget.MaxRedemptions.Value)
                return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_QUOTA_EXCEEDED", $"Redemption quota cap ({budget.MaxRedemptions.Value}) exceeded.");

            if (budget.PerCustomerLimit.HasValue && customerId.HasValue)
            {
                var priorCustQty = (await repo.ListUsageReservationsAsync(tenantId, budget.Id, ct))
                    .Where(r => r.CustomerId == customerId.Value && r.Status is "Reserved" or "Consumed")
                    .Sum(r => r.ReservedQty);
                if (priorCustQty + qty > budget.PerCustomerLimit.Value)
                    return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_QUOTA_EXCEEDED", $"Per-customer limit ({budget.PerCustomerLimit.Value}) exceeded.");
            }

            var now = clock.UtcNow;
            var resRec = new PromotionUsageReservationRecord(
                Guid.NewGuid(), tenantId, budget.Id, normKey, documentId, customerId,
                "Reserved", decimal.Round(amount, 4, MidpointRounding.AwayFromZero), qty, now, now);
            var updatedBudget = budget with
            {
                ReservedBudgetAmount = budget.ReservedBudgetAmount + resRec.ReservedAmount,
                ReservedRedemptions = budget.ReservedRedemptions + qty,
                UpdatedAtUtc = now
            };
            await repo.SaveBudgetAsync(updatedBudget, ct);
            await repo.SaveUsageReservationAsync(resRec, ct);
            return Result<PromotionUsageReservationRecord>.Success(resRec);
        }
        finally { gate.Release(); }
    }

    public async Task<Result<PromotionUsageReservationRecord>> ConsumeUsageAsync(Guid tenantId, Guid reservationId, CancellationToken ct = default)
    {
        var rec = await repo.GetUsageReservationByIdAsync(tenantId, reservationId, ct);
        if (rec is null) return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Usage reservation not found.");
        var budget = await repo.GetBudgetByIdAsync(tenantId, rec.BudgetId, ct);
        if (budget is null) return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Promotion budget not found.");

        var gate = GetBudgetLock(tenantId, budget.PromotionId);
        await gate.WaitAsync(ct);
        try
        {
            rec = await repo.GetUsageReservationByIdAsync(tenantId, reservationId, ct);
            budget = await repo.GetBudgetByIdAsync(tenantId, rec!.BudgetId, ct);
            if (rec.Status == "Consumed") return Result<PromotionUsageReservationRecord>.Success(rec);
            if (rec.Status != "Reserved") return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_USAGE_RESERVATION_CONFLICT", $"Cannot consume reservation in state '{rec.Status}'.");

            var now = clock.UtcNow;
            var updatedBudget = budget! with
            {
                ReservedBudgetAmount = Math.Max(0m, budget.ReservedBudgetAmount - rec.ReservedAmount),
                ConsumedBudgetAmount = budget.ConsumedBudgetAmount + rec.ReservedAmount,
                ReservedRedemptions = Math.Max(0, budget.ReservedRedemptions - rec.ReservedQty),
                ConsumedRedemptions = budget.ConsumedRedemptions + rec.ReservedQty,
                UpdatedAtUtc = now
            };
            var updatedRes = rec with { Status = "Consumed", UpdatedAtUtc = now };
            await repo.SaveBudgetAsync(updatedBudget, ct);
            await repo.SaveUsageReservationAsync(updatedRes, ct);
            return Result<PromotionUsageReservationRecord>.Success(updatedRes);
        }
        finally { gate.Release(); }
    }

    public async Task<Result<PromotionUsageReservationRecord>> ReleaseUsageAsync(Guid tenantId, Guid reservationId, CancellationToken ct = default)
    {
        var rec = await repo.GetUsageReservationByIdAsync(tenantId, reservationId, ct);
        if (rec is null) return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Usage reservation not found.");
        var budget = await repo.GetBudgetByIdAsync(tenantId, rec.BudgetId, ct);
        if (budget is null) return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Promotion budget not found.");

        var gate = GetBudgetLock(tenantId, budget.PromotionId);
        await gate.WaitAsync(ct);
        try
        {
            rec = await repo.GetUsageReservationByIdAsync(tenantId, reservationId, ct);
            budget = await repo.GetBudgetByIdAsync(tenantId, rec!.BudgetId, ct);
            if (rec.Status == "Released") return Result<PromotionUsageReservationRecord>.Success(rec);
            if (rec.Status != "Reserved") return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_USAGE_RESERVATION_CONFLICT", $"Cannot release reservation in state '{rec.Status}'.");

            var now = clock.UtcNow;
            var updatedBudget = budget! with
            {
                ReservedBudgetAmount = Math.Max(0m, budget.ReservedBudgetAmount - rec.ReservedAmount),
                ReservedRedemptions = Math.Max(0, budget.ReservedRedemptions - rec.ReservedQty),
                UpdatedAtUtc = now
            };
            var updatedRes = rec with { Status = "Released", UpdatedAtUtc = now };
            await repo.SaveBudgetAsync(updatedBudget, ct);
            await repo.SaveUsageReservationAsync(updatedRes, ct);
            return Result<PromotionUsageReservationRecord>.Success(updatedRes);
        }
        finally { gate.Release(); }
    }

    public async Task<Result<PromotionUsageReservationRecord>> ReverseUsageAsync(Guid tenantId, Guid reservationId, decimal? reverseAmount = null, CancellationToken ct = default)
    {
        var rec = await repo.GetUsageReservationByIdAsync(tenantId, reservationId, ct);
        if (rec is null) return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Usage reservation not found.");
        var budget = await repo.GetBudgetByIdAsync(tenantId, rec.BudgetId, ct);
        if (budget is null) return Result<PromotionUsageReservationRecord>.Failure("NOT_FOUND", "Promotion budget not found.");

        var gate = GetBudgetLock(tenantId, budget.PromotionId);
        await gate.WaitAsync(ct);
        try
        {
            rec = await repo.GetUsageReservationByIdAsync(tenantId, reservationId, ct);
            budget = await repo.GetBudgetByIdAsync(tenantId, rec!.BudgetId, ct);
            if (rec.Status == "Reversed") return Result<PromotionUsageReservationRecord>.Success(rec);
            if (rec.Status != "Consumed") return Result<PromotionUsageReservationRecord>.Failure("PROMOTION_USAGE_RESERVATION_CONFLICT", $"Cannot reverse reservation in state '{rec.Status}'.");

            var amountToReverse = Math.Clamp(reverseAmount ?? rec.ReservedAmount, 0m, rec.ReservedAmount);
            var now = clock.UtcNow;
            var updatedBudget = budget! with
            {
                ConsumedBudgetAmount = Math.Max(0m, budget.ConsumedBudgetAmount - amountToReverse),
                ConsumedRedemptions = Math.Max(0, budget.ConsumedRedemptions - rec.ReservedQty),
                UpdatedAtUtc = now
            };
            var updatedRes = rec with { Status = "Reversed", UpdatedAtUtc = now };
            await repo.SaveBudgetAsync(updatedBudget, ct);
            await repo.SaveUsageReservationAsync(updatedRes, ct);
            return Result<PromotionUsageReservationRecord>.Success(updatedRes);
        }
        finally { gate.Release(); }
    }

    public async Task<Result<PromoAllocationSnapshotResultDto>> CreateAllocationSnapshotAsync(
        Guid tenantId, string documentType, Guid documentId, PromotionEvaluateCartRequest req, string actor, string? correlationId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(documentType) || documentId == Guid.Empty)
            return Result<PromoAllocationSnapshotResultDto>.Failure("PROMOTION_CONTEXT_INVALID", "DocumentType and DocumentId are required.");

        var eval = await EvaluateCartAsync(tenantId, req, actor, correlationId, persistAudit: true, ct);
        if (!eval.IsSuccess)
            return Result<PromoAllocationSnapshotResultDto>.Failure(eval.Error!.Code, eval.Error.Message);

        var res = eval.Value!;
        var appliedVersionId = res.Trace.FirstOrDefault(t => t.Decision == "APPLIED")?.VersionId ?? Guid.Empty;
        var normDocType = documentType.Trim().ToUpperInvariant();
        var saved = new List<PromotionAllocationRecord>(res.LineAllocations.Count);

        foreach (var line in res.LineAllocations)
        {
            var bonus = res.BonusInstructions.FirstOrDefault(b => b.SourceLineNo == line.LineNo);
            var traceRaw = $"{tenantId}|{normDocType}|{documentId}|{res.EvaluationId}|{line.LineNo}|{line.ProductId}|{line.AllocatedDiscount.ToString(CultureInfo.InvariantCulture)}|{bonus?.BonusQty.ToString(CultureInfo.InvariantCulture) ?? "0"}";
            var traceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(traceRaw))).ToLowerInvariant();
            var allocRec = new PromotionAllocationRecord(
                Guid.NewGuid(), tenantId, res.EvaluationId, normDocType, documentId, line.LineNo, line.ProductId,
                appliedVersionId, line.AllocatedDiscount, bonus?.BonusQty ?? 0m, bonus?.RewardProductId, traceHash);
            await repo.SaveAllocationAsync(allocRec, ct);
            saved.Add(allocRec);
        }

        return Result<PromoAllocationSnapshotResultDto>.Success(new PromoAllocationSnapshotResultDto(res.EvaluationId, normDocType, documentId, res.TotalDiscount, saved));
    }

    public Task<IReadOnlyList<PromotionAllocationRecord>> ListDocumentAllocationsAsync(Guid tenantId, Guid documentId, CancellationToken ct = default)
        => repo.ListAllocationsByDocumentAsync(tenantId, documentId, ct);

    public Task<PromotionBudgetRecord?> GetBudgetByPromotionIdAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default)
        => repo.GetBudgetByPromotionIdAsync(tenantId, promotionId, ct);

    // =========================================================================
    // Wave DPE-7: HMAC-SHA256 Signed SFA Offline Promotion Packages & Revalidation
    // =========================================================================
    public async Task<Result<PromotionRuleCompatibilityRecord>> UpsertRuleCompatibilityAsync(
        Guid tenantId, string ruleType, string ruleVersion, bool offlineSupported, string? limitationCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ruleType))
            return Result<PromotionRuleCompatibilityRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "RuleType is required.");

        var normType = ruleType.Trim().ToUpperInvariant();
        var normVer = string.IsNullOrWhiteSpace(ruleVersion) ? "1.0" : ruleVersion.Trim();
        var existing = (await repo.ListRuleCompatibilitiesAsync(tenantId, ct))
            .FirstOrDefault(r => r.RuleType.Equals(normType, StringComparison.OrdinalIgnoreCase) && r.RuleVersion.Equals(normVer, StringComparison.OrdinalIgnoreCase));

        var rec = existing is not null
            ? existing with { OfflineSupported = offlineSupported, LimitationCode = limitationCode }
            : new PromotionRuleCompatibilityRecord(Guid.NewGuid(), tenantId, normType, normVer, offlineSupported, limitationCode);
        await repo.SaveRuleCompatibilityAsync(rec, ct);
        return Result<PromotionRuleCompatibilityRecord>.Success(rec);
    }

    public async Task<Result<PromotionOfflinePackageRecord>> BuildSignedOfflinePackageAsync(
        Guid tenantId, PromoOfflinePackageBuildRequest req, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Version))
            return Result<PromotionOfflinePackageRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "Package version is required.");
        if (req.ValidToUtc <= req.ValidFromUtc)
            return Result<PromotionOfflinePackageRecord>.Failure("PROMOTION_CONFIGURATION_INVALID", "ValidToUtc must be strictly > ValidFromUtc.");

        var compats = await repo.ListRuleCompatibilitiesAsync(tenantId, ct);
        if (req.IncludedRuleTypes is { Count: > 0 })
        {
            foreach (var rt in req.IncludedRuleTypes)
            {
                var norm = rt.Trim().ToUpperInvariant();
                var incompat = compats.FirstOrDefault(c => c.RuleType.Equals(norm, StringComparison.OrdinalIgnoreCase) && !c.OfflineSupported);
                if (incompat is not null)
                    return Result<PromotionOfflinePackageRecord>.Failure("PROMOTION_RULE_UNSUPPORTED", $"Rule type '{norm}' is ONLINE_ONLY ({incompat.LimitationCode ?? "ONLINE_ONLY"}) and cannot be compiled into an offline SFA promotion package.");
            }
        }

        var publishedPromos = (await repo.ListPromotionsAsync(tenantId, null, ct))
            .Where(p => p.Status.Equals("Published", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var entries = new List<object>();
        foreach (var pr in publishedPromos)
        {
            var pubVer = (await repo.ListVersionsAsync(tenantId, pr.Id, ct)).FirstOrDefault(v => v.Status.Equals("Published", StringComparison.OrdinalIgnoreCase));
            if (pubVer is null) continue;
            var targets = await repo.ListTargetsAsync(tenantId, pubVer.Id, ct);
            var benefits = await repo.ListBenefitsAsync(tenantId, pubVer.Id, ct);
            entries.Add(new { promotionId = pr.Id, pr.Code, pr.Priority, pr.ExclusivityGroup, pr.IsStackable, versionNo = pubVer.VersionNo, targets, benefits });
        }

        // Zero secrets or PII in offline payloadJson
        var payloadJson = JsonSerializer.Serialize(new
        {
            schemaVersion = "3.0",
            packageVersion = req.Version.Trim(),
            validFromUtc = req.ValidFromUtc,
            validToUtc = req.ValidToUtc,
            promotions = entries
        });

        var contentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson))).ToLowerInvariant();
        var sigRef = $"hmac-sha256:{ComputePromoHmacHex($"{tenantId}|{req.Version.Trim()}|{req.ValidFromUtc:O}|{req.ValidToUtc:O}|{contentHash}")}";

        var pkg = new PromotionOfflinePackageRecord(
            Guid.NewGuid(), tenantId, req.Version.Trim(), "3.0",
            req.ValidFromUtc, req.ValidToUtc, contentHash, sigRef, payloadJson, clock.UtcNow, actor);
        await repo.SaveOfflinePackageAsync(pkg, ct);
        return Result<PromotionOfflinePackageRecord>.Success(pkg);
    }

    public Task<PromotionOfflinePackageRecord?> GetOfflinePackageAsync(Guid tenantId, Guid packageId, CancellationToken ct = default)
        => repo.GetOfflinePackageByIdAsync(tenantId, packageId, ct);

    public async Task<Result<PromotionOfflineAssignmentRecord>> AssignOfflinePackageAsync(
        Guid tenantId, Guid packageId, string scopeType, Guid scopeId, string actor, CancellationToken ct = default)
    {
        if (await repo.GetOfflinePackageByIdAsync(tenantId, packageId, ct) is null)
            return Result<PromotionOfflineAssignmentRecord>.Failure("NOT_FOUND", "Offline promotion package not found.");
        if (string.IsNullOrWhiteSpace(scopeType) || scopeId == Guid.Empty)
            return Result<PromotionOfflineAssignmentRecord>.Failure("PROMOTION_CONTEXT_INVALID", "ScopeType and ScopeId are required.");

        var rec = new PromotionOfflineAssignmentRecord(Guid.NewGuid(), tenantId, packageId, scopeType.Trim().ToUpperInvariant(), scopeId, clock.UtcNow, actor);
        await repo.SaveOfflineAssignmentAsync(rec, ct);
        return Result<PromotionOfflineAssignmentRecord>.Success(rec);
    }

    public async Task<Result<PromoOfflineRevalidationResultDto>> RevalidateOfflineCartAsync(
        Guid tenantId, PromoOfflineRevalidationRequest req, string actor, string? correlationId, CancellationToken ct = default)
    {
        var pkg = await repo.GetOfflinePackageByIdAsync(tenantId, req.PackageId, ct);
        if (pkg is null)
            return Result<PromoOfflineRevalidationResultDto>.Failure("NOT_FOUND", "Offline promotion package not found.");

        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pkg.PayloadJson))).ToLowerInvariant();
        var expectedSig = $"hmac-sha256:{ComputePromoHmacHex($"{pkg.TenantId}|{pkg.Version}|{pkg.ValidFromUtc:O}|{pkg.ValidToUtc:O}|{expectedHash}")}";
        if (!string.Equals(pkg.ContentHash, expectedHash, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(pkg.SignatureRef, expectedSig, StringComparison.OrdinalIgnoreCase))
        {
            return Result<PromoOfflineRevalidationResultDto>.Success(new PromoOfflineRevalidationResultDto(
                "manual-review", "PROMOTION_PACKAGE_SIGNATURE_INVALID", req.OfflineTotalDiscount, null, null, null,
                "Offline promotion package signature verification failed; routed to manual review."));
        }

        // Expired package NEVER uses last-write-wins (DPE-OD-023/024)
        if (req.CapturedAtUtc < pkg.ValidFromUtc || req.CapturedAtUtc >= pkg.ValidToUtc || clock.UtcNow >= pkg.ValidToUtc)
        {
            return Result<PromoOfflineRevalidationResultDto>.Success(new PromoOfflineRevalidationResultDto(
                "requires-approval", "PROMOTION_PACKAGE_EXPIRED", req.OfflineTotalDiscount, null, null, null,
                "Offline promotion package expired; routed to supervisor approval/reconciliation (never last-write-wins)."));
        }

        var serverEval = await EvaluateCartAsync(tenantId, req.Cart, actor, correlationId, persistAudit: true, ct);
        if (!serverEval.IsSuccess)
            return Result<PromoOfflineRevalidationResultDto>.Failure(serverEval.Error!.Code, serverEval.Error.Message);

        var serverDiscount = serverEval.Value!.TotalDiscount;
        var drift = serverDiscount - req.OfflineTotalDiscount;
        if (drift != 0m)
        {
            return Result<PromoOfflineRevalidationResultDto>.Success(new PromoOfflineRevalidationResultDto(
                "manual-review", "PROMOTION_REVALIDATION_REQUIRED", req.OfflineTotalDiscount, serverDiscount, drift, serverEval.Value.EvaluationId,
                $"Offline total discount ({req.OfflineTotalDiscount}) differs from current server evaluation ({serverDiscount}); routed to manual review."));
        }

        return Result<PromoOfflineRevalidationResultDto>.Success(new PromoOfflineRevalidationResultDto(
            "accepted", null, req.OfflineTotalDiscount, serverDiscount, 0m, serverEval.Value.EvaluationId,
            "Offline promotion evaluation matches server evaluation."));
    }

    private static string ComputePromoHmacHex(string data)
    {
        using var hmac = new HMACSHA256(EphemeralPromoHmacKey);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }

    public Task<IReadOnlyList<PromotionCampaignRecord>> ListCampaignsAsync(Guid tenantId, CancellationToken ct = default) => repo.ListCampaignsAsync(tenantId, ct);
    public Task<IReadOnlyList<PromotionHeaderRecord>> ListPromotionsAsync(Guid tenantId, Guid? campaignId = null, CancellationToken ct = default) => repo.ListPromotionsAsync(tenantId, campaignId, ct);

    private static PromoCandidate ComputeCandidateBenefit(
        PromotionHeaderRecord promo, PromotionVersionRecord ver, IReadOnlyList<PromotionBenefitRecord> benefits, List<ResolvedCartLine> eligibleLines, int scale)
    {
        var eligibleGross = eligibleLines.Sum(l => l.GrossAmount);
        var eligibleBaseQty = eligibleLines.Sum(l => l.BaseQty);
        decimal discount = 0m;
        var bonuses = new List<PromotionBonusInstructionDto>();

        // Select best matching tier if multiple QUANTITY_TIER / VALUE_TIER benefits exist
        var qtyTiers = benefits.Where(b => b.BenefitType == "QUANTITY_TIER" && (!b.MinQty.HasValue || eligibleBaseQty >= b.MinQty.Value))
            .OrderByDescending(b => b.MinQty ?? 0m).ToList();
        var valTiers = benefits.Where(b => b.BenefitType == "VALUE_TIER" && (!b.MinAmount.HasValue || eligibleGross >= b.MinAmount.Value))
            .OrderByDescending(b => b.MinAmount ?? 0m).ToList();

        var effectiveBenefits = new List<PromotionBenefitRecord>();
        if (qtyTiers.Count > 0) effectiveBenefits.Add(qtyTiers[0]);
        if (valTiers.Count > 0) effectiveBenefits.Add(valTiers[0]);
        effectiveBenefits.AddRange(benefits.Where(b => b.BenefitType is not ("QUANTITY_TIER" or "VALUE_TIER")));

        foreach (var b in effectiveBenefits)
        {
            if (b.MinQty.HasValue && eligibleBaseQty < b.MinQty.Value) continue;
            if (b.MinAmount.HasValue && eligibleGross < b.MinAmount.Value) continue;

            decimal bDisc = 0m;
            switch (b.BenefitType)
            {
                case "PERCENTAGE":
                case "QUANTITY_TIER":
                case "VALUE_TIER":
                case "CART_THRESHOLD":
                case "MIX_AND_MATCH":
                    if (b.DiscountPercent is > 0m)
                        bDisc = decimal.Round(eligibleGross * (b.DiscountPercent.Value / 100m), scale, MidpointRounding.AwayFromZero);
                    else if (b.DiscountAmount is > 0m)
                        bDisc = decimal.Round(b.DiscountAmount.Value, scale, MidpointRounding.AwayFromZero);
                    break;
                case "FIXED_AMOUNT":
                    bDisc = decimal.Round(b.DiscountAmount ?? 0m, scale, MidpointRounding.AwayFromZero);
                    break;
                case "BUNDLE":
                    if (b.BundlePrice.HasValue && eligibleGross > b.BundlePrice.Value)
                        bDisc = decimal.Round(eligibleGross - b.BundlePrice.Value, scale, MidpointRounding.AwayFromZero);
                    break;
                case "BUY_X_GET_Y":
                    if (b.BuyQty is > 0 && b.FreeQty is > 0)
                    {
                        var multiples = Math.Floor(eligibleBaseQty / b.BuyQty.Value);
                        if (multiples >= 1m)
                        {
                            var qtyAwarded = multiples * b.FreeQty.Value;
                            var firstLine = eligibleLines[0];
                            var rewardProd = b.RewardProductId ?? firstLine.Input.ProductId;
                            var rewardUom = b.RewardUomId ?? firstLine.Input.UomId;
                            bonuses.Add(new PromotionBonusInstructionDto(ver.Id, promo.Code, rewardProd, rewardUom, qtyAwarded, firstLine.Input.LineNo));
                        }
                    }
                    break;
            }

            if (b.MaxDiscountCap.HasValue && bDisc > b.MaxDiscountCap.Value)
                bDisc = decimal.Round(b.MaxDiscountCap.Value, scale, MidpointRounding.AwayFromZero);

            discount += bDisc;
        }

        discount = Math.Clamp(discount, 0m, eligibleGross);
        return new PromoCandidate(promo, ver, eligibleLines, discount, bonuses);
    }

    private static bool ContextMatchesTargets(IReadOnlyList<PromotionTargetRecord> targets, PromotionEvaluateCartRequest req, PromoCustomerContext? cust)
    {
        bool CheckScope(string type, Guid? actualId, string? actualCode = null)
        {
            var scoped = targets.Where(t => t.TargetType.Equals(type, StringComparison.OrdinalIgnoreCase)).ToList();
            if (scoped.Count == 0) return true;
            var exclusions = scoped.Where(t => t.IsExclusion).ToList();
            if (exclusions.Any(t => (t.TargetId.HasValue && actualId.HasValue && t.TargetId == actualId)
                                    || (!string.IsNullOrWhiteSpace(t.TargetCode) && !string.IsNullOrWhiteSpace(actualCode) && t.TargetCode.Equals(actualCode, StringComparison.OrdinalIgnoreCase))))
                return false;
            var inclusions = scoped.Where(t => !t.IsExclusion).ToList();
            if (inclusions.Count == 0) return true;
            return inclusions.Any(t => (t.TargetId.HasValue && actualId.HasValue && t.TargetId == actualId)
                                       || (!string.IsNullOrWhiteSpace(t.TargetCode) && !string.IsNullOrWhiteSpace(actualCode) && t.TargetCode.Equals(actualCode, StringComparison.OrdinalIgnoreCase)));
        }

        return CheckScope("BRANCH", req.BranchId)
               && CheckScope("CUSTOMER", req.CustomerId)
               && CheckScope("CUSTOMER_GROUP", cust?.CustomerGroupId)
               && CheckScope("CUSTOMER_TYPE", cust?.CustomerTypeId)
               && CheckScope("CHANNEL", cust?.CustomerChannelId)
               && CheckScope("SALES_CHANNEL", null, req.SalesChannel);
    }

    private static bool LineMatchesTargets(IReadOnlyList<PromotionTargetRecord> targets, ResolvedCartLine line)
    {
        bool CheckLineScope(string type, Guid? actualId)
        {
            var scoped = targets.Where(t => t.TargetType.Equals(type, StringComparison.OrdinalIgnoreCase)).ToList();
            if (scoped.Count == 0) return true;
            if (scoped.Any(t => t.IsExclusion && t.TargetId.HasValue && actualId.HasValue && t.TargetId == actualId))
                return false;
            var inclusions = scoped.Where(t => !t.IsExclusion).ToList();
            if (inclusions.Count == 0) return true;
            return inclusions.Any(t => t.TargetId.HasValue && actualId.HasValue && t.TargetId == actualId);
        }

        return CheckLineScope("PRODUCT", line.Input.ProductId)
               && CheckLineScope("CATEGORY", line.Product?.CategoryId)
               && CheckLineScope("BRAND", line.Product?.BrandId);
    }

    private static bool IsEffective(DateTimeOffset at, DateTimeOffset from, DateTimeOffset? to)
        => at >= from && (!to.HasValue || at < to.Value);

    private static string ComputeContextHash(Guid tenantId, PromotionEvaluateCartRequest req)
    {
        var linesPart = string.Join(";", req.Lines.OrderBy(l => l.LineNo).Select(l => $"{l.LineNo}:{l.ProductId}:{l.UomId}:{l.Quantity.ToString(CultureInfo.InvariantCulture)}:{l.UnitPrice.ToString(CultureInfo.InvariantCulture)}"));
        var raw = $"{tenantId}|{req.LegalEntityId}|{req.BranchId}|{req.CustomerId}|{req.SalesChannel}|{req.CurrencyCode}|{req.TransactionAt:O}|{linesPart}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    private sealed record ResolvedCartLine(PromotionCartLineInput Input, PromoProductContext? Product, decimal BaseQty, decimal GrossAmount);
    private sealed record PromoCandidate(PromotionHeaderRecord Promo, PromotionVersionRecord Version, List<ResolvedCartLine> EligibleLines, decimal TotalDiscount, List<PromotionBonusInstructionDto> Bonuses)
    {
        public decimal TotalBonusQty => Bonuses.Sum(b => b.BonusQty);
    }
}
