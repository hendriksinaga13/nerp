using System.Text.Json;
using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.Pricing.Application;
using NERP.Modules.Pricing.Domain;

namespace NERP.Api.Endpoints;

public sealed record CreatePricingPriceListRequest(Guid LegalEntityId, string Code, string Name, string CurrencyCode = "IDR", bool IsTaxInclusive = false, DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record AddPricingLineRequest(Guid ProductId, Guid UomId, decimal UnitPrice, decimal MinQty = 1m, decimal? MaxQty = null);
public sealed record PublishPricingPriceListRequest(Guid? VersionId = null);
public sealed record AssignPricingPriceListRequest(string ScopeType, Guid? ScopeId = null, int? Priority = null, DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record CreateCustomerContractPriceRequest(Guid ContractId, Guid CustomerId, Guid ProductId, Guid UomId, string CurrencyCode, decimal UnitPrice, DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record CreatePricingPolicyRequest(string Code, string Name, DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record UpsertRoundingPolicyRequest(string CurrencyCode, int Scale, string RoundingMode = "AwayFromZero", string Scope = "LINE");

public static class PricingEngineEndpoints
{
    public static void MapPricingEngineEndpoints(this RouteGroupBuilder v1)
    {
        var pl = v1.MapGroup("/price-lists");
        var prc = v1.MapGroup("/pricing");

        pl.MapGet("", async (HttpContext http, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingRead, async p =>
                Results.Ok(await svc.ListPriceListsAsync(p.TenantId, ct))));

        pl.MapPost("", async (HttpContext http, CreatePricingPriceListRequest req, PricingEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingWrite, async p =>
            {
                var res = await svc.CreatePriceListDraftAsync(p.TenantId, req.LegalEntityId, req.Code, req.Name, req.CurrencyCode, req.IsTaxInclusive, req.EffectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1), req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "pricing.price_list.draft_created", "PricingPriceList", res.Value.PriceList.Id.ToString(), new { res.Value.PriceList.Id, res.Value.PriceList.Code, versionId = res.Value.InitialVersion.Id }, ct);
                return Results.Created($"/api/v1/price-lists/{res.Value.PriceList.Id}", new { id = res.Value.PriceList.Id, priceList = res.Value.PriceList, initialVersion = res.Value.InitialVersion });
            }));

        pl.MapPost("/{id:guid}/versions", async (HttpContext http, Guid id, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingWrite, async p =>
            {
                var res = await svc.CreateNewDraftVersionAsync(p.TenantId, id, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/price-lists/{id}/versions/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pl.MapPost("/versions/{versionId:guid}/lines", async (HttpContext http, Guid versionId, AddPricingLineRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingWrite, async p =>
            {
                var res = await svc.AddLineToDraftVersionAsync(p.TenantId, versionId, req.ProductId, req.UomId, req.UnitPrice, req.MinQty, req.MaxQty, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/price-lists/versions/{versionId}/lines/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pl.MapPost("/{id:guid}/publish", async (HttpContext http, Guid id, PublishPricingPriceListRequest? req, PricingEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingPublish, async p =>
            {
                var res = await svc.PublishPriceListAsync(p.TenantId, id, req?.VersionId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "pricing.price_list.published", "PricingPriceList", id.ToString(), new { priceListId = id, versionId = res.Value!.Id, res.Value.VersionNo, res.Value.ContentHash }, ct);
                return Results.Ok(res.Value);
            }));

        pl.MapPost("/{id:guid}/retire", async (HttpContext http, Guid id, PricingEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingRetire, async p =>
            {
                var res = await svc.RetirePriceListAsync(p.TenantId, id, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "pricing.price_list.retired", "PricingPriceList", id.ToString(), new { priceListId = id, status = "Retired" }, ct);
                return Results.Ok(res.Value);
            }));

        pl.MapPost("/{id:guid}/assignments", async (HttpContext http, Guid id, AssignPricingPriceListRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingWrite, async p =>
            {
                var res = await svc.AssignPriceListAsync(p.TenantId, id, req.ScopeType, req.ScopeId, req.Priority, req.EffectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1), req.EffectiveTo, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/price-lists/{id}/assignments/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        // Contract prices (separate visibility permission per PE-022)
        prc.MapGet("/contracts", async (HttpContext http, Guid? customerId, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingContractRead, async p =>
                Results.Ok(await svc.ListContractPricesAsync(p.TenantId, customerId, ct))));

        prc.MapPost("/contracts", async (HttpContext http, CreateCustomerContractPriceRequest req, PricingEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingWrite, async p =>
            {
                var res = await svc.CreateContractPriceAsync(p.TenantId, req.ContractId, req.CustomerId, req.ProductId, req.UomId, req.CurrencyCode, req.UnitPrice, req.EffectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1), req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "pricing.contract.created", "CustomerContractPrice", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/pricing/contracts/{res.Value.Id}", res.Value);
            }));

        prc.MapGet("/policies", async (HttpContext http, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingRead, async p =>
                Results.Ok(await svc.ListPoliciesAsync(p.TenantId, ct))));

        prc.MapPost("/policies", async (HttpContext http, CreatePricingPolicyRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingPublish, async p =>
            {
                var res = await svc.CreateAndPublishPolicyAsync(p.TenantId, req.Code, req.Name, req.EffectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1), req.EffectiveTo, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/pricing/policies/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        prc.MapPost("/rounding-policies", async (HttpContext http, UpsertRoundingPolicyRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingWrite, async p =>
            {
                var res = await svc.UpsertRoundingPolicyAsync(p.TenantId, req.CurrencyCode, req.Scale, req.RoundingMode, req.Scope, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        // Core Deterministic Evaluator Endpoints
        prc.MapPost("/evaluate", async (HttpContext http, PricingEvaluateRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingEvaluate, async p =>
            {
                var res = await svc.EvaluateAsync(p.TenantId, req, p.Username, http.TraceIdentifier, persistAudit: true, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        prc.MapPost("/simulate", async (HttpContext http, PricingEvaluateRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingSimulate, async p =>
            {
                var res = await svc.EvaluateAsync(p.TenantId, req, p.Username, http.TraceIdentifier, persistAudit: false, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        prc.MapPost("/explain", async (HttpContext http, PricingEvaluateRequest req, PricingEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PricingSimulate, async p =>
            {
                var res = await svc.EvaluateAsync(p.TenantId, req, p.Username, http.TraceIdentifier, persistAudit: false, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));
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
        "NOT_FOUND" or "NO_ELIGIBLE_PRICE" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "FORBIDDEN" or "PRICING_SOD_VIOLATION" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "AMBIGUOUS_PRICE_CONFIGURATION" or "PRICE_LIST_IMMUTABLE" or "PRICING_POLICY_CONFLICT"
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
