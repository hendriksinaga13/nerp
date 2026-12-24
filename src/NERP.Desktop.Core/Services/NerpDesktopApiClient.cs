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

public sealed record InventoryBalanceDto(
    Guid WarehouseId,
    Guid ProductId,
    string? LotNo,
    decimal OnHandQty,
    decimal ReservedQty,
    decimal AvailableQty,
    decimal AverageUnitCost);

public sealed record PurchaseOrderSummaryDto(
    Guid Id,
    string DocNumber,
    Guid SupplierId,
    string CurrencyCode,
    decimal TotalAmount,
    string Status);

public sealed record SalesOrderSummaryDto(
    Guid Id,
    string DocNumber,
    Guid CustomerId,
    string CurrencyCode,
    decimal TotalAmount,
    string Status);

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

public sealed record ExecutiveKpiSnapshotDto(
    decimal SalesRevenue,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal GrossMarginPercent,
    string ReportCode,
    string ContentSha256);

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

    public async Task<ApiCallResult<bool>> GetSetupStatusAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync(BuildUri("/api/v1/setup/status"), ct);
            if (!resp.IsSuccessStatusCode)
                return new ApiCallResult<bool>(false, false, await ReadProblemAsync(resp, ct));

            var root = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
            return ApiCallResult<bool>.Ok(root.GetProperty("isInitialized").GetBoolean());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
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
            sourceDocumentType = "WPF_RECEIPT",
            sourceDocumentNo = $"RCV-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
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
                items.Add(new InventoryBalanceDto(
                    el.GetProperty("warehouseId").GetGuid(),
                    el.GetProperty("productId").GetGuid(),
                    el.TryGetProperty("lotNo", out var lot) && lot.ValueKind == JsonValueKind.String ? lot.GetString() : null,
                    el.GetProperty("onHandQty").GetDecimal(),
                    el.TryGetProperty("reservedQty", out var r) ? r.GetDecimal() : 0m,
                    el.TryGetProperty("availableQty", out var a) ? a.GetDecimal() : el.GetProperty("onHandQty").GetDecimal(),
                    el.TryGetProperty("averageUnitCost", out var c) ? c.GetDecimal() : 0m));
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
                    el.TryGetProperty("status", out var st) ? st.ToString() : ""));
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
                    el.TryGetProperty("status", out var st) ? st.ToString() : ""));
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
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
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

    private async Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListLookupsAsync(string path, string codeProp, string nameProp, CancellationToken ct)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Get, path, null, ct);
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

    // --- Platform Organization Context (Zero-Dummy Header) ---
    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListLegalEntitiesAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/platform/legal-entities", "code", "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListBranchesAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/platform/branches", "code", "name", ct);

    // --- MasterData Full CRUD Lookups & Creation ---
    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListUomsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/uoms", "code", "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListCategoriesAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/categories", "code", "name", ct);

    public Task<ApiCallResult<IReadOnlyList<LookupItemDto>>> ListBrandsAsync(CancellationToken ct = default) =>
        ListLookupsAsync("/api/v1/masterdata/brands", "code", "name", ct);

    public Task<ApiCallResult<JsonElement>> CreateCustomerAsync(
        string code, string name, decimal creditLimit, int paymentTermsDays, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/customers", new
        {
            code,
            name,
            creditLimit,
            paymentTermsDays
        }, ct);

    public Task<ApiCallResult<JsonElement>> CreateSupplierAsync(
        string code, string name, int paymentTermsDays, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/masterdata/suppliers", new
        {
            code,
            name,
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
        Guid priceListId, Guid productId, decimal unitPrice, CancellationToken ct = default) =>
        SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, $"/api/v1/masterdata/price-lists/{priceListId}/items", new
        {
            productId,
            unitPrice,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5),
            effectiveToUtc = DateTimeOffset.UtcNow.AddYears(5)
        }, ct);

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
                list.Add(new SfaConflictDto(
                    el.GetProperty("id").GetGuid(),
                    el.TryGetProperty("deviceId", out var d) ? d.GetGuid() : Guid.Empty,
                    el.TryGetProperty("entityType", out var et) ? et.GetString() ?? "" : "",
                    el.TryGetProperty("conflictReason", out var r) ? r.GetString() ?? "" : "",
                    el.TryGetProperty("status", out var s) ? s.ToString() : "Open"));
            }
        }
        return ApiCallResult<IReadOnlyList<SfaConflictDto>>.Ok(list);
    }

    public async Task<ApiCallResult<ExecutiveKpiSnapshotDto>> GenerateExecutiveKpiAsync(
        decimal salesRevenue, decimal costOfGoodsSold, int sourceRowCount = 100, CancellationToken ct = default)
    {
        var res = await SendAuthenticatedAsync<JsonElement>(HttpMethod.Post, "/api/v1/bi/reports/executive-snapshot", new
        {
            branchId = (Guid?)null,
            salesRevenue,
            costOfGoodsSold,
            stockAging = new { bucket0To30 = salesRevenue * 0.2m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            arAging = new { bucket0To30 = salesRevenue * 0.15m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            apAging = new { bucket0To30 = costOfGoodsSold * 0.15m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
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
