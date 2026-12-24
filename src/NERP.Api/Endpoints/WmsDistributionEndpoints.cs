using NERP.Api.Middleware;
using NERP.Modules.Distribution.Application;
using NERP.Modules.Distribution.Domain;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.Warehouse.Application;
using NERP.Modules.Warehouse.Domain;

namespace NERP.Api.Endpoints;

public sealed record CreateBinRequest(Guid WarehouseId, string ZoneCode, string BinCode, BinType BinType = BinType.Storage);
public sealed record CreatePutawayRequest(Guid WarehouseId, Guid TargetBinId, Guid ProductId, string? LotNo, DateOnly? ExpiryDate, decimal Qty);
public sealed record ConfirmPutawayRequest(string ScannedBinCode);
public sealed record CreatePickTaskRequest(Guid WarehouseId, string SourceDocId, Guid ProductId, decimal RequestedQty);
public sealed record ConfirmPickRequest(IReadOnlyList<string> ScannedBinCodes);
public sealed record CreatePackingSlipRequest(Guid PickTaskId, string PackageCode, decimal GrossWeightKg, decimal VolumeM3);
public sealed record RecordCycleCountRequest(Guid WarehouseId, Guid BinId, Guid ProductId, string? LotNo, decimal CountedQty);

public sealed record CreateVehicleRequest(string PlateNumber, string VehicleType, decimal MaxWeightKg, decimal MaxVolumeM3);
public sealed record CreateRouteRequest(string Code, string Name, string? TerritoryCode = null);
public sealed record CreateManifestRequest(Guid WarehouseId, Guid VehicleId, Guid RouteId, string DriverName, IReadOnlyList<ManifestStopItem> Stops);
public sealed record RecordPodRequest(Guid DeliveryOrderId, PodStatus Status, string? RecipientName, string? RejectionReason = null);

public static class WmsDistributionEndpoints
{
    public static void MapPhase8WmsDistributionEndpoints(this RouteGroupBuilder v1)
    {
        var wms = v1.MapGroup("/wms");

        wms.MapPost("/bins", async (HttpContext http, CreateBinRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsWrite, req.WarehouseId, async p =>
            {
                var res = await service.CreateBinAsync(p.TenantId, req.WarehouseId, req.ZoneCode, req.BinCode, req.BinType, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.bin.created", "WarehouseBin", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/wms/bins/{res.Value.Id}", res.Value);
            }));

        wms.MapPost("/putaway", async (HttpContext http, CreatePutawayRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsExecute, req.WarehouseId, async p =>
            {
                var res = await service.CreatePutawayTaskAsync(p.TenantId, req.WarehouseId, req.TargetBinId, req.ProductId, req.LotNo, req.ExpiryDate, req.Qty, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.putaway.created", "PutawayTask", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/wms/putaway/{res.Value.Id}", res.Value);
            }));

        wms.MapPost("/putaway/{taskId:guid}/confirm", async (HttpContext http, Guid taskId, ConfirmPutawayRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsExecute, null, async p =>
            {
                var res = await service.ConfirmPutawayAsync(p.TenantId, taskId, req.ScannedBinCode, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.putaway.confirmed", "PutawayTask", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Ok(res.Value);
            }));

        wms.MapPost("/picks", async (HttpContext http, CreatePickTaskRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsExecute, req.WarehouseId, async p =>
            {
                var res = await service.CreateFefoPickTaskAsync(p.TenantId, req.WarehouseId, req.SourceDocId, req.ProductId, req.RequestedQty, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.pick.created", "PickTask", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/wms/picks/{res.Value.Id}", res.Value);
            }));

        wms.MapPost("/picks/{pickTaskId:guid}/confirm", async (HttpContext http, Guid pickTaskId, ConfirmPickRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsExecute, null, async p =>
            {
                var res = await service.ConfirmPickTaskAsync(p.TenantId, pickTaskId, req.ScannedBinCodes, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.pick.confirmed", "PickTask", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Ok(res.Value);
            }));

        wms.MapPost("/packing-slips", async (HttpContext http, CreatePackingSlipRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsExecute, null, async p =>
            {
                var res = await service.CreatePackingSlipAsync(p.TenantId, req.PickTaskId, req.PackageCode, req.GrossWeightKg, req.VolumeM3, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.packing_slip.created", "PackingSlip", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/wms/packing-slips/{res.Value.Id}", res.Value);
            }));

        wms.MapPost("/cycle-counts", async (HttpContext http, RecordCycleCountRequest req, WarehouseService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsExecute, req.WarehouseId, async p =>
            {
                var res = await service.RecordCycleCountAsync(p.TenantId, req.WarehouseId, req.BinId, req.ProductId, req.LotNo, req.CountedQty, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "wms.cycle_count.recorded", "CycleCount", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/wms/cycle-counts/{res.Value.Id}", res.Value);
            }));

        wms.MapGet("/bins", async (HttpContext http, Guid? warehouseId, WarehouseService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsRead, warehouseId, async p =>
                Results.Ok(await service.ListBinsAsync(p.TenantId, warehouseId, ct))));

        wms.MapGet("/putaway", async (HttpContext http, Guid? warehouseId, WarehouseService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsRead, warehouseId, async p =>
                Results.Ok(await service.ListPutawayTasksAsync(p.TenantId, warehouseId, ct))));

        wms.MapGet("/picks", async (HttpContext http, Guid? warehouseId, WarehouseService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsRead, warehouseId, async p =>
                Results.Ok(await service.ListPickTasksAsync(p.TenantId, warehouseId, ct))));

        wms.MapGet("/bin-stocks", async (HttpContext http, Guid warehouseId, Guid productId, WarehouseService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.WmsRead, warehouseId, async p =>
                Results.Ok(await service.ListProductBinStocksAsync(p.TenantId, warehouseId, productId, ct))));

        var dist = v1.MapGroup("/distribution");

        dist.MapGet("/vehicles", async (HttpContext http, DistributionService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionRead, null, async p =>
                Results.Ok(await service.ListVehiclesAsync(p.TenantId, ct))));

        dist.MapPost("/vehicles", async (HttpContext http, CreateVehicleRequest req, DistributionService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionWrite, null, async p =>
            {
                var res = await service.CreateVehicleAsync(p.TenantId, req.PlateNumber, req.VehicleType, req.MaxWeightKg, req.MaxVolumeM3, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "distribution.vehicle.created", "Vehicle", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/distribution/vehicles/{res.Value.Id}", res.Value);
            }));

        dist.MapGet("/routes", async (HttpContext http, DistributionService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionRead, null, async p =>
                Results.Ok(await service.ListRoutesAsync(p.TenantId, ct))));

        dist.MapPost("/routes", async (HttpContext http, CreateRouteRequest req, DistributionService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionWrite, null, async p =>
            {
                var res = await service.CreateRouteAsync(p.TenantId, req.Code, req.Name, req.TerritoryCode, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "distribution.route.created", "Route", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/distribution/routes/{res.Value.Id}", res.Value);
            }));

        dist.MapGet("/manifests", async (HttpContext http, DistributionService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionRead, null, async p =>
                Results.Ok(await service.ListManifestsAsync(p.TenantId, ct))));

        dist.MapPost("/manifests", async (HttpContext http, CreateManifestRequest req, DistributionService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionDispatch, req.WarehouseId, async p =>
            {
                var res = await service.CreateDispatchManifestAsync(p.TenantId, req.WarehouseId, req.VehicleId, req.RouteId, req.DriverName, req.Stops, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "distribution.manifest.dispatched", "DispatchManifest", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/distribution/manifests/{res.Value.Id}", res.Value);
            }));

        dist.MapPost("/manifests/{manifestId:guid}/pod", async (HttpContext http, Guid manifestId, RecordPodRequest req, DistributionService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionPod, null, async p =>
            {
                var res = await service.RecordPodAsync(p.TenantId, manifestId, req.DeliveryOrderId, req.Status, req.RecipientName, req.RejectionReason, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "distribution.pod.recorded", "ProofOfDelivery", res.Value!.Id.ToString(), res.Value, req.RejectionReason, ct);
                return Results.Created($"/api/v1/distribution/manifests/{manifestId}/pod/{res.Value.Id}", res.Value);
            }));

        dist.MapGet("/outbox", async (HttpContext http, DistributionService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.DistributionRead, null, async p =>
                Results.Ok(await service.ListOutboxAsync(p.TenantId, ct))));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Guid? warehouseId, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null) return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");

        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId, targetWarehouseId: warehouseId))
        {
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{permission}' permission or warehouse scope.");
        }

        return await action(principal);
    }

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, string? reason, CancellationToken ct) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action, entityType, entityId, null, System.Text.Json.JsonSerializer.Serialize(payload), reason, ct);

    private static IResult MapError(HttpContext http, string code, string detail)
    {
        var status = code is "WMS_BIN_SCAN_MISMATCH"
            or "WMS_INSUFFICIENT_BIN_STOCK"
            or "WMS_DUPLICATE_BIN"
            or "WMS_PICK_NOT_COMPLETED"
            or "WMS_EXPIRY_CONFLICT"
            or "WMS_DUPLICATE_PACKING_SLIP"
            or "WMS_BIN_INACTIVE"
            or "DIST_VEHICLE_OVERLOAD"
            or "DIST_DUPLICATE_VEHICLE"
            or "DIST_DUPLICATE_ROUTE"
            or "DIST_VEHICLE_BUSY"
            or "DIST_VEHICLE_INACTIVE"
            or "DIST_ROUTE_INACTIVE"
            or "DIST_MANIFEST_COMPLETED"
            or "DIST_DUPLICATE_POD"
            or "DIST_DUPLICATE_STOP"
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
