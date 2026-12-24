using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.IntegrationsAndBi.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class WebhookSubscriptionRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public string SigningSecret { get; set; } = string.Empty;
    public string EventTypesCsv { get; set; } = string.Empty;
    public int MaxRetries { get; set; }
    public int BaseBackoffSeconds { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class InboundConnectorEventRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string SourceSystem { get; set; } = string.Empty;
    public string ExternalEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "Processed";
    public bool WasDeduplicated { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
}

public sealed class BiReportExecutionRow
{
    public Guid ExecutionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string ReportCode { get; set; } = string.Empty;
    public Guid GeneratedByUserId { get; set; }
    public string SourceModulesCsv { get; set; } = string.Empty;
    public int RowCount { get; set; }
    public string SchemaVersion { get; set; } = string.Empty;
    public string ContentSha256 { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAtUtc { get; set; }
}

public sealed class WebhookSubscriptionRowConfiguration : IEntityTypeConfiguration<WebhookSubscriptionRow>
{
    public void Configure(EntityTypeBuilder<WebhookSubscriptionRow> b)
    {
        b.ToTable("webhook_subscriptions", "integrations_bi");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(160).IsRequired();
        b.Property(x => x.TargetUrl).HasColumnName("target_url").HasMaxLength(512).IsRequired();
        b.Property(x => x.SigningSecret).HasColumnName("secret_hash").HasMaxLength(256).IsRequired();
        b.Property(x => x.EventTypesCsv).HasColumnName("event_types").IsRequired();
        b.Property(x => x.MaxRetries).HasColumnName("max_retries");
        b.Property(x => x.BaseBackoffSeconds).HasColumnName("base_backoff_sec");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> b)
    {
        b.ToTable("webhook_deliveries", "integrations_bi");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SubscriptionId).HasColumnName("subscription_id");
        b.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(120).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").IsRequired();
        b.Property(x => x.SignatureHeader).HasColumnName("signature_header").HasMaxLength(128).IsRequired();
        b.Property(x => x.SignatureTimestamp).HasColumnName("signature_timestamp");
        b.Property(x => x.AttemptCount).HasColumnName("attempt_count");
        b.Property(x => x.MaxRetries).HasColumnName("max_retries");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.NextRetryAtUtc).HasColumnName("next_retry_at_utc");
        b.Property(x => x.LastError).HasColumnName("last_error");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.DeliveredAtUtc).HasColumnName("delivered_at_utc");
    }
}

public sealed class InboundConnectorEventRowConfiguration : IEntityTypeConfiguration<InboundConnectorEventRow>
{
    public void Configure(EntityTypeBuilder<InboundConnectorEventRow> b)
    {
        b.ToTable("inbound_connector_events", "integrations_bi");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SourceSystem).HasColumnName("source_system").HasMaxLength(80).IsRequired();
        b.Property(x => x.ExternalEventId).HasColumnName("external_event_id").HasMaxLength(160).IsRequired();
        b.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(120).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        b.Property(x => x.WasDeduplicated).HasColumnName("was_deduplicated");
        b.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc");
    }
}

public sealed class BiReportExecutionRowConfiguration : IEntityTypeConfiguration<BiReportExecutionRow>
{
    public void Configure(EntityTypeBuilder<BiReportExecutionRow> b)
    {
        b.ToTable("bi_report_executions", "integrations_bi");
        b.HasKey(x => x.ExecutionId);
        b.Property(x => x.ExecutionId).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.ReportCode).HasColumnName("report_code").HasMaxLength(80).IsRequired();
        b.Property(x => x.GeneratedByUserId).HasColumnName("generated_by");
        b.Property(x => x.SourceModulesCsv).HasColumnName("source_modules").IsRequired();
        b.Property(x => x.RowCount).HasColumnName("row_count");
        b.Property(x => x.SchemaVersion).HasColumnName("schema_version").HasMaxLength(32).IsRequired();
        b.Property(x => x.ContentSha256).HasColumnName("content_sha256").HasMaxLength(64).IsRequired();
        b.Property(x => x.GeneratedAtUtc).HasColumnName("generated_at_utc");
    }
}
