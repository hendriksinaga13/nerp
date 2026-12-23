namespace NERP.Modules.IntegrationsAndBi.Domain;

public enum WebhookDeliveryStatus
{
    Pending,
    Delivered,
    DeadLettered
}

public sealed record WebhookSubscription(
    Guid Id,
    Guid TenantId,
    string Name,
    string TargetUrl,
    string SigningSecret,
    IReadOnlyList<string> EventTypes,
    int MaxRetries,
    int BaseBackoffSeconds,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

public sealed record WebhookDelivery(
    Guid Id,
    Guid TenantId,
    Guid SubscriptionId,
    string EventType,
    string PayloadJson,
    string SignatureHeader,
    long SignatureTimestamp,
    int AttemptCount,
    int MaxRetries,
    WebhookDeliveryStatus Status,
    DateTimeOffset? NextRetryAtUtc,
    string? LastError,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? DeliveredAtUtc);

public sealed record InboundConnectorEvent(
    Guid Id,
    Guid TenantId,
    string SourceSystem,
    string ExternalEventId,
    string EventType,
    string PayloadJson,
    bool WasDeduplicated,
    DateTimeOffset ReceivedAtUtc);

public sealed record ReportLineage(
    Guid ExecutionId,
    string ReportCode,
    Guid TenantId,
    Guid? BranchId,
    Guid GeneratedByUserId,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<string> SourceModules,
    int RowCount,
    string SchemaVersion,
    string ContentSha256);

public sealed record AgingBuckets(
    decimal Bucket0To30,
    decimal Bucket31To60,
    decimal Bucket61To90,
    decimal BucketOver90)
{
    public decimal Total => Bucket0To30 + Bucket31To60 + Bucket61To90 + BucketOver90;
}

public sealed record ExecutiveKpiInput(
    Guid? BranchId,
    decimal SalesRevenue,
    decimal CostOfGoodsSold,
    AgingBuckets StockAging,
    AgingBuckets ArAging,
    AgingBuckets ApAging,
    int SourceRowCount);

public sealed record ExecutiveKpiReport(
    decimal SalesRevenue,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal GrossMarginPercent,
    AgingBuckets StockAging,
    AgingBuckets ArAging,
    AgingBuckets ApAging,
    ReportLineage Lineage);
