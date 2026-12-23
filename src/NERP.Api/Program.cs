using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NERP.Api.Adapters;
using NERP.Api.Endpoints;
using NERP.Api.Middleware;
using NERP.Domain.Shared;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Infrastructure;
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
            version = "3.0.0-alpha.6",
            architecture = "Modular Monolith",
            modules = new[] { "NERP.Modules.Platform", "NERP.Modules.Identity", "NERP.Modules.MasterData", "NERP.Modules.Inventory", "NERP.Modules.Procurement", "NERP.Modules.Sales" },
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
            description = "Phase 1-6 (Foundation, Platform/IAM, Master Data, Inventory, Procurement P2P, Sales O2C) API contract for NERP Enterprise V3."
        },
        paths = new Dictionary<string, object>
        {
            ["/live"] = new { get = new { summary = "Liveness probe" } },
            ["/ready"] = new { get = new { summary = "Readiness probe" } },
            ["/health"] = new { get = new { summary = "Aggregated health status" } },
            ["/api/v1/system/info"] = new { get = new { summary = "System & stack metadata" } },
            ["/api/v1/platform/tenants"] = new { post = new { summary = "Provision tenant & bootstrap admin (PlatformOperator)" } },
            ["/api/v1/auth/login"] = new { post = new { summary = "Authenticate user with tenantCode and register device" } },
            ["/api/v1/auth/refresh"] = new { post = new { summary = "Rotate refresh token with family reuse detection" } },
            ["/api/v1/auth/change-password"] = new { post = new { summary = "Change current user password" } },
            ["/api/v1/auth/me"] = new { get = new { summary = "Current authenticated principal, permissions, and scopes" } },
            ["/api/v1/iam/users"] = new { post = new { summary = "Create scoped tenant user" } },
            ["/api/v1/iam/devices/{deviceId}/revoke"] = new { post = new { summary = "Remote device & session revocation" } },
            ["/api/v1/platform/legal-entities"] = new { get = new { summary = "List legal entities" }, post = new { summary = "Create legal entity" } },
            ["/api/v1/platform/branches"] = new { get = new { summary = "List branches" }, post = new { summary = "Create branch" } },
            ["/api/v1/platform/warehouses"] = new { get = new { summary = "List warehouses" }, post = new { summary = "Create warehouse" } },
            ["/api/v1/platform/audit-logs"] = new { get = new { summary = "List append-only redacted tenant audit logs" } },
            ["/api/v1/masterdata/uoms"] = new { get = new { summary = "List UOMs" }, post = new { summary = "Create UOM" } },
            ["/api/v1/masterdata/categories"] = new { get = new { summary = "List categories" }, post = new { summary = "Create category" } },
            ["/api/v1/masterdata/brands"] = new { get = new { summary = "List brands" }, post = new { summary = "Create brand" } },
            ["/api/v1/masterdata/products"] = new { get = new { summary = "List products" }, post = new { summary = "Create product" } },
            ["/api/v1/masterdata/products/{productId}"] = new { put = new { summary = "Update product with optimistic concurrency" } },
            ["/api/v1/masterdata/products/{productId}/conversions"] = new { post = new { summary = "Add UOM conversion" } },
            ["/api/v1/masterdata/products/{productId}/barcodes"] = new { post = new { summary = "Assign product barcode" } },
            ["/api/v1/masterdata/products/import-csv"] = new { post = new { summary = "Bulk import products from CSV" } },
            ["/api/v1/masterdata/customers"] = new { get = new { summary = "List customers" }, post = new { summary = "Create customer" } },
            ["/api/v1/masterdata/suppliers"] = new { get = new { summary = "List suppliers" }, post = new { summary = "Create supplier" } },
            ["/api/v1/masterdata/price-lists"] = new { get = new { summary = "List price lists" }, post = new { summary = "Create price list" } },
            ["/api/v1/masterdata/price-lists/{priceListId}/items"] = new { post = new { summary = "Add effective-dated price list item" } },
            ["/api/v1/masterdata/price-lists/{priceListId}/resolve"] = new { get = new { summary = "Resolve effective unit price" } },
            ["/api/v1/inventory/receipts"] = new { post = new { summary = "Post idempotent stock receipt (MWA/FIFO)" } },
            ["/api/v1/inventory/issues"] = new { post = new { summary = "Post idempotent stock issue (MWA/FIFO + negative stock guard)" } },
            ["/api/v1/inventory/reservations"] = new { post = new { summary = "Atomically reserve available stock" } },
            ["/api/v1/inventory/reservations/release"] = new { post = new { summary = "Release reserved stock" } },
            ["/api/v1/inventory/transfers/issue"] = new { post = new { summary = "Issue inter-warehouse transfer into InTransit" } },
            ["/api/v1/inventory/transfers/{transferId}/receive"] = new { post = new { summary = "Receive InTransit transfer with optional shortage" } },
            ["/api/v1/inventory/adjustments"] = new { post = new { summary = "Post stock adjustment or damage with reason code" } },
            ["/api/v1/inventory/reversals"] = new { post = new { summary = "Append-only ledger reversal entry" } },
            ["/api/v1/inventory/balances"] = new { get = new { summary = "Query stock balances" } },
            ["/api/v1/inventory/ledger"] = new { get = new { summary = "Query immutable stock ledger entries" } },
            ["/api/v1/inventory/reconcile"] = new { get = new { summary = "Reconcile stock ledger sums against balance projections" } },
            ["/api/v1/inventory/outbox"] = new { get = new { summary = "Inspect emitted inventory.stock.posted outbox events" } },
            ["/api/v1/procurement/policy"] = new { put = new { summary = "Configure PO approval threshold and price variance tolerance" } },
            ["/api/v1/procurement/requisitions"] = new { post = new { summary = "Create Purchase Requisition" } },
            ["/api/v1/procurement/purchase-orders"] = new { get = new { summary = "List POs" }, post = new { summary = "Create PO" } },
            ["/api/v1/procurement/purchase-orders/{poId}/approve"] = new { post = new { summary = "Approve PO enforcing Segregation of Duties" } },
            ["/api/v1/procurement/purchase-orders/{poId}/cancel"] = new { post = new { summary = "Cancel PO before any GRN" } },
            ["/api/v1/procurement/purchase-orders/{poId}/close-short"] = new { post = new { summary = "Close remaining PO short with audit reason" } },
            ["/api/v1/procurement/purchase-orders/{poId}/grns"] = new { post = new { summary = "Post idempotent partial/full GRN with Inventory handoff" } },
            ["/api/v1/procurement/supplier-invoices"] = new { post = new { summary = "Post Supplier Invoice with 3-way match and variance check" } },
            ["/api/v1/procurement/supplier-invoices/{invoiceId}/approve-variance"] = new { post = new { summary = "Approve blocked price variance and emit AP outbox" } },
            ["/api/v1/procurement/returns"] = new { post = new { summary = "Post Purchase Return with Inventory stock issue and Debit Note outbox" } },
            ["/api/v1/procurement/outbox"] = new { get = new { summary = "Inspect Procurement AP/Debit Note outbox events" } },
            ["/api/v1/sales/policy"] = new { put = new { summary = "Configure Sales max discount and default tax rate" } },
            ["/api/v1/sales/quotations"] = new { post = new { summary = "Create Sales Quotation with server-authoritative pricing" } },
            ["/api/v1/sales/quotations/{quotationId}/convert"] = new { post = new { summary = "Convert valid single-use Quotation to Sales Order" } },
            ["/api/v1/sales/orders"] = new { get = new { summary = "List Sales Orders" }, post = new { summary = "Create Sales Order with pricing, credit check, and reservation" } },
            ["/api/v1/sales/orders/{orderId}/approve-discount"] = new { post = new { summary = "Approve above-limit discount" } },
            ["/api/v1/sales/orders/{orderId}/release-credit-hold"] = new { post = new { summary = "Release Credit Hold with sales:credit:override and audit reason" } },
            ["/api/v1/sales/orders/{orderId}/cancel"] = new { post = new { summary = "Cancel SO before DO and release reserved stock" } },
            ["/api/v1/sales/orders/{orderId}/deliveries"] = new { post = new { summary = "Post idempotent partial/full DO (releases reserve + posts COGS issue)" } },
            ["/api/v1/sales/invoices"] = new { post = new { summary = "Post Sales Invoice (<= delivered qty) and emit AR outbox" } },
            ["/api/v1/sales/returns"] = new { post = new { summary = "Post Sales Return (RestockOnHand/Damaged) and emit Credit Note outbox" } },
            ["/api/v1/sales/outbox"] = new { get = new { summary = "Inspect Sales AR/Credit Note outbox events" } }
        }
    }, new JsonSerializerOptions { WriteIndented = true });
}
