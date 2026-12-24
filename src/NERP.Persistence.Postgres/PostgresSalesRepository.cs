using NERP.Domain.Shared;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresSalesRepository(PostgresDocumentStore store) : ISalesRepository
{
    private const string Mod = "sales";

    public async Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default)
    {
        var normalized = docType.Trim().ToUpperInvariant();
        var seq = await store.NextSequenceAsync(tenantId, $"SALES:{legalEntityId:D}:{normalized}:{fiscalYear}", ct);
        return $"{normalized}-{fiscalYear}-{seq:D6}";
    }

    public async Task<SalesPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        var existing = await store.GetByIdAsync<SalesPolicy>(tenantId, Mod, "policy", legalEntityId.ToString("D"), ct);
        if (existing is not null) return existing;

        var defaultPolicy = new SalesPolicy(tenantId, legalEntityId, 10m, 0m, "IDR");
        await SavePolicyAsync(defaultPolicy, ct);
        return defaultPolicy;
    }

    public Task SavePolicyAsync(SalesPolicy policy, CancellationToken ct = default) =>
        store.UpsertAsync(policy.TenantId, Mod, "policy", policy.LegalEntityId.ToString("D"), policy, ct: ct);

    public Task SaveQuotationAsync(SalesQuotation quotation, CancellationToken ct = default) =>
        store.UpsertAsync(quotation.TenantId, Mod, "quotation", quotation.Id.ToString("D"), quotation, ct: ct);

    public Task<SalesQuotation?> GetQuotationAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<SalesQuotation>(tenantId, Mod, "quotation", id.ToString("D"), ct);

    public Task SaveOrderAsync(SalesOrder order, CancellationToken ct = default) =>
        store.UpsertAsync(order.TenantId, Mod, "order", order.Id.ToString("D"), order, naturalKey: order.DocNumber, parentId: order.CustomerId.ToString("D"), ct: ct);

    public Task<SalesOrder?> GetOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<SalesOrder>(tenantId, Mod, "order", id.ToString("D"), ct);

    public async Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<SalesOrder>(tenantId, Mod, "order", ct)).OrderBy(x => x.DocNumber).ToList();

    public async Task<decimal> GetOpenSalesOrderExposureAsync(Guid tenantId, Guid customerId, Guid? excludeOrderId = null, CancellationToken ct = default)
    {
        var orders = await store.ListByParentAsync<SalesOrder>(tenantId, Mod, "order", customerId.ToString("D"), ct);
        return orders
            .Where(o => (!excludeOrderId.HasValue || o.Id != excludeOrderId.Value)
                        && o.Status is SalesOrderStatus.Confirmed or SalesOrderStatus.PartiallyDelivered or SalesOrderStatus.FullyDelivered)
            .Sum(o =>
            {
                var uninvoicedSubtotal = o.Lines.Sum(l =>
                {
                    var openQty = Math.Max(0m, l.OrderedQty - l.InvoicedQty - l.ReturnedQty);
                    return Math.Round(openQty * l.UnitPrice * (1m - l.DiscountPercent / 100m), 4, MidpointRounding.AwayFromZero);
                });
                return Math.Round(uninvoicedSubtotal * (1m + o.TaxRatePercent / 100m), 4, MidpointRounding.AwayFromZero);
            });
    }

    public Task<DeliveryOrder?> GetDeliveryByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<DeliveryOrder>(tenantId, Mod, "delivery", idempotencyKey, ct);

    public Task SaveDeliveryAsync(DeliveryOrder delivery, CancellationToken ct = default) =>
        store.UpsertAsync(delivery.TenantId, Mod, "delivery", delivery.Id.ToString("D"), delivery, naturalKey: delivery.IdempotencyKey, ct: ct);

    public Task<SalesInvoice?> GetInvoiceByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        string.IsNullOrWhiteSpace(idempotencyKey)
            ? Task.FromResult<SalesInvoice?>(null)
            : store.GetByNaturalKeyAsync<SalesInvoice>(tenantId, Mod, "invoice", idempotencyKey.Trim(), ct);

    public Task SaveInvoiceAsync(SalesInvoice invoice, CancellationToken ct = default) =>
        store.UpsertAsync(
            invoice.TenantId,
            Mod,
            "invoice",
            invoice.Id.ToString("D"),
            invoice,
            naturalKey: string.IsNullOrWhiteSpace(invoice.IdempotencyKey) ? null : invoice.IdempotencyKey.Trim(),
            ct: ct);

    public Task<SalesReturn?> GetReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        string.IsNullOrWhiteSpace(idempotencyKey)
            ? Task.FromResult<SalesReturn?>(null)
            : store.GetByNaturalKeyAsync<SalesReturn>(tenantId, Mod, "return", idempotencyKey.Trim(), ct);

    public Task SaveReturnAsync(SalesReturn salesReturn, CancellationToken ct = default) =>
        store.UpsertAsync(
            salesReturn.TenantId,
            Mod,
            "return",
            salesReturn.Id.ToString("D"),
            salesReturn,
            naturalKey: string.IsNullOrWhiteSpace(salesReturn.IdempotencyKey) ? null : salesReturn.IdempotencyKey.Trim(),
            ct: ct);

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default) =>
        store.EnqueueOutboxAsync(message, ct);

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        store.ListOutboxAsync(tenantId, ct);
}
