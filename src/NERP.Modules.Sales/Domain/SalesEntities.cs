using NERP.Domain.Shared;

namespace NERP.Modules.Sales.Domain;

public enum QuotationStatus
{
    Open,
    Converted,
    Expired
}

public enum SalesOrderStatus
{
    PendingDiscountApproval,
    CreditHold,
    Confirmed,
    PartiallyDelivered,
    FullyDelivered,
    Cancelled
}

public enum ReturnCondition
{
    RestockOnHand,
    Damaged
}

public sealed record SalesPolicy(
    Guid TenantId,
    Guid LegalEntityId,
    decimal MaxDiscountPercent,
    decimal DefaultTaxRatePercent,
    string CurrencyCode) : ITenantScoped;

public sealed record SalesLine(
    Guid ProductId,
    decimal OrderedQty,
    decimal DeliveredQty,
    decimal InvoicedQty,
    decimal ReturnedQty,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal NetLineAmount,
    string? LotNo = null);

public sealed record SalesQuotation(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid BranchId,
    Guid WarehouseId,
    Guid CustomerId,
    Guid PriceListId,
    string DocNumber,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal SubtotalAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    QuotationStatus Status,
    DateTimeOffset ValidUntilUtc,
    Guid? ConvertedSalesOrderId,
    IReadOnlyList<SalesLine> Lines,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record SalesOrder(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid BranchId,
    Guid WarehouseId,
    Guid CustomerId,
    Guid PriceListId,
    Guid? QuotationId,
    string DocNumber,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal SubtotalAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    SalesOrderStatus Status,
    IReadOnlyList<SalesLine> Lines,
    string? DiscountApprovedBy,
    string? CreditOverrideBy,
    string? CreditOverrideReason,
    string? CancelReason,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    long Version) : ITenantScoped, IOptimisticConcurrency;

public sealed record DeliveryOrderLine(Guid ProductId, decimal DeliveredQty, string? LotNo = null);

public sealed record DeliveryOrder(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid WarehouseId,
    Guid SalesOrderId,
    string DocNumber,
    string IdempotencyKey,
    IReadOnlyList<DeliveryOrderLine> Lines,
    string DispatchedBy,
    DateTimeOffset DispatchedAtUtc) : ITenantScoped;

public sealed record SalesInvoiceLine(Guid ProductId, decimal InvoicedQty, decimal UnitPrice, decimal DiscountPercent, decimal NetLineAmount);

public sealed record SalesInvoice(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid SalesOrderId,
    Guid CustomerId,
    string DocNumber,
    string CurrencyCode,
    decimal SubtotalAmount,
    decimal TaxRatePercent,
    decimal TaxAmount,
    decimal TotalAmount,
    IReadOnlyList<SalesInvoiceLine> Lines,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    string? IdempotencyKey = null) : ITenantScoped;

public sealed record SalesReturnLine(Guid ProductId, decimal ReturnedQty, decimal UnitPrice, ReturnCondition Condition, string? LotNo = null);

public sealed record SalesReturn(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    Guid WarehouseId,
    Guid SalesOrderId,
    string DocNumber,
    decimal TotalCreditAmount,
    string CurrencyCode,
    string Reason,
    IReadOnlyList<SalesReturnLine> Lines,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    string? IdempotencyKey = null) : ITenantScoped;
