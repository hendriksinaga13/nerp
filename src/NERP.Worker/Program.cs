using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NERP.Domain.Shared;

namespace NERP.Worker;

public sealed class OutboxDispatcherWorker(ILogger<OutboxDispatcherWorker> logger, IClock clock) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("NERP.Worker OutboxDispatcherWorker started at {UtcNow}.", clock.UtcNow);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Phase 2+ will poll persisted PostgreSQL outbox_messages via EF Core + Npgsql
                // with bounded exponential backoff, jitter, idempotency, and dead-letter controls.
                await Task.Delay(PollInterval, stoppingToken);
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
        builder.Services.AddHostedService<OutboxDispatcherWorker>();

        using var host = builder.Build();
        await host.RunAsync();
    }
}
