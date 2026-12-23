package id.nerp.shared.dto

import id.nerp.shared.domain.Money
import kotlinx.serialization.Serializable

// =============================================================================
// Module 01 (Executive Dashboard), Module 09 (Sales KPI), Module 11 (BI Reports)
// =============================================================================

@Serializable
enum class DashboardGranularity {
    DAILY,
    WEEKLY,
    MONTHLY,
    YEARLY,
}

@Serializable
enum class AlertSeverity {
    CRITICAL,
    WARNING,
    INFO,
}

@Serializable
enum class ReportType(val title: String, val category: String) {
    SALES_REPORT("Laporan Penjualan (Sales Report)", "OPERATIONAL"),
    PURCHASE_REPORT("Laporan Pembelian (Purchase Report)", "OPERATIONAL"),
    INVENTORY_REPORT("Laporan Persediaan & Valuasi Stok", "INVENTORY"),
    FINANCE_REPORT("Laporan Keuangan & Jurnal Umum", "FINANCE"),
    PROFITABILITY_REPORT("Laporan Profitabilitas & Gross Margin", "FINANCE"),
    RECEIVABLE_REPORT("Laporan Piutang Usaha (AR Report)", "FINANCE"),
    PAYABLE_REPORT("Laporan Hutang Usaha (AP Report)", "FINANCE"),
    TAX_REPORT("Laporan Pajak PPN Masukan & Keluaran", "FINANCE"),
    BRANCH_REPORT("Laporan Performa Cabang", "MANAGEMENT"),
    SALESMAN_REPORT("Laporan Performa & KPI Salesman", "MANAGEMENT"),
    PRODUCT_PERFORMANCE("Laporan Performa & Pareto Produk", "MANAGEMENT"),
    CUSTOMER_PERFORMANCE("Laporan Performa & Pareto Pelanggan", "MANAGEMENT"),
}

@Serializable
enum class ReportExportFormat {
    EXCEL,
    PDF,
}

// --- Module 01: Executive Dashboard ---

@Serializable
data class ExecutiveAlertDto(
    val code: String,
    val severity: AlertSeverity,
    val module: String,
    val title: String,
    val detail: String,
    val metricValue: String,
)

@Serializable
data class SalesTrendPointDto(
    val periodLabel: String,
    val salesAmount: Money,
    val cogsAmount: Money,
    val grossProfit: Money,
    val invoiceCount: Int,
)

@Serializable
data class TopProductPerformanceDto(
    val productId: String,
    val sku: String,
    val productName: String,
    val qtySoldBase: String,
    val netSales: Money,
    val cogs: Money,
    val grossProfit: Money,
    val grossMarginPercent: String,
)

@Serializable
data class BranchPerformanceDto(
    val branchId: String,
    val branchCode: String,
    val branchName: String,
    val targetOmzet: Money,
    val actualOmzet: Money,
    val achievementPercent: String,
    val grossProfit: Money,
    val invoiceCount: Int,
    val activeOutlets: Int,
)

@Serializable
data class ExecutiveDashboardDto(
    val dateFrom: String,
    val dateTo: String,
    val granularity: DashboardGranularity,
    val totalSales: Money,
    val totalPurchases: Money,
    val grossProfit: Money,
    val grossMarginPercent: String,
    val netProfit: Money,
    val totalReceivable: Money,
    val overdueReceivable: Money,
    val totalPayable: Money,
    val overduePayable: Money,
    val cashAndBankBalance: Money,
    val inventoryValuation: Money,
    val salesTarget: Money,
    val targetAchievementPercent: String,
    val previousPeriodSales: Money,
    val salesGrowthPercent: String,
    val salesTrend: List<SalesTrendPointDto>,
    val topProducts: List<TopProductPerformanceDto>,
    val branchPerformances: List<BranchPerformanceDto>,
    val salesmanRankings: List<SalesmanKpiRowDto>,
    val alerts: List<ExecutiveAlertDto>,
)

// --- Module 09: Sales Performance & KPI ---

@Serializable
data class SalesTargetDto(
    val id: String,
    val fiscalYear: Int,
    val periodMonth: Int,
    val branchId: String,
    val branchCode: String,
    val salesmanId: String? = null,
    val salesmanName: String? = null,
    val divisionId: String? = null,
    val targetOmzet: Money,
    val targetEc: Int,
    val targetOa: Int,
    val targetVisits: Int,
)

@Serializable
data class CreateSalesTargetRequest(
    val fiscalYear: Int,
    val periodMonth: Int,
    val branchId: String,
    val salesmanId: String? = null,
    val divisionId: String? = null,
    val targetOmzet: Money,
    val targetEc: Int = 0,
    val targetOa: Int = 0,
    val targetVisits: Int = 0,
)

@Serializable
data class CreateSalesVisitLogRequest(
    val branchId: String,
    val salesmanId: String,
    val customerId: String,
    val visitDate: String,
    val isEffectiveCall: Boolean,
    val salesOrderId: String? = null,
    val notes: String? = null,
)

@Serializable
data class SalesVisitLogDto(
    val id: String,
    val branchId: String,
    val salesmanId: String,
    val customerId: String,
    val visitDate: String,
    val isEffectiveCall: Boolean,
    val salesOrderId: String? = null,
    val notes: String? = null,
)

@Serializable
data class SalesmanKpiRowDto(
    val rank: Int,
    val salesmanId: String,
    val salesmanCode: String,
    val salesmanName: String,
    val branchCode: String,
    val divisionName: String? = null,
    val targetOmzet: Money,
    val actualOmzet: Money,
    val achievementPercent: String,
    val targetEc: Int,
    val effectiveCalls: Int,
    val targetOa: Int,
    val outletActive: Int,
    val totalVisits: Int,
    val strikeRatePercent: String,
    val averageOrderValue: Money,
    val grossProfit: Money,
    val grossMarginPercent: String,
    val previousOmzet: Money,
    val growthPercent: String,
)

@Serializable
data class ParetoItemDto(
    val entityId: String,
    val code: String,
    val name: String,
    val amount: Money,
    val sharePercent: String,
    val cumulativePercent: String,
    val paretoClass: String,
)

@Serializable
data class SalesKpiDashboardDto(
    val dateFrom: String,
    val dateTo: String,
    val totalTargetOmzet: Money,
    val totalActualOmzet: Money,
    val overallAchievementPercent: String,
    val totalEffectiveCalls: Int,
    val totalOutletActive: Int,
    val overallStrikeRatePercent: String,
    val overallAov: Money,
    val overallGrossMarginPercent: String,
    val overallGrowthPercent: String,
    val salesmanRankings: List<SalesmanKpiRowDto>,
    val branchPerformances: List<BranchPerformanceDto>,
    val productPareto: List<ParetoItemDto>,
    val customerPareto: List<ParetoItemDto>,
)

// --- Module 11: Reporting & Business Intelligence ---

@Serializable
data class ReportColumnDto(
    val key: String,
    val label: String,
    val numeric: Boolean = false,
)

@Serializable
data class ReportSummaryMetricDto(
    val label: String,
    val value: String,
)

@Serializable
data class TabularReportDto(
    val reportType: ReportType,
    val title: String,
    val dateFrom: String,
    val dateTo: String,
    val generatedAt: String,
    val columns: List<ReportColumnDto>,
    val rows: List<Map<String, String>>,
    val summaryMetrics: List<ReportSummaryMetricDto>,
    val rowCount: Int,
    val reportTotalAmount: Money,
    val reconciliationSourceTotal: Money,
    val reconciled: Boolean,
    val reconciliationNote: String,
)

@Serializable
data class ScheduledReportDto(
    val id: String,
    val name: String,
    val reportType: ReportType,
    val exportFormat: ReportExportFormat,
    val cronExpression: String,
    val branchId: String? = null,
    val recipientEmails: String,
    val isActive: Boolean,
    val lastRunAt: String? = null,
    val lastStatus: String? = null,
)

@Serializable
data class CreateScheduledReportRequest(
    val name: String,
    val reportType: ReportType,
    val exportFormat: ReportExportFormat = ReportExportFormat.EXCEL,
    val cronExpression: String, // Quartz 6-field cron e.g. "0 0 7 * * ?"
    val branchId: String? = null,
    val recipientEmails: String,
)

@Serializable
data class ReportExecutionLogDto(
    val id: String,
    val scheduledReportId: String? = null,
    val reportType: ReportType,
    val exportFormat: ReportExportFormat,
    val executedAt: String,
    val rowCount: Int,
    val fileSizeBytes: Long,
    val status: String,
    val errorMessage: String? = null,
)
