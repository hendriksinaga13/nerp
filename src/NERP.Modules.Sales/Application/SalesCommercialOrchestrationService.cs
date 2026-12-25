using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.Sales.Domain;

namespace NERP.Modules.Sales.Application;

/// <summary>
/// Server-authoritative Sales Commercial Orchestration Service (ADR-033 / NERP-SPI-BRS-001).
/// Strictly delegates base pricing to Pricing Engine, discounts/bonuses to Promotion Engine,
/// and PPN calculation to Tax Engine — zero duplicate algorithms in Sales.
/// </summary>
public sealed class SalesCommercialOrchestrationService(
    ISalesCommercialRepository repo,
    ISalesPricingPort pricingPort,
    ISalesPromotionPort promotionPort,
    ISalesTaxPort taxPort,
    IClock clock)
{
    public async Task<Result<SalesCartRecord>> CreateCartAsync(
        Guid tenantId, Guid legalEntityId, Guid branchId, Guid? customerId, string salesChannel,
        string currencyCode, Guid? contractId, DateTimeOffset? transactionAt, string actor, CancellationToken ct = default)
    {
        if (legalEntityId == Guid.Empty || branchId == Guid.Empty)
            return Result<SalesCartRecord>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "LegalEntityId and BranchId are required.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            return Result<SalesCartRecord>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "Valid 3-letter ISO currencyCode is required.");

        var now = clock.UtcNow;
        var cart = new SalesCartRecord(
            Guid.NewGuid(), tenantId, legalEntityId, branchId, customerId,
            string.IsNullOrWhiteSpace(salesChannel) ? "DESKTOP" : salesChannel.Trim().ToUpperInvariant(),
            currencyCode.Trim().ToUpperInvariant(), contractId, transactionAt ?? now,
            1, "Draft", null, null, null, null, 0, now, actor, now, actor);
        await repo.SaveCartAsync(cart, ct);
        return Result<SalesCartRecord>.Success(cart);
    }

    public async Task<Result<(SalesCartRecord Cart, SalesCartLineRecord Line)>> AddCartLineAsync(
        Guid tenantId, Guid cartId, Guid productId, Guid uomId, decimal quantity, string? notes, string actor, CancellationToken ct = default)
    {
        var cart = await repo.GetCartByIdAsync(tenantId, cartId, ct);
        if (cart is null) return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("NOT_FOUND", "Sales cart not found.");
        if (!cart.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("SALES_SNAPSHOT_IMMUTABLE", $"Cart is in '{cart.Status}' state and cannot be modified.");
        if (productId == Guid.Empty || uomId == Guid.Empty || quantity <= 0m)
            return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "ProductId, UomId, and Quantity > 0 are required.");

        var existingLines = await repo.ListCartLinesAsync(tenantId, cartId, ct);
        var nextLineNo = existingLines.Count == 0 ? 1 : existingLines.Max(l => l.LineNo) + 1;
        var line = new SalesCartLineRecord(Guid.NewGuid(), tenantId, cartId, nextLineNo, productId, uomId, decimal.Round(quantity, 6, MidpointRounding.AwayFromZero), null, notes?.Trim());
        var updatedCart = cart with { CartRevision = cart.CartRevision + 1, Version = cart.Version + 1, UpdatedAtUtc = clock.UtcNow, UpdatedBy = actor };

        await repo.SaveCartLineAsync(line, ct);
        await repo.SaveCartAsync(updatedCart, ct);
        return Result<(SalesCartRecord, SalesCartLineRecord)>.Success((updatedCart, line));
    }

    public async Task<Result<(SalesCartRecord Cart, SalesCartLineRecord Line)>> UpdateCartLineQuantityAsync(
        Guid tenantId, Guid cartId, int lineNo, decimal newQuantity, string actor, CancellationToken ct = default)
    {
        var cart = await repo.GetCartByIdAsync(tenantId, cartId, ct);
        if (cart is null) return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("NOT_FOUND", "Sales cart not found.");
        if (!cart.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
            return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("SALES_SNAPSHOT_IMMUTABLE", $"Cart is in '{cart.Status}' state and cannot be modified.");
        if (newQuantity <= 0m)
            return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "Quantity must be strictly > 0.");

        var line = (await repo.ListCartLinesAsync(tenantId, cartId, ct)).FirstOrDefault(l => l.LineNo == lineNo);
        if (line is null) return Result<(SalesCartRecord, SalesCartLineRecord)>.Failure("NOT_FOUND", $"Cart line {lineNo} not found.");

        var updatedLine = line with { Quantity = decimal.Round(newQuantity, 6, MidpointRounding.AwayFromZero) };
        var updatedCart = cart with { CartRevision = cart.CartRevision + 1, Version = cart.Version + 1, UpdatedAtUtc = clock.UtcNow, UpdatedBy = actor };
        await repo.SaveCartLineAsync(updatedLine, ct);
        await repo.SaveCartAsync(updatedCart, ct);
        return Result<(SalesCartRecord, SalesCartLineRecord)>.Success((updatedCart, updatedLine));
    }

    public async Task<Result<SalesCartEvaluationDto>> EvaluateCartAsync(
        Guid tenantId, Guid cartId, string actor, string? correlationId, bool persistPromotionAudit = false, CancellationToken ct = default)
    {
        var cart = await repo.GetCartByIdAsync(tenantId, cartId, ct);
        if (cart is null) return Result<SalesCartEvaluationDto>.Failure("NOT_FOUND", "Sales cart not found.");
        var lines = await repo.ListCartLinesAsync(tenantId, cartId, ct);
        if (lines.Count == 0)
            return Result<SalesCartEvaluationDto>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "Cannot evaluate an empty sales cart.");

        var scale = cart.CurrencyCode.Equals("IDR", StringComparison.OrdinalIgnoreCase) ? 0 : 2;
        var pricedLines = new List<(SalesCartLineRecord Line, SalesResolvedLinePrice Price, decimal Gross)>(lines.Count);

        // Stage 1: Authoritative Pricing Engine V3 Resolution (Zero fallback pricing)
        foreach (var line in lines)
        {
            var pr = await pricingPort.EvaluateLinePriceAsync(
                tenantId, cart.LegalEntityId, cart.BranchId, cart.CustomerId, line.ProductId, line.UomId,
                line.Quantity, cart.CurrencyCode, cart.TransactionAt, cart.SalesChannel, cart.ContractId, actor, correlationId, ct);
            if (!pr.IsSuccess)
            {
                var errCode = pr.Error!.Code == "NO_ELIGIBLE_PRICE" ? "SALES_PRICE_NOT_FOUND" : pr.Error.Code;
                return Result<SalesCartEvaluationDto>.Failure(errCode, pr.Error.Message);
            }

            var resolvedPrice = line.OverrideUnitPrice.HasValue
                ? pr.Value! with { UnitPrice = line.OverrideUnitPrice.Value, SourceType = "MANUAL_OVERRIDE" }
                : pr.Value!;
            var gross = decimal.Round(resolvedPrice.UnitPrice * line.Quantity, scale, MidpointRounding.AwayFromZero);
            pricedLines.Add((line, resolvedPrice, gross));
        }

        // Stage 2: Authoritative Discount & Promotion Engine V3 Evaluation (Pro-Rata Allocation)
        var promoInputs = pricedLines.Select(p => new SalesPromoCartLineInput(p.Line.LineNo, p.Line.ProductId, p.Line.UomId, p.Line.Quantity, p.Price.UnitPrice)).ToList();
        var promoRes = await promotionPort.EvaluateCartPromotionsAsync(
            tenantId, cart.LegalEntityId, cart.BranchId, cart.CustomerId, cart.SalesChannel, cart.CurrencyCode,
            cart.TransactionAt, promoInputs, actor, correlationId, persistPromotionAudit, ct);
        if (!promoRes.IsSuccess)
            return Result<SalesCartEvaluationDto>.Failure("SALES_PROMOTION_EVALUATION_FAILED", promoRes.Error!.Message);

        var promoOutcome = promoRes.Value!;
        var allocByLine = promoOutcome.Allocations.ToDictionary(a => a.LineNo);

        // Stage 3: Authoritative Tax Engine PPN Calculation on Post-Commercial-Discount DPP
        var evaluatedLines = new List<SalesCartLineEvaluationDto>(pricedLines.Count);
        foreach (var p in pricedLines)
        {
            allocByLine.TryGetValue(p.Line.LineNo, out var alloc);
            var allocatedDiscount = decimal.Round(Math.Clamp(alloc?.AllocatedDiscount ?? 0m, 0m, p.Gross), scale, MidpointRounding.AwayFromZero);
            var netBeforeTax = Math.Max(0m, p.Gross - allocatedDiscount);

            var taxRes = await taxPort.CalculateLineTaxAsync(tenantId, netBeforeTax, p.Price.IsTaxInclusive, cart.TransactionAt, ct);
            if (!taxRes.IsSuccess)
                return Result<SalesCartEvaluationDto>.Failure("SALES_TAX_CALCULATION_FAILED", taxRes.Error!.Message);

            var taxAmount = decimal.Round(taxRes.Value!.TaxAmount, scale, MidpointRounding.AwayFromZero);
            var lineNetPayable = p.Price.IsTaxInclusive ? netBeforeTax : decimal.Round(netBeforeTax + taxAmount, scale, MidpointRounding.AwayFromZero);

            evaluatedLines.Add(new SalesCartLineEvaluationDto(
                p.Line.LineNo, p.Line.ProductId, p.Line.UomId, p.Line.Quantity, p.Price.ConversionFactor,
                p.Price.UnitPrice, p.Price.SourceType, p.Price.PriceListId, p.Price.PriceListVersionNo,
                p.Gross, allocatedDiscount, netBeforeTax, taxRes.Value.TaxRatePercent, taxAmount, lineNetPayable,
                alloc?.BonusQty ?? 0m, alloc?.RewardProductId, alloc?.AppliedPromoCodes ?? []));
        }

        var evalId = Guid.NewGuid();
        var grossSub = evaluatedLines.Sum(l => l.GrossAmount);
        var totalDisc = evaluatedLines.Sum(l => l.AllocatedDiscount);
        var taxableBase = evaluatedLines.Sum(l => l.NetBeforeTax);
        var totalTax = evaluatedLines.Sum(l => l.TaxAmount);
        var netPayable = evaluatedLines.Sum(l => l.LineNetPayable);
        var totalBonus = evaluatedLines.Sum(l => l.BonusQty);

        var inputHash = ComputeInputHash(cart, lines);
        var resultHash = ComputeResultHash(cart.Id, cart.CartRevision, grossSub, totalDisc, totalTax, netPayable, totalBonus);

        var updatedCart = cart with
        {
            LastEvaluationId = evalId,
            LastEvaluatedRevision = cart.CartRevision,
            LastInputHash = inputHash,
            LastResultHash = resultHash,
            Version = cart.Version + 1,
            UpdatedAtUtc = clock.UtcNow,
            UpdatedBy = actor
        };
        await repo.SaveCartAsync(updatedCart, ct);

        return Result<SalesCartEvaluationDto>.Success(new SalesCartEvaluationDto(
            evalId, cart.Id, cart.CartRevision, cart.CurrencyCode, inputHash, resultHash,
            grossSub, totalDisc, taxableBase, totalTax, netPayable, totalBonus, evaluatedLines, promoOutcome.TraceJson));
    }

    public async Task<Result<SalesSnapshotDetailDto>> SubmitCartToSnapshotAsync(
        Guid tenantId, Guid cartId, int expectedRevision, string idempotencyKey, string documentType, Guid documentId,
        string actor, string? correlationId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || string.IsNullOrWhiteSpace(documentType) || documentId == Guid.Empty)
            return Result<SalesSnapshotDetailDto>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "IdempotencyKey, DocumentType, and DocumentId are required.");

        var cart = await repo.GetCartByIdAsync(tenantId, cartId, ct);
        if (cart is null) return Result<SalesSnapshotDetailDto>.Failure("NOT_FOUND", "Sales cart not found.");
        var lines = await repo.ListCartLinesAsync(tenantId, cartId, ct);
        var currentInputHash = ComputeInputHash(cart, lines);
        var normKey = idempotencyKey.Trim();

        // Idempotency check (SPI-FR-016 / SPI-NFR-005)
        var existingSnap = await repo.GetSnapshotByIdempotencyKeyAsync(tenantId, normKey, ct);
        if (existingSnap is not null)
        {
            if (!string.Equals(existingSnap.InputHash, currentInputHash, StringComparison.OrdinalIgnoreCase) || existingSnap.CartId != cartId)
                return Result<SalesSnapshotDetailDto>.Failure("SALES_IDEMPOTENCY_CONFLICT", $"IdempotencyKey '{normKey}' was already used with a different cart/payload.");
            var existingLines = await repo.ListSnapshotLinesAsync(tenantId, existingSnap.Id, ct);
            return Result<SalesSnapshotDetailDto>.Success(new SalesSnapshotDetailDto(existingSnap, existingLines));
        }

        // Stale Revision Guard (SPI-FR-008)
        if (expectedRevision != cart.CartRevision || cart.LastEvaluatedRevision != cart.CartRevision)
            return Result<SalesSnapshotDetailDto>.Failure("SALES_CALCULATION_STALE",
                $"Cart revision mismatch (expected={expectedRevision}, current={cart.CartRevision}, lastEvaluated={cart.LastEvaluatedRevision}); re-evaluate cart before submitting.");

        var eval = await EvaluateCartAsync(tenantId, cartId, actor, correlationId, persistPromotionAudit: true, ct);
        if (!eval.IsSuccess)
            return Result<SalesSnapshotDetailDto>.Failure(eval.Error!.Code, eval.Error.Message);

        var e = eval.Value!;
        var now = clock.UtcNow;
        var snap = new SalesCommercialSnapshotRecord(
            Guid.NewGuid(), tenantId, cart.Id, documentType.Trim().ToUpperInvariant(), documentId,
            "Submitted", cart.CartRevision, normKey, e.InputHash, e.ResultHash, e.CurrencyCode,
            e.GrossSubtotal, e.TotalDiscount, e.TaxableBase, e.TotalTax, e.NetPayable, e.TotalBonusQty,
            false, null, e.TraceJson, now, actor);

        var snapLines = e.Lines.Select(l => new SalesCommercialSnapshotLineRecord(
            Guid.NewGuid(), tenantId, snap.Id, l.LineNo, l.ProductId, l.UomId, l.Quantity, l.ConversionFactor,
            l.BaseUnitPrice, l.PriceSourceType, l.PriceListId, l.PriceListVersionNo, l.GrossAmount, l.AllocatedDiscount,
            l.NetBeforeTax, l.TaxRatePercent, l.TaxAmount, l.LineNetPayable, l.BonusQty, l.RewardProductId,
            string.Join(",", l.AppliedPromoCodes))).ToList();

        await repo.SaveSnapshotAsync(snap, ct);
        foreach (var sl in snapLines)
            await repo.SaveSnapshotLineAsync(sl, ct);

        return Result<SalesSnapshotDetailDto>.Success(new SalesSnapshotDetailDto(snap, snapLines));
    }

    public async Task<Result<SalesCommercialSnapshotRecord>> LockSnapshotAsync(
        Guid tenantId, Guid snapshotId, string targetStatus, string actor, CancellationToken ct = default)
    {
        var snap = await repo.GetSnapshotByIdAsync(tenantId, snapshotId, ct);
        if (snap is null) return Result<SalesCommercialSnapshotRecord>.Failure("NOT_FOUND", "Commercial snapshot not found.");
        if (snap.IsLocked)
            return Result<SalesCommercialSnapshotRecord>.Failure("SALES_SNAPSHOT_IMMUTABLE", $"Commercial snapshot '{snapshotId}' is already locked ({snap.DocumentStatus}) and immutable.");

        var locked = snap with { DocumentStatus = string.IsNullOrWhiteSpace(targetStatus) ? "Confirmed" : targetStatus.Trim(), IsLocked = true, LockedAtUtc = clock.UtcNow };
        await repo.SaveSnapshotAsync(locked, ct);
        return Result<SalesCommercialSnapshotRecord>.Success(locked);
    }

    public async Task<SalesSnapshotDetailDto?> GetSnapshotDetailAsync(Guid tenantId, Guid snapshotId, CancellationToken ct = default)
    {
        var snap = await repo.GetSnapshotByIdAsync(tenantId, snapshotId, ct);
        if (snap is null) return null;
        var lines = await repo.ListSnapshotLinesAsync(tenantId, snapshotId, ct);
        return new SalesSnapshotDetailDto(snap, lines);
    }

    public Task<IReadOnlyList<SalesCommercialSnapshotRecord>> ListSnapshotsAsync(Guid tenantId, CancellationToken ct = default)
        => repo.ListSnapshotsAsync(tenantId, ct);

    public async Task<(SalesCartRecord Cart, IReadOnlyList<SalesCartLineRecord> Lines)?> GetCartWithLinesAsync(Guid tenantId, Guid cartId, CancellationToken ct = default)
    {
        var cart = await repo.GetCartByIdAsync(tenantId, cartId, ct);
        if (cart is null) return null;
        return (cart, await repo.ListCartLinesAsync(tenantId, cartId, ct));
    }

    // =========================================================================
    // Wave SPI-5: Governed Manual Override (Maker-Checker SoD) & Return Lineage
    // =========================================================================
    public async Task<Result<SalesCommercialOverrideRecord>> RequestCommercialOverrideAsync(
        Guid tenantId, Guid snapshotId, int lineNo, string overrideType, decimal requestedAmount,
        string reasonCode, string? comment, string actor, CancellationToken ct = default)
    {
        var snap = await repo.GetSnapshotByIdAsync(tenantId, snapshotId, ct);
        if (snap is null) return Result<SalesCommercialOverrideRecord>.Failure("NOT_FOUND", "Commercial snapshot not found.");
        if (snap.IsLocked)
            return Result<SalesCommercialOverrideRecord>.Failure("SALES_SNAPSHOT_IMMUTABLE", "Cannot override a locked/posted commercial snapshot.");
        if (requestedAmount <= 0m || string.IsNullOrWhiteSpace(reasonCode))
            return Result<SalesCommercialOverrideRecord>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "RequestedAmount > 0 and ReasonCode are required.");

        var snapLine = (await repo.ListSnapshotLinesAsync(tenantId, snapshotId, ct)).FirstOrDefault(l => l.LineNo == lineNo);
        if (snapLine is null)
            return Result<SalesCommercialOverrideRecord>.Failure("NOT_FOUND", $"Snapshot line {lineNo} not found.");

        var ov = new SalesCommercialOverrideRecord(
            Guid.NewGuid(), tenantId, snapshotId, lineNo,
            string.IsNullOrWhiteSpace(overrideType) ? "UNIT_PRICE" : overrideType.Trim().ToUpperInvariant(),
            snapLine.BaseUnitPrice, decimal.Round(requestedAmount, 4, MidpointRounding.AwayFromZero),
            reasonCode.Trim().ToUpperInvariant(), comment?.Trim(), "Pending", actor, null, clock.UtcNow);
        await repo.SaveOverrideAsync(ov, ct);
        return Result<SalesCommercialOverrideRecord>.Success(ov);
    }

    public async Task<Result<(SalesCommercialOverrideRecord Override, SalesSnapshotDetailDto? UpdatedSnapshot)>> ReviewCommercialOverrideAsync(
        Guid tenantId, Guid overrideId, bool approve, string reviewerActor, string? correlationId, CancellationToken ct = default)
    {
        var ov = await repo.GetOverrideByIdAsync(tenantId, overrideId, ct);
        if (ov is null) return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Failure("NOT_FOUND", "Commercial override request not found.");
        if (!ov.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase))
            return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Failure("CONFLICT", $"Override is already '{ov.Status}'.");

        var snap = await repo.GetSnapshotByIdAsync(tenantId, ov.SnapshotId, ct);
        if (snap is null) return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Failure("NOT_FOUND", "Commercial snapshot not found.");
        if (snap.IsLocked)
            return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Failure("SALES_SNAPSHOT_IMMUTABLE", "Cannot review override for a locked snapshot.");
        if (reviewerActor.Equals(ov.RequestedBy, StringComparison.OrdinalIgnoreCase))
            return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Failure("SALES_SOD_VIOLATION", "Requester cannot approve or reject their own commercial override (Maker-Checker SoD).");

        var decided = ov with { Status = approve ? "Approved" : "Rejected", ReviewedBy = reviewerActor, DecidedAtUtc = clock.UtcNow };
        await repo.SaveOverrideAsync(decided, ct);
        if (!approve)
            return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Success((decided, null));

        // Mandatory recalculation of Promotion & Tax after override approval (SPI-FR-013 / Section 10)
        var cartLines = await repo.ListCartLinesAsync(tenantId, snap.CartId, ct);
        var targetCartLine = cartLines.FirstOrDefault(l => l.LineNo == ov.LineNo);
        if (targetCartLine is not null)
            await repo.SaveCartLineAsync(targetCartLine with { OverrideUnitPrice = ov.RequestedAmount }, ct);

        var recalc = await EvaluateCartAsync(tenantId, snap.CartId, reviewerActor, correlationId, persistPromotionAudit: true, ct);
        if (!recalc.IsSuccess)
            return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Failure(recalc.Error!.Code, recalc.Error.Message);

        var e = recalc.Value!;
        var updatedSnap = snap with
        {
            InputHash = e.InputHash,
            ResultHash = e.ResultHash,
            GrossSubtotal = e.GrossSubtotal,
            TotalDiscount = e.TotalDiscount,
            TaxableBase = e.TaxableBase,
            TotalTax = e.TotalTax,
            NetPayable = e.NetPayable,
            TotalBonusQty = e.TotalBonusQty,
            TraceJson = e.TraceJson
        };
        await repo.SaveSnapshotAsync(updatedSnap, ct);

        var existingSnapLines = await repo.ListSnapshotLinesAsync(tenantId, snap.Id, ct);
        var updatedLines = new List<SalesCommercialSnapshotLineRecord>(e.Lines.Count);
        foreach (var l in e.Lines)
        {
            var oldLine = existingSnapLines.FirstOrDefault(x => x.LineNo == l.LineNo);
            var updatedLine = new SalesCommercialSnapshotLineRecord(
                oldLine?.Id ?? Guid.NewGuid(), tenantId, snap.Id, l.LineNo, l.ProductId, l.UomId, l.Quantity, l.ConversionFactor,
                l.BaseUnitPrice, l.PriceSourceType, l.PriceListId, l.PriceListVersionNo, l.GrossAmount, l.AllocatedDiscount,
                l.NetBeforeTax, l.TaxRatePercent, l.TaxAmount, l.LineNetPayable, l.BonusQty, l.RewardProductId,
                string.Join(",", l.AppliedPromoCodes));
            await repo.SaveSnapshotLineAsync(updatedLine, ct);
            updatedLines.Add(updatedLine);
        }

        return Result<(SalesCommercialOverrideRecord, SalesSnapshotDetailDto?)>.Success((decided, new SalesSnapshotDetailDto(updatedSnap, updatedLines)));
    }

    public async Task<Result<SalesReturnCommercialLinkRecord>> CreateCommercialReturnLinkAsync(
        Guid tenantId, Guid originalSnapshotId, int originalLineNo, Guid returnDocumentId, decimal returnedQty, string actor, CancellationToken ct = default)
    {
        if (returnDocumentId == Guid.Empty || returnedQty <= 0m)
            return Result<SalesReturnCommercialLinkRecord>.Failure("SALES_COMMERCIAL_CONTEXT_INVALID", "ReturnDocumentId and ReturnedQty > 0 are required.");

        var snap = await repo.GetSnapshotByIdAsync(tenantId, originalSnapshotId, ct);
        if (snap is null) return Result<SalesReturnCommercialLinkRecord>.Failure("NOT_FOUND", "Original commercial snapshot not found.");
        var origLine = (await repo.ListSnapshotLinesAsync(tenantId, originalSnapshotId, ct)).FirstOrDefault(l => l.LineNo == originalLineNo);
        if (origLine is null) return Result<SalesReturnCommercialLinkRecord>.Failure("NOT_FOUND", $"Original snapshot line {originalLineNo} not found.");

        var priorReturned = (await repo.ListReturnLinksBySnapshotAsync(tenantId, originalSnapshotId, ct))
            .Where(r => r.OriginalLineNo == originalLineNo)
            .Sum(r => r.ReturnedQty);
        if (priorReturned + returnedQty > origLine.Quantity)
            return Result<SalesReturnCommercialLinkRecord>.Failure("CONFLICT", $"Return quantity ({priorReturned + returnedQty}) exceeds original snapshot line quantity ({origLine.Quantity}).");

        // Exact proportional reversal from original immutable snapshot (NEVER recalculate with today's rules — SPI-OD-015/016)
        var scale = snap.CurrencyCode.Equals("IDR", StringComparison.OrdinalIgnoreCase) ? 0 : 2;
        var ratio = returnedQty / origLine.Quantity;
        var discRev = decimal.Round(origLine.AllocatedDiscount * ratio, scale, MidpointRounding.AwayFromZero);
        var taxRev = decimal.Round(origLine.TaxAmount * ratio, scale, MidpointRounding.AwayFromZero);
        var netCredit = decimal.Round(origLine.LineNetPayable * ratio, scale, MidpointRounding.AwayFromZero);

        var link = new SalesReturnCommercialLinkRecord(
            Guid.NewGuid(), tenantId, returnDocumentId, originalSnapshotId, originalLineNo,
            decimal.Round(returnedQty, 6, MidpointRounding.AwayFromZero), discRev, taxRev, netCredit, clock.UtcNow, actor);
        await repo.SaveReturnLinkAsync(link, ct);
        return Result<SalesReturnCommercialLinkRecord>.Success(link);
    }

    public Task<IReadOnlyList<SalesReturnCommercialLinkRecord>> ListReturnLinksAsync(Guid tenantId, Guid originalSnapshotId, CancellationToken ct = default)
        => repo.ListReturnLinksBySnapshotAsync(tenantId, originalSnapshotId, ct);

    private static string ComputeInputHash(SalesCartRecord cart, IReadOnlyList<SalesCartLineRecord> lines)
    {
        var linesStr = string.Join(";", lines.OrderBy(l => l.LineNo).Select(l => $"{l.LineNo}:{l.ProductId}:{l.UomId}:{l.Quantity.ToString(CultureInfo.InvariantCulture)}:{l.OverrideUnitPrice?.ToString(CultureInfo.InvariantCulture) ?? ""}"));
        var raw = $"{cart.TenantId}|{cart.LegalEntityId}|{cart.BranchId}|{cart.CustomerId}|{cart.SalesChannel}|{cart.CurrencyCode}|{cart.ContractId}|{cart.TransactionAt:O}|{linesStr}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    private static string ComputeResultHash(Guid cartId, int revision, decimal gross, decimal disc, decimal tax, decimal net, decimal bonus)
    {
        var raw = $"{cartId}|r{revision}|{gross.ToString(CultureInfo.InvariantCulture)}|{disc.ToString(CultureInfo.InvariantCulture)}|{tax.ToString(CultureInfo.InvariantCulture)}|{net.ToString(CultureInfo.InvariantCulture)}|{bonus.ToString(CultureInfo.InvariantCulture)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }
}
