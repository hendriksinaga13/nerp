using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record PricingV3PriceListDto(Guid Id, string Code, string Name, string CurrencyCode, string Status)
{
    public string DisplayLabel => $"{Code} — {Name} ({Status})";
}

public sealed record PricingV3SimulateResultDto(
    string CurrencyCode,
    decimal UnitPrice,
    decimal GrossAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal NetAmount,
    string SourceType);

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<IReadOnlyList<PricingV3PriceListDto>>> ListPricingV3PriceListsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/price-lists", null, ct, suppressProblemBanner: true);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new PricingV3PriceListDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.TryGetProperty("currencyCode", out var cc) ? cc.GetString() ?? "IDR" : "IDR",
            e.TryGetProperty("status", out var st) ? st.GetString() ?? "Draft" : "Draft")).ToList();
        return ApiCallResult<IReadOnlyList<PricingV3PriceListDto>>.Ok(list);
    }

    public async Task<ApiCallResult<PricingV3SimulateResultDto>> SimulatePricingV3Async(
        Guid legalEntityId,
        Guid branchId,
        Guid? customerId,
        Guid productId,
        Guid uomId,
        decimal quantity,
        string currencyCode = "IDR",
        CancellationToken ct = default)
    {
        var payload = new
        {
            legalEntityId,
            branchId,
            customerId,
            productId,
            uomId,
            quantity,
            currencyCode,
            transactionAt = DateTimeOffset.UtcNow,
            salesChannel = "DESKTOP"
        };
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/pricing/simulate", payload, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var price = res.Value.GetProperty("price");
        var source = res.Value.GetProperty("source");
        var dto = new PricingV3SimulateResultDto(
            price.GetProperty("currencyCode").GetString() ?? currencyCode,
            price.GetProperty("unitPrice").GetDecimal(),
            price.GetProperty("grossAmount").GetDecimal(),
            price.GetProperty("discountAmount").GetDecimal(),
            price.TryGetProperty("taxAmount", out var tx) ? tx.GetDecimal() : 0m,
            price.GetProperty("netAmount").GetDecimal(),
            source.GetProperty("sourceType").GetString() ?? "GENERAL");
        return ApiCallResult<PricingV3SimulateResultDto>.Ok(dto);
    }
}
