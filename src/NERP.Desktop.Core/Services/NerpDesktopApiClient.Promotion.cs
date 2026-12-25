using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record PromoCampaignLookupDto(Guid Id, string Code, string Name, string Status)
{
    public string DisplayLabel => $"{Code} — {Name} ({Status})";
}

public sealed record PromoCartSimulateResultDto(
    string CurrencyCode,
    decimal GrossSubtotal,
    decimal TotalDiscount,
    decimal NetSubtotalBeforeTax,
    decimal TotalBonusQty);

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<IReadOnlyList<PromoCampaignLookupDto>>> ListPromoCampaignsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/campaigns", null, ct, suppressProblemBanner: true);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new PromoCampaignLookupDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.TryGetProperty("status", out var st) ? st.GetString() ?? "Active" : "Active")).ToList();
        return ApiCallResult<IReadOnlyList<PromoCampaignLookupDto>>.Ok(list);
    }

    public async Task<ApiCallResult<PromoCartSimulateResultDto>> SimulatePromoCartV3Async(
        Guid legalEntityId,
        Guid branchId,
        Guid productId,
        Guid uomId,
        decimal quantity,
        decimal unitPrice,
        string currencyCode = "IDR",
        CancellationToken ct = default)
    {
        var payload = new
        {
            legalEntityId,
            branchId,
            salesChannel = "DESKTOP",
            currencyCode,
            transactionAt = DateTimeOffset.UtcNow,
            lines = new[] { new { lineNo = 1, productId, uomId, quantity, unitPrice } }
        };
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/promo-engine/simulate-cart", payload, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var dto = new PromoCartSimulateResultDto(
            res.Value.GetProperty("currencyCode").GetString() ?? currencyCode,
            res.Value.GetProperty("grossSubtotal").GetDecimal(),
            res.Value.GetProperty("totalDiscount").GetDecimal(),
            res.Value.GetProperty("netSubtotalBeforeTax").GetDecimal(),
            res.Value.GetProperty("totalBonusQty").GetDecimal());
        return ApiCallResult<PromoCartSimulateResultDto>.Ok(dto);
    }
}
