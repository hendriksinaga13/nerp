using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Api.Middleware;
using NERP.BuildingBlocks.Application;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record ProvisionTenantRequest(
    string TenantCode,
    string TenantName,
    string AdminUsername,
    string AdminEmail,
    string InitialAdminPassword,
    bool RequirePasswordChange = true);

public sealed record LoginRequest(
    string TenantCode,
    string Username,
    string Password,
    string DeviceKey,
    string DeviceName,
    string? Fingerprint = null);

public sealed record RefreshRequest(string RefreshToken);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record CreateScopedUserRequest(
    string Username,
    string Email,
    string Password,
    string RoleCode,
    IReadOnlyList<string> Permissions,
    Guid? LegalEntityId = null,
    Guid? BranchId = null,
    Guid? WarehouseId = null);

public sealed record RevokeDeviceRequest(string Reason);

public sealed record CreateLegalEntityRequest(string Code, string Name, string? TaxId, string BaseCurrency = "IDR");
public sealed record CreateBranchRequest(Guid LegalEntityId, string Code, string Name, string TimezoneIana = "Asia/Jakarta");
public sealed record CreateWarehouseRequest(Guid BranchId, string Code, string Name);

public sealed record OperatorProvisioningOptions(string OperatorApiKey);

public static class PlatformIdentityEndpoints
{
    public static void MapPhase2Endpoints(this RouteGroupBuilder v1)
    {
        // Operator-only tenant provisioning & idempotent admin bootstrap (no hardcoded password)
        v1.MapPost("/platform/tenants", async (
            HttpContext http,
            ProvisionTenantRequest req,
            OperatorProvisioningOptions opOptions,
            PlatformService platform,
            IdentityService identity,
            ITenantContextAccessor tenantContextAccessor,
            CancellationToken ct) =>
        {
            var suppliedKey = http.Request.Headers["X-Operator-Key"].ToString();
            if (string.IsNullOrWhiteSpace(opOptions.OperatorApiKey)
                || !FixedTimeEqualsUtf8(suppliedKey, opOptions.OperatorApiKey))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "OPERATOR_AUTH_REQUIRED", "Valid PlatformOperator key is required.");
            }

            var tenantResult = await platform.ProvisionTenantAsync(req.TenantCode, req.TenantName, "platform-operator", cancellationToken: ct);
            if (!tenantResult.IsSuccess || tenantResult.Value is null)
            {
                return Problem(http, StatusCodes.Status400BadRequest, tenantResult.Error!.Code, tenantResult.Error.Message);
            }

            // Establish PostgreSQL FORCE RLS context for newly provisioned tenant (BUG-P0-03)
            using var tenantScope = tenantContextAccessor.BeginTenantScope(tenantResult.Value.Id);

            var adminResult = await identity.BootstrapTenantAdminAsync(
                tenantResult.Value.Id,
                req.AdminUsername,
                req.AdminEmail,
                req.InitialAdminPassword,
                "platform-operator",
                ct,
                mustChangePassword: req.RequirePasswordChange);

            if (!adminResult.IsSuccess || adminResult.Value is null)
            {
                return Problem(http, StatusCodes.Status400BadRequest, adminResult.Error!.Code, adminResult.Error.Message);
            }

            var auditCtx = new AuditContext(tenantResult.Value.Id, null, null, http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString());
            await platform.RecordAuditAsync(
                auditCtx,
                "platform.tenant.provisioned",
                "Tenant",
                tenantResult.Value.Id.ToString(),
                null,
                JsonSerializer.Serialize(new
                {
                    tenantResult.Value.Id,
                    tenantResult.Value.Code,
                    tenantResult.Value.Name,
                    AdminUsername = adminResult.Value.Username,
                    InitialPassword = req.InitialAdminPassword // intentionally passed to prove RecordAuditAsync redacts it cleanly once
                }),
                "Initial tenant provisioning",
                ct);

            return Results.Created($"/api/v1/platform/tenants/{tenantResult.Value.Id}", new
            {
                tenant = tenantResult.Value,
                adminUser = new { adminResult.Value.Id, adminResult.Value.Username, adminResult.Value.MustChangePassword }
            });
        });

        // Pre-auth login using tenantCode
        v1.MapPost("/auth/login", async (
            HttpContext http,
            LoginRequest req,
            PlatformService platform,
            IdentityService identity,
            ITenantContextAccessor tenantContextAccessor,
            CancellationToken ct) =>
        {
            var tenant = await platform.ResolveTenantByCodeAsync(req.TenantCode, ct);
            if (tenant is null || !tenant.IsActive)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "IAM_INVALID_CREDENTIALS", "Invalid tenant or credentials.");
            }

            using var tenantScope = tenantContextAccessor.BeginTenantScope(tenant.Id);
            var result = await identity.LoginAsync(tenant.Id, req.Username, req.Password, req.DeviceKey, req.DeviceName, req.Fingerprint, ct);
            if (!result.IsSuccess || result.Value is null)
            {
                var status = result.Error!.Code == "IAM_DEVICE_REVOKED" ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
                return Problem(http, status, result.Error.Code, result.Error.Message);
            }

            return Results.Ok(result.Value);
        });

        // Rotating refresh token with atomic reuse detection and fail-closed RLS tenant context
        v1.MapPost("/auth/refresh", async (
            HttpContext http,
            RefreshRequest req,
            PlatformService platform,
            IdentityService identity,
            ITenantContextAccessor tenantContextAccessor,
            CancellationToken ct) =>
        {
            IDisposable? tenantScope = null;
            if (HmacJwtTokenService.TryExtractTenantIdFromRefreshToken(req.RefreshToken, out var tokenTenantId))
            {
                var tenant = await platform.GetTenantByIdAsync(tokenTenantId, ct);
                if (tenant is null || !tenant.IsActive)
                {
                    return Problem(http, StatusCodes.Status401Unauthorized, "IAM_TENANT_INACTIVE", "Tenant account is inactive.");
                }

                tenantScope = tenantContextAccessor.BeginTenantScope(tokenTenantId);
            }

            using (tenantScope)
            {
                var result = await identity.RefreshAsync(req.RefreshToken, ct);
                if (!result.IsSuccess || result.Value is null)
                {
                    return Problem(http, StatusCodes.Status401Unauthorized, result.Error!.Code, result.Error.Message);
                }

                return Results.Ok(result.Value);
            }
        });

        v1.MapPost("/auth/change-password", async (HttpContext http, ChangePasswordRequest req, IdentityService identity, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            var result = await identity.ChangePasswordAsync(principal.TenantId, principal.UserId, req.CurrentPassword, req.NewPassword, ct);
            if (!result.IsSuccess)
            {
                return Problem(http, StatusCodes.Status400BadRequest, result.Error!.Code, result.Error.Message);
            }

            await platform.RecordAuditAsync(
                BuildAuditContext(http, principal),
                "iam.password.changed",
                "User",
                principal.UserId.ToString(),
                null,
                JsonSerializer.Serialize(new { principal.UserId, principal.Username, SessionsRevoked = true }),
                "User changed own password",
                ct);

            return Results.Ok(new { changed = true });
        });

        v1.MapGet("/auth/me", (HttpContext http) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            return Results.Ok(new
            {
                principal.TenantId,
                principal.UserId,
                principal.Username,
                principal.DeviceId,
                principal.MustChangePassword,
                permissions = principal.Permissions.OrderBy(p => p, StringComparer.Ordinal).ToArray(),
                scopes = principal.Scopes
            });
        });

        v1.MapGet("/iam/users", async (HttpContext http, IdentityService identity, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.IamUserRead, principal.TenantId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing iam:user:read permission.");
            }

            var users = await identity.ListUsersAsync(principal.TenantId, ct);
            return Results.Ok(users.Select(u => new
            {
                u.Id,
                u.Username,
                u.Email,
                u.IsActive,
                u.MustChangePassword,
                u.CreatedAtUtc,
                u.CreatedBy
            }));
        });

        v1.MapGet("/iam/devices", async (HttpContext http, IdentityService identity, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            var canRead = ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.IamUserRead, principal.TenantId)
                          || ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.IamDeviceRevoke, principal.TenantId);
            if (!canRead)
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing iam:user:read or iam:device:revoke permission.");
            }

            var devices = await identity.ListDevicesAsync(principal.TenantId, ct);
            return Results.Ok(devices.Select(d => new
            {
                d.Id,
                d.UserId,
                d.DeviceKey,
                d.DeviceName,
                d.IsRevoked,
                d.RevokedAtUtc,
                d.RevokedReason,
                d.LastSeenUtc,
                d.CreatedAtUtc
            }));
        });

        // Scoped user creation (requires iam:user:write + strict scope/privilege subset checks, BUG-P0-02)
        v1.MapPost("/iam/users", async (HttpContext http, CreateScopedUserRequest req, IdentityService identity, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(
                principal,
                PermissionCodes.IamUserWrite,
                principal.TenantId,
                req.LegalEntityId,
                req.BranchId,
                req.WarehouseId,
                requireWildcardForNullTarget: true))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Insufficient permission or scope to create user.");
            }

            var result = await identity.CreateUserWithScopedRoleAsync(
                principal.TenantId,
                req.Username,
                req.Email,
                req.Password,
                req.RoleCode,
                new HashSet<string>(req.Permissions ?? [], StringComparer.Ordinal),
                req.LegalEntityId,
                req.BranchId,
                req.WarehouseId,
                principal.Username,
                ct,
                creator: principal);

            if (result.IsSuccess && result.Value is not null)
            {
                await platform.RecordAuditAsync(
                    BuildAuditContext(http, principal),
                    "iam.user.created",
                    "User",
                    result.Value.Id.ToString(),
                    null,
                    JsonSerializer.Serialize(new
                    {
                        result.Value.Id,
                        result.Value.Username,
                        result.Value.Email,
                        req.RoleCode,
                        req.LegalEntityId,
                        req.BranchId,
                        req.WarehouseId
                    }),
                    "Scoped user provisioned",
                    ct);

                return Results.Created($"/api/v1/iam/users/{result.Value.Id}", new { result.Value.Id, result.Value.Username, result.Value.Email });
            }

            var errCode = result.Error!.Code;
            var status = errCode.Contains("ESCALATION", StringComparison.Ordinal) || errCode.Contains("DENIED", StringComparison.Ordinal)
                ? StatusCodes.Status403Forbidden
                : errCode == "IAM_DUPLICATE_USERNAME"
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;
            return Problem(http, status, errCode, result.Error.Message);
        });

        // Remote device revocation (requires iam:device:revoke)
        v1.MapPost("/iam/devices/{deviceId:guid}/revoke", async (
            HttpContext http,
            Guid deviceId,
            RevokeDeviceRequest req,
            IdentityService identity,
            PlatformService platform,
            CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.IamDeviceRevoke, principal.TenantId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing iam:device:revoke permission.");
            }

            var existingDevices = await identity.ListDevicesAsync(principal.TenantId, ct);
            var beforeDevice = existingDevices.FirstOrDefault(d => d.Id == deviceId);

            var result = await identity.RevokeDeviceAsync(principal.TenantId, deviceId, req.Reason, ct);
            if (!result.IsSuccess || result.Value is null)
            {
                return Problem(http, StatusCodes.Status404NotFound, result.Error!.Code, result.Error.Message);
            }

            await platform.RecordAuditAsync(
                BuildAuditContext(http, principal),
                "iam.device.revoked",
                "Device",
                deviceId.ToString(),
                beforeDevice is null ? null : JsonSerializer.Serialize(new { beforeDevice.Id, beforeDevice.DeviceKey, beforeDevice.IsRevoked, beforeDevice.RevokedAtUtc }),
                JsonSerializer.Serialize(new { deviceId, req.Reason, result.Value.IsRevoked, result.Value.RevokedAtUtc }),
                req.Reason,
                ct);

            return Results.Ok(new { deviceId, revoked = true, result.Value.RevokedAtUtc });
        });

        // Organization Hierarchy (Tenant -> LegalEntity -> Branch -> Warehouse)
        v1.MapGet("/platform/legal-entities", async (HttpContext http, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformOrgRead, principal.TenantId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:org:read permission.");
            }

            var items = await platform.ListLegalEntitiesAsync(principal.TenantId, ct);
            return Results.Ok(items);
        });

        v1.MapPost("/platform/legal-entities", async (HttpContext http, CreateLegalEntityRequest req, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformOrgWrite, principal.TenantId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:org:write permission.");
            }

            var result = await platform.CreateLegalEntityAsync(BuildAuditContext(http, principal), req.Code, req.Name, req.TaxId, req.BaseCurrency, principal.Username, ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Created($"/api/v1/platform/legal-entities/{result.Value.Id}", result.Value)
                : MapPlatformError(http, result.Error!.Code, result.Error.Message);
        });

        v1.MapGet("/platform/branches", async (HttpContext http, Guid? legalEntityId, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformOrgRead, principal.TenantId, legalEntityId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:org:read permission or LegalEntity scope.");
            }

            var items = await platform.ListBranchesAsync(principal.TenantId, legalEntityId, ct);
            return Results.Ok(items);
        });

        v1.MapPost("/platform/branches", async (HttpContext http, CreateBranchRequest req, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformOrgWrite, principal.TenantId, req.LegalEntityId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:org:write permission or LegalEntity scope.");
            }

            var result = await platform.CreateBranchAsync(BuildAuditContext(http, principal), req.LegalEntityId, req.Code, req.Name, req.TimezoneIana, principal.Username, ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Created($"/api/v1/platform/branches/{result.Value.Id}", result.Value)
                : MapPlatformError(http, result.Error!.Code, result.Error.Message);
        });

        v1.MapGet("/platform/warehouses", async (HttpContext http, Guid? branchId, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformOrgRead, principal.TenantId, targetBranchId: branchId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:org:read permission or Branch scope.");
            }

            var items = await platform.ListWarehousesAsync(principal.TenantId, branchId, ct);
            return Results.Ok(items);
        });

        v1.MapPost("/platform/warehouses", async (HttpContext http, CreateWarehouseRequest req, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformOrgWrite, principal.TenantId, targetBranchId: req.BranchId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:org:write permission or Branch scope.");
            }

            var result = await platform.CreateWarehouseAsync(BuildAuditContext(http, principal), req.BranchId, req.Code, req.Name, principal.Username, ct);
            return result.IsSuccess && result.Value is not null
                ? Results.Created($"/api/v1/platform/warehouses/{result.Value.Id}", result.Value)
                : MapPlatformError(http, result.Error!.Code, result.Error.Message);
        });

        v1.MapGet("/platform/audit-logs", async (
            HttpContext http,
            int? limit,
            string? action,
            string? entityType,
            string? search,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            PlatformService platform,
            CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformAuditRead, principal.TenantId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:audit:read permission.");
            }

            var query = new AuditLogQuery(action, entityType, search, fromUtc, toUtc, limit ?? 100);
            var items = await platform.QueryAuditLogsAsync(principal.TenantId, query, ct);
            return Results.Ok(items);
        });
    }

    private static AuditContext BuildAuditContext(HttpContext http, AuthenticatedPrincipal principal) =>
        new(principal.TenantId, principal.UserId, principal.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString());

    private static IResult MapPlatformError(HttpContext http, string code, string detail)
    {
        var status = code.Contains("DUPLICATE", StringComparison.Ordinal)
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

    private static bool FixedTimeEqualsUtf8(string a, string b)
    {
        var ba = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
