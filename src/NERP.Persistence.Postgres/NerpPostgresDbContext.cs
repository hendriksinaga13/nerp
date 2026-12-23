using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NERP.BuildingBlocks.Application;
using NERP.Domain.Shared;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Enforces fail-closed PostgreSQL Row-Level Security (ADR-009) by setting
/// app.current_tenant_id on every opened connection and started transaction.
/// </summary>
public sealed class TenantRlsConnectionInterceptor : DbConnectionInterceptor
{
    private readonly ITenantContextAccessor _tenantAccessor;

    public TenantRlsConnectionInterceptor(ITenantContextAccessor tenantAccessor)
    {
        _tenantAccessor = tenantAccessor;
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        ApplyTenantContext(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await ApplyTenantContextAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private void ApplyTenantContext(DbConnection connection)
    {
        var tenantId = _tenantAccessor.Current?.TenantId;
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT set_config('app.current_tenant_id', @tid, false);";
        var param = cmd.CreateParameter();
        param.ParameterName = "@tid";
        param.Value = tenantId.HasValue && tenantId.Value != Guid.Empty ? tenantId.Value.ToString() : string.Empty;
        cmd.Parameters.Add(param);
        cmd.ExecuteNonQuery();
    }

    private async Task ApplyTenantContextAsync(DbConnection connection, CancellationToken ct)
    {
        var tenantId = _tenantAccessor.Current?.TenantId;
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT set_config('app.current_tenant_id', @tid, false);";
        var param = cmd.CreateParameter();
        param.ParameterName = "@tid";
        param.Value = tenantId.HasValue && tenantId.Value != Guid.Empty ? tenantId.Value.ToString() : string.Empty;
        cmd.Parameters.Add(param);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}

public sealed record OutboxRecordEntity(
    Guid Id,
    Guid TenantId,
    string EventType,
    string PayloadJson,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc,
    int AttemptCount,
    DateTimeOffset? ProcessedAtUtc,
    string? LastError);

public sealed class NerpPostgresDbContext : DbContext
{
    public NerpPostgresDbContext(DbContextOptions<NerpPostgresDbContext> options) : base(options)
    {
    }

    public DbSet<OutboxRecordEntity> OutboxMessages => Set<OutboxRecordEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxRecordEntity>(b =>
        {
            b.ToTable("outbox_messages", "platform");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
            b.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(160).IsRequired();
            b.Property(x => x.PayloadJson).HasColumnName("payload_json").IsRequired();
            b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128).IsRequired();
            b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc").IsRequired();
            b.Property(x => x.AttemptCount).HasColumnName("attempt_count").IsRequired();
            b.Property(x => x.ProcessedAtUtc).HasColumnName("processed_at_utc");
            b.Property(x => x.LastError).HasColumnName("last_error");
            b.HasIndex(x => new { x.TenantId, x.ProcessedAtUtc });
        });
    }
}
