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
    IReadOnlyList<string> Permissions,
    bool MustChangePassword = false);

public sealed record ProductSummaryDto(
    Guid Id,
    string Sku,
    string Name,
    string? Barcode,
    decimal StandardPrice,
    long Version,
    Guid BaseUomId = default);

public sealed record CustomerSummaryDto(
    Guid Id,
    string Code,
    string Name,
    decimal CreditLimitAmount,
    string CurrencyCode,
    int PaymentTermsDays)
{
    public string DisplayLabel => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} — {Name}";
}

public sealed record SupplierSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string CurrencyCode,
    int PaymentTermsDays)
{
    public string DisplayLabel => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} — {Name}";
}

public sealed record TaxRuleDto(
    Guid Id,
    string Code,
    string Name,
    string TaxType,
    decimal RatePercent,
    decimal DppFactorNumerator,
    decimal DppFactorDenominator,
    DateTimeOffset EffectiveFromUtc,
    bool IsActive)
{
    public string DisplayLabel => $"{Code} — {Name} ({RatePercent:0.##}%)";
}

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

public sealed record InventoryBalanceDto(
    Guid WarehouseId,
    Guid ProductId,
    string? LotNo,
    decimal OnHandQty,
    decimal ReservedQty,
    decimal AvailableQty,
    decimal AverageUnitCost,
    string WarehouseLabel = "",
    string ProductLabel = "")
{
    public string WarehouseDisplay => string.IsNullOrWhiteSpace(WarehouseLabel) ? WarehouseId.ToString("N")[..8].ToUpperInvariant() : WarehouseLabel;
    public string ProductDisplay => string.IsNullOrWhiteSpace(ProductLabel) ? ProductId.ToString("N")[..8].ToUpperInvariant() : ProductLabel;
}

public sealed record PurchaseOrderSummaryDto(
    Guid Id,
    string DocNumber,
    Guid SupplierId,
    string CurrencyCode,
    decimal TotalAmount,
    string Status,
    string SupplierLabel = "")
{
    public string SupplierDisplay => string.IsNullOrWhiteSpace(SupplierLabel) ? SupplierId.ToString("N")[..8].ToUpperInvariant() : SupplierLabel;
}

public sealed record SalesOrderSummaryDto(
    Guid Id,
    string DocNumber,
    Guid CustomerId,
    string CurrencyCode,
    decimal TotalAmount,
    string Status,
    string CustomerLabel = "")
{
    public string CustomerDisplay => string.IsNullOrWhiteSpace(CustomerLabel) ? CustomerId.ToString("N")[..8].ToUpperInvariant() : CustomerLabel;
}

public sealed record TrialBalanceRowDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal TotalDebit,
    decimal TotalCredit);

public sealed record TrialBalanceReportDto(
    decimal TotalDebit,
    decimal TotalCredit,
    bool IsBalanced,
    IReadOnlyList<TrialBalanceRowDto> Lines);

public sealed record FiscalPeriodDto(
    Guid Id,
    Guid LegalEntityId,
    string Code,
    DateTimeOffset StartDateUtc,
    DateTimeOffset EndDateUtc,
    string Status)
{
    public string DisplayLabel => $"{Code} ({Status})";
}

public sealed record LookupItemDto(Guid Id, string Code, string Name)
{
    public string DisplayLabel => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} — {Name}";
}

public sealed record ServerInfoDto(
    string Product,
    string Version,
    IReadOnlyList<string> Modules,
    string PersistenceMode = "Unknown",
    bool IsPersistentDatabase = false);

public sealed record SfaConflictDto(
    Guid Id,
    Guid DeviceId,
    string EntityType,
    string Reason,
    string Status);

public sealed record BiAgingBucketInput(
    decimal Bucket0To30,
    decimal Bucket31To60,
    decimal Bucket61To90,
    decimal BucketOver90);

public sealed record ExecutiveKpiSnapshotDto(
    decimal SalesRevenue,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal GrossMarginPercent,
    string ReportCode,
    string ContentSha256);

public sealed record BiReportLineageDto(
    Guid Id,
    string ReportCode,
    string ScopeSummary,
    string ContentSha256,
    int SourceRowCount,
    DateTimeOffset GeneratedAtUtc);

public sealed record WmsBinDto(
    Guid Id,
    Guid WarehouseId,
    string ZoneCode,
    string BinCode,
    string BinType,
    bool IsActive)
{
    public string DisplayLabel => $"{ZoneCode}/{BinCode} ({BinType})";
}

public sealed record WmsPutawayTaskDto(
    Guid Id,
    Guid WarehouseId,
    Guid TargetBinId,
    string TargetBinCode,
    Guid ProductId,
    string LotNo,
    decimal Qty,
    string Status);

public sealed record WmsPickTaskDto(
    Guid Id,
    Guid WarehouseId,
    string SourceDocId,
    Guid ProductId,
    decimal RequestedQty,
    string Status,
    IReadOnlyList<string> AllocatedBinCodes)
{
    public string AllocatedSummary => AllocatedBinCodes.Count == 0 ? "-" : string.Join(", ", AllocatedBinCodes);
}

public sealed record WmsBinStockDto(
    Guid BinId,
    string BinCode,
    Guid ProductId,
    string LotNo,
    DateOnly? ExpiryDate,
    decimal QtyOnHand);

public sealed record DistributionVehicleDto(
    Guid Id,
    string PlateNumber,
    string VehicleType,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    bool IsActive)
{
    public string DisplayLabel => $"{PlateNumber} — {VehicleType} ({MaxWeightKg:N0}kg / {MaxVolumeM3:0.##}m³)";
}

public sealed record DistributionRouteDto(
    Guid Id,
    string Code,
    string Name,
    string? TerritoryCode,
    bool IsActive)
{
    public string DisplayLabel => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} — {Name}";
}

public sealed record DistributionManifestDto(
    Guid Id,
    Guid WarehouseId,
    Guid VehicleId,
    Guid RouteId,
    string ManifestNumber,
    string DriverName,
    decimal TotalWeightKg,
    decimal TotalVolumeM3,
    string Status,
    int StopCount,
    Guid FirstDeliveryOrderId,
    DateTimeOffset DispatchedAtUtc);

public sealed record IamUserDto(
    Guid Id,
    string Username,
    string Email,
    bool IsActive,
    bool MustChangePassword,
    DateTimeOffset CreatedAtUtc);

public sealed record IamDeviceDto(
    Guid Id,
    Guid UserId,
    string DeviceKey,
    string DeviceName,
    bool IsRevoked,
    string? RevokedReason,
    DateTimeOffset LastSeenUtc)
{
    public string StatusLabel => IsRevoked ? $"Revoked ({RevokedReason})" : "Active";
}

public sealed record AuditLogRowDto(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    string Action,
    string EntityType,
    string EntityId,
    string Reason,
    string CorrelationId,
    string AfterJson);

public sealed record DiagnosticCheckRowDto(
    string Code,
    string Category,
    string Severity,
    string Status,
    string Summary,
    string Recommendation);

public sealed record SystemDiagnosticsDto(
    string Service,
    string Version,
    string Environment,
    string PersistenceMode,
    bool IsPersistentDatabase,
    string OverallStatus,
    DateTimeOffset CheckedAtUtc,
    int LegalEntityCount,
    int BranchCount,
    int WarehouseCount,
    int RecentAuditLogCount,
    int OpenSfaConflictCount,
    IReadOnlyList<DiagnosticCheckRowDto> Checks);

public sealed partial class NerpDesktopApiClient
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

    public async Task<ApiCallResult<bool>> GetSetupStatusAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync(BuildUri("/api/v1/setup/status"), ct);
            if (!resp.IsSuccessStatusCode)
                return new ApiCallResult<bool>(false, false, await ReadProblemAsync(resp, ct));

            var root = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            return ApiCallResult<bool>.Ok(root.TryGetProperty("isInitialized", out var init) && init.GetBoolean());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return ApiCallResult<bool>.Fail(0, "SETUP_STATUS_FAILED", ex.Message);
        }
    }

    public async Task<ApiCallResult<JsonElement>> CompleteFirstRunSetupAsync(
        string companyCode,
        string companyName,
        string adminUsername,
        string adminEmail,
        string adminPassword,
        CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.PostAsJsonAsync(BuildUri("/api/v1/setup/bootstrap"), new
            {
                companyCode,
                companyName,
                adminUsername,
                adminEmail,
                adminPassword
            }, ct);

            if (!resp.IsSuccessStatusCode)
            {
                var prob = await ReadProblemAsync(resp, ct);
                ApiProblemOccurred?.Invoke(this, prob);
                return new ApiCallResult<JsonElement>(false, default, prob);
            }

            var json = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            return ApiCallResult<JsonElement>.Ok(json);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            var prob = new ApiProblem(0, "SETUP_REQUEST_FAILED", ex.Message, string.Empty);
            ApiProblemOccurred?.Invoke(this, prob);
            return new ApiCallResult<JsonElement>(false, default, prob);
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
        try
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
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            var problem = new ApiProblem(0, "LOGIN_CONNECTION_FAILED", ex.Message, string.Empty);
            ApiProblemOccurred?.Invoke(this, problem);
            return new ApiCallResult<AuthSessionDto>(false, null, problem);
        }
    }

    public Task<ApiCallResult<MeProfileDto>> GetMeAsync(CancellationToken ct = default, bool suppressProblemBanner = false) =>
        SendAuthenticatedAsync<MeProfileDto>(HttpMethod.Get, "/api/v1/auth/me", null, ct, suppressProblemBanner);

    public Task<ApiCallResult<JsonElement>> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword, newPassword }, ct);

    // --- Master Data ---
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
                var baseUomId = el.TryGetProperty("baseUomId", out var bu) && bu.ValueKind == JsonValueKind.String && Guid.TryParse(bu.GetString(), out var parsedUom)
                    ? parsedUom
                    : Guid.Empty;

                items.Add(new ProductSummaryDto(
                    el.GetProperty("id").GetGuid(),
                    el.GetProperty("sku").GetString() ?? string.Empty,
                    el.GetProperty("name").GetString() ?? string.Empty,
                    el.TryGetProperty("barcode", out var bc) && bc.ValueKind == JsonValueKind.String ? bc.GetString() : null,
                    el.TryGetProperty("standardPrice", out var sp) && sp.ValueKind == JsonValueKind.Number ? sp.GetDecimal() : 0m,
                    el.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0L,
                    baseUomId));
            }
        }

        return ApiCallResult<IReadOnlyList<ProductSummaryDto>>.Ok(items);
    }

    public async Task<ApiCallResult<IReadOnlyList<CustomerSummaryDto>>> ListCustomersDetailedAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/masterdata/customers", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<CustomerSummaryDto>>(false, null, res.Problem);

        var items = new List<CustomerSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                decimal creditAmt = 0m;
                string currency = "IDR";
                if (el.TryGetProperty("creditLimit", out var cl))
                {
                    if (cl.ValueKind == JsonValueKind.Object)
                    {
                        if (cl.TryGetProperty("amount", out var a) && a.ValueKind == JsonValueKind.Number) creditAmt = a.GetDecimal();
                        if (cl.TryGetProperty("currencyCode", out var c) && c.ValueKind == JsonValueKind.String) currency = c.GetString() ?? "IDR";
                    }
                    else if (cl.ValueKind == JsonValueKind.Number)
                    {
                        creditAmt = cl.GetDecimal();
                    }
                }

                items.Add(new CustomerSummaryDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("code", out var cd) ? cd.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("name", out var nm) ? nm.GetString() ?? string.Empty : string.Empty,
                    creditAmt,
                    currency,
                    el.TryGetProperty("paymentTermsDays", out var pt) && pt.ValueKind == JsonValueKind.Number ? pt.GetInt32() : 0));
            }
        }
        return ApiCallResult<IReadOnlyList<CustomerSummaryDto>>.Ok(items);
    }

    public async Task<ApiCallResult<IReadOnlyList<SupplierSummaryDto>>> ListSuppliersDetailedAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/masterdata/suppliers", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<SupplierSummaryDto>>(false, null, res.Problem);

        var items = new List<SupplierSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                items.Add(new SupplierSummaryDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("code", out var cd) ? cd.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("name", out var nm) ? nm.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("currencyCode", out var cc) ? cc.GetString() ?? "IDR" : "IDR",
                    el.TryGetProperty("paymentTermsDays", out var pt) && pt.ValueKind == JsonValueKind.Number ? pt.GetInt32() : 0));
            }
        }
        return ApiCallResult<IReadOnlyList<SupplierSummaryDto>>.Ok(items);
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
            categoryId,
            brandId,
            baseUomId,
            trackingMode = 0,
            taxClassCode = "STANDARD",
            barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim()
        }, ct);

    public Task<ApiCallResult<JsonElement>> CreateCustomerAsync(
        string code, string name, decimal creditLimit, int paymentTermsDays, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/customers", new
        {
            code,
            name,
            taxId = (string?)null,
            territoryCode = (string?)null,
            creditLimitAmount = creditLimit,
            currencyCode = "IDR",
            paymentTermsDays
        }, ct);

    public Task<ApiCallResult<JsonElement>> CreateSupplierAsync(
        string code, string name, int paymentTermsDays, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/suppliers", new
        {
            code,
            name,
            taxId = (string?)null,
            currencyCode = "IDR",
            paymentTermsDays
        }, ct);

    public Task<ApiCallResult<JsonElement>> CreatePriceListAsync(
        string code, string name, string currencyCode = "IDR", bool isDefault = true, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/price-lists", new
        {
            code,
            name,
            currencyCode,
            isDefault
        }, ct);

    public Task<ApiCallResult<JsonElement>> AddPriceListItemAsync(
        Guid priceListId, Guid productId, decimal unitPrice, CancellationToken ct = default, Guid? uomId = null) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/masterdata/price-lists/{priceListId}/items", new
        {
            productId,
            uomId = uomId ?? Guid.Empty,
            unitPrice,
            validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
            validToUtc = DateTimeOffset.UtcNow.AddYears(5)
        }, ct);

    // --- Indonesia Tax & Coretax ---
    public async Task<ApiCallResult<IReadOnlyList<TaxRuleDto>>> ListTaxRulesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/tax/rules", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<TaxRuleDto>>(false, null, res.Problem);

        var items = new List<TaxRuleDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                items.Add(new TaxRuleDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("code", out var cd) ? cd.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("name", out var nm) ? nm.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("taxType", out var tt) ? MapTaxRuleType(tt) : "PpnStandard",
                    el.TryGetProperty("ratePercent", out var rp) ? rp.GetDecimal() : 0m,
                    el.TryGetProperty("dppFactorNumerator", out var dn) ? dn.GetDecimal() : 1m,
                    el.TryGetProperty("dppFactorDenominator", out var dd) ? dd.GetDecimal() : 1m,
                    el.TryGetProperty("effectiveFromUtc", out var ef) ? ef.GetDateTimeOffset() : DateTimeOffset.UtcNow,
                    !el.TryGetProperty("isActive", out var act) || act.GetBoolean()));
            }
        }
        return ApiCallResult<IReadOnlyList<TaxRuleDto>>.Ok(items);
    }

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

    public async Task<ApiCallResult<IReadOnlyList<TaxInvoiceDto>>> ListTaxInvoicesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<IReadOnlyList<TaxInvoiceDto>>(HttpMethod.Get, "/api/v1/tax/faktur-pajak", null, ct);
        return res;
    }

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

    // --- Sales O2C & Approvals ---
    public Task<ApiCallResult<JsonElement>> ApproveSalesDiscountAsync(Guid salesOrderId, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/sales/orders/{salesOrderId}/approve-discount", new { }, ct);

    public Task<ApiCallResult<JsonElement>> ReleaseCreditHoldAsync(Guid salesOrderId, string reason, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/sales/orders/{salesOrderId}/release-credit-hold", new { reason }, ct);

    public Task<ApiCallResult<JsonElement>> ReopenFiscalPeriodAsync(Guid periodId, string reason, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/finance/periods/{periodId}/reopen", new { reason }, ct);

    // --- Inventory ---
    public Task<ApiCallResult<JsonElement>> PostInventoryReceiptAsync(
        Guid warehouseId, Guid productId, decimal qty, decimal unitCost, string currencyCode = "IDR", string? idempotencyKey = null, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/inventory/receipts", new
        {
            warehouseId,
            productId,
            qty,
            unitCost,
            currencyCode,
            sourceDocType = "WPF_RECEIPT",
            sourceDocId = $"RCV-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
            idempotencyKey = idempotencyKey ?? Guid.NewGuid().ToString("N")
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<InventoryBalanceDto>>> ListInventoryBalancesAsync(Guid? warehouseId = null, Guid? productId = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (warehouseId.HasValue) qs.Add($"warehouseId={warehouseId.Value}");
        if (productId.HasValue) qs.Add($"productId={productId.Value}");
        var path = qs.Count > 0 ? "/api/v1/inventory/balances?" + string.Join('&', qs) : "/api/v1/inventory/balances";

        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<InventoryBalanceDto>>(false, null, res.Problem);

        var items = new List<InventoryBalanceDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                decimal avgCost = 0m;
                if (el.TryGetProperty("avgUnitCost", out var c1) && c1.ValueKind == JsonValueKind.Number)
                    avgCost = c1.GetDecimal();
                else if (el.TryGetProperty("averageUnitCost", out var c2) && c2.ValueKind == JsonValueKind.Number)
                    avgCost = c2.GetDecimal();

                items.Add(new InventoryBalanceDto(
                    el.GetProperty("warehouseId").GetGuid(),
                    el.GetProperty("productId").GetGuid(),
                    el.TryGetProperty("lotNo", out var lot) && lot.ValueKind == JsonValueKind.String ? lot.GetString() : null,
                    el.GetProperty("onHandQty").GetDecimal(),
                    el.TryGetProperty("reservedQty", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetDecimal() : 0m,
                    el.TryGetProperty("availableQty", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetDecimal() : el.GetProperty("onHandQty").GetDecimal(),
                    avgCost));
            }
        }
        return ApiCallResult<IReadOnlyList<InventoryBalanceDto>>.Ok(items);
    }

    // --- Procurement ---
    public Task<ApiCallResult<JsonElement>> CreatePurchaseOrderAsync(
        Guid legalEntityId, Guid branchId, Guid warehouseId, Guid supplierId, Guid productId, decimal qty, decimal unitPrice, string currencyCode = "IDR", CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/procurement/purchase-orders", new
        {
            legalEntityId,
            branchId,
            warehouseId,
            supplierId,
            requisitionId = (Guid?)null,
            currencyCode,
            exchangeRate = 1m,
            lines = new[] { new { productId, orderedQty = qty, unitPrice } }
        }, ct);

    public Task<ApiCallResult<JsonElement>> ApprovePurchaseOrderAsync(Guid poId, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/procurement/purchase-orders/{poId}/approve", new { }, ct);

    public async Task<ApiCallResult<IReadOnlyList<PurchaseOrderSummaryDto>>> ListPurchaseOrdersAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/procurement/purchase-orders", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<PurchaseOrderSummaryDto>>(false, null, res.Problem);

        var list = new List<PurchaseOrderSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new PurchaseOrderSummaryDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("docNumber", out var dn) ? dn.GetString() ?? "" : "",
                    el.GetProperty("supplierId").GetGuid(),
                    el.TryGetProperty("currencyCode", out var cc) ? cc.GetString() ?? "IDR" : "IDR",
                    el.TryGetProperty("totalAmount", out var ta) ? ta.GetDecimal() : 0m,
                    el.TryGetProperty("status", out var st) ? MapPurchaseOrderStatus(st) : ""));
            }
        }
        return ApiCallResult<IReadOnlyList<PurchaseOrderSummaryDto>>.Ok(list);
    }

    // --- Sales O2C ---
    public Task<ApiCallResult<JsonElement>> CreateSalesOrderAsync(
        Guid legalEntityId, Guid branchId, Guid warehouseId, Guid customerId, Guid priceListId, Guid productId, decimal qty, decimal discountPercent = 0m, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/sales/orders", new
        {
            legalEntityId,
            branchId,
            warehouseId,
            customerId,
            priceListId,
            taxRateOverride = (decimal?)null,
            lines = new[] { new { productId, qty, discountPercent } }
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<SalesOrderSummaryDto>>> ListSalesOrdersAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/sales/orders", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<SalesOrderSummaryDto>>(false, null, res.Problem);

        var list = new List<SalesOrderSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new SalesOrderSummaryDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("docNumber", out var dn) ? dn.GetString() ?? "" : "",
                    el.GetProperty("customerId").GetGuid(),
                    el.TryGetProperty("currencyCode", out var cc) ? cc.GetString() ?? "IDR" : "IDR",
                    el.TryGetProperty("totalAmount", out var ta) ? ta.GetDecimal() : 0m,
                    el.TryGetProperty("status", out var st) ? MapSalesOrderStatus(st) : ""));
            }
        }
        return ApiCallResult<IReadOnlyList<SalesOrderSummaryDto>>.Ok(list);
    }

    // --- Finance GL ---
    public Task<ApiCallResult<JsonElement>> PostJournalAsync(
        Guid legalEntityId, DateTimeOffset postingDateUtc, string description, Guid debitAccountId, Guid creditAccountId, decimal amount, string currencyCode = "IDR", CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/finance/journals", new
        {
            legalEntityId,
            postingDateUtc,
            currencyCode,
            description,
            sourceDocType = "WPF_JV",
            sourceDocId = $"JV-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
            lines = new object[]
            {
                new { accountId = debitAccountId, debitAmount = amount, creditAmount = 0m, memo = description },
                new { accountId = creditAccountId, debitAmount = 0m, creditAmount = amount, memo = description }
            },
            idempotencyKey = Guid.NewGuid().ToString("N")
        }, ct);

    public async Task<ApiCallResult<TrialBalanceReportDto>> GetTrialBalanceAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, $"/api/v1/finance/reports/trial-balance?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<TrialBalanceReportDto>(false, null, res.Problem);

        var root = res.Value;
        var rows = new List<TrialBalanceRowDto>();
        if (root.TryGetProperty("lines", out var linesEl) && linesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in linesEl.EnumerateArray())
            {
                rows.Add(new TrialBalanceRowDto(
                    el.GetProperty("accountId").GetGuid(),
                    el.GetProperty("accountCode").GetString() ?? "",
                    el.GetProperty("accountName").GetString() ?? "",
                    el.GetProperty("totalDebit").GetDecimal(),
                    el.GetProperty("totalCredit").GetDecimal()));
            }
        }

        return ApiCallResult<TrialBalanceReportDto>.Ok(new TrialBalanceReportDto(
            root.GetProperty("totalDebit").GetDecimal(),
            root.GetProperty("totalCredit").GetDecimal(),
            root.GetProperty("isBalanced").GetBoolean(),
            rows));
    }

    public async Task<ApiCallResult<IReadOnlyList<FiscalPeriodDto>>> ListFiscalPeriodsAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, $"/api/v1/finance/periods?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<FiscalPeriodDto>>(false, null, res.Problem);

        var items = new List<FiscalPeriodDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                items.Add(new FiscalPeriodDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("legalEntityId", out var le) ? le.GetGuid() : legalEntityId,
                    el.TryGetProperty("code", out var cd) ? cd.GetString() ?? "" : "",
                    el.TryGetProperty("startDateUtc", out var sd) ? sd.GetDateTimeOffset() : DateTimeOffset.MinValue,
                    el.TryGetProperty("endDateUtc", out var ed) ? ed.GetDateTimeOffset() : DateTimeOffset.MinValue,
                    el.TryGetProperty("status", out var st) ? MapPeriodStatus(st) : "Open"));
            }
        }
        return ApiCallResult<IReadOnlyList<FiscalPeriodDto>>.Ok(items);
    }

    // --- WMS ---
    public async Task<ApiCallResult<IReadOnlyList<WmsBinDto>>> ListWmsBinsAsync(Guid? warehouseId = null, CancellationToken ct = default)
    {
        var path = warehouseId.HasValue && warehouseId.Value != Guid.Empty
            ? $"/api/v1/wms/bins?warehouseId={warehouseId.Value}"
            : "/api/v1/wms/bins";
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<WmsBinDto>>(false, null, res.Problem);

        var list = new List<WmsBinDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new WmsBinDto(
                    el.GetProperty("id").GetGuid(),
                    el.GetProperty("warehouseId").GetGuid(),
                    el.TryGetProperty("zoneCode", out var z) ? z.GetString() ?? "" : "",
                    el.TryGetProperty("binCode", out var b) ? b.GetString() ?? "" : "",
                    el.TryGetProperty("binType", out var bt) ? MapBinType(bt) : "Storage",
                    !el.TryGetProperty("isActive", out var act) || act.GetBoolean()));
            }
        }
        return ApiCallResult<IReadOnlyList<WmsBinDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateWmsBinAsync(Guid warehouseId, string zoneCode, string binCode, int binType = 1, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/wms/bins", new { warehouseId, zoneCode, binCode, binType }, ct);

    public async Task<ApiCallResult<IReadOnlyList<WmsPutawayTaskDto>>> ListWmsPutawayTasksAsync(Guid? warehouseId = null, CancellationToken ct = default)
    {
        var path = warehouseId.HasValue && warehouseId.Value != Guid.Empty
            ? $"/api/v1/wms/putaway?warehouseId={warehouseId.Value}"
            : "/api/v1/wms/putaway";
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<WmsPutawayTaskDto>>(false, null, res.Problem);

        var list = new List<WmsPutawayTaskDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new WmsPutawayTaskDto(
                    el.GetProperty("id").GetGuid(),
                    el.GetProperty("warehouseId").GetGuid(),
                    el.GetProperty("targetBinId").GetGuid(),
                    el.TryGetProperty("targetBinCode", out var bc) ? bc.GetString() ?? "" : "",
                    el.GetProperty("productId").GetGuid(),
                    el.TryGetProperty("lotNo", out var lt) ? lt.GetString() ?? "" : "",
                    el.TryGetProperty("qty", out var q) ? q.GetDecimal() : 0m,
                    el.TryGetProperty("status", out var st) ? MapWmsTaskStatus(st) : "Open"));
            }
        }
        return ApiCallResult<IReadOnlyList<WmsPutawayTaskDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateWmsPutawayAsync(Guid warehouseId, Guid targetBinId, Guid productId, string? lotNo, DateOnly? expiryDate, decimal qty, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/wms/putaway", new { warehouseId, targetBinId, productId, lotNo, expiryDate, qty }, ct);

    public Task<ApiCallResult<JsonElement>> ConfirmWmsPutawayAsync(Guid taskId, string scannedBinCode, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/wms/putaway/{taskId}/confirm", new { scannedBinCode }, ct);

    public async Task<ApiCallResult<IReadOnlyList<WmsPickTaskDto>>> ListWmsPickTasksAsync(Guid? warehouseId = null, CancellationToken ct = default)
    {
        var path = warehouseId.HasValue && warehouseId.Value != Guid.Empty
            ? $"/api/v1/wms/picks?warehouseId={warehouseId.Value}"
            : "/api/v1/wms/picks";
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<WmsPickTaskDto>>(false, null, res.Problem);

        var list = new List<WmsPickTaskDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                var binCodes = new List<string>();
                if (el.TryGetProperty("allocations", out var allocs) && allocs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in allocs.EnumerateArray())
                    {
                        var bc = a.TryGetProperty("binCode", out var bcEl) ? bcEl.GetString() ?? "" : "";
                        var lot = a.TryGetProperty("lotNo", out var ltEl) ? ltEl.GetString() ?? "" : "";
                        if (!string.IsNullOrWhiteSpace(bc))
                            binCodes.Add(string.IsNullOrWhiteSpace(lot) ? bc : $"{bc}|{lot}");
                    }
                }

                list.Add(new WmsPickTaskDto(
                    el.GetProperty("id").GetGuid(),
                    el.GetProperty("warehouseId").GetGuid(),
                    el.TryGetProperty("sourceDocId", out var sd) ? sd.GetString() ?? "" : "",
                    el.GetProperty("productId").GetGuid(),
                    el.TryGetProperty("requestedQty", out var rq) ? rq.GetDecimal() : 0m,
                    el.TryGetProperty("status", out var st) ? MapWmsTaskStatus(st) : "Open",
                    binCodes));
            }
        }
        return ApiCallResult<IReadOnlyList<WmsPickTaskDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateWmsPickAsync(Guid warehouseId, string sourceDocId, Guid productId, decimal requestedQty, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/wms/picks", new { warehouseId, sourceDocId, productId, requestedQty }, ct);

    public Task<ApiCallResult<JsonElement>> ConfirmWmsPickAsync(Guid pickTaskId, IReadOnlyList<string> scannedBinCodes, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/wms/picks/{pickTaskId}/confirm", new { scannedBinCodes }, ct);

    public Task<ApiCallResult<JsonElement>> RecordWmsCycleCountAsync(Guid warehouseId, Guid binId, Guid productId, string? lotNo, decimal countedQty, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/wms/cycle-counts", new { warehouseId, binId, productId, lotNo, countedQty }, ct);

    public async Task<ApiCallResult<IReadOnlyList<WmsBinStockDto>>> ListWmsBinStocksAsync(Guid warehouseId, Guid productId, CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, $"/api/v1/wms/bin-stocks?warehouseId={warehouseId}&productId={productId}", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<WmsBinStockDto>>(false, null, res.Problem);

        var list = new List<WmsBinStockDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                DateOnly? exp = null;
                if (el.TryGetProperty("expiryDate", out var expEl) && expEl.ValueKind == JsonValueKind.String && DateOnly.TryParse(expEl.GetString(), out var parsed))
                    exp = parsed;

                list.Add(new WmsBinStockDto(
                    el.GetProperty("binId").GetGuid(),
                    el.TryGetProperty("binCode", out var bc) ? bc.GetString() ?? "" : "",
                    el.GetProperty("productId").GetGuid(),
                    el.TryGetProperty("lotNo", out var lt) ? lt.GetString() ?? "" : "",
                    exp,
                    el.TryGetProperty("qtyOnHand", out var q) ? q.GetDecimal() : 0m));
            }
        }
        return ApiCallResult<IReadOnlyList<WmsBinStockDto>>.Ok(list);
    }

    // --- Distribution & POD ---
    public async Task<ApiCallResult<IReadOnlyList<DistributionVehicleDto>>> ListVehiclesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/distribution/vehicles", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<DistributionVehicleDto>>(false, null, res.Problem);

        var list = new List<DistributionVehicleDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new DistributionVehicleDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("plateNumber", out var pn) ? pn.GetString() ?? "" : "",
                    el.TryGetProperty("vehicleType", out var vt) ? vt.GetString() ?? "" : "",
                    el.TryGetProperty("maxWeightKg", out var mw) ? mw.GetDecimal() : 0m,
                    el.TryGetProperty("maxVolumeM3", out var mv) ? mv.GetDecimal() : 0m,
                    !el.TryGetProperty("isActive", out var act) || act.GetBoolean()));
            }
        }
        return ApiCallResult<IReadOnlyList<DistributionVehicleDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateVehicleAsync(string plateNumber, string vehicleType, decimal maxWeightKg, decimal maxVolumeM3, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/distribution/vehicles", new { plateNumber, vehicleType, maxWeightKg, maxVolumeM3 }, ct);

    public async Task<ApiCallResult<IReadOnlyList<DistributionRouteDto>>> ListRoutesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/distribution/routes", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<DistributionRouteDto>>(false, null, res.Problem);

        var list = new List<DistributionRouteDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new DistributionRouteDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "",
                    el.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                    el.TryGetProperty("territoryCode", out var tc) && tc.ValueKind == JsonValueKind.String ? tc.GetString() : null,
                    !el.TryGetProperty("isActive", out var act) || act.GetBoolean()));
            }
        }
        return ApiCallResult<IReadOnlyList<DistributionRouteDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateRouteAsync(string code, string name, string? territoryCode = null, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/distribution/routes", new { code, name, territoryCode }, ct);

    public async Task<ApiCallResult<IReadOnlyList<DistributionManifestDto>>> ListManifestsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/distribution/manifests", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<DistributionManifestDto>>(false, null, res.Problem);

        var list = new List<DistributionManifestDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                int stopCount = 0;
                Guid firstDoId = Guid.Empty;
                if (el.TryGetProperty("stops", out var stops) && stops.ValueKind == JsonValueKind.Array)
                {
                    stopCount = stops.GetArrayLength();
                    if (stopCount > 0 && stops[0].TryGetProperty("deliveryOrderId", out var doEl))
                        firstDoId = doEl.GetGuid();
                }

                list.Add(new DistributionManifestDto(
                    el.GetProperty("id").GetGuid(),
                    el.GetProperty("warehouseId").GetGuid(),
                    el.GetProperty("vehicleId").GetGuid(),
                    el.GetProperty("routeId").GetGuid(),
                    el.TryGetProperty("manifestNumber", out var mn) ? mn.GetString() ?? "" : "",
                    el.TryGetProperty("driverName", out var dn) ? dn.GetString() ?? "" : "",
                    el.TryGetProperty("totalWeightKg", out var tw) ? tw.GetDecimal() : 0m,
                    el.TryGetProperty("totalVolumeM3", out var tv) ? tv.GetDecimal() : 0m,
                    el.TryGetProperty("status", out var st) ? MapManifestStatus(st) : "Dispatched",
                    stopCount,
                    firstDoId,
                    el.TryGetProperty("dispatchedAtUtc", out var dt) ? dt.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<DistributionManifestDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateManifestAsync(Guid warehouseId, Guid vehicleId, Guid routeId, string driverName, Guid deliveryOrderId, string customerName, decimal weightKg, decimal volumeM3, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/distribution/manifests", new
        {
            warehouseId,
            vehicleId,
            routeId,
            driverName,
            stops = new[] { new { deliveryOrderId, customerName, weightKg, volumeM3 } }
        }, ct);

    public Task<ApiCallResult<JsonElement>> RecordPodAsync(Guid manifestId, Guid deliveryOrderId, int status, string? recipientName, string? rejectionReason = null, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/distribution/manifests/{manifestId}/pod", new
        {
            deliveryOrderId,
            status,
            recipientName,
            rejectionReason
        }, ct);

    // --- Version & Capability Negotiation (§11) ---
    public async Task<ApiCallResult<ServerInfoDto>> CheckServerCompatibilityAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync(BuildUri("/api/v1/system/info"), ct);
            if (!resp.IsSuccessStatusCode)
            {
                var prob = await ReadProblemAsync(resp, ct);
                return new ApiCallResult<ServerInfoDto>(false, null, prob);
            }

            var root = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            var product = root.GetProperty("product").GetString() ?? "NERP";
            var version = root.GetProperty("version").GetString() ?? "0.0.0";
            var modules = root.TryGetProperty("modules", out var mods) && mods.ValueKind == JsonValueKind.Array
                ? mods.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(s => s.Length > 0).ToArray()
                : Array.Empty<string>();
            var persistenceMode = "Unknown";
            var isPersistent = false;
            if (root.TryGetProperty("stack", out var stack) && stack.ValueKind == JsonValueKind.Object)
            {
                if (stack.TryGetProperty("persistenceModeShort", out var pShort))
                    persistenceMode = pShort.GetString() ?? persistenceMode;
                else if (stack.TryGetProperty("persistenceMode", out var pMode))
                    persistenceMode = pMode.GetString() ?? persistenceMode;

                if (stack.TryGetProperty("isPersistentDatabase", out var pBool) && (pBool.ValueKind == JsonValueKind.True || pBool.ValueKind == JsonValueKind.False))
                    isPersistent = pBool.GetBoolean();
            }

            return ApiCallResult<ServerInfoDto>.Ok(new ServerInfoDto(product, version, modules, persistenceMode, isPersistent));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return ApiCallResult<ServerInfoDto>.Fail(0, "SERVER_INFO_UNREACHABLE", ex.Message);
        }
    }

    // --- Zero-GUID Lookup Loaders ---
    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListProductLookupsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/products", codeProp: "sku", nameProp: "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListCustomerLookupsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/customers", codeProp: "code", nameProp: "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListSupplierLookupsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/suppliers", codeProp: "code", nameProp: "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListPriceListLookupsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/price-lists", codeProp: "code", nameProp: "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListAccountLookupsAsync(Guid legalEntityId, CancellationToken ct = default) =>
        ListLookupsAsync($"/api/v1/finance/accounts?legalEntityId={legalEntityId}", codeProp: "code", nameProp: "name", ct);

    private async Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListLookupsAsync(string path, string codeProp, string nameProp, CancellationToken ct, bool suppressProblemBanner = false)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct, suppressProblemBanner);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<LookupItemDto>>(false, null, res.Problem);

        var items = new List<LookupItemDto>();
        var root = res.Value;
        var arr = root.ValueKind == JsonValueKind.Array
            ? root
            : (root.TryGetProperty("items", out var ip) ? ip : root);

        if (arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in arr.EnumerateArray())
            {
                items.Add(new LookupItemDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty(codeProp, out var c) ? c.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty(nameProp, out var n) ? n.GetString() ?? string.Empty : string.Empty));
            }
        }
        return ApiCallResult<IReadOnlyList<LookupItemDto>>.Ok(items);
    }

    // --- Platform Organization Context & Admin CRUD ---
    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListLegalEntitiesAsync(CancellationToken ct = default, bool suppressProblemBanner = false) =>
        ListLookupsAsync("/api/v1/platform/legal-entities", "code", "name", ct, suppressProblemBanner);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListBranchesAsync(CancellationToken ct = default, Guid? legalEntityId = null, bool suppressProblemBanner = false) =>
        ListLookupsAsync(
            legalEntityId.HasValue && legalEntityId.Value != Guid.Empty
                ? $"/api/v1/platform/branches?legalEntityId={legalEntityId.Value}"
                : "/api/v1/platform/branches",
            "code", "name", ct, suppressProblemBanner);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListWarehousesAsync(CancellationToken ct = default, Guid? branchId = null, bool suppressProblemBanner = false) =>
        ListLookupsAsync(
            branchId.HasValue && branchId.Value != Guid.Empty
                ? $"/api/v1/platform/warehouses?branchId={branchId.Value}"
                : "/api/v1/platform/warehouses",
            "code", "name", ct, suppressProblemBanner);

    public Task<ApiCallResult<JsonElement>> CreateLegalEntityAsync(string code, string name, string? taxId = null, string baseCurrency = "IDR", CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/platform/legal-entities", new { code, name, taxId, baseCurrency }, ct);

    public Task<ApiCallResult<JsonElement>> CreateBranchAsync(Guid legalEntityId, string code, string name, string timezoneIana = "Asia/Jakarta", CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/platform/branches", new { legalEntityId, code, name, timezoneIana }, ct);

    public Task<ApiCallResult<JsonElement>> CreateWarehouseAsync(Guid branchId, string code, string name, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/platform/warehouses", new { branchId, code, name }, ct);

    // --- IAM Admin ---
    public async Task<ApiCallResult<IReadOnlyList<IamUserDto>>> ListUsersAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/iam/users", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<IamUserDto>>(false, null, res.Problem);

        var list = new List<IamUserDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new IamUserDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("username", out var u) ? u.GetString() ?? "" : "",
                    el.TryGetProperty("email", out var em) ? em.GetString() ?? "" : "",
                    !el.TryGetProperty("isActive", out var act) || act.GetBoolean(),
                    el.TryGetProperty("mustChangePassword", out var mcp) && mcp.GetBoolean(),
                    el.TryGetProperty("createdAtUtc", out var cat) ? cat.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<IamUserDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> CreateScopedUserAsync(
        string username, string email, string password, string roleCode, IReadOnlyList<string> permissions,
        Guid? legalEntityId = null, Guid? branchId = null, Guid? warehouseId = null, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/iam/users", new
        {
            username,
            email,
            password,
            roleCode,
            permissions,
            legalEntityId,
            branchId,
            warehouseId
        }, ct);

    public async Task<ApiCallResult<IReadOnlyList<IamDeviceDto>>> ListDevicesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/iam/devices", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<IamDeviceDto>>(false, null, res.Problem);

        var list = new List<IamDeviceDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new IamDeviceDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("userId", out var uid) ? uid.GetGuid() : Guid.Empty,
                    el.TryGetProperty("deviceKey", out var dk) ? dk.GetString() ?? "" : "",
                    el.TryGetProperty("deviceName", out var dn) ? dn.GetString() ?? "" : "",
                    el.TryGetProperty("isRevoked", out var ir) && ir.GetBoolean(),
                    el.TryGetProperty("revokedReason", out var rr) && rr.ValueKind == JsonValueKind.String ? rr.GetString() : null,
                    el.TryGetProperty("lastSeenUtc", out var ls) ? ls.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<IamDeviceDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> RevokeDeviceAsync(Guid deviceId, string reason, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/iam/devices/{deviceId}/revoke", new { reason }, ct);

    // --- MasterData Simple Lookups ---
    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListUomsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/uoms", "code", "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListCategoriesAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/categories", "code", "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListBrandsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/brands", "code", "name", ct);

    // --- Extended Modules: SFA Conflicts & Executive BI ---
    public async Task<ApiCallResult<IReadOnlyList<SfaConflictDto>>> ListOpenSfaConflictsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/sfa/conflicts?onlyOpen=true", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<SfaConflictDto>>(false, null, res.Problem);

        var list = new List<SfaConflictDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                var commandOrEntity = el.TryGetProperty("commandType", out var cmd) && cmd.ValueKind == JsonValueKind.String
                    ? cmd.GetString() ?? ""
                    : (el.TryGetProperty("entityType", out var et) ? et.GetString() ?? "" : "");

                var statusLabel = el.TryGetProperty("isResolved", out var resEl) && resEl.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? (resEl.GetBoolean() ? "Resolved" : "Open")
                    : (el.TryGetProperty("status", out var s) ? s.ToString() : "Open");

                list.Add(new SfaConflictDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("deviceId", out var d) ? d.GetGuid() : Guid.Empty,
                    commandOrEntity,
                    el.TryGetProperty("conflictReason", out var r) ? r.GetString() ?? "" : "",
                    statusLabel));
            }
        }
        return ApiCallResult<IReadOnlyList<SfaConflictDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> ResolveSfaConflictAsync(Guid ticketId, int resolutionAction, string reason, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/sfa/conflicts/{ticketId}/resolve", new { action = resolutionAction, reason }, ct);

    public Task<ApiCallResult<ExecutiveKpiSnapshotDto>> GenerateExecutiveKpiAsync(
        decimal salesRevenue, decimal costOfGoodsSold, int sourceRowCount = 100, CancellationToken ct = default) =>
        GenerateExecutiveKpiAsync(
            salesRevenue,
            costOfGoodsSold,
            new BiAgingBucketInput(0m, 0m, 0m, 0m),
            new BiAgingBucketInput(0m, 0m, 0m, 0m),
            new BiAgingBucketInput(0m, 0m, 0m, 0m),
            null,
            sourceRowCount,
            ct);

    public async Task<ApiCallResult<ExecutiveKpiSnapshotDto>> GenerateExecutiveKpiAsync(
        decimal salesRevenue,
        decimal costOfGoodsSold,
        BiAgingBucketInput stockAging,
        BiAgingBucketInput arAging,
        BiAgingBucketInput apAging,
        Guid? branchId = null,
        int sourceRowCount = 100,
        CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/bi/reports/executive-snapshot", new
        {
            branchId,
            salesRevenue,
            costOfGoodsSold,
            stockAging = new { bucket0To30 = stockAging.Bucket0To30, bucket31To60 = stockAging.Bucket31To60, bucket61To90 = stockAging.Bucket61To90, bucketOver90 = stockAging.BucketOver90 },
            arAging = new { bucket0To30 = arAging.Bucket0To30, bucket31To60 = arAging.Bucket31To60, bucket61To90 = arAging.Bucket61To90, bucketOver90 = arAging.BucketOver90 },
            apAging = new { bucket0To30 = apAging.Bucket0To30, bucket31To60 = apAging.Bucket31To60, bucket61To90 = apAging.Bucket61To90, bucketOver90 = apAging.BucketOver90 },
            sourceRowCount
        }, ct);

        if (!res.IsSuccess) return new ApiCallResult<ExecutiveKpiSnapshotDto>(false, null, res.Problem);

        var root = res.Value;
        var lineage = root.GetProperty("lineage");
        return ApiCallResult<ExecutiveKpiSnapshotDto>.Ok(new ExecutiveKpiSnapshotDto(
            root.GetProperty("salesRevenue").GetDecimal(),
            root.GetProperty("costOfGoodsSold").GetDecimal(),
            root.GetProperty("grossProfit").GetDecimal(),
            root.GetProperty("grossMarginPercent").GetDecimal(),
            lineage.GetProperty("reportCode").GetString() ?? "EXEC_KPI_SNAPSHOT",
            lineage.GetProperty("contentSha256").GetString() ?? string.Empty));
    }

    public async Task<ApiCallResult<IReadOnlyList<BiReportLineageDto>>> ListBiReportLineagesAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/bi/reports/lineage", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<BiReportLineageDto>>(false, null, res.Problem);

        var list = new List<BiReportLineageDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                var execId = el.TryGetProperty("executionId", out var eid) && eid.ValueKind == JsonValueKind.String && Guid.TryParse(eid.GetString(), out var g1)
                    ? g1
                    : (el.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String && Guid.TryParse(idEl.GetString(), out var g2) ? g2 : Guid.Empty);

                var branchStr = el.TryGetProperty("branchId", out var br) && br.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(br.GetString())
                    ? $"Branch {br.GetString()![..8]}"
                    : "Tenant-Wide";
                var schemaVer = el.TryGetProperty("schemaVersion", out var sv) && sv.ValueKind == JsonValueKind.String ? sv.GetString() : null;
                var scope = el.TryGetProperty("scopeSummary", out var ss) && ss.ValueKind == JsonValueKind.String
                    ? ss.GetString() ?? branchStr
                    : (string.IsNullOrWhiteSpace(schemaVer) ? branchStr : $"{branchStr} ({schemaVer})");

                var rowCount = el.TryGetProperty("rowCount", out var rc2) && rc2.ValueKind == JsonValueKind.Number
                    ? rc2.GetInt32()
                    : (el.TryGetProperty("sourceRowCount", out var sr) && sr.ValueKind == JsonValueKind.Number ? sr.GetInt32() : 0);

                list.Add(new BiReportLineageDto(
                    execId,
                    el.TryGetProperty("reportCode", out var rc) ? rc.GetString() ?? "" : "",
                    scope,
                    el.TryGetProperty("contentSha256", out var sha) ? sha.GetString() ?? "" : "",
                    rowCount,
                    el.TryGetProperty("generatedAtUtc", out var gt) ? gt.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<BiReportLineageDto>>.Ok(list);
    }

    // --- In-App Audit Trail & Live System Diagnostics (Wave 0) ---
    public async Task<ApiCallResult<IReadOnlyList<AuditLogRowDto>>> ListAuditLogsAsync(
        string? action = null,
        string? entityType = null,
        string? search = null,
        int limit = 100,
        CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={Math.Clamp(limit, 1, 500)}" };
        if (!string.IsNullOrWhiteSpace(action)) qs.Add($"action={Uri.EscapeDataString(action.Trim())}");
        if (!string.IsNullOrWhiteSpace(entityType)) qs.Add($"entityType={Uri.EscapeDataString(entityType.Trim())}");
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"search={Uri.EscapeDataString(search.Trim())}");

        var path = $"/api/v1/platform/audit-logs?{string.Join("&", qs)}";
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct);
        if (!res.IsSuccess) return new ApiCallResult<IReadOnlyList<AuditLogRowDto>>(false, null, res.Problem);

        var list = new List<AuditLogRowDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in res.Value.EnumerateArray())
            {
                list.Add(new AuditLogRowDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("occurredAtUtc", out var ts) ? ts.GetDateTimeOffset() : DateTimeOffset.MinValue,
                    el.TryGetProperty("action", out var act) ? act.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("entityType", out var et) ? et.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("entityId", out var eid) ? eid.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("reason", out var rsn) && rsn.ValueKind == JsonValueKind.String ? rsn.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("correlationId", out var cid) ? cid.GetString() ?? string.Empty : string.Empty,
                    el.TryGetProperty("afterJson", out var aj) && aj.ValueKind == JsonValueKind.String ? aj.GetString() ?? string.Empty : string.Empty));
            }
        }
        return ApiCallResult<IReadOnlyList<AuditLogRowDto>>.Ok(list);
    }

    public async Task<ApiCallResult<SystemDiagnosticsDto>> GetSystemDiagnosticsAsync(CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, "/api/v1/system/diagnostics", null, ct);
        if (!res.IsSuccess) return new ApiCallResult<SystemDiagnosticsDto>(false, null, res.Problem);

        var root = res.Value;
        var summary = root.GetProperty("tenantSummary");
        var checks = new List<DiagnosticCheckRowDto>();
        if (root.TryGetProperty("checks", out var checksEl) && checksEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var c in checksEl.EnumerateArray())
            {
                checks.Add(new DiagnosticCheckRowDto(
                    c.TryGetProperty("code", out var code) ? code.GetString() ?? string.Empty : string.Empty,
                    c.TryGetProperty("category", out var cat) ? cat.GetString() ?? string.Empty : string.Empty,
                    c.TryGetProperty("severity", out var sev) ? sev.GetString() ?? string.Empty : string.Empty,
                    c.TryGetProperty("status", out var st) ? st.GetString() ?? string.Empty : string.Empty,
                    c.TryGetProperty("summary", out var sum) ? sum.GetString() ?? string.Empty : string.Empty,
                    c.TryGetProperty("recommendation", out var rec) ? rec.GetString() ?? string.Empty : string.Empty));
            }
        }

        return ApiCallResult<SystemDiagnosticsDto>.Ok(new SystemDiagnosticsDto(
            root.TryGetProperty("service", out var svc) ? svc.GetString() ?? "NERP.Api" : "NERP.Api",
            root.TryGetProperty("version", out var ver) ? ver.GetString() ?? "0.0.0" : "0.0.0",
            root.TryGetProperty("environment", out var env) ? env.GetString() ?? string.Empty : string.Empty,
            root.TryGetProperty("persistenceMode", out var pm) ? pm.GetString() ?? "Unknown" : "Unknown",
            root.TryGetProperty("isPersistentDatabase", out var ipd) && ipd.ValueKind == JsonValueKind.True,
            root.TryGetProperty("overallStatus", out var os) ? os.GetString() ?? "WARN" : "WARN",
            root.TryGetProperty("checkedAtUtc", out var chk) ? chk.GetDateTimeOffset() : DateTimeOffset.UtcNow,
            summary.TryGetProperty("legalEntityCount", out var le) ? le.GetInt32() : 0,
            summary.TryGetProperty("branchCount", out var br) ? br.GetInt32() : 0,
            summary.TryGetProperty("warehouseCount", out var wh) ? wh.GetInt32() : 0,
            summary.TryGetProperty("recentAuditLogCount", out var al) ? al.GetInt32() : 0,
            summary.TryGetProperty("openSfaConflictCount", out var sc) ? sc.GetInt32() : 0,
            checks));
    }

    public async Task<ApiCallResult<T>> SendAuthenticatedAsync<T>(HttpMethod method, string path, object? payload, CancellationToken ct = default, bool suppressProblemBanner = false)
    {
        try
        {
            var resp = await SendWithRefreshRetryAsync(() => BuildRequest(method, path, payload), ct, suppressProblemBanner);
            using (resp)
            {
                if (!resp.IsSuccessStatusCode)
                {
                    var problem = await ReadProblemAsync(resp, ct);
                    if (!suppressProblemBanner)
                        ApiProblemOccurred?.Invoke(this, problem);
                    return new ApiCallResult<T>(false, default, problem);
                }

                var value = await resp.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
                return ApiCallResult<T>.Ok(value!);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or FormatException)
        {
            var problem = new ApiProblem(0, "NETWORK_OR_PARSE_ERROR", ex.Message, string.Empty);
            if (!suppressProblemBanner)
                ApiProblemOccurred?.Invoke(this, problem);
            return new ApiCallResult<T>(false, default, problem);
        }
    }

    private async Task<ApiCallResult<string>> SendAuthenticatedTextAsync(string path, CancellationToken ct)
    {
        try
        {
            var resp = await SendWithRefreshRetryAsync(() => BuildRequest(HttpMethod.Get, path, null), ct, false);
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
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            var problem = new ApiProblem(0, "NETWORK_ERROR", ex.Message, string.Empty);
            ApiProblemOccurred?.Invoke(this, problem);
            return new ApiCallResult<string>(false, null, problem);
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

    private async Task<HttpResponseMessage> SendWithRefreshRetryAsync(Func<HttpRequestMessage> requestFactory, CancellationToken ct, bool suppressReLoginEvent)
    {
        var firstResp = await _http.SendAsync(requestFactory(), ct);
        if (firstResp.StatusCode != HttpStatusCode.Unauthorized)
            return firstResp;

        var refreshed = await TryRefreshTokenAsync(ct);
        if (!refreshed)
        {
            if (!suppressReLoginEvent)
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
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return false;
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

    private static string MapPurchaseOrderStatus(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "PendingApproval",
                1 => "Approved",
                2 => "PartiallyReceived",
                3 => "FullyReceived",
                4 => "ClosedShort",
                5 => "Cancelled",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();

    private static string MapSalesOrderStatus(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "PendingDiscountApproval",
                1 => "CreditHold",
                2 => "Confirmed",
                3 => "PartiallyDelivered",
                4 => "FullyDelivered",
                5 => "Cancelled",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();

    private static string MapBinType(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "Receiving",
                1 => "Storage",
                2 => "Picking",
                3 => "Packing",
                4 => "Quarantine",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();

    private static string MapWmsTaskStatus(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "Open",
                1 => "Completed",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();

    private static string MapManifestStatus(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "Dispatched",
                1 => "Completed",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();

    private static string MapTaxRuleType(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "PpnStandard",
                1 => "PpnDppNilaiLain",
                2 => "Pph22",
                3 => "Pph23",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();

    private static string MapPeriodStatus(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var code)
            ? code switch
            {
                0 => "Open",
                1 => "Closed",
                2 => "Locked",
                _ => code.ToString()
            }
            : el.GetString() ?? el.ToString();
}
