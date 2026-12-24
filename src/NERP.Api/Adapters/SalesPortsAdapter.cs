using NERP.Domain.Shared;
using NERP.Modules.Finance.Application;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;

namespace NERP.Api.Adapters;

/// <summary>
/// Composition-root adapters bridging Sales ports to MasterData, Finance (real AR exposure),
/// and Inventory (real COGS return valuation & product tracking) without any compile-time
/// dependency between domain modules (BUG-P0-13, BUG-P0-15, BUG-P0-22, BUG-P0-17).
/// </summary>
public sealed class SalesPricingCreditPortAdapter(
    MasterDataService masterData,
    FinanceService finance) : ISalesPricingCreditPort
{
    public async Task<Result<AuthoritativePriceResult>> ResolveEffectivePriceAsync(Guid tenantId, Guid priceListId, Guid productId, DateTimeOffset asOfUtc, CancellationToken ct = default)
    {
        var res = await masterData.ResolveEffectivePriceAsync(tenantId, priceListId, productId, asOfUtc, ct);
        return res.IsSuccess && res.Value is not null
            ? Result<AuthoritativePriceResult>.Success(new AuthoritativePriceResult(res.Value.UnitPrice.Amount, res.Value.UnitPrice.CurrencyCode))
            : Result<AuthoritativePriceResult>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<CustomerCreditProfile>> GetCustomerCreditProfileAsync(Guid tenantId, Guid customerId, CancellationToken ct = default)
    {
        var customers = await masterData.ListCustomersAsync(tenantId, ct);
        var customer = customers.FirstOrDefault(c => c.Id == customerId);
        if (customer is null)
        {
            return Result<CustomerCreditProfile>.Failure("SALES_CUSTOMER_NOT_FOUND", "Customer not found in tenant scope.");
        }

        if (!customer.IsActive)
        {
            return Result<CustomerCreditProfile>.Failure("SALES_CUSTOMER_INACTIVE", $"Customer '{customer.Code}' is inactive and cannot place orders.");
        }

        // BUG-P0-13: Query live unpaid AR exposure from Finance subledger instead of hardcoded 0m
        var arExposure = await finance.GetCustomerOpenArExposureAsync(tenantId, customerId, customer.CreditLimit.CurrencyCode, ct);
        return Result<CustomerCreditProfile>.Success(new CustomerCreditProfile(customer.CreditLimit.Amount, arExposure, customer.CreditLimit.CurrencyCode));
    }
}

public sealed class SalesInventoryPortAdapter(
    InventoryService inventory,
    MasterDataService masterData) : ISalesInventoryPort
{
    public async Task<Result<bool>> ReserveStockAsync(Guid tenantId, Guid warehouseId, Guid productId, string? lotNo, decimal qty, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        var res = await inventory.ReserveStockAsync(new StockReservationCommand(tenantId, warehouseId, productId, lotNo, qty, idempotencyKey, correlationId, actor), ct);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<bool>> ReleaseReservationAsync(Guid tenantId, Guid warehouseId, Guid productId, string? lotNo, decimal qty, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        var res = await inventory.ReleaseReservationAsync(new StockReservationCommand(tenantId, warehouseId, productId, lotNo, qty, idempotencyKey, correlationId, actor), ct);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<Guid>> PostDeliveryIssueAsync(Guid tenantId, Guid warehouseId, Guid productId, decimal qty, string currencyCode, string? lotNo, string sourceDocId, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        var tracking = await ResolveTrackingRequirementAsync(tenantId, productId, ct);
        var res = await inventory.PostIssueAsync(new StockIssueCommand(
            tenantId, warehouseId, productId, qty, currencyCode,
            CostingMethod.MovingWeightedAverage, tracking,
            lotNo, null, null, "DELIVERY_ORDER", sourceDocId, idempotencyKey, correlationId, actor), ct);
        return res.IsSuccess ? Result<Guid>.Success(res.Value!.Id) : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<Guid>> PostSalesReturnAsync(Guid tenantId, Guid warehouseId, Guid productId, decimal qty, decimal unitCost, string currencyCode, ReturnCondition condition, string? lotNo, string sourceDocId, string reasonCode, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        // BUG-P0-15: Restock inventory strictly at COGS (current inventory unit cost), never customer selling price!
        var cogs = await inventory.GetCurrentUnitCostAsync(tenantId, warehouseId, productId, lotNo, ct);
        var valuationUnitCost = cogs?.UnitCost ?? unitCost;
        var valuationCurrency = cogs?.CurrencyCode ?? currencyCode;
        var tracking = await ResolveTrackingRequirementAsync(tenantId, productId, ct);

        if (condition == ReturnCondition.Damaged)
        {
            var adj = await inventory.PostAdjustmentAsync(new StockAdjustmentCommand(
                tenantId, warehouseId, productId, lotNo, qty, valuationUnitCost, valuationCurrency,
                StockBucket.Damaged, reasonCode, idempotencyKey, correlationId, actor), ct);
            return adj.IsSuccess ? Result<Guid>.Success(adj.Value!.Id) : Result<Guid>.Failure(adj.Error!.Code, adj.Error.Message);
        }

        var rcpt = await inventory.PostReceiptAsync(new StockReceiptCommand(
            tenantId, warehouseId, productId, qty, valuationUnitCost, valuationCurrency,
            CostingMethod.MovingWeightedAverage, tracking,
            lotNo, null, null, "SALES_RETURN", sourceDocId, idempotencyKey, correlationId, actor), ct);
        return rcpt.IsSuccess ? Result<Guid>.Success(rcpt.Value!.Id) : Result<Guid>.Failure(rcpt.Error!.Code, rcpt.Error.Message);
    }

    public async Task<Result<Guid>> ReverseStockEntryAsync(Guid tenantId, Guid ledgerEntryId, string reasonCode, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        var res = await inventory.ReverseEntryAsync(tenantId, ledgerEntryId, reasonCode, idempotencyKey, correlationId, actor, ct);
        return res.IsSuccess ? Result<Guid>.Success(res.Value!.Id) : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }

    private async Task<ItemTrackingRequirement> ResolveTrackingRequirementAsync(Guid tenantId, Guid productId, CancellationToken ct)
    {
        var product = await masterData.GetProductByIdAsync(tenantId, productId, ct);
        return product?.TrackingMode switch
        {
            ProductTrackingMode.Lot => ItemTrackingRequirement.Lot,
            ProductTrackingMode.Serial => ItemTrackingRequirement.Serial,
            ProductTrackingMode.LotAndExpiry => ItemTrackingRequirement.LotAndExpiry,
            _ => ItemTrackingRequirement.None
        };
    }
}
