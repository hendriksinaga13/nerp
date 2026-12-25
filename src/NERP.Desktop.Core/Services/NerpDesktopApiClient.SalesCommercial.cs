using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record SalesCommercialEvalSummaryDto(
    Guid CartId,
    int CartRevision,
    string CurrencyCode,
    decimal GrossSubtotal,
    decimal TotalDiscount,
    decimal TaxableBase,
    decimal TotalTax,
    decimal NetPayable,
    decimal TotalBonusQty);

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<SalesCommercialEvalSummaryDto>> EvaluateSalesCartV3Async(
        Guid legalEntityId,
        Guid branchId,
        Guid? customerId,
        Guid productId,
        Guid uomId,
        decimal quantity,
        string currencyCode = "IDR",
        CancellationToken ct = default)
    {
        var cartRes = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/carts", new
        {
            legalEntityId,
            branchId,
            customerId,
            salesChannel = "DESKTOP",
            currencyCode
        }, ct);
        if (!cartRes.IsSuccess) return new(false, null, cartRes.Problem);
        var cartId = cartRes.Value.GetProperty("id").GetGuid();

        var lineRes = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/carts/{cartId}/lines", new
        {
            productId,
            uomId,
            quantity
        }, ct);
        if (!lineRes.IsSuccess) return new(false, null, lineRes.Problem);

        var evalRes = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/carts/{cartId}/evaluate", new { }, ct);
        if (!evalRes.IsSuccess) return new(false, null, evalRes.Problem);
        var e = evalRes.Value;
        return ApiCallResult<SalesCommercialEvalSummaryDto>.Ok(new SalesCommercialEvalSummaryDto(
            cartId,
            e.GetProperty("cartRevision").GetInt32(),
            e.GetProperty("currencyCode").GetString() ?? currencyCode,
            e.GetProperty("grossSubtotal").GetDecimal(),
            e.GetProperty("totalDiscount").GetDecimal(),
            e.GetProperty("taxableBase").GetDecimal(),
            e.GetProperty("totalTax").GetDecimal(),
            e.GetProperty("netPayable").GetDecimal(),
            e.GetProperty("totalBonusQty").GetDecimal()));
    }
}
