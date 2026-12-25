using System.Text.Json;
using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.Promotion.Application;
using NERP.Modules.Promotion.Domain;

namespace NERP.Api.Endpoints;

public sealed record CreatePromoCampaignRequest(string Code, string Name, string? OwnerName = null, string? Objective = null, string? CostCenterRef = null, string BusinessTimezone = "Asia/Jakarta", DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record CreatePromoDraftRequest(Guid CampaignId, string Code, string Name, string PromotionType = "PERCENTAGE", int Priority = 10, string? ExclusivityGroup = null, bool IsStackable = false, DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record AddPromoTargetRequest(string TargetType, Guid? TargetId = null, string? TargetCode = null, bool IsExclusion = false);
public sealed record AddPromoBenefitRequest(string BenefitType, decimal? DiscountPercent = null, decimal? DiscountAmount = null, decimal? MinQty = null, decimal? MinAmount = null, int? BuyQty = null, int? FreeQty = null, Guid? RewardProductId = null, Guid? RewardUomId = null, decimal? MaxDiscountCap = null, decimal? BundlePrice = null);
public sealed record SubmitPromoApprovalRequest(string? Reason = null);
public sealed record ReviewPromoApprovalRequest(bool Approve, string? Reason = null);
public sealed record PublishPromoRequest(Guid? VersionId = null, bool IsEmergency = false, string? EmergencyReason = null);
public sealed record ConfigurePromoBudgetRequest(Guid PromotionId, decimal? MaxBudgetAmount = null, int? MaxRedemptions = null, int? PerCustomerLimit = null);
public sealed record ReservePromoUsageRequest(Guid PromotionId, string IdempotencyKey, Guid DocumentId, Guid? CustomerId = null, decimal Amount = 0m, int Qty = 1);
public sealed record ReversePromoUsageRequest(decimal? ReverseAmount = null);
public sealed record CreatePromoAllocationSnapshotRequest(string DocumentType, Guid DocumentId, PromotionEvaluateCartRequest Cart);
public sealed record UpsertPromoRuleCompatRequest(string RuleType, string RuleVersion, bool OfflineSupported, string? LimitationCode = null);
public sealed record AssignPromoOfflinePackageRequest(string ScopeType, Guid ScopeId);

public static class PromotionEngineEndpoints
{
    public static void MapPromotionEngineEndpoints(this RouteGroupBuilder v1)
    {
        var camp = v1.MapGroup("/campaigns");
        var pe = v1.MapGroup("/promo-engine");

        camp.MapGet("", async (HttpContext http, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoRead, async p =>
                Results.Ok(await svc.ListCampaignsAsync(p.TenantId, ct))));

        camp.MapPost("", async (HttpContext http, CreatePromoCampaignRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoWrite, async p =>
            {
                var res = await svc.CreateCampaignAsync(p.TenantId, req.Code, req.Name, req.OwnerName ?? p.Username, req.Objective, req.CostCenterRef, req.BusinessTimezone, req.EffectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1), req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.campaign.created", "PromotionCampaign", res.Value!.Id.ToString(), new { campaignId = res.Value.Id, res.Value.Code }, ct);
                return Results.Created($"/api/v1/campaigns/{res.Value.Id}", res.Value);
            }));

        pe.MapGet("/promotions", async (HttpContext http, Guid? campaignId, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoRead, async p =>
                Results.Ok(await svc.ListPromotionsAsync(p.TenantId, campaignId, ct))));

        pe.MapPost("/promotions", async (HttpContext http, CreatePromoDraftRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoWrite, async p =>
            {
                var res = await svc.CreatePromotionDraftAsync(p.TenantId, req.CampaignId, req.Code, req.Name, req.PromotionType, req.Priority, req.ExclusivityGroup, req.IsStackable, req.EffectiveFrom ?? DateTimeOffset.UtcNow.AddMinutes(-1), req.EffectiveTo, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.draft.created", "Promotion", res.Value.Promotion.Id.ToString(), new { promotionId = res.Value.Promotion.Id, res.Value.Promotion.Code, versionId = res.Value.InitialVersion.Id }, ct);
                return Results.Created($"/api/v1/promo-engine/promotions/{res.Value.Promotion.Id}", new { id = res.Value.Promotion.Id, promotion = res.Value.Promotion, initialVersion = res.Value.InitialVersion });
            }));

        pe.MapPost("/promotions/{id:guid}/versions", async (HttpContext http, Guid id, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoWrite, async p =>
            {
                var res = await svc.CreateNewDraftVersionAsync(p.TenantId, id, p.Username, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/promo-engine/versions/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/versions/{versionId:guid}/targets", async (HttpContext http, Guid versionId, AddPromoTargetRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoWrite, async p =>
            {
                var res = await svc.AddTargetToDraftVersionAsync(p.TenantId, versionId, req.TargetType, req.TargetId, req.TargetCode, req.IsExclusion, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/promo-engine/versions/{versionId}/targets/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/versions/{versionId:guid}/benefits", async (HttpContext http, Guid versionId, AddPromoBenefitRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoWrite, async p =>
            {
                var res = await svc.AddBenefitToDraftVersionAsync(p.TenantId, versionId, req.BenefitType, req.DiscountPercent, req.DiscountAmount, req.MinQty, req.MinAmount, req.BuyQty, req.FreeQty, req.RewardProductId, req.RewardUomId, req.MaxDiscountCap, req.BundlePrice, ct);
                return res.IsSuccess ? Results.Created($"/api/v1/promo-engine/versions/{versionId}/benefits/{res.Value!.Id}", res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/versions/{versionId:guid}/submit", async (HttpContext http, Guid versionId, SubmitPromoApprovalRequest? req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoWrite, async p =>
            {
                var res = await svc.SubmitVersionForApprovalAsync(p.TenantId, versionId, p.Username, req?.Reason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.version.submitted", "PromotionVersion", versionId.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        pe.MapPost("/versions/{versionId:guid}/review", async (HttpContext http, Guid versionId, ReviewPromoApprovalRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoApprove, async p =>
            {
                var res = await svc.ReviewVersionApprovalAsync(p.TenantId, versionId, req.Approve, p.Username, req.Reason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, req.Approve ? "promo.version.approved" : "promo.version.rejected", "PromotionVersion", versionId.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        pe.MapPost("/promotions/{id:guid}/publish", async (HttpContext http, Guid id, PublishPromoRequest? req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
        {
            var requiredPerm = req?.IsEmergency == true ? PermissionCodes.PromoEmergencyPublish : PermissionCodes.PromoPublish;
            return await WithAuthAsync(http, requiredPerm, async p =>
            {
                var res = await svc.PublishVersionAsync(p.TenantId, id, req?.VersionId, p.Username, req?.IsEmergency == true, req?.EmergencyReason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, req?.IsEmergency == true ? "promo.version.emergency_published" : "promo.version.published", "Promotion", id.ToString(), new { promotionId = id, versionId = res.Value!.Id, res.Value.VersionNo, res.Value.ContentHash }, ct);
                return Results.Ok(res.Value);
            });
        });

        pe.MapPost("/promotions/{id:guid}/suspend", async (HttpContext http, Guid id, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoSuspend, async p =>
            {
                var res = await svc.SuspendOrRetirePromotionAsync(p.TenantId, id, "Suspended", p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.suspended", "Promotion", id.ToString(), new { promotionId = id, status = "Suspended" }, ct);
                return Results.Ok(res.Value);
            }));

        pe.MapPost("/promotions/{id:guid}/retire", async (HttpContext http, Guid id, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoSuspend, async p =>
            {
                var res = await svc.SuspendOrRetirePromotionAsync(p.TenantId, id, "Retired", p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.retired", "Promotion", id.ToString(), new { promotionId = id, status = "Retired" }, ct);
                return Results.Ok(res.Value);
            }));

        // Deterministic Cart Evaluation & Quota-Free Simulation
        pe.MapPost("/evaluate-cart", async (HttpContext http, PromotionEvaluateCartRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.EvaluateCartAsync(p.TenantId, req, p.Username, http.TraceIdentifier, persistAudit: true, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/simulate-cart", async (HttpContext http, PromotionEvaluateCartRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoSimulate, async p =>
            {
                var res = await svc.EvaluateCartAsync(p.TenantId, req, p.Username, http.TraceIdentifier, persistAudit: false, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        // Wave DPE-6: Concurrency-Safe Idempotent Budget/Quota & Immutable Allocation Snapshots
        pe.MapPost("/budgets", async (HttpContext http, ConfigurePromoBudgetRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoBudgetManage, async p =>
            {
                var res = await svc.ConfigureBudgetAsync(p.TenantId, req.PromotionId, req.MaxBudgetAmount, req.MaxRedemptions, req.PerCustomerLimit, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.budget.configured", "PromotionBudget", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        pe.MapGet("/budgets/{promotionId:guid}", async (HttpContext http, Guid promotionId, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoRead, async p =>
            {
                var b = await svc.GetBudgetByPromotionIdAsync(p.TenantId, promotionId, ct);
                return b is not null ? Results.Ok(b) : MapError(http, "NOT_FOUND", "Promotion budget not found.");
            }));

        pe.MapPost("/usage/reserve", async (HttpContext http, ReservePromoUsageRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.ReserveUsageAsync(p.TenantId, req.PromotionId, req.IdempotencyKey, req.DocumentId, req.CustomerId, req.Amount, req.Qty, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/usage/{reservationId:guid}/consume", async (HttpContext http, Guid reservationId, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.ConsumeUsageAsync(p.TenantId, reservationId, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/usage/{reservationId:guid}/release", async (HttpContext http, Guid reservationId, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.ReleaseUsageAsync(p.TenantId, reservationId, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/usage/{reservationId:guid}/reverse", async (HttpContext http, Guid reservationId, ReversePromoUsageRequest? req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.ReverseUsageAsync(p.TenantId, reservationId, req?.ReverseAmount, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/allocations/snapshot", async (HttpContext http, CreatePromoAllocationSnapshotRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.CreateAllocationSnapshotAsync(p.TenantId, req.DocumentType, req.DocumentId, req.Cart, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.allocation.snapshotted", "PromotionAllocation", req.DocumentId.ToString(), new { req.DocumentType, req.DocumentId, res.Value!.TotalDiscount, lineCount = res.Value.Allocations.Count }, ct);
                return Results.Created($"/api/v1/promo-engine/allocations/{req.DocumentId}", res.Value);
            }));

        pe.MapGet("/allocations/{documentId:guid}", async (HttpContext http, Guid documentId, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoRead, async p =>
                Results.Ok(await svc.ListDocumentAllocationsAsync(p.TenantId, documentId, ct))));

        // Wave DPE-7: Rule Compatibility & HMAC-SHA256 Signed SFA Offline Promotion Packages
        pe.MapPost("/rule-compatibility", async (HttpContext http, UpsertPromoRuleCompatRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoOfflineManage, async p =>
            {
                var res = await svc.UpsertRuleCompatibilityAsync(p.TenantId, req.RuleType, req.RuleVersion, req.OfflineSupported, req.LimitationCode, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        pe.MapPost("/offline-packages/build", async (HttpContext http, PromoOfflinePackageBuildRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoOfflineManage, async p =>
            {
                var res = await svc.BuildSignedOfflinePackageAsync(p.TenantId, req, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.offline_package.built", "PromotionOfflinePackage", res.Value!.Id.ToString(), new { packageId = res.Value.Id, res.Value.Version, res.Value.ContentHash }, ct);
                return Results.Created($"/api/v1/promo-engine/offline-packages/{res.Value.Id}", res.Value);
            }));

        pe.MapGet("/offline-packages/{id:guid}", async (HttpContext http, Guid id, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoRead, async p =>
            {
                var pkg = await svc.GetOfflinePackageAsync(p.TenantId, id, ct);
                return pkg is not null ? Results.Ok(pkg) : MapError(http, "NOT_FOUND", "Offline promotion package not found.");
            }));

        pe.MapPost("/offline-packages/{id:guid}/assign", async (HttpContext http, Guid id, AssignPromoOfflinePackageRequest req, PromotionEngineService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoOfflineManage, async p =>
            {
                var res = await svc.AssignOfflinePackageAsync(p.TenantId, id, req.ScopeType, req.ScopeId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "promo.offline_package.assigned", "PromotionOfflineAssignment", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/promo-engine/offline-packages/{id}/assignments/{res.Value.Id}", res.Value);
            }));

        pe.MapPost("/offline-packages/revalidate", async (HttpContext http, PromoOfflineRevalidationRequest req, PromotionEngineService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.PromoEvaluate, async p =>
            {
                var res = await svc.RevalidateOfflineCartAsync(p.TenantId, req, p.Username, http.TraceIdentifier, ct);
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
        "NOT_FOUND" or "PROMOTION_NOT_ACTIVE" or "PROMOTION_NOT_ELIGIBLE" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "FORBIDDEN" or "PROMO_SOD_VIOLATION" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "PROMOTION_CONFLICT" or "PROMOTION_IMMUTABLE" or "PROMOTION_RULE_UNSUPPORTED" or "PROMOTION_BUDGET_EXCEEDED" or "PROMOTION_QUOTA_EXCEEDED" or "PROMOTION_USAGE_RESERVATION_CONFLICT"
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
