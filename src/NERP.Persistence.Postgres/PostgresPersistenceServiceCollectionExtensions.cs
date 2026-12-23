using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.Distribution.Application;
using NERP.Modules.Finance.Application;
using NERP.Modules.Identity.Application;
using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.Inventory.Application;
using NERP.Modules.MasterData.Application;
using NERP.Modules.Platform.Application;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Sales.Application;
using NERP.Modules.SfaSync.Application;
using NERP.Modules.Warehouse.Application;

namespace NERP.Persistence.Postgres;

public static class PostgresPersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Switches ALL 12 NERP Enterprise V3 modules from InMemory to EF Core 8 + Npgsql
    /// (PostgreSQL 16 / Supabase / AWS RDS / Neon / VPS) using IDbContextFactory +
    /// TenantRlsConnectionInterceptor + transient retry-on-failure.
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

        services.AddSingleton<PostgresDocumentStore>();

        // Replace ALL 12 InMemory module repositories with EF Core 8 + Npgsql PostgreSQL 16 implementations
        services.Replace(ServiceDescriptor.Singleton<IPlatformRepository, PostgresPlatformRepository>());
        services.Replace(ServiceDescriptor.Singleton<IIdentityRepository, PostgresIdentityRepository>());
        services.Replace(ServiceDescriptor.Singleton<IMasterDataRepository, PostgresMasterDataRepository>());
        services.Replace(ServiceDescriptor.Singleton<IInventoryRepository, PostgresInventoryRepository>());
        services.Replace(ServiceDescriptor.Singleton<IProcurementRepository, PostgresProcurementRepository>());
        services.Replace(ServiceDescriptor.Singleton<ISalesRepository, PostgresSalesRepository>());
        services.Replace(ServiceDescriptor.Singleton<IFinanceRepository, PostgresFinanceRepository>());
        services.Replace(ServiceDescriptor.Singleton<IWarehouseRepository, PostgresWarehouseRepository>());
        services.Replace(ServiceDescriptor.Singleton<IDistributionRepository, PostgresDistributionRepository>());
        services.Replace(ServiceDescriptor.Singleton<ISfaSyncRepository, PostgresSfaSyncRepository>());
        services.Replace(ServiceDescriptor.Singleton<ICompliancePromotionsRepository, PostgresCompliancePromotionsRepository>());
        services.Replace(ServiceDescriptor.Singleton<IIntegrationsBiRepository, PostgresIntegrationsBiRepository>());

        return services;
    }
}
