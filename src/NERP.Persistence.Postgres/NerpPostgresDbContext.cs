using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NERP.BuildingBlocks.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Platform.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Enforces fail-closed PostgreSQL Row-Level Security (ADR-009 / ADR-DB-023) by setting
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

    // Platform
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<OutboxRecordEntity> OutboxMessages => Set<OutboxRecordEntity>();
    public DbSet<ModuleDocumentEntity> ModuleDocuments => Set<ModuleDocumentEntity>();
    public DbSet<DocumentSequenceEntity> DocumentSequences => Set<DocumentSequenceEntity>();

    // MasterData (Direct Relational Tables — Wave DB-1)
    public DbSet<UnitOfMeasure> Uoms => Set<UnitOfMeasure>();
    public DbSet<ProductCategory> Categories => Set<ProductCategory>();
    public DbSet<ProductBrand> Brands => Set<ProductBrand>();
    public DbSet<ProductRecord> Products => Set<ProductRecord>();
    public DbSet<ProductUomConversion> ProductUomConversions => Set<ProductUomConversion>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<CustomerRow> Customers => Set<CustomerRow>();
    public DbSet<SupplierRecord> Suppliers => Set<SupplierRecord>();
    public DbSet<PriceListRecord> PriceLists => Set<PriceListRecord>();
    public DbSet<PriceListItemRow> PriceListItems => Set<PriceListItemRow>();

    // Inventory (Direct Relational Tables — Wave DB-1)
    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<FifoCostLayer> FifoCostLayers => Set<FifoCostLayer>();
    public DbSet<StockTransferRow> StockTransfers => Set<StockTransferRow>();

    // Compliance & Promotions
    public DbSet<TaxRule> TaxRules => Set<TaxRule>();
    public DbSet<TaxInvoice> TaxInvoices => Set<TaxInvoice>();
    public DbSet<PromotionRule> PromotionRules => Set<PromotionRule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NerpPostgresDbContext).Assembly);
    }
}
