using NERP.Domain.Shared;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Procurement.Application;

namespace NERP.Api.Adapters;

/// <summary>
/// Composition-root adapter bridging Procurement's IInventoryProcurementPort to InventoryService
/// and MasterDataService (for product tracking requirements) without introducing any compile-time
/// dependency between domain modules (BUG-P0-22, BUG-P0-17).
/// </summary>
public sealed class InventoryProcurementPortAdapter(
    InventoryService inventoryService,
    MasterDataService masterDataService) : IInventoryProcurementPort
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
        var tracking = await ResolveTrackingRequirementAsync(tenantId, productId, ct);
        var res = await inventoryService.PostReceiptAsync(new StockReceiptCommand(
            tenantId, warehouseId, productId, qty, unitCost, currencyCode,
            CostingMethod.MovingWeightedAverage, tracking,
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
        var tracking = await ResolveTrackingRequirementAsync(tenantId, productId, ct);
        var res = await inventoryService.PostIssueAsync(new StockIssueCommand(
            tenantId, warehouseId, productId, qty, currencyCode,
            CostingMethod.MovingWeightedAverage, tracking,
            lotNo, null, null, sourceDocType, sourceDocId, idempotencyKey, correlationId, actor,
            AllowNegativeOverride: false, ReasonCode: reasonCode), ct);

        return res.IsSuccess
            ? Result<Guid>.Success(res.Value!.Id)
            : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<Guid>> ReverseStockEntryAsync(
        Guid tenantId,
        Guid ledgerEntryId,
        string reasonCode,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        var res = await inventoryService.ReverseEntryAsync(tenantId, ledgerEntryId, reasonCode, idempotencyKey, correlationId, actor, ct);
        return res.IsSuccess
            ? Result<Guid>.Success(res.Value!.Id)
            : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }

    private async Task<ItemTrackingRequirement> ResolveTrackingRequirementAsync(Guid tenantId, Guid productId, CancellationToken ct)
    {
        var product = await masterDataService.GetProductByIdAsync(tenantId, productId, ct);
        return product?.TrackingMode switch
        {
            ProductTrackingMode.Lot => ItemTrackingRequirement.Lot,
            ProductTrackingMode.Serial => ItemTrackingRequirement.Serial,
            ProductTrackingMode.LotAndExpiry => ItemTrackingRequirement.LotAndExpiry,
            _ => ItemTrackingRequirement.None
        };
    }
}
