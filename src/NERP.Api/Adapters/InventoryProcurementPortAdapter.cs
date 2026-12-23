using NERP.Domain.Shared;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.Procurement.Application;

namespace NERP.Api.Adapters;

/// <summary>
/// Composition-root adapter bridging Procurement's IInventoryProcurementPort to InventoryService
/// without introducing any compile-time dependency between NERP.Modules.Procurement and NERP.Modules.Inventory.
/// </summary>
public sealed class InventoryProcurementPortAdapter(InventoryService inventoryService) : IInventoryProcurementPort
{
    public async Task<Result<Guid>> PostStockReceiptAsync(
        Guid tenantId,
        Guid warehouseId,
        Guid productId,
        decimal qty,
        decimal unitCost,
        string currencyCode,
        string? lotNo,
        string sourceDocType,
        string sourceDocId,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        var res = await inventoryService.PostReceiptAsync(new StockReceiptCommand(
            tenantId, warehouseId, productId, qty, unitCost, currencyCode,
            CostingMethod.MovingWeightedAverage, ItemTrackingRequirement.None,
            lotNo, null, null, sourceDocType, sourceDocId, idempotencyKey, correlationId, actor), ct);

        return res.IsSuccess
            ? Result<Guid>.Success(res.Value!.Id)
            : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<Guid>> PostStockReturnIssueAsync(
        Guid tenantId,
        Guid warehouseId,
        Guid productId,
        decimal qty,
        string currencyCode,
        string? lotNo,
        string sourceDocType,
        string sourceDocId,
        string reasonCode,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        var res = await inventoryService.PostIssueAsync(new StockIssueCommand(
            tenantId, warehouseId, productId, qty, currencyCode,
            CostingMethod.MovingWeightedAverage, ItemTrackingRequirement.None,
            lotNo, null, null, sourceDocType, sourceDocId, idempotencyKey, correlationId, actor,
            AllowNegativeOverride: false, ReasonCode: reasonCode), ct);

        return res.IsSuccess
            ? Result<Guid>.Success(res.Value!.Id)
            : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }
}
