using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NERP.Api.Adapters;
using NERP.Api.Endpoints;
using NERP.Api.Middleware;
using NERP.Domain.Shared;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.Distribution.Application;
using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Infrastructure;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Infrastructure;
using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Infrastructure;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Infrastructure;
using NERP.Modules.Platform.Application;
using NERP.Modules.Platform.Infrastructure;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Procurement.Infrastructure;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Infrastructure;
using NERP.Modules.SfaSync.Application;
using NERP.Modules.Warehouse.Application;

namespace NERP.Api;

public sealed class NerpServiceOptions
{
    public const string SectionName = "Nerp";
    public string ServiceName { get; set; } = "NERP.Api";
    public string EnvironmentName { get; set; } = "Development";
    public NerpDatabaseOptions Database { get; set; } = new();
}

public sealed class NerpDatabaseOptions
{
    public string ConnectionString { get; set; } = string.Empty;
}

public static class Program
{
    public static void Main(string[] args)
    {
        var app = BuildApplication(args);
        app.Run();
    }

    public static WebApplication BuildApplication(string[]? args = null)
    {
        var builder = WebApplication.CreateBuilder(args ?? []);

        var programDataSecrets = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "NERP.Enterprise.V3",
            "server-secrets.json");
        builder.Configuration.AddJsonFile(programDataSecrets, optional: true, reloadOnChange: false);

        var localAppDataSecrets = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NERP.Enterprise.V3",
            "server-secrets.json");
        builder.Configuration.AddJsonFile(localAppDataSecrets, optional: true, reloadOnChange: false);

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            options.UseUtcTimestamp = true;
        });

        builder.Services.Configure<NerpServiceOptions>(builder.Configuration.GetSection(NerpServiceOptions.SectionName));
        builder.Services.AddSingleton<IClock, SystemClock>();
        builder.Services.AddSingleton<FirstRunSetupGate>();

        // Security options from configuration/environment — never hardcoded secrets
        var jwtSecret = builder.Configuration["Nerp:Security:JwtSecret"]
            ?? builder.Configuration["NERP_JWT_SECRET"]
            ?? (builder.Environment.IsProduction()
                ? throw new InvalidOperationException("NERP_JWT_SECRET is required in Production.")
                : Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));

        var operatorKey = builder.Configuration["Nerp:Security:OperatorApiKey"]
            ?? builder.Configuration["NERP_OPERATOR_API_KEY"]
            ?? string.Empty;

        builder.Services.AddSingleton(new JwtOptions("nerp-v3-api", "nerp-v3-clients", jwtSecret));
        builder.Services.AddSingleton(new OperatorProvisioningOptions(operatorKey));

        // Phase 2 Modules: Platform & Identity (strictly decoupled via ports)
        builder.Services.AddSingleton<IPlatformRepository, InMemoryPlatformRepository>();
        builder.Services.AddSingleton<PlatformService>();

        builder.Services.AddSingleton<IIdentityRepository, InMemoryIdentityRepository>();
        builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        builder.Services.AddSingleton<IJwtTokenService, HmacJwtTokenService>();
        builder.Services.AddSingleton<IdentityService>();

        builder.Services.AddSingleton<IMasterDataRepository, InMemoryMasterDataRepository>();
        builder.Services.AddSingleton<ICustomerMdmRepository, InMemoryCustomerMdmRepository>();
        builder.Services.AddSingleton<IProductMdmRepository, InMemoryProductMdmRepository>();
        builder.Services.AddSingleton<MasterDataService>();
        builder.Services.AddSingleton<CustomerMdmService>();
        builder.Services.AddSingleton<ProductMdmService>();

        builder.Services.AddSingleton<IInventoryRepository, InMemoryInventoryRepository>();
        builder.Services.AddSingleton<InventoryService>();

        builder.Services.AddSingleton<IProcurementRepository, InMemoryProcurementRepository>();
        builder.Services.AddSingleton<IInventoryProcurementPort, InventoryProcurementPortAdapter>();
        builder.Services.AddSingleton<ProcurementService>();

        builder.Services.AddSingleton<ISalesRepository, InMemorySalesRepository>();
        builder.Services.AddSingleton<ISalesPricingCreditPort, SalesPricingCreditPortAdapter>();
        builder.Services.AddSingleton<ISalesInventoryPort, SalesInventoryPortAdapter>();
        builder.Services.AddSingleton<SalesService>();

        builder.Services.AddSingleton<IFinanceRepository, InMemoryFinanceRepository>();
        builder.Services.AddSingleton<IFinanceEnterpriseRepository, InMemoryFinanceEnterpriseRepository>();
        builder.Services.AddSingleton<FinanceService>();
        builder.Services.AddSingleton<FinanceEnterpriseService>();

        builder.Services.AddSingleton<IWarehouseRepository, InMemoryWarehouseRepository>();
        builder.Services.AddSingleton<WarehouseService>();

        builder.Services.AddSingleton<IDistributionRepository, InMemoryDistributionRepository>();
        builder.Services.AddSingleton<DistributionService>();

        builder.Services.AddSingleton<ISfaSyncRepository, InMemorySfaSyncRepository>();
        builder.Services.AddSingleton<SfaSyncService>();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<NERP.BuildingBlocks.Application.ITenantContextAccessor, HttpContextTenantContextAccessor>();

        builder.Services.AddSingleton<ICompliancePromotionsRepository, InMemoryCompliancePromotionsRepository>();
        builder.Services.AddSingleton<CompliancePromotionsService>();

        builder.Services.AddSingleton<IIntegrationsBiRepository, InMemoryIntegrationsBiRepository>();
        builder.Services.AddSingleton<IntegrationsBiService>();

        builder.Services.AddSingleton<NERP.Modules.Hr.Application.IHrRepository, NERP.Modules.Hr.Infrastructure.InMemoryHrRepository>();
        builder.Services.AddSingleton<NERP.Modules.Hr.Application.IHrFinancePostingPort, HrFinancePostingPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Hr.Application.IHrIdentityRevocationPort, HrIdentityRevocationPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Hr.Application.HrService>();
        builder.Services.AddSingleton<NERP.Modules.Hr.Application.HrPayrollService>();
        builder.Services.AddSingleton<NERP.Modules.Hr.Application.HrLifecyclePerfLmsService>();
        builder.Services.AddSingleton<NERP.Modules.Hr.Application.HrTalentWellnessAnalyticsService>();

        builder.Services.AddSingleton<NERP.Modules.Pricing.Application.IPricingRepository, NERP.Modules.Pricing.Application.InMemoryPricingRepository>();
        builder.Services.AddSingleton<NERP.Modules.Pricing.Domain.IPricingMasterDataPort, NERP.Api.Adapters.PricingMasterDataPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Pricing.Domain.IPricingPromoTaxPort, NERP.Api.Adapters.PricingPromoTaxPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Pricing.Application.PricingEngineService>();

        builder.Services.AddSingleton<NERP.Modules.Promotion.Application.IPromotionRepository, NERP.Modules.Promotion.Application.InMemoryPromotionRepository>();
        builder.Services.AddSingleton<NERP.Modules.Promotion.Domain.IPromotionMasterDataPort, NERP.Api.Adapters.PromotionMasterDataPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Promotion.Application.PromotionEngineService>();

        builder.Services.AddSingleton<NERP.Modules.Sales.Application.ISalesCommercialRepository, NERP.Modules.Sales.Application.InMemorySalesCommercialRepository>();
        builder.Services.AddSingleton<NERP.Modules.Sales.Domain.ISalesPricingPort, NERP.Api.Adapters.SalesPricingPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Sales.Domain.ISalesPromotionPort, NERP.Api.Adapters.SalesPromotionPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Sales.Domain.ISalesTaxPort, NERP.Api.Adapters.SalesTaxPortAdapter>();
        builder.Services.AddSingleton<NERP.Modules.Sales.Application.SalesCommercialOrchestrationService>();

        var pgConnectionString = builder.Configuration["Nerp:Database:ConnectionString"]
            ?? builder.Configuration["NERP_DB_CONNECTION_STRING"];
        var postgresActive = false;
#if NERP_POSTGRES_ENABLED
        pgConnectionString = NERP.Persistence.Postgres.PostgresPersistenceServiceCollectionExtensions.ResolveConnectionString(builder.Configuration);
        if (!string.IsNullOrWhiteSpace(pgConnectionString))
        {
            NERP.Persistence.Postgres.PostgresPersistenceServiceCollectionExtensions.AddNerpPostgresPersistence(builder.Services, builder.Configuration);
            postgresActive = true;
        }
#endif

        var runtimePersistence = new RuntimePersistenceInfo(
            postgresActive,
            postgresActive ? "PostgreSQL 16 (Permanen)" : "InMemory (Sementara)",
            postgresActive ? "EF Core 8 + Npgsql (PostgreSQL 16 — 15/15 Relational)" : "InMemory (Set NERP_DB_HOST/NERP_DB_PASSWORD or NERP_DB_CONNECTION_STRING to activate EF Core/Npgsql)",
            "3.4.0");
        builder.Services.AddSingleton(runtimePersistence);

        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = ctx =>
            {
                ctx.ProblemDetails.Extensions["correlationId"] = ctx.HttpContext.TraceIdentifier;
            };
        });

        var sensitivePermitLimit = int.TryParse(builder.Configuration["Nerp:Security:SensitiveRateLimitPerMinute"], out var parsedLimit) && parsedLimit > 0
            ? parsedLimit
            : 60;

        builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                                     | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 2;
        });

        var allowedOrigins = (builder.Configuration["Nerp:Security:AllowedCorsOrigins"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("NerpDefaultCors", policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
                }
                else
                {
                    policy.SetIsOriginAllowed(origin =>
                        Uri.TryCreate(origin, UriKind.Absolute, out var u) && u.IsLoopback)
                        .AllowAnyHeader()
                        .AllowAnyMethod();
                }
            });
        });

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
            {
                context.HttpContext.Response.ContentType = "application/problem+json";
                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    type = "https://nerp.internal/errors/rate_limit_exceeded",
                    title = "RATE_LIMIT_EXCEEDED",
                    status = StatusCodes.Status429TooManyRequests,
                    detail = "Too many requests to sensitive endpoint. Please retry later.",
                    correlationId = context.HttpContext.TraceIdentifier
                }, ct);
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var path = httpContext.Request.Path.Value ?? string.Empty;
                var isSensitive = path.StartsWith("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase)
                                  || path.StartsWith("/api/v1/auth/refresh", StringComparison.OrdinalIgnoreCase)
                                  || path.StartsWith("/api/v1/setup/bootstrap", StringComparison.OrdinalIgnoreCase)
                                  || path.StartsWith("/api/v1/platform/tenants", StringComparison.OrdinalIgnoreCase)
                                  || path.StartsWith("/api/v1/sfa/sync/batch", StringComparison.OrdinalIgnoreCase)
                                  || path.StartsWith("/api/v1/tax/faktur-pajak/export", StringComparison.OrdinalIgnoreCase);

                if (!isSensitive)
                {
                    return RateLimitPartition.GetNoLimiter("general");
                }

                var key = $"{httpContext.Connection.RemoteIpAddress}:{path.ToLowerInvariant()}";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = sensitivePermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
            });
        });

        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy("NERP.Api process is alive."), tags: ["live"])
            .AddCheck<DatabaseReadinessHealthCheck>("database", tags: ["ready"]);

        var app = builder.Build();

        app.UseForwardedHeaders();
        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["X-Permitted-Cross-Domain-Policies"] = "none";
            await next();
        });
        app.UseCors("NerpDefaultCors");
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseRateLimiter();
        app.UseMiddleware<JwtTenantAuthMiddleware>();

        app.MapGet("/live", async (HealthCheckService checks, CancellationToken ct) =>
        {
            var report = await checks.CheckHealthAsync(r => r.Tags.Contains("live"), ct);
            return Results.Json(new
            {
                status = report.Status.ToString(),
                probe = "live",
                checkedAtUtc = DateTimeOffset.UtcNow
            }, statusCode: report.Status == HealthStatus.Healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });

        app.MapGet("/ready", async (HealthCheckService checks, CancellationToken ct) =>
        {
            var report = await checks.CheckHealthAsync(r => r.Tags.Contains("ready"), ct);
            return Results.Json(new
            {
                status = report.Status.ToString(),
                probe = "ready",
                checkedAtUtc = DateTimeOffset.UtcNow,
                checks = report.Entries.ToDictionary(e => e.Key, e => new { status = e.Value.Status.ToString(), description = e.Value.Description })
            }, statusCode: report.Status == HealthStatus.Healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });

        app.MapGet("/health", async (HealthCheckService checks, RuntimePersistenceInfo persistence, CancellationToken ct) =>
        {
            var report = await checks.CheckHealthAsync(ct);
            return Results.Json(new
            {
                status = report.Status.ToString(),
                service = "NERP.Api",
                version = persistence.AppVersion,
                checkedAtUtc = DateTimeOffset.UtcNow,
                checks = report.Entries.ToDictionary(e => e.Key, e => new { status = e.Value.Status.ToString(), description = e.Value.Description })
            }, statusCode: report.Status == HealthStatus.Healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });

        var v1 = app.MapGroup("/api/v1");
        v1.MapGet("/system/info", (IClock clock, IHostEnvironment env, RuntimePersistenceInfo persistence) => Results.Ok(new
        {
            product = "NERP Enterprise V3",
            service = "NERP.Api",
            version = persistence.AppVersion,
            architecture = "Modular Monolith",
            modules = new[] { "NERP.Modules.Platform", "NERP.Modules.Identity", "NERP.Modules.MasterData", "NERP.Modules.Inventory", "NERP.Modules.Procurement", "NERP.Modules.Sales", "NERP.Modules.Finance", "NERP.Modules.Warehouse", "NERP.Modules.Distribution", "NERP.Modules.SfaSync", "NERP.Modules.ComplianceAndPromotions", "NERP.Modules.IntegrationsAndBi", "NERP.Modules.Hr", "NERP.Modules.Pricing", "NERP.Modules.Promotion" },
            stack = new
            {
                desktop = "C# WPF (MVVM)",
                backend = "ASP.NET Core 8",
                database = "PostgreSQL 16 (Shared Schema + FORCE RLS)",
                orm = "EF Core + Npgsql",
                persistenceMode = persistence.ModeDescription,
                persistenceModeShort = persistence.ModeShortLabel,
                isPersistentDatabase = persistence.IsPersistentDatabase
            },
            environment = env.EnvironmentName,
            serverTimeUtc = clock.UtcNow
        }));

        v1.MapSystemDiagnosticsEndpoints();
        v1.MapPhase2Endpoints();
        v1.MapPhase3MasterDataEndpoints();
        v1.MapCustomerMdmEndpoints();
        v1.MapProductMdmEndpoints();
        v1.MapPhase4InventoryEndpoints();
        v1.MapPhase5ProcurementEndpoints();
        v1.MapPhase6SalesEndpoints();
        v1.MapPhase7FinanceEndpoints();
        v1.MapFinanceEnterpriseEndpoints();
        v1.MapPhase8WmsDistributionEndpoints();
        v1.MapPhase9SfaSyncEndpoints();
        v1.MapPhase10Endpoints();
        v1.MapHrEndpoints();
        v1.MapPricingEngineEndpoints();
        v1.MapPromotionEngineEndpoints();
        v1.MapSalesCommercialEndpoints();
        v1.MapFirstRunSetupEndpoints();

        app.MapGet("/openapi/v1.json", (EndpointDataSource endpointDataSource, RuntimePersistenceInfo persistence) =>
        {
            var paths = new SortedDictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var endpoint in endpointDataSource.Endpoints.OfType<RouteEndpoint>())
            {
                var rawPattern = endpoint.RoutePattern.RawText;
                if (string.IsNullOrWhiteSpace(rawPattern) || rawPattern.Equals("/openapi/v1.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                var normalized = "/" + rawPattern.TrimStart('/');
                var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];

                if (!paths.TryGetValue(normalized, out var ops))
                {
                    ops = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    paths[normalized] = ops;
                }

                foreach (var method in methods)
                {
                    ops[method.ToLowerInvariant()] = new
                    {
                        summary = $"{method.ToUpperInvariant()} {normalized}",
                        responses = new Dictionary<string, object>
                        {
                            ["200"] = new { description = "Success" },
                            ["401"] = new { description = "Unauthorized" },
                            ["403"] = new { description = "Forbidden / Tenant or RBAC Scope Violation" },
                            ["429"] = new { description = "Rate Limit Exceeded (Sensitive Endpoints)" }
                        }
                    };
                }
            }

            var doc = new
            {
                openapi = "3.0.3",
                info = new
                {
                    title = "NERP Enterprise V3 API",
                    version = persistence.AppVersion,
                    description = "Complete Phase 1–10 Modular Monolith REST API contract (Platform, IAM, MasterData, Inventory, Procurement, Sales O2C, Finance GL, WMS, Distribution, SFA Sync, Indonesia Tax/Coretax, Promotions, Integration Hub, BI)."
                },
                paths
            };

            return Results.Text(JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }), "application/json");
        });

        return app;
    }
}
