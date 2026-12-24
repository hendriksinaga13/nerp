using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Platform.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> b)
    {
        b.ToTable("tenants", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        b.Property(x => x.IsolationTier).HasColumnName("isolation_tier").HasMaxLength(32).IsRequired();
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class LegalEntityConfiguration : IEntityTypeConfiguration<LegalEntity>
{
    public void Configure(EntityTypeBuilder<LegalEntity> b)
    {
        b.ToTable("legal_entities", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64);
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200);
        b.Property(x => x.TaxId).HasColumnName("tax_id").HasMaxLength(64);
        b.Property(x => x.BaseCurrency).HasColumnName("base_currency").HasMaxLength(3);
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
    }
}

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> b)
    {
        b.ToTable("branches", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64);
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200);
        b.Property(x => x.TimezoneIana).HasColumnName("timezone_iana").HasMaxLength(64);
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
    }
}

public sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> b)
    {
        b.ToTable("warehouses", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64);
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200);
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
    }
}

public sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> b)
    {
        b.ToTable("audit_logs", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        b.Property(x => x.DeviceId).HasColumnName("device_id");
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        b.Property(x => x.Action).HasColumnName("action");
        b.Property(x => x.EntityType).HasColumnName("entity_type");
        b.Property(x => x.EntityId).HasColumnName("entity_id");
        b.Property(x => x.BeforeJson).HasColumnName("before_json").HasColumnType("jsonb");
        b.Property(x => x.AfterJson).HasColumnName("after_json").HasColumnType("jsonb");
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.IpAddress).HasColumnName("ip_address");
        b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
    }
}

public sealed class OutboxRecordConfiguration : IEntityTypeConfiguration<OutboxRecordEntity>
{
    public void Configure(EntityTypeBuilder<OutboxRecordEntity> b)
    {
        b.ToTable("outbox_messages", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.EventType).HasColumnName("event_type");
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id");
        b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        b.Property(x => x.AttemptCount).HasColumnName("attempt_count");
        b.Property(x => x.ProcessedAtUtc).HasColumnName("processed_at_utc");
        b.Property(x => x.LastError).HasColumnName("last_error");
    }
}

public sealed class ModuleDocumentConfiguration : IEntityTypeConfiguration<ModuleDocumentEntity>
{
    public void Configure(EntityTypeBuilder<ModuleDocumentEntity> b)
    {
        b.ToTable("module_documents", "platform");
        b.HasKey(x => new { x.TenantId, x.ModuleName, x.EntityType, x.EntityId });
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.ModuleName).HasColumnName("module_name").HasMaxLength(64).IsRequired();
        b.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(64).IsRequired();
        b.Property(x => x.EntityId).HasColumnName("entity_id").HasMaxLength(256).IsRequired();
        b.Property(x => x.NaturalKey).HasColumnName("natural_key").HasMaxLength(256);
        b.Property(x => x.ParentId).HasColumnName("parent_id").HasMaxLength(256);
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class DocumentSequenceConfiguration : IEntityTypeConfiguration<DocumentSequenceEntity>
{
    public void Configure(EntityTypeBuilder<DocumentSequenceEntity> b)
    {
        b.ToTable("document_sequences", "platform");
        b.HasKey(x => new { x.TenantId, x.SequenceKey });
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SequenceKey).HasColumnName("sequence_key").HasMaxLength(200).IsRequired();
        b.Property(x => x.CurrentValue).HasColumnName("current_value");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}
