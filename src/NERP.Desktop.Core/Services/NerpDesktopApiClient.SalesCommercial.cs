using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed record SalesCommercialEvalSummaryDto(
    Guid CartId,
    int CartRevision,
    string CurrencyCode,
    decimal GrossSubtotal,
    decimal TotalDiscount,
    decimal TaxableBase,
    decimal TotalTax,
    decimal NetPayable,
    decimal TotalBonusQty);

public sealed record SalesCartDraftLineInput(Guid ProductId, Guid UomId, decimal Quantity, decimal DiscountPercent = 0m);

public sealed record SalesQuotationSummaryDto(
    Guid Id, string DocNumber, Guid CustomerId, string CustomerDisplay, decimal TotalAmount, string Status, DateTimeOffset ValidUntilUtc);

public sealed record SalesDeliverySummaryDto(
    Guid Id, string DocNumber, Guid SalesOrderId, int LineCount, string DispatchedBy, DateTimeOffset DispatchedAtUtc);

public sealed record SalesInvoiceSummaryDto(
    Guid Id, string DocNumber, Guid SalesOrderId, Guid CustomerId, string CustomerDisplay, decimal SubtotalAmount, decimal TaxAmount, decimal TotalAmount, string CurrencyCode, DateTimeOffset CreatedAtUtc);

public sealed record SalesReturnSummaryDto(
    Guid Id, string DocNumber, Guid SalesOrderId, decimal TotalCreditAmount, string CurrencyCode, string Reason, DateTimeOffset CreatedAtUtc);

public sealed record SalesPolicyDto(Guid LegalEntityId, decimal MaxDiscountPercent, decimal DefaultTaxRatePercent, string CurrencyCode);

public sealed record SalesCommercialSnapshotSummaryDto(Guid Id, string DocumentType, string CurrencyCode, decimal GrossSubtotal, decimal TotalDiscount, decimal TotalTax, decimal NetPayable, bool IsLocked)
{
    public string DisplayLabel => $"{DocumentType} | Net {CurrencyCode} {NetPayable:N0} {(IsLocked ? "(LOCKED)" : "(OPEN)")}";
}

public sealed record SalesCommercialOverrideResultDto(Guid Id, Guid SnapshotId, int LineNo, string Status, decimal RequestedAmount);

public sealed record SalesCommercialReturnLinkDto(Guid Id, Guid OriginalSnapshotId, int OriginalLineNo, decimal ReturnedQty, decimal ReversedDiscount, decimal ReversedTax, decimal ReversedNetCredit);

public sealed partial class NerpDesktopApiClient
{
    public async Task<ApiCallResult<SalesCommercialEvalSummaryDto>> EvaluateSalesCartV3Async(
        Guid legalEntityId,
        Guid branchId,
        Guid? customerId,
        Guid productId,
        Guid uomId,
        decimal quantity,
        string currencyCode = "IDR",
        CancellationToken ct = default) =>
        await EvaluateSalesCartMultiLineV3Async(
            legalEntityId, branchId, customerId,
            [new SalesCartDraftLineInput(productId, uomId, quantity)],
            currencyCode, ct);

    public async Task<ApiCallResult<SalesCommercialEvalSummaryDto>> EvaluateSalesCartMultiLineV3Async(
        Guid legalEntityId,
        Guid branchId,
        Guid? customerId,
        IReadOnlyList<SalesCartDraftLineInput> lines,
        string currencyCode = "IDR",
        CancellationToken ct = default)
    {
        var cartRes = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/carts", new
        {
            legalEntityId,
            branchId,
            customerId,
            salesChannel = "DESKTOP",
            currencyCode
        }, ct);
        if (!cartRes.IsSuccess) return new(false, null, cartRes.Problem);
        var cartId = cartRes.Value.GetProperty("id").GetGuid();

        foreach (var l in lines)
        {
            var lineRes = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/carts/{cartId}/lines", new
            {
                productId = l.ProductId,
                uomId = l.UomId,
                quantity = l.Quantity
            }, ct);
            if (!lineRes.IsSuccess) return new(false, null, lineRes.Problem);
        }

        var evalRes = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/carts/{cartId}/evaluate", new { }, ct);
        if (!evalRes.IsSuccess) return new(false, null, evalRes.Problem);
        var e = evalRes.Value;
        return ApiCallResult<SalesCommercialEvalSummaryDto>.Ok(new SalesCommercialEvalSummaryDto(
            cartId,
            e.GetProperty("cartRevision").GetInt32(),
            e.GetProperty("currencyCode").GetString() ?? currencyCode,
            e.GetProperty("grossSubtotal").GetDecimal(),
            e.GetProperty("totalDiscount").GetDecimal(),
            e.GetProperty("taxableBase").GetDecimal(),
            e.GetProperty("totalTax").GetDecimal(),
            e.GetProperty("netPayable").GetDecimal(),
            e.GetProperty("totalBonusQty").GetDecimal()));
    }

    public async Task<ApiCallResult<Guid>> SubmitSalesCartV3Async(
        Guid cartId, int expectedRevision, string documentType = "SALES_ORDER", CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/carts/{cartId}/submit", new
        {
            expectedRevision,
            idempotencyKey = $"desktop-spi-{Guid.NewGuid():N}",
            documentType
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        var snapId = res.Value.GetProperty("snapshot").GetProperty("id").GetGuid();
        return ApiCallResult<Guid>.Ok(snapId);
    }

    public async Task<ApiCallResult<IReadOnlyList<SalesCommercialSnapshotSummaryDto>>> ListCommercialSnapshotsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/sales/commercial-snapshots", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<SalesCommercialSnapshotSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                list.Add(new SalesCommercialSnapshotSummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.TryGetProperty("documentType", out var dt) ? dt.GetString() ?? "SALES_ORDER" : "SALES_ORDER",
                    item.TryGetProperty("currencyCode", out var cur) ? cur.GetString() ?? "IDR" : "IDR",
                    item.TryGetProperty("grossSubtotal", out var g) ? g.GetDecimal() : 0m,
                    item.TryGetProperty("totalDiscount", out var d) ? d.GetDecimal() : 0m,
                    item.TryGetProperty("totalTax", out var t) ? t.GetDecimal() : 0m,
                    item.TryGetProperty("netPayable", out var n) ? n.GetDecimal() : 0m,
                    item.TryGetProperty("isLocked", out var lk) && lk.GetBoolean()));
            }
        }
        return ApiCallResult<IReadOnlyList<SalesCommercialSnapshotSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<SalesCommercialOverrideResultDto>> RequestCommercialOverrideAsync(
        Guid snapshotId, int lineNo, string overrideType, decimal requestedAmount, string reasonCode, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/commercial-snapshots/{snapshotId}/overrides", new
        {
            lineNo,
            overrideType,
            requestedAmount,
            reasonCode
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        return ApiCallResult<SalesCommercialOverrideResultDto>.Ok(new SalesCommercialOverrideResultDto(
            res.Value.GetProperty("id").GetGuid(),
            snapshotId,
            lineNo,
            res.Value.TryGetProperty("status", out var st) ? st.ToString() : "PENDING",
            requestedAmount));
    }

    public async Task<ApiCallResult<bool>> ReviewCommercialOverrideAsync(Guid overrideId, bool approve, string? note = null, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/commercial-overrides/{overrideId}/review", new { approve, note }, ct);
        return res.IsSuccess ? ApiCallResult<bool>.Ok(true) : new(false, false, res.Problem);
    }

    public async Task<ApiCallResult<SalesCommercialReturnLinkDto>> CreateCommercialReturnLinkAsync(
        Guid originalSnapshotId, int originalLineNo, decimal returnedQty, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/commercial-returns", new
        {
            originalSnapshotId,
            originalLineNo,
            returnedQty
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        return ApiCallResult<SalesCommercialReturnLinkDto>.Ok(new SalesCommercialReturnLinkDto(
            res.Value.GetProperty("id").GetGuid(),
            originalSnapshotId,
            originalLineNo,
            returnedQty,
            res.Value.TryGetProperty("reversedDiscount", out var rd) ? rd.GetDecimal() : 0m,
            res.Value.TryGetProperty("reversedTax", out var rt) ? rt.GetDecimal() : 0m,
            res.Value.TryGetProperty("reversedNetCredit", out var rn) ? rn.GetDecimal() : 0m));
    }

    public async Task<ApiCallResult<Guid>> CreateSalesOrderMultiLineAsync(
        Guid legalEntityId, Guid branchId, Guid warehouseId, Guid customerId, Guid priceListId,
        IReadOnlyList<SalesCartDraftLineInput> lines, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/orders", new
        {
            legalEntityId,
            branchId,
            warehouseId,
            customerId,
            priceListId,
            lines = lines.Select(l => new { productId = l.ProductId, qty = l.Quantity, discountPercent = l.DiscountPercent }).ToList()
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<bool>> ApproveSalesOrderDiscountAsync(Guid orderId, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/orders/{orderId}/approve-discount", new { }, ct);
        return res.IsSuccess ? ApiCallResult<bool>.Ok(true) : new(false, false, res.Problem);
    }

    public async Task<ApiCallResult<bool>> CancelSalesOrderAsync(Guid orderId, string reason, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/orders/{orderId}/cancel", new { reason }, ct);
        return res.IsSuccess ? ApiCallResult<bool>.Ok(true) : new(false, false, res.Problem);
    }

    public async Task<ApiCallResult<IReadOnlyList<SalesQuotationSummaryDto>>> ListSalesQuotationsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/sales/quotations", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<SalesQuotationSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                var cid = item.TryGetProperty("customerId", out var c) ? c.GetGuid() : Guid.Empty;
                list.Add(new SalesQuotationSummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.GetProperty("docNumber").GetString() ?? string.Empty,
                    cid,
                    cid.ToString()[..8],
                    item.TryGetProperty("totalAmount", out var tot) ? tot.GetDecimal() : 0m,
                    item.TryGetProperty("status", out var st) ? st.ToString() : "Open",
                    item.TryGetProperty("validUntilUtc", out var vu) ? vu.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<SalesQuotationSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<Guid>> CreateSalesQuotationAsync(
        Guid legalEntityId, Guid branchId, Guid warehouseId, Guid customerId, Guid priceListId,
        int validDays, IReadOnlyList<SalesCartDraftLineInput> lines, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/quotations", new
        {
            legalEntityId,
            branchId,
            warehouseId,
            customerId,
            priceListId,
            validUntilUtc = DateTimeOffset.UtcNow.AddDays(Math.Max(1, validDays)),
            lines = lines.Select(l => new { productId = l.ProductId, qty = l.Quantity, discountPercent = l.DiscountPercent }).ToList()
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<Guid>> ConvertSalesQuotationAsync(Guid quotationId, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/quotations/{quotationId}/convert", new { }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<IReadOnlyList<SalesDeliverySummaryDto>>> ListSalesDeliveriesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/sales/deliveries", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<SalesDeliverySummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                var lineCount = item.TryGetProperty("lines", out var ls) && ls.ValueKind == JsonValueKind.Array ? ls.GetArrayLength() : 0;
                list.Add(new SalesDeliverySummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.GetProperty("docNumber").GetString() ?? string.Empty,
                    item.TryGetProperty("salesOrderId", out var so) ? so.GetGuid() : Guid.Empty,
                    lineCount,
                    item.TryGetProperty("dispatchedBy", out var db) ? db.GetString() ?? string.Empty : string.Empty,
                    item.TryGetProperty("dispatchedAtUtc", out var dt) ? dt.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<SalesDeliverySummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<Guid>> PostDeliveryOrderAsync(Guid orderId, Guid productId, decimal deliveredQty, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, $"/api/v1/sales/orders/{orderId}/deliveries", new
        {
            lines = new[] { new { productId, deliveredQty } },
            idempotencyKey = $"do-{Guid.NewGuid():N}"
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<IReadOnlyList<SalesInvoiceSummaryDto>>> ListSalesInvoicesAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/sales/invoices", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<SalesInvoiceSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                var cid = item.TryGetProperty("customerId", out var c) ? c.GetGuid() : Guid.Empty;
                list.Add(new SalesInvoiceSummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.GetProperty("docNumber").GetString() ?? string.Empty,
                    item.TryGetProperty("salesOrderId", out var so) ? so.GetGuid() : Guid.Empty,
                    cid,
                    cid.ToString()[..8],
                    item.TryGetProperty("subtotalAmount", out var sub) ? sub.GetDecimal() : 0m,
                    item.TryGetProperty("taxAmount", out var tax) ? tax.GetDecimal() : 0m,
                    item.TryGetProperty("totalAmount", out var tot) ? tot.GetDecimal() : 0m,
                    item.TryGetProperty("currencyCode", out var cur) ? cur.GetString() ?? "IDR" : "IDR",
                    item.TryGetProperty("createdAtUtc", out var dt) ? dt.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<SalesInvoiceSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<Guid>> PostSalesInvoiceAsync(Guid salesOrderId, Guid productId, decimal invoicedQty, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/invoices", new
        {
            salesOrderId,
            lines = new[] { new { productId, invoicedQty } },
            idempotencyKey = $"inv-{Guid.NewGuid():N}"
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<IReadOnlyList<SalesReturnSummaryDto>>> ListSalesReturnsAsync(CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, "/api/v1/sales/returns", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = new List<SalesReturnSummaryDto>();
        if (res.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in res.Value.EnumerateArray())
            {
                list.Add(new SalesReturnSummaryDto(
                    item.GetProperty("id").GetGuid(),
                    item.GetProperty("docNumber").GetString() ?? string.Empty,
                    item.TryGetProperty("salesOrderId", out var so) ? so.GetGuid() : Guid.Empty,
                    item.TryGetProperty("totalCreditAmount", out var tot) ? tot.GetDecimal() : 0m,
                    item.TryGetProperty("currencyCode", out var cur) ? cur.GetString() ?? "IDR" : "IDR",
                    item.TryGetProperty("reason", out var r) ? r.GetString() ?? string.Empty : string.Empty,
                    item.TryGetProperty("createdAtUtc", out var dt) ? dt.GetDateTimeOffset() : DateTimeOffset.UtcNow));
            }
        }
        return ApiCallResult<IReadOnlyList<SalesReturnSummaryDto>>.Ok(list);
    }

    public async Task<ApiCallResult<Guid>> PostSalesReturnAsync(Guid salesOrderId, Guid productId, decimal returnedQty, string reason, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Post, "/api/v1/sales/returns", new
        {
            salesOrderId,
            lines = new[] { new { productId, returnedQty, condition = 0 } },
            reason,
            idempotencyKey = $"ret-{Guid.NewGuid():N}"
        }, ct);
        if (!res.IsSuccess) return new(false, Guid.Empty, res.Problem);
        return ApiCallResult<Guid>.Ok(res.Value.GetProperty("id").GetGuid());
    }

    public async Task<ApiCallResult<SalesPolicyDto>> GetSalesPolicyAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Get, $"/api/v1/sales/policy?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        return ApiCallResult<SalesPolicyDto>.Ok(new SalesPolicyDto(
            legalEntityId,
            res.Value.TryGetProperty("maxDiscountPercent", out var md) ? md.GetDecimal() : 15m,
            res.Value.TryGetProperty("defaultTaxRatePercent", out var tx) ? tx.GetDecimal() : 11m,
            res.Value.TryGetProperty("currencyCode", out var cur) ? cur.GetString() ?? "IDR" : "IDR"));
    }

    public async Task<ApiCallResult<SalesPolicyDto>> UpdateSalesPolicyAsync(Guid legalEntityId, decimal maxDiscountPercent, decimal defaultTaxRatePercent, string currencyCode = "IDR", CancellationToken ct = default)
    {
        var res = await HrSendAsync(HttpMethod.Put, "/api/v1/sales/policy", new
        {
            legalEntityId,
            maxDiscountPercent,
            defaultTaxRatePercent,
            currencyCode
        }, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        return ApiCallResult<SalesPolicyDto>.Ok(new SalesPolicyDto(legalEntityId, maxDiscountPercent, defaultTaxRatePercent, currencyCode));
    }
}
