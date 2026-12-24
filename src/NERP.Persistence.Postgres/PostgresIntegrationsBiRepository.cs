using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.IntegrationsAndBi.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresIntegrationsBiRepository(PostgresDocumentStore store) : IIntegrationsBiRepository
{
    private const string Mod = "integrations_bi";

    public Task SaveSubscriptionAsync(WebhookSubscription subscription, CancellationToken ct = default) =>
        store.UpsertAsync(subscription.TenantId, Mod, "webhook_sub", subscription.Id.ToString("D"), subscription, ct: ct);

    public Task<WebhookSubscription?> FindSubscriptionAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct = default) =>
        store.GetByIdAsync<WebhookSubscription>(tenantId, Mod, "webhook_sub", subscriptionId.ToString("D"), ct);

    public async Task<IReadOnlyList<WebhookSubscription>> ListSubscriptionsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<WebhookSubscription>(tenantId, Mod, "webhook_sub", ct))
            .OrderBy(x => x.CreatedAtUtc)
            .ToList();

    public Task SaveDeliveryAsync(WebhookDelivery delivery, CancellationToken ct = default) =>
        store.UpsertAsync(delivery.TenantId, Mod, "webhook_delivery", delivery.Id.ToString("D"), delivery, ct: ct);

    public Task<WebhookDelivery?> FindDeliveryAsync(Guid tenantId, Guid deliveryId, CancellationToken ct = default) =>
        store.GetByIdAsync<WebhookDelivery>(tenantId, Mod, "webhook_delivery", deliveryId.ToString("D"), ct);

    public async Task<IReadOnlyList<WebhookDelivery>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<WebhookDelivery>(tenantId, Mod, "webhook_delivery", ct))
            .OrderBy(x => x.CreatedAtUtc)
            .ToList();

    public Task<InboundConnectorEvent?> FindInboundEventAsync(Guid tenantId, string sourceSystem, string externalEventId, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<InboundConnectorEvent>(
            tenantId,
            Mod,
            "inbound_event",
            $"{sourceSystem.Trim().ToUpperInvariant()}:{externalEventId.Trim()}",
            ct);

    public Task SaveInboundEventAsync(InboundConnectorEvent evt, CancellationToken ct = default) =>
        store.UpsertAsync(
            evt.TenantId,
            Mod,
            "inbound_event",
            $"{evt.SourceSystem.Trim().ToUpperInvariant()}:{evt.ExternalEventId.Trim()}",
            evt,
            naturalKey: $"{evt.SourceSystem.Trim().ToUpperInvariant()}:{evt.ExternalEventId.Trim()}",
            ct: ct);

    public async Task<IReadOnlyList<InboundConnectorEvent>> ListInboundEventsAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<InboundConnectorEvent>(tenantId, Mod, "inbound_event", ct))
            .OrderBy(x => x.ReceivedAtUtc)
            .ToList();

    public Task SaveReportLineageAsync(ReportLineage lineage, CancellationToken ct = default) =>
        store.UpsertAsync(lineage.TenantId, Mod, "report_lineage", lineage.ExecutionId.ToString("D"), lineage, ct: ct);

    public async Task<IReadOnlyList<ReportLineage>> ListReportLineagesAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<ReportLineage>(tenantId, Mod, "report_lineage", ct))
            .OrderByDescending(x => x.GeneratedAtUtc)
            .ToList();
}
