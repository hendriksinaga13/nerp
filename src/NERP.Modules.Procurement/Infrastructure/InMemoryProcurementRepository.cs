using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Procurement.Domain;

namespace NERP.Modules.Procurement.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated Procurement repository mirroring PostgreSQL RLS semantics.
/// </summary>
public sealed class InMemoryProcurementRepository : IProcurementRepository
{
    private readonly ConcurrentDictionary<string, long> _sequences = new();
    private readonly ConcurrentDictionary<string, ProcurementPolicy> _policies = new();
    private readonly ConcurrentDictionary<Guid, PurchaseRequisition> _requisitions = new();
    private readonly ConcurrentDictionary<Guid, PurchaseOrder> _purchaseOrders = new();
    private readonly ConcurrentDictionary<Guid, GoodsReceipt> _goodsReceipts = new();
    private readonly ConcurrentDictionary<Guid, SupplierInvoice> _invoices = new();
    private readonly ConcurrentDictionary<Guid, PurchaseReturn> _returns = new();
    private readonly ConcurrentQueue<OutboxMessage> _outbox = new();

    public Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default)
    {
        var key = $"{tenantId}:{legalEntityId}:{docType}:{fiscalYear}";
        var seq = _sequences.AddOrUpdate(key, 1, (_, current) => current + 1);
        return Task.FromResult($"{docType.ToUpperInvariant()}-{fiscalYear}-{seq:D6}");
    }

    public Task<ProcurementPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        var key = $"{tenantId}:{legalEntityId}";
        var policy = _policies.GetOrAdd(key, _ => new ProcurementPolicy(tenantId, legalEntityId, 10_000_000m, 2.0m, "IDR"));
        return Task.FromResult(policy);
    }

    public Task SavePolicyAsync(ProcurementPolicy policy, CancellationToken ct = default)
    {
        _policies[$"{policy.TenantId}:{policy.LegalEntityId}"] = policy;
        return Task.CompletedTask;
    }

    public Task SaveRequisitionAsync(PurchaseRequisition requisition, CancellationToken ct = default)
    {
        _requisitions[requisition.Id] = requisition;
        return Task.CompletedTask;
    }

    public Task<PurchaseRequisition?> GetRequisitionAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _requisitions.TryGetValue(id, out var pr) && pr.TenantId == tenantId ? pr : null);

    public Task SavePurchaseOrderAsync(PurchaseOrder po, CancellationToken ct = default)
    {
        _purchaseOrders[po.Id] = po;
        return Task.CompletedTask;
    }

    public Task<PurchaseOrder?> GetPurchaseOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _purchaseOrders.TryGetValue(id, out var po) && po.TenantId == tenantId ? po : null);

    public Task<IReadOnlyList<PurchaseOrder>> ListPurchaseOrdersAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PurchaseOrder>>(tenantId == Guid.Empty ? [] : _purchaseOrders.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.DocNumber).ToList());

    public Task<GoodsReceipt?> GetGoodsReceiptByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _goodsReceipts.Values.FirstOrDefault(g => g.TenantId == tenantId && string.Equals(g.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task SaveGoodsReceiptAsync(GoodsReceipt grn, CancellationToken ct = default)
    {
        _goodsReceipts[grn.Id] = grn;
        return Task.CompletedTask;
    }

    public Task<SupplierInvoice?> GetSupplierInvoiceAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _invoices.TryGetValue(id, out var inv) && inv.TenantId == tenantId ? inv : null);

    public Task<SupplierInvoice?> GetSupplierInvoiceByNumberAsync(Guid tenantId, Guid poId, string supplierInvoiceNo, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _invoices.Values.FirstOrDefault(i =>
            i.TenantId == tenantId && i.PurchaseOrderId == poId && string.Equals(i.SupplierInvoiceNo, supplierInvoiceNo, StringComparison.OrdinalIgnoreCase)));

    public Task SaveSupplierInvoiceAsync(SupplierInvoice invoice, CancellationToken ct = default)
    {
        _invoices[invoice.Id] = invoice;
        return Task.CompletedTask;
    }

    public Task<PurchaseReturn?> GetPurchaseReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _returns.Values.FirstOrDefault(r =>
            r.TenantId == tenantId && string.Equals(r.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task SavePurchaseReturnAsync(PurchaseReturn purchaseReturn, CancellationToken ct = default)
    {
        _returns[purchaseReturn.Id] = purchaseReturn;
        return Task.CompletedTask;
    }

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default)
    {
        _outbox.Enqueue(message);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<OutboxMessage>>(tenantId == Guid.Empty ? [] : _outbox.Where(m => m.TenantId == tenantId).ToList());
}
