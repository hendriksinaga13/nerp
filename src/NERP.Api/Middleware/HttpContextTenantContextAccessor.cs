using NERP.BuildingBlocks.Application;

namespace NERP.Api.Middleware;

/// <summary>
/// Bridges the authenticated JWT principal (or an explicit pre-auth/auth-resolution ambient scope)
/// to ITenantContextAccessor so TenantRlsConnectionInterceptor sets PostgreSQL app.current_tenant_id
/// deterministically on every connection without ever bypassing FORCE ROW LEVEL SECURITY.
/// </summary>
public sealed class HttpContextTenantContextAccessor(IHttpContextAccessor httpContextAccessor) : ITenantContextAccessor
{
    private static readonly AsyncLocal<TenantContext?> AmbientContext = new();

    public TenantContext? Current
    {
        get
        {
            var principal = httpContextAccessor.HttpContext?.GetNerpPrincipal();
            if (principal is not null && principal.TenantId != Guid.Empty)
            {
                return new TenantContext(principal.TenantId, null, null);
            }

            var ambient = AmbientContext.Value;
            if (ambient is not null && ambient.TenantId != Guid.Empty)
            {
                return ambient;
            }

            return null;
        }
    }

    public IDisposable BeginTenantScope(Guid tenantId, Guid? legalEntityId = null, Guid? branchId = null)
    {
        var previous = AmbientContext.Value;
        AmbientContext.Value = tenantId == Guid.Empty
            ? null
            : new TenantContext(tenantId, legalEntityId, branchId);
        return new ScopeReset(previous);
    }

    private sealed class ScopeReset(TenantContext? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            AmbientContext.Value = previous;
        }
    }
}
