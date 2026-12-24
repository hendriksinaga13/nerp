using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NERP.BuildingBlocks.Application;
using NERP.Domain.Shared;
using NERP.Modules.IntegrationsAndBi.Application;
#if NERP_POSTGRES_ENABLED
using NERP.Persistence.Postgres;
#endif

namespace NERP.Worker;

public sealed class OutboxDispatcherWorker(
    OutboxProcessor processor,
    IConfiguration configuration,
    ILogger<OutboxDispatcherWorker> logger,
    IClock clock) : BackgroundService
{
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var baseSeconds = Math.Clamp(configuration.GetValue("Nerp:Worker:PollIntervalSeconds", 5), 1, 300);
        var baseInterval = TimeSpan.FromSeconds(baseSeconds);
        var consecutiveFailures = 0;

        logger.LogInformation(
            "NERP.Worker OutboxDispatcherWorker started at {UtcNow} (pollInterval={PollSeconds}s).",
            clock.UtcNow, baseSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay;
            try
            {
                var metrics = await processor.ProcessCycleAsync(ct: stoppingToken);
                consecutiveFailures = 0;

                if (metrics.OutboxProcessed > 0 || metrics.OutboxFailed > 0 || metrics.WebhooksDelivered > 0 || metrics.WebhooksDeadLettered > 0)
                {
                    logger.LogInformation(
                        "Worker cycle complete: tenants={Tenants} outboxProcessed={Processed} outboxFailed={Failed} webhooksDelivered={Delivered} webhooksRetried={Retried} webhooksDlq={Dlq}",
                        metrics.TenantsScanned, metrics.OutboxProcessed, metrics.OutboxFailed,
                        metrics.WebhooksDelivered, metrics.WebhooksRetried, metrics.WebhooksDeadLettered);
                }

                delay = baseInterval;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                var expSeconds = Math.Min(MaxBackoff.TotalSeconds, baseSeconds * Math.Pow(2, Math.Min(consecutiveFailures, 6)));
                var jitterMs = Random.Shared.Next(100, 750);
                delay = TimeSpan.FromSeconds(expSeconds) + TimeSpan.FromMilliseconds(jitterMs);
                logger.LogError(ex, "Worker cycle failed (attempt={Attempt}). Backing off for {DelayMs}ms.",
                    consecutiveFailures, (int)delay.TotalMilliseconds);
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        logger.LogInformation("NERP.Worker OutboxDispatcherWorker stopped gracefully at {UtcNow}.", clock.UtcNow);
    }
}

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(o =>
        {
            o.IncludeScopes = true;
            o.UseUtcTimestamp = true;
        });

        builder.Services.AddSingleton<IClock, SystemClock>();
        builder.Services.AddSingleton<WorkerTenantContextAccessor>();
        builder.Services.AddSingleton<ITenantContextAccessor>(sp => sp.GetRequiredService<WorkerTenantContextAccessor>());

        builder.Services.AddSingleton<IIntegrationsBiRepository, InMemoryIntegrationsBiRepository>();
        builder.Services.AddSingleton<IntegrationsBiService>();
        builder.Services.AddSingleton<IOutboxStore, InMemoryOutboxStore>();

#if NERP_POSTGRES_ENABLED
        var pgConn = PostgresPersistenceServiceCollectionExtensions.ResolveConnectionString(builder.Configuration);
        if (!string.IsNullOrWhiteSpace(pgConn))
        {
            builder.Services.AddNerpPostgresPersistence(builder.Configuration);
            Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.Replace(
                builder.Services, ServiceDescriptor.Singleton<IOutboxStore, PostgresOutboxStore>());
        }
#endif

        builder.Services.AddSingleton<IWebhookHttpDispatcher>(_ =>
        {
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(5)
            };
            var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
            return new HttpWebhookDispatcher(http);
        });

        builder.Services.AddSingleton<OutboxProcessor>();
        builder.Services.AddHostedService<OutboxDispatcherWorker>();

        using var host = builder.Build();
        await host.RunAsync();
    }
}
