using NERP.Domain.Shared;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresInventoryRepository(PostgresDocumentStore store) : IInventoryRepository
{
    private const string Mod = "inventory";

    public Task<StockLedgerEntry?> GetLedgerEntryByIdAsync(Guid tenantId, Guid entryId, CancellationToken ct = default) =>
        store.GetByIdAsync<StockLedgerEntry>(tenantId, Mod, "ledger", entryId.ToString("D"), ct);

    public Task<StockLedgerEntry?> GetLedgerEntryByIdempotencyAsync(Guid tenantId, string idempotencyKey, StockMovementType movementType, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<StockLedgerEntry>(tenantId, Mod, "ledger", $"{movementType}:{idempotencyKey}", ct);

    public Task AppendLedgerEntryAsync(StockLedgerEntry entry, CancellationToken ct = default) =>
        store.InsertAppendOnlyAsync(
            entry.TenantId,
            Mod,
            "ledger",
            entry.Id.ToString("D"),
            entry,
            duplicateMessage: "Ledger entries are append-only.",
            naturalKey: $"{entry.MovementType}:{entry.IdempotencyKey}",
            parentId: entry.WarehouseId.ToString("D"),
            ct: ct);

    public async Task<IReadOnlyList<StockLedgerEntry>> ListLedgerEntriesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default)
    {
        var entries = warehouseId.HasValue
            ? await store.ListByParentAsync<StockLedgerEntry>(tenantId, Mod, "ledger", warehouseId.Value.ToString("D"), ct)
            : await store.ListAsync<StockLedgerEntry>(tenantId, Mod, "ledger", ct);

        return entries
            .Where(e => (!warehouseId.HasValue || e.WarehouseId == warehouseId.Value)
                        && (!productId.HasValue || e.ProductId == productId.Value))
            .OrderBy(e => e.OccurredAtUtc)
            .ToList();
    }

    public Task<StockBalance?> GetBalanceAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default) =>
        store.GetByIdAsync<StockBalance>(tenantId, Mod, "balance", BalKey(warehouseId, productId, lotNo), ct);

    public async Task<IReadOnlyList<StockBalance>> ListBalancesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default)
    {
        var balances = warehouseId.HasValue
            ? await store.ListByParentAsync<StockBalance>(tenantId, Mod, "balance", warehouseId.Value.ToString("D"), ct)
            : await store.ListAsync<StockBalance>(tenantId, Mod, "balance", ct);

        return balances
            .Where(b => (!warehouseId.HasValue || b.WarehouseId == warehouseId.Value)
                        && (!productId.HasValue || b.ProductId == productId.Value))
            .OrderBy(b => b.WarehouseId)
            .ThenBy(b => b.ProductId)
            .ThenBy(b => b.LotNo)
            .ToList();
    }

    public Task SaveBalanceAsync(StockBalance balance, CancellationToken ct = default) =>
        store.UpsertAsync(
            balance.TenantId,
            Mod,
            "balance",
            BalKey(balance.WarehouseId, balance.ProductId, balance.LotNo),
            balance,
            parentId: balance.WarehouseId.ToString("D"),
            ct: ct);

    public Task AddFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default) =>
        store.UpsertAsync(
            layer.TenantId,
            Mod,
            "fifo_layer",
            layer.Id.ToString("D"),
            layer,
            parentId: BalKey(layer.WarehouseId, layer.ProductId, layer.LotNo),
            ct: ct);

    public async Task<IReadOnlyList<FifoCostLayer>> ListOpenFifoLayersAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default)
    {
        var layers = await store.ListByParentAsync<FifoCostLayer>(tenantId, Mod, "fifo_layer", BalKey(warehouseId, productId, lotNo), ct);
        return layers.Where(l => l.RemainingQty > 0m).OrderBy(l => l.ReceivedAtUtc).ToList();
    }

    public Task UpdateFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default) =>
        store.UpsertAsync(
            layer.TenantId,
            Mod,
            "fifo_layer",
            layer.Id.ToString("D"),
            layer,
            parentId: BalKey(layer.WarehouseId, layer.ProductId, layer.LotNo),
            ct: ct);

    public Task<StockTransferRecord?> GetTransferByIdAsync(Guid tenantId, Guid transferId, CancellationToken ct = default) =>
        store.GetByIdAsync<StockTransferRecord>(tenantId, Mod, "transfer", transferId.ToString("D"), ct);

    public Task<StockTransferRecord?> GetTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<StockTransferRecord>(tenantId, Mod, "transfer", idempotencyKey, ct);

    public Task SaveTransferAsync(StockTransferRecord transfer, string? idempotencyKey = null, CancellationToken ct = default) =>
        store.UpsertAsync(
            transfer.TenantId,
            Mod,
            "transfer",
            transfer.Id.ToString("D"),
            transfer,
            naturalKey: string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
            ct: ct);

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default) =>
        store.EnqueueOutboxAsync(message, ct);

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxMessagesAsync(Guid tenantId, CancellationToken ct = default) =>
        store.ListOutboxAsync(tenantId, ct);

    private static string BalKey(Guid warehouseId, Guid productId, string lotNo) =>
        $"{warehouseId:D}:{productId:D}:{lotNo}";
}
