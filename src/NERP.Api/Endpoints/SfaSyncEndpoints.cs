using NERP.Api.Middleware;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.SfaSync.Application;
using NERP.Modules.SfaSync.Domain;

namespace NERP.Api.Endpoints;

public sealed record SetSyncPolicyRequest(int MaxOfflineGraceHours, decimal MaxOfflineOrderExposure);
public sealed record SubmitSyncBatchRequest(IReadOnlyList<IncomingSyncEventInput> Events);
public sealed record ResolveConflictRequest(ConflictResolutionAction Action, string Reason);

public static class SfaSyncEndpoints
{
    public static void MapPhase9SfaSyncEndpoints(this RouteGroupBuilder v1)
    {
        var sfa = v1.MapGroup("/sfa");

        sfa.MapGet("/policy", async (HttpContext http, SfaSyncService service, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null) return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");

            var canRead = ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.SfaSyncRead, principal.TenantId)
                          || ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.SfaSyncSubmit, principal.TenantId);
            if (!canRead)
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing 'sfa:sync:read' or 'sfa:sync:submit' permission.");
            }

            return Results.Ok(await service.GetPolicyAsync(principal.TenantId, ct));
        });

        sfa.MapPut("/policy", async (HttpContext http, SetSyncPolicyRequest req, SfaSyncService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SfaPolicyManage, async p =>
            {
                var before = await service.GetPolicyAsync(p.TenantId, ct);
                var res = await service.SetPolicyAsync(p.TenantId, req.MaxOfflineGraceHours, req.MaxOfflineOrderExposure, ct);
                if (!res.IsSuccess) return Problem(http, StatusCodes.Status400BadRequest, res.Error!.Code, res.Error.Message);
                await platform.RecordAuditAsync(
                    new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
                    "sfa.policy.updated", "OfflineSyncPolicy", p.TenantId.ToString(),
                    System.Text.Json.JsonSerializer.Serialize(before),
                    System.Text.Json.JsonSerializer.Serialize(res.Value),
                    null, ct);
                return Results.Ok(res.Value);
            }));

        sfa.MapPost("/sync/batch", async (HttpContext http, SubmitSyncBatchRequest req, SfaSyncService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SfaSyncSubmit, async p =>
            {
                var batchResult = await service.ProcessSyncBatchAsync(p.TenantId, p.UserId, p.DeviceId, req.Events, http.TraceIdentifier, ct);
                await platform.RecordAuditAsync(
                    new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
                    "sfa.sync.batch_processed", "DeviceSync", p.DeviceId.ToString(), null,
                    System.Text.Json.JsonSerializer.Serialize(new { batchResult.TotalReceived, batchResult.AppliedCount, batchResult.DuplicateCount, batchResult.ConflictCount, batchResult.RejectedCount }),
                    null, ct);
                return Results.Ok(batchResult);
            }));

        sfa.MapGet("/conflicts", async (HttpContext http, bool? onlyOpen, SfaSyncService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SfaSyncRead, async p =>
                Results.Ok(await service.ListConflictsAsync(p.TenantId, onlyOpen, ct))));

        sfa.MapPost("/conflicts/{ticketId:guid}/resolve", async (HttpContext http, Guid ticketId, ResolveConflictRequest req, SfaSyncService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SfaConflictResolve, async p =>
            {
                var beforeTicket = await service.GetConflictByIdAsync(p.TenantId, ticketId, ct);
                var res = await service.ResolveConflictAsync(p.TenantId, ticketId, req.Action, req.Reason, p.Username, ct);
                if (!res.IsSuccess)
                {
                    var status = res.Error!.Code == "SFA_CONFLICT_ALREADY_RESOLVED"
                        ? StatusCodes.Status409Conflict
                        : res.Error.Code.Contains("NOT_FOUND", StringComparison.Ordinal)
                            ? StatusCodes.Status404NotFound
                            : StatusCodes.Status400BadRequest;
                    return Problem(http, status, res.Error.Code, res.Error.Message);
                }

                await platform.RecordAuditAsync(
                    new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
                    "sfa.conflict.resolved", "SyncConflictTicket", ticketId.ToString(),
                    beforeTicket is null ? null : System.Text.Json.JsonSerializer.Serialize(beforeTicket),
                    System.Text.Json.JsonSerializer.Serialize(res.Value), req.Reason, ct);
                return Results.Ok(res.Value);
            }));

        sfa.MapGet("/health/{deviceId:guid}", async (HttpContext http, Guid deviceId, SfaSyncService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.SfaSyncRead, async p =>
            {
                var health = await service.GetDeviceHealthAsync(p.TenantId, deviceId, ct);
                return health is null ? Problem(http, StatusCodes.Status404NotFound, "SFA_HEALTH_NOT_FOUND", "No sync checkpoint found for device.") : Results.Ok(health);
            }));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null) return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");

        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId))
        {
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{permission}' permission.");
        }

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
