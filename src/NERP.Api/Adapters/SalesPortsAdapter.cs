using NERP.Domain.Shared;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;

namespace NERP.Api.Adapters;

/// <summary>
/// Composition-root adapters bridging Sales ports to MasterData and Inventory
/// without any compile-time dependency between domain modules.
/// </summary>
public sealed class SalesPricingCreditPortAdapter(MasterDataService masterData) : ISalesPricingCreditPort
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

        return Result<CustomerCreditProfile>.Success(new CustomerCreditProfile(customer.CreditLimit.Amount, 0m, customer.CreditLimit.CurrencyCode));
    }
}

public sealed class SalesInventoryPortAdapter(InventoryService inventory) : ISalesInventoryPort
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
        var res = await inventory.PostIssueAsync(new StockIssueCommand(
            tenantId, warehouseId, productId, qty, currencyCode,
            CostingMethod.MovingWeightedAverage, ItemTrackingRequirement.None,
            lotNo, null, null, "DELIVERY_ORDER", sourceDocId, idempotencyKey, correlationId, actor), ct);
        return res.IsSuccess ? Result<Guid>.Success(res.Value!.Id) : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }

    public async Task<Result<Guid>> PostSalesReturnAsync(Guid tenantId, Guid warehouseId, Guid productId, decimal qty, decimal unitCost, string currencyCode, ReturnCondition condition, string? lotNo, string sourceDocId, string reasonCode, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        if (condition == ReturnCondition.Damaged)
        {
            var adj = await inventory.PostAdjustmentAsync(new StockAdjustmentCommand(
                tenantId, warehouseId, productId, lotNo, qty, unitCost, currencyCode,
                StockBucket.Damaged, reasonCode, idempotencyKey, correlationId, actor), ct);
            return adj.IsSuccess ? Result<Guid>.Success(adj.Value!.Id) : Result<Guid>.Failure(adj.Error!.Code, adj.Error.Message);
        }

        var rcpt = await inventory.PostReceiptAsync(new StockReceiptCommand(
            tenantId, warehouseId, productId, qty, unitCost, currencyCode,
            CostingMethod.MovingWeightedAverage, ItemTrackingRequirement.None,
            lotNo, null, null, "SALES_RETURN", sourceDocId, idempotencyKey, correlationId, actor), ct);
        return rcpt.IsSuccess ? Result<Guid>.Success(rcpt.Value!.Id) : Result<Guid>.Failure(rcpt.Error!.Code, rcpt.Error.Message);
    }
}
