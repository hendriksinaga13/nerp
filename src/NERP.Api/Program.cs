using System.Security.Cryptography;
using System.Text.Json;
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

        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            options.UseUtcTimestamp = true;
        });

        builder.Services.Configure<NerpServiceOptions>(builder.Configuration.GetSection(NerpServiceOptions.SectionName));
        builder.Services.AddSingleton<IClock, SystemClock>();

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
        builder.Services.AddSingleton<MasterDataService>();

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
        builder.Services.AddSingleton<FinanceService>();

        builder.Services.AddSingleton<IWarehouseRepository, InMemoryWarehouseRepository>();
        builder.Services.AddSingleton<WarehouseService>();

        builder.Services.AddSingleton<IDistributionRepository, InMemoryDistributionRepository>();
        builder.Services.AddSingleton<DistributionService>();

        builder.Services.AddSingleton<ISfaSyncRepository, InMemorySfaSyncRepository>();
        builder.Services.AddSingleton<SfaSyncService>();

        builder.Services.AddSingleton<ICompliancePromotionsRepository, InMemoryCompliancePromotionsRepository>();
        builder.Services.AddSingleton<CompliancePromotionsService>();

        builder.Services.AddSingleton<IIntegrationsBiRepository, InMemoryIntegrationsBiRepository>();
        builder.Services.AddSingleton<IntegrationsBiService>();

        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = ctx =>
            {
                ctx.ProblemDetails.Extensions["correlationId"] = ctx.HttpContext.TraceIdentifier;
            };
        });

        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy("NERP.Api process is alive."), tags: ["live"])
            .AddCheck("configuration", () =>
            {
                var dbConfigured = !string.IsNullOrWhiteSpace(
                    builder.Configuration["Nerp:Database:ConnectionString"]
                    ?? builder.Configuration["NERP_DB_CONNECTION_STRING"]);
                return HealthCheckResult.Healthy(
                    dbConfigured ? "Database connection string configured." : "Phase 2 in-memory RLS-mirror mode (EF Core + Npgsql ready for NuGet restore).");
            }, tags: ["ready"]);

        var app = builder.Build();

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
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

        app.MapGet("/health", async (HealthCheckService checks, CancellationToken ct) =>
        {
            var report = await checks.CheckHealthAsync(ct);
            return Results.Json(new
            {
                status = report.Status.ToString(),
                service = "NERP.Api",
                version = "3.0.0-alpha.2",
                checkedAtUtc = DateTimeOffset.UtcNow,
                checks = report.Entries.ToDictionary(e => e.Key, e => new { status = e.Value.Status.ToString(), description = e.Value.Description })
            }, statusCode: report.Status == HealthStatus.Healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });

        var v1 = app.MapGroup("/api/v1");
        v1.MapGet("/system/info", (IClock clock, IHostEnvironment env) => Results.Ok(new
        {
            product = "NERP Enterprise V3",
            service = "NERP.Api",
            version = "3.0.0-alpha.10",
            architecture = "Modular Monolith",
            modules = new[] { "NERP.Modules.Platform", "NERP.Modules.Identity", "NERP.Modules.MasterData", "NERP.Modules.Inventory", "NERP.Modules.Procurement", "NERP.Modules.Sales", "NERP.Modules.Finance", "NERP.Modules.Warehouse", "NERP.Modules.Distribution", "NERP.Modules.SfaSync", "NERP.Modules.ComplianceAndPromotions", "NERP.Modules.IntegrationsAndBi" },
            stack = new
            {
                desktop = "C# WPF (MVVM)",
                backend = "ASP.NET Core 8",
                database = "PostgreSQL (Shared Schema + RLS)",
                orm = "EF Core + Npgsql"
            },
            environment = env.EnvironmentName,
            serverTimeUtc = clock.UtcNow
        }));

        v1.MapPhase2Endpoints();
        v1.MapPhase3MasterDataEndpoints();
        v1.MapPhase4InventoryEndpoints();
        v1.MapPhase5ProcurementEndpoints();
        v1.MapPhase6SalesEndpoints();
        v1.MapPhase7FinanceEndpoints();
        v1.MapPhase8WmsDistributionEndpoints();
        v1.MapPhase9SfaSyncEndpoints();
        v1.MapPhase10Endpoints();

        app.MapGet("/openapi/v1.json", () => Results.Text(OpenApiDocumentJson, "application/json"));

        return app;
    }

    private static readonly string OpenApiDocumentJson = JsonSerializer.Serialize(new
    {
        openapi = "3.0.3",
        info = new
        {
            title = "NERP Enterprise V3 API",
            version = "v1",
            description = "Phase 1-7 (Foundation, Platform/IAM, Master Data, Inventory, Procurement, Sales O2C, Finance/GL) API contract."
        },
        paths = new Dictionary<string, object>
        {
            ["/live"] = new { get = new { summary = "Liveness probe" } },
            ["/ready"] = new { get = new { summary = "Readiness probe" } },
            ["/health"] = new { get = new { summary = "Aggregated health status" } },
            ["/api/v1/system/info"] = new { get = new { summary = "System & stack metadata" } },
            ["/api/v1/platform/tenants"] = new { post = new { summary = "Provision tenant & bootstrap admin" } },
            ["/api/v1/auth/login"] = new { post = new { summary = "Authenticate user with tenantCode and register device" } },
            ["/api/v1/auth/refresh"] = new { post = new { summary = "Rotate refresh token with family reuse detection" } },
            ["/api/v1/auth/me"] = new { get = new { summary = "Current authenticated principal, permissions, and scopes" } },
            ["/api/v1/finance/accounts"] = new { get = new { summary = "List COA accounts" }, post = new { summary = "Create COA account" } },
            ["/api/v1/finance/cost-centers"] = new { post = new { summary = "Create cost center" } },
            ["/api/v1/finance/periods"] = new { post = new { summary = "Create fiscal period" } },
            ["/api/v1/finance/periods/{periodId}/close"] = new { post = new { summary = "Close fiscal period" } },
            ["/api/v1/finance/periods/{periodId}/reopen"] = new { post = new { summary = "Reopen closed period (finance:period:reopen + reason)" } },
            ["/api/v1/finance/journals"] = new { get = new { summary = "List posted GL journals" }, post = new { summary = "Post balanced append-only GL journal" } },
            ["/api/v1/finance/journals/{journalId}/reverse"] = new { post = new { summary = "Post append-only GL reversal journal" } },
            ["/api/v1/finance/cash-bank"] = new { post = new { summary = "Create cash/bank treasury account" } },
            ["/api/v1/finance/ar/invoices"] = new { post = new { summary = "Record AR invoice with auto GL journal" } },
            ["/api/v1/finance/ap/bills"] = new { post = new { summary = "Record AP bill with auto GL journal" } },
            ["/api/v1/finance/settlements"] = new { post = new { summary = "Post AR receipt or AP payment with auto GL journal" } },
            ["/api/v1/finance/reconcile-subledger"] = new { get = new { summary = "Reconcile AR/AP subledger open balances against GL control account" } },
            ["/api/v1/finance/reports/trial-balance"] = new { get = new { summary = "Generate balanced Trial Balance" } },
            ["/api/v1/finance/reports/profit-and-loss"] = new { get = new { summary = "Generate Profit & Loss statement" } },
            ["/api/v1/finance/reports/balance-sheet"] = new { get = new { summary = "Generate Balance Sheet verifying Assets == Liabilities + Equity" } }
        }
    }, new JsonSerializerOptions { WriteIndented = true });
}
