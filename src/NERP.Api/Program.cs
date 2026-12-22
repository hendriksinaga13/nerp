using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NERP.Api.Middleware;
using NERP.Domain.Shared;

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
                    dbConfigured ? "Database connection string configured." : "Foundation mode (database connection pending Phase 2 EF Core wiring).");
            }, tags: ["ready"]);

        var app = builder.Build();

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages();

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
                version = "3.0.0-alpha.1",
                checkedAtUtc = DateTimeOffset.UtcNow,
                checks = report.Entries.ToDictionary(e => e.Key, e => new { status = e.Value.Status.ToString(), description = e.Value.Description })
            }, statusCode: report.Status == HealthStatus.Healthy ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });

        var v1 = app.MapGroup("/api/v1");
        v1.MapGet("/system/info", (IClock clock, IHostEnvironment env) => Results.Ok(new
        {
            product = "NERP Enterprise V3",
            service = "NERP.Api",
            version = "3.0.0-alpha.1",
            architecture = "Modular Monolith",
            stack = new
            {
                desktop = "C# WPF (MVVM)",
                backend = "ASP.NET Core 8",
                database = "PostgreSQL",
                orm = "EF Core + Npgsql"
            },
            environment = env.EnvironmentName,
            serverTimeUtc = clock.UtcNow
        }));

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
            description = "Phase 1 Engineering Foundation API contract for NERP Enterprise V3."
        },
        paths = new Dictionary<string, object>
        {
            ["/live"] = new { get = new { summary = "Liveness probe", responses = new Dictionary<string, object> { ["200"] = new { description = "Alive" } } } },
            ["/ready"] = new { get = new { summary = "Readiness probe", responses = new Dictionary<string, object> { ["200"] = new { description = "Ready" } } } },
            ["/health"] = new { get = new { summary = "Aggregated health status", responses = new Dictionary<string, object> { ["200"] = new { description = "Healthy" } } } },
            ["/api/v1/system/info"] = new { get = new { summary = "System & stack metadata", responses = new Dictionary<string, object> { ["200"] = new { description = "System info" } } } }
        }
    }, new JsonSerializerOptions { WriteIndented = true });
}
