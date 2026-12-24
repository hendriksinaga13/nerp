using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.Warehouse.Domain;

namespace NERP.Modules.Warehouse.Application;

public interface IWarehouseRepository
{
    Task<WarehouseBin?> GetBinByCodeAsync(Guid tenantId, Guid warehouseId, string binCode, CancellationToken ct = default);
    Task<WarehouseBin?> GetBinByIdAsync(Guid tenantId, Guid binId, CancellationToken ct = default);
    Task<IReadOnlyList<WarehouseBin>> ListBinsAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default);
    Task SaveBinAsync(WarehouseBin bin, CancellationToken ct = default);

    Task<BinStockRecord?> GetBinStockAsync(Guid tenantId, Guid binId, Guid productId, string lotNo, CancellationToken ct = default);
    Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default);
    Task SaveBinStockAsync(BinStockRecord stock, CancellationToken ct = default);

    Task<PutawayTaskRecord?> GetPutawayAsync(Guid tenantId, Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<PutawayTaskRecord>> ListPutawayTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default);
    Task SavePutawayAsync(PutawayTaskRecord task, CancellationToken ct = default);

    Task<PickTaskRecord?> GetPickTaskAsync(Guid tenantId, Guid taskId, CancellationToken ct = default);
    Task<IReadOnlyList<PickTaskRecord>> ListPickTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default);
    Task SavePickTaskAsync(PickTaskRecord task, CancellationToken ct = default);

    Task<PackingSlipRecord?> GetPackingSlipByPickTaskAsync(Guid tenantId, Guid pickTaskId, CancellationToken ct = default);
    Task SavePackingSlipAsync(PackingSlipRecord slip, CancellationToken ct = default);
    Task SaveCycleCountAsync(CycleCountRecord count, CancellationToken ct = default);
}

public sealed class WarehouseService(IWarehouseRepository repository, IClock clock)
{
    private readonly SemaphoreSlim[] _taskStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _warehouseStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private SemaphoreSlim GetTaskLock(Guid tenantId, Guid taskId) =>
        _taskStripes[(int)((uint)HashCode.Combine(tenantId, taskId) % (uint)_taskStripes.Length)];

    private SemaphoreSlim GetWarehouseLock(Guid tenantId, Guid warehouseId) =>
        _warehouseStripes[(int)((uint)HashCode.Combine(tenantId, warehouseId) % (uint)_warehouseStripes.Length)];

    public async Task<Result<WarehouseBin>> CreateBinAsync(Guid tenantId, Guid warehouseId, string zoneCode, string binCode, BinType binType, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || warehouseId == Guid.Empty)
        {
            return Result<WarehouseBin>.Failure("WMS_INVALID_BIN", "TenantId and WarehouseId must be non-empty GUIDs.");
        }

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
        if (tenantId == Guid.Empty || warehouseId == Guid.Empty || targetBinId == Guid.Empty || productId == Guid.Empty)
        {
            return Result<PutawayTaskRecord>.Failure("WMS_INVALID_REFERENCE", "TenantId, WarehouseId, TargetBinId, and ProductId must be non-empty GUIDs.");
        }

        if (qty <= 0m) return Result<PutawayTaskRecord>.Failure("WMS_INVALID_QTY", "Putaway qty must be > 0.");
        var bin = await repository.GetBinByIdAsync(tenantId, targetBinId, ct);
        if (bin is null || bin.WarehouseId != warehouseId) return Result<PutawayTaskRecord>.Failure("WMS_BIN_NOT_FOUND", "Target bin not found.");
        if (!bin.IsActive) return Result<PutawayTaskRecord>.Failure("WMS_BIN_INACTIVE", $"Target bin '{bin.BinCode}' is inactive.");

        var task = new PutawayTaskRecord(Guid.NewGuid(), tenantId, warehouseId, bin.Id, bin.BinCode, productId, NormalizeLot(lotNo), expiryDate, qty, WmsTaskStatus.Open, null, null);
        await repository.SavePutawayAsync(task, ct);
        return Result<PutawayTaskRecord>.Success(task);
    }

    public async Task<Result<PutawayTaskRecord>> ConfirmPutawayAsync(Guid tenantId, Guid taskId, string scannedBinCode, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || taskId == Guid.Empty)
        {
            return Result<PutawayTaskRecord>.Failure("WMS_INVALID_REFERENCE", "TenantId and TaskId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(scannedBinCode))
        {
            return Result<PutawayTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", "Scanned bin code is required.");
        }

        var taskLock = GetTaskLock(tenantId, taskId);
        await taskLock.WaitAsync(ct);
        try
        {
            var task = await repository.GetPutawayAsync(tenantId, taskId, ct);
            if (task is null) return Result<PutawayTaskRecord>.Failure("WMS_PUTAWAY_NOT_FOUND", "Putaway task not found.");
            if (task.Status == WmsTaskStatus.Completed) return Result<PutawayTaskRecord>.Success(task);

            if (!string.Equals(task.TargetBinCode, scannedBinCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Result<PutawayTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", $"Scanned bin '{scannedBinCode}' does not match target bin '{task.TargetBinCode}'.");
            }

            var whLock = GetWarehouseLock(tenantId, task.WarehouseId);
            await whLock.WaitAsync(ct);
            try
            {
                var bin = await repository.GetBinByIdAsync(tenantId, task.TargetBinId, ct);
                if (bin is null || !bin.IsActive)
                {
                    return Result<PutawayTaskRecord>.Failure("WMS_BIN_INACTIVE", $"Target bin '{task.TargetBinCode}' is missing or inactive.");
                }

                var existing = await repository.GetBinStockAsync(tenantId, task.TargetBinId, task.ProductId, task.LotNo, ct);
                if (existing is not null
                    && existing.ExpiryDate.HasValue
                    && task.ExpiryDate.HasValue
                    && existing.ExpiryDate.Value != task.ExpiryDate.Value)
                {
                    return Result<PutawayTaskRecord>.Failure(
                        "WMS_EXPIRY_CONFLICT",
                        $"Lot '{task.LotNo}' in bin '{task.TargetBinCode}' already has expiry date {existing.ExpiryDate:yyyy-MM-dd}; cannot overwrite with {task.ExpiryDate:yyyy-MM-dd}.");
                }

                var updatedStock = existing is null
                    ? new BinStockRecord(Guid.NewGuid(), tenantId, task.WarehouseId, task.TargetBinId, task.TargetBinCode, task.ProductId, task.LotNo, task.ExpiryDate, task.Qty, clock.UtcNow, 0)
                    : existing with { QtyOnHand = existing.QtyOnHand + task.Qty, ExpiryDate = existing.ExpiryDate ?? task.ExpiryDate, Version = existing.Version + 1 };

                await repository.SaveBinStockAsync(updatedStock, ct);

                var completed = task with { Status = WmsTaskStatus.Completed, CompletedBy = actor, CompletedAtUtc = clock.UtcNow };
                try
                {
                    await repository.SavePutawayAsync(completed, ct);
                }
                catch
                {
                    if (existing is not null)
                    {
                        await repository.SaveBinStockAsync(existing, CancellationToken.None);
                    }
                    throw;
                }

                return Result<PutawayTaskRecord>.Success(completed);
            }
            finally
            {
                whLock.Release();
            }
        }
        finally
        {
            taskLock.Release();
        }
    }

    /// <summary>
    /// Creates a Pick Task strictly allocating eligible (unexpired, active Storage/Picking) bins in FEFO order
    /// (earliest ExpiryDate first) then FIFO (earliest ReceivedAtUtc) with deterministic BinCode/LotNo/Id tie-breakers.
    /// </summary>
    public async Task<Result<PickTaskRecord>> CreateFefoPickTaskAsync(Guid tenantId, Guid warehouseId, string sourceDocId, Guid productId, decimal requestedQty, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || warehouseId == Guid.Empty || productId == Guid.Empty)
        {
            return Result<PickTaskRecord>.Failure("WMS_INVALID_REFERENCE", "TenantId, WarehouseId, and ProductId must be non-empty GUIDs.");
        }

        if (requestedQty <= 0m) return Result<PickTaskRecord>.Failure("WMS_INVALID_QTY", "Requested pick qty must be > 0.");
        if (string.IsNullOrWhiteSpace(sourceDocId)) return Result<PickTaskRecord>.Failure("WMS_INVALID_SOURCE_DOC", "Source document ID is required.");

        var whLock = GetWarehouseLock(tenantId, warehouseId);
        await whLock.WaitAsync(ct);
        try
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            var rawStocks = (await repository.ListProductBinStocksAsync(tenantId, warehouseId, productId, ct))
                .Where(s => s.QtyOnHand > 0m && (!s.ExpiryDate.HasValue || s.ExpiryDate.Value > today))
                .ToList();

            var binCache = new Dictionary<Guid, WarehouseBin?>();
            var eligibleStocks = new List<BinStockRecord>();
            foreach (var stock in rawStocks)
            {
                if (!binCache.TryGetValue(stock.BinId, out var bin))
                {
                    bin = await repository.GetBinByIdAsync(tenantId, stock.BinId, ct);
                    binCache[stock.BinId] = bin;
                }

                if (bin is not null && bin.IsActive && bin.BinType is BinType.Storage or BinType.Picking)
                {
                    eligibleStocks.Add(stock);
                }
            }

            var orderedStocks = eligibleStocks
                .OrderBy(s => s.ExpiryDate ?? DateOnly.MaxValue)
                .ThenBy(s => s.ReceivedAtUtc)
                .ThenBy(s => s.BinCode, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.LotNo, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Id)
                .ToList();

            var remaining = requestedQty;
            var allocations = new List<PickAllocationLine>();

            foreach (var stock in orderedStocks)
            {
                if (remaining <= 0m) break;
                var take = Math.Min(stock.QtyOnHand, remaining);
                allocations.Add(new PickAllocationLine(stock.BinId, stock.BinCode, stock.LotNo, stock.ExpiryDate, take));
                remaining -= take;
            }

            if (remaining > 0m)
            {
                return Result<PickTaskRecord>.Failure("WMS_INSUFFICIENT_BIN_STOCK", $"Insufficient eligible bin stock to allocate {requestedQty} (short by {remaining}).");
            }

            var pick = new PickTaskRecord(Guid.NewGuid(), tenantId, warehouseId, sourceDocId.Trim(), productId, requestedQty, allocations, WmsTaskStatus.Open, null, null);
            await repository.SavePickTaskAsync(pick, ct);
            return Result<PickTaskRecord>.Success(pick);
        }
        finally
        {
            whLock.Release();
        }
    }

    public async Task<Result<PickTaskRecord>> ConfirmPickTaskAsync(Guid tenantId, Guid pickTaskId, IReadOnlyList<string> scannedBinCodes, string actor, CancellationToken ct = default)
    {
        if (scannedBinCodes is null || scannedBinCodes.Count == 0 || scannedBinCodes.Any(string.IsNullOrWhiteSpace))
        {
            return Result<PickTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", "Scanned bin codes are required.");
        }

        var taskLock = GetTaskLock(tenantId, pickTaskId);
        await taskLock.WaitAsync(ct);
        try
        {
            var task = await repository.GetPickTaskAsync(tenantId, pickTaskId, ct);
            if (task is null) return Result<PickTaskRecord>.Failure("WMS_PICK_NOT_FOUND", "Pick task not found.");
            if (task.Status == WmsTaskStatus.Completed) return Result<PickTaskRecord>.Success(task);

            var trimmedScans = scannedBinCodes.Select(b => b.Trim()).ToArray();
            var includesLotTokens = trimmedScans.Any(s => s.Contains('|', StringComparison.Ordinal));
            if (includesLotTokens)
            {
                var expectedBinLots = task.Allocations
                    .Select(a => $"{a.BinCode}|{a.LotNo}")
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                var actualBinLots = trimmedScans
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (!expectedBinLots.SequenceEqual(actualBinLots, StringComparer.OrdinalIgnoreCase))
                {
                    return Result<PickTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", "Scanned bin/lot codes do not match assigned FEFO/FIFO pick allocations.");
                }
            }
            else
            {
                var expectedBins = task.Allocations.Select(a => a.BinCode).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
                var actualBins = trimmedScans.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
                if (!expectedBins.SequenceEqual(actualBins, StringComparer.OrdinalIgnoreCase))
                {
                    return Result<PickTaskRecord>.Failure("WMS_BIN_SCAN_MISMATCH", "Scanned bin codes do not match assigned FEFO/FIFO pick allocations.");
                }
            }

            var whLock = GetWarehouseLock(tenantId, task.WarehouseId);
            await whLock.WaitAsync(ct);
            try
            {
                // Phase 1: Validate all bin stock availability before mutating any row
                var groupedAllocs = task.Allocations
                    .GroupBy(a => (a.BinId, a.BinCode, a.LotNo))
                    .Select(g => (g.Key.BinId, g.Key.BinCode, g.Key.LotNo, TotalAllocatedQty: g.Sum(x => x.AllocatedQty)))
                    .ToList();

                var validatedStocks = new List<(BinStockRecord Original, BinStockRecord Updated)>(groupedAllocs.Count);
                foreach (var alloc in groupedAllocs)
                {
                    var stock = await repository.GetBinStockAsync(tenantId, alloc.BinId, task.ProductId, alloc.LotNo, ct);
                    if (stock is null || stock.QtyOnHand < alloc.TotalAllocatedQty)
                    {
                        return Result<PickTaskRecord>.Failure("WMS_INSUFFICIENT_BIN_STOCK", $"Bin {alloc.BinCode} no longer has {alloc.TotalAllocatedQty} available.");
                    }

                    validatedStocks.Add((stock, stock with { QtyOnHand = stock.QtyOnHand - alloc.TotalAllocatedQty, Version = stock.Version + 1 }));
                }

                // Phase 2: Persist deductions with compensating rollback on partial failure
                var appliedOriginals = new List<BinStockRecord>(validatedStocks.Count);
                try
                {
                    foreach (var (original, updated) in validatedStocks)
                    {
                        await repository.SaveBinStockAsync(updated, ct);
                        appliedOriginals.Add(original);
                    }

                    var completed = task with { Status = WmsTaskStatus.Completed, CompletedBy = actor, CompletedAtUtc = clock.UtcNow };
                    await repository.SavePickTaskAsync(completed, ct);
                    return Result<PickTaskRecord>.Success(completed);
                }
                catch
                {
                    for (var i = appliedOriginals.Count - 1; i >= 0; i--)
                    {
                        await repository.SaveBinStockAsync(appliedOriginals[i], CancellationToken.None);
                    }
                    throw;
                }
            }
            finally
            {
                whLock.Release();
            }
        }
        finally
        {
            taskLock.Release();
        }
    }

    public async Task<Result<PackingSlipRecord>> CreatePackingSlipAsync(Guid tenantId, Guid pickTaskId, string packageCode, decimal grossWeightKg, decimal volumeM3, string actor, CancellationToken ct = default)
    {
        if (grossWeightKg < 0m || volumeM3 < 0m || string.IsNullOrWhiteSpace(packageCode))
        {
            return Result<PackingSlipRecord>.Failure("WMS_INVALID_PACK", "Valid packageCode, weight, and volume are required.");
        }

        var taskLock = GetTaskLock(tenantId, pickTaskId);
        await taskLock.WaitAsync(ct);
        try
        {
            var pick = await repository.GetPickTaskAsync(tenantId, pickTaskId, ct);
            if (pick is null) return Result<PackingSlipRecord>.Failure("WMS_PICK_NOT_FOUND", "Pick task not found.");
            if (pick.Status != WmsTaskStatus.Completed) return Result<PackingSlipRecord>.Failure("WMS_PICK_NOT_COMPLETED", "Pick task must be completed before packing.");

            if (await repository.GetPackingSlipByPickTaskAsync(tenantId, pickTaskId, ct) is not null)
            {
                return Result<PackingSlipRecord>.Failure("WMS_DUPLICATE_PACKING_SLIP", $"A packing slip already exists for pick task {pickTaskId}.");
            }

            var slip = new PackingSlipRecord(Guid.NewGuid(), tenantId, pick.WarehouseId, pick.Id, packageCode.Trim().ToUpperInvariant(), grossWeightKg, volumeM3, actor, clock.UtcNow);
            await repository.SavePackingSlipAsync(slip, ct);
            return Result<PackingSlipRecord>.Success(slip);
        }
        finally
        {
            taskLock.Release();
        }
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

    public Task<IReadOnlyList<WarehouseBin>> ListBinsAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default) =>
        repository.ListBinsAsync(tenantId, warehouseId, ct);

    public Task<IReadOnlyList<PutawayTaskRecord>> ListPutawayTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default) =>
        repository.ListPutawayTasksAsync(tenantId, warehouseId, ct);

    public Task<IReadOnlyList<PickTaskRecord>> ListPickTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default) =>
        repository.ListPickTasksAsync(tenantId, warehouseId, ct);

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

    public Task<IReadOnlyList<WarehouseBin>> ListBinsAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<WarehouseBin>>(tenantId == Guid.Empty ? [] : _bins.Values
            .Where(b => b.TenantId == tenantId && (!warehouseId.HasValue || b.WarehouseId == warehouseId.Value))
            .OrderBy(b => b.ZoneCode).ThenBy(b => b.BinCode).ToList());

    public Task SaveBinAsync(WarehouseBin bin, CancellationToken ct = default) { _bins[bin.Id] = bin; return Task.CompletedTask; }

    public Task<BinStockRecord?> GetBinStockAsync(Guid tenantId, Guid binId, Guid productId, string lotNo, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _stocks.TryGetValue($"{tenantId}:{binId}:{productId}:{lotNo}", out var s) ? s : null);

    public Task<IReadOnlyList<BinStockRecord>> ListProductBinStocksAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BinStockRecord>>(tenantId == Guid.Empty ? [] : _stocks.Values.Where(s => s.TenantId == tenantId && s.WarehouseId == warehouseId && s.ProductId == productId).ToList());

    public Task SaveBinStockAsync(BinStockRecord stock, CancellationToken ct = default) { _stocks[$"{stock.TenantId}:{stock.BinId}:{stock.ProductId}:{stock.LotNo}"] = stock; return Task.CompletedTask; }

    public Task<PutawayTaskRecord?> GetPutawayAsync(Guid tenantId, Guid taskId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _putaways.TryGetValue(taskId, out var t) && t.TenantId == tenantId ? t : null);

    public Task<IReadOnlyList<PutawayTaskRecord>> ListPutawayTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PutawayTaskRecord>>(tenantId == Guid.Empty ? [] : _putaways.Values
            .Where(t => t.TenantId == tenantId && (!warehouseId.HasValue || t.WarehouseId == warehouseId.Value))
            .ToList());

    public Task SavePutawayAsync(PutawayTaskRecord task, CancellationToken ct = default) { _putaways[task.Id] = task; return Task.CompletedTask; }

    public Task<PickTaskRecord?> GetPickTaskAsync(Guid tenantId, Guid taskId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _picks.TryGetValue(taskId, out var t) && t.TenantId == tenantId ? t : null);

    public Task<IReadOnlyList<PickTaskRecord>> ListPickTasksAsync(Guid tenantId, Guid? warehouseId = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PickTaskRecord>>(tenantId == Guid.Empty ? [] : _picks.Values
            .Where(t => t.TenantId == tenantId && (!warehouseId.HasValue || t.WarehouseId == warehouseId.Value))
            .ToList());

    public Task SavePickTaskAsync(PickTaskRecord task, CancellationToken ct = default) { _picks[task.Id] = task; return Task.CompletedTask; }

    public Task<PackingSlipRecord?> GetPackingSlipByPickTaskAsync(Guid tenantId, Guid pickTaskId, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _packs.Values.FirstOrDefault(p => p.TenantId == tenantId && p.PickTaskId == pickTaskId));

    public Task SavePackingSlipAsync(PackingSlipRecord slip, CancellationToken ct = default) { _packs[slip.Id] = slip; return Task.CompletedTask; }
    public Task SaveCycleCountAsync(CycleCountRecord count, CancellationToken ct = default) { _counts[count.Id] = count; return Task.CompletedTask; }
}
