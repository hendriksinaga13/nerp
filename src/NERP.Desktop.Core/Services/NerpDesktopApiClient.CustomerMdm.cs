using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record CustomerMdmLookupDto(Guid Id, string Code, string Name)
{
    public string DisplayLabel => $"{Code} — {Name}";
}

public sealed record CustomerChangeRequestSummaryDto(Guid Id, string RequestType, string Status, string RequestedBy, string Reason);
public sealed record CustomerDuplicateDto(Guid CustomerId, string CustomerCode, string CustomerName, int Score, string MatchReason);

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<IReadOnlyList<CustomerMdmLookupDto>>> ListCustomerTypesAsync(CancellationToken ct = default)
        => await ListCustomerLookupAsync("/api/v1/customers/types", ct);

    public async Task<ApiCallResult<IReadOnlyList<CustomerMdmLookupDto>>> ListCustomerGroupsAsync(CancellationToken ct = default)
        => await ListCustomerLookupAsync("/api/v1/customers/groups", ct);

    public async Task<ApiCallResult<IReadOnlyList<CustomerMdmLookupDto>>> ListCustomerChannelsAsync(CancellationToken ct = default)
        => await ListCustomerLookupAsync("/api/v1/customers/channels", ct);

    public Task<ApiCallResult<JsonElement>> CreateCustomerTypeAsync(string code, string name, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/customers/types", new { code, name }, ct);

    public Task<ApiCallResult<JsonElement>> CreateCustomerGroupAsync(string code, string name, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/customers/groups", new { code, name }, ct);

    public Task<ApiCallResult<JsonElement>> CreateCustomerChannelAsync(string code, string name, CancellationToken ct = default)
        => HrSendAsync(HttpMethod.Post, "/api/v1/customers/channels", new { code, name }, ct);

    public async Task<ApiCallResult<IReadOnlyList<CustomerSummaryDto>>> SearchCustomersV3Async(string? search, int page = 1, int pageSize = 50, CancellationToken ct = default)
    {
        var qs = string.IsNullOrWhiteSpace(search)
            ? $"?page={page}&pageSize={pageSize}"
            : $"?search={Uri.EscapeDataString(search.Trim())}&page={page}&pageSize={pageSize}";
        var res = await HrSendAsync(HttpMethod.Get, $"/api/v1/customers{qs}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var items = res.Value.GetProperty("items").EnumerateArray().Select(c =>
        {
            var credit = c.TryGetProperty("creditLimit", out var cl) ? cl : default;
            var amt = credit.ValueKind == JsonValueKind.Object && credit.TryGetProperty("amount", out var a) ? a.GetDecimal() : 0m;
            var cur = credit.ValueKind == JsonValueKind.Object && credit.TryGetProperty("currencyCode", out var cc) ? cc.GetString() ?? "IDR" : "IDR";
            return new CustomerSummaryDto(
                c.GetProperty("id").GetGuid(),
                c.GetProperty("code").GetString() ?? "",
                c.GetProperty("name").GetString() ?? "",
                amt, cur,
                c.TryGetProperty("paymentTermsDays", out var pt) ? pt.GetInt32() : 0);
        }).ToList();
        return ApiCallResult<IReadOnlyList<CustomerSummaryDto>>.Ok(items);
    }

    public async Task<ApiCallResult<IReadOnlyList<CustomerChangeRequestSummaryDto>>> ListCustomerChangeRequestsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/customers/change-requests", null, ct, suppressProblemBanner: true);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new CustomerChangeRequestSummaryDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("requestType").GetString() ?? "",
            e.GetProperty("status").GetString() ?? "",
            e.GetProperty("requestedBy").GetString() ?? "",
            e.GetProperty("reason").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<CustomerChangeRequestSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<IReadOnlyList<CustomerDuplicateDto>>> CheckCustomerDuplicatesAsync(string? customerName, string? primaryPhone, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/customers/duplicate-check", new { customerName, primaryPhone }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new CustomerDuplicateDto(
            e.GetProperty("customerId").GetGuid(),
            e.GetProperty("customerCode").GetString() ?? "",
            e.GetProperty("customerName").GetString() ?? "",
            e.GetProperty("score").GetInt32(),
            e.GetProperty("matchReason").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<CustomerDuplicateDto>>.Ok(list);
    }

    private async Task<ApiCallResult<IReadOnlyList<CustomerMdmLookupDto>>> ListCustomerLookupAsync(string path, CancellationToken ct)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct, suppressProblemBanner: true);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new CustomerMdmLookupDto(
            e.GetProperty("id").GetGuid(),
            e.GetProperty("code").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<CustomerMdmLookupDto>>.Ok(list);
    }
}
