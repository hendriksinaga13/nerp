using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record PostReceiptRequest(
    Guid WarehouseId,
    Guid ProductId,
    decimal Qty,
    decimal UnitCost,
    string CurrencyCode = "IDR",
    CostingMethod CostingMethod = CostingMethod.MovingWeightedAverage,
    ItemTrackingRequirement TrackingRequirement = ItemTrackingRequirement.None,
    string? LotNo = null,
    DateOnly? ExpiryDate = null,
    string? SerialNo = null,
    string SourceDocType = "GOODS_RECEIPT",
    string SourceDocId = "MANUAL",
    string? IdempotencyKey = null);

public sealed record PostIssueRequest(
    Guid WarehouseId,
    Guid ProductId,
    decimal Qty,
    string CurrencyCode = "IDR",
    CostingMethod CostingMethod = CostingMethod.MovingWeightedAverage,
    ItemTrackingRequirement TrackingRequirement = ItemTrackingRequirement.None,
    string? LotNo = null,
    DateOnly? ExpiryDate = null,
    string? SerialNo = null,
    string SourceDocType = "DELIVERY_ISSUE",
    string SourceDocId = "MANUAL",
    string? IdempotencyKey = null,
    bool RequestNegativeOverride = false,
    string? ReasonCode = null);

public sealed record ReserveStockRequest(Guid WarehouseId, Guid ProductId, string? LotNo, decimal Qty, string? IdempotencyKey = null);
public sealed record IssueTransferRequest(Guid SourceWarehouseId, Guid DestinationWarehouseId, Guid ProductId, string? LotNo, decimal Qty, string CurrencyCode = "IDR", CostingMethod CostingMethod = CostingMethod.MovingWeightedAverage, string? IdempotencyKey = null);
public sealed record ReceiveTransferRequest(decimal ReceivedQty, string? ShortageReason = null, string? IdempotencyKey = null);
public sealed record AdjustmentRequest(Guid WarehouseId, Guid ProductId, string? LotNo, decimal QtyDelta, decimal UnitCost, string CurrencyCode = "IDR", StockBucket Bucket = StockBucket.OnHand, string ReasonCode = "", string? IdempotencyKey = null);
public sealed record ReversalRequest(Guid EntryId, string ReasonCode, string? IdempotencyKey = null);

public static class InventoryEndpoints
{
    public static void MapPhase4InventoryEndpoints(this RouteGroupBuilder v1)
    {
        var inv = v1.MapGroup("/inventory");

        inv.MapPost("/receipts", async (HttpContext http, PostReceiptRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryPost, req.WarehouseId, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.PostReceiptAsync(new StockReceiptCommand(
                    p.TenantId, req.WarehouseId, req.ProductId, req.Qty, req.UnitCost, req.CurrencyCode,
                    req.CostingMethod, req.TrackingRequirement, req.LotNo, req.ExpiryDate, req.SerialNo,
                    req.SourceDocType, req.SourceDocId, idemKey, http.TraceIdentifier, p.Username), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.receipt.posted", "StockLedgerEntry", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/inventory/ledger/{res.Value.Id}", res.Value);
            }));

        inv.MapPost("/issues", async (HttpContext http, PostIssueRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryPost, req.WarehouseId, async p =>
            {
                // ADR-011: Controlled negative stock override requires explicit inventory:negative:override permission
                if (req.RequestNegativeOverride && !ScopedAuthorizationEvaluator.IsAuthorized(p, PermissionCodes.InventoryNegativeOverride, p.TenantId, targetWarehouseId: req.WarehouseId))
                {
                    return Problem(http, StatusCodes.Status403Forbidden, "INV_NEGATIVE_OVERRIDE_FORBIDDEN", "Actor lacks inventory:negative:override permission.");
                }

                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.PostIssueAsync(new StockIssueCommand(
                    p.TenantId, req.WarehouseId, req.ProductId, req.Qty, req.CurrencyCode,
                    req.CostingMethod, req.TrackingRequirement, req.LotNo, req.ExpiryDate, req.SerialNo,
                    req.SourceDocType, req.SourceDocId, idemKey, http.TraceIdentifier, p.Username,
                    req.RequestNegativeOverride, req.ReasonCode), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform,
                    req.RequestNegativeOverride ? "inventory.issue.posted_negative_override" : "inventory.issue.posted",
                    "StockLedgerEntry", res.Value!.Id.ToString(), res.Value, req.ReasonCode, ct);
                return Results.Created($"/api/v1/inventory/ledger/{res.Value.Id}", res.Value);
            }));

        inv.MapPost("/reservations", async (HttpContext http, ReserveStockRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryReserve, req.WarehouseId, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.ReserveStockAsync(new StockReservationCommand(p.TenantId, req.WarehouseId, req.ProductId, req.LotNo, req.Qty, idemKey, http.TraceIdentifier, p.Username), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.stock.reserved", "StockBalance", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Ok(res.Value);
            }));

        inv.MapPost("/reservations/release", async (HttpContext http, ReserveStockRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryReserve, req.WarehouseId, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.ReleaseReservationAsync(new StockReservationCommand(p.TenantId, req.WarehouseId, req.ProductId, req.LotNo, req.Qty, idemKey, http.TraceIdentifier, p.Username), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.stock.reservation_released", "StockBalance", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Ok(res.Value);
            }));

        inv.MapPost("/transfers/issue", async (HttpContext http, IssueTransferRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryTransfer, req.SourceWarehouseId, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.IssueTransferAsync(new TransferIssueCommand(
                    p.TenantId, req.SourceWarehouseId, req.DestinationWarehouseId, req.ProductId, req.LotNo, req.Qty,
                    req.CurrencyCode, req.CostingMethod, idemKey, http.TraceIdentifier, p.Username), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.transfer.issued", "StockTransfer", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/inventory/transfers/{res.Value.Id}", res.Value);
            }));

        inv.MapPost("/transfers/{transferId:guid}/receive", async (HttpContext http, Guid transferId, ReceiveTransferRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryTransfer, null, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.ReceiveTransferAsync(new TransferReceiveCommand(
                    p.TenantId, transferId, req.ReceivedQty, req.ShortageReason, idemKey, http.TraceIdentifier, p.Username), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.transfer.received", "StockTransfer", res.Value!.Id.ToString(), res.Value, req.ShortageReason, ct);
                return Results.Ok(res.Value);
            }));

        inv.MapPost("/adjustments", async (HttpContext http, AdjustmentRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryAdjust, req.WarehouseId, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.PostAdjustmentAsync(new StockAdjustmentCommand(
                    p.TenantId, req.WarehouseId, req.ProductId, req.LotNo, req.QtyDelta, req.UnitCost,
                    req.CurrencyCode, req.Bucket, req.ReasonCode, idemKey, http.TraceIdentifier, p.Username), ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.adjustment.posted", "StockLedgerEntry", res.Value!.Id.ToString(), res.Value, req.ReasonCode, ct);
                return Results.Created($"/api/v1/inventory/ledger/{res.Value.Id}", res.Value);
            }));

        inv.MapPost("/reversals", async (HttpContext http, ReversalRequest req, InventoryService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryReverse, null, async p =>
            {
                var idemKey = ResolveIdempotencyKey(http, req.IdempotencyKey);
                var res = await service.ReverseEntryAsync(p.TenantId, req.EntryId, req.ReasonCode, idemKey, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "inventory.ledger.reversed", "StockLedgerEntry", res.Value!.Id.ToString(), res.Value, req.ReasonCode, ct);
                return Results.Created($"/api/v1/inventory/ledger/{res.Value.Id}", res.Value);
            }));

        inv.MapGet("/balances", async (HttpContext http, Guid? warehouseId, Guid? productId, InventoryService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryRead, warehouseId, async p =>
                Results.Ok(await service.ListBalancesAsync(p.TenantId, warehouseId, productId, ct))));

        inv.MapGet("/ledger", async (HttpContext http, Guid? warehouseId, Guid? productId, InventoryService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryRead, warehouseId, async p =>
                Results.Ok(await service.ListLedgerAsync(p.TenantId, warehouseId, productId, ct))));

        inv.MapGet("/reconcile", async (HttpContext http, Guid warehouseId, Guid productId, InventoryService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryRead, warehouseId, async p =>
                Results.Ok(await service.ReconcileAsync(p.TenantId, warehouseId, productId, ct))));

        inv.MapGet("/outbox", async (HttpContext http, InventoryService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.InventoryRead, null, async p =>
                Results.Ok(await service.ListOutboxAsync(p.TenantId, ct))));
    }

    private static string ResolveIdempotencyKey(HttpContext http, string? bodyKey)
    {
        if (!string.IsNullOrWhiteSpace(bodyKey)) return bodyKey.Trim();
        return http.Request.Headers["Idempotency-Key"].ToString().Trim();
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Guid? warehouseId, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
        {
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
        }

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
        var status = code.Contains("INSUFFICIENT", StringComparison.Ordinal)
            || code is "INV_ALREADY_REVERSED" or "INV_CANNOT_REVERSE_REVERSAL" or "INV_CURRENCY_MISMATCH"
                or "INV_EXPIRY_CONFLICT" or "INV_DUPLICATE_SERIAL" or "INV_SERIAL_NOT_AVAILABLE"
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
