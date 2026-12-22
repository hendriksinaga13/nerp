using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;

namespace NERP.Api.Middleware;

public static class HttpContextPrincipalExtensions
{
    public const string PrincipalItemKey = "NERP.AuthenticatedPrincipal";

    public static AuthenticatedPrincipal? GetNerpPrincipal(this HttpContext context) =>
        context.Items.TryGetValue(PrincipalItemKey, out var value) ? value as AuthenticatedPrincipal : null;
}

/// <summary>
/// Validates Bearer JWT tokens, resolves non-revoked device principal, and enforces strict ADR-009 tenant header consistency:
/// any X-Tenant-Id header mismatching the authenticated JWT 'tid' claim is rejected with 403 Forbidden.
/// </summary>
public sealed class JwtTenantAuthMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IJwtTokenService jwtService, IdentityService identityService)
    {
        var authHeader = context.Request.Headers.Authorization.ToString();
        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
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

            var principal = await identityService.ResolvePrincipalAsync(payload, context.RequestAborted);
            if (principal is null)
            {
                await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "IAM_SESSION_REVOKED",
                    "User session or device has been revoked.");
                return;
            }

            context.Items[HttpContextPrincipalExtensions.PrincipalItemKey] = principal;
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
        });
    }
}
