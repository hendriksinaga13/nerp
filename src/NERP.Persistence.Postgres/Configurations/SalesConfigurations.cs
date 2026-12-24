using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Sales.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class SalesPolicyRow
{
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public decimal MaxDiscountPercent { get; set; }
    public decimal DefaultTaxRatePercent { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class SalesQuotationRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid PriceListId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "IDR";
    public decimal TaxRatePercent { get; set; }
    public decimal SubtotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public QuotationStatus Status { get; set; }
    public DateTimeOffset ValidUntilUtc { get; set; }
    public Guid? ConvertedSalesOrderId { get; set; }
    public string LinesJson { get; set; } = "[]";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public long Version { get; set; }
}

public sealed class SalesOrderRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid PriceListId { get; set; }
    public Guid? QuotationId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "IDR";
    public decimal TaxRatePercent { get; set; }
    public decimal SubtotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public SalesOrderStatus Status { get; set; }
    public string? CreditOverrideBy { get; set; }
    public string? CreditOverrideReason { get; set; }
    public string? DiscountApprovedBy { get; set; }
    public string? CancelReason { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public long Version { get; set; }
}

public sealed class SalesOrderLineRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid ProductId { get; set; }
    public decimal OrderedQty { get; set; }
    public decimal DeliveredQty { get; set; }
    public decimal InvoicedQty { get; set; }
    public decimal ReturnedQty { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal NetLineAmount { get; set; }
    public string? LotNo { get; set; }
    public int LineOrder { get; set; }
}

public sealed class DeliveryOrderRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid SalesOrderId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string LinesJson { get; set; } = "[]";
    public string DispatchedBy { get; set; } = string.Empty;
    public DateTimeOffset DispatchedAtUtc { get; set; }
}

public sealed class SalesInvoiceRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid CustomerId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "IDR";
    public decimal SubtotalAmount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string LinesJson { get; set; } = "[]";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class SalesReturnRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid SalesOrderId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public decimal TotalCreditAmount { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public string Reason { get; set; } = string.Empty;
    public string LinesJson { get; set; } = "[]";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class SalesPolicyRowConfiguration : IEntityTypeConfiguration<SalesPolicyRow>
{
    public void Configure(EntityTypeBuilder<SalesPolicyRow> b)
    {
        b.ToTable("policies", "sales");
        b.HasKey(x => new { x.TenantId, x.LegalEntityId });
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.MaxDiscountPercent).HasColumnName("max_discount_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.DefaultTaxRatePercent).HasColumnName("default_tax_rate_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class SalesQuotationRowConfiguration : IEntityTypeConfiguration<SalesQuotationRow>
{
    public void Configure(EntityTypeBuilder<SalesQuotationRow> b)
    {
        b.ToTable("sales_quotations", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.TaxRatePercent).HasColumnName("tax_rate_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.SubtotalAmount).HasColumnName("subtotal_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ValidUntilUtc).HasColumnName("valid_until_utc");
        b.Property(x => x.ConvertedSalesOrderId).HasColumnName("converted_so_id");
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class SalesOrderRowConfiguration : IEntityTypeConfiguration<SalesOrderRow>
{
    public void Configure(EntityTypeBuilder<SalesOrderRow> b)
    {
        b.ToTable("sales_orders", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id");
        b.Property(x => x.QuotationId).HasColumnName("quotation_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.TaxRatePercent).HasColumnName("tax_rate_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.SubtotalAmount).HasColumnName("subtotal_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.CreditOverrideBy).HasColumnName("credit_override_by").HasMaxLength(128);
        b.Property(x => x.CreditOverrideReason).HasColumnName("credit_override_reason");
        b.Property(x => x.DiscountApprovedBy).HasColumnName("discount_approved_by").HasMaxLength(128);
        b.Property(x => x.CancelReason).HasColumnName("cancel_reason");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class SalesOrderLineRowConfiguration : IEntityTypeConfiguration<SalesOrderLineRow>
{
    public void Configure(EntityTypeBuilder<SalesOrderLineRow> b)
    {
        b.ToTable("sales_order_lines", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.SalesOrderId).HasColumnName("sales_order_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.OrderedQty).HasColumnName("ordered_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.DeliveredQty).HasColumnName("delivered_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.InvoicedQty).HasColumnName("invoiced_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.ReturnedQty).HasColumnName("returned_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.DiscountPercent).HasColumnName("discount_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.NetLineAmount).HasColumnName("net_line_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.LotNo).HasColumnName("lot_no").HasMaxLength(128);
        b.Property(x => x.LineOrder).HasColumnName("line_order");
    }
}

public sealed class DeliveryOrderRowConfiguration : IEntityTypeConfiguration<DeliveryOrderRow>
{
    public void Configure(EntityTypeBuilder<DeliveryOrderRow> b)
    {
        b.ToTable("delivery_orders", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.SalesOrderId).HasColumnName("sales_order_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.DispatchedBy).HasColumnName("dispatched_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.DispatchedAtUtc).HasColumnName("dispatched_at_utc");
    }
}

public sealed class SalesInvoiceRowConfiguration : IEntityTypeConfiguration<SalesInvoiceRow>
{
    public void Configure(EntityTypeBuilder<SalesInvoiceRow> b)
    {
        b.ToTable("sales_invoices", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.SalesOrderId).HasColumnName("sales_order_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.SubtotalAmount).HasColumnName("subtotal_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TaxRatePercent).HasColumnName("tax_rate_percent").HasColumnType("numeric(9,4)");
        b.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
    }
}

public sealed class SalesReturnRowConfiguration : IEntityTypeConfiguration<SalesReturnRow>
{
    public void Configure(EntityTypeBuilder<SalesReturnRow> b)
    {
        b.ToTable("sales_returns", "sales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.SalesOrderId).HasColumnName("sales_order_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.TotalCreditAmount).HasColumnName("total_credit_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").IsRequired();
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
    }
}
