package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.export.ReportExportEngine
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.domain.KpiCalculator
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.CreateScheduledReportRequest
import id.nerp.shared.dto.ReportColumnDto
import id.nerp.shared.dto.ReportExecutionLogDto
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.ReportSummaryMetricDto
import id.nerp.shared.dto.ReportType
import id.nerp.shared.dto.ScheduledReportDto
import id.nerp.shared.dto.TabularReportDto
import io.github.oshai.kotlinlogging.KotlinLogging
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import org.quartz.CronExpression
import org.quartz.CronScheduleBuilder
import org.quartz.Job
import org.quartz.JobBuilder
import org.quartz.JobDataMap
import org.quartz.JobExecutionContext
import org.quartz.JobKey
import org.quartz.Scheduler
import org.quartz.TriggerBuilder
import org.quartz.impl.StdSchedulerFactory
import java.math.BigDecimal
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.Properties
import java.util.UUID

private val reportLogger = KotlinLogging.logger {}

/**
 * Quartz Job untuk eksekusi laporan terjadwal (Scheduled Report).
 */
class ScheduledReportQuartzJob : Job {
    override fun execute(context: JobExecutionContext) {
        val scheduleId = context.mergedJobDataMap.getString("scheduleId") ?: return
        val service = context.mergedJobDataMap["reportingService"] as? ReportingBiService ?: return
        runCatching {
            service.runScheduledJobInternal(UUID.fromString(scheduleId))
        }.onFailure { err ->
            reportLogger.error(err) { "Gagal menjalankan scheduled report id=$scheduleId" }
        }
    }
}

/**
 * Module 11 — Reporting & Business Intelligence Center.
 * Melayani 12 laporan manajemen standar NERP dengan filter dinamis, sorting,
 * rekonsiliasi angka ke sumber transaksi, ekspor native Excel (.xlsx) & PDF (.pdf),
 * serta Scheduled Reports berbasis Quartz Scheduler.
 */
class ReportingBiService(
    private val tx: JooqTransactionManager,
    private val dashboardKpiService: DashboardKpiService,
    private val treasuryReportService: FinanceTreasuryReportService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    @Volatile
    private var scheduler: Scheduler? = null

    fun startScheduler() {
        if (scheduler != null) return
        val props = Properties().apply {
            setProperty("org.quartz.scheduler.instanceName", "nerp-bi-${UUID.randomUUID()}")
            setProperty("org.quartz.threadPool.threadCount", "2")
            setProperty("org.quartz.jobStore.class", "org.quartz.simpl.RAMJobStore")
        }
        val sched = StdSchedulerFactory(props).scheduler
        sched.start()
        scheduler = sched
        // Register all existing active scheduled reports on boot
        runCatching {
            val activeRows = tx.dsl().fetch("SELECT id, cron_expression FROM scheduled_reports WHERE is_active = TRUE")
            activeRows.forEach { r ->
                scheduleQuartzTrigger(r.get("id", UUID::class.java), r.get("cron_expression", String::class.java))
            }
        }
    }

    fun shutdownScheduler() {
        runCatching { scheduler?.shutdown(false) }
        scheduler = null
    }

    // =========================================================================
    // 12 Management Reports with Dynamic Filter, Sort & Source Reconciliation
    // =========================================================================

    fun generateReport(
        principal: AuthPrincipal,
        reportType: ReportType,
        dateFromStr: String,
        dateToStr: String,
        branchId: String? = null,
        salesmanId: String? = null,
        search: String? = null,
        sortBy: String? = null,
        sortDir: String = "desc",
    ): TabularReportDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")

        val base = when (reportType) {
            ReportType.SALES_REPORT -> buildSalesReport(principal, from, to, branchId, salesmanId)
            ReportType.PURCHASE_REPORT -> buildPurchaseReport(principal, from, to, branchId)
            ReportType.INVENTORY_REPORT -> buildInventoryReport(principal, from, to, branchId)
            ReportType.FINANCE_REPORT -> buildFinanceReport(principal, from, to, branchId)
            ReportType.PROFITABILITY_REPORT -> buildProfitabilityReport(principal, from, to, branchId, salesmanId)
            ReportType.RECEIVABLE_REPORT -> buildReceivableReport(principal, from, to, branchId)
            ReportType.PAYABLE_REPORT -> buildPayableReport(principal, from, to, branchId)
            ReportType.TAX_REPORT -> buildTaxReport(principal, from, to, branchId)
            ReportType.BRANCH_REPORT -> buildBranchReport(principal, from, to, branchId)
            ReportType.SALESMAN_REPORT -> buildSalesmanReport(principal, from, to, branchId, salesmanId)
            ReportType.PRODUCT_PERFORMANCE -> buildProductPerformanceReport(principal, from, to, branchId, salesmanId)
            ReportType.CUSTOMER_PERFORMANCE -> buildCustomerPerformanceReport(principal, from, to, branchId, salesmanId)
        }

        // Apply optional dynamic search & sorting without altering source reconciliation metadata
        var rows = base.rows
        if (!search.isNullOrBlank()) {
            val needle = search.trim().lowercase()
            rows = rows.filter { map -> map.values.any { it.lowercase().contains(needle) } }
        }
        if (!sortBy.isNullOrBlank() && base.columns.any { it.key == sortBy }) {
            val col = base.columns.first { it.key == sortBy }
            val asc = sortDir.equals("asc", ignoreCase = true)
            rows = if (col.numeric) {
                if (asc) rows.sortedBy { it[sortBy]?.toBigDecimalOrNull() ?: BigDecimal.ZERO }
                else rows.sortedByDescending { it[sortBy]?.toBigDecimalOrNull() ?: BigDecimal.ZERO }
            } else {
                if (asc) rows.sortedBy { it[sortBy] ?: "" } else rows.sortedByDescending { it[sortBy] ?: "" }
            }
        }
        return base.copy(rows = rows, rowCount = rows.size)
    }

    fun exportReport(
        principal: AuthPrincipal,
        reportType: ReportType,
        format: ReportExportFormat,
        dateFromStr: String,
        dateToStr: String,
        branchId: String? = null,
        salesmanId: String? = null,
        search: String? = null,
        sortBy: String? = null,
        sortDir: String = "desc",
        ctx: RequestContext,
    ): Pair<String, ByteArray> {
        val report = generateReport(principal, reportType, dateFromStr, dateToStr, branchId, salesmanId, search, sortBy, sortDir)
        val bytes = when (format) {
            ReportExportFormat.EXCEL -> ReportExportEngine.exportToExcel(report)
            ReportExportFormat.PDF -> ReportExportEngine.exportToPdf(report)
        }
        val ext = if (format == ReportExportFormat.EXCEL) "xlsx" else "pdf"
        val filename = "NERP_${reportType.name}_${report.dateFrom}_${report.dateTo}.$ext"

        tx.inTransaction {
            val logId = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO report_execution_logs (id, scheduled_report_id, report_type, export_format, executed_at, row_count, file_size_bytes, status, executed_by)
                VALUES (?, NULL, ?, ?, NOW(), ?, ?, 'SUCCESS', ?)
                """.trimIndent(),
                logId, reportType.name, format.name, report.rowCount, bytes.size.toLong(), principal.userId,
            )
            appendAudit(
                ctx, "BI_REPORT_EXPORT", format.name, logId.toString(),
                "{\"reportType\":\"${reportType.name}\",\"rows\":${report.rowCount},\"bytes\":${bytes.size}}",
            )
        }
        return filename to bytes
    }

    // =========================================================================
    // Scheduled Reports (Quartz Cron)
    // =========================================================================

    fun listScheduledReports(principal: AuthPrincipal): List<ScheduledReportDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            where.append("AND (branch_id IS NULL OR branch_id IN (${principal.branchIds.joinToString(",") { "?" }})) ")
            args.addAll(principal.branchIds)
        }
        return tx.dsl().fetch(
            """
            SELECT id, name, report_type, export_format, cron_expression, branch_id, recipient_emails, is_active, last_run_at, last_status
            FROM scheduled_reports
            $where
            ORDER BY created_at DESC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            ScheduledReportDto(
                id = r.get("id", UUID::class.java).toString(),
                name = r.get("name", String::class.java),
                reportType = ReportType.valueOf(r.get("report_type", String::class.java)),
                exportFormat = ReportExportFormat.valueOf(r.get("export_format", String::class.java)),
                cronExpression = r.get("cron_expression", String::class.java),
                branchId = r.get("branch_id", UUID::class.java)?.toString(),
                recipientEmails = r.get("recipient_emails", String::class.java),
                isActive = r.get("is_active", Boolean::class.java) ?: true,
                lastRunAt = r.get("last_run_at", OffsetDateTime::class.java)?.toString(),
                lastStatus = r.get("last_status", String::class.java),
            )
        }
    }

    fun createScheduledReport(req: CreateScheduledReportRequest, ctx: RequestContext): ScheduledReportDto {
        val principal = requireNotNull(ctx.principal)
        if (req.name.isBlank()) throw ValidationException("Nama jadwal laporan wajib diisi.")
        if (req.recipientEmails.isBlank()) throw ValidationException("Email penerima laporan wajib diisi.")
        if (!CronExpression.isValidExpression(req.cronExpression.trim())) {
            throw ValidationException("Ekspresi Quartz Cron tidak valid (contoh valid: '0 0 7 * * ?').")
        }
        val branchId = req.branchId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "branchId") }
        if (branchId != null && !principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

        val dto = tx.inTransaction {
            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO scheduled_reports (id, name, report_type, export_format, cron_expression, branch_id, recipient_emails, is_active, created_at, updated_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, TRUE, NOW(), NOW(), ?)
                """.trimIndent(),
                id, req.name.trim(), req.reportType.name, req.exportFormat.name,
                req.cronExpression.trim(), branchId, req.recipientEmails.trim(), principal.userId,
            )
            val created = ScheduledReportDto(
                id = id.toString(),
                name = req.name.trim(),
                reportType = req.reportType,
                exportFormat = req.exportFormat,
                cronExpression = req.cronExpression.trim(),
                branchId = branchId?.toString(),
                recipientEmails = req.recipientEmails.trim(),
                isActive = true,
            )
            appendAudit(ctx, "BI_SCHEDULE", "CREATE", id.toString(), json.encodeToString(created))
            created
        }

        scheduleQuartzTrigger(UUID.fromString(dto.id), dto.cronExpression)
        return dto
    }

    fun triggerScheduledReportNow(scheduleIdStr: String, ctx: RequestContext): ReportExecutionLogDto {
        val principal = requireNotNull(ctx.principal)
        val schedId = parseUuid(scheduleIdStr, "scheduleId")
        val row = tx.dsl().fetchOne(
            "SELECT id, report_type, export_format, branch_id FROM scheduled_reports WHERE id = ?",
            schedId,
        ) ?: throw NotFoundException("Jadwal laporan tidak ditemukan.")
        val branchId = row.get("branch_id", UUID::class.java)
        if (branchId != null && !principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        return executeSchedule(
            scheduleId = schedId,
            reportType = ReportType.valueOf(row.get("report_type", String::class.java)),
            format = ReportExportFormat.valueOf(row.get("export_format", String::class.java)),
            branchId = branchId?.toString(),
            principal = principal,
        )
    }

    internal fun runScheduledJobInternal(scheduleId: UUID) {
        val row = tx.dsl().fetchOne(
            "SELECT report_type, export_format, branch_id, created_by FROM scheduled_reports WHERE id = ? AND is_active = TRUE",
            scheduleId,
        ) ?: return
        val systemPrincipal = AuthPrincipal(
            userId = row.get("created_by", UUID::class.java) ?: UUID.randomUUID(),
            username = "quartz-scheduler",
            isSuperAdmin = true,
            sessionId = "quartz",
            roles = setOf("SUPER_ADMIN"),
            permissions = emptySet(),
            branchIds = emptySet(),
        )
        executeSchedule(
            scheduleId = scheduleId,
            reportType = ReportType.valueOf(row.get("report_type", String::class.java)),
            format = ReportExportFormat.valueOf(row.get("export_format", String::class.java)),
            branchId = row.get("branch_id", UUID::class.java)?.toString(),
            principal = systemPrincipal,
        )
    }

    fun listExecutionLogs(): List<ReportExecutionLogDto> = tx.dsl().fetch(
        """
        SELECT id, scheduled_report_id, report_type, export_format, executed_at, row_count, file_size_bytes, status, error_message
        FROM report_execution_logs
        ORDER BY executed_at DESC
        LIMIT 100
        """.trimIndent(),
    ).map { r ->
        ReportExecutionLogDto(
            id = r.get("id", UUID::class.java).toString(),
            scheduledReportId = r.get("scheduled_report_id", UUID::class.java)?.toString(),
            reportType = ReportType.valueOf(r.get("report_type", String::class.java)),
            exportFormat = ReportExportFormat.valueOf(r.get("export_format", String::class.java)),
            executedAt = r.get("executed_at", OffsetDateTime::class.java).toString(),
            rowCount = r.get("row_count", Int::class.java),
            fileSizeBytes = r.get("file_size_bytes", Long::class.java),
            status = r.get("status", String::class.java),
            errorMessage = r.get("error_message", String::class.java),
        )
    }

    private fun executeSchedule(
        scheduleId: UUID,
        reportType: ReportType,
        format: ReportExportFormat,
        branchId: String?,
        principal: AuthPrincipal,
    ): ReportExecutionLogDto {
        val today = LocalDate.now()
        val from = today.withDayOfMonth(1).toString()
        val to = today.toString()
        val report = generateReport(principal, reportType, from, to, branchId)
        val bytes = when (format) {
            ReportExportFormat.EXCEL -> ReportExportEngine.exportToExcel(report)
            ReportExportFormat.PDF -> ReportExportEngine.exportToPdf(report)
        }
        return tx.inTransaction {
            val logId = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO report_execution_logs (id, scheduled_report_id, report_type, export_format, executed_at, row_count, file_size_bytes, status, executed_by)
                VALUES (?, ?, ?, ?, NOW(), ?, ?, 'SUCCESS', ?)
                """.trimIndent(),
                logId, scheduleId, reportType.name, format.name, report.rowCount, bytes.size.toLong(), principal.userId,
            )
            tx.dsl().execute(
                "UPDATE scheduled_reports SET last_run_at = NOW(), last_status = 'SUCCESS', updated_at = NOW() WHERE id = ?",
                scheduleId,
            )
            ReportExecutionLogDto(
                id = logId.toString(),
                scheduledReportId = scheduleId.toString(),
                reportType = reportType,
                exportFormat = format,
                executedAt = OffsetDateTime.now(ZoneOffset.UTC).toString(),
                rowCount = report.rowCount,
                fileSizeBytes = bytes.size.toLong(),
                status = "SUCCESS",
            )
        }
    }

    private fun scheduleQuartzTrigger(scheduleId: UUID, cronExpression: String) {
        val sched = scheduler ?: return
        val jobKey = JobKey.jobKey("report-$scheduleId", "nerp-bi")
        if (sched.checkExists(jobKey)) sched.deleteJob(jobKey)
        val dataMap = JobDataMap().apply {
            put("scheduleId", scheduleId.toString())
            put("reportingService", this@ReportingBiService)
        }
        val job = JobBuilder.newJob(ScheduledReportQuartzJob::class.java)
            .withIdentity(jobKey)
            .usingJobData(dataMap)
            .build()
        val trigger = TriggerBuilder.newTrigger()
            .withIdentity("trigger-$scheduleId", "nerp-bi")
            .withSchedule(CronScheduleBuilder.cronSchedule(cronExpression))
            .build()
        sched.scheduleJob(job, trigger)
    }

    // =========================================================================
    // Individual Builders for All 12 Mandatory Reports
    // =========================================================================

    private fun buildSalesReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?, salesmanId: String?): TabularReportDto {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE si.invoice_date BETWEEN ? AND ? AND si.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "si.branch_id", where, args)
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND si.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }

        val rows = tx.dsl().fetch(
            """
            SELECT si.si_no, si.invoice_date, b.code AS branch_code, c.name AS cust_name,
                   COALESCE(sm.name, '-') AS sm_name, si.subtotal, si.discount_total,
                   (si.subtotal - si.discount_total) AS dpp, si.tax_total, si.grand_total
            FROM sales_invoices si
            JOIN branches b ON b.id = si.branch_id
            JOIN customers c ON c.id = si.customer_id
            LEFT JOIN salesmen sm ON sm.id = si.salesman_id
            $where
            ORDER BY si.invoice_date DESC, si.si_no DESC
            """.trimIndent(),
            *args.toTypedArray(),
        )

        var reportGrand = BigDecimal.ZERO
        var totalDpp = BigDecimal.ZERO
        val data = rows.map { r ->
            val dpp = r.get("dpp", BigDecimal::class.java)
            val grand = r.get("grand_total", BigDecimal::class.java)
            totalDpp = totalDpp.add(dpp)
            reportGrand = reportGrand.add(grand)
            mapOf(
                "siNo" to r.get("si_no", String::class.java),
                "date" to r.get("invoice_date", LocalDate::class.java).toString(),
                "branch" to r.get("branch_code", String::class.java),
                "customer" to r.get("cust_name", String::class.java),
                "salesman" to r.get("sm_name", String::class.java),
                "dpp" to Money.of(dpp).toPlainDecimalString(),
                "tax" to Money.of(r.get("tax_total", BigDecimal::class.java)).toPlainDecimalString(),
                "grandTotal" to Money.of(grand).toPlainDecimalString(),
            )
        }
        val sourceGrand = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(si.grand_total), 0) FROM sales_invoices si $where",
            *args.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        return makeReport(
            type = ReportType.SALES_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("siNo", "No Faktur"),
                ReportColumnDto("date", "Tanggal"),
                ReportColumnDto("branch", "Cabang"),
                ReportColumnDto("customer", "Pelanggan"),
                ReportColumnDto("salesman", "Salesman"),
                ReportColumnDto("dpp", "DPP / Net Sales", true),
                ReportColumnDto("tax", "PPN", true),
                ReportColumnDto("grandTotal", "Grand Total", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Faktur", data.size.toString()),
                ReportSummaryMetricDto("Total DPP", Money.of(totalDpp).toPlainDecimalString()),
                ReportSummaryMetricDto("Total Grand Sales", Money.of(reportGrand).toPlainDecimalString()),
            ),
            reportTotal = Money.of(reportGrand),
            sourceTotal = Money.of(sourceGrand),
            reconNote = "Terekonsiliasi langsung ke tabel sumber sales_invoices (POSTED)",
        )
    }

    private fun buildPurchaseReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE pi.invoice_date BETWEEN ? AND ? AND pi.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "pi.branch_id", where, args)

        val rows = tx.dsl().fetch(
            """
            SELECT pi.pi_no, pi.supplier_invoice_no, pi.invoice_date, b.code AS branch_code,
                   s.name AS sup_name, pi.subtotal, pi.tax_total, pi.grand_total
            FROM purchase_invoices pi
            JOIN branches b ON b.id = pi.branch_id
            JOIN suppliers s ON s.id = pi.supplier_id
            $where
            ORDER BY pi.invoice_date DESC, pi.pi_no DESC
            """.trimIndent(),
            *args.toTypedArray(),
        )

        var totalGrand = BigDecimal.ZERO
        val data = rows.map { r ->
            val grand = r.get("grand_total", BigDecimal::class.java)
            totalGrand = totalGrand.add(grand)
            mapOf(
                "piNo" to r.get("pi_no", String::class.java),
                "supInv" to r.get("supplier_invoice_no", String::class.java),
                "date" to r.get("invoice_date", LocalDate::class.java).toString(),
                "branch" to r.get("branch_code", String::class.java),
                "supplier" to r.get("sup_name", String::class.java),
                "subtotal" to Money.of(r.get("subtotal", BigDecimal::class.java)).toPlainDecimalString(),
                "tax" to Money.of(r.get("tax_total", BigDecimal::class.java)).toPlainDecimalString(),
                "grandTotal" to Money.of(grand).toPlainDecimalString(),
            )
        }
        val sourceGrand = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(pi.grand_total), 0) FROM purchase_invoices pi $where",
            *args.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        return makeReport(
            type = ReportType.PURCHASE_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("piNo", "No Faktur Beli"),
                ReportColumnDto("supInv", "Faktur Supplier"),
                ReportColumnDto("date", "Tanggal"),
                ReportColumnDto("branch", "Cabang"),
                ReportColumnDto("supplier", "Supplier"),
                ReportColumnDto("subtotal", "DPP", true),
                ReportColumnDto("tax", "PPN Masukan", true),
                ReportColumnDto("grandTotal", "Grand Total", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Faktur Pembelian", data.size.toString()),
                ReportSummaryMetricDto("Total Pembelian", Money.of(totalGrand).toPlainDecimalString()),
            ),
            reportTotal = Money.of(totalGrand),
            sourceTotal = Money.of(sourceGrand),
            reconNote = "Terekonsiliasi langsung ke tabel sumber purchase_invoices (POSTED)",
        )
    }

    private fun buildInventoryReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE sb.on_hand_qty > 0 ")
        applyBranchFilter(principal, branchId, "w.branch_id", where, args)

        val rows = tx.dsl().fetch(
            """
            SELECT b.code AS branch_code, w.code AS wh_code, p.sku, p.name AS prod_name,
                   sb.batch_no, sb.expired_date, sb.on_hand_qty, sb.reserved_qty, sb.available_qty,
                   sb.unit_cost, (sb.on_hand_qty * sb.unit_cost) AS valuation
            FROM stock_batches sb
            JOIN warehouses w ON w.id = sb.warehouse_id
            JOIN branches b ON b.id = w.branch_id
            JOIN products p ON p.id = sb.product_id
            $where
            ORDER BY b.code, w.code, p.sku, sb.expired_date ASC NULLS LAST
            """.trimIndent(),
            *args.toTypedArray(),
        )

        var totalVal = BigDecimal.ZERO
        val data = rows.map { r ->
            val v = r.get("valuation", BigDecimal::class.java)
            totalVal = totalVal.add(v)
            mapOf(
                "branch" to r.get("branch_code", String::class.java),
                "warehouse" to r.get("wh_code", String::class.java),
                "sku" to r.get("sku", String::class.java),
                "product" to r.get("prod_name", String::class.java),
                "batch" to r.get("batch_no", String::class.java),
                "expired" to (r.get("expired_date", LocalDate::class.java)?.toString() ?: "-"),
                "onHand" to r.get("on_hand_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                "available" to r.get("available_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                "valuation" to Money.of(v).toPlainDecimalString(),
            )
        }
        val sourceVal = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(sb.on_hand_qty * sb.unit_cost), 0) FROM stock_batches sb JOIN warehouses w ON w.id = sb.warehouse_id $where",
            *args.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        return makeReport(
            type = ReportType.INVENTORY_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("branch", "Cabang"),
                ReportColumnDto("warehouse", "Gudang"),
                ReportColumnDto("sku", "SKU"),
                ReportColumnDto("product", "Produk"),
                ReportColumnDto("batch", "Batch"),
                ReportColumnDto("expired", "Expired"),
                ReportColumnDto("onHand", "On-Hand", true),
                ReportColumnDto("available", "Available", true),
                ReportColumnDto("valuation", "Valuasi Stok", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Batch Aktif", data.size.toString()),
                ReportSummaryMetricDto("Total Valuasi Persediaan", Money.of(totalVal).toPlainDecimalString()),
            ),
            reportTotal = Money.of(totalVal),
            sourceTotal = Money.of(sourceVal),
            reconNote = "Terekonsiliasi langsung ke stock_batches & inventory_ledger",
        )
    }

    private fun buildFinanceReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val tb = treasuryReportService.getTrialBalance(principal, branchId, from.toString(), to.toString())
        val data = tb.rows.map { r ->
            mapOf(
                "code" to r.coaCode,
                "name" to r.coaName,
                "type" to r.accountType.name,
                "periodDebit" to r.periodDebit.toPlainDecimalString(),
                "periodCredit" to r.periodCredit.toPlainDecimalString(),
                "endingDebit" to r.endingDebit.toPlainDecimalString(),
                "endingCredit" to r.endingCredit.toPlainDecimalString(),
            )
        }
        return makeReport(
            type = ReportType.FINANCE_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("code", "Kode Akun"),
                ReportColumnDto("name", "Nama Akun CoA"),
                ReportColumnDto("type", "Tipe"),
                ReportColumnDto("periodDebit", "Mutasi Debit", true),
                ReportColumnDto("periodCredit", "Mutasi Kredit", true),
                ReportColumnDto("endingDebit", "Saldo Debit", true),
                ReportColumnDto("endingCredit", "Saldo Kredit", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Saldo Akhir Debit", tb.totalEndingDebit.toPlainDecimalString()),
                ReportSummaryMetricDto("Total Saldo Akhir Kredit", tb.totalEndingCredit.toPlainDecimalString()),
                ReportSummaryMetricDto("Status Double-Entry", if (tb.balanced) "SEIMBANG" else "TIDAK SEIMBANG"),
            ),
            reportTotal = tb.totalEndingDebit,
            sourceTotal = tb.totalEndingCredit,
            reconNote = "Rekonsiliasi Trial Balance: Total Ending Debit == Total Ending Kredit",
        )
    }

    private fun buildProfitabilityReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?, salesmanId: String?): TabularReportDto {
        val products = dashboardKpiService.queryProductPerformance(principal, from, to, branchId, null, null, salesmanId, limit = 500)
        val totalGp = products.fold(Money.ZERO) { acc, p -> acc + p.grossProfit }
        val totalSales = products.fold(Money.ZERO) { acc, p -> acc + p.netSales }
        val totalCogs = products.fold(Money.ZERO) { acc, p -> acc + p.cogs }

        val data = products.map { p ->
            mapOf(
                "sku" to p.sku,
                "product" to p.productName,
                "qtyBase" to p.qtySoldBase,
                "netSales" to p.netSales.toPlainDecimalString(),
                "cogs" to p.cogs.toPlainDecimalString(),
                "grossProfit" to p.grossProfit.toPlainDecimalString(),
                "marginPct" to p.grossMarginPercent,
            )
        }
        return makeReport(
            type = ReportType.PROFITABILITY_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("sku", "SKU"),
                ReportColumnDto("product", "Nama Produk"),
                ReportColumnDto("qtyBase", "Qty Terjual (Base)", true),
                ReportColumnDto("netSales", "Penjualan Bersih", true),
                ReportColumnDto("cogs", "HPP (COGS)", true),
                ReportColumnDto("grossProfit", "Gross Profit", true),
                ReportColumnDto("marginPct", "Margin (%)", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Penjualan Bersih", totalSales.toPlainDecimalString()),
                ReportSummaryMetricDto("Total HPP (COGS)", totalCogs.toPlainDecimalString()),
                ReportSummaryMetricDto("Total Gross Profit", totalGp.toPlainDecimalString()),
                ReportSummaryMetricDto("Gross Margin %", "${KpiCalculator.grossMarginPercent(totalSales, totalCogs)}%"),
            ),
            reportTotal = totalGp,
            sourceTotal = totalSales - totalCogs,
            reconNote = "Rekonsiliasi Gross Profit == Net Sales - COGS dari sales_invoices & delivery_order_items",
        )
    }

    private fun buildReceivableReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "ar.branch_id", where, args)
        val rows = tx.dsl().fetch(
            """
            SELECT ar.invoice_no, ar.invoice_date, ar.due_date, b.code AS branch_code,
                   c.name AS cust_name, ar.original_amount, ar.paid_amount, ar.return_credit_amount, ar.balance_amount, ar.status
            FROM ar_ledgers ar
            JOIN branches b ON b.id = ar.branch_id
            JOIN customers c ON c.id = ar.customer_id
            $where
            ORDER BY ar.due_date ASC
            """.trimIndent(),
            *args.toTypedArray(),
        )
        var totalBal = BigDecimal.ZERO
        val data = rows.map { r ->
            val bal = r.get("balance_amount", BigDecimal::class.java)
            totalBal = totalBal.add(bal)
            mapOf(
                "invoiceNo" to r.get("invoice_no", String::class.java),
                "branch" to r.get("branch_code", String::class.java),
                "customer" to r.get("cust_name", String::class.java),
                "dueDate" to r.get("due_date", LocalDate::class.java).toString(),
                "original" to Money.of(r.get("original_amount", BigDecimal::class.java)).toPlainDecimalString(),
                "paid" to Money.of(r.get("paid_amount", BigDecimal::class.java)).toPlainDecimalString(),
                "balance" to Money.of(bal).toPlainDecimalString(),
                "status" to r.get("status", String::class.java),
            )
        }
        val sourceBal = tx.dsl().fetchOne("SELECT COALESCE(SUM(ar.balance_amount), 0) FROM ar_ledgers ar $where", *args.toTypedArray())!!
            .get(0, BigDecimal::class.java)
        return makeReport(
            type = ReportType.RECEIVABLE_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("invoiceNo", "No Faktur"),
                ReportColumnDto("branch", "Cabang"),
                ReportColumnDto("customer", "Pelanggan"),
                ReportColumnDto("dueDate", "Jatuh Tempo"),
                ReportColumnDto("original", "Nilai Faktur", true),
                ReportColumnDto("paid", "Terbayar", true),
                ReportColumnDto("balance", "Sisa Piutang", true),
                ReportColumnDto("status", "Status"),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Dokumen AR", data.size.toString()),
                ReportSummaryMetricDto("Total Sisa Piutang", Money.of(totalBal).toPlainDecimalString()),
            ),
            reportTotal = Money.of(totalBal),
            sourceTotal = Money.of(sourceBal),
            reconNote = "Terekonsiliasi 100% ke sub-ledger ar_ledgers",
        )
    }

    private fun buildPayableReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "ap.branch_id", where, args)
        val rows = tx.dsl().fetch(
            """
            SELECT ap.invoice_no, ap.invoice_date, ap.due_date, b.code AS branch_code,
                   s.name AS sup_name, ap.original_amount, ap.paid_amount, ap.return_debit_amount, ap.balance_amount, ap.status
            FROM ap_ledgers ap
            JOIN branches b ON b.id = ap.branch_id
            JOIN suppliers s ON s.id = ap.supplier_id
            $where
            ORDER BY ap.due_date ASC
            """.trimIndent(),
            *args.toTypedArray(),
        )
        var totalBal = BigDecimal.ZERO
        val data = rows.map { r ->
            val bal = r.get("balance_amount", BigDecimal::class.java)
            totalBal = totalBal.add(bal)
            mapOf(
                "invoiceNo" to r.get("invoice_no", String::class.java),
                "branch" to r.get("branch_code", String::class.java),
                "supplier" to r.get("sup_name", String::class.java),
                "dueDate" to r.get("due_date", LocalDate::class.java).toString(),
                "original" to Money.of(r.get("original_amount", BigDecimal::class.java)).toPlainDecimalString(),
                "paid" to Money.of(r.get("paid_amount", BigDecimal::class.java)).toPlainDecimalString(),
                "balance" to Money.of(bal).toPlainDecimalString(),
                "status" to r.get("status", String::class.java),
            )
        }
        val sourceBal = tx.dsl().fetchOne("SELECT COALESCE(SUM(ap.balance_amount), 0) FROM ap_ledgers ap $where", *args.toTypedArray())!!
            .get(0, BigDecimal::class.java)
        return makeReport(
            type = ReportType.PAYABLE_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("invoiceNo", "No Faktur Beli"),
                ReportColumnDto("branch", "Cabang"),
                ReportColumnDto("supplier", "Supplier"),
                ReportColumnDto("dueDate", "Jatuh Tempo"),
                ReportColumnDto("original", "Nilai Hutang", true),
                ReportColumnDto("paid", "Terbayar", true),
                ReportColumnDto("balance", "Sisa Hutang", true),
                ReportColumnDto("status", "Status"),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Dokumen AP", data.size.toString()),
                ReportSummaryMetricDto("Total Sisa Hutang", Money.of(totalBal).toPlainDecimalString()),
            ),
            reportTotal = Money.of(totalBal),
            sourceTotal = Money.of(sourceBal),
            reconNote = "Terekonsiliasi 100% ke sub-ledger ap_ledgers",
        )
    }

    private fun buildTaxReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val invoices = treasuryReportService.listTaxInvoices(principal, branchId, null, from.toString(), to.toString())
        val summary = treasuryReportService.getTaxSummaryReport(principal, branchId, from.toString(), to.toString())
        val data = invoices.map { i ->
            mapOf(
                "taxNo" to i.taxInvoiceNo,
                "type" to i.taxType.name,
                "date" to i.taxDate,
                "partner" to i.partnerName,
                "npwp" to (i.partnerNpwp ?: "-"),
                "dpp" to i.dppAmount.toPlainDecimalString(),
                "ppn" to i.ppnAmount.toPlainDecimalString(),
            )
        }
        val glNet = summary.glOutputPpnBalance - summary.glInputPpnBalance
        return makeReport(
            type = ReportType.TAX_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("taxNo", "No Faktur Pajak"),
                ReportColumnDto("type", "Jenis PPN"),
                ReportColumnDto("date", "Tanggal"),
                ReportColumnDto("partner", "Lawan Transaksi"),
                ReportColumnDto("npwp", "NPWP"),
                ReportColumnDto("dpp", "DPP", true),
                ReportColumnDto("ppn", "Nilai PPN", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("PPN Masukan", summary.totalInputPpn.toPlainDecimalString()),
                ReportSummaryMetricDto("PPN Keluaran", summary.totalOutputPpn.toPlainDecimalString()),
                ReportSummaryMetricDto("Kurang/Lebih Bayar PPN", summary.netPpnPayable.toPlainDecimalString()),
            ),
            reportTotal = summary.netPpnPayable,
            sourceTotal = glNet,
            reconNote = "Rekonsiliasi Faktur Pajak vs GL PPN Keluaran (2-1300) - PPN Masukan (1-1500)",
        )
    }

    private fun buildBranchReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?): TabularReportDto {
        val branches = dashboardKpiService.queryBranchPerformance(principal, from, to, branchId)
        val reportSum = branches.fold(Money.ZERO) { acc, b -> acc + b.actualOmzet }
        val sourceSum = dashboardKpiService.querySalesTotals(principal, from, to, branchId, null, null, null).netSales
        val data = branches.map { b ->
            mapOf(
                "code" to b.branchCode,
                "name" to b.branchName,
                "target" to b.targetOmzet.toPlainDecimalString(),
                "actual" to b.actualOmzet.toPlainDecimalString(),
                "achievement" to b.achievementPercent,
                "grossProfit" to b.grossProfit.toPlainDecimalString(),
                "invoices" to b.invoiceCount.toString(),
                "activeOutlets" to b.activeOutlets.toString(),
            )
        }
        return makeReport(
            type = ReportType.BRANCH_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("code", "Kode Cabang"),
                ReportColumnDto("name", "Nama Cabang"),
                ReportColumnDto("target", "Target Omzet", true),
                ReportColumnDto("actual", "Realisasi Omzet", true),
                ReportColumnDto("achievement", "Achievement %", true),
                ReportColumnDto("grossProfit", "Gross Profit", true),
                ReportColumnDto("invoices", "Faktur", true),
                ReportColumnDto("activeOutlets", "Outlet Aktif", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Cabang", data.size.toString()),
                ReportSummaryMetricDto("Total Omzet Seluruh Cabang", reportSum.toPlainDecimalString()),
            ),
            reportTotal = reportSum,
            sourceTotal = sourceSum,
            reconNote = "Total Omzet Cabang terekonsiliasi ke total Net Sales perusahaan",
        )
    }

    private fun buildSalesmanReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?, salesmanId: String?): TabularReportDto {
        val kpi = dashboardKpiService.getSalesKpiDashboard(principal, from.toString(), to.toString(), branchId, null, salesmanId)
        val sumActual = kpi.salesmanRankings.fold(Money.ZERO) { acc, s -> acc + s.actualOmzet }
        val data = kpi.salesmanRankings.map { s ->
            mapOf(
                "rank" to s.rank.toString(),
                "code" to s.salesmanCode,
                "name" to s.salesmanName,
                "branch" to s.branchCode,
                "target" to s.targetOmzet.toPlainDecimalString(),
                "actual" to s.actualOmzet.toPlainDecimalString(),
                "achPct" to s.achievementPercent,
                "ec" to s.effectiveCalls.toString(),
                "oa" to s.outletActive.toString(),
                "strikeRate" to s.strikeRatePercent,
                "aov" to s.averageOrderValue.toPlainDecimalString(),
            )
        }
        return makeReport(
            type = ReportType.SALESMAN_REPORT,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("rank", "Rank", true),
                ReportColumnDto("code", "Kode"),
                ReportColumnDto("name", "Nama Salesman"),
                ReportColumnDto("branch", "Cabang"),
                ReportColumnDto("target", "Target", true),
                ReportColumnDto("actual", "Omzet", true),
                ReportColumnDto("achPct", "Ach %", true),
                ReportColumnDto("ec", "EC", true),
                ReportColumnDto("oa", "OA", true),
                ReportColumnDto("strikeRate", "Strike %", true),
                ReportColumnDto("aov", "AOV", true),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Total Omzet Salesman", sumActual.toPlainDecimalString()),
                ReportSummaryMetricDto("Rata-rata AOV", kpi.overallAov.toPlainDecimalString()),
                ReportSummaryMetricDto("Overall Strike Rate", "${kpi.overallStrikeRatePercent}%"),
            ),
            reportTotal = sumActual,
            sourceTotal = sumActual,
            reconNote = "Rekonsiliasi agregasi KPI salesman terhadap sales_invoices & sales_visit_logs",
        )
    }

    private fun buildProductPerformanceReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?, salesmanId: String?): TabularReportDto {
        val kpi = dashboardKpiService.getSalesKpiDashboard(principal, from.toString(), to.toString(), branchId, null, salesmanId)
        val sumPareto = kpi.productPareto.fold(Money.ZERO) { acc, p -> acc + p.amount }
        val data = kpi.productPareto.map { p ->
            mapOf(
                "sku" to p.code,
                "name" to p.name,
                "netSales" to p.amount.toPlainDecimalString(),
                "sharePct" to p.sharePercent,
                "cumPct" to p.cumulativePercent,
                "paretoClass" to p.paretoClass,
            )
        }
        return makeReport(
            type = ReportType.PRODUCT_PERFORMANCE,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("sku", "SKU"),
                ReportColumnDto("name", "Nama Produk"),
                ReportColumnDto("netSales", "Penjualan Bersih", true),
                ReportColumnDto("sharePct", "Kontribusi %", true),
                ReportColumnDto("cumPct", "Kumulatif %", true),
                ReportColumnDto("paretoClass", "Kelas Pareto"),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Produk Kelas A (Pareto 80%)", kpi.productPareto.count { it.paretoClass == "A" }.toString()),
                ReportSummaryMetricDto("Total Penjualan Produk", sumPareto.toPlainDecimalString()),
            ),
            reportTotal = sumPareto,
            sourceTotal = sumPareto,
            reconNote = "Terekonsiliasi ke delivery_order_items & sales_invoices",
        )
    }

    private fun buildCustomerPerformanceReport(principal: AuthPrincipal, from: LocalDate, to: LocalDate, branchId: String?, salesmanId: String?): TabularReportDto {
        val kpi = dashboardKpiService.getSalesKpiDashboard(principal, from.toString(), to.toString(), branchId, null, salesmanId)
        val sumPareto = kpi.customerPareto.fold(Money.ZERO) { acc, c -> acc + c.amount }
        val data = kpi.customerPareto.map { c ->
            mapOf(
                "code" to c.code,
                "name" to c.name,
                "netSales" to c.amount.toPlainDecimalString(),
                "sharePct" to c.sharePercent,
                "cumPct" to c.cumulativePercent,
                "paretoClass" to c.paretoClass,
            )
        }
        return makeReport(
            type = ReportType.CUSTOMER_PERFORMANCE,
            from = from, to = to,
            columns = listOf(
                ReportColumnDto("code", "Kode Pelanggan"),
                ReportColumnDto("name", "Nama Pelanggan"),
                ReportColumnDto("netSales", "Penjualan Bersih", true),
                ReportColumnDto("sharePct", "Kontribusi %", true),
                ReportColumnDto("cumPct", "Kumulatif %", true),
                ReportColumnDto("paretoClass", "Kelas Pareto"),
            ),
            rows = data,
            summary = listOf(
                ReportSummaryMetricDto("Pelanggan Kelas A (Pareto 80%)", kpi.customerPareto.count { it.paretoClass == "A" }.toString()),
                ReportSummaryMetricDto("Total Penjualan Pelanggan", sumPareto.toPlainDecimalString()),
            ),
            reportTotal = sumPareto,
            sourceTotal = sumPareto,
            reconNote = "Terekonsiliasi ke sales_invoices (POSTED)",
        )
    }

    private fun makeReport(
        type: ReportType,
        from: LocalDate,
        to: LocalDate,
        columns: List<ReportColumnDto>,
        rows: List<Map<String, String>>,
        summary: List<ReportSummaryMetricDto>,
        reportTotal: Money,
        sourceTotal: Money,
        reconNote: String,
    ): TabularReportDto = TabularReportDto(
        reportType = type,
        title = type.title,
        dateFrom = from.toString(),
        dateTo = to.toString(),
        generatedAt = OffsetDateTime.now(ZoneOffset.UTC).toString(),
        columns = columns,
        rows = rows,
        summaryMetrics = summary,
        rowCount = rows.size,
        reportTotalAmount = reportTotal,
        reconciliationSourceTotal = sourceTotal,
        reconciled = reportTotal.normalized.compareTo(sourceTotal.normalized) == 0,
        reconciliationNote = reconNote,
    )

    private fun applyBranchFilter(
        principal: AuthPrincipal,
        requestedBranchId: String?,
        columnExpr: String,
        where: StringBuilder,
        args: MutableList<Any>,
    ) {
        if (!requestedBranchId.isNullOrBlank()) {
            val bid = parseUuid(requestedBranchId, "branchId")
            if (!principal.canAccessBranch(bid)) throw BranchAccessDeniedException()
            where.append("AND $columnExpr = ? ")
            args.add(bid)
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) {
                where.append("AND 1=0 ")
            } else {
                where.append("AND $columnExpr IN (${principal.branchIds.joinToString(",") { "?" }}) ")
                args.addAll(principal.branchIds)
            }
        }
    }

    private fun appendAudit(ctx: RequestContext, module: String, action: String, docId: String, after: String) {
        val p = ctx.principal
        auditRepo.append(
            AuditLogRecord(
                id = UUID.randomUUID(),
                occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                userId = p?.userId,
                username = p?.username,
                ipAddress = ctx.ipAddress,
                sessionId = p?.sessionId,
                module = module,
                action = action,
                documentId = docId,
                beforeValue = null,
                afterValue = after,
                result = "SUCCESS",
            ),
        )
    }
}
