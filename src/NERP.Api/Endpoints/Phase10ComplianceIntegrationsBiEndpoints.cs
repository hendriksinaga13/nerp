using NERP.Api.Middleware;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.IntegrationsAndBi.Domain;

namespace NERP.Api.Endpoints;

public sealed record CreateTaxRuleRequest(
    string Code,
    string Name,
    TaxRuleType TaxType,
    decimal RatePercent,
    decimal DppFactorNumerator,
    decimal DppFactorDenominator,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc);

public sealed record IssueFakturPajakRequest(
    string NsfpNumber,
    string SourceInvoiceNumber,
    string SellerNpwp,
    string BuyerNpwp,
    string BuyerName,
    decimal TaxBaseAmount,
    DateTimeOffset TransactionDateUtc,
    string? PphRuleCode);

public sealed record CreatePromotionRequest(
    string Code,
    string Name,
    PromotionType PromoType,
    int Priority,
    bool IsStackable,
    decimal DiscountValue,
    int BuyQuantity,
    int FreeQuantity,
    decimal MinOrderAmount,
    decimal BudgetCap,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset EffectiveToUtc);

public sealed record EvaluatePromotionsRequest(
    decimal UnitPrice,
    int Quantity,
    DateTimeOffset OrderDateUtc,
    bool CommitBudgetUsage = true);

public sealed record RegisterWebhookRequest(
    string Name,
    string TargetUrl,
    string SigningSecret,
    IReadOnlyList<string> EventTypes,
    int MaxRetries = 3,
    int BaseBackoffSeconds = 30);

public sealed record EnqueueWebhookEventRequest(string EventType, string PayloadJson);
public sealed record RecordWebhookAttemptRequest(bool Succeeded, string? ErrorMessage);
public sealed record InboundConnectorRequest(string SourceSystem, string ExternalEventId, string EventType, string PayloadJson);

public static class Phase10ComplianceIntegrationsBiEndpoints
{
    public static void MapPhase10Endpoints(this RouteGroupBuilder v1)
    {
        var tax = v1.MapGroup("/tax");

        tax.MapGet("/rules", async (HttpContext http, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.TaxManage, async p => Results.Ok(await svc.ListTaxRulesAsync(p.TenantId, ct))));

        tax.MapPost("/rules", async (HttpContext http, CreateTaxRuleRequest req, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.TaxManage, async p =>
            {
                var res = await svc.CreateTaxRuleAsync(
                    p.TenantId, req.Code, req.Name, req.TaxType, req.RatePercent,
                    req.DppFactorNumerator, req.DppFactorDenominator, req.EffectiveFromUtc, req.EffectiveToUtc, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);
            }));

        tax.MapGet("/faktur-pajak", async (HttpContext http, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.TaxManage, async p => Results.Ok(await svc.ListTaxInvoicesAsync(p.TenantId, ct))));

        tax.MapPost("/faktur-pajak", async (HttpContext http, IssueFakturPajakRequest req, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.TaxManage, async p =>
            {
                var res = await svc.IssueFakturPajakAsync(
                    p.TenantId, req.NsfpNumber, req.SourceInvoiceNumber, req.SellerNpwp,
                    req.BuyerNpwp, req.BuyerName, req.TaxBaseAmount, req.TransactionDateUtc, req.PphRuleCode, ct);
                if (!res.IsSuccess)
                {
                    var code = res.Error!.Code.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                        ? StatusCodes.Status409Conflict
                        : StatusCodes.Status400BadRequest;
                    return Problem(http, code, res.Error.Code, res.Error.Message);
                }
                return Results.Ok(res.Value);
            }));

        tax.MapGet("/faktur-pajak/export/coretax.csv", async (HttpContext http, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.TaxExport, async p =>
            {
                var res = await svc.ExportCoretaxCsvAsync(p.TenantId, ct);
                return Results.Text(res.Value!, "text/csv");
            }));

        tax.MapGet("/faktur-pajak/export/coretax.xml", async (HttpContext http, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.TaxExport, async p =>
            {
                var res = await svc.ExportCoretaxXmlAsync(p.TenantId, ct);
                return Results.Text(res.Value!, "application/xml");
            }));

        var promo = v1.MapGroup("/promotions");

        promo.MapPost("", async (HttpContext http, CreatePromotionRequest req, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoManage, async p =>
            {
                var res = await svc.CreatePromotionAsync(
                    p.TenantId, req.Code, req.Name, req.PromoType, req.Priority, req.IsStackable,
                    req.DiscountValue, req.BuyQuantity, req.FreeQuantity, req.MinOrderAmount,
                    req.BudgetCap, req.EffectiveFromUtc, req.EffectiveToUtc, ct);
                if (!res.IsSuccess)
                {
                    var code = res.Error!.Code.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                        ? StatusCodes.Status409Conflict
                        : StatusCodes.Status400BadRequest;
                    return Problem(http, code, res.Error.Code, res.Error.Message);
                }
                return Results.Ok(res.Value);
            }));

        promo.MapPost("/evaluate", async (HttpContext http, EvaluatePromotionsRequest req, CompliancePromotionsService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.EvaluateAndApplyPromotionsAsync(p.TenantId, req.UnitPrice, req.Quantity, req.OrderDateUtc, req.CommitBudgetUsage, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);
            }));

        var integrations = v1.MapGroup("/integrations");

        integrations.MapPost("/webhooks/subscriptions", async (HttpContext http, RegisterWebhookRequest req, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.IntegrationsManage, async p =>
            {
                var res = await svc.RegisterWebhookSubscriptionAsync(p.TenantId, req.Name, req.TargetUrl, req.SigningSecret, req.EventTypes, req.MaxRetries, req.BaseBackoffSeconds, ct);
                if (!res.IsSuccess || res.Value is null)
                    return Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);

                var s = res.Value;
                return Results.Ok(new
                {
                    s.Id,
                    s.TenantId,
                    s.Name,
                    s.TargetUrl,
                    signingSecret = "[REDACTED]",
                    hasSigningSecret = true,
                    s.EventTypes,
                    s.MaxRetries,
                    s.BaseBackoffSeconds,
                    s.IsActive,
                    s.CreatedAtUtc
                });
            }));

        integrations.MapPost("/webhooks/events", async (HttpContext http, EnqueueWebhookEventRequest req, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.IntegrationsManage, async p =>
            {
                var res = await svc.EnqueueOutboundEventAsync(p.TenantId, req.EventType, req.PayloadJson, ct: ct);
                return res.IsSuccess ? Results.Ok(res.Value) : Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);
            }));

        integrations.MapPost("/webhooks/deliveries/{deliveryId:guid}/attempt", async (HttpContext http, Guid deliveryId, RecordWebhookAttemptRequest req, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.IntegrationsManage, async p =>
            {
                var res = await svc.RecordDeliveryAttemptAsync(p.TenantId, deliveryId, req.Succeeded, req.ErrorMessage, ct: ct);
                if (!res.IsSuccess)
                {
                    var status = res.Error!.Code.Contains("not_found", StringComparison.OrdinalIgnoreCase)
                        ? StatusCodes.Status404NotFound
                        : StatusCodes.Status409Conflict;
                    return Problem(http, status, res.Error.Code, res.Error.Message);
                }
                return Results.Ok(res.Value);
            }));

        integrations.MapPost("/webhooks/deliveries/{deliveryId:guid}/replay", async (HttpContext http, Guid deliveryId, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.IntegrationsManage, async p =>
            {
                var res = await svc.ReplayDeadLetterDeliveryAsync(p.TenantId, deliveryId, ct: ct);
                return res.IsSuccess ? Results.Ok(res.Value) : Problem(http, StatusCodes.Status409Conflict, res.Error!.Code, res.Error.Message);
            }));

        integrations.MapPost("/inbound", async (HttpContext http, InboundConnectorRequest req, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.IntegrationsManage, async p =>
            {
                var res = await svc.IngestInboundEventAsync(p.TenantId, req.SourceSystem, req.ExternalEventId, req.EventType, req.PayloadJson, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);
            }));

        var bi = v1.MapGroup("/bi");

        bi.MapPost("/reports/executive-snapshot", async (HttpContext http, ExecutiveKpiInput req, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.BiReportRead, async p =>
            {
                if (req is null)
                {
                    return Problem(http, StatusCodes.Status400BadRequest, "bi.invalid_metrics", "Executive KPI payload is required.");
                }

                if (req.BranchId.HasValue && !ScopedAuthorizationEvaluator.IsAuthorized(p, PermissionCodes.BiReportRead, p.TenantId, targetBranchId: req.BranchId))
                {
                    return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN_BRANCH_SCOPE", "User is not authorized for the requested branch scope.");
                }

                var res = await svc.GenerateExecutiveSnapshotAsync(p.TenantId, p.UserId, req, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);
            }));

        bi.MapGet("/reports/lineage", async (HttpContext http, IntegrationsBiService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.BiReportRead, async p => Results.Ok(await svc.ListReportLineagesAsync(p.TenantId, ct))));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");

        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId))
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{permission}' permission.");

        return await action(principal);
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
