using NERP.Domain.Shared;

namespace NERP.Modules.Procurement.Domain;

public enum PurchaseOrderStatus
{
    PendingApproval,
    Approved,
    PartiallyReceived,
    FullyReceived,
    ClosedShort,
    Cancelled
}

public enum SupplierInvoiceStatus
{
    MatchedApproved,
    BlockedVariance,
    VarianceApproved
}

public sealed record ProcurementPolicy(
    Guid TenantId,
    Guid LegalEntityId,
    decimal ApprovalThresholdAmount,
    decimal PriceVarianceTolerancePercent,
    string CurrencyCode) : ITenantScoped;

public sealed record RequisitionLine(Guid ProductId, decimal Qty, decimal EstimatedUnitPrice);

public sealed record PurchaseRequisition(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid BranchId,
    string DocNumber,
    IReadOnlyList<RequisitionLine> Lines,
    string? Notes,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record PurchaseOrderLine(
    Guid ProductId,
    decimal OrderedQty,
    decimal ReceivedQty,
    decimal InvoicedQty,
    decimal ReturnedQty,
    decimal UnitPrice);

public sealed record PurchaseOrder(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid BranchId,
    Guid WarehouseId,
    Guid SupplierId,
    Guid? RequisitionId,
    string DocNumber,
    string CurrencyCode,
    decimal ExchangeRate,
    decimal TotalAmount,
    decimal BaseTotalAmount,
    PurchaseOrderStatus Status,
    IReadOnlyList<PurchaseOrderLine> Lines,
    string CreatedBy,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? CloseReason,
    DateTimeOffset CreatedAtUtc,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record GoodsReceiptLine(Guid ProductId, decimal ReceivedQty, decimal UnitCost, string? LotNo = null);

public sealed record GoodsReceipt(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid WarehouseId,
    Guid PurchaseOrderId,
    string DocNumber,
    string IdempotencyKey,
    IReadOnlyList<GoodsReceiptLine> Lines,
    string ReceivedBy,
    DateTimeOffset ReceivedAtUtc) : ITenantScoped;

public sealed record SupplierInvoiceLine(Guid ProductId, decimal InvoicedQty, decimal InvoicedUnitPrice, decimal PoUnitPrice, decimal LineVariance);

public sealed record SupplierInvoice(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid PurchaseOrderId,
    Guid SupplierId,
    string DocNumber,
    string SupplierInvoiceNo,
    string CurrencyCode,
    decimal ExchangeRate,
    decimal TotalAmount,
    decimal BaseTotalAmount,
    decimal TotalPriceVariance,
    SupplierInvoiceStatus Status,
    IReadOnlyList<SupplierInvoiceLine> Lines,
    string? VarianceApprovedBy,
    string? VarianceReason,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record PurchaseReturnLine(Guid ProductId, decimal ReturnedQty, decimal UnitCost, string? LotNo = null);

public sealed record PurchaseReturn(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid WarehouseId,
    Guid PurchaseOrderId,
    string DocNumber,
    decimal TotalDebitAmount,
    string CurrencyCode,
    string Reason,
    IReadOnlyList<PurchaseReturnLine> Lines,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    string? IdempotencyKey = null) : ITenantScoped;
