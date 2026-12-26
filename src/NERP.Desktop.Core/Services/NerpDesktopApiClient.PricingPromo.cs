using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record PricingV3PriceListSummaryDto(
    Guid Id,
    Guid LegalEntityId,
    string Code,
    string Name,
    string CurrencyCode,
    string Status,
    bool IsTaxInclusive)
{
    public string DisplayLabel => $"{Code} — {Name} ({Status})";
}

public sealed record PricingV3CreatedDto(Guid PriceListId, Guid InitialVersionId, string Code, string Name);

public sealed record PromoCampaignSummaryDto(Guid Id, string Code, string Name, string Status)
{
    public string DisplayLabel => $"{Code} — {Name}";
}

public sealed record PromoV3SummaryDto(Guid Id, Guid CampaignId, string Code, string Name, string PromotionType, int Priority, bool IsStackable, string Status)
{
    public string DisplayLabel => $"{Code} — {Name} ({Status})";
}

public sealed record PromoV3CreatedDto(Guid PromotionId, Guid InitialVersionId, string Code, string Name);

public sealed record PromoV3BudgetDto(Guid Id, Guid PromotionId, decimal? MaxBudgetAmount, decimal ConsumedAmount, int? MaxRedemptions, int ConsumedRedemptions, int? PerCustomerLimit);

public sealed record LegacySyncResultDto(Guid PricingV3PriceListId, Guid PublishedVersionId, int SyncedItemCount);

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<IReadOnlyList<PricingV3PriceListSummaryDto>>> ListPricingV3PriceListSummariesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/price-lists", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<PricingV3PriceListSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                list.Add(new PricingV3PriceListSummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.TryGetProperty("legalEntityId", out var le) ? le.GetGuid() : Guid.Empty,
                    item.GetProperty("code").GetString() ?? string.Empty,
                    item.GetProperty("name").GetString() ?? string.Empty,
                    item.TryGetProperty("currencyCode", out var cur) ? cur.GetString() ?? "IDR" : "IDR",
                    item.TryGetProperty("status", out var st) ? st.ToString() : "Draft",
                    item.TryGetProperty("isTaxInclusive", out var ti) && ti.GetBoolean()));
            }
        }
        return ApiCallResult<IReadOnlyList<PricingV3PriceListSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<PricingV3CreatedDto>> CreatePricingV3PriceListAsync(
        Guid legalEntityId, string code, string name, string currencyCode = "IDR", bool isTaxInclusive = false, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/price-lists", new
        {
            legalEntityId,
            code = code.Trim().ToUpperInvariant(),
            name = name.Trim(),
            currencyCode = currencyCode.Trim().ToUpperInvariant(),
            isTaxInclusive
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var plId = res.Value.GetProperty("id").GetGuid();
        var verId = res.Value.GetProperty("initialVersion").GetProperty("id").GetGuid();
        return ApiCallResult<PricingV3CreatedDto>.Ok(new PricingV3CreatedDto(plId, verId, code.Trim().ToUpperInvariant(), name.Trim()));
    }

    public async Task<ApiCallResult<Guid>> CreatePricingV3DraftVersionAsync(Guid priceListId, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/price-lists/{priceListId}/versions", new { }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<Guid>> AddPricingV3LineAsync(Guid versionId, Guid productId, Guid uomId, decimal unitPrice, decimal minQty = 1m, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/price-lists/versions/{versionId}/lines", new
        {
            productId,
            uomId,
            unitPrice,
            minQty
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<Guid>> AssignPricingV3PriceListAsync(Guid priceListId, string scopeType, Guid? scopeId = null, int? priority = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/price-lists/{priceListId}/assignments", new
        {
            scopeType,
            scopeId,
            priority
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<Guid>> PublishPricingV3VersionAsync(Guid priceListId, Guid? versionId = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/price-lists/{priceListId}/publish", new { versionId }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    /// <summary>
    /// Explicit 1-Click MasterData -> Pricing Engine V3 Publish Bridge (ADR-034 O2C-OD-001).
    /// Resolves active items from legacy masterdata.price_lists and publishes them into a governed
    /// Pricing Engine V3 PUBLISHED version with a TENANT/BRANCH assignment.
    /// </summary>
    public async Task<ApiCallResult<LegacySyncResultDto>> SyncLegacyPriceListToV3Async(
        Guid legalEntityId,
        Guid? branchId,
        Guid legacyPriceListId,
        string code,
        string name,
        IReadOnlyList<ProductSummaryDto> products,
        Guid fallbackUomId,
        CancellationToken ct = default)
    {
        var resolvedLines = new List<(Guid ProductId, Guid UomId, decimal UnitPrice)>();
        foreach (var prod in products)
        {
            var uomId = prod.BaseUomId != Guid.Empty ? prod.BaseUomId : fallbackUomId;
            if (uomId == Guid.Empty) continue;
            var r = await HrSendAsync(HttpMethod.Get, $"/api/v1/masterdata/price-lists/{legacyPriceListId}/resolve?productId={prod.Id}&uomId={uomId}", null, ct);
            if (!r.IsSuccess) continue;
            if (r.Value.TryGetProperty("unitPrice", out var up))
            {
                decimal priceVal = up.ValueKind == JsonValueKind.Number
                    ? up.GetDecimal()
                    : (up.ValueKind == JsonValueKind.Object && up.TryGetProperty("amount", out var amt) && amt.ValueKind == JsonValueKind.Number ? amt.GetDecimal() : 0m);
                if (priceVal > 0m) resolvedLines.Add((prod.Id, uomId, priceVal));
            }
        }

        if (resolvedLines.Count == 0)
        {
            return new(false, null, new ApiProblem(400, "NO_LEGACY_PRICE_ITEMS",
                $"Daftar harga '{code}' belum memiliki item harga produk. Tambahkan minimal 1 harga produk terlebih dahulu.", string.Empty));
        }

        var normCode = code.Trim().ToUpperInvariant();
        var existingRes = await ListPricingV3PriceListSummariesAsync(ct);
        var existing = existingRes.IsSuccess ? existingRes.Value?.FirstOrDefault(p => string.Equals(p.Code, normCode, StringComparison.OrdinalIgnoreCase)) : null;

        Guid plId;
        Guid verId;
        if (existing is null)
        {
            var createRes = await CreatePricingV3PriceListAsync(legalEntityId, normCode, name, "IDR", false, ct);
            if (!createRes.IsSuccess || createRes.Value is null) return new(false, null, createRes.Problem);
            plId = createRes.Value.PriceListId;
            verId = createRes.Value.InitialVersionId;
        }
        else
        {
            plId = existing.Id;
            var newVerRes = await CreatePricingV3DraftVersionAsync(plId, ct);
            if (!newVerRes.IsSuccess) return new(false, null, newVerRes.Problem);
            verId = newVerRes.Value;
        }

        foreach (var (productId, uomId, unitPrice) in resolvedLines)
        {
            var addRes = await AddPricingV3LineAsync(verId, productId, uomId, unitPrice, 1m, ct);
            if (!addRes.IsSuccess) return new(false, null, addRes.Problem);
        }

        // Assign to BRANCH (if provided) and GENERAL so all channels/branches in this tenant resolve cleanly
        if (branchId.HasValue && branchId.Value != Guid.Empty)
        {
            await AssignPricingV3PriceListAsync(plId, "BRANCH", branchId.Value, 20, ct);
        }
        await AssignPricingV3PriceListAsync(plId, "GENERAL", null, 10, ct);

        var pubRes = await PublishPricingV3VersionAsync(plId, verId, ct);
        if (!pubRes.IsSuccess) return new(false, null, pubRes.Problem);

        return ApiCallResult<LegacySyncResultDto>.Ok(new LegacySyncResultDto(plId, pubRes.Value, resolvedLines.Count));
    }

    public async Task<ApiCallResult<IReadOnlyList<PromoCampaignSummaryDto>>> ListPromoCampaignSummariesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/campaigns", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<PromoCampaignSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                list.Add(new PromoCampaignSummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.GetProperty("code").GetString() ?? string.Empty,
                    item.GetProperty("name").GetString() ?? string.Empty,
                    item.TryGetProperty("status", out var st) ? st.ToString() : "Active"));
            }
        }
        return ApiCallResult<IReadOnlyList<PromoCampaignSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<PromoCampaignSummaryDto>> CreatePromoCampaignAsync(string code, string name, string? objective = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/campaigns", new
        {
            code = code.Trim().ToUpperInvariant(),
            name = name.Trim(),
            objective
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        return ApiCallResult<PromoCampaignSummaryDto>.Ok(new PromoCampaignSummaryDto(
            res.Value.GetProperty("id").GetGuid(),
            res.Value.GetProperty("code").GetString() ?? code.Trim().ToUpperInvariant(),
            res.Value.GetProperty("name").GetString() ?? name.Trim(),
            res.Value.TryGetProperty("status", out var st) ? st.ToString() : "Active"));
    }

    public async Task<ApiCallResult<IReadOnlyList<PromoV3SummaryDto>>> ListPromotionsV3Async(Guid? campaignId = null, CancellationToken ct = default)
    {
        var url = campaignId.HasValue ? $"/api/v1/promo-engine/promotions?campaignId={campaignId.Value}" : "/api/v1/promo-engine/promotions";
        var res = await HrSendAsync(HttpMethod.Get, url, null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<PromoV3SummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                list.Add(new PromoV3SummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.GetProperty("campaignId").GetGuid(),
                    item.GetProperty("code").GetString() ?? string.Empty,
                    item.GetProperty("name").GetString() ?? string.Empty,
                    item.TryGetProperty("promotionType", out var pt) ? pt.GetString() ?? "PERCENTAGE" : "PERCENTAGE",
                    item.TryGetProperty("priority", out var pr) ? pr.GetInt32() : 10,
                    item.TryGetProperty("isStackable", out var sk) && sk.GetBoolean(),
                    item.TryGetProperty("status", out var st) ? st.ToString() : "Draft"));
            }
        }
        return ApiCallResult<IReadOnlyList<PromoV3SummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<PromoV3CreatedDto>> CreatePromotionDraftV3Async(
        Guid campaignId, string code, string name, string promotionType = "PERCENTAGE", int priority = 10, bool isStackable = false, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/promo-engine/promotions", new
        {
            campaignId,
            code = code.Trim().ToUpperInvariant(),
            name = name.Trim(),
            promotionType,
            priority,
            isStackable
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var promoId = res.Value.GetProperty("id").GetGuid();
        var verId = res.Value.GetProperty("initialVersion").GetProperty("id").GetGuid();
        return ApiCallResult<PromoV3CreatedDto>.Ok(new PromoV3CreatedDto(promoId, verId, code.Trim().ToUpperInvariant(), name.Trim()));
    }

    public async Task<ApiCallResult<Guid>> AddPromoTargetV3Async(Guid versionId, string targetType, Guid? targetId = null, string? targetCode = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/promo-engine/versions/{versionId}/targets", new
        {
            targetType,
            targetId,
            targetCode,
            isExclusion = false
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<Guid>> AddPromoBenefitV3Async(
        Guid versionId, string benefitType, decimal? discountPercent = null, decimal? discountAmount = null,
        decimal? minQty = null, int? buyQty = null, int? freeQty = null, Guid? rewardProductId = null, Guid? rewardUomId = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/promo-engine/versions/{versionId}/benefits", new
        {
            benefitType,
            discountPercent,
            discountAmount,
            minQty,
            buyQty,
            freeQty,
            rewardProductId,
            rewardUomId
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<bool>> SubmitPromoVersionV3Async(Guid versionId, string? reason = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/promo-engine/versions/{versionId}/submit", new { reason }, ct);
        return res.IsSuccess ? ApiCallResult<bool>.Ok(true) : new(false, false, res.Problem);
    }

    public async Task<ApiCallResult<bool>> ReviewPromoVersionV3Async(Guid versionId, bool approve, string? reason = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/promo-engine/versions/{versionId}/review", new { approve, reason }, ct);
        return res.IsSuccess ? ApiCallResult<bool>.Ok(true) : new(false, false, res.Problem);
    }

    public async Task<ApiCallResult<bool>> PublishPromotionV3Async(Guid promotionId, Guid? versionId = null, bool isEmergency = false, string? emergencyReason = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/promo-engine/promotions/{promotionId}/publish", new { versionId, isEmergency, emergencyReason }, ct);
        return res.IsSuccess ? ApiCallResult<bool>.Ok(true) : new(false, false, res.Problem);
    }

    public async Task<ApiCallResult<PromoV3BudgetDto>> ConfigurePromoBudgetV3Async(Guid promotionId, decimal? maxBudgetAmount, int? maxRedemptions, int? perCustomerLimit, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/promo-engine/budgets", new
        {
            promotionId,
            maxBudgetAmount,
            maxRedemptions,
            perCustomerLimit
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        return ApiCallResult<PromoV3BudgetDto>.Ok(new PromoV3BudgetDto(
            res.Value.GetProperty("id").GetGuid(),
            res.Value.GetProperty("promotionId").GetGuid(),
            res.Value.TryGetProperty("maxBudgetAmount", out var mb) && mb.ValueKind == JsonValueKind.Number ? mb.GetDecimal() : null,
            res.Value.TryGetProperty("consumedAmount", out var ca) && ca.ValueKind == JsonValueKind.Number ? ca.GetDecimal() : 0m,
            res.Value.TryGetProperty("maxRedemptions", out var mr) && mr.ValueKind == JsonValueKind.Number ? mr.GetInt32() : null,
            res.Value.TryGetProperty("consumedRedemptions", out var cr) && cr.ValueKind == JsonValueKind.Number ? cr.GetInt32() : 0,
            res.Value.TryGetProperty("perCustomerLimit", out var pc) && pc.ValueKind == JsonValueKind.Number ? pc.GetInt32() : null));
    }
}
