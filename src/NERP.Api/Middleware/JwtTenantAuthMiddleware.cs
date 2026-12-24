using NERP.BuildingBlocks.Application;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Middleware;

public static class HttpContextPrincipalExtensions
{
    public const string PrincipalItemKey = "NERP.AuthenticatedPrincipal";

    public static AuthenticatedPrincipal? GetNerpPrincipal(this HttpContext context) =>
        context.Items.TryGetValue(PrincipalItemKey, out var value) ? value as AuthenticatedPrincipal : null;
}

/// <summary>
/// Validates Bearer JWT tokens, establishes PostgreSQL RLS tenant context prior to principal lookup (BUG-P0-03),
/// verifies active tenant & non-revoked device, enforces strict ADR-009 X-Tenant-Id consistency (403 on mismatch),
/// and enforces mandatory MustChangePassword policy (BUG-P0-04).
/// </summary>
public sealed class JwtTenantAuthMiddleware(RequestDelegate next)
{
    private static readonly string[] PasswordChangeAllowedPaths =
    [
        "/api/v1/auth/change-password",
        "/api/v1/auth/me",
        "/api/v1/auth/refresh",
        "/live",
        "/ready",
        "/health"
    ];

    public async Task InvokeAsync(
        HttpContext context,
        IJwtTokenService jwtService,
        IdentityService identityService,
        PlatformService platformService,
        ITenantContextAccessor tenantContextAccessor)
    {
        var authHeader = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authHeader) && authHeader.StartsWith("Bearer", StringComparison.OrdinalIgnoreCase))
        {
            if (!authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "IAM_INVALID_TOKEN", "Malformed Authorization Bearer header.");
                return;
            }

            var rawToken = authHeader["Bearer ".Length..].Trim();
            var payload = jwtService.ValidateAccessToken(rawToken);
            if (payload is null)
            {
                await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "IAM_INVALID_TOKEN", "Access token is invalid or expired.");
                return;
            }

            // ADR-009: Post-auth tenant_id comes exclusively from JWT 'tid'; mismatched X-Tenant-Id header => 403.
            if (context.Request.Headers.TryGetValue("X-Tenant-Id", out var headerTenantRaw)
                && !string.IsNullOrWhiteSpace(headerTenantRaw.ToString()))
            {
                if (!Guid.TryParse(headerTenantRaw.ToString().Trim(), out var headerTenantId)
                    || headerTenantId != payload.TenantId)
                {
                    await WriteProblemAsync(context, StatusCodes.Status403Forbidden, "TENANT_HEADER_MISMATCH",
                        "X-Tenant-Id header does not match authenticated JWT tenant claim.");
                    return;
                }
            }

            // Verify tenant is still active (BUG-P1-09)
            var tenant = await platformService.GetTenantByIdAsync(payload.TenantId, context.RequestAborted);
            if (tenant is null || !tenant.IsActive)
            {
                await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "IAM_TENANT_INACTIVE",
                    "Tenant account is inactive or does not exist.");
                return;
            }

            // Establish RLS tenant scope BEFORE querying IAM repositories (BUG-P0-03)
            AuthenticatedPrincipal? principal;
            using (tenantContextAccessor.BeginTenantScope(payload.TenantId))
            {
                principal = await identityService.ResolvePrincipalAsync(payload, context.RequestAborted);
            }

            if (principal is null)
            {
                await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "IAM_SESSION_REVOKED",
                    "User session or device has been revoked.");
                return;
            }

            context.Items[HttpContextPrincipalExtensions.PrincipalItemKey] = principal;

            // Enforce MustChangePassword before accessing ERP endpoints (BUG-P0-04)
            if (principal.MustChangePassword)
            {
                var path = context.Request.Path.Value ?? string.Empty;
                var isAllowed = PasswordChangeAllowedPaths.Any(p => path.Equals(p, StringComparison.OrdinalIgnoreCase));
                if (!isAllowed)
                {
                    await WriteProblemAsync(context, StatusCodes.Status403Forbidden, "IAM_PASSWORD_CHANGE_REQUIRED",
                        "Initial password must be changed via POST /api/v1/auth/change-password before accessing ERP endpoints.");
                    return;
                }
            }
        }

        await next(context);
    }

    private static Task WriteProblemAsync(HttpContext context, int statusCode, string code, string detail)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        return context.Response.WriteAsJsonAsync(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status = statusCode,
            detail,
            correlationId = context.TraceIdentifier
        }, context.RequestAborted);
    }
}
