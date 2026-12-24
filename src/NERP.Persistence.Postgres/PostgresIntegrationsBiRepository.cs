using Microsoft.EntityFrameworkCore;
using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.IntegrationsAndBi.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for integrations_bi.* tables (Wave DB-2):
/// webhook_subscriptions, webhook_deliveries, inbound_connector_events, and bi_report_executions.
/// </summary>
public sealed class PostgresIntegrationsBiRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IIntegrationsBiRepository
{
    public async Task SaveSubscriptionAsync(WebhookSubscription subscription, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WebhookSubscriptions.AsNoTracking()
            .AnyAsync(x => x.TenantId == subscription.TenantId && x.Id == subscription.Id, ct);
        var row = new WebhookSubscriptionRow
        {
            Id = subscription.Id,
            TenantId = subscription.TenantId,
            Name = subscription.Name,
            TargetUrl = subscription.TargetUrl,
            SigningSecret = subscription.SigningSecret,
            EventTypesCsv = string.Join(",", subscription.EventTypes.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim())),
            MaxRetries = subscription.MaxRetries,
            BaseBackoffSeconds = subscription.BaseBackoffSeconds,
            IsActive = subscription.IsActive,
            CreatedAtUtc = subscription.CreatedAtUtc
        };
        if (!exists) db.WebhookSubscriptions.Add(row);
        else db.WebhookSubscriptions.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<WebhookSubscription?> FindSubscriptionAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.WebhookSubscriptions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == subscriptionId, ct);
        return r is null ? null : ToSubscription(r);
    }

    public async Task<IReadOnlyList<WebhookSubscription>> ListSubscriptionsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.WebhookSubscriptions.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);
        return rows.Select(ToSubscription).ToList();
    }

    public async Task SaveDeliveryAsync(WebhookDelivery delivery, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WebhookDeliveries.AsNoTracking()
            .AnyAsync(x => x.TenantId == delivery.TenantId && x.Id == delivery.Id, ct);
        if (!exists) db.WebhookDeliveries.Add(delivery);
        else db.WebhookDeliveries.Update(delivery);
        await db.SaveChangesAsync(ct);
    }

    public async Task<WebhookDelivery?> FindDeliveryAsync(Guid tenantId, Guid deliveryId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WebhookDeliveries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == deliveryId, ct);
    }

    public async Task<IReadOnlyList<WebhookDelivery>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WebhookDeliveries.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public async Task<InboundConnectorEvent?> FindInboundEventAsync(Guid tenantId, string sourceSystem, string externalEventId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(sourceSystem) || string.IsNullOrWhiteSpace(externalEventId)) return null;
        var src = sourceSystem.Trim().ToUpperInvariant();
        var ext = externalEventId.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.InboundConnectorEvents.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.SourceSystem.ToUpper() == src && x.ExternalEventId == ext, ct);
        return r is null ? null : ToInbound(r);
    }

    public async Task SaveInboundEventAsync(InboundConnectorEvent evt, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var src = evt.SourceSystem.Trim();
        var ext = evt.ExternalEventId.Trim();
        var exists = await db.InboundConnectorEvents.AsNoTracking()
            .AnyAsync(x => x.TenantId == evt.TenantId && x.Id == evt.Id, ct);
        var row = new InboundConnectorEventRow
        {
            Id = evt.Id,
            TenantId = evt.TenantId,
            SourceSystem = src,
            ExternalEventId = ext,
            EventType = evt.EventType,
            PayloadJson = evt.PayloadJson,
            Status = evt.WasDeduplicated ? "DuplicateIgnored" : "Processed",
            WasDeduplicated = evt.WasDeduplicated,
            ReceivedAtUtc = evt.ReceivedAtUtc
        };
        if (!exists) db.InboundConnectorEvents.Add(row);
        else db.InboundConnectorEvents.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<InboundConnectorEvent>> ListInboundEventsAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.InboundConnectorEvents.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.ReceivedAtUtc)
            .ToListAsync(ct);
        return rows.Select(ToInbound).ToList();
    }

    public async Task SaveReportLineageAsync(ReportLineage lineage, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.BiReportExecutions.AsNoTracking()
            .AnyAsync(x => x.TenantId == lineage.TenantId && x.ExecutionId == lineage.ExecutionId, ct);
        var row = new BiReportExecutionRow
        {
            ExecutionId = lineage.ExecutionId,
            TenantId = lineage.TenantId,
            BranchId = lineage.BranchId,
            ReportCode = lineage.ReportCode,
            GeneratedByUserId = lineage.GeneratedByUserId,
            SourceModulesCsv = string.Join(",", lineage.SourceModules.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim())),
            RowCount = lineage.RowCount,
            SchemaVersion = lineage.SchemaVersion,
            ContentSha256 = lineage.ContentSha256,
            GeneratedAtUtc = lineage.GeneratedAtUtc
        };
        if (!exists) db.BiReportExecutions.Add(row);
        else db.BiReportExecutions.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ReportLineage>> ListReportLineagesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.BiReportExecutions.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.GeneratedAtUtc)
            .ToListAsync(ct);
        return rows.Select(r => new ReportLineage(
            r.ExecutionId, r.ReportCode, r.TenantId, r.BranchId, r.GeneratedByUserId, r.GeneratedAtUtc,
            SplitCsv(r.SourceModulesCsv), r.RowCount, r.SchemaVersion, r.ContentSha256)).ToList();
    }

    private static WebhookSubscription ToSubscription(WebhookSubscriptionRow r) =>
        new(
            r.Id, r.TenantId, r.Name, r.TargetUrl, r.SigningSecret, SplitCsv(r.EventTypesCsv),
            r.MaxRetries, r.BaseBackoffSeconds, r.IsActive, r.CreatedAtUtc);

    private static InboundConnectorEvent ToInbound(InboundConnectorEventRow r) =>
        new(r.Id, r.TenantId, r.SourceSystem, r.ExternalEventId, r.EventType, r.PayloadJson, r.WasDeduplicated, r.ReceivedAtUtc);

    private static IReadOnlyList<string> SplitCsv(string csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
