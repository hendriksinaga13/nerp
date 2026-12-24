using NERP.Modules.Warehouse.Application;
using NERP.Modules.Warehouse.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresWarehouseRepository(PostgresDocumentStore store) : IWarehouseRepository
{
    private const string Mod = "wms";

    public Task<WarehouseBin?> GetBinByCodeAsync(Guid tenantId, Guid warehouseId, string binCode, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<WarehouseBin>(tenantId, Mod, "bin", $"{warehouseId:D}:{binCode.Trim().ToUpperInvariant()}", ct);

    public Task<WarehouseBin?> GetBinByIdAsync(Guid tenantId, Guid binId, CancellationToken ct = default) =>
        store.GetByIdAsync<WarehouseBin>(tenantId, Mod, "bin", binId.ToString("D"), ct);

    public async Task<IReadOnlyList<WarehouseBin>> ListBinsAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default)
    {
        var items = warehouseId.HasValue
            ? await store.ListByParentAsync<WarehouseBin>(tenantId, Mod, "bin", warehouseId.Value.ToString("D"), ct)
            : await store.ListAsync<WarehouseBin>(tenantId, Mod, "bin", ct);
        return items.OrderBy(b => b.ZoneCode).ThenBy(b => b.BinCode).ToList();
    }

    public Task SaveBinAsync(WarehouseBin bin, CancellationToken ct = default) =>
        store.UpsertAsync(bin.TenantId, Mod, "bin", bin.Id.ToString("D"), bin, naturalKey: $"{bin.WarehouseId:D}:{bin.BinCode.Trim().ToUpperInvariant()}", parentId: bin.WarehouseId.ToString("D"), ct: ct);

    public Task<BinStockRecord?> GetBinStockAsync(Guid tenantId, Guid binId, Guid productId, string lotNo, CancellationToken ct = default) =>
        store.GetByIdAsync<BinStockRecord>(tenantId, Mod, "bin_stock", $"{binId:D}:{productId:D}:{lotNo}", ct);

    public async Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default) =>
        await store.ListByParentAsync<BinStockRecord>(tenantId, Mod, "bin_stock", $"{warehouseId:D}:{productId:D}", ct);

    public Task SaveBinStockAsync(BinStockRecord stock, CancellationToken ct = default) =>
        store.UpsertAsync(stock.TenantId, Mod, "bin_stock", $"{stock.BinId:D}:{stock.ProductId:D}:{stock.LotNo}", stock, parentId: $"{stock.WarehouseId:D}:{stock.ProductId:D}", ct: ct);

    public Task<PutawayTaskRecord?> GetPutawayAsync(Guid tenantId, Guid taskId, CancellationToken ct = default) =>
        store.GetByIdAsync<PutawayTaskRecord>(tenantId, Mod, "putaway", taskId.ToString("D"), ct);

    public async Task<IReadOnlyList<PutawayTaskRecord>> ListPutawayTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default)
    {
        var items = await store.ListAsync<PutawayTaskRecord>(tenantId, Mod, "putaway", ct);
        return (warehouseId.HasValue ? items.Where(t => t.WarehouseId == warehouseId.Value) : items).ToList();
    }

    public Task SavePutawayAsync(PutawayTaskRecord task, CancellationToken ct = default) =>
        store.UpsertAsync(task.TenantId, Mod, "putaway", task.Id.ToString("D"), task, parentId: task.WarehouseId.ToString("D"), ct: ct);

    public Task<PickTaskRecord?> GetPickTaskAsync(Guid tenantId, Guid taskId, CancellationToken ct = default) =>
        store.GetByIdAsync<PickTaskRecord>(tenantId, Mod, "pick_task", taskId.ToString("D"), ct);

    public async Task<IReadOnlyList<PickTaskRecord>> ListPickTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default)
    {
        var items = await store.ListAsync<PickTaskRecord>(tenantId, Mod, "pick_task", ct);
        return (warehouseId.HasValue ? items.Where(t => t.WarehouseId == warehouseId.Value) : items).ToList();
    }

    public Task SavePickTaskAsync(PickTaskRecord task, CancellationToken ct = default) =>
        store.UpsertAsync(task.TenantId, Mod, "pick_task", task.Id.ToString("D"), task, parentId: task.WarehouseId.ToString("D"), ct: ct);

    public Task<PackingSlipRecord?> GetPackingSlipByPickTaskAsync(Guid tenantId, Guid pickTaskId, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<PackingSlipRecord>(tenantId, Mod, "packing_slip", $"pick:{pickTaskId:D}", ct);

    public Task SavePackingSlipAsync(PackingSlipRecord slip, CancellationToken ct = default) =>
        store.UpsertAsync(slip.TenantId, Mod, "packing_slip", slip.Id.ToString("D"), slip, naturalKey: $"pick:{slip.PickTaskId:D}", ct: ct);

    public Task SaveCycleCountAsync(CycleCountRecord count, CancellationToken ct = default) =>
        store.UpsertAsync(count.TenantId, Mod, "cycle_count", count.Id.ToString("D"), count, ct: ct);
}
