using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using NERP.BuildingBlocks.Application;
using NERP.Domain.Shared;
using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.IntegrationsAndBi.Domain;
#if NERP_POSTGRES_ENABLED
using Microsoft.EntityFrameworkCore;
using NERP.Persistence.Postgres;
#endif

namespace NERP.Worker;

public sealed class WorkerTenantContextAccessor : ITenantContextAccessor
{
    private static readonly AsyncLocal<TenantContext?> CurrentContext = new();

    public TenantContext? Current => CurrentContext.Value;

    public IDisposable BeginTenantScope(Guid tenantId, Guid? legalEntityId = null, Guid? branchId = null)
    {
        var previous = CurrentContext.Value;
        CurrentContext.Value = new TenantContext(tenantId, legalEntityId, branchId);
        return new ScopeRestore(previous);
    }

    private sealed class ScopeRestore(TenantContext? previous) : IDisposable
    {
        public void Dispose() => CurrentContext.Value = previous;
    }
}

public sealed record OutboxCycleMetrics(
    int TenantsScanned,
    int OutboxProcessed,
    int OutboxFailed,
    int WebhooksDelivered,
    int WebhooksRetried,
    int WebhooksDeadLettered);

public interface IOutboxStore
{
    Task<IReadOnlyList<Guid>> ListActiveTenantIdsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListPendingBatchAsync(Guid tenantId, int batchSize, int maxAttempts, CancellationToken ct = default);
    Task MarkProcessedAsync(Guid tenantId, Guid messageId, DateTimeOffset processedAtUtc, CancellationToken ct = default);
    Task MarkFailedAttemptAsync(Guid tenantId, Guid messageId, int attemptCount, string error, CancellationToken ct = default);
}

public interface IWebhookHttpDispatcher
{
    Task<(bool Succeeded, string? Error)> SendAsync(
        WebhookSubscription subscription,
        WebhookDelivery delivery,
        string freshSignature,
        long freshTimestamp,
        CancellationToken ct = default);
}

public sealed class HttpWebhookDispatcher : IWebhookHttpDispatcher
{
    private readonly HttpClient _http;

    public HttpWebhookDispatcher(HttpClient http)
    {
        _http = http;
    }

    public async Task<(bool Succeeded, string? Error)> SendAsync(
        WebhookSubscription subscription,
        WebhookDelivery delivery,
        string freshSignature,
        long freshTimestamp,
        CancellationToken ct = default)
    {
        try
        {
            if (!Uri.TryCreate(subscription.TargetUrl, UriKind.Absolute, out var uri)
                || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Blocked non-HTTPS webhook target URL.");
            }

            using var req = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(delivery.PayloadJson, Encoding.UTF8, "application/json")
            };
            req.Headers.UserAgent.Add(new ProductInfoHeaderValue("NERP-Enterprise-Worker", "3.1"));
            req.Headers.TryAddWithoutValidation("X-Nerp-Event", delivery.EventType);
            req.Headers.TryAddWithoutValidation("X-Nerp-Delivery-Id", delivery.Id.ToString("D"));
            req.Headers.TryAddWithoutValidation("X-Nerp-Timestamp", freshTimestamp.ToString());
            req.Headers.TryAddWithoutValidation("X-Nerp-Signature", freshSignature);

            using var resp = await _http.SendAsync(req, ct);
            if (resp.IsSuccessStatusCode)
            {
                return (true, null);
            }

            return (false, $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (false, "Webhook HTTP request timed out.");
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            return (false, msg.Length > 500 ? msg[..500] : msg);
        }
    }
}

public sealed class InMemoryOutboxStore : IOutboxStore
{
    private readonly ConcurrentDictionary<Guid, byte> _tenants = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), OutboxMessage> _messages = new();

    public void RegisterTenant(Guid tenantId) => _tenants[tenantId] = 1;

    public void Enqueue(OutboxMessage message)
    {
        _tenants[message.TenantId] = 1;
        _messages[(message.TenantId, message.Id)] = message;
    }

    public OutboxMessage? Get(Guid tenantId, Guid messageId) =>
        _messages.TryGetValue((tenantId, messageId), out var msg) ? msg : null;

    public Task<IReadOnlyList<Guid>> ListActiveTenantIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_tenants.Keys.ToList());

    public Task<IReadOnlyList<OutboxMessage>> ListPendingBatchAsync(Guid tenantId, int batchSize, int maxAttempts, CancellationToken ct = default)
    {
        IReadOnlyList<OutboxMessage> batch = _messages.Values
            .Where(m => m.TenantId == tenantId && !m.ProcessedAtUtc.HasValue && m.AttemptCount < maxAttempts)
            .OrderBy(m => m.OccurredAtUtc)
            .Take(batchSize)
            .ToList();
        return Task.FromResult(batch);
    }

    public Task MarkProcessedAsync(Guid tenantId, Guid messageId, DateTimeOffset processedAtUtc, CancellationToken ct = default)
    {
        if (_messages.TryGetValue((tenantId, messageId), out var existing))
        {
            _messages[(tenantId, messageId)] = existing with { ProcessedAtUtc = processedAtUtc, LastError = null };
        }
        return Task.CompletedTask;
    }

    public Task MarkFailedAttemptAsync(Guid tenantId, Guid messageId, int attemptCount, string error, CancellationToken ct = default)
    {
        if (_messages.TryGetValue((tenantId, messageId), out var existing))
        {
            _messages[(tenantId, messageId)] = existing with { AttemptCount = attemptCount, LastError = error };
        }
        return Task.CompletedTask;
    }
}

#if NERP_POSTGRES_ENABLED
public sealed class PostgresOutboxStore(IDbContextFactory<NerpPostgresDbContext> factory) : IOutboxStore
{
    public async Task<IReadOnlyList<Guid>> ListActiveTenantIdsAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Tenants.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.CreatedAtUtc)
            .Select(t => t.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxMessage>> ListPendingBatchAsync(Guid tenantId, int batchSize, int maxAttempts, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.OutboxMessages
            .FromSqlRaw(
                """
                SELECT * FROM platform.outbox_messages
                WHERE tenant_id = {0} AND processed_at_utc IS NULL AND attempt_count < {1}
                ORDER BY occurred_at_utc ASC
                LIMIT {2}
                FOR UPDATE SKIP LOCKED
                """,
                tenantId, maxAttempts, batchSize)
            .AsNoTracking()
            .ToListAsync(ct);

        return rows.Select(r => new OutboxMessage(
            r.Id, r.TenantId, r.EventType, r.PayloadJson, r.CorrelationId,
            r.OccurredAtUtc, r.AttemptCount, r.ProcessedAtUtc, r.LastError)).ToList();
    }

    public async Task MarkProcessedAsync(Guid tenantId, Guid messageId, DateTimeOffset processedAtUtc, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.OutboxMessages
            .Where(x => x.TenantId == tenantId && x.Id == messageId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ProcessedAtUtc, processedAtUtc)
                .SetProperty(x => x.LastError, (string?)null), ct);
    }

    public async Task MarkFailedAttemptAsync(Guid tenantId, Guid messageId, int attemptCount, string error, CancellationToken ct = default)
    {
        var safeError = error.Length > 512 ? error[..512] : error;
        await using var db = await factory.CreateDbContextAsync(ct);
        await db.OutboxMessages
            .Where(x => x.TenantId == tenantId && x.Id == messageId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.AttemptCount, attemptCount)
                .SetProperty(x => x.LastError, safeError), ct);
    }
}
#endif

public sealed class OutboxProcessor(
    IOutboxStore outboxStore,
    IIntegrationsBiRepository integrationsRepo,
    IntegrationsBiService integrationsService,
    IWebhookHttpDispatcher webhookDispatcher,
    WorkerTenantContextAccessor tenantAccessor,
    IClock clock,
    ILogger<OutboxProcessor> logger)
{
    public const int DefaultBatchSize = 50;
    public const int DefaultMaxOutboxAttempts = 5;

    public async Task<OutboxCycleMetrics> ProcessCycleAsync(
        int batchSize = DefaultBatchSize,
        int maxOutboxAttempts = DefaultMaxOutboxAttempts,
        CancellationToken ct = default)
    {
        var tenants = await outboxStore.ListActiveTenantIdsAsync(ct);
        int outboxProcessed = 0, outboxFailed = 0, webhooksDelivered = 0, webhooksRetried = 0, webhooksDeadLettered = 0;

        foreach (var tenantId in tenants)
        {
            if (ct.IsCancellationRequested) break;

            using var scope = tenantAccessor.BeginTenantScope(tenantId);
            var now = clock.UtcNow;

            // 1. Poll pending domain outbox events for this tenant and enqueue subscribed webhooks
            var batch = await outboxStore.ListPendingBatchAsync(tenantId, batchSize, maxOutboxAttempts, ct);
            foreach (var msg in batch)
            {
                if (ct.IsCancellationRequested) break;
                try
                {
                    var enq = await integrationsService.EnqueueOutboundEventAsync(tenantId, msg.EventType, msg.PayloadJson, now, ct);
                    if (!enq.IsSuccess)
                    {
                        var nextAttempt = msg.AttemptCount + 1;
                        await outboxStore.MarkFailedAttemptAsync(tenantId, msg.Id, nextAttempt, enq.Error?.Message ?? "Enqueue failed", ct);
                        outboxFailed++;
                        continue;
                    }

                    await outboxStore.MarkProcessedAsync(tenantId, msg.Id, clock.UtcNow, ct);
                    outboxProcessed++;
                }
                catch (Exception ex)
                {
                    var nextAttempt = msg.AttemptCount + 1;
                    await outboxStore.MarkFailedAttemptAsync(tenantId, msg.Id, nextAttempt, ex.Message, ct);
                    outboxFailed++;
                    logger.LogWarning(ex, "Outbox dispatch failed for tenant {TenantId} message {MessageId} attempt {Attempt}.",
                        tenantId, msg.Id, nextAttempt);
                }
            }

            // 2. Dispatch all due pending outbound webhook deliveries with fresh HMAC-SHA256 signature & exponential backoff
            var deliveries = await integrationsService.ListDeliveriesAsync(tenantId, ct);
            var dueDeliveries = deliveries
                .Where(d => d.Status == WebhookDeliveryStatus.Pending
                            && (!d.NextRetryAtUtc.HasValue || d.NextRetryAtUtc.Value <= now))
                .ToList();

            if (dueDeliveries.Count == 0) continue;

            var subs = (await integrationsRepo.ListSubscriptionsAsync(tenantId, ct))
                .ToDictionary(s => s.Id);

            foreach (var delivery in dueDeliveries)
            {
                if (ct.IsCancellationRequested) break;
                if (!subs.TryGetValue(delivery.SubscriptionId, out var sub) || !sub.IsActive)
                {
                    var dead = await integrationsService.RecordDeliveryAttemptAsync(
                        tenantId, delivery.Id, succeeded: false, errorMessage: "Subscription inactive or deleted.",
                        nowUtc: clock.UtcNow, enforceBackoff: true, ct: ct);
                    if (dead.IsSuccess && dead.Value?.Status == WebhookDeliveryStatus.DeadLettered) webhooksDeadLettered++;
                    else webhooksRetried++;
                    continue;
                }

                var sendNow = clock.UtcNow;
                var ts = sendNow.ToUnixTimeSeconds();
                var freshSig = IntegrationsBiService.ComputeHmacSha256Signature(sub.SigningSecret, ts, delivery.PayloadJson);
                var (ok, err) = await webhookDispatcher.SendAsync(sub, delivery, freshSig, ts, ct);

                var recorded = await integrationsService.RecordDeliveryAttemptAsync(
                    tenantId, delivery.Id, succeeded: ok, errorMessage: err,
                    nowUtc: sendNow, enforceBackoff: true, ct: ct);
                if (recorded.IsSuccess && recorded.Value is not null)
                {
                    switch (recorded.Value.Status)
                    {
                        case WebhookDeliveryStatus.Delivered:
                            webhooksDelivered++;
                            break;
                        case WebhookDeliveryStatus.DeadLettered:
                            webhooksDeadLettered++;
                            logger.LogError("Webhook delivery {DeliveryId} dead-lettered for tenant {TenantId}: {Error}",
                                delivery.Id, tenantId, err);
                            break;
                        default:
                            webhooksRetried++;
                            break;
                    }
                }
            }
        }

        return new OutboxCycleMetrics(
            tenants.Count, outboxProcessed, outboxFailed, webhooksDelivered, webhooksRetried, webhooksDeadLettered);
    }
}
