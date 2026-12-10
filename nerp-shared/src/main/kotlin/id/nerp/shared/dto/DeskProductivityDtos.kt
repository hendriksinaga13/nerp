package id.nerp.shared.dto

import kotlinx.serialization.Serializable

@Serializable
enum class PrintableDocType(val label: String, val filePrefix: String) {
    PURCHASE_ORDER("Purchase Order (PO)", "PO"),
    SALES_ORDER("Sales Order (SO)", "SO"),
    DELIVERY_ORDER("Surat Jalan (DO)", "SJ"),
    SALES_INVOICE("Faktur Penjualan (SI)", "SI"),
    PURCHASE_INVOICE("Faktur Pembelian (PI)", "PI"),
    CUSTOMER_PAYMENT("Bukti Penerimaan Pelanggan (AR)", "AR-PAY"),
    SUPPLIER_PAYMENT("Bukti Pembayaran Supplier (AP)", "AP-PAY"),
    PAYROLL_RUN("Rekap & Slip Gaji Payroll", "PAYROLL"),
}

@Serializable
enum class BulkImportEntity(val label: String) {
    PRODUCTS("Produk (3-Satuan)"),
    CUSTOMERS("Pelanggan"),
    SUPPLIERS("Supplier"),
    CHART_OF_ACCOUNTS("Chart of Accounts (CoA)"),
}

@Serializable
data class DeskSearchResultDto(
    val entityType: String,
    val entityId: String,
    val code: String,
    val title: String,
    val subtitle: String,
    val moduleHint: String,
    val printableDocType: PrintableDocType? = null,
)

@Serializable
data class DocumentTimelineEntryDto(
    val id: String,
    val entryType: String, // COMMENT | AUDIT
    val authorName: String,
    val authorUsername: String,
    val summary: String,
    val detail: String? = null,
    val isInternal: Boolean = true,
    val occurredAt: String,
)

@Serializable
data class CreateDocumentCommentRequest(
    val entityType: String,
    val entityId: String,
    val commentText: String,
    val isInternal: Boolean = true,
)

@Serializable
data class CompanyPrintProfileDto(
    val id: String,
    val branchId: String? = null,
    val companyName: String,
    val tagline: String? = null,
    val address: String? = null,
    val phone: String? = null,
    val email: String? = null,
    val taxIdNpwp: String? = null,
    val bankInfo: String? = null,
    val footerNote: String? = null,
)

@Serializable
data class UpsertPrintProfileRequest(
    val branchId: String? = null,
    val companyName: String,
    val tagline: String? = null,
    val address: String? = null,
    val phone: String? = null,
    val email: String? = null,
    val taxIdNpwp: String? = null,
    val bankInfo: String? = null,
    val footerNote: String? = null,
)

@Serializable
data class BulkImportUploadRequest(
    val fileName: String,
    val contentBase64: String,
    val dryRun: Boolean = true,
    val defaultBranchId: String? = null,
)

@Serializable
data class BulkImportRowErrorDto(
    val rowNumber: Int,
    val identifier: String,
    val errorMessage: String,
)

@Serializable
data class BulkImportResultDto(
    val entity: BulkImportEntity,
    val dryRun: Boolean,
    val totalRows: Int,
    val validRows: Int,
    val importedRows: Int,
    val failedRows: Int,
    val errors: List<BulkImportRowErrorDto> = emptyList(),
)
