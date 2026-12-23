using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;

namespace NERP.Modules.Inventory.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated Inventory repository mirroring PostgreSQL RLS semantics.
/// </summary>
public sealed class InMemoryInventoryRepository : IInventoryRepository
{
    private readonly ConcurrentDictionary<Guid, StockLedgerEntry> _ledger = new();
    private readonly ConcurrentDictionary<string, StockBalance> _balances = new();
    private readonly ConcurrentDictionary<Guid, FifoCostLayer> _fifoLayers = new();
    private readonly ConcurrentDictionary<Guid, StockTransferRecord> _transfers = new();
    private readonly ConcurrentDictionary<string, Guid> _transferIdempotency = new();
    private readonly ConcurrentQueue<OutboxMessage> _outbox = new();

    public Task<StockLedgerEntry?> GetLedgerEntryByIdAsync(Guid tenantId, Guid entryId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _ledger.TryGetValue(entryId, out var e) && e.TenantId == tenantId ? e : null);

    public Task<StockLedgerEntry?> GetLedgerEntryByIdempotencyAsync(Guid tenantId, string idempotencyKey, StockMovementType movementType, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _ledger.Values.FirstOrDefault(e =>
            e.TenantId == tenantId && e.MovementType == movementType && string.Equals(e.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task AppendLedgerEntryAsync(StockLedgerEntry entry, CancellationToken ct = default)
    {
        if (!_ledger.TryAdd(entry.Id, entry))
        {
            throw new InvalidOperationException("Ledger entries are append-only.");
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StockLedgerEntry>> ListLedgerEntriesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return Task.FromResult<IReadOnlyList<StockLedgerEntry>>([]);
        IReadOnlyList<StockLedgerEntry> list = _ledger.Values
            .Where(e => e.TenantId == tenantId
                && (!warehouseId.HasValue || e.WarehouseId == warehouseId.Value)
                && (!productId.HasValue || e.ProductId == productId.Value))
            .OrderBy(e => e.OccurredAtUtc)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<StockBalance?> GetBalanceAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return Task.FromResult<StockBalance?>(null);
        return Task.FromResult(_balances.TryGetValue(BalKey(tenantId, warehouseId, productId, lotNo), out var b) ? b : null);
    }

    public Task<IReadOnlyList<StockBalance>> ListBalancesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return Task.FromResult<IReadOnlyList<StockBalance>>([]);
        IReadOnlyList<StockBalance> list = _balances.Values
            .Where(b => b.TenantId == tenantId
                && (!warehouseId.HasValue || b.WarehouseId == warehouseId.Value)
                && (!productId.HasValue || b.ProductId == productId.Value))
            .OrderBy(b => b.WarehouseId)
            .ThenBy(b => b.ProductId)
            .ThenBy(b => b.LotNo)
            .ToList();
        return Task.FromResult(list);
    }

    public Task SaveBalanceAsync(StockBalance balance, CancellationToken ct = default)
    {
        _balances[BalKey(balance.TenantId, balance.WarehouseId, balance.ProductId, balance.LotNo)] = balance;
        return Task.CompletedTask;
    }

    public Task AddFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default)
    {
        _fifoLayers[layer.Id] = layer;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<FifoCostLayer>> ListOpenFifoLayersAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return Task.FromResult<IReadOnlyList<FifoCostLayer>>([]);
        IReadOnlyList<FifoCostLayer> list = _fifoLayers.Values
            .Where(l => l.TenantId == tenantId && l.WarehouseId == warehouseId && l.ProductId == productId && l.LotNo == lotNo && l.RemainingQty > 0m)
            .OrderBy(l => l.ReceivedAtUtc)
            .ToList();
        return Task.FromResult(list);
    }

    public Task UpdateFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default)
    {
        _fifoLayers[layer.Id] = layer;
        return Task.CompletedTask;
    }

    public Task<StockTransferRecord?> GetTransferByIdAsync(Guid tenantId, Guid transferId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _transfers.TryGetValue(transferId, out var t) && t.TenantId == tenantId ? t : null);

    public Task<StockTransferRecord?> GetTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return Task.FromResult<StockTransferRecord?>(null);
        return _transferIdempotency.TryGetValue($"{tenantId}:{idempotencyKey}", out var id) && _transfers.TryGetValue(id, out var t)
            ? Task.FromResult<StockTransferRecord?>(t)
            : Task.FromResult<StockTransferRecord?>(null);
    }

    public Task SaveTransferAsync(StockTransferRecord transfer, string? idempotencyKey = null, CancellationToken ct = default)
    {
        _transfers[transfer.Id] = transfer;
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            _transferIdempotency[$"{transfer.TenantId}:{idempotencyKey}"] = transfer.Id;
        }

        return Task.CompletedTask;
    }

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        _outbox.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxMessagesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OutboxMessage>>(tenantId == Guid.Empty ? [] : _outbox.Where(m => m.TenantId == tenantId).ToList());

    private static string BalKey(Guid tenantId, Guid warehouseId, Guid productId, string lotNo) =>
        $"{tenantId}:{warehouseId}:{productId}:{lotNo}";
}
