using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Inventory.Domain;

namespace NERP.Modules.Inventory.Application;

public interface IInventoryRepository
{
    Task<StockLedgerEntry?> GetLedgerEntryByIdAsync(Guid tenantId, Guid entryId, CancellationToken ct = default);
    Task<StockLedgerEntry?> GetLedgerEntryByIdempotencyAsync(Guid tenantId, string idempotencyKey, StockMovementType movementType, CancellationToken ct = default);
    Task AppendLedgerEntryAsync(StockLedgerEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<StockLedgerEntry>> ListLedgerEntriesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default);

    Task<StockBalance?> GetBalanceAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default);
    Task<IReadOnlyList<StockBalance>> ListBalancesAsync(Guid tenantId, Guid? warehouseId, Guid? productId, CancellationToken ct = default);
    Task SaveBalanceAsync(StockBalance balance, CancellationToken ct = default);

    Task AddFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default);
    Task<IReadOnlyList<FifoCostLayer>> ListOpenFifoLayersAsync(Guid tenantId, Guid warehouseId, Guid productId, string lotNo, CancellationToken ct = default);
    Task UpdateFifoLayerAsync(FifoCostLayer layer, CancellationToken ct = default);

    Task<StockTransferRecord?> GetTransferByIdAsync(Guid tenantId, Guid transferId, CancellationToken ct = default);
    Task<StockTransferRecord?> GetTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveTransferAsync(StockTransferRecord transfer, string? idempotencyKey = null, CancellationToken ct = default);

    Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListOutboxMessagesAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed record StockReceiptCommand(
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    decimal Qty,
    decimal UnitCost,
    string CurrencyCode,
    CostingMethod CostingMethod,
    ItemTrackingRequirement TrackingRequirement,
    string? LotNo,
    DateOnly? ExpiryDate,
    string? SerialNo,
    string SourceDocType,
    string SourceDocId,
    string IdempotencyKey,
    string CorrelationId,
    string Actor);

public sealed record StockIssueCommand(
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    decimal Qty,
    string CurrencyCode,
    CostingMethod CostingMethod,
    ItemTrackingRequirement TrackingRequirement,
    string? LotNo,
    DateOnly? ExpiryDate,
    string? SerialNo,
    string SourceDocType,
    string SourceDocId,
    string IdempotencyKey,
    string CorrelationId,
    string Actor,
    bool AllowNegativeOverride = false,
    string? ReasonCode = null);

public sealed record StockReservationCommand(
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    string? LotNo,
    decimal Qty,
    string IdempotencyKey,
    string CorrelationId,
    string Actor);

public sealed record TransferIssueCommand(
    Guid TenantId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    Guid ProductId,
    string? LotNo,
    decimal Qty,
    string CurrencyCode,
    CostingMethod CostingMethod,
    string IdempotencyKey,
    string CorrelationId,
    string Actor);

public sealed record TransferReceiveCommand(
    Guid TenantId,
    Guid TransferId,
    decimal ReceivedQty,
    string? ShortageReason,
    string IdempotencyKey,
    string CorrelationId,
    string Actor);

public sealed record StockAdjustmentCommand(
    Guid TenantId,
    Guid WarehouseId,
    Guid ProductId,
    string? LotNo,
    decimal QtyDelta,
    decimal UnitCost,
    string CurrencyCode,
    StockBucket Bucket,
    string ReasonCode,
    string IdempotencyKey,
    string CorrelationId,
    string Actor);

public sealed class InventoryService(IInventoryRepository repository, IClock clock)
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _balanceLocks = new();
    private readonly ConcurrentDictionary<string, StockBalance> _reservationIdempotency = new();

    public async Task<Result<StockLedgerEntry>> PostReceiptAsync(StockReceiptCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockLedgerEntry>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for stock mutations.");
        }

        if (cmd.Qty <= 0m || cmd.UnitCost < 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_QUANTITY", "Receipt quantity must be > 0 and unit cost >= 0.");
        }

        var trackingErr = ValidateTracking(cmd.TrackingRequirement, cmd.Qty, cmd.LotNo, cmd.ExpiryDate, cmd.SerialNo);
        if (trackingErr is not null)
        {
            return Result<StockLedgerEntry>.Failure("INV_TRACKING_VIOLATION", trackingErr);
        }

        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetLedgerEntryByIdempotencyAsync(cmd.TenantId, cmd.IdempotencyKey, StockMovementType.Receipt, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            var currency = string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? "IDR" : cmd.CurrencyCode.Trim().ToUpperInvariant();
            var bal = await GetOrCreateBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, currency, ct);

            var totalCost = Math.Round(cmd.Qty * cmd.UnitCost, 4, MidpointRounding.AwayFromZero);
            var existingValue = Math.Max(0m, bal.OnHandQty) * bal.AvgUnitCost;
            var newOnHand = bal.OnHandQty + cmd.Qty;
            var newAvgCost = newOnHand > 0m
                ? Math.Round((existingValue + totalCost) / newOnHand, 4, MidpointRounding.AwayFromZero)
                : cmd.UnitCost;

            var entry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, cmd.SerialNo?.Trim(),
                StockMovementType.Receipt, StockBucket.OnHand, cmd.Qty, cmd.UnitCost, totalCost, currency, cmd.CostingMethod,
                cmd.SourceDocType, cmd.SourceDocId, null, null, cmd.IdempotencyKey.Trim(), cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(entry, ct);
            await repository.AddFifoLayerAsync(new FifoCostLayer(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, entry.Id, cmd.Qty, cmd.Qty, cmd.UnitCost, currency, clock.UtcNow), ct);

            await repository.SaveBalanceAsync(bal with
            {
                OnHandQty = newOnHand,
                AvgUnitCost = newAvgCost,
                ExpiryDate = cmd.ExpiryDate ?? bal.ExpiryDate,
                Version = bal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            }, ct);

            await EmitStockOutboxAsync(entry, ct);
            return Result<StockLedgerEntry>.Success(entry);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockLedgerEntry>> PostIssueAsync(StockIssueCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockLedgerEntry>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for stock mutations.");
        }

        if (cmd.Qty <= 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_QUANTITY", "Issue quantity must be > 0.");
        }

        var trackingErr = ValidateTracking(cmd.TrackingRequirement, cmd.Qty, cmd.LotNo, cmd.ExpiryDate, cmd.SerialNo);
        if (trackingErr is not null)
        {
            return Result<StockLedgerEntry>.Failure("INV_TRACKING_VIOLATION", trackingErr);
        }

        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetLedgerEntryByIdempotencyAsync(cmd.TenantId, cmd.IdempotencyKey, StockMovementType.Issue, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            var currency = string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? "IDR" : cmd.CurrencyCode.Trim().ToUpperInvariant();
            var bal = await GetOrCreateBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, currency, ct);

            // ADR-011: Block negative stock by default; allow only with explicit override permission + reasonCode
            if (bal.AvailableQty < cmd.Qty)
            {
                if (!cmd.AllowNegativeOverride || string.IsNullOrWhiteSpace(cmd.ReasonCode))
                {
                    return Result<StockLedgerEntry>.Failure("INV_INSUFFICIENT_STOCK",
                        $"Insufficient available stock (available={bal.AvailableQty}, requested={cmd.Qty}). Negative stock is blocked by policy.");
                }
            }

            decimal totalCost;
            decimal effectiveUnitCost;
            if (cmd.CostingMethod == CostingMethod.Fifo)
            {
                (totalCost, effectiveUnitCost) = await ConsumeFifoLayersAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.Qty, bal.AvgUnitCost, ct);
            }
            else
            {
                effectiveUnitCost = bal.AvgUnitCost;
                totalCost = Math.Round(cmd.Qty * effectiveUnitCost, 4, MidpointRounding.AwayFromZero);
            }

            var entry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, cmd.SerialNo?.Trim(),
                StockMovementType.Issue, StockBucket.OnHand, -cmd.Qty, effectiveUnitCost, -totalCost, currency, cmd.CostingMethod,
                cmd.SourceDocType, cmd.SourceDocId, null, cmd.ReasonCode?.Trim(), cmd.IdempotencyKey.Trim(), cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(entry, ct);
            await repository.SaveBalanceAsync(bal with
            {
                OnHandQty = bal.OnHandQty - cmd.Qty,
                Version = bal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            }, ct);

            await EmitStockOutboxAsync(entry, ct);
            return Result<StockLedgerEntry>.Success(entry);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockBalance>> ReserveStockAsync(StockReservationCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockBalance>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        }

        if (cmd.Qty <= 0m)
        {
            return Result<StockBalance>.Failure("INV_INVALID_QUANTITY", "Reservation quantity must be > 0.");
        }

        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var idemKey = $"{cmd.TenantId}:RESERVE:{cmd.IdempotencyKey.Trim()}";
            if (_reservationIdempotency.TryGetValue(idemKey, out var cached))
            {
                return Result<StockBalance>.Success(cached);
            }

            var bal = await repository.GetBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, ct);
            if (bal is null || bal.AvailableQty < cmd.Qty)
            {
                return Result<StockBalance>.Failure("INV_INSUFFICIENT_AVAILABLE_STOCK",
                    $"Insufficient available stock to reserve (available={bal?.AvailableQty ?? 0m}, requested={cmd.Qty}).");
            }

            var updated = bal with
            {
                ReservedQty = bal.ReservedQty + cmd.Qty,
                Version = bal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            };
            await repository.SaveBalanceAsync(updated, ct);
            _reservationIdempotency[idemKey] = updated;
            return Result<StockBalance>.Success(updated);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockBalance>> ReleaseReservationAsync(StockReservationCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Qty <= 0m)
        {
            return Result<StockBalance>.Failure("INV_INVALID_QUANTITY", "Release quantity must be > 0.");
        }

        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var bal = await repository.GetBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, ct);
            if (bal is null || bal.ReservedQty < cmd.Qty)
            {
                return Result<StockBalance>.Failure("INV_INVALID_RELEASE", "Cannot release more than currently reserved quantity.");
            }

            var updated = bal with
            {
                ReservedQty = bal.ReservedQty - cmd.Qty,
                Version = bal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            };
            await repository.SaveBalanceAsync(updated, ct);
            return Result<StockBalance>.Success(updated);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockTransferRecord>> IssueTransferAsync(TransferIssueCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockTransferRecord>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        }

        if (cmd.SourceWarehouseId == cmd.DestinationWarehouseId || cmd.Qty <= 0m)
        {
            return Result<StockTransferRecord>.Failure("INV_INVALID_TRANSFER", "Source and destination warehouses must differ and qty must be > 0.");
        }

        var existingTransfer = await repository.GetTransferByIdempotencyAsync(cmd.TenantId, cmd.IdempotencyKey.Trim(), ct);
        if (existingTransfer is not null)
        {
            return Result<StockTransferRecord>.Success(existingTransfer);
        }

        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.SourceWarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var srcBal = await repository.GetBalanceAsync(cmd.TenantId, cmd.SourceWarehouseId, cmd.ProductId, lot, ct);
            if (srcBal is null || srcBal.AvailableQty < cmd.Qty)
            {
                return Result<StockTransferRecord>.Failure("INV_INSUFFICIENT_STOCK", "Insufficient available stock in source warehouse for transfer.");
            }

            var currency = string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? srcBal.CurrencyCode : cmd.CurrencyCode.Trim().ToUpperInvariant();
            decimal totalCost;
            decimal unitCost;
            if (cmd.CostingMethod == CostingMethod.Fifo)
            {
                (totalCost, unitCost) = await ConsumeFifoLayersAsync(cmd.TenantId, cmd.SourceWarehouseId, cmd.ProductId, lot, cmd.Qty, srcBal.AvgUnitCost, ct);
            }
            else
            {
                unitCost = srcBal.AvgUnitCost;
                totalCost = Math.Round(cmd.Qty * unitCost, 4, MidpointRounding.AwayFromZero);
            }

            var transfer = new StockTransferRecord(
                Guid.NewGuid(), cmd.TenantId, cmd.SourceWarehouseId, cmd.DestinationWarehouseId, cmd.ProductId, lot,
                cmd.Qty, 0m, 0m, unitCost, currency, TransferStatus.InTransit, null, clock.UtcNow, null, 0);

            var outEntry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, cmd.SourceWarehouseId, cmd.ProductId, lot, srcBal.ExpiryDate, null,
                StockMovementType.TransferOut, StockBucket.OnHand, -cmd.Qty, unitCost, -totalCost, currency, cmd.CostingMethod,
                "STOCK_TRANSFER", transfer.Id.ToString(), null, null, cmd.IdempotencyKey.Trim(), cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(outEntry, ct);
            await repository.SaveBalanceAsync(srcBal with
            {
                OnHandQty = srcBal.OnHandQty - cmd.Qty,
                InTransitQty = srcBal.InTransitQty + cmd.Qty,
                Version = srcBal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            }, ct);
            await repository.SaveTransferAsync(transfer, cmd.IdempotencyKey.Trim(), ct);
            await EmitStockOutboxAsync(outEntry, ct);

            return Result<StockTransferRecord>.Success(transfer);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockTransferRecord>> ReceiveTransferAsync(TransferReceiveCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockTransferRecord>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        }

        var transfer = await repository.GetTransferByIdAsync(cmd.TenantId, cmd.TransferId, ct);
        if (transfer is null)
        {
            return Result<StockTransferRecord>.Failure("INV_TRANSFER_NOT_FOUND", "Transfer not found in tenant scope.");
        }

        if (transfer.Status != TransferStatus.InTransit)
        {
            return Result<StockTransferRecord>.Success(transfer);
        }

        if (cmd.ReceivedQty < 0m || cmd.ReceivedQty > transfer.IssuedQty)
        {
            return Result<StockTransferRecord>.Failure("INV_INVALID_RECEIPT_QTY", "Received quantity must be between 0 and issued quantity.");
        }

        var shortageQty = transfer.IssuedQty - cmd.ReceivedQty;
        if (shortageQty > 0m && string.IsNullOrWhiteSpace(cmd.ShortageReason))
        {
            return Result<StockTransferRecord>.Failure("INV_SHORTAGE_REASON_REQUIRED", "Shortage reason is mandatory when received quantity is less than issued quantity.");
        }

        // Clear InTransit on source warehouse
        var srcBal = await repository.GetBalanceAsync(cmd.TenantId, transfer.SourceWarehouseId, transfer.ProductId, transfer.LotNo, ct);
        if (srcBal is not null)
        {
            await repository.SaveBalanceAsync(srcBal with
            {
                InTransitQty = Math.Max(0m, srcBal.InTransitQty - transfer.IssuedQty),
                Version = srcBal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            }, ct);
        }

        // Credit destination warehouse OnHand with received quantity
        if (cmd.ReceivedQty > 0m)
        {
            var destBal = await GetOrCreateBalanceAsync(cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, null, transfer.CurrencyCode, ct);
            var recvCost = Math.Round(cmd.ReceivedQty * transfer.UnitCost, 4, MidpointRounding.AwayFromZero);
            var newOnHand = destBal.OnHandQty + cmd.ReceivedQty;
            var newAvg = newOnHand > 0m
                ? Math.Round(((Math.Max(0m, destBal.OnHandQty) * destBal.AvgUnitCost) + recvCost) / newOnHand, 4, MidpointRounding.AwayFromZero)
                : transfer.UnitCost;

            var inEntry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, null, null,
                StockMovementType.TransferIn, StockBucket.OnHand, cmd.ReceivedQty, transfer.UnitCost, recvCost, transfer.CurrencyCode, CostingMethod.MovingWeightedAverage,
                "STOCK_TRANSFER", transfer.Id.ToString(), null, null, cmd.IdempotencyKey.Trim(), cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(inEntry, ct);
            await repository.AddFifoLayerAsync(new FifoCostLayer(
                Guid.NewGuid(), cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, inEntry.Id, cmd.ReceivedQty, cmd.ReceivedQty, transfer.UnitCost, transfer.CurrencyCode, clock.UtcNow), ct);
            await repository.SaveBalanceAsync(destBal with
            {
                OnHandQty = newOnHand,
                AvgUnitCost = newAvg,
                Version = destBal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            }, ct);
            await EmitStockOutboxAsync(inEntry, ct);
        }

        if (shortageQty > 0m)
        {
            var shortageCost = Math.Round(shortageQty * transfer.UnitCost, 4, MidpointRounding.AwayFromZero);
            var shortageEntry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, null, null,
                StockMovementType.TransferShortage, StockBucket.InTransit, -shortageQty, transfer.UnitCost, -shortageCost, transfer.CurrencyCode, CostingMethod.MovingWeightedAverage,
                "STOCK_TRANSFER_SHORTAGE", transfer.Id.ToString(), null, cmd.ShortageReason?.Trim(), $"{cmd.IdempotencyKey.Trim()}:shortage", cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(shortageEntry, ct);
            await EmitStockOutboxAsync(shortageEntry, ct);
        }

        var completed = transfer with
        {
            ReceivedQty = cmd.ReceivedQty,
            ShortageQty = shortageQty,
            Status = shortageQty > 0m ? TransferStatus.ReceivedWithShortage : TransferStatus.Received,
            ShortageReason = cmd.ShortageReason?.Trim(),
            ReceivedAtUtc = clock.UtcNow,
            Version = transfer.Version + 1
        };

        await repository.SaveTransferAsync(completed, ct: ct);
        return Result<StockTransferRecord>.Success(completed);
    }

    public async Task<Result<StockLedgerEntry>> PostAdjustmentAsync(StockAdjustmentCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey) || string.IsNullOrWhiteSpace(cmd.ReasonCode) || cmd.QtyDelta == 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_ADJUSTMENT", "Idempotency-Key, reasonCode, and non-zero qtyDelta are required.");
        }

        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var movType = cmd.Bucket == StockBucket.Damaged
                ? StockMovementType.Damage
                : (cmd.QtyDelta > 0m ? StockMovementType.AdjustmentIn : StockMovementType.AdjustmentOut);

            var existing = await repository.GetLedgerEntryByIdempotencyAsync(cmd.TenantId, cmd.IdempotencyKey.Trim(), movType, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            var currency = string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? "IDR" : cmd.CurrencyCode.Trim().ToUpperInvariant();
            var bal = await GetOrCreateBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, null, currency, ct);
            var unitCost = cmd.UnitCost > 0m ? cmd.UnitCost : bal.AvgUnitCost;
            var totalCost = Math.Round(cmd.QtyDelta * unitCost, 4, MidpointRounding.AwayFromZero);

            var entry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, bal.ExpiryDate, null,
                movType, cmd.Bucket, cmd.QtyDelta, unitCost, totalCost, currency, CostingMethod.MovingWeightedAverage,
                "STOCK_ADJUSTMENT", cmd.IdempotencyKey.Trim(), null, cmd.ReasonCode.Trim(), cmd.IdempotencyKey.Trim(), cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(entry, ct);
            var updated = cmd.Bucket == StockBucket.Damaged
                ? bal with { DamagedQty = bal.DamagedQty + cmd.QtyDelta, Version = bal.Version + 1, UpdatedAtUtc = clock.UtcNow }
                : bal with { OnHandQty = bal.OnHandQty + cmd.QtyDelta, Version = bal.Version + 1, UpdatedAtUtc = clock.UtcNow };
            await repository.SaveBalanceAsync(updated, ct);
            await EmitStockOutboxAsync(entry, ct);

            return Result<StockLedgerEntry>.Success(entry);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockLedgerEntry>> ReverseEntryAsync(
        Guid tenantId,
        Guid entryId,
        string reasonCode,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || string.IsNullOrWhiteSpace(reasonCode))
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_REVERSAL", "Idempotency-Key and reasonCode are required.");
        }

        var existing = await repository.GetLedgerEntryByIdempotencyAsync(tenantId, idempotencyKey.Trim(), StockMovementType.Reversal, ct);
        if (existing is not null)
        {
            return Result<StockLedgerEntry>.Success(existing);
        }

        var original = await repository.GetLedgerEntryByIdAsync(tenantId, entryId, ct);
        if (original is null)
        {
            return Result<StockLedgerEntry>.Failure("INV_ENTRY_NOT_FOUND", "Ledger entry not found in tenant scope.");
        }

        var sem = GetLock(tenantId, original.WarehouseId, original.ProductId, original.LotNo);
        await sem.WaitAsync(ct);
        try
        {
            var bal = await GetOrCreateBalanceAsync(tenantId, original.WarehouseId, original.ProductId, original.LotNo, original.ExpiryDate, original.CurrencyCode, ct);
            var reversal = new StockLedgerEntry(
                Guid.NewGuid(), tenantId, original.WarehouseId, original.ProductId, original.LotNo, original.ExpiryDate, original.SerialNo,
                StockMovementType.Reversal, original.Bucket, -original.QtyDelta, original.UnitCost, -original.TotalCost, original.CurrencyCode,
                original.CostingMethod, "REVERSAL", original.Id.ToString(), original.Id, reasonCode.Trim(), idempotencyKey.Trim(), correlationId, actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(reversal, ct);

            var updated = original.Bucket switch
            {
                StockBucket.Damaged => bal with { DamagedQty = bal.DamagedQty + reversal.QtyDelta, Version = bal.Version + 1, UpdatedAtUtc = clock.UtcNow },
                StockBucket.OnHand => bal with { OnHandQty = bal.OnHandQty + reversal.QtyDelta, Version = bal.Version + 1, UpdatedAtUtc = clock.UtcNow },
                _ => bal
            };
            await repository.SaveBalanceAsync(updated, ct);
            await EmitStockOutboxAsync(reversal, ct);

            return Result<StockLedgerEntry>.Success(reversal);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<StockReconciliationReport> ReconcileAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default)
    {
        var entries = await repository.ListLedgerEntriesAsync(tenantId, warehouseId, productId, ct);
        var balances = await repository.ListBalancesAsync(tenantId, warehouseId, productId, ct);

        var ledgerOnHand = entries.Where(e => e.Bucket == StockBucket.OnHand).Sum(e => e.QtyDelta);
        var projOnHand = balances.Sum(b => b.OnHandQty);
        var ledgerDamaged = entries.Where(e => e.Bucket == StockBucket.Damaged).Sum(e => e.QtyDelta);
        var projDamaged = balances.Sum(b => b.DamagedQty);

        return new StockReconciliationReport(
            tenantId, warehouseId, productId,
            ledgerOnHand, projOnHand, ledgerDamaged, projDamaged,
            ledgerOnHand == projOnHand && ledgerDamaged == projDamaged,
            clock.UtcNow);
    }

    public Task<IReadOnlyList<StockBalance>> ListBalancesAsync(Guid tenantId, Guid? warehouseId = null, Guid? productId = null, CancellationToken ct = default) =>
        repository.ListBalancesAsync(tenantId, warehouseId, productId, ct);

    public Task<IReadOnlyList<StockLedgerEntry>> ListLedgerAsync(Guid tenantId, Guid? warehouseId = null, Guid? productId = null, CancellationToken ct = default) =>
        repository.ListLedgerEntriesAsync(tenantId, warehouseId, productId, ct);

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        repository.ListOutboxMessagesAsync(tenantId, ct);

    private async Task<(decimal TotalCost, decimal UnitCost)> ConsumeFifoLayersAsync(
        Guid tenantId, Guid warehouseId, Guid productId, string lotNo, decimal qtyToConsume, decimal fallbackUnitCost, CancellationToken ct)
    {
        var layers = await repository.ListOpenFifoLayersAsync(tenantId, warehouseId, productId, lotNo, ct);
        var remaining = qtyToConsume;
        var totalCost = 0m;

        foreach (var layer in layers.OrderBy(l => l.ReceivedAtUtc))
        {
            if (remaining <= 0m) break;
            var take = Math.Min(layer.RemainingQty, remaining);
            totalCost += take * layer.UnitCost;
            remaining -= take;
            await repository.UpdateFifoLayerAsync(layer with { RemainingQty = layer.RemainingQty - take }, ct);
        }

        if (remaining > 0m)
        {
            totalCost += remaining * fallbackUnitCost;
        }

        totalCost = Math.Round(totalCost, 4, MidpointRounding.AwayFromZero);
        var blendedUnitCost = Math.Round(totalCost / qtyToConsume, 4, MidpointRounding.AwayFromZero);
        return (totalCost, blendedUnitCost);
    }

    private async Task<StockBalance> GetOrCreateBalanceAsync(
        Guid tenantId, Guid warehouseId, Guid productId, string lotNo, DateOnly? expiryDate, string currency, CancellationToken ct)
    {
        var existing = await repository.GetBalanceAsync(tenantId, warehouseId, productId, lotNo, ct);
        if (existing is not null) return existing;
        return new StockBalance(Guid.NewGuid(), tenantId, warehouseId, productId, lotNo, expiryDate, 0m, 0m, 0m, 0m, 0m, currency, 0, clock.UtcNow);
    }

    private Task EmitStockOutboxAsync(StockLedgerEntry entry, CancellationToken ct)
    {
        var payload = JsonSerializer.Serialize(new
        {
            entry.Id,
            entry.TenantId,
            entry.WarehouseId,
            entry.ProductId,
            entry.LotNo,
            MovementType = entry.MovementType.ToString(),
            Bucket = entry.Bucket.ToString(),
            entry.QtyDelta,
            entry.UnitCost,
            entry.TotalCost,
            entry.CurrencyCode,
            entry.SourceDocType,
            entry.SourceDocId,
            entry.OccurredAtUtc
        });

        var msg = new OutboxMessage(
            Guid.NewGuid(),
            entry.TenantId,
            "inventory.stock.posted",
            payload,
            entry.CorrelationId,
            entry.OccurredAtUtc);

        return repository.EnqueueOutboxAsync(msg, ct);
    }

    private SemaphoreSlim GetLock(Guid tenantId, Guid warehouseId, Guid productId, string lotNo) =>
        _balanceLocks.GetOrAdd($"{tenantId}:{warehouseId}:{productId}:{lotNo}", _ => new SemaphoreSlim(1, 1));

    private static string NormalizeLot(string? lotNo) => string.IsNullOrWhiteSpace(lotNo) ? string.Empty : lotNo.Trim().ToUpperInvariant();

    private static string? ValidateTracking(ItemTrackingRequirement req, decimal qty, string? lotNo, DateOnly? expiryDate, string? serialNo) =>
        req switch
        {
            ItemTrackingRequirement.Lot when string.IsNullOrWhiteSpace(lotNo) => "Lot number is required for Lot-tracked items.",
            ItemTrackingRequirement.LotAndExpiry when string.IsNullOrWhiteSpace(lotNo) || !expiryDate.HasValue => "Lot number and expiry date are required for LotAndExpiry items.",
            ItemTrackingRequirement.Serial when string.IsNullOrWhiteSpace(serialNo) || qty != 1m => "Serial-tracked items require a serial number and quantity = 1.",
            _ => null
        };
}
