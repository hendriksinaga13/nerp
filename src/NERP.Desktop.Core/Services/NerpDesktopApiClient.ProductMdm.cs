using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record ProductTypeLookupDto(Guid Id, string Code, string Name, bool IsStocked, bool IsBundle)
{
    public string DisplayLabel => $"{Code} — {Name}";
}

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<IReadOnlyList<ProductTypeLookupDto>>> ListProductTypesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/products/types", null, ct, suppressProblemBanner: true);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new ProductTypeLookupDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "",
            e.TryGetProperty("isStocked", out var st) && st.GetBoolean(),
            e.TryGetProperty("isBundle", out var bd) && bd.GetBoolean())).ToList();
        return ApiCallResult<IReadOnlyList<ProductTypeLookupDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateProductTypeAsync(string code, string name, bool isStocked = true, bool isBundle = false, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/products/types", new { code, name, isStocked, isBundle }, ct);

    public async Task<ApiCallResult<IReadOnlyList<ProductSummaryDto>>> SearchProductsV3Async(string? search, int page = 1, int pageSize = 50, CancellationToken ct = default)
    {
        var qs = string.IsNullOrWhiteSpace(search)
            ? $"?page={page}&pageSize={pageSize}"
            : $"?search={Uri.EscapeDataString(search.Trim())}&page={page}&pageSize={pageSize}";
        var res = await HrSendAsync(HttpMethod.Get, $"/api/v1/products{qs}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.GetProperty("items").EnumerateArray().Select(p => new ProductSummaryDto(
            p.GetProperty("id").GetGuid(),
            p.GetProperty("sku").GetString() ?? "",
            p.GetProperty("name").GetString() ?? "",
            null,
            0m,
            p.TryGetProperty("version", out var v) ? v.GetInt64() : 0L)).ToList();
        return ApiCallResult<IReadOnlyList<ProductSummaryDto>>.Ok(list);
    }
}
