using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.IntegrationsAndBi.Domain;

namespace NERP.Modules.IntegrationsAndBi.Application;

public interface IIntegrationsBiRepository
{
    void SaveSubscription(WebhookSubscription subscription);
    WebhookSubscription? FindSubscription(Guid tenantId, Guid subscriptionId);
    IReadOnlyList<WebhookSubscription> ListSubscriptions(Guid tenantId);

    void SaveDelivery(WebhookDelivery delivery);
    WebhookDelivery? FindDelivery(Guid tenantId, Guid deliveryId);
    IReadOnlyList<WebhookDelivery> ListDeliveries(Guid tenantId);

    InboundConnectorEvent? FindInboundEvent(Guid tenantId, string sourceSystem, string externalEventId);
    void SaveInboundEvent(InboundConnectorEvent evt);
    IReadOnlyList<InboundConnectorEvent> ListInboundEvents(Guid tenantId);

    void SaveReportLineage(ReportLineage lineage);
    IReadOnlyList<ReportLineage> ListReportLineages(Guid tenantId);
}

public sealed class InMemoryIntegrationsBiRepository : IIntegrationsBiRepository
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WebhookSubscription> _subs = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid Id), WebhookDelivery> _deliveries = new();
    private readonly ConcurrentDictionary<(Guid TenantId, string Source, string ExternalId), InboundConnectorEvent> _inbound = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid ExecutionId), ReportLineage> _lineages = new();

    public void SaveSubscription(WebhookSubscription subscription) => _subs[(subscription.TenantId, subscription.Id)] = subscription;

    public WebhookSubscription? FindSubscription(Guid tenantId, Guid subscriptionId) =>
        _subs.TryGetValue((tenantId, subscriptionId), out var sub) ? sub : null;

    public IReadOnlyList<WebhookSubscription> ListSubscriptions(Guid tenantId) =>
        _subs.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList();

    public void SaveDelivery(WebhookDelivery delivery) => _deliveries[(delivery.TenantId, delivery.Id)] = delivery;

    public WebhookDelivery? FindDelivery(Guid tenantId, Guid deliveryId) =>
        _deliveries.TryGetValue((tenantId, deliveryId), out var d) ? d : null;

    public IReadOnlyList<WebhookDelivery> ListDeliveries(Guid tenantId) =>
        _deliveries.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.CreatedAtUtc).ToList();

    public InboundConnectorEvent? FindInboundEvent(Guid tenantId, string sourceSystem, string externalEventId) =>
        _inbound.TryGetValue((tenantId, sourceSystem.Trim().ToUpperInvariant(), externalEventId.Trim()), out var evt) ? evt : null;

    public void SaveInboundEvent(InboundConnectorEvent evt) =>
        _inbound[(evt.TenantId, evt.SourceSystem.Trim().ToUpperInvariant(), evt.ExternalEventId.Trim())] = evt;

    public IReadOnlyList<InboundConnectorEvent> ListInboundEvents(Guid tenantId) =>
        _inbound.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.ReceivedAtUtc).ToList();

    public void SaveReportLineage(ReportLineage lineage) => _lineages[(lineage.TenantId, lineage.ExecutionId)] = lineage;

    public IReadOnlyList<ReportLineage> ListReportLineages(Guid tenantId) =>
        _lineages.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.GeneratedAtUtc).ToList();
}

public sealed class IntegrationsBiService
{
    private readonly IIntegrationsBiRepository _repo;
    private readonly object _inboundLock = new();

    public IntegrationsBiService(IIntegrationsBiRepository repo)
    {
        _repo = repo;
    }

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

    public Result<WebhookSubscription> RegisterWebhookSubscription(
        Guid tenantId,
        string name,
        string targetUrl,
        string signingSecret,
        IReadOnlyList<string> eventTypes,
        int maxRetries = 3,
        int baseBackoffSeconds = 30)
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

        _repo.SaveSubscription(sub);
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

    public Result<IReadOnlyList<WebhookDelivery>> EnqueueOutboundEvent(
        Guid tenantId,
        string eventType,
        string payloadJson,
        DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var matching = _repo.ListSubscriptions(tenantId)
            .Where(s => s.IsActive && s.EventTypes.Contains(eventType, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var created = new List<WebhookDelivery>();
        var ts = now.ToUnixTimeSeconds();
        foreach (var sub in matching)
        {
            var sig = ComputeHmacSha256Signature(sub.SigningSecret, ts, payloadJson);
            var delivery = new WebhookDelivery(
                Guid.NewGuid(),
                tenantId,
                sub.Id,
                eventType,
                payloadJson,
                sig,
                ts,
                0,
                sub.MaxRetries,
                WebhookDeliveryStatus.Pending,
                now,
                null,
                now,
                null);
            _repo.SaveDelivery(delivery);
            created.Add(delivery);
        }

        return Result<IReadOnlyList<WebhookDelivery>>.Success(created);
    }

    public Result<WebhookDelivery> RecordDeliveryAttempt(
        Guid tenantId,
        Guid deliveryId,
        bool succeeded,
        string? errorMessage = null,
        DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var delivery = _repo.FindDelivery(tenantId, deliveryId);
        if (delivery is null)
            return Result<WebhookDelivery>.Failure("integration.delivery_not_found", "Webhook delivery not found.");
        if (delivery.Status == WebhookDeliveryStatus.Delivered)
            return Result<WebhookDelivery>.Success(delivery);
        if (delivery.Status == WebhookDeliveryStatus.DeadLettered)
            return Result<WebhookDelivery>.Failure("integration.already_dead_lettered", "Delivery is in Dead-Letter Queue; replay it explicitly first.");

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
            var sub = _repo.FindSubscription(tenantId, delivery.SubscriptionId);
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

        _repo.SaveDelivery(updated);
        return Result<WebhookDelivery>.Success(updated);
    }

    public Result<WebhookDelivery> ReplayDeadLetterDelivery(Guid tenantId, Guid deliveryId, DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var delivery = _repo.FindDelivery(tenantId, deliveryId);
        if (delivery is null)
            return Result<WebhookDelivery>.Failure("integration.delivery_not_found", "Webhook delivery not found.");
        if (delivery.Status != WebhookDeliveryStatus.DeadLettered)
            return Result<WebhookDelivery>.Failure("integration.not_dead_lettered", "Only DeadLettered deliveries can be replayed.");

        var sub = _repo.FindSubscription(tenantId, delivery.SubscriptionId);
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

        _repo.SaveDelivery(replayed);
        return Result<WebhookDelivery>.Success(replayed);
    }

    public Result<InboundConnectorEvent> IngestInboundEvent(
        Guid tenantId,
        string sourceSystem,
        string externalEventId,
        string eventType,
        string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || string.IsNullOrWhiteSpace(externalEventId))
            return Result<InboundConnectorEvent>.Failure("integration.inbound_key_required", "SourceSystem and ExternalEventId are required.");

        lock (_inboundLock)
        {
            var existing = _repo.FindInboundEvent(tenantId, sourceSystem, externalEventId);
            if (existing is not null)
                return Result<InboundConnectorEvent>.Success(existing with { WasDeduplicated = true });

            var evt = new InboundConnectorEvent(
                Guid.NewGuid(),
                tenantId,
                sourceSystem.Trim().ToUpperInvariant(),
                externalEventId.Trim(),
                eventType.Trim(),
                payloadJson,
                false,
                DateTimeOffset.UtcNow);

            _repo.SaveInboundEvent(evt);
            return Result<InboundConnectorEvent>.Success(evt);
        }
    }

    public Result<ExecutiveKpiReport> GenerateExecutiveSnapshot(
        Guid tenantId,
        Guid generatedByUserId,
        ExecutiveKpiInput input)
    {
        if (input.SalesRevenue < 0m || input.CostOfGoodsSold < 0m)
            return Result<ExecutiveKpiReport>.Failure("bi.invalid_metrics", "SalesRevenue and CostOfGoodsSold cannot be negative.");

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
            input.StockAging.Total.ToString("0.00", CultureInfo.InvariantCulture),
            input.ArAging.Total.ToString("0.00", CultureInfo.InvariantCulture),
            input.ApAging.Total.ToString("0.00", CultureInfo.InvariantCulture));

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

        _repo.SaveReportLineage(lineage);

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

    public IReadOnlyList<WebhookDelivery> ListDeliveries(Guid tenantId) => _repo.ListDeliveries(tenantId);
    public IReadOnlyList<InboundConnectorEvent> ListInboundEvents(Guid tenantId) => _repo.ListInboundEvents(tenantId);
    public IReadOnlyList<ReportLineage> ListReportLineages(Guid tenantId) => _repo.ListReportLineages(tenantId);
}
