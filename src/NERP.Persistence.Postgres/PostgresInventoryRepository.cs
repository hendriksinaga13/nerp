using Microsoft.EntityFrameworkCore;
using NERP.Domain.Shared;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for inventory.* tables (Wave DB-1):
/// append-only stock_ledger_entries, FOR UPDATE row-locked stock_balances, fifo_cost_layers,
/// stock_transfers, and platform.outbox_messages.
/// </summary>
public sealed class PostgresInventoryRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IInventoryRepository
{
    public async Task<StockLedgerEntry?> GetLedgerEntryByIdAsync(Guid tenantId, Guid entryId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.StockLedgerEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == entryId, ct);
    }

    public async Task<StockLedgerEntry?> GetLedgerEntryByIdempotencyAsync(
        Guid tenantId, string idempotencyKey, StockMovementType movementType, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.StockLedgerEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey && x.MovementType == movementType, ct);
    }

    public async Task AppendLedgerEntryAsync(StockLedgerEntry entry, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.StockLedgerEntries.AsNoTracking()
            .AnyAsync(x => x.TenantId == entry.TenantId && x.Id == entry.Id, ct);
        if (exists)
        {
            throw new InvalidOperationException("Ledger entries are append-only.");
        }

        db.StockLedgerEntries.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<StockLedgerEntry>> ListLedgerEntriesAsync(
        Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.StockLedgerEntries.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (warehouseId.HasValue) q = q.Where(x => x.WarehouseId == warehouseId.Value);
        if (productId.HasValue) q = q.Where(x => x.ProductId == productId.Value);
        return await q.OrderBy(x => x.OccurredAtUtc).ToListAsync(ct);
    }

    public async Task<StockBalance?> GetBalanceAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.StockBalances.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.WarehouseId == warehouseId && x.ProductId == productId && x.LotNo == lotNo, ct);
    }

    public async Task<IReadOnlyList<StockBalance>> ListBalancesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.StockBalances.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (warehouseId.HasValue) q = q.Where(x => x.WarehouseId == warehouseId.Value);
        if (productId.HasValue) q = q.Where(x => x.ProductId == productId.Value);
        return await q.OrderBy(x => x.WarehouseId).ThenBy(x => x.ProductId).ThenBy(x => x.LotNo).ToListAsync(ct);
    }

    public async Task SaveBalanceAsync(StockBalance balance, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // PostgreSQL row-level lock (FOR UPDATE) prevents concurrent reservation/balance lost updates
            var rows = await db.StockBalances
                .FromSqlRaw(
                    """
                    SELECT * FROM inventory.stock_balances
                    WHERE tenant_id = {0} AND warehouse_id = {1} AND product_id = {2} AND lot_no = {3}
                    FOR UPDATE
                    """,
                    balance.TenantId, balance.WarehouseId, balance.ProductId, balance.LotNo)
                .AsNoTracking()
                .ToListAsync(ct);
            var locked = rows.FirstOrDefault();

            if (locked is null)
            {
                db.StockBalances.Add(balance);
            }
            else
            {
                var updated = balance with { Id = locked.Id };
                db.StockBalances.Update(updated);
                db.Entry(updated).Property(x => x.Version).OriginalValue = locked.Version;
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task AddFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.FifoCostLayers.Add(layer);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<FifoCostLayer>> ListOpenFifoLayersAsync(
        Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FifoCostLayers.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.WarehouseId == warehouseId && x.ProductId == productId && x.LotNo == lotNo && x.RemainingQty > 0m)
            .OrderBy(x => x.ReceivedAtUtc)
            .ToListAsync(ct);
    }

    public async Task UpdateFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.FifoCostLayers.Update(layer);
        await db.SaveChangesAsync(ct);
    }

    public async Task<StockTransferRecord?> GetTransferByIdAsync(Guid tenantId, Guid transferId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.StockTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == transferId, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task<StockTransferRecord?> GetTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.StockTransfers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey, ct);
        return row is null ? null : ToDomain(row);
    }

    public async Task SaveTransferAsync(StockTransferRecord transfer, string? idempotencyKey = null, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.StockTransfers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == transfer.TenantId && x.Id == transfer.Id, ct);
        var row = ToRow(transfer, idempotencyKey ?? existing?.IdempotencyKey);
        if (existing is null)
        {
            db.StockTransfers.Add(row);
        }
        else
        {
            db.StockTransfers.Update(row);
            db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.OutboxMessages.Add(new OutboxRecordEntity(
            message.Id, message.TenantId, message.EventType, message.PayloadJson,
            message.CorrelationId, message.OccurredAtUtc, message.AttemptCount,
            message.ProcessedAtUtc, message.LastError));
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxMessage>> ListOutboxMessagesAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.OutboxMessages.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.OccurredAtUtc)
            .ToListAsync(ct);

        return rows.Select(r => new OutboxMessage(
            r.Id, r.TenantId, r.EventType, r.PayloadJson, r.CorrelationId,
            r.OccurredAtUtc, r.AttemptCount, r.ProcessedAtUtc, r.LastError)).ToList();
    }

    private static StockTransferRecord ToDomain(StockTransferRow r) => new(
        r.Id, r.TenantId, r.SourceWarehouseId, r.DestinationWarehouseId, r.ProductId, r.LotNo,
        r.IssuedQty, r.ReceivedQty, r.ShortageQty, r.UnitCost, r.CurrencyCode,
        r.Status, r.ShortageReason, r.IssuedAtUtc, r.ReceivedAtUtc, r.Version);

    private static StockTransferRow ToRow(StockTransferRecord t, string? idempotencyKey) => new()
    {
        Id = t.Id, TenantId = t.TenantId, SourceWarehouseId = t.SourceWarehouseId,
        DestinationWarehouseId = t.DestinationWarehouseId, ProductId = t.ProductId, LotNo = t.LotNo,
        IssuedQty = t.IssuedQty, ReceivedQty = t.ReceivedQty, ShortageQty = t.ShortageQty,
        UnitCost = t.UnitCost, CurrencyCode = t.CurrencyCode, Status = t.Status,
        ShortageReason = t.ShortageReason, IssuedAtUtc = t.IssuedAtUtc, ReceivedAtUtc = t.ReceivedAtUtc,
        Version = t.Version, IdempotencyKey = idempotencyKey
    };
}
