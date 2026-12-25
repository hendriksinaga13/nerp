using System.Text.Json;
using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.Sales.Application;

namespace NERP.Api.Endpoints;

public sealed record CreateSalesCartApiRequest(Guid LegalEntityId, Guid BranchId, Guid? CustomerId = null, string SalesChannel = "DESKTOP", string CurrencyCode = "IDR", Guid? ContractId = null, DateTimeOffset? TransactionAt = null);
public sealed record AddSalesCartLineApiRequest(Guid ProductId, Guid UomId, decimal Quantity, string? Notes = null);
public sealed record UpdateSalesCartLineQtyApiRequest(decimal Quantity);
public sealed record SubmitSalesCartApiRequest(int ExpectedRevision, string IdempotencyKey, string DocumentType = "SALES_ORDER", Guid? DocumentId = null);
public sealed record LockSalesSnapshotApiRequest(string TargetStatus = "Confirmed");
public sealed record RequestSalesOverrideApiRequest(int LineNo, string OverrideType, decimal RequestedAmount, string ReasonCode, string? Comment = null);
public sealed record ReviewSalesOverrideApiRequest(bool Approve);
public sealed record CreateSalesReturnLinkApiRequest(Guid OriginalSnapshotId, int OriginalLineNo, Guid? ReturnDocumentId, decimal ReturnedQty);

public static class SalesCommercialEndpoints
{
    public static void MapSalesCommercialEndpoints(this RouteGroupBuilder v1)
    {
        var carts = v1.MapGroup("/sales/carts");
        var snaps = v1.MapGroup("/sales/commercial-snapshots");

        carts.MapPost("", async (HttpContext http, CreateSalesCartApiRequest req, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, async p =>
            {
                var res = await svc.CreateCartAsync(p.TenantId, req.LegalEntityId, req.BranchId, req.CustomerId, req.SalesChannel, req.CurrencyCode, req.ContractId, req.TransactionAt, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/sales/carts/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        carts.MapGet("/{cartId:guid}", async (HttpContext http, Guid cartId, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, async p =>
            {
                var found = await svc.GetCartWithLinesAsync(p.TenantId, cartId, ct);
                return found is not null ? Results.Ok(new { cart = found.Value.Cart, lines = found.Value.Lines }) : MapError(http, "NOT_FOUND", "Sales cart not found.");
            }));

        carts.MapPost("/{cartId:guid}/lines", async (HttpContext http, Guid cartId, AddSalesCartLineApiRequest req, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, async p =>
            {
                var res = await svc.AddCartLineAsync(p.TenantId, cartId, req.ProductId, req.UomId, req.Quantity, req.Notes, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/sales/carts/{cartId}/lines/{res.Value.Line.LineNo}", new { cart = res.Value.Cart, line = res.Value.Line }) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        carts.MapPatch("/{cartId:guid}/lines/{lineNo:int}", async (HttpContext http, Guid cartId, int lineNo, UpdateSalesCartLineQtyApiRequest req, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, async p =>
            {
                var res = await svc.UpdateCartLineQuantityAsync(p.TenantId, cartId, lineNo, req.Quantity, p.Username, ct);
                return res.IsSuccess ? Results.Ok(new { cart = res.Value.Cart, line = res.Value.Line }) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        carts.MapPost("/{cartId:guid}/evaluate", async (HttpContext http, Guid cartId, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, async p =>
            {
                var res = await svc.EvaluateCartAsync(p.TenantId, cartId, p.Username, http.TraceIdentifier, persistPromotionAudit: false, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        carts.MapPost("/{cartId:guid}/submit", async (HttpContext http, Guid cartId, SubmitSalesCartApiRequest req, SalesCommercialOrchestrationService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, async p =>
            {
                var docId = req.DocumentId ?? Guid.NewGuid();
                var res = await svc.SubmitCartToSnapshotAsync(p.TenantId, cartId, req.ExpectedRevision, req.IdempotencyKey, req.DocumentType, docId, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.commercial_snapshot.submitted", "SalesCommercialSnapshot", res.Value!.Snapshot.Id.ToString(), new { snapshotId = res.Value.Snapshot.Id, cartId, res.Value.Snapshot.NetPayable, res.Value.Snapshot.ResultHash }, ct);
                return Results.Created($"/api/v1/sales/commercial-snapshots/{res.Value.Snapshot.Id}", res.Value);
            }));

        snaps.MapGet("", async (HttpContext http, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, async p =>
                Results.Ok(await svc.ListSnapshotsAsync(p.TenantId, ct))));

        snaps.MapGet("/{snapshotId:guid}", async (HttpContext http, Guid snapshotId, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, async p =>
            {
                var detail = await svc.GetSnapshotDetailAsync(p.TenantId, snapshotId, ct);
                return detail is not null ? Results.Ok(detail) : MapError(http, "NOT_FOUND", "Commercial snapshot not found.");
            }));

        snaps.MapPost("/{snapshotId:guid}/lock", async (HttpContext http, Guid snapshotId, LockSalesSnapshotApiRequest? req, SalesCommercialOrchestrationService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, async p =>
            {
                var res = await svc.LockSnapshotAsync(p.TenantId, snapshotId, req?.TargetStatus ?? "Confirmed", p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.commercial_snapshot.locked", "SalesCommercialSnapshot", snapshotId.ToString(), new { snapshotId, res.Value!.DocumentStatus, res.Value.LockedAtUtc }, ct);
                return Results.Ok(res.Value);
            }));

        // Wave SPI-5: Governed Override (Maker-Checker SoD + Mandatory Recalculation) & Return Lineage
        snaps.MapPost("/{snapshotId:guid}/overrides", async (HttpContext http, Guid snapshotId, RequestSalesOverrideApiRequest req, SalesCommercialOrchestrationService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, async p =>
            {
                var res = await svc.RequestCommercialOverrideAsync(p.TenantId, snapshotId, req.LineNo, req.OverrideType, req.RequestedAmount, req.ReasonCode, req.Comment, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.commercial_override.requested", "SalesCommercialOverride", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/sales/commercial-overrides/{res.Value.Id}", res.Value);
            }));

        v1.MapPost("/sales/commercial-overrides/{overrideId:guid}/review", async (HttpContext http, Guid overrideId, ReviewSalesOverrideApiRequest req, SalesCommercialOrchestrationService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesDiscountApprove, async p =>
            {
                var res = await svc.ReviewCommercialOverrideAsync(p.TenantId, overrideId, req.Approve, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, req.Approve ? "sales.commercial_override.approved" : "sales.commercial_override.rejected", "SalesCommercialOverride", overrideId.ToString(), res.Value.Override, ct);
                return Results.Ok(new { overrideRecord = res.Value.Override, updatedSnapshot = res.Value.UpdatedSnapshot });
            }));

        v1.MapPost("/sales/commercial-returns", async (HttpContext http, CreateSalesReturnLinkApiRequest req, SalesCommercialOrchestrationService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesReturnPost, async p =>
            {
                var retDocId = req.ReturnDocumentId ?? Guid.NewGuid();
                var res = await svc.CreateCommercialReturnLinkAsync(p.TenantId, req.OriginalSnapshotId, req.OriginalLineNo, retDocId, req.ReturnedQty, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.commercial_return.linked", "SalesReturnCommercialLink", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/sales/commercial-snapshots/{req.OriginalSnapshotId}/returns/{res.Value.Id}", res.Value);
            }));

        snaps.MapGet("/{snapshotId:guid}/returns", async (HttpContext http, Guid snapshotId, SalesCommercialOrchestrationService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, async p =>
                Results.Ok(await svc.ListReturnLinksAsync(p.TenantId, snapshotId, ct))));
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
        "NOT_FOUND" or "SALES_PRICE_NOT_FOUND" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "FORBIDDEN" or "SALES_SOD_VIOLATION" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "SALES_CALCULATION_STALE" or "SALES_SNAPSHOT_IMMUTABLE" or "SALES_IDEMPOTENCY_CONFLICT"
            => Problem(http, StatusCodes.Status409Conflict, code, message),
        "SALES_PROMOTION_EVALUATION_FAILED" or "SALES_TAX_CALCULATION_FAILED"
            => Problem(http, StatusCodes.Status422UnprocessableEntity, code, message),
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
