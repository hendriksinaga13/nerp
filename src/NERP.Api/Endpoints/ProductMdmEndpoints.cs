using System.Text.Json;
using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record CreateProductTypeRequest(string Code, string Name, bool IsStocked = true, bool IsBundle = false, bool IsReturnable = false, bool DefaultAllowFraction = false, int SortOrder = 0);
public sealed record CreateProductV3Request(
    string? Sku, string Name, Guid CategoryId, Guid BrandId, Guid BaseUomId,
    Guid? ProductTypeId = null, ProductTrackingMode TrackingMode = ProductTrackingMode.None,
    string? TaxClassCode = "STANDARD", string? Description = null, bool StartAsDraft = false);
public sealed record UpdateProductV3Request(long ExpectedVersion, string Name, string? Description = null, Guid? ProductTypeId = null, ProductTrackingMode? TrackingMode = null);
public sealed record ProductLifecycleRequest(string ReasonCode = "MANUAL", string Reason = "Status transition");
public sealed record AddProductUomRequest(Guid UomId, bool AllowFraction = false, int DecimalPrecision = 0, bool IsPurchaseUom = true, bool IsSalesUom = true, bool IsInventoryUom = true);
public sealed record AddProductUomConversionRequest(Guid FromUomId, Guid ToUomId, decimal Factor, DateOnly? EffectiveFrom = null, DateOnly? EffectiveTo = null);
public sealed record AddProductBarcodeV3Request(Guid UomId, string Barcode, string BarcodeType = "EAN13", Guid? PackagingId = null, bool IsPrimary = false);
public sealed record AddProductPackagingRequest(Guid UomId, string PackagingLevel = "UNIT", decimal? LengthCm = null, decimal? WidthCm = null, decimal? HeightCm = null, decimal? GrossWeightKg = null, decimal? NetWeightKg = null, bool IsStackable = true, int? MaxStackLayers = null);
public sealed record CreateProductAttributeRequest(string Code, string Name, string DataType = "TEXT", bool IsRequired = false);
public sealed record SetProductAttributeValueRequest(Guid AttributeId, string AttributeValue);
public sealed record AddProductImageRequest(Guid FileObjectId, string FileName, string ContentType, long FileSizeBytes, string ChecksumSha256, bool IsPrimary = false, int SortOrder = 0);
public sealed record AddProductDocumentRequest(string DocumentType, Guid FileObjectId, string FileName, string ContentType, long FileSizeBytes, string ChecksumSha256);
public sealed record MapProductSupplierRequest(Guid SupplierId, string? SupplierProductCode = null, bool IsPreferred = false, decimal MinOrderQty = 1m, int LeadTimeDays = 0, Guid? PurchaseUomId = null);
public sealed record UpsertProductWarehouseSettingRequest(Guid WarehouseId, decimal MinStockQty = 0m, decimal? MaxStockQty = null, decimal ReorderPointQty = 0m, string? PutawayPreference = null, string? PickingPreference = null, string? StorageConstraints = null);
public sealed record ValidateProductImportRequest(string IdempotencyKey, string FileName, IReadOnlyList<ImportProductRowInput> Rows);
public sealed record CommitProductImportRequest(Guid JobId, Guid DefaultCategoryId, Guid DefaultBrandId);

public static class ProductMdmEndpoints
{
    public static void MapProductMdmEndpoints(this RouteGroupBuilder v1)
    {
        var grp = v1.MapGroup("/products");

        // Types & Attributes
        grp.MapGet("/types", async (HttpContext http, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListProductTypesAsync(p.TenantId, ct))));

        grp.MapPost("/types", async (HttpContext http, CreateProductTypeRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductCreate, async p =>
            {
                var res = await svc.CreateProductTypeAsync(p.TenantId, req.Code, req.Name, req.IsStocked, req.IsBundle, req.IsReturnable, req.DefaultAllowFraction, req.SortOrder, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_type.created", "ProductType", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/types/{res.Value.Id}", res.Value);
            }));

        grp.MapPost("/attributes", async (HttpContext http, CreateProductAttributeRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductCreate, async p =>
            {
                var res = await svc.CreateAttributeAsync(p.TenantId, req.Code, req.Name, req.DataType, req.IsRequired, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_attribute.created", "ProductAttribute", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/attributes/{res.Value.Id}", res.Value);
            }));

        // Core Product V3 Search, CRUD & Lifecycle
        grp.MapGet("", async (
            HttpContext http, string? search, ProductStatus? status, Guid? productTypeId, Guid? categoryId, Guid? brandId,
            int page, int pageSize, string? sortBy, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.SearchProductsAsync(p.TenantId, search, status, productTypeId, categoryId, brandId, page <= 0 ? 1 : page, pageSize <= 0 ? 25 : pageSize, sortBy, ct))));

        grp.MapPost("", async (HttpContext http, CreateProductV3Request req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductCreate, async p =>
            {
                var res = await svc.CreateProductV3Async(p.TenantId, req.Sku, req.Name, req.CategoryId, req.BrandId, req.BaseUomId, req.ProductTypeId, req.TrackingMode, req.TaxClassCode, req.Description, req.StartAsDraft, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product.created", "Product", res.Value!.Id.ToString(), new { res.Value.Id, res.Value.Sku, res.Value.Name, res.Value.Status }, ct);
                return Results.Created($"/api/v1/products/{res.Value.Id}", res.Value);
            }));

        grp.MapPut("/{id:guid}", async (HttpContext http, Guid id, UpdateProductV3Request req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.UpdateProductV3Async(p.TenantId, id, req.ExpectedVersion, req.Name, req.Description, req.ProductTypeId, req.TrackingMode, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product.updated", "Product", id.ToString(), new { productId = id, res.Value!.Sku, res.Value.Version }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/lock-tracking", async (HttpContext http, Guid id, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductManageTracking, async p =>
            {
                var res = await svc.LockTrackingPolicyAsync(p.TenantId, id, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product.tracking_locked", "Product", id.ToString(), new { productId = id, locked = true }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/activate", async (HttpContext http, Guid id, ProductLifecycleRequest? req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductActivate, async p =>
            {
                var r = req ?? new ProductLifecycleRequest();
                var res = await svc.TransitionStatusAsync(p.TenantId, id, ProductStatus.Active, r.ReasonCode, r.Reason, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product.activated", "Product", id.ToString(), new { productId = id, status = "Active" }, ct);
                return Results.Ok(res.Value);
            }));

        grp.MapPost("/{id:guid}/deactivate", async (HttpContext http, Guid id, ProductLifecycleRequest? req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductDeactivate, async p =>
            {
                var r = req ?? new ProductLifecycleRequest();
                var res = await svc.TransitionStatusAsync(p.TenantId, id, ProductStatus.Inactive, r.ReasonCode, r.Reason, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product.deactivated", "Product", id.ToString(), new { productId = id, status = "Inactive" }, ct);
                return Results.Ok(res.Value);
            }));

        // UOMs, Conversions, Barcodes & Packaging
        grp.MapGet("/{id:guid}/uoms", async (HttpContext http, Guid id, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListProductUomsAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/uoms", async (HttpContext http, Guid id, AddProductUomRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductManageUom, async p =>
            {
                var res = await svc.AddProductUomAsync(p.TenantId, id, req.UomId, req.AllowFraction, req.DecimalPrecision, req.IsPurchaseUom, req.IsSalesUom, req.IsInventoryUom, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_uom.added", "ProductUom", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/{id}/uoms/{res.Value.Id}", res.Value);
            }));

        grp.MapPost("/{id:guid}/conversions", async (HttpContext http, Guid id, AddProductUomConversionRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductManageUom, async p =>
            {
                var res = await svc.AddUomConversionAsync(p.TenantId, id, req.FromUomId, req.ToUomId, req.Factor, req.EffectiveFrom, req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_uom_conversion.added", "ProductUomConversion", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/{id}/conversions/{res.Value.Id}", res.Value);
            }));

        grp.MapPost("/{id:guid}/barcodes", async (HttpContext http, Guid id, AddProductBarcodeV3Request req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.AddNormalizedBarcodeAsync(p.TenantId, id, req.UomId, req.Barcode, req.BarcodeType, req.PackagingId, req.IsPrimary, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_barcode.added", "ProductBarcode", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/{id}/barcodes/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/packaging", async (HttpContext http, Guid id, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListPackagingAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/packaging", async (HttpContext http, Guid id, AddProductPackagingRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.AddPackagingAsync(p.TenantId, id, req.UomId, req.PackagingLevel, req.LengthCm, req.WidthCm, req.HeightCm, req.GrossWeightKg, req.NetWeightKg, req.IsStackable, req.MaxStackLayers, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_packaging.added", "ProductPackaging", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/{id}/packaging/{res.Value.Id}", res.Value);
            }));

        // Attributes, Media, Suppliers & Warehouse Settings
        grp.MapPost("/{id:guid}/attribute-values", async (HttpContext http, Guid id, SetProductAttributeValueRequest req, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.SetAttributeValueAsync(p.TenantId, id, req.AttributeId, req.AttributeValue, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/products/{id}/attribute-values/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        grp.MapPost("/{id:guid}/images", async (HttpContext http, Guid id, AddProductImageRequest req, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.AddImageAsync(p.TenantId, id, req.FileObjectId, req.FileName, req.ContentType, req.FileSizeBytes, req.ChecksumSha256, req.IsPrimary, req.SortOrder, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/products/{id}/images/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        grp.MapPost("/{id:guid}/documents", async (HttpContext http, Guid id, AddProductDocumentRequest req, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.AddDocumentAsync(p.TenantId, id, req.DocumentType, req.FileObjectId, req.FileName, req.ContentType, req.FileSizeBytes, req.ChecksumSha256, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/products/{id}/documents/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        grp.MapGet("/{id:guid}/suppliers", async (HttpContext http, Guid id, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListProductSuppliersAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/suppliers", async (HttpContext http, Guid id, MapProductSupplierRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.MapSupplierAsync(p.TenantId, id, req.SupplierId, req.SupplierProductCode, req.IsPreferred, req.MinOrderQty, req.LeadTimeDays, req.PurchaseUomId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_supplier.mapped", "ProductSupplier", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/{id}/suppliers/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/warehouses", async (HttpContext http, Guid id, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListWarehouseSettingsAsync(p.TenantId, id, ct))));

        grp.MapPost("/{id:guid}/warehouses", async (HttpContext http, Guid id, UpsertProductWarehouseSettingRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductUpdate, async p =>
            {
                var res = await svc.UpsertWarehouseSettingAsync(p.TenantId, id, req.WarehouseId, req.MinStockQty, req.MaxStockQty, req.ReorderPointQty, req.PutawayPreference, req.PickingPreference, req.StorageConstraints, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_warehouse.upserted", "ProductWarehouseSetting", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/products/{id}/warehouses/{res.Value.Id}", res.Value);
            }));

        grp.MapGet("/{id:guid}/history", async (HttpContext http, Guid id, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListStatusHistoryAsync(p.TenantId, id, ct))));

        grp.MapGet("/{id:guid}/changes", async (HttpContext http, Guid id, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.ListChangeLogsAsync(p.TenantId, id, ct))));

        // Two-Phase Idempotent Batch Import
        grp.MapPost("/import/validate", async (HttpContext http, ValidateProductImportRequest req, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductImport, async p =>
            {
                var res = await svc.ValidateImportAsync(p.TenantId, req.IdempotencyKey, req.FileName, req.Rows, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/products/import/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        grp.MapPost("/import/commit", async (HttpContext http, CommitProductImportRequest req, ProductMdmService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductImport, async p =>
            {
                var res = await svc.CommitImportAsync(p.TenantId, req.JobId, req.DefaultCategoryId, req.DefaultBrandId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "mdm.product_import.committed", "ProductImportJob", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        // SFA Edge Catalog Provisioning
        v1.MapGet("/sfa/products/provision", async (HttpContext http, ProductMdmService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.MdmProductRead, async p =>
                Results.Ok(await svc.BuildSfaProductProvisionPackageAsync(p.TenantId, ct))));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId, null))
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing permission '{permission}'.");
        return await action(principal);
    }

    private static IResult MapError(HttpContext http, string code, string message) => code switch
    {
        "NOT_FOUND" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "FORBIDDEN" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "MDM_CONCURRENCY_CONFLICT" or "MDM_UOM_CYCLE" or "MDM_BARCODE_CONFLICT" or "MDM_TRACKING_LOCKED"
            => Problem(http, StatusCodes.Status409Conflict, code, message),
        _ => Problem(http, StatusCodes.Status400BadRequest, code, message)
    };

    private static IResult Problem(HttpContext http, int status, string code, string detail) =>
        Results.Json(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status,
            detail,
            correlationId = http.TraceIdentifier
        }, statusCode: status, contentType: "application/problem+json");

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, CancellationToken ct) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action, entityType, entityId, null, JsonSerializer.Serialize(payload), null, ct);
}
