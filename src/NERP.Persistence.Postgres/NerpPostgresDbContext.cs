using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NERP.BuildingBlocks.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Platform.Domain;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Enforces fail-closed PostgreSQL Row-Level Security (ADR-009) by setting
/// app.current_tenant_id on every opened connection.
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
    Guid Id, Guid TenantId, string EventType, string PayloadJson, string CorrelationId, DateTimeOffset OccurredAtUtc, int AttemptCount, DateTimeOffset? ProcessedAtUtc, string? LastError);

public sealed class ModuleDocumentEntity
{
    public Guid TenantId { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? NaturalKey { get; set; }
    public string? ParentId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class DocumentSequenceEntity
{
    public Guid TenantId { get; set; }
    public string SequenceKey { get; set; } = string.Empty;
    public long CurrentValue { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class NerpPostgresDbContext : DbContext
{
    public NerpPostgresDbContext(DbContextOptions<NerpPostgresDbContext> options) : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<OutboxRecordEntity> OutboxMessages => Set<OutboxRecordEntity>();
    public DbSet<ModuleDocumentEntity> ModuleDocuments => Set<ModuleDocumentEntity>();
    public DbSet<DocumentSequenceEntity> DocumentSequences => Set<DocumentSequenceEntity>();
    public DbSet<TaxRule> TaxRules => Set<TaxRule>();
    public DbSet<TaxInvoice> TaxInvoices => Set<TaxInvoice>();
    public DbSet<PromotionRule> PromotionRules => Set<PromotionRule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tenant>(b =>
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
        });

        modelBuilder.Entity<LegalEntity>(b =>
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
        });

        modelBuilder.Entity<Branch>(b =>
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
        });

        modelBuilder.Entity<Warehouse>(b =>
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
        });

        modelBuilder.Entity<AuditLogEntry>(b =>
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
            b.Property(x => x.BeforeJson).HasColumnName("before_json");
            b.Property(x => x.AfterJson).HasColumnName("after_json");
            b.Property(x => x.Reason).HasColumnName("reason");
            b.Property(x => x.IpAddress).HasColumnName("ip_address");
            b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
        });

        modelBuilder.Entity<OutboxRecordEntity>(b =>
        {
            b.ToTable("outbox_messages", "platform");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id");
            b.Property(x => x.EventType).HasColumnName("event_type");
            b.Property(x => x.PayloadJson).HasColumnName("payload_json");
            b.Property(x => x.CorrelationId).HasColumnName("correlation_id");
            b.Property(x => x.OccurredAtUtc).HasColumnName("occurred_at_utc");
            b.Property(x => x.AttemptCount).HasColumnName("attempt_count");
            b.Property(x => x.ProcessedAtUtc).HasColumnName("processed_at_utc");
            b.Property(x => x.LastError).HasColumnName("last_error");
        });

        modelBuilder.Entity<TaxRule>(b =>
        {
            b.ToTable("tax_rules", "compliance_promo");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id");
            b.Property(x => x.Code).HasColumnName("code");
            b.Property(x => x.Name).HasColumnName("name");
            b.Property(x => x.TaxType).HasColumnName("tax_type").HasConversion<string>();
            b.Property(x => x.RatePercent).HasColumnName("rate_percent").HasColumnType("numeric(9,4)");
            b.Property(x => x.DppFactorNumerator).HasColumnName("dpp_factor_numerator").HasColumnType("numeric(9,4)");
            b.Property(x => x.DppFactorDenominator).HasColumnName("dpp_factor_denominator").HasColumnType("numeric(9,4)");
            b.Property(x => x.EffectiveFromUtc).HasColumnName("effective_from_utc");
            b.Property(x => x.EffectiveToUtc).HasColumnName("effective_to_utc");
            b.Property(x => x.IsActive).HasColumnName("is_active");
        });

        modelBuilder.Entity<TaxInvoice>(b =>
        {
            b.ToTable("tax_invoices", "compliance_promo");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id");
            b.Property(x => x.NsfpNumber).HasColumnName("nsfp_number");
            b.Property(x => x.SourceInvoiceNumber).HasColumnName("source_invoice_number");
            b.Property(x => x.SellerNpwp).HasColumnName("seller_npwp");
            b.Property(x => x.BuyerNpwp).HasColumnName("buyer_npwp");
            b.Property(x => x.BuyerName).HasColumnName("buyer_name");
            b.Property(x => x.TransactionDateUtc).HasColumnName("transaction_date_utc");
            b.Property(x => x.CurrencyCode).HasColumnName("currency_code");
            b.Property(x => x.TaxBaseAmount).HasColumnName("tax_base_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.DppNilaiLainAmount).HasColumnName("dpp_nilai_lain_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.PpnRatePercent).HasColumnName("ppn_rate_percent").HasColumnType("numeric(9,4)");
            b.Property(x => x.PpnAmount).HasColumnName("ppn_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.PphCode).HasColumnName("pph_code");
            b.Property(x => x.PphAmount).HasColumnName("pph_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.TotalPayableAmount).HasColumnName("total_payable_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.Status).HasColumnName("status").HasConversion<string>();
            b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        });

        modelBuilder.Entity<PromotionRule>(b =>
        {
            b.ToTable("promotion_rules", "compliance_promo");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.TenantId).HasColumnName("tenant_id");
            b.Property(x => x.Code).HasColumnName("code");
            b.Property(x => x.Name).HasColumnName("name");
            b.Property(x => x.PromoType).HasColumnName("promo_type").HasConversion<string>();
            b.Property(x => x.Priority).HasColumnName("priority");
            b.Property(x => x.IsStackable).HasColumnName("is_stackable");
            b.Property(x => x.DiscountValue).HasColumnName("discount_value").HasColumnType("numeric(18,4)");
            b.Property(x => x.BuyQuantity).HasColumnName("buy_quantity");
            b.Property(x => x.FreeQuantity).HasColumnName("free_quantity");
            b.Property(x => x.MinOrderAmount).HasColumnName("min_order_amount").HasColumnType("numeric(18,2)");
            b.Property(x => x.BudgetCap).HasColumnName("budget_cap").HasColumnType("numeric(18,2)");
            b.Property(x => x.BudgetUsed).HasColumnName("budget_used").HasColumnType("numeric(18,2)");
            b.Property(x => x.EffectiveFromUtc).HasColumnName("effective_from_utc");
            b.Property(x => x.EffectiveToUtc).HasColumnName("effective_to_utc");
            b.Property(x => x.IsActive).HasColumnName("is_active");
        });

        modelBuilder.Entity<ModuleDocumentEntity>(b =>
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
        });

        modelBuilder.Entity<DocumentSequenceEntity>(b =>
        {
            b.ToTable("document_sequences", "platform");
            b.HasKey(x => new { x.TenantId, x.SequenceKey });
            b.Property(x => x.TenantId).HasColumnName("tenant_id");
            b.Property(x => x.SequenceKey).HasColumnName("sequence_key").HasMaxLength(200).IsRequired();
            b.Property(x => x.CurrentValue).HasColumnName("current_value");
            b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        });
    }
}
