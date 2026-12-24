using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NERP.Modules.Warehouse.Application;
using NERP.Modules.Warehouse.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for wms.* tables (Wave DB-2):
/// wms.bins, FOR UPDATE row-locked wms.bin_stocks, wms.putaway_tasks,
/// wms.pick_tasks, wms.packing_slips, and wms.cycle_counts.
/// </summary>
public sealed class PostgresWarehouseRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IWarehouseRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<WarehouseBin?> GetBinByCodeAsync(Guid tenantId, Guid warehouseId, string binCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(binCode)) return null;
        var norm = binCode.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WmsBins.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.WarehouseId == warehouseId && x.BinCode.ToUpper() == norm, ct);
    }

    public async Task<WarehouseBin?> GetBinByIdAsync(Guid tenantId, Guid binId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WmsBins.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == binId, ct);
    }

    public async Task<IReadOnlyList<WarehouseBin>> ListBinsAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.WmsBins.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (warehouseId.HasValue) q = q.Where(x => x.WarehouseId == warehouseId.Value);
        return await q.OrderBy(x => x.ZoneCode).ThenBy(x => x.BinCode).ToListAsync(ct);
    }

    public async Task SaveBinAsync(WarehouseBin bin, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WmsBins.AsNoTracking()
            .AnyAsync(x => x.TenantId == bin.TenantId && x.Id == bin.Id, ct);
        if (!exists) db.WmsBins.Add(bin);
        else db.WmsBins.Update(bin);
        await db.SaveChangesAsync(ct);
    }

    public async Task<BinStockRecord?> GetBinStockAsync(Guid tenantId, Guid binId, Guid productId, string lotNo, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var lot = lotNo ?? string.Empty;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WmsBinStocks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.BinId == binId && x.ProductId == productId && x.LotNo == lot, ct);
    }

    public async Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WmsBinStocks.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.WarehouseId == warehouseId && x.ProductId == productId)
            .OrderBy(x => x.ExpiryDate)
            .ThenBy(x => x.ReceivedAtUtc)
            .ToListAsync(ct);
    }

    public async Task SaveBinStockAsync(BinStockRecord stock, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var rows = await db.WmsBinStocks
                .FromSqlRaw(
                    """
                    SELECT * FROM wms.bin_stocks
                    WHERE tenant_id = {0} AND bin_id = {1} AND product_id = {2} AND lot_no = {3}
                    FOR UPDATE
                    """,
                    stock.TenantId, stock.BinId, stock.ProductId, stock.LotNo)
                .AsNoTracking()
                .ToListAsync(ct);

            var locked = rows.FirstOrDefault();
            if (locked is null)
            {
                db.WmsBinStocks.Add(stock);
            }
            else
            {
                var updated = stock with { Id = locked.Id };
                db.WmsBinStocks.Update(updated);
                db.Entry(updated).Property(x => x.Version).OriginalValue = locked.Version;
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<PutawayTaskRecord?> GetPutawayAsync(Guid tenantId, Guid taskId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WmsPutawayTasks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == taskId, ct);
    }

    public async Task<IReadOnlyList<PutawayTaskRecord>> ListPutawayTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.WmsPutawayTasks.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (warehouseId.HasValue) q = q.Where(x => x.WarehouseId == warehouseId.Value);
        return await q.ToListAsync(ct);
    }

    public async Task SavePutawayAsync(PutawayTaskRecord task, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WmsPutawayTasks.AsNoTracking()
            .AnyAsync(x => x.TenantId == task.TenantId && x.Id == task.Id, ct);
        if (!exists) db.WmsPutawayTasks.Add(task);
        else db.WmsPutawayTasks.Update(task);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PickTaskRecord?> GetPickTaskAsync(Guid tenantId, Guid taskId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var r = await db.WmsPickTasks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == taskId, ct);
        return r is null ? null : ToPickTask(r);
    }

    public async Task<IReadOnlyList<PickTaskRecord>> ListPickTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.WmsPickTasks.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (warehouseId.HasValue) q = q.Where(x => x.WarehouseId == warehouseId.Value);
        var rows = await q.ToListAsync(ct);
        return rows.Select(ToPickTask).ToList();
    }

    public async Task SavePickTaskAsync(PickTaskRecord task, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WmsPickTasks.AsNoTracking()
            .AnyAsync(x => x.TenantId == task.TenantId && x.Id == task.Id, ct);
        var row = new PickTaskRow
        {
            Id = task.Id,
            TenantId = task.TenantId,
            WarehouseId = task.WarehouseId,
            SourceDocId = task.SourceDocId,
            ProductId = task.ProductId,
            RequestedQty = task.RequestedQty,
            AllocationsJson = JsonSerializer.Serialize(task.Allocations, JsonOptions),
            Status = task.Status,
            CompletedBy = task.CompletedBy,
            CompletedAtUtc = task.CompletedAtUtc
        };
        if (!exists) db.WmsPickTasks.Add(row);
        else db.WmsPickTasks.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PackingSlipRecord?> GetPackingSlipByPickTaskAsync(Guid tenantId, Guid pickTaskId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.WmsPackingSlips.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.PickTaskId == pickTaskId, ct);
    }

    public async Task SavePackingSlipAsync(PackingSlipRecord slip, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WmsPackingSlips.AsNoTracking()
            .AnyAsync(x => x.TenantId == slip.TenantId && x.Id == slip.Id, ct);
        if (!exists) db.WmsPackingSlips.Add(slip);
        else db.WmsPackingSlips.Update(slip);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveCycleCountAsync(CycleCountRecord count, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.WmsCycleCounts.AsNoTracking()
            .AnyAsync(x => x.TenantId == count.TenantId && x.Id == count.Id, ct);
        if (!exists) db.WmsCycleCounts.Add(count);
        else db.WmsCycleCounts.Update(count);
        await db.SaveChangesAsync(ct);
    }

    private static PickTaskRecord ToPickTask(PickTaskRow r) =>
        new(
            r.Id, r.TenantId, r.WarehouseId, r.SourceDocId, r.ProductId, r.RequestedQty,
            JsonSerializer.Deserialize<List<PickAllocationLine>>(r.AllocationsJson, JsonOptions) ?? [],
            r.Status, r.CompletedBy, r.CompletedAtUtc);
}
