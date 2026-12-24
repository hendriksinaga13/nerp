using System.Text.Json;
using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record CreateUomRequest(string Code, string Name);
public sealed record CreateCategoryRequest(string Code, string Name, Guid? ParentId = null);
public sealed record CreateBrandRequest(string Code, string Name);

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    Guid CategoryId,
    Guid BrandId,
    Guid BaseUomId,
    ProductTrackingMode TrackingMode = ProductTrackingMode.None,
    string TaxClassCode = "STANDARD",
    string? Barcode = null);

public sealed record UpdateProductRequest(string Name, long ExpectedVersion);
public sealed record AddUomConversionRequest(Guid FromUomId, Guid ToUomId, decimal Factor);
public sealed record AddBarcodeRequest(Guid UomId, string Barcode, bool IsPrimary = true);
public sealed record ImportProductsCsvRequest(string CsvContent);

public sealed record CreateCustomerRequest(
    string Code,
    string Name,
    string? TaxId,
    string? TerritoryCode,
    decimal CreditLimitAmount = 0m,
    string CurrencyCode = "IDR",
    int PaymentTermsDays = 0);

public sealed record CreateSupplierRequest(
    string Code,
    string Name,
    string? TaxId,
    string CurrencyCode = "IDR",
    int PaymentTermsDays = 0);

public sealed record CreatePriceListRequest(string Code, string Name, string CurrencyCode = "IDR", bool IsDefault = false);

public sealed record AddPriceListItemRequest(
    Guid ProductId,
    Guid UomId,
    decimal UnitPrice,
    DateTimeOffset ValidFromUtc,
    DateTimeOffset? ValidToUtc = null);

public static class MasterDataEndpoints
{
    public static void MapPhase3MasterDataEndpoints(this RouteGroupBuilder v1)
    {
        var md = v1.MapGroup("/masterdata");

        md.MapGet("/uoms", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p => Results.Ok(await service.ListUomsAsync(p.TenantId, ct))));

        md.MapPost("/uoms", async (HttpContext http, CreateUomRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreateUomAsync(p.TenantId, req.Code, req.Name, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.uom.created", "UnitOfMeasure", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/uoms/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/categories", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p => Results.Ok(await service.ListCategoriesAsync(p.TenantId, ct))));

        md.MapPost("/categories", async (HttpContext http, CreateCategoryRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreateCategoryAsync(p.TenantId, req.Code, req.Name, req.ParentId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.category.created", "ProductCategory", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/categories/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/brands", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p => Results.Ok(await service.ListBrandsAsync(p.TenantId, ct))));

        md.MapPost("/brands", async (HttpContext http, CreateBrandRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreateBrandAsync(p.TenantId, req.Code, req.Name, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.brand.created", "ProductBrand", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/brands/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/products", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p =>
            {
                var products = await service.ListProductsAsync(p.TenantId, ct);
                var barcodes = await service.ListBarcodesAsync(p.TenantId, ct);
                var primaryBarcodeByProduct = barcodes
                    .GroupBy(b => b.ProductId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(x => x.IsPrimary).First().Barcode);

                var priceLists = await service.ListPriceListsAsync(p.TenantId, ct);
                var defaultPl = priceLists.FirstOrDefault(pl => pl.IsActive && pl.IsDefault)
                                ?? priceLists.FirstOrDefault(pl => pl.IsActive);

                Dictionary<Guid, IReadOnlyList<PriceListItemRecord>> priceItemsByProduct = new();
                if (defaultPl is not null)
                {
                    var allItems = await service.ListPriceListItemsByPriceListAsync(p.TenantId, defaultPl.Id, ct);
                    priceItemsByProduct = allItems
                        .GroupBy(i => i.ProductId)
                        .ToDictionary(g => g.Key, g => (IReadOnlyList<PriceListItemRecord>)g.ToList());
                }

                var now = DateTimeOffset.UtcNow;
                var enriched = products.Select(prod =>
                {
                    primaryBarcodeByProduct.TryGetValue(prod.Id, out var primaryBarcode);
                    decimal stdPrice = 0m;
                    if (priceItemsByProduct.TryGetValue(prod.Id, out var pItems))
                    {
                        var active = pItems
                            .Where(i => i.ValidFromUtc <= now && (!i.ValidToUtc.HasValue || now <= i.ValidToUtc.Value))
                            .OrderByDescending(i => i.UomId == prod.BaseUomId)
                            .ThenByDescending(i => i.ValidFromUtc)
                            .FirstOrDefault()
                            ?? pItems.OrderByDescending(i => i.ValidFromUtc).FirstOrDefault();
                        if (active is not null)
                        {
                            stdPrice = active.UnitPrice.Amount;
                        }
                    }

                    return new
                    {
                        prod.Id,
                        prod.TenantId,
                        prod.Sku,
                        prod.Name,
                        prod.CategoryId,
                        prod.BrandId,
                        prod.BaseUomId,
                        prod.TrackingMode,
                        prod.TaxClassCode,
                        prod.IsActive,
                        prod.Version,
                        prod.CreatedAtUtc,
                        prod.CreatedBy,
                        prod.UpdatedAtUtc,
                        prod.UpdatedBy,
                        barcode = primaryBarcode,
                        standardPrice = stdPrice
                    };
                });

                return Results.Ok(enriched);
            }));

        md.MapPost("/products", async (HttpContext http, CreateProductRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreateProductAsync(p.TenantId, req.Sku, req.Name, req.CategoryId, req.BrandId, req.BaseUomId, req.TrackingMode, req.TaxClassCode, p.Username, ct, req.Barcode);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.product.created", "Product", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/products/{res.Value.Id}", res.Value);
            }));

        md.MapPut("/products/{productId:guid}", async (HttpContext http, Guid productId, UpdateProductRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var before = await service.GetProductByIdAsync(p.TenantId, productId, ct);
                var res = await service.UpdateProductAsync(p.TenantId, productId, req.Name, req.ExpectedVersion, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.product.updated", "Product", res.Value!.Id.ToString(), res.Value, ct, beforePayload: before);
                return Results.Ok(res.Value);
            }));

        md.MapPost("/products/{productId:guid}/conversions", async (HttpContext http, Guid productId, AddUomConversionRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.AddUomConversionAsync(p.TenantId, productId, req.FromUomId, req.ToUomId, req.Factor, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.product.conversion_added", "ProductUomConversion", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/products/{productId}/conversions/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/products/{productId:guid}/convert", async (HttpContext http, Guid productId, decimal qty, Guid fromUomId, Guid toUomId, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p =>
            {
                var res = await service.ConvertQuantityAsync(p.TenantId, productId, qty, fromUomId, toUomId, ct);
                return res.IsSuccess
                    ? Results.Ok(new { productId, fromUomId, toUomId, sourceQty = qty, convertedQty = res.Value })
                    : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        md.MapPost("/products/{productId:guid}/barcodes", async (HttpContext http, Guid productId, AddBarcodeRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.AddBarcodeAsync(p.TenantId, productId, req.UomId, req.Barcode, req.IsPrimary, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.product.barcode_added", "ProductBarcode", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/products/{productId}/barcodes/{res.Value.Id}", res.Value);
            }));

        md.MapPost("/products/import-csv", async (HttpContext http, ImportProductsCsvRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataImport, async p =>
            {
                var summary = await service.ImportProductsCsvAsync(p.TenantId, req.CsvContent, p.Username, ct);
                await AuditAsync(http, p, platform, "masterdata.product.csv_imported", "ProductImport", http.TraceIdentifier, summary, ct);
                return Results.Ok(summary);
            }));

        md.MapGet("/customers", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p => Results.Ok(await service.ListCustomersAsync(p.TenantId, ct))));

        md.MapPost("/customers", async (HttpContext http, CreateCustomerRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreateCustomerAsync(p.TenantId, req.Code, req.Name, req.TaxId, req.TerritoryCode, req.CreditLimitAmount, req.CurrencyCode, req.PaymentTermsDays, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.customer.created", "Customer", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/customers/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/suppliers", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p => Results.Ok(await service.ListSuppliersAsync(p.TenantId, ct))));

        md.MapPost("/suppliers", async (HttpContext http, CreateSupplierRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreateSupplierAsync(p.TenantId, req.Code, req.Name, req.TaxId, req.CurrencyCode, req.PaymentTermsDays, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.supplier.created", "Supplier", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/suppliers/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/price-lists", async (HttpContext http, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p => Results.Ok(await service.ListPriceListsAsync(p.TenantId, ct))));

        md.MapPost("/price-lists", async (HttpContext http, CreatePriceListRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.CreatePriceListAsync(p.TenantId, req.Code, req.Name, req.CurrencyCode, req.IsDefault, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.pricelist.created", "PriceList", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/price-lists/{res.Value.Id}", res.Value);
            }));

        md.MapPost("/price-lists/{priceListId:guid}/items", async (HttpContext http, Guid priceListId, AddPriceListItemRequest req, MasterDataService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataWrite, async p =>
            {
                var res = await service.AddPriceListItemAsync(p.TenantId, priceListId, req.ProductId, req.UomId, req.UnitPrice, req.ValidFromUtc, req.ValidToUtc, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "masterdata.pricelist_item.created", "PriceListItem", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/masterdata/price-lists/{priceListId}/items/{res.Value.Id}", res.Value);
            }));

        md.MapGet("/price-lists/{priceListId:guid}/resolve", async (HttpContext http, Guid priceListId, Guid productId, DateTimeOffset? asOfUtc, Guid? uomId, MasterDataService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MasterDataRead, async p =>
            {
                var res = await service.ResolveEffectivePriceAsync(p.TenantId, priceListId, productId, asOfUtc ?? DateTimeOffset.UtcNow, uomId, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
        {
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
        }

        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId))
        {
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{permission}' permission.");
        }

        return await action(principal);
    }

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, CancellationToken ct, object? beforePayload = null) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action,
            entityType,
            entityId,
            beforePayload is null ? null : JsonSerializer.Serialize(beforePayload),
            JsonSerializer.Serialize(payload),
            null,
            ct);

    private static IResult MapError(HttpContext http, string code, string detail)
    {
        var status = code.Contains("DUPLICATE", StringComparison.Ordinal) || code == "CONCURRENCY_CONFLICT"
            ? StatusCodes.Status409Conflict
            : code.Contains("NOT_FOUND", StringComparison.Ordinal)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
        return Problem(http, status, code, detail);
    }

    private static IResult Problem(HttpContext http, int statusCode, string code, string detail) =>
        Results.Json(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status = statusCode,
            detail,
            correlationId = http.TraceIdentifier
        }, statusCode: statusCode, contentType: "application/problem+json");
}
