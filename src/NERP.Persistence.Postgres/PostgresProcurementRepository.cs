using NERP.Domain.Shared;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Procurement.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresProcurementRepository(PostgresDocumentStore store) : IProcurementRepository
{
    private const string Mod = "procurement";

    public async Task<string> NextDocumentNumberAsync(Guid tenantId, Guid legalEntityId, string docType, int fiscalYear, CancellationToken ct = default)
    {
        var normalized = docType.Trim().ToUpperInvariant();
        var seq = await store.NextSequenceAsync(tenantId, $"PROC:{legalEntityId:D}:{normalized}:{fiscalYear}", ct);
        return $"{normalized}-{fiscalYear}-{seq:D6}";
    }

    public async Task<ProcurementPolicy> GetPolicyAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        var existing = await store.GetByIdAsync<ProcurementPolicy>(tenantId, Mod, "policy", legalEntityId.ToString("D"), ct);
        if (existing is not null) return existing;

        var defaultPolicy = new ProcurementPolicy(tenantId, legalEntityId, 10_000_000m, 2.0m, "IDR");
        await SavePolicyAsync(defaultPolicy, ct);
        return defaultPolicy;
    }

    public Task SavePolicyAsync(ProcurementPolicy policy, CancellationToken ct = default) =>
        store.UpsertAsync(policy.TenantId, Mod, "policy", policy.LegalEntityId.ToString("D"), policy, ct: ct);

    public Task SaveRequisitionAsync(PurchaseRequisition requisition, CancellationToken ct = default) =>
        store.UpsertAsync(requisition.TenantId, Mod, "requisition", requisition.Id.ToString("D"), requisition, ct: ct);

    public Task<PurchaseRequisition?> GetRequisitionAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<PurchaseRequisition>(tenantId, Mod, "requisition", id.ToString("D"), ct);

    public Task SavePurchaseOrderAsync(PurchaseOrder po, CancellationToken ct = default) =>
        store.UpsertAsync(po.TenantId, Mod, "purchase_order", po.Id.ToString("D"), po, naturalKey: po.DocNumber, ct: ct);

    public Task<PurchaseOrder?> GetPurchaseOrderAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<PurchaseOrder>(tenantId, Mod, "purchase_order", id.ToString("D"), ct);

    public async Task<IReadOnlyList<PurchaseOrder>> ListPurchaseOrdersAsync(Guid tenantId, CancellationToken ct = default) =>
        (await store.ListAsync<PurchaseOrder>(tenantId, Mod, "purchase_order", ct)).OrderBy(x => x.DocNumber).ToList();

    public Task<GoodsReceipt?> GetGoodsReceiptByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<GoodsReceipt>(tenantId, Mod, "goods_receipt", idempotencyKey, ct);

    public Task SaveGoodsReceiptAsync(GoodsReceipt grn, CancellationToken ct = default) =>
        store.UpsertAsync(grn.TenantId, Mod, "goods_receipt", grn.Id.ToString("D"), grn, naturalKey: grn.IdempotencyKey, ct: ct);

    public Task<SupplierInvoice?> GetSupplierInvoiceAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<SupplierInvoice>(tenantId, Mod, "supplier_invoice", id.ToString("D"), ct);

    public Task<SupplierInvoice?> GetSupplierInvoiceByNumberAsync(Guid tenantId, Guid poId, string supplierInvoiceNo, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<SupplierInvoice>(tenantId, Mod, "supplier_invoice", $"{poId:D}:{supplierInvoiceNo.Trim().ToUpperInvariant()}", ct);

    public Task SaveSupplierInvoiceAsync(SupplierInvoice invoice, CancellationToken ct = default) =>
        store.UpsertAsync(invoice.TenantId, Mod, "supplier_invoice", invoice.Id.ToString("D"), invoice, naturalKey: $"{invoice.PurchaseOrderId:D}:{invoice.SupplierInvoiceNo.Trim().ToUpperInvariant()}", ct: ct);

    public Task<PurchaseReturn?> GetPurchaseReturnByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        string.IsNullOrWhiteSpace(idempotencyKey)
            ? Task.FromResult<PurchaseReturn?>(null)
            : store.GetByNaturalKeyAsync<PurchaseReturn>(tenantId, Mod, "purchase_return", idempotencyKey.Trim(), ct);

    public Task SavePurchaseReturnAsync(PurchaseReturn purchaseReturn, CancellationToken ct = default) =>
        store.UpsertAsync(
            purchaseReturn.TenantId,
            Mod,
            "purchase_return",
            purchaseReturn.Id.ToString("D"),
            purchaseReturn,
            naturalKey: string.IsNullOrWhiteSpace(purchaseReturn.IdempotencyKey) ? null : purchaseReturn.IdempotencyKey.Trim(),
            ct: ct);

    public Task EnqueueOutboxAsync(OutboxMessage message, CancellationToken ct = default) =>
        store.EnqueueOutboxAsync(message, ct);

    public Task<IReadOnlyList<OutboxMessage>> ListOutboxAsync(Guid tenantId, CancellationToken ct = default) =>
        store.ListOutboxAsync(tenantId, ct);
}
