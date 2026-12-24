using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Procurement.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class ProcurementPolicyRow
{
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public decimal ApprovalThresholdAmount { get; set; }
    public decimal PriceVarianceTolerancePercent { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class PurchaseRequisitionRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid BranchId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string Status { get; set; } = "SUBMITTED";
    public string? Notes { get; set; }
    public string LinesJson { get; set; } = "[]";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public long Version { get; set; }
}

public sealed class PurchaseOrderRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid? RequisitionId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "IDR";
    public decimal ExchangeRate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal BaseTotalAmount { get; set; }
    public PurchaseOrderStatus Status { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? CloseReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public long Version { get; set; }
}

public sealed class PurchaseOrderLineRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid ProductId { get; set; }
    public decimal OrderedQty { get; set; }
    public decimal ReceivedQty { get; set; }
    public decimal InvoicedQty { get; set; }
    public decimal ReturnedQty { get; set; }
    public decimal UnitPrice { get; set; }
    public int LineOrder { get; set; }
}

public sealed class GoodsReceiptRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string LinesJson { get; set; } = "[]";
    public string ReceivedBy { get; set; } = string.Empty;
    public DateTimeOffset ReceivedAtUtc { get; set; }
}

public sealed class SupplierInvoiceRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid SupplierId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public string SupplierInvoiceNo { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "IDR";
    public decimal ExchangeRate { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal BaseTotalAmount { get; set; }
    public decimal PriceVariance { get; set; }
    public SupplierInvoiceStatus Status { get; set; }
    public string LinesJson { get; set; } = "[]";
    public string? VarianceApprovedBy { get; set; }
    public string? VarianceReason { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PurchaseReturnRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public string DocNumber { get; set; } = string.Empty;
    public decimal TotalDebitAmount { get; set; }
    public string CurrencyCode { get; set; } = "IDR";
    public string Reason { get; set; } = string.Empty;
    public string LinesJson { get; set; } = "[]";
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class ProcurementPolicyRowConfiguration : IEntityTypeConfiguration<ProcurementPolicyRow>
{
    public void Configure(EntityTypeBuilder<ProcurementPolicyRow> b)
    {
        b.ToTable("policies", "procurement");
        b.HasKey(x => new { x.TenantId, x.LegalEntityId });
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.ApprovalThresholdAmount).HasColumnName("approval_threshold_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.PriceVarianceTolerancePercent).HasColumnName("price_variance_tolerance_pct").HasColumnType("numeric(9,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
    }
}

public sealed class PurchaseRequisitionRowConfiguration : IEntityTypeConfiguration<PurchaseRequisitionRow>
{
    public void Configure(EntityTypeBuilder<PurchaseRequisitionRow> b)
    {
        b.ToTable("purchase_requisitions", "procurement");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
        b.Property(x => x.Notes).HasColumnName("notes");
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class PurchaseOrderRowConfiguration : IEntityTypeConfiguration<PurchaseOrderRow>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderRow> b)
    {
        b.ToTable("purchase_orders", "procurement");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.SupplierId).HasColumnName("supplier_id");
        b.Property(x => x.RequisitionId).HasColumnName("requisition_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.ExchangeRate).HasColumnName("exchange_rate").HasColumnType("numeric(18,6)");
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.BaseTotalAmount).HasColumnName("base_total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ApprovedBy).HasColumnName("approved_by").HasMaxLength(128);
        b.Property(x => x.ApprovedAtUtc).HasColumnName("approved_at_utc");
        b.Property(x => x.CloseReason).HasColumnName("close_reason");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
    }
}

public sealed class PurchaseOrderLineRowConfiguration : IEntityTypeConfiguration<PurchaseOrderLineRow>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLineRow> b)
    {
        b.ToTable("purchase_order_lines", "procurement");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.PurchaseOrderId).HasColumnName("purchase_order_id");
        b.Property(x => x.ProductId).HasColumnName("product_id");
        b.Property(x => x.OrderedQty).HasColumnName("ordered_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.ReceivedQty).HasColumnName("received_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.InvoicedQty).HasColumnName("invoiced_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.ReturnedQty).HasColumnName("returned_qty").HasColumnType("numeric(18,6)");
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,4)");
        b.Property(x => x.LineOrder).HasColumnName("line_order");
    }
}

public sealed class GoodsReceiptRowConfiguration : IEntityTypeConfiguration<GoodsReceiptRow>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptRow> b)
    {
        b.ToTable("goods_receipts", "procurement");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.PurchaseOrderId).HasColumnName("purchase_order_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.ReceivedBy).HasColumnName("received_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.ReceivedAtUtc).HasColumnName("received_at_utc");
    }
}

public sealed class SupplierInvoiceRowConfiguration : IEntityTypeConfiguration<SupplierInvoiceRow>
{
    public void Configure(EntityTypeBuilder<SupplierInvoiceRow> b)
    {
        b.ToTable("supplier_invoices", "procurement");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.PurchaseOrderId).HasColumnName("purchase_order_id");
        b.Property(x => x.SupplierId).HasColumnName("supplier_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.SupplierInvoiceNo).HasColumnName("supplier_invoice_no").HasMaxLength(128).IsRequired();
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.ExchangeRate).HasColumnName("exchange_rate").HasColumnType("numeric(18,6)");
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.BaseTotalAmount).HasColumnName("base_total_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.PriceVariance).HasColumnName("price_variance").HasColumnType("numeric(18,4)");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.VarianceApprovedBy).HasColumnName("variance_approved_by").HasMaxLength(128);
        b.Property(x => x.VarianceReason).HasColumnName("variance_reason");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class PurchaseReturnRowConfiguration : IEntityTypeConfiguration<PurchaseReturnRow>
{
    public void Configure(EntityTypeBuilder<PurchaseReturnRow> b)
    {
        b.ToTable("purchase_returns", "procurement");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.PurchaseOrderId).HasColumnName("purchase_order_id");
        b.Property(x => x.DocNumber).HasColumnName("doc_number").HasMaxLength(64).IsRequired();
        b.Property(x => x.TotalDebitAmount).HasColumnName("total_debit_amount").HasColumnType("numeric(18,4)");
        b.Property(x => x.CurrencyCode).HasColumnName("currency_code").HasMaxLength(3).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").IsRequired();
        b.Property(x => x.LinesJson).HasColumnName("lines_json").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
    }
}
