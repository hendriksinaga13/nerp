using Microsoft.Extensions.Diagnostics.HealthChecks;
using NERP.Api.Endpoints;

namespace NERP.Api.Middleware;

/// <summary>
/// Real database connectivity readiness probe (BUG-P1-13):
/// when PostgreSQL 16 persistence is active, verifies live DB connectivity via CanConnectAsync
/// instead of merely checking whether the connection string is non-empty.
/// </summary>
public sealed class DatabaseReadinessHealthCheck(
    RuntimePersistenceInfo persistence,
    IServiceProvider serviceProvider) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!persistence.IsPersistentDatabase)
        {
            return HealthCheckResult.Healthy("In-memory RLS-mirror mode (EF Core + Npgsql PostgreSQL 16 ready via NERP.Persistence.Postgres).");
        }

#if NERP_POSTGRES_ENABLED
        try
        {
            var factory = serviceProvider.GetService<Microsoft.EntityFrameworkCore.IDbContextFactory<NERP.Persistence.Postgres.NerpPostgresDbContext>>();
            if (factory is null)
            {
                return HealthCheckResult.Unhealthy("PostgreSQL DbContextFactory is not registered.");
            }

            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var canConnect = await db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("PostgreSQL 16 database connectivity verified.")
                : HealthCheckResult.Unhealthy("PostgreSQL 16 database is unreachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"PostgreSQL 16 readiness probe failed: {ex.Message}");
        }
#else
        _ = serviceProvider;
        await Task.CompletedTask;
        return HealthCheckResult.Unhealthy("PostgreSQL persistence requested but NERP_POSTGRES_ENABLED was not compiled.");
#endif
    }
}
