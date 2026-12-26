using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.Sales.Application;

namespace NERP.Api.Endpoints;

public sealed record SetSalesPolicyRequest(Guid LegalEntityId, decimal MaxDiscountPercent, decimal DefaultTaxRatePercent, string CurrencyCode = "IDR");
public sealed record CreateQuotationRequest(Guid LegalEntityId, Guid BranchId, Guid WarehouseId, Guid CustomerId, Guid PriceListId, DateTimeOffset ValidUntilUtc, decimal? TaxRateOverride, IReadOnlyList<SalesLineInput> Lines);
public sealed record CreateSalesOrderRequest(Guid LegalEntityId, Guid BranchId, Guid WarehouseId, Guid CustomerId, Guid PriceListId, decimal? TaxRateOverride, IReadOnlyList<SalesLineInput> Lines);
public sealed record SalesReasonRequest(string Reason);
public sealed record PostDeliveryOrderRequest(IReadOnlyList<PostDeliveryLineInput> Lines, string? IdempotencyKey = null);
public sealed record PostSalesInvoiceRequest(Guid SalesOrderId, IReadOnlyList<PostSalesInvoiceLineInput> Lines, string? IdempotencyKey = null);
public sealed record PostSalesReturnRequest(Guid SalesOrderId, IReadOnlyList<PostSalesReturnLineInput> Lines, string Reason, string? IdempotencyKey = null);

public static class SalesEndpoints
{
    public static void MapPhase6SalesEndpoints(this RouteGroupBuilder v1)
    {
        var sales = v1.MapGroup("/sales");

        sales.MapGet("/policy", async (HttpContext http, Guid legalEntityId, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, legalEntityId, null, async p =>
                Results.Ok(await service.GetPolicyAsync(p.TenantId, legalEntityId, ct))));

        sales.MapPut("/policy", async (HttpContext http, SetSalesPolicyRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesDiscountApprove, req.LegalEntityId, null, async p =>
            {
                var before = await service.GetPolicyAsync(p.TenantId, req.LegalEntityId, ct);
                var res = await service.SetPolicyAsync(p.TenantId, req.LegalEntityId, req.MaxDiscountPercent, req.DefaultTaxRatePercent, req.CurrencyCode, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.policy.updated", "SalesPolicy", req.LegalEntityId.ToString(), res.Value!, null, ct, beforePayload: before);
                return Results.Ok(res.Value);
            }));

        sales.MapPost("/quotations", async (HttpContext http, CreateQuotationRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesQuotationWrite, req.LegalEntityId, req.BranchId, async p =>
            {
                var res = await service.CreateQuotationAsync(p.TenantId, req.LegalEntityId, req.BranchId, req.WarehouseId, req.CustomerId, req.PriceListId, req.ValidUntilUtc, req.TaxRateOverride, req.Lines, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.quotation.created", "SalesQuotation", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/sales/quotations/{res.Value.Id}", res.Value);
            }));

        sales.MapPost("/quotations/{quotationId:guid}/convert", async (HttpContext http, Guid quotationId, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, null, null, async p =>
            {
                var res = await service.ConvertQuotationToOrderAsync(p.TenantId, quotationId, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.quotation.converted", "SalesOrder", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/sales/orders/{res.Value.Id}", res.Value);
            }));

        sales.MapGet("/orders", async (HttpContext http, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, null, null, async p =>
                Results.Ok(await service.ListOrdersAsync(p.TenantId, ct))));

        sales.MapPost("/orders", async (HttpContext http, CreateSalesOrderRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, req.LegalEntityId, req.BranchId, async p =>
            {
                var res = await service.CreateSalesOrderAsync(p.TenantId, req.LegalEntityId, req.BranchId, req.WarehouseId, req.CustomerId, req.PriceListId, null, req.TaxRateOverride, req.Lines, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.order.created", "SalesOrder", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/sales/orders/{res.Value.Id}", res.Value);
            }));

        sales.MapPost("/orders/{orderId:guid}/approve-discount", async (HttpContext http, Guid orderId, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesDiscountApprove, null, null, async p =>
            {
                var res = await service.ApproveDiscountAsync(p.TenantId, orderId, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.order.discount_approved", "SalesOrder", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Ok(res.Value);
            }));

        sales.MapPost("/orders/{orderId:guid}/release-credit-hold", async (HttpContext http, Guid orderId, SalesReasonRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesCreditOverride, null, null, async p =>
            {
                var res = await service.ReleaseCreditHoldAsync(p.TenantId, orderId, req.Reason, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.order.credit_hold_released", "SalesOrder", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Ok(res.Value);
            }));

        sales.MapPost("/orders/{orderId:guid}/cancel", async (HttpContext http, Guid orderId, SalesReasonRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesOrderWrite, null, null, async p =>
            {
                var res = await service.CancelSalesOrderAsync(p.TenantId, orderId, req.Reason, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.order.cancelled", "SalesOrder", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Ok(res.Value);
            }));

        sales.MapPost("/orders/{orderId:guid}/deliveries", async (HttpContext http, Guid orderId, PostDeliveryOrderRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesDeliveryPost, null, null, async p =>
            {
                var idemKey = !string.IsNullOrWhiteSpace(req.IdempotencyKey) ? req.IdempotencyKey.Trim() : http.Request.Headers["Idempotency-Key"].ToString().Trim();
                var res = await service.PostDeliveryOrderAsync(p.TenantId, orderId, req.Lines, idemKey, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.delivery.posted", "DeliveryOrder", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/sales/deliveries/{res.Value.Id}", res.Value);
            }));

        sales.MapPost("/invoices", async (HttpContext http, PostSalesInvoiceRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesInvoicePost, null, null, async p =>
            {
                var idemKey = !string.IsNullOrWhiteSpace(req.IdempotencyKey) ? req.IdempotencyKey.Trim() : http.Request.Headers["Idempotency-Key"].ToString().Trim();
                var res = await service.PostSalesInvoiceAsync(p.TenantId, req.SalesOrderId, req.Lines, http.TraceIdentifier, p.Username, ct, string.IsNullOrWhiteSpace(idemKey) ? null : idemKey);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.invoice.posted", "SalesInvoice", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/sales/invoices/{res.Value.Id}", res.Value);
            }));

        sales.MapPost("/returns", async (HttpContext http, PostSalesReturnRequest req, SalesService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesReturnPost, null, null, async p =>
            {
                var idemKey = !string.IsNullOrWhiteSpace(req.IdempotencyKey) ? req.IdempotencyKey.Trim() : http.Request.Headers["Idempotency-Key"].ToString().Trim();
                var res = await service.PostSalesReturnAsync(p.TenantId, req.SalesOrderId, req.Lines, req.Reason, idemKey, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "sales.return.posted", "SalesReturn", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Created($"/api/v1/sales/returns/{res.Value.Id}", res.Value);
            }));

        sales.MapGet("/quotations", async (HttpContext http, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, null, null, async p =>
                Results.Ok(await service.ListQuotationsAsync(p.TenantId, ct))));

        sales.MapGet("/deliveries", async (HttpContext http, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, null, null, async p =>
                Results.Ok(await service.ListDeliveriesAsync(p.TenantId, ct))));

        sales.MapGet("/invoices", async (HttpContext http, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, null, null, async p =>
                Results.Ok(await service.ListInvoicesAsync(p.TenantId, ct))));

        sales.MapGet("/returns", async (HttpContext http, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, null, null, async p =>
                Results.Ok(await service.ListReturnsAsync(p.TenantId, ct))));

        sales.MapGet("/outbox", async (HttpContext http, SalesService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SalesRead, null, null, async p =>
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
        var status = code == "SALES_SOD_VIOLATION"
            ? StatusCodes.Status403Forbidden
            : code is "SALES_QUOTATION_EXPIRED" or "SALES_QUOTATION_ALREADY_CONVERTED" or "SALES_ORDER_HAS_DELIVERIES"
                or "SALES_OVER_DELIVERY" or "SALES_OVER_INVOICE" or "SALES_ORDER_NOT_DELIVERABLE"
                or "SALES_ORDER_NOT_PENDING_DISCOUNT" or "SALES_ORDER_NOT_ON_CREDIT_HOLD"
                or "SALES_ORDER_INVALID_STATUS" or "SALES_ORDER_NOT_INVOICEABLE" or "SALES_CUSTOMER_INACTIVE"
                || code.Contains("INSUFFICIENT", StringComparison.Ordinal)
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
