using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.Warehouse.Domain;

namespace NERP.Modules.Warehouse.Application;

public interface IWarehouseRepository
{
    Task<WarehouseBin?> GetBinByCodeAsync(Guid tenantId, Guid warehouseId, string binCode, CancellationToken ct = default);
    Task<WarehouseBin?> GetBinByIdAsync(Guid tenantId, Guid binId, CancellationToken ct = default);
    Task SaveBinAsync(WarehouseBin bin, CancellationToken ct = default);

    Task<BinStockRecord?> GetBinStockAsync(Guid tenantId, Guid binId, Guid productId, string lotNo, CancellationToken ct = default);
    Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default);
    Task SaveBinStockAsync(BinStockRecord stock, CancellationToken ct = default);

    Task<PutawayTaskRecord?> GetPutawayAsync(Guid tenantId, Guid taskId, CancellationToken ct = default);
    Task SavePutawayAsync(PutawayTaskRecord task, CancellationToken ct = default);

    Task<PickTaskRecord?> GetPickTaskAsync(Guid tenantId, Guid taskId, CancellationToken ct = default);
    Task SavePickTaskAsync(PickTaskRecord task, CancellationToken ct = default);

    Task SavePackingSlipAsync(PackingSlipRecord slip, CancellationToken ct = default);
    Task SaveCycleCountAsync(CycleCountRecord count, CancellationToken ct = default);
}

public sealed class WarehouseService(IWarehouseRepository repository, IClock clock)
{
    public async Task<Result<WarehouseBin>> CreateBinAsync(Guid tenantId, Guid warehouseId, string zoneCode, string binCode, BinType binType, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(zoneCode) || string.IsNullOrWhiteSpace(binCode))
        {
            return Result<WarehouseBin>.Failure("WMS_INVALID_BIN", "Zone code and bin code are required.");
        }

        var normalizedBin = binCode.Trim().ToUpperInvariant();
        if (await repository.GetBinByCodeAsync(tenantId, warehouseId, normalizedBin, ct) is not null)
        {
            return Result<WarehouseBin>.Failure("WMS_DUPLICATE_BIN", $"Bin '{normalizedBin}' already exists in warehouse.");
        }

        var bin = new WarehouseBin(Guid.NewGuid(), tenantId, warehouseId, zoneCode.Trim().ToUpperInvariant(), normalizedBin, binType, true);
        await repository.SaveBinAsync(bin, ct);
        return Result<WarehouseBin>.Success(bin);
    }

    public async Task<Result<PutawayTaskRecord>> CreatePutawayTaskAsync(Guid tenantId, Guid warehouseId, Guid targetBinId, Guid productId, string? lotNo, DateOnly? expiryDate, decimal qty, CancellationToken ct = default)
    {
        if (qty <= 0m) return Result<PutawayTaskRecord>.Failure("WMS_INVALID_QTY", "Putaway qty must be > 0.");
        var bin = await repository.GetBinByIdAsync(tenantId, targetBinId, ct);
        if (bin is null || bin.WarehouseId != warehouseId) return Result<PutawayTaskRecord>.Failure("WMS_BIN_NOT_FOUND", "Target bin not found.");

        var task = new PutawayTaskRecord(Guid.NewGuid(), tenantId, warehouseId, bin.Id, bin.BinCode, productId, NormalizeLot(lotNo), expiryDate, qty, WmsTaskStatus.Open, null, null);
        await repository.SavePutawayAsync(task, ct);
        return Result<PutawayTaskRecord>.Success(task);
    }

    public async Task<Result<PutawayTaskRecord>> ConfirmPutawayAsync(Guid tenantId, Guid taskId, string scannedBinCode, string actor, CancellationToken ct = default)
    {
        var task = await repository.GetPutawayAsync(tenantId, taskId, ct);
        if (task is null) return Result<PutawayTaskRecord>.Failure("WMS_PUTAWAY_NOT_FOUND", "Putaway task not found.");
        if (task.Status == WmsTaskStatus.Completed) return Result<PutawayTaskRecord>.Success(task);

        if (!string.Equals(task.TargetBinCode, scannedBinCode.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result<PutawayTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", $"Scanned bin '{scannedBinCode}' does not match target bin '{task.TargetBinCode}'.");
        }

        var existing = await repository.GetBinStockAsync(tenantId, task.TargetBinId, task.ProductId, task.LotNo, ct);
        var updatedStock = existing is null
            ? new BinStockRecord(Guid.NewGuid(), tenantId, task.WarehouseId, task.TargetBinId, task.TargetBinCode, task.ProductId, task.LotNo, task.ExpiryDate, task.Qty, clock.UtcNow, 0)
            : existing with { QtyOnHand = existing.QtyOnHand + task.Qty, ExpiryDate = task.ExpiryDate ?? existing.ExpiryDate, Version = existing.Version + 1 };

        await repository.SaveBinStockAsync(updatedStock, ct);

        var completed = task with { Status = WmsTaskStatus.Completed, CompletedBy = actor, CompletedAtUtc = clock.UtcNow };
        await repository.SavePutawayAsync(completed, ct);
        return Result<PutawayTaskRecord>.Success(completed);
    }

    /// <summary>
    /// Creates a Pick Task strictly allocating bins in FEFO order (earliest ExpiryDate first) then FIFO (earliest ReceivedAtUtc).
    /// </summary>
    public async Task<Result<PickTaskRecord>> CreateFefoPickTaskAsync(Guid tenantId, Guid warehouseId, string sourceDocId, Guid productId, decimal requestedQty, CancellationToken ct = default)
    {
        if (requestedQty <= 0m) return Result<PickTaskRecord>.Failure("WMS_INVALID_QTY", "Requested pick qty must be > 0.");

        var stocks = (await repository.ListProductBinStocksAsync(tenantId, warehouseId, productId, ct))
            .Where(s => s.QtyOnHand > 0m)
            .OrderBy(s => s.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(s => s.ReceivedAtUtc)
            .ToList();

        var remaining = requestedQty;
        var allocations = new List<PickAllocationLine>();

        foreach (var stock in stocks)
        {
            if (remaining <= 0m) break;
            var take = Math.Min(stock.QtyOnHand, remaining);
            allocations.Add(new PickAllocationLine(stock.BinId, stock.BinCode, stock.LotNo, stock.ExpiryDate, take));
            remaining -= take;
        }

        if (remaining > 0m)
        {
            return Result<PickTaskRecord>.Failure("WMS_INSUFFICIENT_BIN_STOCK", $"Insufficient bin stock to allocate {requestedQty} (short by {remaining}).");
        }

        var pick = new PickTaskRecord(Guid.NewGuid(), tenantId, warehouseId, sourceDocId.Trim(), productId, requestedQty, allocations, WmsTaskStatus.Open, null, null);
        await repository.SavePickTaskAsync(pick, ct);
        return Result<PickTaskRecord>.Success(pick);
    }

    public async Task<Result<PickTaskRecord>> ConfirmPickTaskAsync(Guid tenantId, Guid pickTaskId, IReadOnlyList<string> scannedBinCodes, string actor, CancellationToken ct = default)
    {
        var task = await repository.GetPickTaskAsync(tenantId, pickTaskId, ct);
        if (task is null) return Result<PickTaskRecord>.Failure("WMS_PICK_NOT_FOUND", "Pick task not found.");
        if (task.Status == WmsTaskStatus.Completed) return Result<PickTaskRecord>.Success(task);

        var expectedBins = task.Allocations.Select(a => a.BinCode).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
        var actualBins = scannedBinCodes.Select(b => b.Trim()).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
        if (!expectedBins.SequenceEqual(actualBins, StringComparer.OrdinalIgnoreCase))
        {
            return Result<PickTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", "Scanned bin codes do not match assigned FEFO/FIFO pick allocations.");
        }

        foreach (var alloc in task.Allocations)
        {
            var stock = await repository.GetBinStockAsync(tenantId, alloc.BinId, task.ProductId, alloc.LotNo, ct);
            if (stock is null || stock.QtyOnHand < alloc.AllocatedQty)
            {
                return Result<PickTaskRecord>.Failure("WMS_INSUFFICIENT_BIN_STOCK", $"Bin {alloc.BinCode} no longer has {alloc.AllocatedQty} available.");
            }

            await repository.SaveBinStockAsync(stock with { QtyOnHand = stock.QtyOnHand - alloc.AllocatedQty, Version = stock.Version + 1 }, ct);
        }

        var completed = task with { Status = WmsTaskStatus.Completed, CompletedBy = actor, CompletedAtUtc = clock.UtcNow };
        await repository.SavePickTaskAsync(completed, ct);
        return Result<PickTaskRecord>.Success(completed);
    }

    public async Task<Result<PackingSlipRecord>> CreatePackingSlipAsync(Guid tenantId, Guid pickTaskId, string packageCode, decimal grossWeightKg, decimal volumeM3, string actor, CancellationToken ct = default)
    {
        var pick = await repository.GetPickTaskAsync(tenantId, pickTaskId, ct);
        if (pick is null) return Result<PackingSlipRecord>.Failure("WMS_PICK_NOT_FOUND", "Pick task not found.");
        if (pick.Status != WmsTaskStatus.Completed) return Result<PackingSlipRecord>.Failure("WMS_PICK_NOT_COMPLETED", "Pick task must be completed before packing.");
        if (grossWeightKg < 0m || volumeM3 < 0m || string.IsNullOrWhiteSpace(packageCode)) return Result<PackingSlipRecord>.Failure("WMS_INVALID_PACK", "Valid packageCode, weight, and volume are required.");

        var slip = new PackingSlipRecord(Guid.NewGuid(), tenantId, pick.WarehouseId, pick.Id, packageCode.Trim().ToUpperInvariant(), grossWeightKg, volumeM3, actor, clock.UtcNow);
        await repository.SavePackingSlipAsync(slip, ct);
        return Result<PackingSlipRecord>.Success(slip);
    }

    public async Task<Result<CycleCountRecord>> RecordCycleCountAsync(Guid tenantId, Guid warehouseId, Guid binId, Guid productId, string? lotNo, decimal countedQty, string actor, CancellationToken ct = default)
    {
        if (countedQty < 0m) return Result<CycleCountRecord>.Failure("WMS_INVALID_QTY", "Counted qty cannot be negative.");
        var bin = await repository.GetBinByIdAsync(tenantId, binId, ct);
        if (bin is null || bin.WarehouseId != warehouseId) return Result<CycleCountRecord>.Failure("WMS_BIN_NOT_FOUND", "Bin not found.");

        var lot = NormalizeLot(lotNo);
        var stock = await repository.GetBinStockAsync(tenantId, binId, productId, lot, ct);
        var expected = stock?.QtyOnHand ?? 0m;
        var variance = countedQty - expected;

        var record = new CycleCountRecord(Guid.NewGuid(), tenantId, warehouseId, binId, bin.BinCode, productId, lot, expected, countedQty, variance, actor, clock.UtcNow);
        await repository.SaveCycleCountAsync(record, ct);
        return Result<CycleCountRecord>.Success(record);
    }

    public Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default) =>
        repository.ListProductBinStocksAsync(tenantId, warehouseId, productId, ct);

    private static string NormalizeLot(string? lotNo) => string.IsNullOrWhiteSpace(lotNo) ? string.Empty : lotNo.Trim().ToUpperInvariant();
}

public sealed class InMemoryWarehouseRepository : IWarehouseRepository
{
    private readonly ConcurrentDictionary<Guid, WarehouseBin> _bins = new();
    private readonly ConcurrentDictionary<string, BinStockRecord> _stocks = new();
    private readonly ConcurrentDictionary<Guid, PutawayTaskRecord> _putaways = new();
    private readonly ConcurrentDictionary<Guid, PickTaskRecord> _picks = new();
    private readonly ConcurrentDictionary<Guid, PackingSlipRecord> _packs = new();
    private readonly ConcurrentDictionary<Guid, CycleCountRecord> _counts = new();

    public Task<WarehouseBin?> GetBinByCodeAsync(Guid tenantId, Guid warehouseId, string binCode, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _bins.Values.FirstOrDefault(b => b.TenantId == tenantId && b.WarehouseId == warehouseId && string.Equals(b.BinCode, binCode, StringComparison.OrdinalIgnoreCase)));

    public Task<WarehouseBin?> GetBinByIdAsync(Guid tenantId, Guid binId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _bins.TryGetValue(binId, out var b) && b.TenantId == tenantId ? b : null);

    public Task SaveBinAsync(WarehouseBin bin, CancellationToken ct = default) { _bins[bin.Id] = bin; return Task.CompletedTask; }

    public Task<BinStockRecord?> GetBinStockAsync(Guid tenantId, Guid binId, Guid productId, string lotNo, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _stocks.TryGetValue($"{tenantId}:{binId}:{productId}:{lotNo}", out var s) ? s : null);

    public Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BinStockRecord>>(tenantId == Guid.Empty ? [] : _stocks.Values.Where(s => s.TenantId == tenantId && s.WarehouseId == warehouseId && s.ProductId == productId).ToList());

    public Task SaveBinStockAsync(BinStockRecord stock, CancellationToken ct = default) { _stocks[$"{stock.TenantId}:{stock.BinId}:{stock.ProductId}:{stock.LotNo}"] = stock; return Task.CompletedTask; }

    public Task<PutawayTaskRecord?> GetPutawayAsync(Guid tenantId, Guid taskId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _putaways.TryGetValue(taskId, out var t) && t.TenantId == tenantId ? t : null);

    public Task SavePutawayAsync(PutawayTaskRecord task, CancellationToken ct = default) { _putaways[task.Id] = task; return Task.CompletedTask; }

    public Task<PickTaskRecord?> GetPickTaskAsync(Guid tenantId, Guid taskId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _picks.TryGetValue(taskId, out var t) && t.TenantId == tenantId ? t : null);

    public Task SavePickTaskAsync(PickTaskRecord task, CancellationToken ct = default) { _picks[task.Id] = task; return Task.CompletedTask; }

    public Task SavePackingSlipAsync(PackingSlipRecord slip, CancellationToken ct = default) { _packs[slip.Id] = slip; return Task.CompletedTask; }
    public Task SaveCycleCountAsync(CycleCountRecord count, CancellationToken ct = default) { _counts[count.Id] = count; return Task.CompletedTask; }
}
