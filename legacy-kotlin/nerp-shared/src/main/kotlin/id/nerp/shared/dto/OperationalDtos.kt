package id.nerp.shared.dto

import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Money
import kotlinx.serialization.Serializable

// =============================================================================
// Module 04: Inventory & Warehouse
// =============================================================================

@Serializable
enum class StockValuationStrategy { FEFO, FIFO }

@Serializable
enum class InventoryMovementType {
    PURCHASE_IN,
    PURCHASE_RETURN_OUT,
    SALE_RESERVE,
    SALE_RELEASE,
    SALE_OUT,
    SALE_RETURN_IN,
    TRANSFER_OUT,
    TRANSFER_IN,
    ADJUSTMENT_IN,
    ADJUSTMENT_OUT,
}

@Serializable
data class StockBatchDto(
    val id: String,
    val warehouseId: String,
    val warehouseCode: String,
    val productId: String,
    val productSku: String,
    val productName: String,
    val batchNo: String,
    val expiredDate: String?,
    val unitCost: Money,
    val onHandQty: String,
    val reservedQty: String,
    val availableQty: String,
    val valuationAmount: Money,
)

@Serializable
data class InventoryLedgerDto(
    val id: String,
    val occurredAt: String,
    val warehouseId: String,
    val productId: String,
    val batchId: String?,
    val batchNo: String?,
    val movementType: InventoryMovementType,
    val qtyDeltaBase: String,
    val reservedDeltaBase: String,
    val unitCost: Money,
    val totalCost: Money,
    val balanceAfterBase: String,
    val referenceType: String,
    val referenceNo: String,
    val notes: String?,
)

@Serializable
data class CreateStockTransferRequest(
    val sourceWarehouseId: String,
    val destinationWarehouseId: String,
    val transferDate: String, // YYYY-MM-DD
    val strategy: StockValuationStrategy = StockValuationStrategy.FEFO,
    val notes: String? = null,
    val items: List<StockTransferItemRequest>,
)

@Serializable
data class StockTransferItemRequest(
    val productId: String,
    val uomId: String,
    val qty: String,
)

@Serializable
data class StockTransferDto(
    val id: String,
    val transferNo: String,
    val sourceWarehouseId: String,
    val destinationWarehouseId: String,
    val transferDate: String,
    val status: DocumentStatus,
    val totalCost: Money,
    val notes: String?,
)

@Serializable
data class CreateStockAdjustmentRequest(
    val warehouseId: String,
    val adjustmentDate: String,
    val adjustmentKind: String = "OPNAME", // OPNAME / ADJUSTMENT
    val notes: String? = null,
    val items: List<StockAdjustmentItemRequest>,
)

@Serializable
data class StockAdjustmentItemRequest(
    val productId: String,
    val uomId: String,
    val batchNo: String,
    val expiredDate: String? = null,
    val qtyDelta: String, // positive = surplus IN, negative = shortage OUT
    val unitCost: Money = Money.ZERO,
)

@Serializable
data class StockAdjustmentDto(
    val id: String,
    val adjustmentNo: String,
    val warehouseId: String,
    val adjustmentDate: String,
    val adjustmentKind: String,
    val status: DocumentStatus,
    val notes: String?,
)

@Serializable
data class InventoryValuationSummaryDto(
    val totalOnHandBaseQty: String,
    val totalReservedBaseQty: String,
    val totalAvailableBaseQty: String,
    val totalValuationAmount: Money,
    val nearExpiryBatchCount: Int,
    val lowStockProductCount: Int,
)

// =============================================================================
// Module 03: Procurement & Purchasing (P2P + Three-Way Matching)
// =============================================================================

@Serializable
data class CreatePurchaseRequisitionRequest(
    val branchId: String,
    val reqDate: String,
    val notes: String? = null,
    val items: List<PurchaseRequisitionItemRequest>,
)

@Serializable
data class PurchaseRequisitionItemRequest(
    val productId: String,
    val uomId: String,
    val qty: String,
    val estimatedUnitPrice: Money,
)

@Serializable
data class PurchaseRequisitionDto(
    val id: String,
    val prNo: String,
    val branchId: String,
    val reqDate: String,
    val status: DocumentStatus,
    val estimatedTotal: Money,
    val notes: String?,
)

@Serializable
data class CreatePurchaseOrderRequest(
    val branchId: String,
    val warehouseId: String,
    val supplierId: String,
    val prId: String? = null,
    val orderDate: String,
    val expectedDate: String? = null,
    val notes: String? = null,
    val items: List<PurchaseOrderItemRequest>,
)

@Serializable
data class PurchaseOrderItemRequest(
    val productId: String,
    val uomId: String,
    val qty: String,
    val unitPrice: Money,
    val discPercent1: String = "0",
    val discPercent2: String = "0",
    val taxRatePercent: String = "11",
)

@Serializable
data class PurchaseOrderItemDto(
    val id: String,
    val productId: String,
    val productSku: String,
    val productName: String,
    val uomId: String,
    val uomCode: String,
    val orderedQty: String,
    val receivedQty: String,
    val invoicedQty: String,
    val unitPrice: Money,
    val lineTotal: Money,
)

@Serializable
data class PurchaseOrderDto(
    val id: String,
    val poNo: String,
    val branchId: String,
    val warehouseId: String,
    val supplierId: String,
    val supplierName: String,
    val prId: String?,
    val orderDate: String,
    val status: DocumentStatus,
    val subtotal: Money,
    val taxTotal: Money,
    val grandTotal: Money,
    val items: List<PurchaseOrderItemDto>,
)

@Serializable
data class CreateGoodsReceiptRequest(
    val purchaseOrderId: String,
    val receiptDate: String,
    val supplierDeliveryNo: String? = null,
    val notes: String? = null,
    val items: List<GoodsReceiptItemRequest>,
)

@Serializable
data class GoodsReceiptItemRequest(
    val purchaseOrderItemId: String,
    val receivedQty: String,
    val batchNo: String,
    val expiredDate: String? = null,
)

@Serializable
data class GoodsReceiptDto(
    val id: String,
    val grNo: String,
    val purchaseOrderId: String,
    val branchId: String,
    val warehouseId: String,
    val receiptDate: String,
    val status: DocumentStatus,
    val supplierDeliveryNo: String?,
    val totalCost: Money,
)

@Serializable
data class CreatePurchaseInvoiceRequest(
    val purchaseOrderId: String,
    val goodsReceiptId: String,
    val supplierInvoiceNo: String,
    val invoiceDate: String,
    val notes: String? = null,
    val items: List<PurchaseInvoiceItemRequest>,
)

@Serializable
data class PurchaseInvoiceItemRequest(
    val purchaseOrderItemId: String,
    val invoicedQty: String,
    val unitPrice: Money,
)

@Serializable
data class PurchaseInvoiceDto(
    val id: String,
    val piNo: String,
    val supplierInvoiceNo: String,
    val purchaseOrderId: String,
    val goodsReceiptId: String,
    val branchId: String,
    val supplierId: String,
    val invoiceDate: String,
    val dueDate: String,
    val status: DocumentStatus,
    val subtotal: Money,
    val taxTotal: Money,
    val grandTotal: Money,
    val apLedgerId: String?,
)

@Serializable
data class CreatePurchaseReturnRequest(
    val purchaseInvoiceId: String,
    val warehouseId: String,
    val returnDate: String,
    val reason: String,
    val items: List<PurchaseReturnItemRequest>,
)

@Serializable
data class PurchaseReturnItemRequest(
    val productId: String,
    val uomId: String,
    val batchNo: String,
    val qty: String,
    val unitPrice: Money,
)

@Serializable
data class PurchaseReturnDto(
    val id: String,
    val returnNo: String,
    val purchaseInvoiceId: String,
    val returnDate: String,
    val status: DocumentStatus,
    val totalAmount: Money,
)

// =============================================================================
// Module 05: Sales Management (O2C + Credit Limit + Stock Reservation)
// =============================================================================

@Serializable
enum class SalesOrderType { SALES_ORDER, TAKING_ORDER, CANVAS }

@Serializable
data class CreateSalesOrderRequest(
    val branchId: String,
    val warehouseId: String,
    val customerId: String,
    val salesmanId: String? = null,
    val orderType: SalesOrderType = SalesOrderType.SALES_ORDER,
    val orderDate: String,
    val strategy: StockValuationStrategy = StockValuationStrategy.FEFO,
    val notes: String? = null,
    val items: List<SalesOrderItemRequest>,
)

@Serializable
data class SalesOrderItemRequest(
    val productId: String,
    val uomId: String,
    val qty: String,
    val unitPriceOverride: Money? = null, // null -> resolved via Phase 3 Tiered Price Engine
    val discPercent1: String = "0",
    val discPercent2: String = "0",
    val discFlatAmount: Money = Money.ZERO,
    val isBonus: Boolean = false,
)

@Serializable
data class SalesOrderItemDto(
    val id: String,
    val productId: String,
    val productSku: String,
    val productName: String,
    val uomId: String,
    val uomCode: String,
    val orderedQty: String,
    val deliveredQty: String,
    val unitPrice: Money,
    val discountAmount: Money,
    val taxAmount: Money,
    val lineTotal: Money,
    val isBonus: Boolean,
)

@Serializable
data class SalesOrderDto(
    val id: String,
    val soNo: String,
    val branchId: String,
    val warehouseId: String,
    val customerId: String,
    val customerName: String,
    val salesmanId: String?,
    val orderType: SalesOrderType,
    val orderDate: String,
    val status: DocumentStatus,
    val creditApprovalReason: String?,
    val subtotal: Money,
    val discountTotal: Money,
    val taxTotal: Money,
    val grandTotal: Money,
    val items: List<SalesOrderItemDto>,
)

@Serializable
data class CreateDeliveryOrderRequest(
    val salesOrderId: String,
    val deliveryDate: String,
    val driverName: String? = null,
    val vehicleNo: String? = null,
    val notes: String? = null,
    val items: List<DeliveryOrderItemRequest>,
)

@Serializable
data class DeliveryOrderItemRequest(
    val salesOrderItemId: String,
    val deliveredQty: String,
)

@Serializable
data class DeliveryOrderDto(
    val id: String,
    val doNo: String,
    val salesOrderId: String,
    val branchId: String,
    val warehouseId: String,
    val deliveryDate: String,
    val status: DocumentStatus,
    val totalCogs: Money,
    val driverName: String?,
    val vehicleNo: String?,
)

@Serializable
data class CreateSalesInvoiceRequest(
    val salesOrderId: String,
    val deliveryOrderId: String,
    val invoiceDate: String,
    val notes: String? = null,
)

@Serializable
data class SalesInvoiceDto(
    val id: String,
    val siNo: String,
    val salesOrderId: String,
    val deliveryOrderId: String,
    val branchId: String,
    val customerId: String,
    val salesmanId: String?,
    val invoiceDate: String,
    val dueDate: String,
    val status: DocumentStatus,
    val subtotal: Money,
    val discountTotal: Money,
    val taxTotal: Money,
    val grandTotal: Money,
    val totalCogs: Money,
    val arLedgerId: String?,
)

@Serializable
data class CreateSalesReturnRequest(
    val salesInvoiceId: String,
    val warehouseId: String,
    val returnDate: String,
    val reason: String,
    val items: List<SalesReturnItemRequest>,
)

@Serializable
data class SalesReturnItemRequest(
    val productId: String,
    val uomId: String,
    val batchNo: String,
    val expiredDate: String? = null,
    val qty: String,
    val unitPrice: Money,
    val unitCost: Money,
)

@Serializable
data class SalesReturnDto(
    val id: String,
    val returnNo: String,
    val salesInvoiceId: String,
    val returnDate: String,
    val status: DocumentStatus,
    val totalAmount: Money,
)

// =============================================================================
// Module 06 & 07: Account Receivable (AR) & Account Payable (AP)
// =============================================================================

@Serializable
enum class LedgerStatus { OPEN, PARTIAL, PAID }

@Serializable
enum class GiroStatus { PENDING, CLEARED, BOUNCED }

@Serializable
data class ArLedgerDto(
    val id: String,
    val branchId: String,
    val customerId: String,
    val customerName: String,
    val salesInvoiceId: String,
    val invoiceNo: String,
    val invoiceDate: String,
    val dueDate: String,
    val originalAmount: Money,
    val paidAmount: Money,
    val returnCreditAmount: Money,
    val balanceAmount: Money,
    val status: LedgerStatus,
)

@Serializable
data class PaymentAllocationRequest(
    val ledgerId: String,
    val allocatedAmount: Money,
)

@Serializable
data class CreateCustomerPaymentRequest(
    val branchId: String,
    val customerId: String,
    val salesmanId: String? = null,
    val paymentMethodId: String,
    val paymentDate: String,
    val totalAmount: Money,
    val referenceNo: String? = null,
    val giroNo: String? = null,
    val giroDueDate: String? = null,
    val bankName: String? = null,
    val notes: String? = null,
    val allocations: List<PaymentAllocationRequest>,
)

@Serializable
data class CustomerPaymentDto(
    val id: String,
    val paymentNo: String,
    val branchId: String,
    val customerId: String,
    val paymentDate: String,
    val totalAmount: Money,
    val allocatedAmount: Money,
    val overpaymentAmount: Money,
    val giroId: String?,
    val giroStatus: GiroStatus?,
)

@Serializable
data class ApLedgerDto(
    val id: String,
    val branchId: String,
    val supplierId: String,
    val supplierName: String,
    val purchaseInvoiceId: String,
    val invoiceNo: String,
    val invoiceDate: String,
    val dueDate: String,
    val originalAmount: Money,
    val paidAmount: Money,
    val returnDebitAmount: Money,
    val balanceAmount: Money,
    val status: LedgerStatus,
)

@Serializable
data class CreateSupplierPaymentRequest(
    val branchId: String,
    val supplierId: String,
    val paymentMethodId: String,
    val paymentDate: String,
    val totalAmount: Money,
    val referenceNo: String? = null,
    val notes: String? = null,
    val allocations: List<PaymentAllocationRequest>,
)

@Serializable
data class SupplierPaymentDto(
    val id: String,
    val paymentNo: String,
    val branchId: String,
    val supplierId: String,
    val paymentDate: String,
    val totalAmount: Money,
    val allocatedAmount: Money,
    val unallocatedAmount: Money,
)

@Serializable
data class AgingReportDto(
    val asOfDate: String,
    val currentAmount: Money,
    val days1To30: Money,
    val days31To60: Money,
    val days61To90: Money,
    val over90Days: Money,
    val totalOutstanding: Money,
)
