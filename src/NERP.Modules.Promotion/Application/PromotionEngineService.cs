using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.Promotion.Domain;

namespace NERP.Modules.Promotion.Application;

public sealed class PromotionEngineService(
    IPromotionRepository repo,
    IPromotionMasterDataPort masterData,
    IClock clock)
{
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
