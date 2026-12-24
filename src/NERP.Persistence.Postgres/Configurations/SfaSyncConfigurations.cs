using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.SfaSync.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class OfflineSyncPolicyConfiguration : IEntityTypeConfiguration<OfflineSyncPolicy>
{
    public void Configure(EntityTypeBuilder<OfflineSyncPolicy> b)
    {
        b.ToTable("sync_policies", "sfa");
        b.HasKey(x => x.TenantId);
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.MaxOfflineGraceHours).HasColumnName("max_offline_grace_hours");
        b.Property(x => x.MaxOfflineOrderExposure).HasColumnName("max_offline_order_exposure").HasColumnType("numeric(18,4)");
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class SyncInboxEventConfiguration : IEntityTypeConfiguration<SyncInboxEvent>
{
    public void Configure(EntityTypeBuilder<SyncInboxEvent> b)
    {
        b.ToTable("inbox_events", "sfa");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.DeviceId).HasColumnName("device_id");
        b.Property(x => x.ClientEventId).HasColumnName("client_event_id");
        b.Property(x => x.LocalSequence).HasColumnName("local_sequence");
        b.Property(x => x.CommandType).HasColumnName("command_type").HasMaxLength(64).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnName("payload_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.MonetaryAmount).HasColumnName("monetary_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.ClientCreatedAtUtc).HasColumnName("client_created_utc");
        b.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.StatusReason).HasColumnName("status_reason");
        b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128).IsRequired();
    }
}

public sealed class SyncConflictTicketConfiguration : IEntityTypeConfiguration<SyncConflictTicket>
{
    public void Configure(EntityTypeBuilder<SyncConflictTicket> b)
    {
        b.ToTable("conflict_tickets", "sfa");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.InboxEventId).HasColumnName("inbox_event_id");
        b.Property(x => x.DeviceId).HasColumnName("device_id");
        b.Property(x => x.CommandType).HasColumnName("command_type").HasMaxLength(64).IsRequired();
        b.Property(x => x.ConflictReason).HasColumnName("conflict_reason").IsRequired();
        b.Property(x => x.IsResolved).HasColumnName("is_resolved");
        b.Property(x => x.ResolutionAction).HasColumnName("resolution_action").HasConversion<string>().HasMaxLength(64);
        b.Property(x => x.ResolutionReason).HasColumnName("resolution_reason");
        b.Property(x => x.ResolvedBy).HasColumnName("resolved_by").HasMaxLength(128);
        b.Property(x => x.ResolvedAtUtc).HasColumnName("resolved_at_utc");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class DeviceSyncHealthConfiguration : IEntityTypeConfiguration<DeviceSyncHealth>
{
    public void Configure(EntityTypeBuilder<DeviceSyncHealth> b)
    {
        b.ToTable("device_sync_health", "sfa");
        b.HasKey(x => new { x.TenantId, x.DeviceId });
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.DeviceId).HasColumnName("device_id");
        b.Property(x => x.LastLocalSequence).HasColumnName("last_local_sequence");
        b.Property(x => x.AppliedCount).HasColumnName("applied_count");
        b.Property(x => x.DuplicateCount).HasColumnName("duplicate_count");
        b.Property(x => x.PendingConflictsCount).HasColumnName("pending_conflicts_count");
        b.Property(x => x.LastSyncedAtUtc).HasColumnName("last_synced_at_utc");
    }
}
