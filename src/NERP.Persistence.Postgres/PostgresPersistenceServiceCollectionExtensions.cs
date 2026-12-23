using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.Platform.Application;

namespace NERP.Persistence.Postgres;

public static class PostgresPersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Switches runtime persistence from InMemory to EF Core 8 + Npgsql (PostgreSQL 16 / Supabase)
    /// using IDbContextFactory + TenantRlsConnectionInterceptor + transient retry-on-failure.
    /// </summary>
    public static IServiceCollection AddNerpPostgresPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["Nerp:Database:ConnectionString"]
                               ?? configuration["NERP_DB_CONNECTION_STRING"];

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string is required (set Nerp:Database:ConnectionString or NERP_DB_CONNECTION_STRING).");
        }

        services.AddSingleton<TenantRlsConnectionInterceptor>();
        services.AddPooledDbContextFactory<NerpPostgresDbContext>((sp, options) =>
        {
            var rlsInterceptor = sp.GetRequiredService<TenantRlsConnectionInterceptor>();
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
                npgsql.CommandTimeout(30);
            });
            options.AddInterceptors(rlsInterceptor);
        });

        // Replace InMemory repositories with EF Core / Npgsql PostgreSQL 16 implementations
        services.Replace(ServiceDescriptor.Singleton<IPlatformRepository, PostgresPlatformRepository>());
        services.Replace(ServiceDescriptor.Singleton<ICompliancePromotionsRepository, PostgresCompliancePromotionsRepository>());

        return services;
    }
}
