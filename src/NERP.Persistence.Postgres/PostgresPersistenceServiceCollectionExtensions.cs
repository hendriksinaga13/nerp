using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NERP.Persistence.Postgres;

public static class PostgresPersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers NerpPostgresDbContext + TenantRlsConnectionInterceptor using Npgsql with retry-on-failure.
    /// Reads connection string from Nerp:Database:ConnectionString or NERP_DB_CONNECTION_STRING.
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

        services.AddScoped<TenantRlsConnectionInterceptor>();
        services.AddDbContext<NerpPostgresDbContext>((sp, options) =>
        {
            var rlsInterceptor = sp.GetRequiredService<TenantRlsConnectionInterceptor>();
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
                npgsql.CommandTimeout(30);
            });
            options.AddInterceptors(rlsInterceptor);
        });

        return services;
    }
}
