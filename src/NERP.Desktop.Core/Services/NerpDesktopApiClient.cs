using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record ApiProblem(int StatusCode, string Title, string Detail, string CorrelationId);

public sealed record ApiCallResult<T>(bool IsSuccess, T? Value, ApiProblem? Problem)
{
    public static ApiCallResult<T> Ok(T value) => new(true, value, null);
    public static ApiCallResult<T> Fail(int status, string title, string detail, string correlationId = "") =>
        new(false, default, new ApiProblem(status, title, detail, correlationId));
}

public sealed record AuthSessionDto(
    string AccessToken,
    string RefreshToken,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    string Username,
    IReadOnlyList<string> Permissions);

public sealed record MeProfileDto(
    Guid TenantId,
    Guid UserId,
    string Username,
    Guid DeviceId,
    IReadOnlyList<string> Permissions);

public sealed record ProductSummaryDto(
    Guid Id,
    string Sku,
    string Name,
    string? Barcode,
    decimal StandardPrice,
    long Version);

public sealed record TaxInvoiceDto(
    Guid Id,
    string NsfpNumber,
    string SourceInvoiceNumber,
    string BuyerName,
    string BuyerNpwp,
    decimal TaxBaseAmount,
    decimal DppNilaiLainAmount,
    decimal PpnRatePercent,
    decimal PpnAmount,
    decimal PphAmount,
    decimal TotalPayableAmount);

public sealed class NerpDesktopApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly ITokenStore _tokenStore;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private Uri? _baseUri;

    public NerpDesktopApiClient(HttpClient http, ITokenStore tokenStore)
    {
        _http = http;
        _tokenStore = tokenStore;
        _baseUri = http.BaseAddress;
    }

    public event EventHandler<ApiProblem>? ApiProblemOccurred;
    public event EventHandler? SessionExpiredReLoginRequired;

    public string BaseUrl
    {
        get => _baseUri?.ToString() ?? string.Empty;
        set
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
                _baseUri = uri;
        }
    }

    private Uri BuildUri(string relativePath) =>
        _baseUri is not null ? new Uri(_baseUri, relativePath) : new Uri(relativePath, UriKind.RelativeOrAbsolute);

    public async Task<ApiCallResult<string>> TestConnectionAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync(BuildUri("/ready"), ct);
            var corr = GetCorrelationId(resp);
            if (!resp.IsSuccessStatusCode)
                return ApiCallResult<string>.Fail((int)resp.StatusCode, "SERVER_NOT_READY", $"Readiness probe returned {(int)resp.StatusCode}.", corr);

            var body = await resp.Content.ReadAsStringAsync(ct);
            return ApiCallResult<string>.Ok(body);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            return ApiCallResult<string>.Fail(0, "CONNECTION_FAILED", ex.Message);
        }
    }

    public async Task<ApiCallResult<AuthSessionDto>> LoginAsync(
        string tenantCode,
        string username,
        string password,
        string deviceKey,
        string deviceName,
        CancellationToken ct = default)
    {
        using var resp = await _http.PostAsJsonAsync(BuildUri("/api/v1/auth/login"), new
        {
            tenantCode,
            username,
            password,
            deviceKey,
            deviceName
        }, ct);

        if (!resp.IsSuccessStatusCode)
        {
            var problem = await ReadProblemAsync(resp, ct);
            ApiProblemOccurred?.Invoke(this, problem);
            return new ApiCallResult<AuthSessionDto>(false, null, problem);
        }

        var json = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
        var accessToken = json.GetProperty("accessToken").GetString()!;
        var refreshToken = json.GetProperty("refreshToken").GetString()!;
        var tenantId = json.GetProperty("tenantId").GetGuid();
        var userId = json.GetProperty("userId").GetGuid();
        var deviceId = json.GetProperty("deviceId").GetGuid();
        var perms = json.TryGetProperty("permissions", out var pEl) && pEl.ValueKind == JsonValueKind.Array
            ? pEl.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(x => x.Length > 0).ToArray()
            : Array.Empty<string>();

        _tokenStore.Save(new StoredSessionTokens(accessToken, refreshToken, tenantId, userId, deviceId, username));

        if (perms.Length == 0)
        {
            var me = await GetMeAsync(ct);
            if (me.IsSuccess && me.Value is not null)
                perms = me.Value.Permissions.ToArray();
        }

        return ApiCallResult<AuthSessionDto>.Ok(new AuthSessionDto(accessToken, refreshToken, tenantId, userId, deviceId, username, perms));
    }

    public Task<ApiCallResult<MeProfileDto>> GetMeAsync(CancellationToken ct = default) =>
        SendAuthenticatedAsync<MeProfileDto>(HttpMethod.Get, "/api/v1/auth/me", null, ct);

    public async Task<ApiCallResult<IReadOnlyList<ProductSummaryDto>>> ListProductsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/masterdata/products", null, ct);
        if (!res.IsSuccess)
            return new ApiCallResult<IReadOnlyList<ProductSummaryDto>>(false, null, res.Problem);

        var items = new List<ProductSummaryDto>();
        var root = res.Value;
        var arr = root.ValueKind == JsonValueKind.Array
            ? root
            : (root.TryGetProperty("items", out var itemsProp) ? itemsProp : root);

        if (arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in arr.EnumerateArray())
            {
                items.Add(new ProductSummaryDto(
                    el.GetProperty("id").GetGuid(),
                    el.GetProperty("sku").GetString() ?? string.Empty,
                    el.GetProperty("name").GetString() ?? string.Empty,
                    el.TryGetProperty("barcode", out var bc) && bc.ValueKind == JsonValueKind.String ? bc.GetString() : null,
                    el.TryGetProperty("standardPrice", out var sp) && sp.ValueKind == JsonValueKind.Number ? sp.GetDecimal() : 0m,
                    el.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 1));
            }
        }

        return ApiCallResult<IReadOnlyList<ProductSummaryDto>>.Ok(items);
    }

    public Task<ApiCallResult<JsonElement>> CreateUomAsync(string code, string name, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/uoms", new { code, name }, ct);

    public Task<ApiCallResult<JsonElement>> CreateCategoryAsync(string code, string name, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/categories", new { code, name }, ct);

    public Task<ApiCallResult<JsonElement>> CreateBrandAsync(string code, string name, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/brands", new { code, name }, ct);

    public Task<ApiCallResult<JsonElement>> CreateProductAsync(
        string sku,
        string name,
        Guid baseUomId,
        Guid categoryId,
        Guid brandId,
        string? barcode,
        CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/products", new
        {
            sku,
            name,
            baseUomId,
            categoryId,
            brandId,
            primaryBarcode = barcode,
            trackLot = false,
            trackSerial = false,
            trackExpiry = false
        }, ct);

    public Task<ApiCallResult<JsonElement>> CreateTaxRuleAsync(
        string code,
        string name,
        int taxType,
        decimal ratePercent,
        decimal dppFactorNumerator,
        decimal dppFactorDenominator,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc,
        CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/tax/rules", new
        {
            code,
            name,
            taxType,
            ratePercent,
            dppFactorNumerator,
            dppFactorDenominator,
            effectiveFromUtc,
            effectiveToUtc
        }, ct);

    public Task<ApiCallResult<TaxInvoiceDto>> IssueFakturPajakAsync(
        string nsfpNumber,
        string sourceInvoiceNumber,
        string sellerNpwp,
        string buyerNpwp,
        string buyerName,
        decimal taxBaseAmount,
        DateTimeOffset transactionDateUtc,
        string? pphRuleCode,
        CancellationToken ct = default) =>
        SendAuthenticatedAsync<TaxInvoiceDto>(HttpMethod.Post, "/api/v1/tax/faktur-pajak", new
        {
            nsfpNumber,
            sourceInvoiceNumber,
            sellerNpwp,
            buyerNpwp,
            buyerName,
            taxBaseAmount,
            transactionDateUtc,
            pphRuleCode
        }, ct);

    public Task<ApiCallResult<string>> ExportCoretaxCsvAsync(CancellationToken ct = default) =>
        SendAuthenticatedTextAsync("/api/v1/tax/faktur-pajak/export/coretax.csv", ct);

    public Task<ApiCallResult<string>> ExportCoretaxXmlAsync(CancellationToken ct = default) =>
        SendAuthenticatedTextAsync("/api/v1/tax/faktur-pajak/export/coretax.xml", ct);

    public Task<ApiCallResult<JsonElement>> ReleaseCreditHoldAsync(Guid salesOrderId, string reason, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/sales/orders/{salesOrderId}/release-credit-hold", new { reason }, ct);

    public Task<ApiCallResult<JsonElement>> ReopenFiscalPeriodAsync(Guid periodId, string reason, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/finance/periods/{periodId}/reopen", new { reason }, ct);

    public async Task<ApiCallResult<T>> SendAuthenticatedAsync<T>(HttpMethod method, string path, object? payload, CancellationToken ct = default)
    {
        var resp = await SendWithRefreshRetryAsync(() => BuildRequest(method, path, payload), ct);
        using (resp)
        {
            if (!resp.IsSuccessStatusCode)
            {
                var problem = await ReadProblemAsync(resp, ct);
                ApiProblemOccurred?.Invoke(this, problem);
                return new ApiCallResult<T>(false, default, problem);
            }

            var value = await resp.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
            return ApiCallResult<T>.Ok(value!);
        }
    }

    private async Task<ApiCallResult<string>> SendAuthenticatedTextAsync(string path, CancellationToken ct)
    {
        var resp = await SendWithRefreshRetryAsync(() => BuildRequest(HttpMethod.Get, path, null), ct);
        using (resp)
        {
            if (!resp.IsSuccessStatusCode)
            {
                var problem = await ReadProblemAsync(resp, ct);
                ApiProblemOccurred?.Invoke(this, problem);
                return new ApiCallResult<string>(false, null, problem);
            }

            return ApiCallResult<string>.Ok(await resp.Content.ReadAsStringAsync(ct));
        }
    }

    private HttpRequestMessage BuildRequest(HttpMethod method, string path, object? payload)
    {
        var req = new HttpRequestMessage(method, BuildUri(path));
        var tokens = _tokenStore.Load();
        if (tokens is not null)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        if (payload is not null)
            req.Content = JsonContent.Create(payload);
        return req;
    }

    private async Task<HttpResponseMessage> SendWithRefreshRetryAsync(Func<HttpRequestMessage> requestFactory, CancellationToken ct)
    {
        var firstResp = await _http.SendAsync(requestFactory(), ct);
        if (firstResp.StatusCode != HttpStatusCode.Unauthorized)
            return firstResp;

        var refreshed = await TryRefreshTokenAsync(ct);
        if (!refreshed)
        {
            SessionExpiredReLoginRequired?.Invoke(this, EventArgs.Empty);
            return firstResp;
        }

        firstResp.Dispose();
        return await _http.SendAsync(requestFactory(), ct);
    }

    private async Task<bool> TryRefreshTokenAsync(CancellationToken ct)
    {
        await _refreshLock.WaitAsync(ct);
        try
        {
            var current = _tokenStore.Load();
            if (current is null || string.IsNullOrWhiteSpace(current.RefreshToken))
                return false;

            using var resp = await _http.PostAsJsonAsync(BuildUri("/api/v1/auth/refresh"), new { refreshToken = current.RefreshToken }, ct);
            if (!resp.IsSuccessStatusCode)
                return false;

            var json = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            var nextAccess = json.GetProperty("accessToken").GetString()!;
            var nextRefresh = json.GetProperty("refreshToken").GetString()!;
            _tokenStore.Save(current with { AccessToken = nextAccess, RefreshToken = nextRefresh });
            return true;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static async Task<ApiProblem> ReadProblemAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        var corr = GetCorrelationId(resp);
        try
        {
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            var title = body.TryGetProperty("title", out var t) ? t.GetString() ?? resp.ReasonPhrase ?? "Error" : resp.ReasonPhrase ?? "Error";
            var detail = body.TryGetProperty("detail", out var d) ? d.GetString() ?? string.Empty : string.Empty;
            var bodyCorr = body.TryGetProperty("correlationId", out var c) ? c.GetString() ?? corr : corr;
            return new ApiProblem((int)resp.StatusCode, title, detail, string.IsNullOrWhiteSpace(bodyCorr) ? corr : bodyCorr);
        }
        catch
        {
            return new ApiProblem((int)resp.StatusCode, resp.ReasonPhrase ?? "HTTP_ERROR", $"Request failed with status {(int)resp.StatusCode}.", corr);
        }
    }

    private static string GetCorrelationId(HttpResponseMessage resp) =>
        resp.Headers.TryGetValues("X-Correlation-Id", out var vals) ? vals.FirstOrDefault() ?? string.Empty : string.Empty;
}
