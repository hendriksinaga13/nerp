using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Sales.Domain;

namespace NERP.Modules.Sales.Application;

public sealed record AuthoritativePriceResult(decimal UnitPrice, string CurrencyCode);
public sealed record CustomerCreditProfile(decimal CreditLimit, decimal CurrentArExposure, string CurrencyCode);

public interface ISalesPricingCreditPort
{
    Task<Result<AuthoritativePriceResult>> ResolveEffectivePriceAsync(Guid tenantId, Guid priceListId, Guid productId, DateTimeOffset asOfUtc, CancellationToken ct = default);
    Task<Result<CustomerCreditProfile>> GetCustomerCreditProfileAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
}

public interface ISalesInventoryPort
{
    Task<Result<bool>> ReserveStockAsync(Guid tenantId, Guid warehouseId, Guid productId, string? lotNo, decimal qty, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default);
    Task<Result<bool>> ReleaseReservationAsync(Guid tenantId, Guid warehouseId, Guid productId, string? lotNo, decimal qty, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default);
    Task<Result<Guid>> PostDeliveryIssueAsync(Guid tenantId, Guid warehouseId, Guid productId, decimal qty, string currencyCode, string? lotNo, string sourceDocId, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default);
    Task<Result<Guid>> PostSalesReturnAsync(Guid tenantId, Guid warehouseId, Guid productId, decimal qty, decimal unitCost, string currencyCode, ReturnCondition condition, string? lotNo, string sourceDocId, string reasonCode, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default);
    Task<Result<Guid>> ReverseStockEntryAsync(Guid tenantId, Guid ledgerEntryId, string reasonCode, string idempotencyKey, string correlationId, string actor, CancellationToken ct = default);
}

public interface ISalesRepository
{
    Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default);
    Task<SalesPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SavePolicyAsync(SalesPolicy policy, CancellationToken ct = default);

    Task SaveQuotationAsync(SalesQuotation quotation, CancellationToken ct = default);
    Task<SalesQuotation?> GetQuotationAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SalesQuotation>> ListQuotationsAsync(Guid tenantId, CancellationToken ct = default);

    Task SaveOrderAsync(SalesOrder order, CancellationToken ct = default);
    Task<SalesOrder?> GetOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default);
    Task<decimal> GetOpenSalesOrderExposureAsync(Guid tenantId, Guid customerId, Guid? excludeOrderId = null, CancellationToken ct = default);

    Task<DeliveryOrder?> GetDeliveryByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveDeliveryAsync(DeliveryOrder delivery, CancellationToken ct = default);
    Task<IReadOnlyList<DeliveryOrder>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default);

    Task<SalesInvoice?> GetInvoiceByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveInvoiceAsync(SalesInvoice invoice, CancellationToken ct = default);
    Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid tenantId, CancellationToken ct = default);

    Task<SalesReturn?> GetReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveReturnAsync(SalesReturn salesReturn, CancellationToken ct = default);
    Task<IReadOnlyList<SalesReturn>> ListReturnsAsync(Guid tenantId, CancellationToken ct = default);

    Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed record SalesLineInput(Guid ProductId, decimal Qty, decimal DiscountPercent = 0m, string? LotNo = null);
public sealed record PostDeliveryLineInput(Guid ProductId, decimal DeliveredQty, string? LotNo = null);
public sealed record PostSalesInvoiceLineInput(Guid ProductId, decimal InvoicedQty);
public sealed record PostSalesReturnLineInput(Guid ProductId, decimal ReturnedQty, ReturnCondition Condition, string? LotNo = null);

public sealed class SalesService(
    ISalesRepository repository,
    ISalesPricingCreditPort pricingCreditPort,
    ISalesInventoryPort inventoryPort,
    IClock clock)
{
    private readonly SemaphoreSlim[] _quotationStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _orderStripes = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _customerStripes = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public Task<SalesPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        repository.GetPolicyAsync(tenantId, legalEntityId, ct);

    public async Task<Result<SalesPolicy>> SetPolicyAsync(
        Guid tenantId,
        Guid legalEntityId,
        decimal maxDiscountPercent,
        decimal defaultTaxRatePercent,
        string currencyCode,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
        {
            return Result<SalesPolicy>.Failure("SALES_INVALID_POLICY", "TenantId and LegalEntityId must be non-empty GUIDs.");
        }

        if (maxDiscountPercent is < 0m or > 100m || defaultTaxRatePercent is < 0m or > 100m)
        {
            return Result<SalesPolicy>.Failure("SALES_INVALID_POLICY", "Discount and tax percentages must be between 0 and 100.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<SalesPolicy>.Failure("SALES_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var policy = new SalesPolicy(
            tenantId,
            legalEntityId,
            maxDiscountPercent,
            defaultTaxRatePercent,
            normalizedCurrency);
        await repository.SavePolicyAsync(policy, ct);
        return Result<SalesPolicy>.Success(policy);
    }

    public async Task<Result<SalesQuotation>> CreateQuotationAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid branchId,
        Guid warehouseId,
        Guid customerId,
        Guid priceListId,
        DateTimeOffset validUntilUtc,
        decimal? taxRateOverride,
        IReadOnlyList<SalesLineInput>? lineInputs,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || branchId == Guid.Empty
            || warehouseId == Guid.Empty || customerId == Guid.Empty || priceListId == Guid.Empty)
        {
            return Result<SalesQuotation>.Failure("SALES_INVALID_QUOTATION", "Organization, customer, and price list IDs must be non-empty GUIDs.");
        }

        if (lineInputs is null || lineInputs.Count == 0 || lineInputs.Any(l => l is null || l.ProductId == Guid.Empty))
        {
            return Result<SalesQuotation>.Failure("SALES_INVALID_QUOTATION", "Quotation requires at least one valid line.");
        }

        if (lineInputs.Select(l => l.ProductId).Distinct().Count() != lineInputs.Count)
        {
            return Result<SalesQuotation>.Failure("SALES_DUPLICATE_PRODUCT_LINE", "Duplicate ProductId lines are not allowed on a Sales Quotation.");
        }

        var policy = await repository.GetPolicyAsync(tenantId, legalEntityId, ct);
        var taxRate = taxRateOverride ?? policy.DefaultTaxRatePercent;
        // BUG-P0-23: Reject negative or >100% tax rates
        if (taxRate is < 0m or > 100m)
        {
            return Result<SalesQuotation>.Failure("SALES_INVALID_TAX_RATE", "Tax rate must be between 0 and 100 percent.");
        }

        var priced = await PriceLinesAuthoritativelyAsync(tenantId, priceListId, lineInputs, ct);
        if (!priced.IsSuccess)
        {
            return Result<SalesQuotation>.Failure(priced.Error!.Code, priced.Error.Message);
        }

        var subtotal = priced.Value.Lines.Sum(l => l.NetLineAmount);
        var tax = Math.Round(subtotal * taxRate / 100m, 4, MidpointRounding.AwayFromZero);
        var total = subtotal + tax;

        var docNo = await repository.NextDocumentNumberAsync(tenantId, legalEntityId, "SQ", clock.UtcNow.Year, ct);
        var status = validUntilUtc <= clock.UtcNow ? QuotationStatus.Expired : QuotationStatus.Open;
        var sq = new SalesQuotation(
            Guid.NewGuid(), tenantId, legalEntityId, branchId, warehouseId, customerId, priceListId,
            docNo, priced.Value.CurrencyCode, taxRate, subtotal, tax, total, status, validUntilUtc, null,
            priced.Value.Lines, actor, clock.UtcNow, 0);

        await repository.SaveQuotationAsync(sq, ct);
        return Result<SalesQuotation>.Success(sq);
    }

    public async Task<Result<SalesOrder>> ConvertQuotationToOrderAsync(
        Guid tenantId,
        Guid quotationId,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || quotationId == Guid.Empty)
        {
            return Result<SalesOrder>.Failure("SALES_QUOTATION_NOT_FOUND", "TenantId and QuotationId are required.");
        }

        var sem = GetLock($"SQ:{tenantId}:{quotationId}");
        await sem.WaitAsync(ct);
        try
        {
            var sq = await repository.GetQuotationAsync(tenantId, quotationId, ct);
            if (sq is null) return Result<SalesOrder>.Failure("SALES_QUOTATION_NOT_FOUND", "Sales Quotation not found in tenant scope.");

            if (sq.Status == QuotationStatus.Converted || sq.ConvertedSalesOrderId.HasValue)
            {
                return Result<SalesOrder>.Failure("SALES_QUOTATION_ALREADY_CONVERTED", "Quotation has already been converted to a Sales Order.");
            }

            if (sq.ValidUntilUtc <= clock.UtcNow || sq.Status == QuotationStatus.Expired)
            {
                return Result<SalesOrder>.Failure("SALES_QUOTATION_EXPIRED", "Quotation has expired and cannot be converted.");
            }

            // BUG-P2-09: Lock & preserve the authoritative quoted UnitPrice, DiscountPercent, TaxRate, and CurrencyCode
            // from the valid SalesQuotation instead of re-pricing against potentially altered price lists.
            var lockedLines = sq.Lines
                .Select(l => new SalesLine(
                    l.ProductId, l.OrderedQty, 0m, 0m, 0m,
                    l.UnitPrice, l.DiscountPercent,
                    ComputeNetAmount(l.OrderedQty, l.UnitPrice, l.DiscountPercent),
                    l.LotNo))
                .ToList();

            var soRes = await CreateSalesOrderCoreAsync(
                tenantId, sq.LegalEntityId, sq.BranchId, sq.WarehouseId, sq.CustomerId, sq.PriceListId,
                sq.Id, sq.TaxRatePercent, lockedLines, sq.CurrencyCode, correlationId, actor, ct);
            if (!soRes.IsSuccess || soRes.Value is null)
            {
                return soRes;
            }

            await repository.SaveQuotationAsync(sq with
            {
                Status = QuotationStatus.Converted,
                ConvertedSalesOrderId = soRes.Value.Id,
                Version = sq.Version + 1
            }, ct);

            return soRes;
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SalesOrder>> CreateSalesOrderAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid branchId,
        Guid warehouseId,
        Guid customerId,
        Guid priceListId,
        Guid? quotationId,
        decimal? taxRateOverride,
        IReadOnlyList<SalesLineInput>? lineInputs,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || branchId == Guid.Empty
            || warehouseId == Guid.Empty || customerId == Guid.Empty || priceListId == Guid.Empty)
        {
            return Result<SalesOrder>.Failure("SALES_INVALID_ORDER", "Organization, customer, and price list IDs must be non-empty GUIDs.");
        }

        if (lineInputs is null || lineInputs.Count == 0 || lineInputs.Any(l => l is null || l.ProductId == Guid.Empty))
        {
            return Result<SalesOrder>.Failure("SALES_INVALID_ORDER", "Sales Order requires at least one valid line.");
        }

        // BUG-P0-16: Prevent duplicate ProductId lines
        if (lineInputs.Select(l => l.ProductId).Distinct().Count() != lineInputs.Count)
        {
            return Result<SalesOrder>.Failure("SALES_DUPLICATE_PRODUCT_LINE", "Duplicate ProductId lines are not allowed on a Sales Order; consolidate quantities on one line.");
        }

        var policy = await repository.GetPolicyAsync(tenantId, legalEntityId, ct);
        var taxRate = taxRateOverride ?? policy.DefaultTaxRatePercent;
        // BUG-P0-23: Reject negative or >100% tax rates
        if (taxRate is < 0m or > 100m)
        {
            return Result<SalesOrder>.Failure("SALES_INVALID_TAX_RATE", "Tax rate must be between 0 and 100 percent.");
        }

        var priced = await PriceLinesAuthoritativelyAsync(tenantId, priceListId, lineInputs, ct);
        if (!priced.IsSuccess)
        {
            return Result<SalesOrder>.Failure(priced.Error!.Code, priced.Error.Message);
        }

        return await CreateSalesOrderCoreAsync(
            tenantId, legalEntityId, branchId, warehouseId, customerId, priceListId,
            quotationId, taxRate, priced.Value.Lines, priced.Value.CurrencyCode, correlationId, actor, ct);
    }

    private async Task<Result<SalesOrder>> CreateSalesOrderCoreAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid branchId,
        Guid warehouseId,
        Guid customerId,
        Guid priceListId,
        Guid? quotationId,
        decimal taxRate,
        IReadOnlyList<SalesLine> pricedLines,
        string currencyCode,
        string correlationId,
        string actor,
        CancellationToken ct)
    {
        var policy = await repository.GetPolicyAsync(tenantId, legalEntityId, ct);
        var subtotal = pricedLines.Sum(l => l.NetLineAmount);
        var tax = Math.Round(subtotal * taxRate / 100m, 4, MidpointRounding.AwayFromZero);
        var total = subtotal + tax;

        var needsDiscountApproval = pricedLines.Any(l => l.DiscountPercent > policy.MaxDiscountPercent);
        if (needsDiscountApproval)
        {
            // Validate customer exists & active before burning an SO sequence number (BUG-P2-08)
            var custCheck = await pricingCreditPort.GetCustomerCreditProfileAsync(tenantId, customerId, ct);
            if (!custCheck.IsSuccess || custCheck.Value is null)
            {
                return Result<SalesOrder>.Failure(custCheck.Error!.Code, custCheck.Error.Message);
            }

            if (!string.Equals(custCheck.Value.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase))
            {
                return Result<SalesOrder>.Failure("SALES_CURRENCY_MISMATCH",
                    $"Order currency ({currencyCode}) does not match customer credit currency ({custCheck.Value.CurrencyCode}).");
            }

            var docNo = await repository.NextDocumentNumberAsync(tenantId, legalEntityId, "SO", clock.UtcNow.Year, ct);
            var order = new SalesOrder(
                Guid.NewGuid(), tenantId, legalEntityId, branchId, warehouseId, customerId, priceListId,
                quotationId, docNo, currencyCode, taxRate, subtotal, tax, total,
                SalesOrderStatus.PendingDiscountApproval, pricedLines,
                null, null, null, null, actor, clock.UtcNow, 0);
            await repository.SaveOrderAsync(order, ct);
            return Result<SalesOrder>.Success(order);
        }

        // Defer SO sequence allocation inside EvaluateCreditAndReserveAsync until customer validation & reservation succeed (BUG-P2-08 & BUG-P3-10)
        var draftOrder = new SalesOrder(
            Guid.NewGuid(), tenantId, legalEntityId, branchId, warehouseId, customerId, priceListId,
            quotationId, string.Empty, currencyCode, taxRate, subtotal, tax, total,
            SalesOrderStatus.PendingDiscountApproval, pricedLines,
            null, null, null, null, actor, clock.UtcNow, 0);

        return await EvaluateCreditAndReserveAsync(
            draftOrder, isNewOrder: true, bypassCreditHold: false, creditOverrideBy: null, creditOverrideReason: null, correlationId, actor, ct);
    }

    public async Task<Result<SalesOrder>> ApproveDiscountAsync(
        Guid tenantId,
        Guid orderId,
        string correlationId,
        string approver,
        CancellationToken ct = default)
    {
        var sem = GetLock($"SO:{tenantId}:{orderId}");
        await sem.WaitAsync(ct);
        try
        {
            var order = await repository.GetOrderAsync(tenantId, orderId, ct);
            if (order is null) return Result<SalesOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");
            if (order.Status != SalesOrderStatus.PendingDiscountApproval)
            {
                return Result<SalesOrder>.Failure("SALES_ORDER_NOT_PENDING_DISCOUNT", $"Order status is {order.Status}.");
            }

            // BUG-P1-20: Mandatory Segregation of Duties — order creator cannot self-approve over-policy discount
            if (string.Equals(order.CreatedBy, approver, StringComparison.OrdinalIgnoreCase))
            {
                return Result<SalesOrder>.Failure("SALES_SOD_VIOLATION", "Segregation of Duties violation: Sales Order creator cannot self-approve excessive discount.");
            }

            // BUG-P3-10: Do not double-bump Version; EvaluateCreditAndReserveAsync bumps Version once on persist.
            var approved = order with { DiscountApprovedBy = approver };
            return await EvaluateCreditAndReserveAsync(approved, isNewOrder: false, bypassCreditHold: false, creditOverrideBy: null, creditOverrideReason: null, correlationId, approver, ct);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SalesOrder>> ReleaseCreditHoldAsync(
        Guid tenantId,
        Guid orderId,
        string reason,
        string correlationId,
        string approver,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<SalesOrder>.Failure("SALES_REASON_REQUIRED", "Credit override reason is mandatory for audit.");
        }

        var sem = GetLock($"SO:{tenantId}:{orderId}");
        await sem.WaitAsync(ct);
        try
        {
            var order = await repository.GetOrderAsync(tenantId, orderId, ct);
            if (order is null) return Result<SalesOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");
            if (order.Status != SalesOrderStatus.CreditHold)
            {
                return Result<SalesOrder>.Failure("SALES_ORDER_NOT_ON_CREDIT_HOLD", $"Order status is {order.Status}.");
            }

            // BUG-P1-20: Mandatory Segregation of Duties — order creator cannot self-override credit hold
            if (string.Equals(order.CreatedBy, approver, StringComparison.OrdinalIgnoreCase))
            {
                return Result<SalesOrder>.Failure("SALES_SOD_VIOLATION", "Segregation of Duties violation: Sales Order creator cannot self-release a Credit Hold.");
            }

            return await EvaluateCreditAndReserveAsync(order, isNewOrder: false, bypassCreditHold: true, creditOverrideBy: approver, creditOverrideReason: reason.Trim(), correlationId, approver, ct);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SalesOrder>> CancelSalesOrderAsync(
        Guid tenantId,
        Guid orderId,
        string reason,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        var sem = GetLock($"SO:{tenantId}:{orderId}");
        await sem.WaitAsync(ct);
        try
        {
            var order = await repository.GetOrderAsync(tenantId, orderId, ct);
            if (order is null) return Result<SalesOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

            if (order.Lines.Any(l => l.DeliveredQty > 0m))
            {
                return Result<SalesOrder>.Failure("SALES_ORDER_HAS_DELIVERIES", "Cannot cancel SO after Delivery Orders have been posted. Use Sales Return.");
            }

            if (order.Status is SalesOrderStatus.Cancelled or SalesOrderStatus.FullyDelivered)
            {
                return Result<SalesOrder>.Failure("SALES_ORDER_INVALID_STATUS", $"Sales Order in status {order.Status} cannot be cancelled.");
            }

            // Automatically release reserved stock if order was Confirmed (using exact reserved LotNo, BUG-P0-14)
            if (order.Status == SalesOrderStatus.Confirmed)
            {
                for (var i = 0; i < order.Lines.Count; i++)
                {
                    var line = order.Lines[i];
                    var rel = await inventoryPort.ReleaseReservationAsync(
                        tenantId, order.WarehouseId, line.ProductId, line.LotNo, line.OrderedQty,
                        IdempotencyKeyHelper.Derive($"so-cancel:{order.Id:N}", $"line:{i}"), correlationId, actor, ct);
                    if (!rel.IsSuccess) return Result<SalesOrder>.Failure(rel.Error!.Code, rel.Error.Message);
                }
            }

            var cancelled = order with
            {
                Status = SalesOrderStatus.Cancelled,
                CancelReason = string.IsNullOrWhiteSpace(reason) ? "Cancelled" : reason.Trim(),
                Version = order.Version + 1
            };
            await repository.SaveOrderAsync(cancelled, ct);
            return Result<SalesOrder>.Success(cancelled);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<DeliveryOrder>> PostDeliveryOrderAsync(
        Guid tenantId,
        Guid orderId,
        IReadOnlyList<PostDeliveryLineInput>? deliveryLines,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<DeliveryOrder>.Failure("SALES_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for Delivery Order posting.");
        }

        if (deliveryLines is null || deliveryLines.Count == 0 || deliveryLines.Any(l => l is null || l.DeliveredQty <= 0m))
        {
            return Result<DeliveryOrder>.Failure("SALES_INVALID_DELIVERY", "Delivery requires positive line quantities.");
        }

        var idemKey = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var sem = GetLock($"SO:{tenantId}:{orderId}");
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetDeliveryByIdempotencyAsync(tenantId, idemKey, ct);
            if (existing is not null)
            {
                return Result<DeliveryOrder>.Success(existing);
            }

            var order = await repository.GetOrderAsync(tenantId, orderId, ct);
            if (order is null) return Result<DeliveryOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

            if (order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.PartiallyDelivered))
            {
                return Result<DeliveryOrder>.Failure("SALES_ORDER_NOT_DELIVERABLE", $"Order status {order.Status} cannot be delivered.");
            }

            var updatedLines = order.Lines.ToList();
            var doLines = new List<(DeliveryOrderLine Line, string? ReservedLotNo)>();

            foreach (var input in deliveryLines)
            {
                var idx = updatedLines.FindIndex(l => l.ProductId == input.ProductId);
                if (idx < 0) return Result<DeliveryOrder>.Failure("SALES_PRODUCT_NOT_ON_ORDER", $"Product {input.ProductId} is not on SO {order.DocNumber}.");

                var soLine = updatedLines[idx];
                if (soLine.DeliveredQty + input.DeliveredQty > soLine.OrderedQty)
                {
                    return Result<DeliveryOrder>.Failure("SALES_OVER_DELIVERY",
                        $"Over-delivery rejected for product {input.ProductId}: ordered={soLine.OrderedQty}, delivered={soLine.DeliveredQty}, incoming={input.DeliveredQty}.");
                }

                updatedLines[idx] = soLine with { DeliveredQty = soLine.DeliveredQty + input.DeliveredQty };
                var effectiveIssueLot = !string.IsNullOrWhiteSpace(input.LotNo) ? input.LotNo : soLine.LotNo;
                doLines.Add((new DeliveryOrderLine(input.ProductId, input.DeliveredQty, effectiveIssueLot), soLine.LotNo));
            }

            var doNo = await repository.NextDocumentNumberAsync(tenantId, order.LegalEntityId, "DO", clock.UtcNow.Year, ct);

            // Release reservation + post COGS stock issue with full compensating rollback on failure (BUG-P0-14 & BUG-P0-17)
            var completedOps = new List<(Guid ProductId, string? ReservedLotNo, decimal Qty, Guid LedgerEntryId)>();
            for (var i = 0; i < doLines.Count; i++)
            {
                var (line, reservedLotNo) = doLines[i];
                // BUG-P0-14: Release using exact lot reserved on SO confirmation (so lotted & unlotted deliveries match reservation bucket)
                var relLot = reservedLotNo;
                var relRes = await inventoryPort.ReleaseReservationAsync(
                    tenantId, order.WarehouseId, line.ProductId, relLot, line.DeliveredQty,
                    IdempotencyKeyHelper.Derive($"do-rel:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                if (!relRes.IsSuccess && !string.Equals(relLot, line.LotNo, StringComparison.OrdinalIgnoreCase))
                {
                    relLot = line.LotNo;
                    relRes = await inventoryPort.ReleaseReservationAsync(
                        tenantId, order.WarehouseId, line.ProductId, relLot, line.DeliveredQty,
                        IdempotencyKeyHelper.Derive($"do-rel-fb:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                }

                if (!relRes.IsSuccess)
                {
                    await CompensateDeliveryOpsAsync(tenantId, order.WarehouseId, completedOps, $"do-rollback:{idemKey}", correlationId, actor, ct);
                    return Result<DeliveryOrder>.Failure(relRes.Error!.Code, relRes.Error.Message);
                }

                var issRes = await inventoryPort.PostDeliveryIssueAsync(
                    tenantId, order.WarehouseId, line.ProductId, line.DeliveredQty, order.CurrencyCode, line.LotNo,
                    doNo, IdempotencyKeyHelper.Derive($"do-iss:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                if (!issRes.IsSuccess)
                {
                    // Re-reserve the line we just released, plus compensate all prior completed lines
                    await inventoryPort.ReserveStockAsync(
                        tenantId, order.WarehouseId, line.ProductId, relLot, line.DeliveredQty,
                        IdempotencyKeyHelper.Derive($"do-rollback-res:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                    await CompensateDeliveryOpsAsync(tenantId, order.WarehouseId, completedOps, $"do-rollback:{idemKey}", correlationId, actor, ct);
                    return Result<DeliveryOrder>.Failure(issRes.Error!.Code, issRes.Error.Message);
                }

                completedOps.Add((line.ProductId, relLot, line.DeliveredQty, issRes.Value));
            }

            var delivery = new DeliveryOrder(
                Guid.NewGuid(), tenantId, order.LegalEntityId, order.WarehouseId, order.Id, doNo, idemKey,
                doLines.Select(x => x.Line).ToList(), actor, clock.UtcNow);
            await repository.SaveDeliveryAsync(delivery, ct);

            var allDelivered = updatedLines.All(l => l.DeliveredQty == l.OrderedQty);
            await repository.SaveOrderAsync(order with
            {
                Lines = updatedLines,
                Status = allDelivered ? SalesOrderStatus.FullyDelivered : SalesOrderStatus.PartiallyDelivered,
                Version = order.Version + 1
            }, ct);

            return Result<DeliveryOrder>.Success(delivery);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SalesInvoice>> PostSalesInvoiceAsync(
        Guid tenantId,
        Guid orderId,
        IReadOnlyList<PostSalesInvoiceLineInput>? invoiceLines,
        string correlationId,
        string actor,
        CancellationToken ct = default,
        string? idempotencyKey = null)
    {
        if (invoiceLines is null || invoiceLines.Count == 0 || invoiceLines.Any(l => l is null || l.InvoicedQty <= 0m))
        {
            return Result<SalesInvoice>.Failure("SALES_INVALID_INVOICE", "Invoice requires at least one valid positive line.");
        }

        if (invoiceLines.Select(l => l.ProductId).Distinct().Count() != invoiceLines.Count)
        {
            return Result<SalesInvoice>.Failure("SALES_DUPLICATE_PRODUCT_LINE", "Duplicate ProductId lines are not allowed on a Sales Invoice.");
        }

        var normalizedIdem = string.IsNullOrWhiteSpace(idempotencyKey) ? null : IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var sem = GetLock($"SO:{tenantId}:{orderId}");
        await sem.WaitAsync(ct);
        try
        {
            // BUG-P0-19: Idempotent invoice creation when Idempotency-Key is supplied
            if (normalizedIdem is not null)
            {
                var existingInv = await repository.GetInvoiceByIdempotencyAsync(tenantId, normalizedIdem, ct);
                if (existingInv is not null)
                {
                    return Result<SalesInvoice>.Success(existingInv);
                }
            }

            var order = await repository.GetOrderAsync(tenantId, orderId, ct);
            if (order is null) return Result<SalesInvoice>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

            if (order.Status is SalesOrderStatus.Cancelled or SalesOrderStatus.CreditHold or SalesOrderStatus.PendingDiscountApproval)
            {
                return Result<SalesInvoice>.Failure("SALES_ORDER_NOT_INVOICEABLE", $"Order in status {order.Status} cannot be invoiced.");
            }

            var updatedLines = order.Lines.ToList();
            var domainLines = new List<SalesInvoiceLine>();

            foreach (var input in invoiceLines)
            {
                var idx = updatedLines.FindIndex(l => l.ProductId == input.ProductId);
                if (idx < 0) return Result<SalesInvoice>.Failure("SALES_PRODUCT_NOT_ON_ORDER", $"Product {input.ProductId} is not on SO.");

                var soLine = updatedLines[idx];
                // BUG-P0-18: Billable qty accounts for returned goods (Delivered - Returned)!
                var netBillableQty = soLine.DeliveredQty - soLine.ReturnedQty;
                if (soLine.InvoicedQty + input.InvoicedQty > netBillableQty)
                {
                    return Result<SalesInvoice>.Failure("SALES_OVER_INVOICE",
                        $"Over-billing rejected: invoiced ({soLine.InvoicedQty + input.InvoicedQty}) exceeds net delivered ({netBillableQty} = delivered {soLine.DeliveredQty} - returned {soLine.ReturnedQty}).");
                }

                var netAmount = ComputeNetAmount(input.InvoicedQty, soLine.UnitPrice, soLine.DiscountPercent);
                updatedLines[idx] = soLine with { InvoicedQty = soLine.InvoicedQty + input.InvoicedQty };
                domainLines.Add(new SalesInvoiceLine(input.ProductId, input.InvoicedQty, soLine.UnitPrice, soLine.DiscountPercent, netAmount));
            }

            var subtotal = domainLines.Sum(l => l.NetLineAmount);
            var tax = Math.Round(subtotal * order.TaxRatePercent / 100m, 4, MidpointRounding.AwayFromZero);
            var total = subtotal + tax;
            var docNo = await repository.NextDocumentNumberAsync(tenantId, order.LegalEntityId, "INV", clock.UtcNow.Year, ct);

            var invoice = new SalesInvoice(
                Guid.NewGuid(), tenantId, order.LegalEntityId, order.Id, order.CustomerId,
                docNo, order.CurrencyCode, subtotal, order.TaxRatePercent, tax, total, domainLines, actor, clock.UtcNow, normalizedIdem);

            await repository.SaveInvoiceAsync(invoice, ct);
            await repository.SaveOrderAsync(order with { Lines = updatedLines, Version = order.Version + 1 }, ct);

            await repository.EnqueueOutboxAsync(new OutboxMessage(
                Guid.NewGuid(),
                tenantId,
                "sales.invoice.posted_for_ar",
                JsonSerializer.Serialize(new { invoice.Id, invoice.DocNumber, invoice.SalesOrderId, invoice.CustomerId, invoice.CurrencyCode, invoice.SubtotalAmount, invoice.TaxAmount, invoice.TotalAmount }),
                correlationId,
                clock.UtcNow), ct);

            return Result<SalesInvoice>.Success(invoice);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SalesReturn>> PostSalesReturnAsync(
        Guid tenantId,
        Guid orderId,
        IReadOnlyList<PostSalesReturnLineInput>? returnLines,
        string reason,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(idempotencyKey) || returnLines is null || returnLines.Count == 0)
        {
            return Result<SalesReturn>.Failure("SALES_INVALID_RETURN", "Reason, Idempotency-Key, and return lines are required.");
        }

        if (returnLines.Any(l => l is null || l.ReturnedQty <= 0m))
        {
            return Result<SalesReturn>.Failure("SALES_INVALID_RETURN_QTY", "Return line quantities must be positive.");
        }

        var idemKey = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var sem = GetLock($"SO:{tenantId}:{orderId}");
        await sem.WaitAsync(ct);
        try
        {
            // BUG-P0-19: Persistent idempotency prevents duplicate restock & credit notes
            var existingReturn = await repository.GetReturnByIdempotencyAsync(tenantId, idemKey, ct);
            if (existingReturn is not null)
            {
                return Result<SalesReturn>.Success(existingReturn);
            }

            var order = await repository.GetOrderAsync(tenantId, orderId, ct);
            if (order is null) return Result<SalesReturn>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

            var updatedLines = order.Lines.ToList();
            var domainLines = new List<SalesReturnLine>();
            decimal creditableSubtotal = 0m;

            foreach (var input in returnLines)
            {
                var idx = updatedLines.FindIndex(l => l.ProductId == input.ProductId);
                if (idx < 0) return Result<SalesReturn>.Failure("SALES_PRODUCT_NOT_ON_ORDER", $"Product {input.ProductId} is not on SO.");

                var soLine = updatedLines[idx];
                if (soLine.ReturnedQty + input.ReturnedQty > soLine.DeliveredQty)
                {
                    return Result<SalesReturn>.Failure("SALES_INVALID_RETURN_QTY", "Return quantity exceeds delivered quantity.");
                }

                var newReturnedQty = soLine.ReturnedQty + input.ReturnedQty;
                // BUG-P0-18: Only emit AR Credit Note for the portion of returned goods that was actually invoiced
                var priorOverInvoiced = Math.Max(0m, soLine.InvoicedQty - (soLine.DeliveredQty - soLine.ReturnedQty));
                var newOverInvoiced = Math.Max(0m, soLine.InvoicedQty - (soLine.DeliveredQty - newReturnedQty));
                var creditableQty = Math.Max(0m, newOverInvoiced - priorOverInvoiced);

                updatedLines[idx] = soLine with { ReturnedQty = newReturnedQty };
                var netUnit = Math.Round(soLine.UnitPrice * (1m - soLine.DiscountPercent / 100m), 4, MidpointRounding.AwayFromZero);
                var effectiveLot = !string.IsNullOrWhiteSpace(input.LotNo) ? input.LotNo : soLine.LotNo;
                domainLines.Add(new SalesReturnLine(input.ProductId, input.ReturnedQty, netUnit, input.Condition, effectiveLot));
                // BUG-P3-11: Use identical single-pass ComputeNetAmount formula as invoicing to eliminate double-rounding drift
                creditableSubtotal += ComputeNetAmount(creditableQty, soLine.UnitPrice, soLine.DiscountPercent);
            }

            var docNo = await repository.NextDocumentNumberAsync(tenantId, order.LegalEntityId, "SRET", clock.UtcNow.Year, ct);
            var postedLedgerIds = new List<Guid>();
            for (var i = 0; i < domainLines.Count; i++)
            {
                var line = domainLines[i];
                var invRes = await inventoryPort.PostSalesReturnAsync(
                    tenantId, order.WarehouseId, line.ProductId, line.ReturnedQty, line.UnitPrice, order.CurrencyCode,
                    line.Condition, line.LotNo, docNo, reason.Trim(), IdempotencyKeyHelper.Derive($"sret:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                if (!invRes.IsSuccess)
                {
                    for (var j = postedLedgerIds.Count - 1; j >= 0; j--)
                    {
                        await inventoryPort.ReverseStockEntryAsync(
                            tenantId, postedLedgerIds[j], "Compensating rollback after sales return failure",
                            IdempotencyKeyHelper.Derive($"sret-rollback:{idemKey}", j.ToString()), correlationId, actor, ct);
                    }

                    return Result<SalesReturn>.Failure(invRes.Error!.Code, invRes.Error.Message);
                }

                postedLedgerIds.Add(invRes.Value);
            }

            var totalCredit = Math.Round(creditableSubtotal * (1m + order.TaxRatePercent / 100m), 4, MidpointRounding.AwayFromZero);
            var sret = new SalesReturn(Guid.NewGuid(), tenantId, order.LegalEntityId, order.WarehouseId, order.Id, docNo, totalCredit, order.CurrencyCode, reason.Trim(), domainLines, actor, clock.UtcNow, idemKey);
            await repository.SaveReturnAsync(sret, ct);
            await repository.SaveOrderAsync(order with { Lines = updatedLines, Version = order.Version + 1 }, ct);

            if (totalCredit > 0m)
            {
                await repository.EnqueueOutboxAsync(new OutboxMessage(
                    Guid.NewGuid(),
                    tenantId,
                    "sales.return.credit_note_ready",
                    JsonSerializer.Serialize(new { sret.Id, sret.DocNumber, sret.SalesOrderId, order.CustomerId, sret.TotalCreditAmount, sret.CurrencyCode, sret.Reason }),
                    correlationId,
                    clock.UtcNow), ct);
            }

            return Result<SalesReturn>.Success(sret);
        }
        finally
        {
            sem.Release();
        }
    }

    public Task<IReadOnlyList<SalesQuotation>> ListQuotationsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListQuotationsAsync(tenantId, ct);
    public Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default) => repository.ListOrdersAsync(tenantId, ct);
    public Task<IReadOnlyList<DeliveryOrder>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default) => repository.ListDeliveriesAsync(tenantId, ct);
    public Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid tenantId, CancellationToken ct = default) => repository.ListInvoicesAsync(tenantId, ct);
    public Task<IReadOnlyList<SalesReturn>> ListReturnsAsync(Guid tenantId, CancellationToken ct = default) => repository.ListReturnsAsync(tenantId, ct);
    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) => repository.ListOutboxAsync(tenantId, ct);

    private async Task<Result<SalesOrder>> EvaluateCreditAndReserveAsync(
        SalesOrder order,
        bool isNewOrder,
        bool bypassCreditHold,
        string? creditOverrideBy,
        string? creditOverrideReason,
        string correlationId,
        string actor,
        CancellationToken ct)
    {
        // Serialize credit evaluation & reservation per customer to block concurrent credit-limit race (BUG-P0-20)
        var custSem = GetLock($"CUST:{order.TenantId}:{order.CustomerId}");
        await custSem.WaitAsync(ct);
        try
        {
            if (!bypassCreditHold)
            {
                var creditRes = await pricingCreditPort.GetCustomerCreditProfileAsync(order.TenantId, order.CustomerId, ct);
                if (!creditRes.IsSuccess || creditRes.Value is null)
                {
                    return Result<SalesOrder>.Failure(creditRes.Error!.Code, creditRes.Error.Message);
                }

                if (!string.Equals(creditRes.Value.CurrencyCode, order.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                {
                    return Result<SalesOrder>.Failure("SALES_CURRENCY_MISMATCH",
                        $"Order currency ({order.CurrencyCode}) does not match customer credit currency ({creditRes.Value.CurrencyCode}).");
                }

                var openSoExposure = await repository.GetOpenSalesOrderExposureAsync(order.TenantId, order.CustomerId, order.Id, ct);
                var projectedExposure = creditRes.Value.CurrentArExposure + openSoExposure + order.TotalAmount;
                if (projectedExposure > creditRes.Value.CreditLimit)
                {
                    var heldDocNo = string.IsNullOrEmpty(order.DocNumber)
                        ? await repository.NextDocumentNumberAsync(order.TenantId, order.LegalEntityId, "SO", clock.UtcNow.Year, ct)
                        : order.DocNumber;
                    var held = order with
                    {
                        DocNumber = heldDocNo,
                        Status = SalesOrderStatus.CreditHold,
                        Version = isNewOrder ? 0 : order.Version + 1
                    };
                    await repository.SaveOrderAsync(held, ct);
                    return Result<SalesOrder>.Success(held);
                }
            }

            // Reserve stock atomically for every order line with compensating release on failure (BUG-P0-14 & BUG-P0-17)
            var reservedLines = new List<(Guid ProductId, string? LotNo, decimal Qty)>();
            for (var i = 0; i < order.Lines.Count; i++)
            {
                var line = order.Lines[i];
                var res = await inventoryPort.ReserveStockAsync(
                    order.TenantId, order.WarehouseId, line.ProductId, line.LotNo, line.OrderedQty,
                    IdempotencyKeyHelper.Derive($"so-res:{order.Id:N}", $"line:{i}"), correlationId, actor, ct);
                if (!res.IsSuccess)
                {
                    for (var j = reservedLines.Count - 1; j >= 0; j--)
                    {
                        var prev = reservedLines[j];
                        await inventoryPort.ReleaseReservationAsync(
                            order.TenantId, order.WarehouseId, prev.ProductId, prev.LotNo, prev.Qty,
                            IdempotencyKeyHelper.Derive($"so-res-rollback:{order.Id:N}", $"line:{j}"), correlationId, actor, ct);
                    }

                    return Result<SalesOrder>.Failure(res.Error!.Code, res.Error.Message);
                }

                reservedLines.Add((line.ProductId, line.LotNo, line.OrderedQty));
            }

            var confirmedDocNo = string.IsNullOrEmpty(order.DocNumber)
                ? await repository.NextDocumentNumberAsync(order.TenantId, order.LegalEntityId, "SO", clock.UtcNow.Year, ct)
                : order.DocNumber;

            var confirmed = order with
            {
                DocNumber = confirmedDocNo,
                Status = SalesOrderStatus.Confirmed,
                CreditOverrideBy = creditOverrideBy ?? order.CreditOverrideBy,
                CreditOverrideReason = creditOverrideReason ?? order.CreditOverrideReason,
                Version = isNewOrder ? 0 : order.Version + 1
            };
            await repository.SaveOrderAsync(confirmed, ct);
            return Result<SalesOrder>.Success(confirmed);
        }
        finally
        {
            custSem.Release();
        }
    }

    private async Task CompensateDeliveryOpsAsync(
        Guid tenantId,
        Guid warehouseId,
        List<(Guid ProductId, string? ReservedLotNo, decimal Qty, Guid LedgerEntryId)> ops,
        string keyPrefix,
        string correlationId,
        string actor,
        CancellationToken ct)
    {
        for (var i = ops.Count - 1; i >= 0; i--)
        {
            var op = ops[i];
            await inventoryPort.ReverseStockEntryAsync(
                tenantId, op.LedgerEntryId, "Compensating rollback after multi-line delivery failure",
                IdempotencyKeyHelper.Derive(keyPrefix, $"rev:{i}"), correlationId, actor, ct);
            await inventoryPort.ReserveStockAsync(
                tenantId, warehouseId, op.ProductId, op.ReservedLotNo, op.Qty,
                IdempotencyKeyHelper.Derive(keyPrefix, $"res:{i}"), correlationId, actor, ct);
        }
    }

    private async Task<Result<(List<SalesLine> Lines, string CurrencyCode)>> PriceLinesAuthoritativelyAsync(
        Guid tenantId, Guid priceListId, IReadOnlyList<SalesLineInput> inputs, CancellationToken ct)
    {
        var lines = new List<SalesLine>();
        string? currency = null;

        foreach (var input in inputs)
        {
            if (input.Qty <= 0m || input.DiscountPercent is < 0m or > 100m)
            {
                return Result<(List<SalesLine>, string)>.Failure("SALES_INVALID_LINE", "Line qty must be > 0 and discount between 0 and 100.");
            }

            var priceRes = await pricingCreditPort.ResolveEffectivePriceAsync(tenantId, priceListId, input.ProductId, clock.UtcNow, ct);
            if (!priceRes.IsSuccess || priceRes.Value is null)
            {
                return Result<(List<SalesLine>, string)>.Failure(priceRes.Error!.Code, priceRes.Error.Message);
            }

            if (currency is not null && !string.Equals(currency, priceRes.Value.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            {
                return Result<(List<SalesLine>, string)>.Failure("SALES_CURRENCY_MISMATCH",
                    $"Mixed currencies on one Sales document are prohibited ({currency} vs {priceRes.Value.CurrencyCode}).");
            }

            currency = priceRes.Value.CurrencyCode;
            var net = ComputeNetAmount(input.Qty, priceRes.Value.UnitPrice, input.DiscountPercent);
            var normalizedLot = string.IsNullOrWhiteSpace(input.LotNo) ? null : input.LotNo.Trim().ToUpperInvariant();
            lines.Add(new SalesLine(input.ProductId, input.Qty, 0m, 0m, 0m, priceRes.Value.UnitPrice, input.DiscountPercent, net, normalizedLot));
        }

        return Result<(List<SalesLine>, string)>.Success((lines, currency ?? "IDR"));
    }

    private SemaphoreSlim GetLock(string key)
    {
        var pool = key.StartsWith("SQ:", StringComparison.Ordinal)
            ? _quotationStripes
            : key.StartsWith("CUST:", StringComparison.Ordinal)
                ? _customerStripes
                : _orderStripes;
        return pool[(int)((uint)StringComparer.Ordinal.GetHashCode(key) % (uint)pool.Length)];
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

    private static decimal ComputeNetAmount(decimal qty, decimal unitPrice, decimal discountPercent) =>
        Math.Round(qty * unitPrice * (1m - discountPercent / 100m), 4, MidpointRounding.AwayFromZero);
}
