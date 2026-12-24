using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Procurement.Domain;

namespace NERP.Api.Endpoints;

public sealed record SetProcurementPolicyRequest(Guid LegalEntityId, decimal ApprovalThresholdAmount, decimal PriceVarianceTolerancePercent, string CurrencyCode = "IDR");
public sealed record CreatePrRequest(Guid LegalEntityId, Guid BranchId, IReadOnlyList<RequisitionLine> Lines, string? Notes = null);
public sealed record CreatePoRequest(Guid LegalEntityId, Guid BranchId, Guid WarehouseId, Guid SupplierId, Guid? RequisitionId, string CurrencyCode, decimal ExchangeRate, IReadOnlyList<CreatePoLineInput> Lines);
public sealed record CloseReasonRequest(string Reason);
public sealed record PostGrnRequest(IReadOnlyList<PostGrnLineInput> Lines, string? IdempotencyKey = null);
public sealed record PostSupplierInvoiceRequest(Guid PurchaseOrderId, string SupplierInvoiceNo, IReadOnlyList<PostInvoiceLineInput> Lines);
public sealed record ApproveVarianceRequest(string Reason);
public sealed record PostPurchaseReturnRequest(Guid PurchaseOrderId, IReadOnlyList<PostReturnLineInput> Lines, string Reason, string? IdempotencyKey = null);

public static class ProcurementEndpoints
{
    public static void MapPhase5ProcurementEndpoints(this RouteGroupBuilder v1)
    {
        var proc = v1.MapGroup("/procurement");

        proc.MapGet("/policy", async (HttpContext http, Guid legalEntityId, ProcurementService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementRead, legalEntityId, null, async p =>
                Results.Ok(await service.GetPolicyAsync(p.TenantId, legalEntityId, ct))));

        proc.MapPut("/policy", async (HttpContext http, SetProcurementPolicyRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementPoApprove, req.LegalEntityId, null, async p =>
            {
                var before = await service.GetPolicyAsync(p.TenantId, req.LegalEntityId, ct);
                var res = await service.SetPolicyAsync(p.TenantId, req.LegalEntityId, req.ApprovalThresholdAmount, req.PriceVarianceTolerancePercent, req.CurrencyCode, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.policy.updated", "ProcurementPolicy", req.LegalEntityId.ToString(), res.Value!, null, ct, beforePayload: before);
                return Results.Ok(res.Value);
            }));

        proc.MapPost("/requisitions", async (HttpContext http, CreatePrRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementPrWrite, req.LegalEntityId, req.BranchId, async p =>
            {
                var res = await service.CreateRequisitionAsync(p.TenantId, req.LegalEntityId, req.BranchId, req.Lines, req.Notes, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.pr.created", "PurchaseRequisition", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/procurement/requisitions/{res.Value.Id}", res.Value);
            }));

        proc.MapGet("/purchase-orders", async (HttpContext http, ProcurementService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementRead, null, null, async p =>
                Results.Ok(await service.ListPurchaseOrdersAsync(p.TenantId, ct))));

        proc.MapPost("/purchase-orders", async (HttpContext http, CreatePoRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementPoWrite, req.LegalEntityId, req.BranchId, async p =>
            {
                var res = await service.CreatePurchaseOrderAsync(
                    p.TenantId, req.LegalEntityId, req.BranchId, req.WarehouseId, req.SupplierId,
                    req.RequisitionId, req.CurrencyCode, req.ExchangeRate, req.Lines, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.po.created", "PurchaseOrder", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/procurement/purchase-orders/{res.Value.Id}", res.Value);
            }));

        proc.MapPost("/purchase-orders/{poId:guid}/approve", async (HttpContext http, Guid poId, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementPoApprove, null, null, async p =>
            {
                var res = await service.ApprovePurchaseOrderAsync(p.TenantId, poId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.po.approved", "PurchaseOrder", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Ok(res.Value);
            }));

        proc.MapPost("/purchase-orders/{poId:guid}/cancel", async (HttpContext http, Guid poId, CloseReasonRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementPoWrite, null, null, async p =>
            {
                var res = await service.CancelPurchaseOrderAsync(p.TenantId, poId, req.Reason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.po.cancelled", "PurchaseOrder", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Ok(res.Value);
            }));

        proc.MapPost("/purchase-orders/{poId:guid}/close-short", async (HttpContext http, Guid poId, CloseReasonRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementPoApprove, null, null, async p =>
            {
                var res = await service.CloseShortPurchaseOrderAsync(p.TenantId, poId, req.Reason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.po.closed_short", "PurchaseOrder", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Ok(res.Value);
            }));

        proc.MapPost("/purchase-orders/{poId:guid}/grns", async (HttpContext http, Guid poId, PostGrnRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementGrnPost, null, null, async p =>
            {
                var idemKey = !string.IsNullOrWhiteSpace(req.IdempotencyKey) ? req.IdempotencyKey.Trim() : http.Request.Headers["Idempotency-Key"].ToString().Trim();
                var res = await service.PostGoodsReceiptAsync(p.TenantId, poId, req.Lines, idemKey, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.grn.posted", "GoodsReceipt", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/procurement/grns/{res.Value.Id}", res.Value);
            }));

        proc.MapPost("/supplier-invoices", async (HttpContext http, PostSupplierInvoiceRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementInvoicePost, null, null, async p =>
            {
                var res = await service.PostSupplierInvoiceAsync(p.TenantId, req.PurchaseOrderId, req.SupplierInvoiceNo, req.Lines, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.invoice.posted", "SupplierInvoice", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/procurement/supplier-invoices/{res.Value.Id}", res.Value);
            }));

        proc.MapPost("/supplier-invoices/{invoiceId:guid}/approve-variance", async (HttpContext http, Guid invoiceId, ApproveVarianceRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementVarianceApprove, null, null, async p =>
            {
                var res = await service.ApproveInvoiceVarianceAsync(p.TenantId, invoiceId, req.Reason, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.invoice.variance_approved", "SupplierInvoice", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Ok(res.Value);
            }));

        proc.MapPost("/returns", async (HttpContext http, PostPurchaseReturnRequest req, ProcurementService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementReturnPost, null, null, async p =>
            {
                var idemKey = !string.IsNullOrWhiteSpace(req.IdempotencyKey) ? req.IdempotencyKey.Trim() : http.Request.Headers["Idempotency-Key"].ToString().Trim();
                var res = await service.PostPurchaseReturnAsync(p.TenantId, req.PurchaseOrderId, req.Lines, req.Reason, idemKey, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "procurement.return.posted", "PurchaseReturn", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Created($"/api/v1/procurement/returns/{res.Value.Id}", res.Value);
            }));

        proc.MapGet("/outbox", async (HttpContext http, ProcurementService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.ProcurementRead, null, null, async p =>
                Results.Ok(await service.ListOutboxAsync(p.TenantId, ct))));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Guid? legalEntityId, Guid? branchId, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null) return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");

        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId, legalEntityId, branchId))
        {
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{permission}' permission or organization scope.");
        }

        return await action(principal);
    }

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, string? reason, CancellationToken ct, object? beforePayload = null) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action,
            entityType,
            entityId,
            beforePayload is null ? null : System.Text.Json.JsonSerializer.Serialize(beforePayload),
            System.Text.Json.JsonSerializer.Serialize(payload),
            reason,
            ct);

    private static IResult MapError(HttpContext http, string code, string detail)
    {
        var status = code == "PROC_SOD_VIOLATION"
            ? StatusCodes.Status403Forbidden
            : code is "PROC_OVER_RECEIPT" or "PROC_PO_HAS_RECEIPTS" or "PROC_3WAY_QTY_EXCEEDED" or "PROC_PO_NOT_PENDING" or "PROC_PO_NOT_RECEIVABLE" or "PROC_PO_INVALID_STATUS" or "PROC_PO_NOT_INVOICEABLE"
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
