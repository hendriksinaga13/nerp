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
    private const int ReservationCacheMaxEntries = 4096;
    private readonly SemaphoreSlim[] _balanceStripes = Enumerable.Range(0, 256).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly ConcurrentDictionary<string, StockBalance> _reservationIdempotency = new();
    private readonly ConcurrentQueue<string> _reservationIdempotencyOrder = new();

    public async Task<Result<StockLedgerEntry>> PostReceiptAsync(StockReceiptCommand cmd, CancellationToken ct = default)
    {
        if (cmd.TenantId == Guid.Empty || cmd.WarehouseId == Guid.Empty || cmd.ProductId == Guid.Empty)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_REFERENCE", "TenantId, WarehouseId, and ProductId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockLedgerEntry>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for stock mutations.");
        }

        if (cmd.Qty <= 0m || cmd.UnitCost < 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_QUANTITY", "Receipt quantity must be > 0 and unit cost >= 0.");
        }

        if (!TryNormalizeCurrencyCode(cmd.CurrencyCode, out var currency))
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var trackingErr = ValidateTracking(cmd.TrackingRequirement, cmd.Qty, cmd.LotNo, cmd.ExpiryDate, cmd.SerialNo);
        if (trackingErr is not null)
        {
            return Result<StockLedgerEntry>.Failure("INV_TRACKING_VIOLATION", trackingErr);
        }

        var idemKey = IdempotencyKeyHelper.Derive(cmd.IdempotencyKey, string.Empty);
        var lot = NormalizeLot(cmd.LotNo);
        var normalizedSerial = string.IsNullOrWhiteSpace(cmd.SerialNo) ? null : cmd.SerialNo.Trim().ToUpperInvariant();
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetLedgerEntryByIdempotencyAsync(cmd.TenantId, idemKey, StockMovementType.Receipt, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            var bal = await GetOrCreateBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, currency, ct);
            if (IsCurrencyMismatch(bal, currency))
            {
                return Result<StockLedgerEntry>.Failure("INV_CURRENCY_MISMATCH",
                    $"Currency mismatch: balance uses {bal.CurrencyCode}, incoming receipt uses {currency}.");
            }

            // BUG-P2-04: Reject conflicting expiry date on an active existing lot (Lot or LotAndExpiry)
            if (bal.ExpiryDate.HasValue && cmd.ExpiryDate.HasValue
                && bal.ExpiryDate.Value != cmd.ExpiryDate.Value
                && bal.OnHandQty > 0m)
            {
                return Result<StockLedgerEntry>.Failure("INV_EXPIRY_CONFLICT",
                    $"Lot '{lot}' already carries active stock with expiry {bal.ExpiryDate.Value:yyyy-MM-dd}; cannot overwrite with {cmd.ExpiryDate.Value:yyyy-MM-dd}.");
            }

            // BUG-P2-04: Reject duplicate active serial number in same warehouse
            if (cmd.TrackingRequirement == ItemTrackingRequirement.Serial && normalizedSerial is not null)
            {
                var priorEntries = await repository.ListLedgerEntriesAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, ct);
                var netSerialQty = priorEntries
                    .Where(e => string.Equals(e.SerialNo, normalizedSerial, StringComparison.OrdinalIgnoreCase))
                    .Sum(e => e.QtyDelta);
                if (netSerialQty > 0m)
                {
                    return Result<StockLedgerEntry>.Failure("INV_DUPLICATE_SERIAL",
                        $"Serial number '{normalizedSerial}' is already active on hand in this warehouse.");
                }
            }

            var totalCost = Math.Round(cmd.Qty * cmd.UnitCost, 4, MidpointRounding.AwayFromZero);
            var newOnHand = bal.OnHandQty + cmd.Qty;
            // BUG-P1-21: Recovering from negative stock must value net positive units at incoming unit cost, not inflated totalCost / newOnHand.
            var newAvgCost = ComputeMovingWeightedAverage(bal.OnHandQty, bal.AvgUnitCost, cmd.Qty, cmd.UnitCost);

            var entry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, normalizedSerial,
                StockMovementType.Receipt, StockBucket.OnHand, cmd.Qty, cmd.UnitCost, totalCost, currency, cmd.CostingMethod,
                cmd.SourceDocType ?? "GOODS_RECEIPT", cmd.SourceDocId ?? "MANUAL", null, null, idemKey, cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(entry, ct);
            await repository.AddFifoLayerAsync(new FifoCostLayer(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, entry.Id, cmd.Qty, cmd.Qty, cmd.UnitCost, currency, clock.UtcNow), ct);

            await repository.SaveBalanceAsync(bal with
            {
                OnHandQty = newOnHand,
                AvgUnitCost = newAvgCost,
                CurrencyCode = currency,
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
        if (cmd.TenantId == Guid.Empty || cmd.WarehouseId == Guid.Empty || cmd.ProductId == Guid.Empty)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_REFERENCE", "TenantId, WarehouseId, and ProductId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockLedgerEntry>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for stock mutations.");
        }

        if (cmd.Qty <= 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_QUANTITY", "Issue quantity must be > 0.");
        }

        if (!TryNormalizeCurrencyCode(cmd.CurrencyCode, out var currency))
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var trackingErr = ValidateTracking(cmd.TrackingRequirement, cmd.Qty, cmd.LotNo, cmd.ExpiryDate, cmd.SerialNo);
        if (trackingErr is not null)
        {
            return Result<StockLedgerEntry>.Failure("INV_TRACKING_VIOLATION", trackingErr);
        }

        var idemKey = IdempotencyKeyHelper.Derive(cmd.IdempotencyKey, string.Empty);
        var lot = NormalizeLot(cmd.LotNo);
        var normalizedSerial = string.IsNullOrWhiteSpace(cmd.SerialNo) ? null : cmd.SerialNo.Trim().ToUpperInvariant();
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetLedgerEntryByIdempotencyAsync(cmd.TenantId, idemKey, StockMovementType.Issue, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            var bal = await GetOrCreateBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate, currency, ct);
            if (IsCurrencyMismatch(bal, currency))
            {
                return Result<StockLedgerEntry>.Failure("INV_CURRENCY_MISMATCH",
                    $"Currency mismatch: balance uses {bal.CurrencyCode}, issue requested in {currency}.");
            }

            // BUG-P2-04: Serial-tracked issues must reference an active on-hand serial number unless explicit negative override
            if (cmd.TrackingRequirement == ItemTrackingRequirement.Serial && normalizedSerial is not null && !cmd.AllowNegativeOverride)
            {
                var priorEntries = await repository.ListLedgerEntriesAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, ct);
                var netSerialQty = priorEntries
                    .Where(e => string.Equals(e.SerialNo, normalizedSerial, StringComparison.OrdinalIgnoreCase))
                    .Sum(e => e.QtyDelta);
                if (netSerialQty < 1m)
                {
                    return Result<StockLedgerEntry>.Failure("INV_SERIAL_NOT_AVAILABLE",
                        $"Serial number '{normalizedSerial}' is not available on hand in this warehouse.");
                }
            }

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
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, cmd.ExpiryDate ?? bal.ExpiryDate, normalizedSerial,
                StockMovementType.Issue, StockBucket.OnHand, -cmd.Qty, effectiveUnitCost, -totalCost, bal.CurrencyCode, cmd.CostingMethod,
                cmd.SourceDocType ?? "DELIVERY_ISSUE", cmd.SourceDocId ?? "MANUAL", null, cmd.ReasonCode?.Trim(), idemKey, cmd.CorrelationId, cmd.Actor, clock.UtcNow);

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
        if (cmd.TenantId == Guid.Empty || cmd.WarehouseId == Guid.Empty || cmd.ProductId == Guid.Empty)
        {
            return Result<StockBalance>.Failure("INV_INVALID_REFERENCE", "TenantId, WarehouseId, and ProductId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockBalance>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        }

        if (cmd.Qty <= 0m)
        {
            return Result<StockBalance>.Failure("INV_INVALID_QUANTITY", "Reservation quantity must be > 0.");
        }

        var idemKey = IdempotencyKeyHelper.Derive($"{cmd.TenantId:N}:RESERVE", cmd.IdempotencyKey);
        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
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
            CacheReservationResult(idemKey, updated);
            return Result<StockBalance>.Success(updated);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockBalance>> ReleaseReservationAsync(StockReservationCommand cmd, CancellationToken ct = default)
    {
        if (cmd.TenantId == Guid.Empty || cmd.WarehouseId == Guid.Empty || cmd.ProductId == Guid.Empty)
        {
            return Result<StockBalance>.Failure("INV_INVALID_REFERENCE", "TenantId, WarehouseId, and ProductId must be non-empty GUIDs.");
        }

        if (cmd.Qty <= 0m)
        {
            return Result<StockBalance>.Failure("INV_INVALID_QUANTITY", "Release quantity must be > 0.");
        }

        var hasIdem = !string.IsNullOrWhiteSpace(cmd.IdempotencyKey);
        var idemKey = hasIdem ? IdempotencyKeyHelper.Derive($"{cmd.TenantId:N}:RELEASE", cmd.IdempotencyKey) : null;
        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            if (idemKey is not null && _reservationIdempotency.TryGetValue(idemKey, out var cached))
            {
                return Result<StockBalance>.Success(cached);
            }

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
            if (idemKey is not null)
            {
                CacheReservationResult(idemKey, updated);
            }
            return Result<StockBalance>.Success(updated);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<StockTransferRecord>> IssueTransferAsync(TransferIssueCommand cmd, CancellationToken ct = default)
    {
        if (cmd.TenantId == Guid.Empty || cmd.SourceWarehouseId == Guid.Empty || cmd.DestinationWarehouseId == Guid.Empty || cmd.ProductId == Guid.Empty)
        {
            return Result<StockTransferRecord>.Failure("INV_INVALID_REFERENCE", "TenantId, warehouse IDs, and ProductId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockTransferRecord>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        }

        if (cmd.SourceWarehouseId == cmd.DestinationWarehouseId || cmd.Qty <= 0m)
        {
            return Result<StockTransferRecord>.Failure("INV_INVALID_TRANSFER", "Source and destination warehouses must differ and qty must be > 0.");
        }

        var idemKey = IdempotencyKeyHelper.Derive(cmd.IdempotencyKey, string.Empty);
        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.SourceWarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var existingTransfer = await repository.GetTransferByIdempotencyAsync(cmd.TenantId, idemKey, ct);
            if (existingTransfer is not null)
            {
                return Result<StockTransferRecord>.Success(existingTransfer);
            }

            var srcBal = await repository.GetBalanceAsync(cmd.TenantId, cmd.SourceWarehouseId, cmd.ProductId, lot, ct);
            if (srcBal is null || srcBal.AvailableQty < cmd.Qty)
            {
                return Result<StockTransferRecord>.Failure("INV_INSUFFICIENT_STOCK", "Insufficient available stock in source warehouse for transfer.");
            }

            var currency = string.IsNullOrWhiteSpace(cmd.CurrencyCode) ? srcBal.CurrencyCode : cmd.CurrencyCode.Trim().ToUpperInvariant();
            if (!TryNormalizeCurrencyCode(currency, out currency))
            {
                return Result<StockTransferRecord>.Failure("INV_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
            }

            if (IsCurrencyMismatch(srcBal, currency))
            {
                return Result<StockTransferRecord>.Failure("INV_CURRENCY_MISMATCH",
                    $"Transfer currency {currency} does not match source warehouse currency {srcBal.CurrencyCode}.");
            }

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
                "STOCK_TRANSFER", transfer.Id.ToString(), null, null, idemKey, cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(outEntry, ct);
            await repository.SaveBalanceAsync(srcBal with
            {
                OnHandQty = srcBal.OnHandQty - cmd.Qty,
                InTransitQty = srcBal.InTransitQty + cmd.Qty,
                Version = srcBal.Version + 1,
                UpdatedAtUtc = clock.UtcNow
            }, ct);
            await repository.SaveTransferAsync(transfer, idemKey, ct);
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
        if (cmd.TenantId == Guid.Empty || cmd.TransferId == Guid.Empty)
        {
            return Result<StockTransferRecord>.Failure("INV_INVALID_REFERENCE", "TenantId and TransferId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            return Result<StockTransferRecord>.Failure("INV_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        }

        var initial = await repository.GetTransferByIdAsync(cmd.TenantId, cmd.TransferId, ct);
        if (initial is null)
        {
            return Result<StockTransferRecord>.Failure("INV_TRANSFER_NOT_FOUND", "Transfer not found in tenant scope.");
        }

        // Acquire source & destination stripes in ascending index order (deadlock-free + zero memory leak, BUG-P0-20 & BUG-P2-07)
        var srcStripe = StripeIndex(LockKey(cmd.TenantId, initial.SourceWarehouseId, initial.ProductId, initial.LotNo));
        var dstStripe = StripeIndex(LockKey(cmd.TenantId, initial.DestinationWarehouseId, initial.ProductId, initial.LotNo));
        var firstIdx = Math.Min(srcStripe, dstStripe);
        var secondIdx = Math.Max(srcStripe, dstStripe);
        var firstSem = _balanceStripes[firstIdx];
        var secondSem = firstIdx == secondIdx ? null : _balanceStripes[secondIdx];

        await firstSem.WaitAsync(ct);
        if (secondSem is not null) await secondSem.WaitAsync(ct);
        try
        {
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

            var idemKey = IdempotencyKeyHelper.Derive(cmd.IdempotencyKey, string.Empty);
            var srcBal = await repository.GetBalanceAsync(cmd.TenantId, transfer.SourceWarehouseId, transfer.ProductId, transfer.LotNo, ct);
            var destBal = cmd.ReceivedQty > 0m
                ? await GetOrCreateBalanceAsync(cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, srcBal?.ExpiryDate, transfer.CurrencyCode, ct)
                : null;

            if (destBal is not null && IsCurrencyMismatch(destBal, transfer.CurrencyCode))
            {
                return Result<StockTransferRecord>.Failure("INV_CURRENCY_MISMATCH",
                    $"Destination warehouse currency {destBal.CurrencyCode} does not match transfer currency {transfer.CurrencyCode}.");
            }

            // Preserve original costing method & expiry date from source TransferOut entry (BUG-P1-26)
            var srcEntries = await repository.ListLedgerEntriesAsync(cmd.TenantId, transfer.SourceWarehouseId, transfer.ProductId, ct);
            var outLedger = srcEntries.FirstOrDefault(e => e.MovementType == StockMovementType.TransferOut && e.SourceDocId == transfer.Id.ToString());
            var costingMethod = outLedger?.CostingMethod ?? CostingMethod.MovingWeightedAverage;
            var expiryDate = outLedger?.ExpiryDate ?? srcBal?.ExpiryDate;

            // Clear InTransit on source warehouse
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
            if (cmd.ReceivedQty > 0m && destBal is not null)
            {
                var recvCost = Math.Round(cmd.ReceivedQty * transfer.UnitCost, 4, MidpointRounding.AwayFromZero);
                var newOnHand = destBal.OnHandQty + cmd.ReceivedQty;
                var newAvg = ComputeMovingWeightedAverage(destBal.OnHandQty, destBal.AvgUnitCost, cmd.ReceivedQty, transfer.UnitCost);

                var inEntry = new StockLedgerEntry(
                    Guid.NewGuid(), cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, expiryDate, null,
                    StockMovementType.TransferIn, StockBucket.OnHand, cmd.ReceivedQty, transfer.UnitCost, recvCost, transfer.CurrencyCode, costingMethod,
                    "STOCK_TRANSFER", transfer.Id.ToString(), null, null, idemKey, cmd.CorrelationId, cmd.Actor, clock.UtcNow);

                await repository.AppendLedgerEntryAsync(inEntry, ct);
                await repository.AddFifoLayerAsync(new FifoCostLayer(
                    Guid.NewGuid(), cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, inEntry.Id, cmd.ReceivedQty, cmd.ReceivedQty, transfer.UnitCost, transfer.CurrencyCode, clock.UtcNow), ct);
                await repository.SaveBalanceAsync(destBal with
                {
                    OnHandQty = newOnHand,
                    AvgUnitCost = newAvg,
                    ExpiryDate = expiryDate ?? destBal.ExpiryDate,
                    Version = destBal.Version + 1,
                    UpdatedAtUtc = clock.UtcNow
                }, ct);
                await EmitStockOutboxAsync(inEntry, ct);
            }

            if (shortageQty > 0m)
            {
                var shortageCost = Math.Round(shortageQty * transfer.UnitCost, 4, MidpointRounding.AwayFromZero);
                var shortageEntry = new StockLedgerEntry(
                    Guid.NewGuid(), cmd.TenantId, transfer.DestinationWarehouseId, transfer.ProductId, transfer.LotNo, expiryDate, null,
                    StockMovementType.TransferShortage, StockBucket.InTransit, -shortageQty, transfer.UnitCost, -shortageCost, transfer.CurrencyCode, costingMethod,
                    "STOCK_TRANSFER_SHORTAGE", transfer.Id.ToString(), null, cmd.ShortageReason?.Trim(), IdempotencyKeyHelper.Derive(idemKey, "shortage"), cmd.CorrelationId, cmd.Actor, clock.UtcNow);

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
        finally
        {
            secondSem?.Release();
            firstSem.Release();
        }
    }

    public async Task<Result<StockLedgerEntry>> PostAdjustmentAsync(StockAdjustmentCommand cmd, CancellationToken ct = default)
    {
        if (cmd.TenantId == Guid.Empty || cmd.WarehouseId == Guid.Empty || cmd.ProductId == Guid.Empty)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_REFERENCE", "TenantId, WarehouseId, and ProductId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(cmd.IdempotencyKey) || string.IsNullOrWhiteSpace(cmd.ReasonCode) || cmd.QtyDelta == 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_ADJUSTMENT", "Idempotency-Key, reasonCode, and non-zero qtyDelta are required.");
        }

        if (cmd.UnitCost < 0m)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_UNIT_COST", "Unit cost cannot be negative.");
        }

        if (cmd.Bucket is not (StockBucket.OnHand or StockBucket.Damaged))
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_BUCKET", "Direct stock adjustments are only permitted on OnHand or Damaged buckets.");
        }

        if (!TryNormalizeCurrencyCode(cmd.CurrencyCode, out var currency))
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var idemKey = IdempotencyKeyHelper.Derive(cmd.IdempotencyKey, string.Empty);
        var lot = NormalizeLot(cmd.LotNo);
        var sem = GetLock(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot);
        await sem.WaitAsync(ct);
        try
        {
            var movType = cmd.Bucket == StockBucket.Damaged
                ? StockMovementType.Damage
                : (cmd.QtyDelta > 0m ? StockMovementType.AdjustmentIn : StockMovementType.AdjustmentOut);

            var existing = await repository.GetLedgerEntryByIdempotencyAsync(cmd.TenantId, idemKey, movType, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            var bal = await GetOrCreateBalanceAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, null, currency, ct);
            if (IsCurrencyMismatch(bal, currency))
            {
                return Result<StockLedgerEntry>.Failure("INV_CURRENCY_MISMATCH",
                    $"Currency mismatch: balance uses {bal.CurrencyCode}, adjustment uses {currency}.");
            }

            // BUG-P0-21: Prevent negative stock or dropping OnHand below ReservedQty via adjustments
            if (cmd.Bucket == StockBucket.OnHand && cmd.QtyDelta < 0m && bal.AvailableQty + cmd.QtyDelta < 0m)
            {
                return Result<StockLedgerEntry>.Failure("INV_INSUFFICIENT_STOCK",
                    $"Adjustment out ({cmd.QtyDelta}) exceeds available unreserved stock ({bal.AvailableQty}).");
            }

            if (cmd.Bucket == StockBucket.Damaged && cmd.QtyDelta < 0m && bal.DamagedQty + cmd.QtyDelta < 0m)
            {
                return Result<StockLedgerEntry>.Failure("INV_INSUFFICIENT_DAMAGED_STOCK",
                    $"Damaged stock adjustment ({cmd.QtyDelta}) exceeds current damaged qty ({bal.DamagedQty}).");
            }

            var unitCost = cmd.UnitCost > 0m ? cmd.UnitCost : bal.AvgUnitCost;
            var totalCost = Math.Round(cmd.QtyDelta * unitCost, 4, MidpointRounding.AwayFromZero);

            var entry = new StockLedgerEntry(
                Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, bal.ExpiryDate, null,
                movType, cmd.Bucket, cmd.QtyDelta, unitCost, totalCost, bal.CurrencyCode, CostingMethod.MovingWeightedAverage,
                "STOCK_ADJUSTMENT", idemKey, null, cmd.ReasonCode.Trim(), idemKey, cmd.CorrelationId, cmd.Actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(entry, ct);

            StockBalance updated;
            if (cmd.Bucket == StockBucket.Damaged)
            {
                updated = bal with
                {
                    DamagedQty = bal.DamagedQty + cmd.QtyDelta,
                    Version = bal.Version + 1,
                    UpdatedAtUtc = clock.UtcNow
                };
            }
            else
            {
                var newAvg = cmd.QtyDelta > 0m
                    ? ComputeMovingWeightedAverage(bal.OnHandQty, bal.AvgUnitCost, cmd.QtyDelta, unitCost)
                    : bal.AvgUnitCost;
                if (cmd.QtyDelta > 0m)
                {
                    await repository.AddFifoLayerAsync(new FifoCostLayer(
                        Guid.NewGuid(), cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, entry.Id, cmd.QtyDelta, cmd.QtyDelta, unitCost, bal.CurrencyCode, clock.UtcNow), ct);
                }
                else
                {
                    await ConsumeFifoLayersAsync(cmd.TenantId, cmd.WarehouseId, cmd.ProductId, lot, -cmd.QtyDelta, unitCost, ct);
                }

                updated = bal with
                {
                    OnHandQty = bal.OnHandQty + cmd.QtyDelta,
                    AvgUnitCost = newAvg,
                    Version = bal.Version + 1,
                    UpdatedAtUtc = clock.UtcNow
                };
            }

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
        if (tenantId == Guid.Empty || entryId == Guid.Empty)
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_REFERENCE", "TenantId and EntryId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey) || string.IsNullOrWhiteSpace(reasonCode))
        {
            return Result<StockLedgerEntry>.Failure("INV_INVALID_REVERSAL", "Idempotency-Key and reasonCode are required.");
        }

        var idemKey = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var original = await repository.GetLedgerEntryByIdAsync(tenantId, entryId, ct);
        if (original is null)
        {
            return Result<StockLedgerEntry>.Failure("INV_ENTRY_NOT_FOUND", "Ledger entry not found in tenant scope.");
        }

        // BUG-P0-21: Cannot reverse a reversal or unsupported bucket
        if (original.MovementType == StockMovementType.Reversal)
        {
            return Result<StockLedgerEntry>.Failure("INV_CANNOT_REVERSE_REVERSAL", "A reversal entry cannot be reversed again.");
        }

        if (original.Bucket is not (StockBucket.OnHand or StockBucket.Damaged))
        {
            return Result<StockLedgerEntry>.Failure("INV_UNSUPPORTED_REVERSAL_BUCKET", $"Bucket '{original.Bucket}' cannot be reversed directly.");
        }

        var sem = GetLock(tenantId, original.WarehouseId, original.ProductId, original.LotNo);
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetLedgerEntryByIdempotencyAsync(tenantId, idemKey, StockMovementType.Reversal, ct);
            if (existing is not null)
            {
                return Result<StockLedgerEntry>.Success(existing);
            }

            // BUG-P0-21: Prevent double-reversal of the same original ledger entry under different idempotency keys
            var entries = await repository.ListLedgerEntriesAsync(tenantId, original.WarehouseId, original.ProductId, ct);
            if (entries.Any(e => e.ReversesEntryId == original.Id))
            {
                return Result<StockLedgerEntry>.Failure("INV_ALREADY_REVERSED", $"Ledger entry {original.Id} has already been reversed.");
            }

            var bal = await GetOrCreateBalanceAsync(tenantId, original.WarehouseId, original.ProductId, original.LotNo, original.ExpiryDate, original.CurrencyCode, ct);
            var reverseDelta = -original.QtyDelta;

            if (original.Bucket == StockBucket.OnHand && reverseDelta < 0m && bal.AvailableQty + reverseDelta < 0m)
            {
                return Result<StockLedgerEntry>.Failure("INV_INSUFFICIENT_STOCK",
                    $"Cannot reverse receipt: reversing {reverseDelta} would breach available unreserved stock ({bal.AvailableQty}).");
            }

            if (original.Bucket == StockBucket.Damaged && reverseDelta < 0m && bal.DamagedQty + reverseDelta < 0m)
            {
                return Result<StockLedgerEntry>.Failure("INV_INSUFFICIENT_DAMAGED_STOCK",
                    $"Cannot reverse damaged entry: reversing {reverseDelta} exceeds current damaged stock ({bal.DamagedQty}).");
            }

            var reversal = new StockLedgerEntry(
                Guid.NewGuid(), tenantId, original.WarehouseId, original.ProductId, original.LotNo, original.ExpiryDate, original.SerialNo,
                StockMovementType.Reversal, original.Bucket, reverseDelta, original.UnitCost, -original.TotalCost, original.CurrencyCode,
                original.CostingMethod, "REVERSAL", original.Id.ToString(), original.Id, reasonCode.Trim(), idemKey, correlationId, actor, clock.UtcNow);

            await repository.AppendLedgerEntryAsync(reversal, ct);

            if (original.Bucket == StockBucket.OnHand)
            {
                if (reverseDelta > 0m)
                {
                    await repository.AddFifoLayerAsync(new FifoCostLayer(
                        Guid.NewGuid(), tenantId, original.WarehouseId, original.ProductId, original.LotNo, reversal.Id, reverseDelta, reverseDelta, original.UnitCost, original.CurrencyCode, clock.UtcNow), ct);
                }
                else if (reverseDelta < 0m)
                {
                    await ConsumeFifoLayersAsync(tenantId, original.WarehouseId, original.ProductId, original.LotNo, -reverseDelta, original.UnitCost, ct);
                }
            }

            var updated = original.Bucket switch
            {
                StockBucket.Damaged => bal with { DamagedQty = bal.DamagedQty + reverseDelta, Version = bal.Version + 1, UpdatedAtUtc = clock.UtcNow },
                StockBucket.OnHand => bal with { OnHandQty = bal.OnHandQty + reverseDelta, Version = bal.Version + 1, UpdatedAtUtc = clock.UtcNow },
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

    /// <summary>
    /// Resolves current inventory unit cost (COGS) for a warehouse/product/lot so sales returns restock at cost, never selling price (BUG-P0-15).
    /// </summary>
    public async Task<(decimal UnitCost, string CurrencyCode)?> GetCurrentUnitCostAsync(
        Guid tenantId, Guid warehouseId, Guid productId, string? lotNo, CancellationToken ct = default)
    {
        var lot = NormalizeLot(lotNo);
        var bal = await repository.GetBalanceAsync(tenantId, warehouseId, productId, lot, ct);
        if (bal is not null && bal.AvgUnitCost > 0m)
        {
            return (bal.AvgUnitCost, bal.CurrencyCode);
        }

        var entries = await repository.ListLedgerEntriesAsync(tenantId, warehouseId, productId, ct);
        var lastCosted = entries
            .Where(e => (string.IsNullOrEmpty(lot) || e.LotNo == lot) && e.UnitCost > 0m)
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.Id)
            .FirstOrDefault();
        if (lastCosted is not null)
        {
            return (lastCosted.UnitCost, lastCosted.CurrencyCode);
        }

        var anyBal = (await repository.ListBalancesAsync(tenantId, warehouseId, productId, ct)).FirstOrDefault(b => b.AvgUnitCost > 0m);
        return anyBal is not null ? (anyBal.AvgUnitCost, anyBal.CurrencyCode) : null;
    }

    public async Task<StockReconciliationReport> ReconcileAsync(Guid tenantId, Guid warehouseId, Guid productId, CancellationToken ct = default)
    {
        var entries = await repository.ListLedgerEntriesAsync(tenantId, warehouseId, productId, ct);
        var balances = await repository.ListBalancesAsync(tenantId, warehouseId, productId, ct);

        var ledgerOnHand = entries.Where(e => e.Bucket == StockBucket.OnHand).Sum(e => e.QtyDelta);
        var projOnHand = balances.Sum(b => b.OnHandQty);
        var ledgerDamaged = entries.Where(e => e.Bucket == StockBucket.Damaged).Sum(e => e.QtyDelta);
        var projDamaged = balances.Sum(b => b.DamagedQty);

        // BUG-P2-04: Reconcile per lot individually so opposing lot errors (+5 Lot A, -5 Lot B) never cancel out.
        var allLots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in entries) allLots.Add(NormalizeLot(e.LotNo));
        foreach (var b in balances) allLots.Add(NormalizeLot(b.LotNo));

        var allLotsMatch = true;
        foreach (var lot in allLots)
        {
            var lotLedgerOnHand = entries.Where(e => e.Bucket == StockBucket.OnHand && string.Equals(NormalizeLot(e.LotNo), lot, StringComparison.OrdinalIgnoreCase)).Sum(e => e.QtyDelta);
            var lotProjOnHand = balances.Where(b => string.Equals(NormalizeLot(b.LotNo), lot, StringComparison.OrdinalIgnoreCase)).Sum(b => b.OnHandQty);
            var lotLedgerDamaged = entries.Where(e => e.Bucket == StockBucket.Damaged && string.Equals(NormalizeLot(e.LotNo), lot, StringComparison.OrdinalIgnoreCase)).Sum(e => e.QtyDelta);
            var lotProjDamaged = balances.Where(b => string.Equals(NormalizeLot(b.LotNo), lot, StringComparison.OrdinalIgnoreCase)).Sum(b => b.DamagedQty);
            if (lotLedgerOnHand != lotProjOnHand || lotLedgerDamaged != lotProjDamaged)
            {
                allLotsMatch = false;
                break;
            }
        }

        return new StockReconciliationReport(
            tenantId, warehouseId, productId,
            ledgerOnHand, projOnHand, ledgerDamaged, projDamaged,
            allLotsMatch && ledgerOnHand == projOnHand && ledgerDamaged == projDamaged,
            clock.UtcNow);
    }

    public Task<IReadOnlyList<StockBalance>> ListBalancesAsync(Guid tenantId, Guid? warehouseId = null, Guid? productId = null, CancellationToken ct = default) =>
        repository.ListBalancesAsync(tenantId, warehouseId, productId, ct);

    public Task<IReadOnlyList<StockLedgerEntry>> ListLedgerAsync(Guid tenantId, Guid? warehouseId = null, Guid? productId = null, CancellationToken ct = default) =>
        repository.ListLedgerEntriesAsync(tenantId, warehouseId, productId, ct);

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        repository.ListOutboxMessagesAsync(tenantId, ct);

    private void CacheReservationResult(string key, StockBalance balance)
    {
        if (_reservationIdempotency.TryAdd(key, balance))
        {
            _reservationIdempotencyOrder.Enqueue(key);
            while (_reservationIdempotency.Count > ReservationCacheMaxEntries && _reservationIdempotencyOrder.TryDequeue(out var oldest))
            {
                _reservationIdempotency.TryRemove(oldest, out _);
            }
        }
        else
        {
            _reservationIdempotency[key] = balance;
        }
    }

    private async Task<(decimal TotalCost, decimal UnitCost)> ConsumeFifoLayersAsync(
        Guid tenantId, Guid warehouseId, Guid productId, string lotNo, decimal qtyToConsume, decimal fallbackUnitCost, CancellationToken ct)
    {
        var layers = await repository.ListOpenFifoLayersAsync(tenantId, warehouseId, productId, lotNo, ct);
        var remaining = qtyToConsume;
        var totalCost = 0m;

        foreach (var layer in layers.OrderBy(l => l.ReceivedAtUtc).ThenBy(l => l.Id))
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

    private static decimal ComputeMovingWeightedAverage(decimal existingOnHandQty, decimal existingAvgUnitCost, decimal incomingQty, decimal incomingUnitCost)
    {
        if (incomingQty <= 0m)
        {
            return existingAvgUnitCost;
        }

        if (existingOnHandQty <= 0m)
        {
            return incomingUnitCost;
        }

        var newOnHand = existingOnHandQty + incomingQty;
        var existingValue = existingOnHandQty * existingAvgUnitCost;
        var incomingValue = incomingQty * incomingUnitCost;
        return newOnHand > 0m
            ? Math.Round((existingValue + incomingValue) / newOnHand, 4, MidpointRounding.AwayFromZero)
            : incomingUnitCost;
    }

    private static bool IsCurrencyMismatch(StockBalance bal, string incomingCurrency)
    {
        var hasHistory = bal.Version > 0
                         || bal.OnHandQty != 0m
                         || bal.ReservedQty != 0m
                         || bal.InTransitQty != 0m
                         || bal.DamagedQty != 0m;
        return hasHistory && !string.Equals(bal.CurrencyCode, incomingCurrency, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryNormalizeCurrencyCode(string? currencyCode, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            normalized = "IDR";
            return true;
        }

        var trimmed = currencyCode.Trim().ToUpperInvariant();
        if (trimmed.Length == 3 && trimmed.All(char.IsAsciiLetter))
        {
            normalized = trimmed;
            return true;
        }

        normalized = string.Empty;
        return false;
    }

    private static string LockKey(Guid tenantId, Guid warehouseId, Guid productId, string lotNo) =>
        $"{tenantId}:{warehouseId}:{productId}:{lotNo}";

    private int StripeIndex(string key) =>
        (int)((uint)StringComparer.Ordinal.GetHashCode(key) % (uint)_balanceStripes.Length);

    private SemaphoreSlim GetLock(Guid tenantId, Guid warehouseId, Guid productId, string lotNo) =>
        _balanceStripes[StripeIndex(LockKey(tenantId, warehouseId, productId, lotNo))];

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
