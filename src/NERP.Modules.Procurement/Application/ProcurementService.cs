using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Procurement.Domain;

namespace NERP.Modules.Procurement.Application;

public interface IInventoryProcurementPort
{
    Task<Result<Guid>> PostStockReceiptAsync(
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
        CancellationToken ct = default);

    Task<Result<Guid>> PostStockReturnIssueAsync(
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
        CancellationToken ct = default);

    Task<Result<Guid>> ReverseStockEntryAsync(
        Guid tenantId,
        Guid ledgerEntryId,
        string reasonCode,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default);
}

public interface IProcurementRepository
{
    Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default);
    Task<ProcurementPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SavePolicyAsync(ProcurementPolicy policy, CancellationToken ct = default);

    Task SaveRequisitionAsync(PurchaseRequisition requisition, CancellationToken ct = default);
    Task<PurchaseRequisition?> GetRequisitionAsync(Guid tenantId, Guid id, CancellationToken ct = default);

    Task SavePurchaseOrderAsync(PurchaseOrder po, CancellationToken ct = default);
    Task<PurchaseOrder?> GetPurchaseOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PurchaseOrder>> ListPurchaseOrdersAsync(Guid tenantId, CancellationToken ct = default);

    Task<GoodsReceipt?> GetGoodsReceiptByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveGoodsReceiptAsync(GoodsReceipt grn, CancellationToken ct = default);

    Task<SupplierInvoice?> GetSupplierInvoiceAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<SupplierInvoice?> GetSupplierInvoiceByNumberAsync(Guid tenantId, Guid poId, string supplierInvoiceNo, CancellationToken ct = default);
    Task SaveSupplierInvoiceAsync(SupplierInvoice invoice, CancellationToken ct = default);

    Task<PurchaseReturn?> GetPurchaseReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SavePurchaseReturnAsync(PurchaseReturn purchaseReturn, CancellationToken ct = default);

    Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed record CreatePoLineInput(Guid ProductId, decimal OrderedQty, decimal UnitPrice);
public sealed record PostGrnLineInput(Guid ProductId, decimal ReceivedQty, string? LotNo = null);
public sealed record PostInvoiceLineInput(Guid ProductId, decimal InvoicedQty, decimal InvoicedUnitPrice);
public sealed record PostReturnLineInput(Guid ProductId, decimal ReturnedQty, string? LotNo = null);

public sealed class ProcurementService(
    IProcurementRepository repository,
    IInventoryProcurementPort inventoryPort,
    IClock clock)
{
    private readonly SemaphoreSlim[] _docStripes = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public Task<ProcurementPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        repository.GetPolicyAsync(tenantId, legalEntityId, ct);

    public async Task<Result<ProcurementPolicy>> SetPolicyAsync(
        Guid tenantId,
        Guid legalEntityId,
        decimal approvalThresholdAmount,
        decimal priceVarianceTolerancePercent,
        string currencyCode,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
        {
            return Result<ProcurementPolicy>.Failure("PROC_INVALID_POLICY", "TenantId and LegalEntityId must be non-empty GUIDs.");
        }

        if (approvalThresholdAmount < 0m || priceVarianceTolerancePercent < 0m)
        {
            return Result<ProcurementPolicy>.Failure("PROC_INVALID_POLICY", "Threshold and tolerance cannot be negative.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<ProcurementPolicy>.Failure("PROC_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        var policy = new ProcurementPolicy(
            tenantId,
            legalEntityId,
            approvalThresholdAmount,
            priceVarianceTolerancePercent,
            normalizedCurrency);
        await repository.SavePolicyAsync(policy, ct);
        return Result<ProcurementPolicy>.Success(policy);
    }

    public async Task<Result<PurchaseRequisition>> CreateRequisitionAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid branchId,
        IReadOnlyList<RequisitionLine>? lines,
        string? notes,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || branchId == Guid.Empty)
        {
            return Result<PurchaseRequisition>.Failure("PROC_INVALID_PR", "TenantId, LegalEntityId, and BranchId must be non-empty GUIDs.");
        }

        if (lines is null || lines.Count == 0 || lines.Any(l => l is null || l.ProductId == Guid.Empty || l.Qty <= 0m || l.EstimatedUnitPrice < 0m))
        {
            return Result<PurchaseRequisition>.Failure("PROC_INVALID_PR", "Requisition must have at least one valid line.");
        }

        var docNo = await repository.NextDocumentNumberAsync(tenantId, legalEntityId, "PR", clock.UtcNow.Year, ct);
        var pr = new PurchaseRequisition(Guid.NewGuid(), tenantId, legalEntityId, branchId, docNo, lines, notes?.Trim(), actor, clock.UtcNow);
        await repository.SaveRequisitionAsync(pr, ct);
        return Result<PurchaseRequisition>.Success(pr);
    }

    public async Task<Result<PurchaseOrder>> CreatePurchaseOrderAsync(
        Guid tenantId,
        Guid legalEntityId,
        Guid branchId,
        Guid warehouseId,
        Guid supplierId,
        Guid? requisitionId,
        string currencyCode,
        decimal exchangeRate,
        IReadOnlyList<CreatePoLineInput>? lineInputs,
        string actor,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || branchId == Guid.Empty || warehouseId == Guid.Empty || supplierId == Guid.Empty)
        {
            return Result<PurchaseOrder>.Failure("PROC_INVALID_PO", "TenantId, LegalEntityId, BranchId, WarehouseId, and SupplierId must be non-empty GUIDs.");
        }

        if (lineInputs is null || lineInputs.Count == 0 || lineInputs.Any(l => l is null || l.ProductId == Guid.Empty || l.OrderedQty <= 0m || l.UnitPrice < 0m) || exchangeRate <= 0m)
        {
            return Result<PurchaseOrder>.Failure("PROC_INVALID_PO", "PO requires valid lines and positive exchange rate.");
        }

        // BUG-P0-16: Prevent duplicate ProductId lines that corrupt GRN/Invoice/Return matching
        if (lineInputs.Select(l => l.ProductId).Distinct().Count() != lineInputs.Count)
        {
            return Result<PurchaseOrder>.Failure("PROC_DUPLICATE_PRODUCT_LINE", "Duplicate ProductId lines are not allowed on a Purchase Order; consolidate quantities on one line.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<PurchaseOrder>.Failure("PROC_INVALID_CURRENCY", "Currency code must be a 3-letter ISO-4217 code.");
        }

        if (requisitionId.HasValue && await repository.GetRequisitionAsync(tenantId, requisitionId.Value, ct) is null)
        {
            return Result<PurchaseOrder>.Failure("PROC_PR_NOT_FOUND", "Referenced Purchase Requisition not found in tenant scope.");
        }

        var policy = await repository.GetPolicyAsync(tenantId, legalEntityId, ct);
        // BUG-P1-20: Prevent bypassing approval threshold by supplying non-1 exchange rate for base currency
        if (string.Equals(normalizedCurrency, policy.CurrencyCode, StringComparison.OrdinalIgnoreCase) && exchangeRate != 1m)
        {
            return Result<PurchaseOrder>.Failure("PROC_INVALID_EXCHANGE_RATE",
                $"Exchange rate must be 1 when PO currency ({normalizedCurrency}) matches legal entity base currency ({policy.CurrencyCode}).");
        }

        var lines = lineInputs.Select(l => new PurchaseOrderLine(l.ProductId, l.OrderedQty, 0m, 0m, 0m, l.UnitPrice)).ToList();
        var totalAmount = Math.Round(lines.Sum(l => l.OrderedQty * l.UnitPrice), 4, MidpointRounding.AwayFromZero);
        var baseTotal = Math.Round(totalAmount * exchangeRate, 4, MidpointRounding.AwayFromZero);

        var requiresApproval = baseTotal > policy.ApprovalThresholdAmount;

        var docNo = await repository.NextDocumentNumberAsync(tenantId, legalEntityId, "PO", clock.UtcNow.Year, ct);
        var po = new PurchaseOrder(
            Guid.NewGuid(),
            tenantId,
            legalEntityId,
            branchId,
            warehouseId,
            supplierId,
            requisitionId,
            docNo,
            normalizedCurrency,
            exchangeRate,
            totalAmount,
            baseTotal,
            requiresApproval ? PurchaseOrderStatus.PendingApproval : PurchaseOrderStatus.Approved,
            lines,
            actor,
            requiresApproval ? null : actor,
            requiresApproval ? null : clock.UtcNow,
            null,
            clock.UtcNow,
            0);

        await repository.SavePurchaseOrderAsync(po, ct);
        return Result<PurchaseOrder>.Success(po);
    }

    public async Task<Result<PurchaseOrder>> ApprovePurchaseOrderAsync(Guid tenantId, Guid poId, string approver, CancellationToken ct = default)
    {
        var sem = GetLock($"PO:{tenantId}:{poId}");
        await sem.WaitAsync(ct);
        try
        {
            var po = await repository.GetPurchaseOrderAsync(tenantId, poId, ct);
            if (po is null)
            {
                return Result<PurchaseOrder>.Failure("PROC_PO_NOT_FOUND", "Purchase Order not found in tenant scope.");
            }

            if (po.Status != PurchaseOrderStatus.PendingApproval)
            {
                return Result<PurchaseOrder>.Failure("PROC_PO_NOT_PENDING", $"PO status is {po.Status}, cannot approve.");
            }

            // ADR-021: Mandatory Segregation of Duties — creator cannot self-approve PO above threshold!
            if (string.Equals(po.CreatedBy, approver, StringComparison.OrdinalIgnoreCase))
            {
                return Result<PurchaseOrder>.Failure("PROC_SOD_VIOLATION", "Segregation of Duties violation: PO creator cannot approve their own Purchase Order.");
            }

            var approved = po with
            {
                Status = PurchaseOrderStatus.Approved,
                ApprovedBy = approver,
                ApprovedAtUtc = clock.UtcNow,
                Version = po.Version + 1
            };
            await repository.SavePurchaseOrderAsync(approved, ct);
            return Result<PurchaseOrder>.Success(approved);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<PurchaseOrder>> CancelPurchaseOrderAsync(Guid tenantId, Guid poId, string reason, CancellationToken ct = default)
    {
        var sem = GetLock($"PO:{tenantId}:{poId}");
        await sem.WaitAsync(ct);
        try
        {
            var po = await repository.GetPurchaseOrderAsync(tenantId, poId, ct);
            if (po is null) return Result<PurchaseOrder>.Failure("PROC_PO_NOT_FOUND", "Purchase Order not found.");

            if (po.Lines.Any(l => l.ReceivedQty > 0m))
            {
                return Result<PurchaseOrder>.Failure("PROC_PO_HAS_RECEIPTS", "Cannot cancel PO after goods have been received. Use Purchase Return or Close Short.");
            }

            if (po.Status is PurchaseOrderStatus.Cancelled or PurchaseOrderStatus.ClosedShort or PurchaseOrderStatus.FullyReceived)
            {
                return Result<PurchaseOrder>.Failure("PROC_PO_INVALID_STATUS", $"PO in status {po.Status} cannot be cancelled.");
            }

            var cancelled = po with
            {
                Status = PurchaseOrderStatus.Cancelled,
                CloseReason = string.IsNullOrWhiteSpace(reason) ? "Cancelled" : reason.Trim(),
                Version = po.Version + 1
            };
            await repository.SavePurchaseOrderAsync(cancelled, ct);
            return Result<PurchaseOrder>.Success(cancelled);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<PurchaseOrder>> CloseShortPurchaseOrderAsync(Guid tenantId, Guid poId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<PurchaseOrder>.Failure("PROC_REASON_REQUIRED", "Close-short reason is mandatory for audit.");
        }

        var sem = GetLock($"PO:{tenantId}:{poId}");
        await sem.WaitAsync(ct);
        try
        {
            var po = await repository.GetPurchaseOrderAsync(tenantId, poId, ct);
            if (po is null) return Result<PurchaseOrder>.Failure("PROC_PO_NOT_FOUND", "Purchase Order not found.");

            if (po.Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
            {
                return Result<PurchaseOrder>.Failure("PROC_PO_INVALID_STATUS", $"Only Approved or PartiallyReceived POs can be closed short (current: {po.Status}).");
            }

            var closed = po with
            {
                Status = PurchaseOrderStatus.ClosedShort,
                CloseReason = reason.Trim(),
                Version = po.Version + 1
            };
            await repository.SavePurchaseOrderAsync(closed, ct);
            return Result<PurchaseOrder>.Success(closed);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<GoodsReceipt>> PostGoodsReceiptAsync(
        Guid tenantId,
        Guid poId,
        IReadOnlyList<PostGrnLineInput>? receiptLines,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<GoodsReceipt>.Failure("PROC_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for GRN posting.");
        }

        if (receiptLines is null || receiptLines.Count == 0 || receiptLines.Any(l => l is null || l.ReceivedQty <= 0m))
        {
            return Result<GoodsReceipt>.Failure("PROC_INVALID_GRN", "GRN requires positive line quantities.");
        }

        var idemKey = idempotencyKey.Trim();
        var sem = GetLock($"PO:{tenantId}:{poId}");
        await sem.WaitAsync(ct);
        try
        {
            var existing = await repository.GetGoodsReceiptByIdempotencyAsync(tenantId, idemKey, ct);
            if (existing is not null)
            {
                return Result<GoodsReceipt>.Success(existing);
            }

            var po = await repository.GetPurchaseOrderAsync(tenantId, poId, ct);
            if (po is null) return Result<GoodsReceipt>.Failure("PROC_PO_NOT_FOUND", "Purchase Order not found.");

            if (po.Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
            {
                return Result<GoodsReceipt>.Failure("PROC_PO_NOT_RECEIVABLE", $"PO status {po.Status} does not accept goods receipts.");
            }

            var policy = await repository.GetPolicyAsync(tenantId, po.LegalEntityId, ct);
            var baseCurrency = string.IsNullOrWhiteSpace(policy.CurrencyCode) ? "IDR" : policy.CurrencyCode.Trim().ToUpperInvariant();

            // Validate over-receipt across all lines (including multiple lots for the same ProductId) BEFORE mutating state
            var updatedLines = po.Lines.ToList();
            var grnDomainLines = new List<GoodsReceiptLine>();

            foreach (var input in receiptLines)
            {
                var idx = updatedLines.FindIndex(l => l.ProductId == input.ProductId);
                if (idx < 0)
                {
                    return Result<GoodsReceipt>.Failure("PROC_PRODUCT_NOT_ON_PO", $"Product {input.ProductId} is not on PO {po.DocNumber}.");
                }

                var poLine = updatedLines[idx];
                if (poLine.ReceivedQty + input.ReceivedQty > poLine.OrderedQty)
                {
                    return Result<GoodsReceipt>.Failure("PROC_OVER_RECEIPT",
                        $"Over-receipt rejected for product {input.ProductId}: ordered={poLine.OrderedQty}, alreadyReceived={poLine.ReceivedQty}, incoming={input.ReceivedQty}.");
                }

                updatedLines[idx] = poLine with { ReceivedQty = poLine.ReceivedQty + input.ReceivedQty };
                var baseUnitCost = Math.Round(poLine.UnitPrice * po.ExchangeRate, 4, MidpointRounding.AwayFromZero);
                grnDomainLines.Add(new GoodsReceiptLine(input.ProductId, input.ReceivedQty, baseUnitCost, input.LotNo));
            }

            var grnId = Guid.NewGuid();
            var grnNo = await repository.NextDocumentNumberAsync(tenantId, po.LegalEntityId, "GRN", clock.UtcNow.Year, ct);

            // Handoff to Inventory in base currency (BUG-P0-24) with compensating rollback on mid-loop failure (BUG-P0-17)
            var postedLedgerIds = new List<Guid>();
            for (var i = 0; i < grnDomainLines.Count; i++)
            {
                var line = grnDomainLines[i];
                var invRes = await inventoryPort.PostStockReceiptAsync(
                    tenantId, po.WarehouseId, line.ProductId, line.ReceivedQty, line.UnitCost,
                    baseCurrency, line.LotNo, "GRN", grnNo,
                    IdempotencyKeyHelper.Derive($"grn:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                if (!invRes.IsSuccess)
                {
                    await CompensateInventoryEntriesAsync(tenantId, postedLedgerIds, $"grn-rollback:{idemKey}", correlationId, actor, ct);
                    return Result<GoodsReceipt>.Failure(invRes.Error!.Code, invRes.Error.Message);
                }

                postedLedgerIds.Add(invRes.Value);
            }

            var grn = new GoodsReceipt(grnId, tenantId, po.LegalEntityId, po.WarehouseId, po.Id, grnNo, idemKey, grnDomainLines, actor, clock.UtcNow);
            await repository.SaveGoodsReceiptAsync(grn, ct);

            var allReceived = updatedLines.All(l => l.ReceivedQty == l.OrderedQty);
            var updatedPo = po with
            {
                Lines = updatedLines,
                Status = allReceived ? PurchaseOrderStatus.FullyReceived : PurchaseOrderStatus.PartiallyReceived,
                Version = po.Version + 1
            };
            await repository.SavePurchaseOrderAsync(updatedPo, ct);

            return Result<GoodsReceipt>.Success(grn);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SupplierInvoice>> PostSupplierInvoiceAsync(
        Guid tenantId,
        Guid poId,
        string supplierInvoiceNo,
        IReadOnlyList<PostInvoiceLineInput>? invoiceLines,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(supplierInvoiceNo) || invoiceLines is null || invoiceLines.Count == 0)
        {
            return Result<SupplierInvoice>.Failure("PROC_INVALID_INVOICE", "Supplier invoice number and lines are required.");
        }

        if (invoiceLines.Any(l => l is null || l.InvoicedQty <= 0m || l.InvoicedUnitPrice < 0m))
        {
            return Result<SupplierInvoice>.Failure("PROC_INVALID_INVOICE", "Invoice line qty must be > 0 and price >= 0.");
        }

        if (invoiceLines.Select(l => l.ProductId).Distinct().Count() != invoiceLines.Count)
        {
            return Result<SupplierInvoice>.Failure("PROC_DUPLICATE_PRODUCT_LINE", "Duplicate ProductId lines are not allowed on a Supplier Invoice.");
        }

        var normalizedInvNo = supplierInvoiceNo.Trim();
        var sem = GetLock($"PO:{tenantId}:{poId}");
        await sem.WaitAsync(ct);
        try
        {
            // BUG-P0-19: Idempotent retry on same (PO, SupplierInvoiceNo)
            var existingInv = await repository.GetSupplierInvoiceByNumberAsync(tenantId, poId, normalizedInvNo, ct);
            if (existingInv is not null)
            {
                return Result<SupplierInvoice>.Success(existingInv);
            }

            var po = await repository.GetPurchaseOrderAsync(tenantId, poId, ct);
            if (po is null) return Result<SupplierInvoice>.Failure("PROC_PO_NOT_FOUND", "Purchase Order not found.");

            if (po.Status is PurchaseOrderStatus.PendingApproval or PurchaseOrderStatus.Cancelled)
            {
                return Result<SupplierInvoice>.Failure("PROC_PO_NOT_INVOICEABLE", $"PO in status {po.Status} cannot be invoiced.");
            }

            var policy = await repository.GetPolicyAsync(tenantId, po.LegalEntityId, ct);
            var updatedPoLines = po.Lines.ToList();
            var domainLines = new List<SupplierInvoiceLine>();
            var exceedsTolerance = false;

            foreach (var input in invoiceLines)
            {
                var idx = updatedPoLines.FindIndex(l => l.ProductId == input.ProductId);
                if (idx < 0)
                {
                    return Result<SupplierInvoice>.Failure("PROC_PRODUCT_NOT_ON_PO", $"Product {input.ProductId} is not on PO {po.DocNumber}.");
                }

                var poLine = updatedPoLines[idx];
                // BUG-P0-18: 3-Way Match Qty Check accounts for returned goods (Received - Returned)!
                var netReceivableQty = poLine.ReceivedQty - poLine.ReturnedQty;
                if (poLine.InvoicedQty + input.InvoicedQty > netReceivableQty)
                {
                    return Result<SupplierInvoice>.Failure("PROC_3WAY_QTY_EXCEEDED",
                        $"3-way match failed: invoiced qty ({poLine.InvoicedQty + input.InvoicedQty}) exceeds net received qty ({netReceivableQty} = received {poLine.ReceivedQty} - returned {poLine.ReturnedQty}).");
                }

                var priceDiff = input.InvoicedUnitPrice - poLine.UnitPrice;
                var lineVariance = Math.Round(priceDiff * input.InvoicedQty, 4, MidpointRounding.AwayFromZero);
                var variancePct = poLine.UnitPrice > 0m
                    ? Math.Abs(priceDiff) / poLine.UnitPrice * 100m
                    : (input.InvoicedUnitPrice > 0m ? 100m : 0m);

                if (variancePct > policy.PriceVarianceTolerancePercent)
                {
                    exceedsTolerance = true;
                }

                updatedPoLines[idx] = poLine with { InvoicedQty = poLine.InvoicedQty + input.InvoicedQty };
                domainLines.Add(new SupplierInvoiceLine(input.ProductId, input.InvoicedQty, input.InvoicedUnitPrice, poLine.UnitPrice, lineVariance));
            }

            var totalAmount = Math.Round(domainLines.Sum(l => l.InvoicedQty * l.InvoicedUnitPrice), 4, MidpointRounding.AwayFromZero);
            var baseTotal = Math.Round(totalAmount * po.ExchangeRate, 4, MidpointRounding.AwayFromZero);
            var totalVariance = domainLines.Sum(l => l.LineVariance);

            var docNo = await repository.NextDocumentNumberAsync(tenantId, po.LegalEntityId, "SINV", clock.UtcNow.Year, ct);
            var status = exceedsTolerance ? SupplierInvoiceStatus.BlockedVariance : SupplierInvoiceStatus.MatchedApproved;

            var invoice = new SupplierInvoice(
                Guid.NewGuid(), tenantId, po.LegalEntityId, po.Id, po.SupplierId, docNo, normalizedInvNo,
                po.CurrencyCode, po.ExchangeRate, totalAmount, baseTotal, totalVariance, status, domainLines,
                null, null, actor, clock.UtcNow);

            await repository.SaveSupplierInvoiceAsync(invoice, ct);
            await repository.SavePurchaseOrderAsync(po with { Lines = updatedPoLines, Version = po.Version + 1 }, ct);

            if (status == SupplierInvoiceStatus.MatchedApproved)
            {
                await EmitApOutboxAsync(invoice, correlationId, ct);
            }

            return Result<SupplierInvoice>.Success(invoice);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<SupplierInvoice>> ApproveInvoiceVarianceAsync(
        Guid tenantId,
        Guid invoiceId,
        string reason,
        string correlationId,
        string approver,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<SupplierInvoice>.Failure("PROC_REASON_REQUIRED", "Variance approval reason is mandatory.");
        }

        var sem = GetLock($"SINV:{tenantId}:{invoiceId}");
        await sem.WaitAsync(ct);
        try
        {
            var invoice = await repository.GetSupplierInvoiceAsync(tenantId, invoiceId, ct);
            if (invoice is null) return Result<SupplierInvoice>.Failure("PROC_INVOICE_NOT_FOUND", "Supplier invoice not found.");

            if (invoice.Status != SupplierInvoiceStatus.BlockedVariance)
            {
                return Result<SupplierInvoice>.Failure("PROC_INVOICE_NOT_BLOCKED", $"Invoice status is {invoice.Status}.");
            }

            // BUG-P1-20: Mandatory Segregation of Duties — creator cannot approve their own price-variance invoice
            if (string.Equals(invoice.CreatedBy, approver, StringComparison.OrdinalIgnoreCase))
            {
                return Result<SupplierInvoice>.Failure("PROC_SOD_VIOLATION", "Segregation of Duties violation: invoice poster cannot self-approve a price variance block.");
            }

            var approved = invoice with
            {
                Status = SupplierInvoiceStatus.VarianceApproved,
                VarianceApprovedBy = approver,
                VarianceReason = reason.Trim()
            };
            await repository.SaveSupplierInvoiceAsync(approved, ct);
            await EmitApOutboxAsync(approved, correlationId, ct);
            return Result<SupplierInvoice>.Success(approved);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<Result<PurchaseReturn>> PostPurchaseReturnAsync(
        Guid tenantId,
        Guid poId,
        IReadOnlyList<PostReturnLineInput>? returnLines,
        string reason,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(idempotencyKey) || returnLines is null || returnLines.Count == 0)
        {
            return Result<PurchaseReturn>.Failure("PROC_INVALID_RETURN", "Reason, Idempotency-Key, and return lines are required.");
        }

        if (returnLines.Any(l => l is null || l.ReturnedQty <= 0m))
        {
            return Result<PurchaseReturn>.Failure("PROC_INVALID_RETURN_QTY", "Return line quantities must be positive.");
        }

        var idemKey = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var sem = GetLock($"PO:{tenantId}:{poId}");
        await sem.WaitAsync(ct);
        try
        {
            // BUG-P0-19: Persistent idempotency prevents duplicate stock issues & debit notes
            var existingReturn = await repository.GetPurchaseReturnByIdempotencyAsync(tenantId, idemKey, ct);
            if (existingReturn is not null)
            {
                return Result<PurchaseReturn>.Success(existingReturn);
            }

            var po = await repository.GetPurchaseOrderAsync(tenantId, poId, ct);
            if (po is null) return Result<PurchaseReturn>.Failure("PROC_PO_NOT_FOUND", "Purchase Order not found.");

            var policy = await repository.GetPolicyAsync(tenantId, po.LegalEntityId, ct);
            var baseCurrency = string.IsNullOrWhiteSpace(policy.CurrencyCode) ? "IDR" : policy.CurrencyCode.Trim().ToUpperInvariant();

            var updatedPoLines = po.Lines.ToList();
            var domainLines = new List<PurchaseReturnLine>();
            decimal totalDebitableAmount = 0m;

            foreach (var input in returnLines)
            {
                var idx = updatedPoLines.FindIndex(l => l.ProductId == input.ProductId);
                if (idx < 0) return Result<PurchaseReturn>.Failure("PROC_PRODUCT_NOT_ON_PO", $"Product {input.ProductId} is not on PO.");

                var poLine = updatedPoLines[idx];
                if (poLine.ReturnedQty + input.ReturnedQty > poLine.ReceivedQty)
                {
                    return Result<PurchaseReturn>.Failure("PROC_INVALID_RETURN_QTY", "Return quantity exceeds received quantity.");
                }

                var newReturnedQty = poLine.ReturnedQty + input.ReturnedQty;
                // BUG-P0-18: Only emit AP Debit Note for the portion of returned goods already invoiced
                var priorOverInvoiced = Math.Max(0m, poLine.InvoicedQty - (poLine.ReceivedQty - poLine.ReturnedQty));
                var newOverInvoiced = Math.Max(0m, poLine.InvoicedQty - (poLine.ReceivedQty - newReturnedQty));
                var debitableQty = Math.Max(0m, newOverInvoiced - priorOverInvoiced);

                updatedPoLines[idx] = poLine with { ReturnedQty = newReturnedQty };
                var baseUnitCost = Math.Round(poLine.UnitPrice * po.ExchangeRate, 4, MidpointRounding.AwayFromZero);
                domainLines.Add(new PurchaseReturnLine(input.ProductId, input.ReturnedQty, baseUnitCost, input.LotNo));
                totalDebitableAmount += Math.Round(debitableQty * baseUnitCost, 4, MidpointRounding.AwayFromZero);
            }

            var docNo = await repository.NextDocumentNumberAsync(tenantId, po.LegalEntityId, "PRET", clock.UtcNow.Year, ct);

            var postedLedgerIds = new List<Guid>();
            for (var i = 0; i < domainLines.Count; i++)
            {
                var line = domainLines[i];
                var invRes = await inventoryPort.PostStockReturnIssueAsync(
                    tenantId, po.WarehouseId, line.ProductId, line.ReturnedQty, baseCurrency, line.LotNo,
                    "PURCHASE_RETURN", docNo, reason.Trim(), IdempotencyKeyHelper.Derive($"pret:{idemKey}", $"line:{i}"), correlationId, actor, ct);
                if (!invRes.IsSuccess)
                {
                    await CompensateInventoryEntriesAsync(tenantId, postedLedgerIds, $"pret-rollback:{idemKey}", correlationId, actor, ct);
                    return Result<PurchaseReturn>.Failure(invRes.Error!.Code, invRes.Error.Message);
                }

                postedLedgerIds.Add(invRes.Value);
            }

            var totalDebit = Math.Round(totalDebitableAmount, 4, MidpointRounding.AwayFromZero);
            var pret = new PurchaseReturn(Guid.NewGuid(), tenantId, po.LegalEntityId, po.WarehouseId, po.Id, docNo, totalDebit, baseCurrency, reason.Trim(), domainLines, actor, clock.UtcNow, idemKey);
            await repository.SavePurchaseReturnAsync(pret, ct);
            await repository.SavePurchaseOrderAsync(po with { Lines = updatedPoLines, Version = po.Version + 1 }, ct);

            if (totalDebit > 0m)
            {
                var debitEvent = new OutboxMessage(
                    Guid.NewGuid(),
                    tenantId,
                    "procurement.return.debit_note_ready",
                    JsonSerializer.Serialize(new { pret.Id, pret.DocNumber, pret.PurchaseOrderId, po.SupplierId, pret.TotalDebitAmount, pret.CurrencyCode, pret.Reason }),
                    correlationId,
                    clock.UtcNow);
                await repository.EnqueueOutboxAsync(debitEvent, ct);
            }

            return Result<PurchaseReturn>.Success(pret);
        }
        finally
        {
            sem.Release();
        }
    }

    public Task<IReadOnlyList<PurchaseOrder>> ListPurchaseOrdersAsync(Guid tenantId, CancellationToken ct = default) => repository.ListPurchaseOrdersAsync(tenantId, ct);
    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) => repository.ListOutboxAsync(tenantId, ct);

    private async Task CompensateInventoryEntriesAsync(Guid tenantId, List<Guid> ledgerEntryIds, string keyPrefix, string correlationId, string actor, CancellationToken ct)
    {
        for (var i = ledgerEntryIds.Count - 1; i >= 0; i--)
        {
            await inventoryPort.ReverseStockEntryAsync(
                tenantId, ledgerEntryIds[i], "Compensating rollback after multi-line failure",
                IdempotencyKeyHelper.Derive(keyPrefix, i.ToString()), correlationId, actor, ct);
        }
    }

    private Task EmitApOutboxAsync(SupplierInvoice invoice, string correlationId, CancellationToken ct)
    {
        var msg = new OutboxMessage(
            Guid.NewGuid(),
            invoice.TenantId,
            "procurement.invoice.approved_for_ap",
            JsonSerializer.Serialize(new
            {
                invoice.Id,
                invoice.DocNumber,
                invoice.SupplierInvoiceNo,
                invoice.PurchaseOrderId,
                invoice.SupplierId,
                invoice.CurrencyCode,
                invoice.ExchangeRate,
                invoice.TotalAmount,
                invoice.BaseTotalAmount,
                invoice.TotalPriceVariance,
                Status = invoice.Status.ToString()
            }),
            correlationId,
            clock.UtcNow);
        return repository.EnqueueOutboxAsync(msg, ct);
    }

    private SemaphoreSlim GetLock(string key) =>
        _docStripes[(int)((uint)StringComparer.Ordinal.GetHashCode(key) % (uint)_docStripes.Length)];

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
}
