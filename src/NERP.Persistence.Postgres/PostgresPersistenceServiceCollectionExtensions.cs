using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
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
    /// Resolves PostgreSQL connection string safely from either discrete environment variables
    /// (via NpgsqlConnectionStringBuilder — immune to password delimiter injection, BUG-P0-41)
    /// or Nerp:Database:ConnectionString / NERP_DB_CONNECTION_STRING.
    /// </summary>
    public static string? ResolveConnectionString(IConfiguration configuration)
    {
        var explicitConn = configuration["Nerp:Database:ConnectionString"]
                           ?? configuration["NERP_DB_CONNECTION_STRING"];
        if (!string.IsNullOrWhiteSpace(explicitConn))
        {
            return explicitConn;
        }

        var host = configuration["Nerp:Database:Host"] ?? configuration["NERP_DB_HOST"];
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var portRaw = configuration["Nerp:Database:Port"] ?? configuration["NERP_DB_PORT"];
        var database = configuration["Nerp:Database:Name"] ?? configuration["NERP_DB_NAME"] ?? "nerp_v3";
        var username = configuration["Nerp:Database:Username"] ?? configuration["NERP_DB_USER"] ?? "nerp_app";
        var password = configuration["Nerp:Database:Password"] ?? configuration["NERP_DB_PASSWORD"];
        var sslModeRaw = configuration["Nerp:Database:SslMode"] ?? configuration["NERP_DB_SSL_MODE"] ?? "Prefer";

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "NERP_DB_PASSWORD (or Nerp:Database:Password) is required when NERP_DB_HOST is configured.");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = host.Trim(),
            Port = int.TryParse(portRaw, out var p) && p is > 0 and <= 65535 ? p : 5432,
            Database = database.Trim(),
            Username = username.Trim(),
            Password = password,
            SslMode = Enum.TryParse<SslMode>(sslModeRaw, ignoreCase: true, out var ssl) ? ssl : SslMode.Prefer
        };

        return builder.ConnectionString;
    }

    /// <summary>
    /// Switches ALL 12 NERP Enterprise V3 modules from InMemory to EF Core 8 + Npgsql
    /// (PostgreSQL 16 / Supabase / AWS RDS / Neon / VPS) using IDbContextFactory +
    /// TenantRlsConnectionInterceptor + transient retry-on-failure (12/12 Direct Relational Tables — Wave DB-2).
    /// </summary>
    public static IServiceCollection AddNerpPostgresPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = ResolveConnectionString(configuration);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "PostgreSQL configuration is required (set NERP_DB_HOST+NERP_DB_PASSWORD or Nerp:Database:ConnectionString / NERP_DB_CONNECTION_STRING).");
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

        // Replace ALL 12 InMemory module repositories with direct relational EF Core 8 + Npgsql implementations
        services.Replace(ServiceDescriptor.Singleton<IPlatformRepository, PostgresPlatformRepository>());
        services.Replace(ServiceDescriptor.Singleton<IIdentityRepository, PostgresIdentityRepository>());
        services.Replace(ServiceDescriptor.Singleton<IMasterDataRepository, PostgresMasterDataRepository>());
        services.Replace(ServiceDescriptor.Singleton<ICustomerMdmRepository, PostgresMasterDataRepository>());
        services.Replace(ServiceDescriptor.Singleton<IProductMdmRepository, PostgresMasterDataRepository>());
        services.Replace(ServiceDescriptor.Singleton<IInventoryRepository, PostgresInventoryRepository>());
        services.Replace(ServiceDescriptor.Singleton<IProcurementRepository, PostgresProcurementRepository>());
        services.Replace(ServiceDescriptor.Singleton<ISalesRepository, PostgresSalesRepository>());
        services.Replace(ServiceDescriptor.Singleton<IFinanceRepository, PostgresFinanceRepository>());
        services.Replace(ServiceDescriptor.Singleton<IFinanceEnterpriseRepository, PostgresFinanceRepository>());
        services.Replace(ServiceDescriptor.Singleton<IWarehouseRepository, PostgresWarehouseRepository>());
        services.Replace(ServiceDescriptor.Singleton<IDistributionRepository, PostgresDistributionRepository>());
        services.Replace(ServiceDescriptor.Singleton<ISfaSyncRepository, PostgresSfaSyncRepository>());
        services.Replace(ServiceDescriptor.Singleton<ICompliancePromotionsRepository, PostgresCompliancePromotionsRepository>());
        services.Replace(ServiceDescriptor.Singleton<IIntegrationsBiRepository, PostgresIntegrationsBiRepository>());
        services.Replace(ServiceDescriptor.Singleton<NERP.Modules.Hr.Application.IHrRepository, PostgresHrRepository>());
        services.Replace(ServiceDescriptor.Singleton<NERP.Modules.Pricing.Application.IPricingRepository, PostgresPricingRepository>());
        services.Replace(ServiceDescriptor.Singleton<NERP.Modules.Promotion.Application.IPromotionRepository, PostgresPromotionRepository>());
        services.Replace(ServiceDescriptor.Singleton<NERP.Modules.Sales.Application.ISalesCommercialRepository, PostgresSalesCommercialRepository>());

        return services;
    }
}
