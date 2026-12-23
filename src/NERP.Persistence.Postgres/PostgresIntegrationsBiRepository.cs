using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.IntegrationsAndBi.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresIntegrationsBiRepository(PostgresDocumentStore store) : IIntegrationsBiRepository
{
    private const string Mod = "integrations_bi";

    public void SaveSubscription(WebhookSubscription subscription) =>
        store.UpsertAsync(subscription.TenantId, Mod, "webhook_sub", subscription.Id.ToString("D"), subscription)
            .GetAwaiter().GetResult();

    public WebhookSubscription? FindSubscription(Guid tenantId, Guid subscriptionId) =>
        store.GetByIdAsync<WebhookSubscription>(tenantId, Mod, "webhook_sub", subscriptionId.ToString("D"))
            .GetAwaiter().GetResult();

    public IReadOnlyList<WebhookSubscription> ListSubscriptions(Guid tenantId) =>
        store.ListAsync<WebhookSubscription>(tenantId, Mod, "webhook_sub")
            .GetAwaiter().GetResult()
            .OrderBy(x => x.CreatedAtUtc)
            .ToList();

    public void SaveDelivery(WebhookDelivery delivery) =>
        store.UpsertAsync(delivery.TenantId, Mod, "webhook_delivery", delivery.Id.ToString("D"), delivery)
            .GetAwaiter().GetResult();

    public WebhookDelivery? FindDelivery(Guid tenantId, Guid deliveryId) =>
        store.GetByIdAsync<WebhookDelivery>(tenantId, Mod, "webhook_delivery", deliveryId.ToString("D"))
            .GetAwaiter().GetResult();

    public IReadOnlyList<WebhookDelivery> ListDeliveries(Guid tenantId) =>
        store.ListAsync<WebhookDelivery>(tenantId, Mod, "webhook_delivery")
            .GetAwaiter().GetResult()
            .OrderBy(x => x.CreatedAtUtc)
            .ToList();

    public InboundConnectorEvent? FindInboundEvent(Guid tenantId, string sourceSystem, string externalEventId) =>
        store.GetByNaturalKeyAsync<InboundConnectorEvent>(
            tenantId,
            Mod,
            "inbound_event",
            $"{sourceSystem.Trim().ToUpperInvariant()}:{externalEventId.Trim()}")
            .GetAwaiter().GetResult();

    public void SaveInboundEvent(InboundConnectorEvent evt) =>
        store.UpsertAsync(
            evt.TenantId,
            Mod,
            "inbound_event",
            $"{evt.SourceSystem.Trim().ToUpperInvariant()}:{evt.ExternalEventId.Trim()}",
            evt,
            naturalKey: $"{evt.SourceSystem.Trim().ToUpperInvariant()}:{evt.ExternalEventId.Trim()}")
            .GetAwaiter().GetResult();

    public IReadOnlyList<InboundConnectorEvent> ListInboundEvents(Guid tenantId) =>
        store.ListAsync<InboundConnectorEvent>(tenantId, Mod, "inbound_event")
            .GetAwaiter().GetResult()
            .OrderBy(x => x.ReceivedAtUtc)
            .ToList();

    public void SaveReportLineage(ReportLineage lineage) =>
        store.UpsertAsync(lineage.TenantId, Mod, "report_lineage", lineage.ExecutionId.ToString("D"), lineage)
            .GetAwaiter().GetResult();

    public IReadOnlyList<ReportLineage> ListReportLineages(Guid tenantId) =>
        store.ListAsync<ReportLineage>(tenantId, Mod, "report_lineage")
            .GetAwaiter().GetResult()
            .OrderByDescending(x => x.GeneratedAtUtc)
            .ToList();
}
