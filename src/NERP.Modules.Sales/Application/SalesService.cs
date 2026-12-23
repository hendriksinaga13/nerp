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
}

public interface ISalesRepository
{
    Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default);
    Task<SalesPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SavePolicyAsync(SalesPolicy policy, CancellationToken ct = default);

    Task SaveQuotationAsync(SalesQuotation quotation, CancellationToken ct = default);
    Task<SalesQuotation?> GetQuotationAsync(Guid tenantId, Guid id, CancellationToken ct = default);

    Task SaveOrderAsync(SalesOrder order, CancellationToken ct = default);
    Task<SalesOrder?> GetOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default);
    Task<decimal> GetOpenSalesOrderExposureAsync(Guid tenantId, Guid customerId, Guid? excludeOrderId = null, CancellationToken ct = default);

    Task<DeliveryOrder?> GetDeliveryByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveDeliveryAsync(DeliveryOrder delivery, CancellationToken ct = default);

    Task SaveInvoiceAsync(SalesInvoice invoice, CancellationToken ct = default);
    Task SaveReturnAsync(SalesReturn salesReturn, CancellationToken ct = default);

    Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed record SalesLineInput(Guid ProductId, decimal Qty, decimal DiscountPercent = 0m);
public sealed record PostDeliveryLineInput(Guid ProductId, decimal DeliveredQty, string? LotNo = null);
public sealed record PostSalesInvoiceLineInput(Guid ProductId, decimal InvoicedQty);
public sealed record PostSalesReturnLineInput(Guid ProductId, decimal ReturnedQty, ReturnCondition Condition, string? LotNo = null);

public sealed class SalesService(
    ISalesRepository repository,
    ISalesPricingCreditPort pricingCreditPort,
    ISalesInventoryPort inventoryPort,
    IClock clock)
{
    public async Task<Result<SalesPolicy>> SetPolicyAsync(
        Guid tenantId,
        Guid legalEntityId,
        decimal maxDiscountPercent,
        decimal defaultTaxRatePercent,
        string currencyCode,
        CancellationToken ct = default)
    {
        if (maxDiscountPercent is < 0m or > 100m || defaultTaxRatePercent is < 0m or > 100m)
        {
            return Result<SalesPolicy>.Failure("SALES_INVALID_POLICY", "Discount and tax percentages must be between 0 and 100.");
        }

        var policy = new SalesPolicy(
            tenantId,
            legalEntityId,
            maxDiscountPercent,
            defaultTaxRatePercent,
            string.IsNullOrWhiteSpace(currencyCode) ? "IDR" : currencyCode.Trim().ToUpperInvariant());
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
        IReadOnlyList<SalesLineInput> lineInputs,
        string actor,
        CancellationToken ct = default)
    {
        if (lineInputs.Count == 0)
        {
            return Result<SalesQuotation>.Failure("SALES_INVALID_QUOTATION", "Quotation requires at least one line.");
        }

        var policy = await repository.GetPolicyAsync(tenantId, legalEntityId, ct);
        var priced = await PriceLinesAuthoritativelyAsync(tenantId, priceListId, lineInputs, ct);
        if (!priced.IsSuccess)
        {
            return Result<SalesQuotation>.Failure(priced.Error!.Code, priced.Error.Message);
        }

        var taxRate = taxRateOverride ?? policy.DefaultTaxRatePercent;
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

        var inputs = sq.Lines.Select(l => new SalesLineInput(l.ProductId, l.OrderedQty, l.DiscountPercent)).ToList();
        var soRes = await CreateSalesOrderAsync(
            tenantId, sq.LegalEntityId, sq.BranchId, sq.WarehouseId, sq.CustomerId, sq.PriceListId,
            sq.Id, sq.TaxRatePercent, inputs, correlationId, actor, ct);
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

    public async Task<Result<SalesOrder>> CreateSalesOrderAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid branchId,
        Guid warehouseId,
        Guid customerId,
        Guid priceListId,
        Guid? quotationId,
        decimal? taxRateOverride,
        IReadOnlyList<SalesLineInput> lineInputs,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (lineInputs.Count == 0)
        {
            return Result<SalesOrder>.Failure("SALES_INVALID_ORDER", "Sales Order requires at least one line.");
        }

        var policy = await repository.GetPolicyAsync(tenantId, legalEntityId, ct);
        var priced = await PriceLinesAuthoritativelyAsync(tenantId, priceListId, lineInputs, ct);
        if (!priced.IsSuccess)
        {
            return Result<SalesOrder>.Failure(priced.Error!.Code, priced.Error.Message);
        }

        var taxRate = taxRateOverride ?? policy.DefaultTaxRatePercent;
        var subtotal = priced.Value.Lines.Sum(l => l.NetLineAmount);
        var tax = Math.Round(subtotal * taxRate / 100m, 4, MidpointRounding.AwayFromZero);
        var total = subtotal + tax;
        var docNo = await repository.NextDocumentNumberAsync(tenantId, legalEntityId, "SO", clock.UtcNow.Year, ct);

        var needsDiscountApproval = priced.Value.Lines.Any(l => l.DiscountPercent > policy.MaxDiscountPercent);
        var order = new SalesOrder(
            Guid.NewGuid(), tenantId, legalEntityId, branchId, warehouseId, customerId, priceListId,
            quotationId, docNo, priced.Value.CurrencyCode, taxRate, subtotal, tax, total,
            SalesOrderStatus.PendingDiscountApproval, priced.Value.Lines,
            null, null, null, null, actor, clock.UtcNow, 0);

        if (needsDiscountApproval)
        {
            await repository.SaveOrderAsync(order, ct);
            return Result<SalesOrder>.Success(order);
        }

        return await EvaluateCreditAndReserveAsync(order, bypassCreditHold: false, creditOverrideBy: null, creditOverrideReason: null, correlationId, actor, ct);
    }

    public async Task<Result<SalesOrder>> ApproveDiscountAsync(
        Guid tenantId,
        Guid orderId,
        string correlationId,
        string approver,
        CancellationToken ct = default)
    {
        var order = await repository.GetOrderAsync(tenantId, orderId, ct);
        if (order is null) return Result<SalesOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");
        if (order.Status != SalesOrderStatus.PendingDiscountApproval)
        {
            return Result<SalesOrder>.Failure("SALES_ORDER_NOT_PENDING_DISCOUNT", $"Order status is {order.Status}.");
        }

        var approved = order with { DiscountApprovedBy = approver, Version = order.Version + 1 };
        return await EvaluateCreditAndReserveAsync(approved, bypassCreditHold: false, creditOverrideBy: null, creditOverrideReason: null, correlationId, approver, ct);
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

        var order = await repository.GetOrderAsync(tenantId, orderId, ct);
        if (order is null) return Result<SalesOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");
        if (order.Status != SalesOrderStatus.CreditHold)
        {
            return Result<SalesOrder>.Failure("SALES_ORDER_NOT_ON_CREDIT_HOLD", $"Order status is {order.Status}.");
        }

        return await EvaluateCreditAndReserveAsync(order, bypassCreditHold: true, creditOverrideBy: approver, creditOverrideReason: reason.Trim(), correlationId, approver, ct);
    }

    public async Task<Result<SalesOrder>> CancelSalesOrderAsync(
        Guid tenantId,
        Guid orderId,
        string reason,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        var order = await repository.GetOrderAsync(tenantId, orderId, ct);
        if (order is null) return Result<SalesOrder>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

        if (order.Lines.Any(l => l.DeliveredQty > 0m))
        {
            return Result<SalesOrder>.Failure("SALES_ORDER_HAS_DELIVERIES", "Cannot cancel SO after Delivery Orders have been posted. Use Sales Return.");
        }

        // Automatically release reserved stock if order was Confirmed
        if (order.Status == SalesOrderStatus.Confirmed)
        {
            for (var i = 0; i < order.Lines.Count; i++)
            {
                var line = order.Lines[i];
                var rel = await inventoryPort.ReleaseReservationAsync(
                    tenantId, order.WarehouseId, line.ProductId, null, line.OrderedQty,
                    $"so-cancel:{order.Id}:line:{i}", correlationId, actor, ct);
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

    public async Task<Result<DeliveryOrder>> PostDeliveryOrderAsync(
        Guid tenantId,
        Guid orderId,
        IReadOnlyList<PostDeliveryLineInput> deliveryLines,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<DeliveryOrder>.Failure("SALES_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for Delivery Order posting.");
        }

        var existing = await repository.GetDeliveryByIdempotencyAsync(tenantId, idempotencyKey.Trim(), ct);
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

        if (deliveryLines.Count == 0 || deliveryLines.Any(l => l.DeliveredQty <= 0m))
        {
            return Result<DeliveryOrder>.Failure("SALES_INVALID_DELIVERY", "Delivery requires positive line quantities.");
        }

        var updatedLines = order.Lines.ToList();
        var doLines = new List<DeliveryOrderLine>();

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
            doLines.Add(new DeliveryOrderLine(input.ProductId, input.DeliveredQty, input.LotNo));
        }

        var doNo = await repository.NextDocumentNumberAsync(tenantId, order.LegalEntityId, "DO", clock.UtcNow.Year, ct);

        // Release reservation + post COGS stock issue atomically via ISalesInventoryPort
        for (var i = 0; i < doLines.Count; i++)
        {
            var line = doLines[i];
            var relRes = await inventoryPort.ReleaseReservationAsync(
                tenantId, order.WarehouseId, line.ProductId, line.LotNo, line.DeliveredQty,
                $"do-rel:{idempotencyKey.Trim()}:line:{i}", correlationId, actor, ct);
            if (!relRes.IsSuccess) return Result<DeliveryOrder>.Failure(relRes.Error!.Code, relRes.Error.Message);

            var issRes = await inventoryPort.PostDeliveryIssueAsync(
                tenantId, order.WarehouseId, line.ProductId, line.DeliveredQty, order.CurrencyCode, line.LotNo,
                doNo, $"do-iss:{idempotencyKey.Trim()}:line:{i}", correlationId, actor, ct);
            if (!issRes.IsSuccess) return Result<DeliveryOrder>.Failure(issRes.Error!.Code, issRes.Error.Message);
        }

        var delivery = new DeliveryOrder(Guid.NewGuid(), tenantId, order.LegalEntityId, order.WarehouseId, order.Id, doNo, idempotencyKey.Trim(), doLines, actor, clock.UtcNow);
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

    public async Task<Result<SalesInvoice>> PostSalesInvoiceAsync(
        Guid tenantId,
        Guid orderId,
        IReadOnlyList<PostSalesInvoiceLineInput> invoiceLines,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (invoiceLines.Count == 0)
        {
            return Result<SalesInvoice>.Failure("SALES_INVALID_INVOICE", "Invoice requires at least one line.");
        }

        var order = await repository.GetOrderAsync(tenantId, orderId, ct);
        if (order is null) return Result<SalesInvoice>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

        var updatedLines = order.Lines.ToList();
        var domainLines = new List<SalesInvoiceLine>();

        foreach (var input in invoiceLines)
        {
            if (input.InvoicedQty <= 0m) return Result<SalesInvoice>.Failure("SALES_INVALID_INVOICE", "Invoice line qty must be > 0.");

            var idx = updatedLines.FindIndex(l => l.ProductId == input.ProductId);
            if (idx < 0) return Result<SalesInvoice>.Failure("SALES_PRODUCT_NOT_ON_ORDER", $"Product {input.ProductId} is not on SO.");

            var soLine = updatedLines[idx];
            if (soLine.InvoicedQty + input.InvoicedQty > soLine.DeliveredQty)
            {
                return Result<SalesInvoice>.Failure("SALES_OVER_INVOICE",
                    $"Over-billing rejected: invoiced ({soLine.InvoicedQty + input.InvoicedQty}) exceeds delivered ({soLine.DeliveredQty}).");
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
            docNo, order.CurrencyCode, subtotal, order.TaxRatePercent, tax, total, domainLines, actor, clock.UtcNow);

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

    public async Task<Result<SalesReturn>> PostSalesReturnAsync(
        Guid tenantId,
        Guid orderId,
        IReadOnlyList<PostSalesReturnLineInput> returnLines,
        string reason,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(idempotencyKey) || returnLines.Count == 0)
        {
            return Result<SalesReturn>.Failure("SALES_INVALID_RETURN", "Reason, Idempotency-Key, and return lines are required.");
        }

        var order = await repository.GetOrderAsync(tenantId, orderId, ct);
        if (order is null) return Result<SalesReturn>.Failure("SALES_ORDER_NOT_FOUND", "Sales Order not found.");

        var updatedLines = order.Lines.ToList();
        var domainLines = new List<SalesReturnLine>();

        foreach (var input in returnLines)
        {
            var idx = updatedLines.FindIndex(l => l.ProductId == input.ProductId);
            if (idx < 0) return Result<SalesReturn>.Failure("SALES_PRODUCT_NOT_ON_ORDER", $"Product {input.ProductId} is not on SO.");

            var soLine = updatedLines[idx];
            if (input.ReturnedQty <= 0m || soLine.ReturnedQty + input.ReturnedQty > soLine.DeliveredQty)
            {
                return Result<SalesReturn>.Failure("SALES_INVALID_RETURN_QTY", "Return quantity exceeds delivered quantity.");
            }

            updatedLines[idx] = soLine with { ReturnedQty = soLine.ReturnedQty + input.ReturnedQty };
            var netUnit = Math.Round(soLine.UnitPrice * (1m - soLine.DiscountPercent / 100m), 4, MidpointRounding.AwayFromZero);
            domainLines.Add(new SalesReturnLine(input.ProductId, input.ReturnedQty, netUnit, input.Condition, input.LotNo));
        }

        var docNo = await repository.NextDocumentNumberAsync(tenantId, order.LegalEntityId, "SRET", clock.UtcNow.Year, ct);
        for (var i = 0; i < domainLines.Count; i++)
        {
            var line = domainLines[i];
            var invRes = await inventoryPort.PostSalesReturnAsync(
                tenantId, order.WarehouseId, line.ProductId, line.ReturnedQty, line.UnitPrice, order.CurrencyCode,
                line.Condition, line.LotNo, docNo, reason.Trim(), $"sret:{idempotencyKey.Trim()}:line:{i}", correlationId, actor, ct);
            if (!invRes.IsSuccess) return Result<SalesReturn>.Failure(invRes.Error!.Code, invRes.Error.Message);
        }

        var totalCredit = Math.Round(domainLines.Sum(l => l.ReturnedQty * l.UnitPrice) * (1m + order.TaxRatePercent / 100m), 4, MidpointRounding.AwayFromZero);
        var sret = new SalesReturn(Guid.NewGuid(), tenantId, order.LegalEntityId, order.WarehouseId, order.Id, docNo, totalCredit, order.CurrencyCode, reason.Trim(), domainLines, actor, clock.UtcNow);
        await repository.SaveReturnAsync(sret, ct);
        await repository.SaveOrderAsync(order with { Lines = updatedLines, Version = order.Version + 1 }, ct);

        await repository.EnqueueOutboxAsync(new OutboxMessage(
            Guid.NewGuid(),
            tenantId,
            "sales.return.credit_note_ready",
            JsonSerializer.Serialize(new { sret.Id, sret.DocNumber, sret.SalesOrderId, order.CustomerId, sret.TotalCreditAmount, sret.CurrencyCode, sret.Reason }),
            correlationId,
            clock.UtcNow), ct);

        return Result<SalesReturn>.Success(sret);
    }

    public Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default) => repository.ListOrdersAsync(tenantId, ct);
    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) => repository.ListOutboxAsync(tenantId, ct);

    private async Task<Result<SalesOrder>> EvaluateCreditAndReserveAsync(
        SalesOrder order,
        bool bypassCreditHold,
        string? creditOverrideBy,
        string? creditOverrideReason,
        string correlationId,
        string actor,
        CancellationToken ct)
    {
        if (!bypassCreditHold)
        {
            var creditRes = await pricingCreditPort.GetCustomerCreditProfileAsync(order.TenantId, order.CustomerId, ct);
            if (!creditRes.IsSuccess || creditRes.Value is null)
            {
                return Result<SalesOrder>.Failure(creditRes.Error!.Code, creditRes.Error.Message);
            }

            var openSoExposure = await repository.GetOpenSalesOrderExposureAsync(order.TenantId, order.CustomerId, order.Id, ct);
            var projectedExposure = creditRes.Value.CurrentArExposure + openSoExposure + order.TotalAmount;
            if (projectedExposure > creditRes.Value.CreditLimit)
            {
                var held = order with { Status = SalesOrderStatus.CreditHold, Version = order.Version + 1 };
                await repository.SaveOrderAsync(held, ct);
                return Result<SalesOrder>.Success(held);
            }
        }

        // Reserve stock atomically for every order line
        for (var i = 0; i < order.Lines.Count; i++)
        {
            var line = order.Lines[i];
            var res = await inventoryPort.ReserveStockAsync(
                order.TenantId, order.WarehouseId, line.ProductId, null, line.OrderedQty,
                $"so-res:{order.Id}:line:{i}", correlationId, actor, ct);
            if (!res.IsSuccess)
            {
                return Result<SalesOrder>.Failure(res.Error!.Code, res.Error.Message);
            }
        }

        var confirmed = order with
        {
            Status = SalesOrderStatus.Confirmed,
            CreditOverrideBy = creditOverrideBy ?? order.CreditOverrideBy,
            CreditOverrideReason = creditOverrideReason ?? order.CreditOverrideReason,
            Version = order.Version + 1
        };
        await repository.SaveOrderAsync(confirmed, ct);
        return Result<SalesOrder>.Success(confirmed);
    }

    private async Task<Result<(List<SalesLine> Lines, string CurrencyCode)>> PriceLinesAuthoritativelyAsync(
        Guid tenantId, Guid priceListId, IReadOnlyList<SalesLineInput> inputs, CancellationToken ct)
    {
        var lines = new List<SalesLine>();
        var currency = "IDR";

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

            currency = priceRes.Value.CurrencyCode;
            var net = ComputeNetAmount(input.Qty, priceRes.Value.UnitPrice, input.DiscountPercent);
            lines.Add(new SalesLine(input.ProductId, input.Qty, 0m, 0m, 0m, priceRes.Value.UnitPrice, input.DiscountPercent, net));
        }

        return Result<(List<SalesLine>, string)>.Success((lines, currency));
    }

    private static decimal ComputeNetAmount(decimal qty, decimal unitPrice, decimal discountPercent) =>
        Math.Round(qty * unitPrice * (1m - discountPercent / 100m), 4, MidpointRounding.AwayFromZero);
}
