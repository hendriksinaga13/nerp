using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NERP.BuildingBlocks.Application;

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

public sealed record TenantEntity(Guid Id, string Code, string Name, bool IsActive, DateTimeOffset CreatedAtUtc, string CreatedBy);

public sealed record AuditLogEntity(
    Guid Id, Guid TenantId, Guid ActorUserId, string Action, string EntityType, string EntityId, string CorrelationId, DateTimeOffset OccurredAtUtc);

public sealed record OutboxRecordEntity(
    Guid Id, Guid TenantId, string EventType, string PayloadJson, string CorrelationId, DateTimeOffset OccurredAtUtc, int AttemptCount, DateTimeOffset? ProcessedAtUtc, string? LastError);

public sealed record ProductEntity(
    Guid Id, Guid TenantId, string Sku, string Name, Guid BaseUomId, Guid CategoryId, Guid BrandId, decimal StandardPrice, long Version);

public sealed record StockLedgerEntity(
    Guid Id, Guid TenantId, Guid WarehouseId, Guid ProductId, decimal QtyDelta, decimal UnitCost, string CurrencyCode, string SourceDocumentNo, DateTimeOffset PostedAtUtc);

public sealed record JournalEntryEntity(
    Guid Id, Guid TenantId, Guid LegalEntityId, string JournalNumber, DateTimeOffset PostingDateUtc, string CurrencyCode, decimal TotalDebit, decimal TotalCredit, string Description);

public sealed record TaxInvoiceEntity(
    Guid Id, Guid TenantId, string NsfpNumber, string SourceInvoiceNumber, string BuyerNpwp, string BuyerName, decimal TaxBaseAmount, decimal DppNilaiLainAmount, decimal PpnAmount, decimal PphAmount, decimal TotalPayableAmount);

public sealed class NerpPostgresDbContext : DbContext
{
    public NerpPostgresDbContext(DbContextOptions<NerpPostgresDbContext> options) : base(options)
    {
    }

    public DbSet<TenantEntity> Tenants => Set<TenantEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();
    public DbSet<OutboxRecordEntity> OutboxMessages => Set<OutboxRecordEntity>();
    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<StockLedgerEntity> StockLedgerEntries => Set<StockLedgerEntity>();
    public DbSet<JournalEntryEntity> JournalEntries => Set<JournalEntryEntity>();
    public DbSet<TaxInvoiceEntity> TaxInvoices => Set<TaxInvoiceEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TenantEntity>(b =>
        {
            b.ToTable("tenants", "platform");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            b.Property(x => x.IsActive).HasColumnName("is_active");
            b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
            b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<AuditLogEntity>(b =>
        {
            b.ToTable("audit_logs", "platform");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
            b.Property(x => x.ActorUserId).HasColumnName("actor_user_id").IsRequired();
            b.Property(x => x.Action).HasColumnName("action").HasMaxLength(128).IsRequired();
            b.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(128).IsRequired();
            b.Property(x => x.EntityId).HasColumnName("entity_id").HasMaxLength(128).IsRequired();
            b.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(128).IsRequired();
            b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        });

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

        modelBuilder.Entity<ProductEntity>(b =>
        {
            b.ToTable("products", "masterdata");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
            b.Property(x => x.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            b.Property(x => x.BaseUomId).HasColumnName("base_uom_id");
            b.Property(x => x.CategoryId).HasColumnName("category_id");
            b.Property(x => x.BrandId).HasColumnName("brand_id");
            b.Property(x => x.StandardPrice).HasColumnName("standard_price").HasColumnType("numeric(18,2)");
            b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
            b.HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
        });

        modelBuilder.Entity<StockLedgerEntity>(b =>
        {
            b.ToTable("stock_ledger_entries", "inventory");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
            b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
            b.Property(x => x.ProductId).HasColumnName("product_id");
            b.Property(x => x.QtyDelta).HasColumnName("qty_delta").HasColumnType("numeric(18,4)");
            b.Property(x => x.UnitCost).HasColumnName("unit_cost").HasColumnType("numeric(18,2)");
            b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
            b.Property(x => x.SourceDocumentNo).HasColumnName("source_document_no").HasMaxLength(64).IsRequired();
            b.Property(x => x.PostedAtUtc).HasColumnName("posted_at_utc");
        });

        modelBuilder.Entity<JournalEntryEntity>(b =>
        {
            b.ToTable("journal_entries", "finance");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
            b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
            b.Property(x => x.JournalNumber).HasColumnName("journal_number").HasMaxLength(64).IsRequired();
            b.Property(x => x.PostingDateUtc).HasColumnName("posting_date_utc");
            b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
            b.Property(x => x.TotalDebit).HasColumnName("total_debit").HasColumnType("numeric(18,2)");
            b.Property(x => x.TotalCredit).HasColumnName("total_credit").HasColumnType("numeric(18,2)");
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(400).IsRequired();
        });

        modelBuilder.Entity<TaxInvoiceEntity>(b =>
        {
            b.ToTable("tax_invoices", "compliance_promo");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id").IsRequired();
            b.Property(x => x.NsfpNumber).HasColumnName("nsfp_number").HasMaxLength(64).IsRequired();
            b.Property(x => x.SourceInvoiceNumber).HasColumnName("source_invoice_number").HasMaxLength(64).IsRequired();
            b.Property(x => x.BuyerNpwp).HasColumnName("buyer_npwp").HasMaxLength(32).IsRequired();
            b.Property(x => x.BuyerName).HasColumnName("buyer_name").HasMaxLength(200).IsRequired();
            b.Property(x => x.TaxBaseAmount).HasColumnName("tax_base_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.DppNilaiLainAmount).HasColumnName("dpp_nilai_lain_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.PpnAmount).HasColumnName("ppn_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.PphAmount).HasColumnName("pph_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.TotalPayableAmount).HasColumnName("total_payable_amount").HasColumnType("numeric(18,2)");
            b.HasIndex(x => new { x.TenantId, x.NsfpNumber }).IsUnique();
        });
    }
}
