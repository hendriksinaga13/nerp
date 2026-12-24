using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.IntegrationsAndBi.Domain;

namespace NERP.Modules.IntegrationsAndBi.Application;

public interface IIntegrationsBiRepository
{
    Task SaveSubscriptionAsync(WebhookSubscription subscription, CancellationToken ct = default);
    Task<WebhookSubscription?> FindSubscriptionAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct = default);
    Task<IReadOnlyList<WebhookSubscription>> ListSubscriptionsAsync(Guid tenantId, CancellationToken ct = default);

    Task SaveDeliveryAsync(WebhookDelivery delivery, CancellationToken ct = default);
    Task<WebhookDelivery?> FindDeliveryAsync(Guid tenantId, Guid deliveryId, CancellationToken ct = default);
    Task<IReadOnlyList<WebhookDelivery>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default);

    Task<InboundConnectorEvent?> FindInboundEventAsync(Guid tenantId, string sourceSystem, string externalEventId, CancellationToken ct = default);
    Task SaveInboundEventAsync(InboundConnectorEvent evt, CancellationToken ct = default);
    Task<IReadOnlyList<InboundConnectorEvent>> ListInboundEventsAsync(Guid tenantId, CancellationToken ct = default);

    Task SaveReportLineageAsync(ReportLineage lineage, CancellationToken ct = default);
    Task<IReadOnlyList<ReportLineage>> ListReportLineagesAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class InMemoryIntegrationsBiRepository : IIntegrationsBiRepository
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WebhookSubscription> _subs = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WebhookDelivery> _deliveries = new();
    private readonly ConcurrentDictionary<(Guid TenantId, string Source, string ExternalId), InboundConnectorEvent> _inbound = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid ExecutionId), ReportLineage> _lineages = new();

    public Task SaveSubscriptionAsync(WebhookSubscription subscription, CancellationToken ct = default)
    {
        _subs[(subscription.TenantId, subscription.Id)] = subscription;
        return Task.CompletedTask;
    }

    public Task<WebhookSubscription?> FindSubscriptionAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _subs.TryGetValue((tenantId, subscriptionId), out var sub) ? sub : null);

    public Task<IReadOnlyList<WebhookSubscription>> ListSubscriptionsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WebhookSubscription>>(tenantId == Guid.Empty ? [] : _subs.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList());

    public Task SaveDeliveryAsync(WebhookDelivery delivery, CancellationToken ct = default)
    {
        _deliveries[(delivery.TenantId, delivery.Id)] = delivery;
        return Task.CompletedTask;
    }

    public Task<WebhookDelivery?> FindDeliveryAsync(Guid tenantId, Guid deliveryId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _deliveries.TryGetValue((tenantId, deliveryId), out var d) ? d : null);

    public Task<IReadOnlyList<WebhookDelivery>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WebhookDelivery>>(tenantId == Guid.Empty ? [] : _deliveries.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList());

    public Task<InboundConnectorEvent?> FindInboundEventAsync(Guid tenantId, string sourceSystem, string externalEventId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _inbound.TryGetValue((tenantId, sourceSystem.Trim().ToUpperInvariant(), externalEventId.Trim()), out var evt) ? evt : null);

    public Task SaveInboundEventAsync(InboundConnectorEvent evt, CancellationToken ct = default)
    {
        _inbound[(evt.TenantId, evt.SourceSystem.Trim().ToUpperInvariant(), evt.ExternalEventId.Trim())] = evt;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<InboundConnectorEvent>> ListInboundEventsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<InboundConnectorEvent>>(tenantId == Guid.Empty ? [] : _inbound.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.ReceivedAtUtc).ToList());

    public Task SaveReportLineageAsync(ReportLineage lineage, CancellationToken ct = default)
    {
        _lineages[(lineage.TenantId, lineage.ExecutionId)] = lineage;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ReportLineage>> ListReportLineagesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReportLineage>>(tenantId == Guid.Empty ? [] : _lineages.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.GeneratedAtUtc).ToList());
}

public sealed class IntegrationsBiService
{
    private const int OutboundIdemCacheMaxEntries = 4096;
    private readonly IIntegrationsBiRepository _repo;
    private readonly SemaphoreSlim[] _inboundStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _deliveryStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _outboundStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly ConcurrentDictionary<string, IReadOnlyList<WebhookDelivery>> _outboundIdempotency = new();
    private readonly ConcurrentQueue<string> _outboundIdempotencyOrder = new();

    public IntegrationsBiService(IIntegrationsBiRepository repo)
    {
        _repo = repo;
    }

    private SemaphoreSlim GetInboundLock(Guid tenantId, string sourceSystem, string externalEventId) =>
        _inboundStripes[(int)((uint)HashCode.Combine(tenantId, sourceSystem, externalEventId) % (uint)_inboundStripes.Length)];

    private SemaphoreSlim GetDeliveryLock(Guid tenantId, Guid deliveryId) =>
        _deliveryStripes[(int)((uint)HashCode.Combine(tenantId, deliveryId) % (uint)_deliveryStripes.Length)];

    private SemaphoreSlim GetOutboundLock(string key) =>
        _outboundStripes[(int)((uint)StringComparer.Ordinal.GetHashCode(key) % (uint)_outboundStripes.Length)];

    public static string ComputeHmacSha256Signature(string secret, long unixTimestamp, string payloadJson)
    {
        if (string.IsNullOrEmpty(secret))
        {
            throw new ArgumentException("Signing secret is required.", nameof(secret));
        }

        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var dataBytes = Encoding.UTF8.GetBytes($"{unixTimestamp}.{payloadJson ?? string.Empty}");
        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(dataBytes);
        return "sha256=" + Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool VerifyHmacSha256Signature(
        string secret,
        long unixTimestamp,
        string payloadJson,
        string signatureHeader,
        DateTimeOffset? nowUtc = null,
        int maxReplayWindowSeconds = 300)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        var nowUnix = (nowUtc ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        if (Math.Abs(nowUnix - unixTimestamp) > Math.Max(1, maxReplayWindowSeconds))
        {
            return false;
        }

        var expected = ComputeHmacSha256Signature(secret, unixTimestamp, payloadJson);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader));
    }

    public async Task<Result<WebhookSubscription>> RegisterWebhookSubscriptionAsync(
        Guid tenantId,
        string name,
        string targetUrl,
        string signingSecret,
        IReadOnlyList<string> eventTypes,
        int maxRetries = 3,
        int baseBackoffSeconds = 30,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return Result<WebhookSubscription>.Failure("integration.tenant_required", "Tenant ID is required.");
        if (string.IsNullOrWhiteSpace(name))
            return Result<WebhookSubscription>.Failure("integration.name_required", "Subscription name is required.");

        var trimmedUrl = targetUrl?.Trim() ?? string.Empty;
        if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri) || !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            return Result<WebhookSubscription>.Failure("integration.invalid_url", "Valid HTTPS target URL is required.");
        if (!string.IsNullOrEmpty(uri.UserInfo) || IsBlockedSsrfHost(uri.Host))
            return Result<WebhookSubscription>.Failure("integration.ssrf_blocked", "Target webhook host is blocked by SSRF policy (loopback, private, link-local, or internal hosts are prohibited).");

        var trimmedSecret = signingSecret?.Trim() ?? string.Empty;
        if (trimmedSecret.Length < 16)
            return Result<WebhookSubscription>.Failure("integration.weak_secret", "Signing secret must be at least 16 non-whitespace characters.");
        if (eventTypes is null || eventTypes.Count == 0)
            return Result<WebhookSubscription>.Failure("integration.events_required", "At least one event type must be subscribed.");

        var normalizedEvents = eventTypes
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (normalizedEvents.Count == 0)
            return Result<WebhookSubscription>.Failure("integration.events_required", "At least one valid event type must be subscribed.");

        var sub = new WebhookSubscription(
            Guid.NewGuid(),
            tenantId,
            name.Trim(),
            trimmedUrl,
            trimmedSecret,
            normalizedEvents,
            Math.Clamp(maxRetries, 1, 10),
            Math.Clamp(baseBackoffSeconds, 5, 3600),
            true,
            DateTimeOffset.UtcNow);

        await _repo.SaveSubscriptionAsync(sub, ct);
        return Result<WebhookSubscription>.Success(sub);
    }

    private static bool IsBlockedSsrfHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return true;
        }

        var normalized = host.Trim().Trim('[', ']').ToLowerInvariant();
        if (normalized is "localhost" or "localhost.localdomain" or "metadata.google.internal" or "metadata"
            || normalized.EndsWith(".local", StringComparison.Ordinal)
            || normalized.EndsWith(".internal", StringComparison.Ordinal)
            || normalized.EndsWith(".localhost", StringComparison.Ordinal))
        {
            return true;
        }

        if (System.Net.IPAddress.TryParse(normalized, out var parsedIp))
        {
            return IsPrivateOrRestrictedIp(parsedIp);
        }

        // Require dotted public hostname (blocks bare internal container names like "postgres" or "api")
        return !normalized.Contains('.');
    }

    private static bool IsPrivateOrRestrictedIp(System.Net.IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        if (System.Net.IPAddress.IsLoopback(ip)
            || ip.Equals(System.Net.IPAddress.Any)
            || ip.Equals(System.Net.IPAddress.IPv6Any)
            || ip.IsIPv6LinkLocal
            || ip.IsIPv6SiteLocal
            || ip.IsIPv6Multicast)
        {
            return true;
        }

        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 4)
        {
            // 0.0.0.0/8, 10.0.0.0/8, 100.64.0.0/10 (CGNAT), 127.0.0.0/8, 169.254.0.0/16 (cloud metadata), 172.16.0.0/12, 192.168.0.0/16, 224.0.0.0/4+
            return bytes[0] == 0
                || bytes[0] == 10
                || (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                || bytes[0] == 127
                || (bytes[0] == 169 && bytes[1] == 254)
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || bytes[0] >= 224;
        }

        if (bytes.Length == 16)
        {
            // fc00::/7 Unique Local Address
            return (bytes[0] & 0xFE) == 0xFC;
        }

        return false;
    }

    public async Task<Result<IReadOnlyList<WebhookDelivery>>> EnqueueOutboundEventAsync(
        Guid tenantId,
        string eventType,
        string payloadJson,
        DateTimeOffset? nowUtc = null,
        CancellationToken ct = default,
        string? idempotencyKey = null)
    {
        if (tenantId == Guid.Empty)
            return Result<IReadOnlyList<WebhookDelivery>>.Failure("integration.tenant_required", "Tenant ID is required.");
        if (string.IsNullOrWhiteSpace(eventType))
            return Result<IReadOnlyList<WebhookDelivery>>.Failure("integration.event_type_required", "EventType is required.");

        var normalizedEventType = eventType.Trim();
        var safePayload = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        var hasIdem = !string.IsNullOrWhiteSpace(idempotencyKey);
        var scopedIdemKey = hasIdem ? IdempotencyKeyHelper.Derive($"{tenantId:N}:OUTBOUND", idempotencyKey!) : null;

        SemaphoreSlim? sem = null;
        if (scopedIdemKey is not null)
        {
            sem = GetOutboundLock(scopedIdemKey);
            await sem.WaitAsync(ct);
        }

        try
        {
            if (scopedIdemKey is not null && _outboundIdempotency.TryGetValue(scopedIdemKey, out var cached))
            {
                return Result<IReadOnlyList<WebhookDelivery>>.Success(cached);
            }

            var now = nowUtc ?? DateTimeOffset.UtcNow;
            var matching = (await _repo.ListSubscriptionsAsync(tenantId, ct))
                .Where(s => s.IsActive && s.EventTypes.Contains(normalizedEventType, StringComparer.OrdinalIgnoreCase))
                .ToList();

            var created = new List<WebhookDelivery>();
            var ts = now.ToUnixTimeSeconds();
            foreach (var sub in matching)
            {
                var sig = ComputeHmacSha256Signature(sub.SigningSecret, ts, safePayload);
                var delivery = new WebhookDelivery(
                    Guid.NewGuid(),
                    tenantId,
                    sub.Id,
                    normalizedEventType,
                    safePayload,
                    sig,
                    ts,
                    0,
                    sub.MaxRetries,
                    WebhookDeliveryStatus.Pending,
                    now,
                    null,
                    now,
                    null);
                await _repo.SaveDeliveryAsync(delivery, ct);
                created.Add(delivery);
            }

            if (scopedIdemKey is not null)
            {
                if (_outboundIdempotency.TryAdd(scopedIdemKey, created))
                {
                    _outboundIdempotencyOrder.Enqueue(scopedIdemKey);
                    while (_outboundIdempotency.Count > OutboundIdemCacheMaxEntries && _outboundIdempotencyOrder.TryDequeue(out var oldest))
                    {
                        _outboundIdempotency.TryRemove(oldest, out _);
                    }
                }
            }

            return Result<IReadOnlyList<WebhookDelivery>>.Success(created);
        }
        finally
        {
            sem?.Release();
        }
    }

    public async Task<Result<WebhookDelivery>> RecordDeliveryAttemptAsync(
        Guid tenantId,
        Guid deliveryId,
        bool succeeded,
        string? errorMessage = null,
        DateTimeOffset? nowUtc = null,
        bool enforceBackoff = false,
        CancellationToken ct = default)
    {
        var deliveryLock = GetDeliveryLock(tenantId, deliveryId);
        await deliveryLock.WaitAsync(ct);
        try
        {
            var now = nowUtc ?? DateTimeOffset.UtcNow;
            var delivery = await _repo.FindDeliveryAsync(tenantId, deliveryId, ct);
            if (delivery is null)
                return Result<WebhookDelivery>.Failure("integration.delivery_not_found", "Webhook delivery not found.");
            if (delivery.Status == WebhookDeliveryStatus.Delivered)
                return Result<WebhookDelivery>.Success(delivery);
            if (delivery.Status == WebhookDeliveryStatus.DeadLettered)
                return Result<WebhookDelivery>.Failure("integration.already_dead_lettered", "Delivery is in Dead-Letter Queue; replay it explicitly first.");
            if (enforceBackoff && delivery.NextRetryAtUtc.HasValue && now < delivery.NextRetryAtUtc.Value)
                return Result<WebhookDelivery>.Failure("integration.backoff_not_elapsed", $"Next retry scheduled for {delivery.NextRetryAtUtc:O}.");

            var nextAttempt = delivery.AttemptCount + 1;
            WebhookDelivery updated;

            if (succeeded)
            {
                updated = delivery with
                {
                    AttemptCount = nextAttempt,
                    Status = WebhookDeliveryStatus.Delivered,
                    NextRetryAtUtc = null,
                    LastError = null,
                    DeliveredAtUtc = now
                };
            }
            else if (nextAttempt >= delivery.MaxRetries)
            {
                updated = delivery with
                {
                    AttemptCount = nextAttempt,
                    Status = WebhookDeliveryStatus.DeadLettered,
                    NextRetryAtUtc = null,
                    LastError = errorMessage ?? "Max retries exhausted."
                };
            }
            else
            {
                var sub = await _repo.FindSubscriptionAsync(tenantId, delivery.SubscriptionId, ct);
                var baseBackoff = sub?.BaseBackoffSeconds ?? 30;
                var delaySeconds = baseBackoff * Math.Pow(2, nextAttempt - 1);
                updated = delivery with
                {
                    AttemptCount = nextAttempt,
                    Status = WebhookDeliveryStatus.Pending,
                    NextRetryAtUtc = now.AddSeconds(delaySeconds),
                    LastError = errorMessage ?? "Transient delivery failure."
                };
            }

            await _repo.SaveDeliveryAsync(updated, ct);
            return Result<WebhookDelivery>.Success(updated);
        }
        finally
        {
            deliveryLock.Release();
        }
    }

    public async Task<Result<WebhookDelivery>> ReplayDeadLetterDeliveryAsync(Guid tenantId, Guid deliveryId, DateTimeOffset? nowUtc = null, CancellationToken ct = default)
    {
        var deliveryLock = GetDeliveryLock(tenantId, deliveryId);
        await deliveryLock.WaitAsync(ct);
        try
        {
            var now = nowUtc ?? DateTimeOffset.UtcNow;
            var delivery = await _repo.FindDeliveryAsync(tenantId, deliveryId, ct);
            if (delivery is null)
                return Result<WebhookDelivery>.Failure("integration.delivery_not_found", "Webhook delivery not found.");
            if (delivery.Status != WebhookDeliveryStatus.DeadLettered)
                return Result<WebhookDelivery>.Failure("integration.not_dead_lettered", "Only DeadLettered deliveries can be replayed.");

            var sub = await _repo.FindSubscriptionAsync(tenantId, delivery.SubscriptionId, ct);
            if (sub is null)
                return Result<WebhookDelivery>.Failure("integration.subscription_not_found", "Parent webhook subscription not found.");

            var ts = now.ToUnixTimeSeconds();
            var reSigned = ComputeHmacSha256Signature(sub.SigningSecret, ts, delivery.PayloadJson);

            var replayed = delivery with
            {
                AttemptCount = 0,
                Status = WebhookDeliveryStatus.Pending,
                SignatureHeader = reSigned,
                SignatureTimestamp = ts,
                NextRetryAtUtc = now,
                LastError = null
            };

            await _repo.SaveDeliveryAsync(replayed, ct);
            return Result<WebhookDelivery>.Success(replayed);
        }
        finally
        {
            deliveryLock.Release();
        }
    }

    public async Task<Result<InboundConnectorEvent>> IngestInboundEventAsync(
        Guid tenantId,
        string sourceSystem,
        string externalEventId,
        string eventType,
        string payloadJson,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || string.IsNullOrWhiteSpace(externalEventId))
            return Result<InboundConnectorEvent>.Failure("integration.inbound_key_required", "SourceSystem and ExternalEventId are required.");
        if (string.IsNullOrWhiteSpace(eventType))
            return Result<InboundConnectorEvent>.Failure("integration.event_type_required", "EventType is required.");

        var normalizedSource = sourceSystem.Trim().ToUpperInvariant();
        var normalizedExternalId = externalEventId.Trim();
        var inboundLock = GetInboundLock(tenantId, normalizedSource, normalizedExternalId);
        await inboundLock.WaitAsync(ct);
        try
        {
            var existing = await _repo.FindInboundEventAsync(tenantId, normalizedSource, normalizedExternalId, ct);
            if (existing is not null)
                return Result<InboundConnectorEvent>.Success(existing with { WasDeduplicated = true });

            var evt = new InboundConnectorEvent(
                Guid.NewGuid(),
                tenantId,
                normalizedSource,
                normalizedExternalId,
                eventType.Trim(),
                string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson,
                false,
                DateTimeOffset.UtcNow);

            await _repo.SaveInboundEventAsync(evt, ct);
            return Result<InboundConnectorEvent>.Success(evt);
        }
        finally
        {
            inboundLock.Release();
        }
    }

    public async Task<Result<ExecutiveKpiReport>> GenerateExecutiveSnapshotAsync(
        Guid tenantId,
        Guid generatedByUserId,
        ExecutiveKpiInput input,
        CancellationToken ct = default)
    {
        if (input is null || input.StockAging is null || input.ArAging is null || input.ApAging is null)
            return Result<ExecutiveKpiReport>.Failure("bi.invalid_metrics", "KPI input and aging buckets are required.");
        if (input.SalesRevenue < 0m
            || input.CostOfGoodsSold < 0m
            || input.SourceRowCount < 0
            || HasNegativeBucket(input.StockAging)
            || HasNegativeBucket(input.ArAging)
            || HasNegativeBucket(input.ApAging))
        {
            return Result<ExecutiveKpiReport>.Failure("bi.invalid_metrics", "SalesRevenue, CostOfGoodsSold, SourceRowCount, and all aging buckets must be non-negative.");
        }

        var grossProfit = Math.Round(input.SalesRevenue - input.CostOfGoodsSold, 2, MidpointRounding.AwayFromZero);
        var grossMarginPercent = input.SalesRevenue == 0m
            ? 0m
            : Math.Round((grossProfit / input.SalesRevenue) * 100m, 2, MidpointRounding.AwayFromZero);

        var canonical = string.Join('|',
            tenantId.ToString("N"),
            input.BranchId?.ToString("N") ?? "ALL",
            input.SalesRevenue.ToString("0.00", CultureInfo.InvariantCulture),
            input.CostOfGoodsSold.ToString("0.00", CultureInfo.InvariantCulture),
            grossProfit.ToString("0.00", CultureInfo.InvariantCulture),
            FormatAgingCanonical(input.StockAging),
            FormatAgingCanonical(input.ArAging),
            FormatAgingCanonical(input.ApAging),
            input.SourceRowCount.ToString(CultureInfo.InvariantCulture));

        var sha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        var lineage = new ReportLineage(
            Guid.NewGuid(),
            "EXEC_KPI_SNAPSHOT",
            tenantId,
            input.BranchId,
            generatedByUserId,
            DateTimeOffset.UtcNow,
            ["NERP.Modules.Sales", "NERP.Modules.Inventory", "NERP.Modules.Finance"],
            input.SourceRowCount,
            "1.0",
            sha256);

        await _repo.SaveReportLineageAsync(lineage, ct);

        return Result<ExecutiveKpiReport>.Success(new ExecutiveKpiReport(
            input.SalesRevenue,
            input.CostOfGoodsSold,
            grossProfit,
            grossMarginPercent,
            input.StockAging,
            input.ArAging,
            input.ApAging,
            lineage));
    }

    private static bool HasNegativeBucket(AgingBuckets b) =>
        b.Bucket0To30 < 0m || b.Bucket31To60 < 0m || b.Bucket61To90 < 0m || b.BucketOver90 < 0m;

    private static string FormatAgingCanonical(AgingBuckets b) =>
        string.Join(',',
            b.Bucket0To30.ToString("0.00", CultureInfo.InvariantCulture),
            b.Bucket31To60.ToString("0.00", CultureInfo.InvariantCulture),
            b.Bucket61To90.ToString("0.00", CultureInfo.InvariantCulture),
            b.BucketOver90.ToString("0.00", CultureInfo.InvariantCulture),
            b.Total.ToString("0.00", CultureInfo.InvariantCulture));

    public Task<IReadOnlyList<WebhookDelivery>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default) => _repo.ListDeliveriesAsync(tenantId, ct);
    public Task<IReadOnlyList<InboundConnectorEvent>> ListInboundEventsAsync(Guid tenantId, CancellationToken ct = default) => _repo.ListInboundEventsAsync(tenantId, ct);
    public Task<IReadOnlyList<ReportLineage>> ListReportLineagesAsync(Guid tenantId, CancellationToken ct = default) => _repo.ListReportLineagesAsync(tenantId, ct);
}
