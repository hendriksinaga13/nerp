using NERP.BuildingBlocks.Application;

namespace NERP.Api.Middleware;

/// <summary>
/// Bridges the authenticated JWT principal on the active HTTP request to ITenantContextAccessor
/// so TenantRlsConnectionInterceptor sets PostgreSQL app.current_tenant_id automatically.
/// </summary>
public sealed class HttpContextTenantContextAccessor(IHttpContextAccessor httpContextAccessor) : ITenantContextAccessor
{
    public TenantContext? Current
    {
        get
        {
            var principal = httpContextAccessor.HttpContext?.GetNerpPrincipal();
            if (principal is null || principal.TenantId == Guid.Empty)
                return null;

            return new TenantContext(principal.TenantId, null, null);
        }
    }
}
