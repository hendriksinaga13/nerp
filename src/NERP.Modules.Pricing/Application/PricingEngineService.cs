using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Pricing.Domain;

namespace NERP.Modules.Pricing.Application;

public sealed class PricingEngineService(
    IPricingRepository repo,
    IPricingMasterDataPort masterData,
    IClock clock,
    IPricingPromoTaxPort? promoTaxPort = null)
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PriceOverrideRequestRecord> _overrides = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), PricingSnapshotRecord> _snapshots = new();
    private static readonly byte[] EphemeralHmacKey = ResolveSigningKey();

    private static byte[] ResolveSigningKey()
    {
        var configured = Environment.GetEnvironmentVariable("NERP_PRICING_HMAC_KEY");
        return !string.IsNullOrWhiteSpace(configured)
            ? SHA256.HashData(Encoding.UTF8.GetBytes(configured))
            : RandomNumberGenerator.GetBytes(32);
    }

    // =========================================================================
    // Wave PE-2 & PE-3: Price List Management, Immutable Versions & Publishing
    // =========================================================================
    public async Task<Result<(PricingPriceListRecord PriceList, PricingPriceListVersionRecord InitialVersion)>> CreatePriceListDraftAsync(
        Guid tenantId, Guid legalEntityId, string code, string name, string currencyCode, bool isTaxInclusive,
        DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<(PricingPriceListRecord, PricingPriceListVersionRecord)>.Failure("INVALID_PRICING_CONTEXT", "Code and Name are required.");
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            return Result<(PricingPriceListRecord, PricingPriceListVersionRecord)>.Failure("INVALID_PRICING_CONTEXT", "EffectiveTo must be strictly > EffectiveFrom (semi-open [from, to)).");

        var existing = await repo.ListPriceListsAsync(tenantId, ct);
        var normCode = code.Trim().ToUpperInvariant();
        if (existing.Any(x => x.Code.Equals(normCode, StringComparison.OrdinalIgnoreCase)))
            return Result<(PricingPriceListRecord, PricingPriceListVersionRecord)>.Failure("CONFLICT", $"Price list code '{normCode}' already exists.");

        var now = clock.UtcNow;
        var pl = new PricingPriceListRecord(
            Guid.NewGuid(), tenantId, legalEntityId, normCode, name.Trim(),
            string.IsNullOrWhiteSpace(currencyCode) ? "IDR" : currencyCode.Trim().ToUpperInvariant(),
            isTaxInclusive, "Draft", effectiveFrom, effectiveTo, 0, now, actor, now, actor);
        var v1 = new PricingPriceListVersionRecord(Guid.NewGuid(), tenantId, pl.Id, 1, "Draft", null, null, null, now, actor);

        await repo.SavePriceListAsync(pl, ct);
        await repo.SavePriceListVersionAsync(v1, ct);
        return Result<(PricingPriceListRecord, PricingPriceListVersionRecord)>.Success((pl, v1));
    }

    public async Task<Result<PricingPriceListLineRecord>> AddLineToDraftVersionAsync(
        Guid tenantId, Guid versionId, Guid productId, Guid uomId, decimal unitPrice, decimal minQty = 1m, decimal? maxQty = null, CancellationToken ct = default)
    {
        var ver = await repo.GetPriceListVersionByIdAsync(tenantId, versionId, ct);
        if (ver is null) return Result<PricingPriceListLineRecord>.Failure("NOT_FOUND", "Price list version not found.");
        if (!ver.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<PricingPriceListLineRecord>.Failure("PRICE_LIST_IMMUTABLE", $"Published/Retired version {ver.VersionNo} is immutable; create a new draft version.");
        if (unitPrice <= 0m) return Result<PricingPriceListLineRecord>.Failure("INVALID_PRICING_CONTEXT", "UnitPrice must be > 0 (PE-018).");
        if (minQty < 0m || (maxQty.HasValue && maxQty.Value < minQty))
            return Result<PricingPriceListLineRecord>.Failure("INVALID_PRICING_CONTEXT", "Invalid MinQty / MaxQty range.");

        var line = new PricingPriceListLineRecord(
            Guid.NewGuid(), tenantId, versionId, productId, uomId,
            decimal.Round(unitPrice, 4, MidpointRounding.AwayFromZero),
            decimal.Round(minQty, 6, MidpointRounding.AwayFromZero),
            maxQty.HasValue ? decimal.Round(maxQty.Value, 6, MidpointRounding.AwayFromZero) : null,
            "Active");
        await repo.SavePriceListLineAsync(line, ct);
        return Result<PricingPriceListLineRecord>.Success(line);
    }

    public async Task<Result<PricingPriceListVersionRecord>> CreateNewDraftVersionAsync(Guid tenantId, Guid priceListId, string actor, CancellationToken ct = default)
    {
        var pl = await repo.GetPriceListByIdAsync(tenantId, priceListId, ct);
        if (pl is null) return Result<PricingPriceListVersionRecord>.Failure("NOT_FOUND", "Price list not found.");
        var versions = await repo.ListPriceListVersionsAsync(tenantId, priceListId, ct);
        var nextNo = versions.Count == 0 ? 1 : versions.Max(v => v.VersionNo) + 1;
        var draft = new PricingPriceListVersionRecord(Guid.NewGuid(), tenantId, priceListId, nextNo, "Draft", null, null, null, clock.UtcNow, actor);
        await repo.SavePriceListVersionAsync(draft, ct);
        return Result<PricingPriceListVersionRecord>.Success(draft);
    }

    public async Task<Result<PricingPriceListVersionRecord>> PublishPriceListAsync(Guid tenantId, Guid priceListId, Guid? versionId, string actor, CancellationToken ct = default)
    {
        var pl = await repo.GetPriceListByIdAsync(tenantId, priceListId, ct);
        if (pl is null) return Result<PricingPriceListVersionRecord>.Failure("NOT_FOUND", "Price list not found.");
        var versions = await repo.ListPriceListVersionsAsync(tenantId, priceListId, ct);
        var target = versionId.HasValue
            ? versions.FirstOrDefault(v => v.Id == versionId.Value)
            : versions.FirstOrDefault(v => v.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase));
        if (target is null) return Result<PricingPriceListVersionRecord>.Failure("NOT_FOUND", "Draft version not found.");
        if (!target.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<PricingPriceListVersionRecord>.Failure("CONFLICT", $"Version {target.VersionNo} is already '{target.Status}'.");

        var lines = await repo.ListPriceListLinesAsync(tenantId, target.Id, ct);
        if (lines.Count == 0)
            return Result<PricingPriceListVersionRecord>.Failure("INVALID_PRICING_CONTEXT", "Cannot publish an empty price list version.");

        var canonical = string.Join("|", lines.OrderBy(l => l.ProductId).ThenBy(l => l.UomId).ThenBy(l => l.MinQty)
            .Select(l => $"{l.ProductId}:{l.UomId}:{l.MinQty.ToString(CultureInfo.InvariantCulture)}:{l.UnitPrice.ToString(CultureInfo.InvariantCulture)}"));
        var contentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}|{priceListId}|v{target.VersionNo}|{canonical}"))).ToLowerInvariant();
        var now = clock.UtcNow;

        // Supersede any previously published version
        foreach (var prev in versions.Where(v => v.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)))
            await repo.SavePriceListVersionAsync(prev with { Status = "Superseded" }, ct);

        var published = target with { Status = "Published", PublishedAtUtc = now, PublishedBy = actor, ContentHash = contentHash };
        await repo.SavePriceListVersionAsync(published, ct);
        await repo.SavePriceListAsync(pl with { Status = "Published", Version = pl.Version + 1, UpdatedAtUtc = now, UpdatedBy = actor }, ct);
        await repo.SavePublicationAsync(new PricingPublicationRecord(Guid.NewGuid(), tenantId, "PriceList", priceListId, published.Id, contentHash, now, actor), ct);
        return Result<PricingPriceListVersionRecord>.Success(published);
    }

    public async Task<Result<PricingPriceListRecord>> RetirePriceListAsync(Guid tenantId, Guid priceListId, string actor, CancellationToken ct = default)
    {
        var pl = await repo.GetPriceListByIdAsync(tenantId, priceListId, ct);
        if (pl is null) return Result<PricingPriceListRecord>.Failure("NOT_FOUND", "Price list not found.");
        var now = clock.UtcNow;
        var retired = pl with { Status = "Retired", Version = pl.Version + 1, UpdatedAtUtc = now, UpdatedBy = actor };
        await repo.SavePriceListAsync(retired, ct);
        return Result<PricingPriceListRecord>.Success(retired);
    }

    public async Task<Result<PricingAssignmentRecord>> AssignPriceListAsync(
        Guid tenantId, Guid priceListId, string scopeType, Guid? scopeId, int? priority, DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo, CancellationToken ct = default)
    {
        if (await repo.GetPriceListByIdAsync(tenantId, priceListId, ct) is null)
            return Result<PricingAssignmentRecord>.Failure("NOT_FOUND", "Price list not found.");
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            return Result<PricingAssignmentRecord>.Failure("INVALID_PRICING_CONTEXT", "EffectiveTo must be strictly > EffectiveFrom.");

        var normScope = scopeType.Trim().ToUpperInvariant();
        var resolvedPriority = priority ?? DefaultScopePriority(normScope);
        var rec = new PricingAssignmentRecord(Guid.NewGuid(), tenantId, priceListId, normScope, scopeId, resolvedPriority, effectiveFrom, effectiveTo, "Active");
        await repo.SaveAssignmentAsync(rec, ct);
        return Result<PricingAssignmentRecord>.Success(rec);
    }

    public async Task<Result<CustomerContractPriceRecord>> CreateContractPriceAsync(
        Guid tenantId, Guid contractId, Guid customerId, Guid productId, Guid uomId, string currencyCode,
        decimal unitPrice, DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo, string actor, CancellationToken ct = default)
    {
        if (unitPrice <= 0m) return Result<CustomerContractPriceRecord>.Failure("INVALID_PRICING_CONTEXT", "Contract UnitPrice must be > 0.");
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            return Result<CustomerContractPriceRecord>.Failure("INVALID_PRICING_CONTEXT", "EffectiveTo must be strictly > EffectiveFrom.");
        var rec = new CustomerContractPriceRecord(
            Guid.NewGuid(), tenantId, contractId, customerId, productId, uomId,
            currencyCode.Trim().ToUpperInvariant(), decimal.Round(unitPrice, 4, MidpointRounding.AwayFromZero),
            effectiveFrom, effectiveTo, "Active", clock.UtcNow, actor);
        await repo.SaveContractPriceAsync(rec, ct);
        return Result<CustomerContractPriceRecord>.Success(rec);
    }

    public async Task<Result<RoundingPolicyRecord>> UpsertRoundingPolicyAsync(
        Guid tenantId, string currencyCode, int scale, string roundingMode = "AwayFromZero", string scope = "LINE", CancellationToken ct = default)
    {
        if (scale is < 0 or > 6) return Result<RoundingPolicyRecord>.Failure("INVALID_PRICING_CONTEXT", "Rounding scale must be 0..6.");
        var normCurr = currencyCode.Trim().ToUpperInvariant();
        var normScope = scope.Trim().ToUpperInvariant();
        var existing = (await repo.ListRoundingPoliciesAsync(tenantId, ct))
            .FirstOrDefault(r => r.CurrencyCode.Equals(normCurr, StringComparison.OrdinalIgnoreCase) && r.Scope.Equals(normScope, StringComparison.OrdinalIgnoreCase));
        var rec = existing is not null
            ? existing with { Scale = scale, RoundingMode = roundingMode, IsActive = true }
            : new RoundingPolicyRecord(Guid.NewGuid(), tenantId, normCurr, scale, roundingMode, normScope, true);
        await repo.SaveRoundingPolicyAsync(rec, ct);
        return Result<RoundingPolicyRecord>.Success(rec);
    }

    public async Task<Result<PricingPolicyRecord>> CreateAndPublishPolicyAsync(
        Guid tenantId, string code, string name, DateTimeOffset effectiveFrom, DateTimeOffset? effectiveTo, string actor, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var existing = await repo.ListPoliciesAsync(tenantId, ct);
        var verNo = existing.Where(p => p.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase)).Select(p => p.VersionNo).DefaultIfEmpty(0).Max() + 1;
        var pol = new PricingPolicyRecord(Guid.NewGuid(), tenantId, code.Trim().ToUpperInvariant(), name.Trim(), verNo, "Published", effectiveFrom, effectiveTo, now, actor);
        await repo.SavePolicyAsync(pol, ct);
        return Result<PricingPolicyRecord>.Success(pol);
    }

    // =========================================================================
    // Wave PE-4 & PE-5: 10-Stage Deterministic Pricing Evaluator
    // =========================================================================
    public async Task<Result<PricingEvaluationResultDto>> EvaluateAsync(
        Guid tenantId, PricingEvaluateRequest req, string actor, string? correlationId, bool persistAudit = true, CancellationToken ct = default)
    {
        if (req.Quantity <= 0m)
            return Result<PricingEvaluationResultDto>.Failure("INVALID_PRICING_CONTEXT", "Quantity must be strictly > 0.");
        if (string.IsNullOrWhiteSpace(req.CurrencyCode) || req.CurrencyCode.Trim().Length != 3)
            return Result<PricingEvaluationResultDto>.Failure("INVALID_PRICING_CONTEXT", "Valid 3-letter ISO currencyCode is required.");

        // Stage 1: Validate Product & UOM via MasterData read-only port
        var prodSnap = await masterData.ResolveProductAndUomAsync(tenantId, req.ProductId, req.UomId, ct);
        if (prodSnap is null)
            return Result<PricingEvaluationResultDto>.Failure("UOM_NOT_ALLOWED", "Product not found or requested UOM is not permitted for this product.");
        if (!prodSnap.IsSellable)
            return Result<PricingEvaluationResultDto>.Failure("PRODUCT_NOT_SELLABLE", "Product is not active/sellable.");

        PricingCustomerSnapshot? custSnap = null;
        if (req.CustomerId.HasValue)
            custSnap = await masterData.ResolveCustomerContextAsync(tenantId, req.CustomerId.Value, ct);

        var normCurrency = req.CurrencyCode.Trim().ToUpperInvariant();
        var baseQty = decimal.Round(req.Quantity * prodSnap.RequestedToBaseFactor, 6, MidpointRounding.AwayFromZero);

        // Resolve active published policy (if any)
        var activePolicy = (await repo.ListPoliciesAsync(tenantId, ct))
            .Where(p => p.Status.Equals("Published", StringComparison.OrdinalIgnoreCase) && IsEffective(req.TransactionAt, p.EffectiveFrom, p.EffectiveTo))
            .OrderByDescending(p => p.VersionNo)
            .FirstOrDefault();

        var candidates = new List<CandidateInternal>();

        // Stage 2 & 3A: Active Customer Contract Prices (Priority 100 per PE-002 / PE-004)
        if (req.CustomerId.HasValue)
        {
            var contracts = (await repo.ListContractPricesAsync(tenantId, req.CustomerId.Value, ct))
                .Where(c => c.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                            && c.ProductId == req.ProductId
                            && c.CurrencyCode.Equals(normCurrency, StringComparison.OrdinalIgnoreCase)
                            && IsEffective(req.TransactionAt, c.EffectiveFrom, c.EffectiveTo)
                            && (!req.ContractId.HasValue || c.ContractId == req.ContractId.Value))
                .ToList();

            foreach (var c in contracts)
            {
                var lineUnitInReqUom = await NormalizePriceToRequestedUomAsync(tenantId, req.ProductId, c.UomId, c.UnitPrice, prodSnap.RequestedToBaseFactor, ct);
                if (lineUnitInReqUom.HasValue)
                    candidates.Add(new CandidateInternal("CONTRACT", c.Id, null, null, lineUnitInReqUom.Value, 100, false));
            }
        }

        // Stage 2 & 3B: Eligible Published Price Lists + Scope Assignments + Base-UOM Quantity Breaks
        var allLists = (await repo.ListPriceListsAsync(tenantId, ct))
            .Where(pl => pl.Status.Equals("Published", StringComparison.OrdinalIgnoreCase)
                         && pl.LegalEntityId == req.LegalEntityId
                         && pl.CurrencyCode.Equals(normCurrency, StringComparison.OrdinalIgnoreCase)
                         && IsEffective(req.TransactionAt, pl.EffectiveFrom, pl.EffectiveTo))
            .ToDictionary(pl => pl.Id);

        var allAssignments = (await repo.ListAssignmentsAsync(tenantId, null, ct))
            .Where(a => a.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                        && allLists.ContainsKey(a.PriceListId)
                        && IsEffective(req.TransactionAt, a.EffectiveFrom, a.EffectiveTo)
                        && ScopeMatches(a, req, custSnap))
            .ToList();

        foreach (var assign in allAssignments)
        {
            var pl = allLists[assign.PriceListId];
            var pubVer = (await repo.ListPriceListVersionsAsync(tenantId, pl.Id, ct))
                .FirstOrDefault(v => v.Status.Equals("Published", StringComparison.OrdinalIgnoreCase));
            if (pubVer is null) continue;

            var matchingLines = (await repo.ListPriceListLinesAsync(tenantId, pubVer.Id, ct))
                .Where(l => l.LineStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)
                            && l.ProductId == req.ProductId
                            && baseQty >= l.MinQty
                            && (!l.MaxQty.HasValue || baseQty <= l.MaxQty.Value))
                .OrderByDescending(l => l.MinQty) // Most specific quantity tier break wins deterministically (PE-006)
                .ToList();

            if (matchingLines.Count == 0) continue;
            var bestTierLine = matchingLines[0];
            var normalizedUnitPrice = await NormalizePriceToRequestedUomAsync(tenantId, req.ProductId, bestTierLine.UomId, bestTierLine.UnitPrice, prodSnap.RequestedToBaseFactor, ct);
            if (normalizedUnitPrice.HasValue)
                candidates.Add(new CandidateInternal(assign.ScopeType, bestTierLine.Id, pl.Id, pubVer.VersionNo, normalizedUnitPrice.Value, assign.Priority, pl.IsTaxInclusive));
        }

        var evalId = Guid.NewGuid();
        var ctxHash = ComputeContextHash(tenantId, req);

        // Stage 4: Zero Silent Fallback -> 404 NO_ELIGIBLE_PRICE
        if (candidates.Count == 0)
        {
            if (persistAudit)
                await repo.SaveEvaluationAsync(new PricingEvaluationRecord(evalId, tenantId, ctxHash, activePolicy?.Id, "Failed", "NO_ELIGIBLE_PRICE", normCurrency, null, null, correlationId, clock.UtcNow, actor), ct);
            return Result<PricingEvaluationResultDto>.Failure("NO_ELIGIBLE_PRICE", "No published price list or active contract covers this product/context.");
        }

        // Strict Precedence Policy & Tie Ambiguity Guard (PE-002 / PE-003)
        var maxPriority = candidates.Max(c => c.Priority);
        var topCandidates = candidates.Where(c => c.Priority == maxPriority).ToList();
        if (topCandidates.Count > 1 && topCandidates.Select(c => c.NormalizedUnitPrice).Distinct().Count() > 1)
        {
            if (persistAudit)
            {
                await repo.SaveEvaluationAsync(new PricingEvaluationRecord(evalId, tenantId, ctxHash, activePolicy?.Id, "Ambiguous", "AMBIGUOUS_PRICE_CONFIGURATION", normCurrency, null, null, correlationId, clock.UtcNow, actor), ct);
                foreach (var c in candidates)
                    await repo.SaveEvaluationCandidateAsync(new PricingEvaluationCandidateRecord(Guid.NewGuid(), tenantId, evalId, c.SourceType, c.SourceId, c.NormalizedUnitPrice, c.Priority, "AMBIGUOUS", "EQUAL_PRIORITY_TIE"), ct);
            }
            return Result<PricingEvaluationResultDto>.Failure("AMBIGUOUS_PRICE_CONFIGURATION", $"Found {topCandidates.Count} equal-priority ({maxPriority}) candidates with conflicting prices.");
        }

        var winner = topCandidates.OrderBy(c => c.SourceId).First();

        // Stage 7: Rounding Policy (PE-016)
        var rounding = (await repo.ListRoundingPoliciesAsync(tenantId, ct))
            .FirstOrDefault(r => r.IsActive && r.CurrencyCode.Equals(normCurrency, StringComparison.OrdinalIgnoreCase) && r.Scope == "LINE");
        var scale = rounding?.Scale ?? (normCurrency == "IDR" ? 0 : 2);
        var mode = rounding?.RoundingMode.Equals("ToEven", StringComparison.OrdinalIgnoreCase) == true
            ? MidpointRounding.ToEven : MidpointRounding.AwayFromZero;

        var finalUnitPrice = decimal.Round(winner.NormalizedUnitPrice, scale, mode);
        var grossAmount = decimal.Round(finalUnitPrice * req.Quantity, scale, mode);
        var discountAmount = 0m;
        var taxAmount = 0m;
        var bonusQty = 0m;
        string? appliedPromoCode = null;
        var warnings = new List<string>();

        // Stage 5 & 6: Commercial Promo Discount BEFORE Tax (PE-017) & Separate Zero-Priced Bonus Line (PE-010)
        if (promoTaxPort is not null)
        {
            var pt = await promoTaxPort.EvaluatePromoAndTaxAsync(tenantId, grossAmount, req.Quantity, winner.IsTaxInclusive, req.TransactionAt, ct);
            discountAmount = decimal.Round(Math.Clamp(pt.DiscountAmount, 0m, grossAmount), scale, mode);
            taxAmount = decimal.Round(Math.Max(0m, pt.TaxAmount), scale, mode);
            bonusQty = pt.BonusQty;
            appliedPromoCode = pt.AppliedPromoCode;
            if (bonusQty > 0m) warnings.Add("BONUS_SEPARATE_LINE_AWARDED");
        }

        var netBeforeTax = Math.Max(0m, grossAmount - discountAmount);
        var netAmount = winner.IsTaxInclusive ? netBeforeTax : decimal.Round(netBeforeTax + taxAmount, scale, mode);

        // Stage 9: Explanation Trace
        var traces = candidates
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.SourceId)
            .Select(c => new PricingCandidateTraceDto(
                c.SourceType, c.SourceId, c.NormalizedUnitPrice, c.Priority,
                c.SourceId == winner.SourceId ? "SELECTED" : "REJECTED",
                c.SourceId == winner.SourceId ? "HIGHEST_PRECEDENCE_MATCH" : (c.Priority < maxPriority ? "LOWER_PRIORITY" : "IDENTICAL_TIE_DEDUP")))
            .ToList();

        if (persistAudit)
        {
            await repo.SaveEvaluationAsync(new PricingEvaluationRecord(evalId, tenantId, ctxHash, activePolicy?.Id, "Success", null, normCurrency, finalUnitPrice, netAmount, correlationId, clock.UtcNow, actor), ct);
            foreach (var t in traces)
                await repo.SaveEvaluationCandidateAsync(new PricingEvaluationCandidateRecord(Guid.NewGuid(), tenantId, evalId, t.SourceType, t.SourceId, t.NormalizedUnitPrice, t.Priority, t.Decision, t.ReasonCode), ct);
        }

        return Result<PricingEvaluationResultDto>.Success(new PricingEvaluationResultDto(
            "success", evalId,
            new PricingPriceBreakdownDto(normCurrency, finalUnitPrice, grossAmount, discountAmount, netAmount, baseQty, prodSnap.RequestedToBaseFactor, winner.IsTaxInclusive, taxAmount, bonusQty, appliedPromoCode),
            new PricingSourceInfoDto(winner.SourceType, winner.SourceId, winner.PriceListId, winner.PriceListVersionNo, activePolicy?.Id),
            warnings, traces));
    }

    // =========================================================================
    // Wave PE-8: Manual Price Override (SoD) & Immutable Sales Pricing Snapshot
    // =========================================================================
    public Task<Result<PriceOverrideRequestRecord>> RequestPriceOverrideAsync(
        Guid tenantId, Guid evaluationId, Guid productId, decimal systemUnitPrice, decimal requestedUnitPrice, string reason, string actor, CancellationToken ct = default)
    {
        if (requestedUnitPrice <= 0m)
            return Task.FromResult(Result<PriceOverrideRequestRecord>.Failure("INVALID_PRICING_CONTEXT", "RequestedUnitPrice must be > 0."));
        if (string.IsNullOrWhiteSpace(reason))
            return Task.FromResult(Result<PriceOverrideRequestRecord>.Failure("INVALID_PRICING_CONTEXT", "Override reason is required."));

        var rec = new PriceOverrideRequestRecord(
            Guid.NewGuid(), tenantId, evaluationId, productId,
            decimal.Round(systemUnitPrice, 4, MidpointRounding.AwayFromZero),
            decimal.Round(requestedUnitPrice, 4, MidpointRounding.AwayFromZero),
            reason.Trim(), "Pending", actor, clock.UtcNow, null, null, null);
        _overrides[(tenantId, rec.Id)] = rec;
        return Task.FromResult(Result<PriceOverrideRequestRecord>.Success(rec));
    }

    public Task<Result<PriceOverrideRequestRecord>> ReviewPriceOverrideAsync(
        Guid tenantId, Guid overrideId, bool approve, string? note, string reviewerActor, CancellationToken ct = default)
    {
        if (!_overrides.TryGetValue((tenantId, overrideId), out var rec))
            return Task.FromResult(Result<PriceOverrideRequestRecord>.Failure("NOT_FOUND", "Price override request not found."));
        if (!rec.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(Result<PriceOverrideRequestRecord>.Failure("CONFLICT", $"Price override is already '{rec.Status}'."));
        if (reviewerActor.Equals(rec.RequestedBy, StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(Result<PriceOverrideRequestRecord>.Failure("PRICING_SOD_VIOLATION", "Requester cannot approve or reject their own price override (Segregation of Duties)."));

        var updated = rec with
        {
            Status = approve ? "Approved" : "Rejected",
            ReviewedBy = reviewerActor,
            ReviewedAtUtc = clock.UtcNow,
            DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };
        _overrides[(tenantId, overrideId)] = updated;
        return Task.FromResult(Result<PriceOverrideRequestRecord>.Success(updated));
    }

    public async Task<Result<PricingSnapshotRecord>> CreateImmutableSnapshotAsync(
        Guid tenantId, string documentType, Guid documentId, PricingEvaluateRequest req, string actor, string? correlationId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(documentType) || documentId == Guid.Empty)
            return Result<PricingSnapshotRecord>.Failure("INVALID_PRICING_CONTEXT", "DocumentType and DocumentId are required.");

        var eval = await EvaluateAsync(tenantId, req, actor, correlationId, persistAudit: true, ct);
        if (!eval.IsSuccess)
            return Result<PricingSnapshotRecord>.Failure(eval.Error!.Code, eval.Error.Message);

        var p = eval.Value!.Price;
        var s = eval.Value.Source;
        var tracePayload = $"{tenantId}|{documentType.Trim().ToUpperInvariant()}|{documentId}|{eval.Value.EvaluationId}|{p.UnitPrice.ToString(CultureInfo.InvariantCulture)}|{p.NetAmount.ToString(CultureInfo.InvariantCulture)}|{s.PriceListId}|{s.PriceListVersionNo}";
        var traceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tracePayload))).ToLowerInvariant();

        var snap = new PricingSnapshotRecord(
            Guid.NewGuid(), tenantId, documentType.Trim().ToUpperInvariant(), documentId,
            req.ProductId, req.UomId, req.Quantity, p.CurrencyCode,
            p.UnitPrice, p.GrossAmount, p.DiscountAmount, p.TaxAmount, p.NetAmount,
            s.PriceListId, s.PriceListVersionNo, traceHash, clock.UtcNow, actor);
        _snapshots[(tenantId, snap.Id)] = snap;
        return Result<PricingSnapshotRecord>.Success(snap);
    }

    public Task<PricingSnapshotRecord?> GetSnapshotByIdAsync(Guid tenantId, Guid snapshotId)
        => Task.FromResult(_snapshots.TryGetValue((tenantId, snapshotId), out var snap) ? snap : null);

    // =========================================================================
    // Wave PE-9: HMAC-SHA256 Signed SFA Offline Rule Packages & Revalidation
    // =========================================================================
    public async Task<Result<PricingRuleCompatibilityRecord>> UpsertRuleCompatibilityAsync(
        Guid tenantId, string ruleType, string ruleVersion, bool offlineSupported, string? limitationCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ruleType))
            return Result<PricingRuleCompatibilityRecord>.Failure("INVALID_PRICING_CONTEXT", "RuleType is required.");

        var normType = ruleType.Trim().ToUpperInvariant();
        var normVer = string.IsNullOrWhiteSpace(ruleVersion) ? "1.0" : ruleVersion.Trim();
        var existing = (await repo.ListRuleCompatibilitiesAsync(tenantId, ct))
            .FirstOrDefault(r => r.RuleType.Equals(normType, StringComparison.OrdinalIgnoreCase) && r.RuleVersion.Equals(normVer, StringComparison.OrdinalIgnoreCase));

        var rec = existing is not null
            ? existing with { OfflineSupported = offlineSupported, LimitationCode = limitationCode }
            : new PricingRuleCompatibilityRecord(Guid.NewGuid(), tenantId, normType, normVer, offlineSupported, limitationCode);

        await repo.SaveRuleCompatibilityAsync(rec, ct);
        return Result<PricingRuleCompatibilityRecord>.Success(rec);
    }

    public async Task<Result<OfflineRulePackageRecord>> BuildSignedOfflinePackageAsync(
        Guid tenantId, OfflinePackageBuildRequest req, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Version))
            return Result<OfflineRulePackageRecord>.Failure("INVALID_PRICING_CONTEXT", "Package version is required.");
        if (req.ValidToUtc <= req.ValidFromUtc)
            return Result<OfflineRulePackageRecord>.Failure("INVALID_PRICING_CONTEXT", "ValidToUtc must be strictly > ValidFromUtc.");

        var compatibilities = await repo.ListRuleCompatibilitiesAsync(tenantId, ct);
        if (req.IncludedRuleTypes is { Count: > 0 })
        {
            foreach (var rt in req.IncludedRuleTypes)
            {
                var norm = rt.Trim().ToUpperInvariant();
                var incompat = compatibilities.FirstOrDefault(c => c.RuleType.Equals(norm, StringComparison.OrdinalIgnoreCase) && !c.OfflineSupported);
                if (incompat is not null)
                    return Result<OfflineRulePackageRecord>.Failure("OFFLINE_RULE_UNSUPPORTED", $"Rule type '{norm}' is ONLINE_ONLY ({incompat.LimitationCode ?? "ONLINE_ONLY"}) and cannot be compiled into an offline SFA package.");
            }
        }

        var publishedLists = (await repo.ListPriceListsAsync(tenantId, ct))
            .Where(pl => pl.Status.Equals("Published", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var bundleEntries = new List<object>();
        foreach (var pl in publishedLists)
        {
            var pubVer = (await repo.ListPriceListVersionsAsync(tenantId, pl.Id, ct))
                .FirstOrDefault(v => v.Status.Equals("Published", StringComparison.OrdinalIgnoreCase));
            if (pubVer is null) continue;
            var lines = await repo.ListPriceListLinesAsync(tenantId, pubVer.Id, ct);
            bundleEntries.Add(new { priceListId = pl.Id, pl.Code, pl.CurrencyCode, pl.IsTaxInclusive, versionNo = pubVer.VersionNo, lines });
        }

        var assignments = await repo.ListAssignmentsAsync(tenantId, null, ct);
        var roundings = await repo.ListRoundingPoliciesAsync(tenantId, ct);
        // Zero secrets or signing keys in payloadJson (PE-019)
        var payloadJson = JsonSerializer.Serialize(new
        {
            schemaVersion = "3.0",
            packageVersion = req.Version.Trim(),
            validFromUtc = req.ValidFromUtc,
            validToUtc = req.ValidToUtc,
            priceLists = bundleEntries,
            assignments,
            roundings
        });

        var contentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payloadJson))).ToLowerInvariant();
        var signatureRef = $"hmac-sha256:{ComputeHmacHex($"{tenantId}|{req.Version.Trim()}|{req.ValidFromUtc:O}|{req.ValidToUtc:O}|{contentHash}")}";

        var pkg = new OfflineRulePackageRecord(
            Guid.NewGuid(), tenantId, req.Version.Trim(), "3.0",
            req.ValidFromUtc, req.ValidToUtc, contentHash, signatureRef, payloadJson, clock.UtcNow, actor);
        await repo.SaveOfflinePackageAsync(pkg, ct);
        return Result<OfflineRulePackageRecord>.Success(pkg);
    }

    public Task<OfflineRulePackageRecord?> GetOfflinePackageAsync(Guid tenantId, Guid packageId, CancellationToken ct = default)
        => repo.GetOfflinePackageByIdAsync(tenantId, packageId, ct);

    public async Task<Result<OfflinePackageAssignmentRecord>> AssignOfflinePackageAsync(
        Guid tenantId, Guid packageId, string scopeType, Guid scopeId, string actor, CancellationToken ct = default)
    {
        var pkg = await repo.GetOfflinePackageByIdAsync(tenantId, packageId, ct);
        if (pkg is null)
            return Result<OfflinePackageAssignmentRecord>.Failure("NOT_FOUND", "Offline rule package not found.");
        if (string.IsNullOrWhiteSpace(scopeType) || scopeId == Guid.Empty)
            return Result<OfflinePackageAssignmentRecord>.Failure("INVALID_PRICING_CONTEXT", "ScopeType and ScopeId are required.");

        var rec = new OfflinePackageAssignmentRecord(Guid.NewGuid(), tenantId, packageId, scopeType.Trim().ToUpperInvariant(), scopeId, clock.UtcNow, actor);
        await repo.SaveOfflinePackageAssignmentAsync(rec, ct);
        return Result<OfflinePackageAssignmentRecord>.Success(rec);
    }

    public async Task<Result<OfflineRevalidationResultDto>> RevalidateOfflineTransactionAsync(
        Guid tenantId, OfflineRevalidationRequest req, string actor, string? correlationId, CancellationToken ct = default)
    {
        var pkg = await repo.GetOfflinePackageByIdAsync(tenantId, req.PackageId, ct);
        if (pkg is null)
            return Result<OfflineRevalidationResultDto>.Failure("NOT_FOUND", "Offline rule package not found.");

        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pkg.PayloadJson))).ToLowerInvariant();
        var expectedSig = $"hmac-sha256:{ComputeHmacHex($"{pkg.TenantId}|{pkg.Version}|{pkg.ValidFromUtc:O}|{pkg.ValidToUtc:O}|{expectedHash}")}";
        if (!string.Equals(pkg.ContentHash, expectedHash, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(pkg.SignatureRef, expectedSig, StringComparison.OrdinalIgnoreCase))
        {
            return Result<OfflineRevalidationResultDto>.Success(new OfflineRevalidationResultDto(
                "manual-review", "OFFLINE_SIGNATURE_INVALID", req.OfflineUnitPrice, null, null, null,
                "Offline package integrity check failed; routed to manual review."));
        }

        // Expired package MUST NOT use last-write-wins (PE-020)
        if (req.CapturedAtUtc < pkg.ValidFromUtc || req.CapturedAtUtc >= pkg.ValidToUtc || clock.UtcNow >= pkg.ValidToUtc)
        {
            return Result<OfflineRevalidationResultDto>.Success(new OfflineRevalidationResultDto(
                "requires-approval", "PRICE_PACKAGE_EXPIRED", req.OfflineUnitPrice, null, null, null,
                "Offline pricing package expired; routed to supervisor approval/reconciliation (never last-write-wins)."));
        }

        var serverEval = await EvaluateAsync(tenantId, req.Context, actor, correlationId, persistAudit: true, ct);
        if (!serverEval.IsSuccess)
            return Result<OfflineRevalidationResultDto>.Failure(serverEval.Error!.Code, serverEval.Error.Message);

        var serverPrice = serverEval.Value!.Price.UnitPrice;
        var drift = serverPrice - req.OfflineUnitPrice;
        if (drift != 0m)
        {
            return Result<OfflineRevalidationResultDto>.Success(new OfflineRevalidationResultDto(
                "manual-review", "PRICE_DRIFT_DETECTED", req.OfflineUnitPrice, serverPrice, drift, serverEval.Value.EvaluationId,
                $"Offline unit price ({req.OfflineUnitPrice}) differs from current server price ({serverPrice}); routed to manual review."));
        }

        return Result<OfflineRevalidationResultDto>.Success(new OfflineRevalidationResultDto(
            "accepted", null, req.OfflineUnitPrice, serverPrice, 0m, serverEval.Value.EvaluationId,
            "Offline transaction price matches server evaluation."));
    }

    private static string ComputeHmacHex(string data)
    {
        using var hmac = new HMACSHA256(EphemeralHmacKey);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }

    public Task<IReadOnlyList<PricingPriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default) => repo.ListPriceListsAsync(tenantId, ct);
    public Task<IReadOnlyList<PricingPolicyRecord>> ListPoliciesAsync(Guid tenantId, CancellationToken ct = default) => repo.ListPoliciesAsync(tenantId, ct);
    public Task<IReadOnlyList<CustomerContractPriceRecord>> ListContractPricesAsync(Guid tenantId, Guid? customerId = null, CancellationToken ct = default) => repo.ListContractPricesAsync(tenantId, customerId, ct);

    private async Task<decimal?> NormalizePriceToRequestedUomAsync(Guid tenantId, Guid productId, Guid lineUomId, decimal lineUnitPrice, decimal requestedToBaseFactor, CancellationToken ct)
    {
        var lineSnap = await masterData.ResolveProductAndUomAsync(tenantId, productId, lineUomId, ct);
        if (lineSnap is null || lineSnap.RequestedToBaseFactor <= 0m) return null;
        var pricePerBaseUnit = lineUnitPrice / lineSnap.RequestedToBaseFactor;
        return decimal.Round(pricePerBaseUnit * requestedToBaseFactor, 4, MidpointRounding.AwayFromZero);
    }

    private static bool IsEffective(DateTimeOffset at, DateTimeOffset from, DateTimeOffset? to)
        => at >= from && (!to.HasValue || at < to.Value); // Semi-open [from, to)

    private static bool ScopeMatches(PricingAssignmentRecord a, PricingEvaluateRequest req, PricingCustomerSnapshot? cust) => a.ScopeType switch
    {
        "GENERAL" => true,
        "BRANCH" => a.ScopeId == req.BranchId,
        "CHANNEL" => cust?.CustomerChannelId is not null && a.ScopeId == cust.CustomerChannelId,
        "CUSTOMER_GROUP" => cust?.CustomerGroupId is not null && a.ScopeId == cust.CustomerGroupId,
        "CUSTOMER" => req.CustomerId.HasValue && a.ScopeId == req.CustomerId.Value,
        _ => false
    };

    private static int DefaultScopePriority(string scopeType) => scopeType switch
    {
        "CONTRACT" => 100,
        "CUSTOMER" => 80,
        "CUSTOMER_GROUP" => 60,
        "CHANNEL" => 40,
        "BRANCH" => 20,
        _ => 10
    };

    private static string ComputeContextHash(Guid tenantId, PricingEvaluateRequest req)
    {
        var raw = $"{tenantId}|{req.LegalEntityId}|{req.BranchId}|{req.CustomerId}|{req.ProductId}|{req.UomId}|{req.Quantity.ToString(CultureInfo.InvariantCulture)}|{req.CurrencyCode}|{req.TransactionAt:O}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    private sealed record CandidateInternal(string SourceType, Guid SourceId, Guid? PriceListId, int? PriceListVersionNo, decimal NormalizedUnitPrice, int Priority, bool IsTaxInclusive);
}
