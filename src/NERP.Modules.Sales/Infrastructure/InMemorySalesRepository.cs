using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;

namespace NERP.Modules.Sales.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated Sales repository mirroring PostgreSQL RLS semantics.
/// </summary>
public sealed class InMemorySalesRepository : ISalesRepository
{
    private readonly ConcurrentDictionary<string, long> _sequences = new();
    private readonly ConcurrentDictionary<string, SalesPolicy> _policies = new();
    private readonly ConcurrentDictionary<Guid, SalesQuotation> _quotations = new();
    private readonly ConcurrentDictionary<Guid, SalesOrder> _orders = new();
    private readonly ConcurrentDictionary<Guid, DeliveryOrder> _deliveries = new();
    private readonly ConcurrentDictionary<Guid, SalesInvoice> _invoices = new();
    private readonly ConcurrentDictionary<Guid, SalesReturn> _returns = new();
    private readonly ConcurrentQueue<OutboxMessage> _outbox = new();

    public Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default)
    {
        var key = $"{tenantId}:{legalEntityId}:{docType}:{fiscalYear}";
        var seq = _sequences.AddOrUpdate(key, 1, (_, current) => current + 1);
        return Task.FromResult($"{docType.ToUpperInvariant()}-{fiscalYear}-{seq:D6}");
    }

    public Task<SalesPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        var policy = _policies.GetOrAdd($"{tenantId}:{legalEntityId}", _ => new SalesPolicy(tenantId, legalEntityId, 10m, 0m, "IDR"));
        return Task.FromResult(policy);
    }

    public Task SavePolicyAsync(SalesPolicy policy, CancellationToken ct = default)
    {
        _policies[$"{policy.TenantId}:{policy.LegalEntityId}"] = policy;
        return Task.CompletedTask;
    }

    public Task SaveQuotationAsync(SalesQuotation quotation, CancellationToken ct = default)
    {
        _quotations[quotation.Id] = quotation;
        return Task.CompletedTask;
    }

    public Task<SalesQuotation?> GetQuotationAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _quotations.TryGetValue(id, out var q) && q.TenantId == tenantId ? q : null);

    public Task<IReadOnlyList<SalesQuotation>> ListQuotationsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SalesQuotation>>(tenantId == Guid.Empty ? [] : _quotations.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.DocNumber).ToList());

    public Task SaveOrderAsync(SalesOrder order, CancellationToken ct = default)
    {
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public Task<SalesOrder?> GetOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _orders.TryGetValue(id, out var o) && o.TenantId == tenantId ? o : null);

    public Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SalesOrder>>(tenantId == Guid.Empty ? [] : _orders.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.DocNumber).ToList());

    public Task<decimal> GetOpenSalesOrderExposureAsync(Guid tenantId, Guid customerId, Guid? excludeOrderId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return Task.FromResult(0m);
        // BUG-P1-25: Count only remaining uninvoiced/unreturned SO exposure so invoiced orders don't double-count with Finance AR
        var exposure = _orders.Values
            .Where(o => o.TenantId == tenantId
                && o.CustomerId == customerId
                && (!excludeOrderId.HasValue || o.Id != excludeOrderId.Value)
                && o.Status is SalesOrderStatus.Confirmed or SalesOrderStatus.PartiallyDelivered or SalesOrderStatus.FullyDelivered)
            .Sum(ComputeRemainingUninvoicedExposure);
        return Task.FromResult(exposure);
    }

    public Task<DeliveryOrder?> GetDeliveryByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _deliveries.Values.FirstOrDefault(d => d.TenantId == tenantId && string.Equals(d.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task SaveDeliveryAsync(DeliveryOrder delivery, CancellationToken ct = default)
    {
        _deliveries[delivery.Id] = delivery;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DeliveryOrder>> ListDeliveriesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DeliveryOrder>>(tenantId == Guid.Empty ? [] : _deliveries.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.DocNumber).ToList());

    public Task<SalesInvoice?> GetInvoiceByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _invoices.Values.FirstOrDefault(i => i.TenantId == tenantId && string.Equals(i.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task SaveInvoiceAsync(SalesInvoice invoice, CancellationToken ct = default)
    {
        _invoices[invoice.Id] = invoice;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SalesInvoice>>(tenantId == Guid.Empty ? [] : _invoices.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.DocNumber).ToList());

    public Task<SalesReturn?> GetReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _returns.Values.FirstOrDefault(r => r.TenantId == tenantId && string.Equals(r.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task SaveReturnAsync(SalesReturn salesReturn, CancellationToken ct = default)
    {
        _returns[salesReturn.Id] = salesReturn;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SalesReturn>> ListReturnsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SalesReturn>>(tenantId == Guid.Empty ? [] : _returns.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.DocNumber).ToList());

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        _outbox.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OutboxMessage>>(tenantId == Guid.Empty ? [] : _outbox.Where(m => m.TenantId == tenantId).ToList());

    private static decimal ComputeRemainingUninvoicedExposure(SalesOrder o)
    {
        var uninvoicedSubtotal = o.Lines.Sum(l =>
        {
            var openQty = Math.Max(0m, l.OrderedQty - l.InvoicedQty - l.ReturnedQty);
            return Math.Round(openQty * l.UnitPrice * (1m - l.DiscountPercent / 100m), 4, MidpointRounding.AwayFromZero);
        });
        return Math.Round(uninvoicedSubtotal * (1m + o.TaxRatePercent / 100m), 4, MidpointRounding.AwayFromZero);
    }
}
