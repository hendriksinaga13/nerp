package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.domain.KpiCalculator
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AlertSeverity
import id.nerp.shared.dto.BranchPerformanceDto
import id.nerp.shared.dto.CreateSalesTargetRequest
import id.nerp.shared.dto.CreateSalesVisitLogRequest
import id.nerp.shared.dto.DashboardGranularity
import id.nerp.shared.dto.ExecutiveAlertDto
import id.nerp.shared.dto.ExecutiveDashboardDto
import id.nerp.shared.dto.ParetoItemDto
import id.nerp.shared.dto.SalesKpiDashboardDto
import id.nerp.shared.dto.SalesTargetDto
import id.nerp.shared.dto.SalesTrendPointDto
import id.nerp.shared.dto.SalesVisitLogDto
import id.nerp.shared.dto.SalesmanKpiRowDto
import id.nerp.shared.dto.TopProductPerformanceDto
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.math.RoundingMode
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.YearMonth
import java.time.ZoneOffset
import java.time.temporal.ChronoUnit
import java.util.UUID

/**
 * Module 01 (Executive Dashboard) & Module 09 (Sales Performance & KPI).
 * Seluruh angka dihasilkan dari agregasi SQL transaksi nyata (bukan data statis/dummy)
 * dan mendukung filter dinamis Periode, Cabang, Gudang, Divisi, dan Salesman.
 */
class DashboardKpiService(
    private val tx: JooqTransactionManager,
    private val systemRepo: SystemRepository,
    private val treasuryReportService: FinanceTreasuryReportService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }

    // =========================================================================
    // Module 01: Executive Dashboard
    // =========================================================================

    fun getExecutiveDashboard(
        principal: AuthPrincipal,
        dateFromStr: String,
        dateToStr: String,
        granularity: DashboardGranularity = DashboardGranularity.MONTHLY,
        branchId: String? = null,
        warehouseId: String? = null,
        divisionId: String? = null,
        salesmanId: String? = null,
    ): ExecutiveDashboardDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")

        val (prevFrom, prevTo) = previousPeriodRange(from, to)

        // 1. Net Sales (DPP) & COGS in current period
        val salesAgg = querySalesTotals(principal, from, to, branchId, warehouseId, divisionId, salesmanId)
        val prevSalesAgg = querySalesTotals(principal, prevFrom, prevTo, branchId, warehouseId, divisionId, salesmanId)

        // 2. Net Purchases (DPP) in current period
        val totalPurchases = queryPurchaseTotals(principal, from, to, branchId, warehouseId)

        // 3. Gross Profit & Net Profit
        val grossProfit = salesAgg.netSales - salesAgg.netCogs
        val grossMarginPct = KpiCalculator.grossMarginPercent(salesAgg.netSales, salesAgg.netCogs).toPlainString()
        val netProfit = if (warehouseId.isNullOrBlank() && divisionId.isNullOrBlank() && salesmanId.isNullOrBlank()) {
            treasuryReportService.getProfitAndLoss(principal, branchId, from.toString(), to.toString()).netProfit
        } else {
            grossProfit
        }

        // 4. AR & AP Open / Overdue as of `to`
        val (totalAr, overdueAr) = queryLedgerTotals(principal, "ar_ledgers", to, branchId)
        val (totalAp, overdueAp) = queryLedgerTotals(principal, "ap_ledgers", to, branchId)

        // 5. Cash & Bank Balance (from GL via CashFlow ending balance as of `to`)
        val cashBalance = treasuryReportService.getCashFlowStatement(principal, branchId, from.toString(), to.toString()).glCashEndingBalance

        // 6. Inventory Valuation (from stock_batches)
        val invValuation = queryInventoryValuation(principal, branchId, warehouseId)

        // 7. Targets & Achievement
        val totalTarget = queryTargetOmzetTotal(principal, from, to, branchId, divisionId, salesmanId)
        val achievementPct = KpiCalculator.achievementPercent(salesAgg.netSales, totalTarget).toPlainString()
        val growthPct = KpiCalculator.growthPercent(salesAgg.netSales, prevSalesAgg.netSales).toPlainString()

        // 8. Trend Chart Series (DAILY / WEEKLY / MONTHLY / YEARLY)
        val trend = querySalesTrend(principal, from, to, granularity, branchId, warehouseId, divisionId, salesmanId)

        // 9. Top Products, Branch Performances, Salesman Rankings, Alerts
        val topProducts = queryProductPerformance(principal, from, to, branchId, warehouseId, divisionId, salesmanId, limit = 10)
        val branchPerf = queryBranchPerformance(principal, from, to, branchId)
        val salesmanRankings = computeSalesmanKpis(principal, from, to, prevFrom, prevTo, branchId, divisionId, salesmanId)
        val alerts = evaluateIntelligentAlerts(principal, to, branchId, warehouseId)

        return ExecutiveDashboardDto(
            dateFrom = from.toString(),
            dateTo = to.toString(),
            granularity = granularity,
            totalSales = salesAgg.netSales,
            totalPurchases = totalPurchases,
            grossProfit = grossProfit,
            grossMarginPercent = grossMarginPct,
            netProfit = netProfit,
            totalReceivable = totalAr,
            overdueReceivable = overdueAr,
            totalPayable = totalAp,
            overduePayable = overdueAp,
            cashAndBankBalance = cashBalance,
            inventoryValuation = invValuation,
            salesTarget = totalTarget,
            targetAchievementPercent = achievementPct,
            previousPeriodSales = prevSalesAgg.netSales,
            salesGrowthPercent = growthPct,
            salesTrend = trend,
            topProducts = topProducts,
            branchPerformances = branchPerf,
            salesmanRankings = salesmanRankings,
            alerts = alerts,
        )
    }

    // =========================================================================
    // Module 09: Sales Targets, Visit Logs, & Sales KPI + Pareto
    // =========================================================================

    fun listSalesTargets(principal: AuthPrincipal, fiscalYear: Int?, periodMonth: Int?): List<SalesTargetDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, null, "t.branch_id", where, args)
        if (fiscalYear != null) {
            where.append("AND t.fiscal_year = ? ")
            args.add(fiscalYear)
        }
        if (periodMonth != null) {
            where.append("AND t.period_month = ? ")
            args.add(periodMonth)
        }
        return tx.dsl().fetch(
            """
            SELECT t.id, t.fiscal_year, t.period_month, t.branch_id, b.code AS branch_code,
                   t.salesman_id, s.name AS salesman_name, t.division_id,
                   t.target_omzet, t.target_ec, t.target_oa, t.target_visits
            FROM sales_targets t
            JOIN branches b ON b.id = t.branch_id
            LEFT JOIN salesmen s ON s.id = t.salesman_id
            $where
            ORDER BY t.fiscal_year DESC, t.period_month DESC, b.code ASC, s.name ASC NULLS FIRST
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            SalesTargetDto(
                id = r.get("id", UUID::class.java).toString(),
                fiscalYear = r.get("fiscal_year", Int::class.java),
                periodMonth = r.get("period_month", Int::class.java),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                branchCode = r.get("branch_code", String::class.java),
                salesmanId = r.get("salesman_id", UUID::class.java)?.toString(),
                salesmanName = r.get("salesman_name", String::class.java),
                divisionId = r.get("division_id", UUID::class.java)?.toString(),
                targetOmzet = Money.of(r.get("target_omzet", BigDecimal::class.java)),
                targetEc = r.get("target_ec", Int::class.java),
                targetOa = r.get("target_oa", Int::class.java),
                targetVisits = r.get("target_visits", Int::class.java),
            )
        }
    }

    fun upsertSalesTarget(req: CreateSalesTargetRequest, ctx: RequestContext): SalesTargetDto {
        val principal = requireNotNull(ctx.principal)
        if (req.fiscalYear !in 2000..2100) throw ValidationException("Tahun fiskal tidak valid.")
        if (req.periodMonth !in 1..12) throw ValidationException("Bulan target harus 1..12.")
        if (req.targetOmzet.isNegative) throw ValidationException("Target omzet tidak boleh negatif.")
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        val salesmanId = req.salesmanId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "salesmanId") }
        val divisionId = req.divisionId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "divisionId") }

        return tx.inTransaction {
            val branch = tx.dsl().fetchOne("SELECT code FROM branches WHERE id = ?", branchId)
                ?: throw NotFoundException("Cabang tidak ditemukan.")
            val salesmanName = salesmanId?.let { sid ->
                tx.dsl().fetchOne("SELECT name FROM salesmen WHERE id = ?", sid)?.get("name", String::class.java)
                    ?: throw NotFoundException("Salesman tidak ditemukan.")
            }

            // Upsert by unique scope
            val existing = tx.dsl().fetchOne(
                """
                SELECT id FROM sales_targets
                WHERE fiscal_year = ? AND period_month = ? AND branch_id = ?
                  AND COALESCE(salesman_id, '00000000-0000-0000-0000-000000000000'::uuid) = COALESCE(?, '00000000-0000-0000-0000-000000000000'::uuid)
                  AND COALESCE(division_id, '00000000-0000-0000-0000-000000000000'::uuid) = COALESCE(?, '00000000-0000-0000-0000-000000000000'::uuid)
                """.trimIndent(),
                req.fiscalYear, req.periodMonth, branchId, salesmanId, divisionId,
            )

            val id: UUID
            if (existing == null) {
                id = UUID.randomUUID()
                tx.dsl().execute(
                    """
                    INSERT INTO sales_targets (id, fiscal_year, period_month, branch_id, salesman_id, division_id, target_omzet, target_ec, target_oa, target_visits, created_at, updated_at, created_by)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), NOW(), ?)
                    """.trimIndent(),
                    id, req.fiscalYear, req.periodMonth, branchId, salesmanId, divisionId,
                    req.targetOmzet.normalized, req.targetEc, req.targetOa, req.targetVisits, principal.userId,
                )
            } else {
                id = existing.get("id", UUID::class.java)
                tx.dsl().execute(
                    """
                    UPDATE sales_targets
                    SET target_omzet = ?, target_ec = ?, target_oa = ?, target_visits = ?, updated_at = NOW()
                    WHERE id = ?
                    """.trimIndent(),
                    req.targetOmzet.normalized, req.targetEc, req.targetOa, req.targetVisits, id,
                )
            }

            val dto = SalesTargetDto(
                id = id.toString(),
                fiscalYear = req.fiscalYear,
                periodMonth = req.periodMonth,
                branchId = branchId.toString(),
                branchCode = branch.get("code", String::class.java),
                salesmanId = salesmanId?.toString(),
                salesmanName = salesmanName,
                divisionId = divisionId?.toString(),
                targetOmzet = req.targetOmzet,
                targetEc = req.targetEc,
                targetOa = req.targetOa,
                targetVisits = req.targetVisits,
            )
            appendAudit(ctx, "KPI_TARGET", "UPSERT", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun createSalesVisitLog(req: CreateSalesVisitLogRequest, ctx: RequestContext): SalesVisitLogDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val salesmanId = parseUuid(req.salesmanId, "salesmanId")
        val customerId = parseUuid(req.customerId, "customerId")
        val soId = req.salesOrderId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "salesOrderId") }
        val visitDate = parseDate(req.visitDate, "visitDate")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

        return tx.inTransaction {
            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO sales_visit_logs (id, branch_id, salesman_id, customer_id, visit_date, is_effective_call, sales_order_id, notes, created_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                """.trimIndent(),
                id, branchId, salesmanId, customerId, visitDate, req.isEffectiveCall, soId, req.notes, principal.userId,
            )
            val dto = SalesVisitLogDto(
                id = id.toString(),
                branchId = branchId.toString(),
                salesmanId = salesmanId.toString(),
                customerId = customerId.toString(),
                visitDate = visitDate.toString(),
                isEffectiveCall = req.isEffectiveCall,
                salesOrderId = soId?.toString(),
                notes = req.notes,
            )
            appendAudit(ctx, "KPI_VISIT", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun getSalesKpiDashboard(
        principal: AuthPrincipal,
        dateFromStr: String,
        dateToStr: String,
        branchId: String? = null,
        divisionId: String? = null,
        salesmanId: String? = null,
    ): SalesKpiDashboardDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")
        val (prevFrom, prevTo) = previousPeriodRange(from, to)

        val salesmanKpis = computeSalesmanKpis(principal, from, to, prevFrom, prevTo, branchId, divisionId, salesmanId)
        val branchPerf = queryBranchPerformance(principal, from, to, branchId)
        val salesAgg = querySalesTotals(principal, from, to, branchId, null, divisionId, salesmanId)
        val prevAgg = querySalesTotals(principal, prevFrom, prevTo, branchId, null, divisionId, salesmanId)
        val totalTarget = queryTargetOmzetTotal(principal, from, to, branchId, divisionId, salesmanId)

        val totalEc = salesmanKpis.sumOf { it.effectiveCalls }
        val totalVisits = salesmanKpis.sumOf { it.totalVisits }
        val totalOa = countActiveOutlets(principal, from, to, branchId, divisionId, salesmanId)

        // Product Pareto (80/20 ABC)
        val prodPerf = queryProductPerformance(principal, from, to, branchId, null, divisionId, salesmanId, limit = 200)
        val productPareto = KpiCalculator.classifyPareto(
            prodPerf.map { Triple(it.productId, it.sku to it.productName, it.netSales) },
        ).map {
            ParetoItemDto(it.id, it.code, it.name, it.amount, it.sharePercent.toPlainString(), it.cumulativePercent.toPlainString(), it.paretoClass)
        }

        // Customer Pareto (80/20 ABC)
        val custPerf = queryCustomerPerformance(principal, from, to, branchId, divisionId, salesmanId)
        val customerPareto = KpiCalculator.classifyPareto(custPerf).map {
            ParetoItemDto(it.id, it.code, it.name, it.amount, it.sharePercent.toPlainString(), it.cumulativePercent.toPlainString(), it.paretoClass)
        }

        return SalesKpiDashboardDto(
            dateFrom = from.toString(),
            dateTo = to.toString(),
            totalTargetOmzet = totalTarget,
            totalActualOmzet = salesAgg.netSales,
            overallAchievementPercent = KpiCalculator.achievementPercent(salesAgg.netSales, totalTarget).toPlainString(),
            totalEffectiveCalls = totalEc,
            totalOutletActive = totalOa,
            overallStrikeRatePercent = KpiCalculator.strikeRatePercent(totalEc, totalVisits).toPlainString(),
            overallAov = KpiCalculator.averageOrderValue(salesAgg.netSales, salesAgg.invoiceCount),
            overallGrossMarginPercent = KpiCalculator.grossMarginPercent(salesAgg.netSales, salesAgg.netCogs).toPlainString(),
            overallGrowthPercent = KpiCalculator.growthPercent(salesAgg.netSales, prevAgg.netSales).toPlainString(),
            salesmanRankings = salesmanKpis,
            branchPerformances = branchPerf,
            productPareto = productPareto,
            customerPareto = customerPareto,
        )
    }

    // =========================================================================
    // Intelligent Alerts Engine
    // =========================================================================

    fun evaluateIntelligentAlerts(
        principal: AuthPrincipal,
        asOfDate: LocalDate,
        branchId: String? = null,
        warehouseId: String? = null,
    ): List<ExecutiveAlertDto> {
        val alerts = mutableListOf<ExecutiveAlertDto>()
        val nearDays = systemRepo.getConfig("alert_near_expiry_days")?.toLongOrNull() ?: 30L
        val creditPct = systemRepo.getConfig("alert_credit_utilization_pct")?.let { BigDecimal(it) } ?: BigDecimal("80")

        // 1. Low Stock Alert (products with min_stock_qty > 0 whose branch stock <= min_stock_qty)
        val lowArgs = mutableListOf<Any>()
        val lowWhWhere = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "w.branch_id", lowWhWhere, lowArgs)
        if (!warehouseId.isNullOrBlank()) {
            lowWhWhere.append("AND w.id = ? ")
            lowArgs.add(parseUuid(warehouseId, "warehouseId"))
        }
        val lowRows = tx.dsl().fetch(
            """
            SELECT p.sku, p.name, p.min_stock_qty,
                   COALESCE(SUM(sb.on_hand_qty), 0) AS total_on_hand
            FROM products p
            LEFT JOIN stock_batches sb ON sb.product_id = p.id
            LEFT JOIN warehouses w ON w.id = sb.warehouse_id
            WHERE p.deleted_at IS NULL AND p.is_active = TRUE AND p.min_stock_qty > 0
              AND (w.id IS NULL OR w.id IN (SELECT w2.id FROM warehouses w2 ${lowWhWhere.toString().replace("w.", "w2.")}))
            GROUP BY p.id, p.sku, p.name, p.min_stock_qty
            HAVING COALESCE(SUM(sb.on_hand_qty), 0) <= p.min_stock_qty
            ORDER BY p.sku ASC
            LIMIT 10
            """.trimIndent(),
            *lowArgs.toTypedArray(),
        )
        lowRows.forEach { r ->
            val onHand = r.get("total_on_hand", BigDecimal::class.java).stripTrailingZeros().toPlainString()
            val minQty = r.get("min_stock_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString()
            alerts += ExecutiveAlertDto(
                code = "LOW_STOCK",
                severity = AlertSeverity.CRITICAL,
                module = "INVENTORY",
                title = "Stok Minimum: ${r.get("sku", String::class.java)} — ${r.get("name", String::class.java)}",
                detail = "Stok saat ini ($onHand) berada di bawah atau sama dengan batas minimum ($minQty).",
                metricValue = "$onHand / min $minQty",
            )
        }

        // 2. Near-Expiry Batch Alert
        val expCutoff = asOfDate.plusDays(nearDays)
        val expArgs = mutableListOf<Any>(expCutoff)
        val expWhere = StringBuilder("WHERE sb.on_hand_qty > 0 AND sb.expired_date IS NOT NULL AND sb.expired_date <= ? ")
        applyBranchFilter(principal, branchId, "w.branch_id", expWhere, expArgs)
        if (!warehouseId.isNullOrBlank()) {
            expWhere.append("AND sb.warehouse_id = ? ")
            expArgs.add(parseUuid(warehouseId, "warehouseId"))
        }
        val expRows = tx.dsl().fetch(
            """
            SELECT p.sku, p.name, sb.batch_no, sb.expired_date, sb.on_hand_qty
            FROM stock_batches sb
            JOIN products p ON p.id = sb.product_id
            JOIN warehouses w ON w.id = sb.warehouse_id
            $expWhere
            ORDER BY sb.expired_date ASC
            LIMIT 10
            """.trimIndent(),
            *expArgs.toTypedArray(),
        )
        expRows.forEach { r ->
            val expDate = r.get("expired_date", LocalDate::class.java)
            val daysLeft = ChronoUnit.DAYS.between(asOfDate, expDate)
            alerts += ExecutiveAlertDto(
                code = "NEAR_EXPIRY",
                severity = if (daysLeft <= 7) AlertSeverity.CRITICAL else AlertSeverity.WARNING,
                module = "INVENTORY",
                title = "Batch Mendekati Expired: ${r.get("sku", String::class.java)} (${r.get("batch_no", String::class.java)})",
                detail = "Sisa ${r.get("on_hand_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString()} base unit akan kedaluwarsa pada $expDate ($daysLeft hari).",
                metricValue = expDate.toString(),
            )
        }

        // 3. Overdue AR Alert
        val arArgs = mutableListOf<Any>(asOfDate)
        val arWhere = StringBuilder("WHERE ar.balance_amount > 0 AND ar.due_date < ? ")
        applyBranchFilter(principal, branchId, "ar.branch_id", arWhere, arArgs)
        val overdueArRows = tx.dsl().fetch(
            """
            SELECT c.name AS cust_name, ar.invoice_no, ar.due_date, ar.balance_amount
            FROM ar_ledgers ar
            JOIN customers c ON c.id = ar.customer_id
            $arWhere
            ORDER BY ar.due_date ASC
            LIMIT 10
            """.trimIndent(),
            *arArgs.toTypedArray(),
        )
        overdueArRows.forEach { r ->
            val due = r.get("due_date", LocalDate::class.java)
            val late = ChronoUnit.DAYS.between(due, asOfDate)
            val bal = Money.of(r.get("balance_amount", BigDecimal::class.java))
            alerts += ExecutiveAlertDto(
                code = "OVERDUE_AR",
                severity = AlertSeverity.CRITICAL,
                module = "AR",
                title = "Piutang Jatuh Tempo: ${r.get("cust_name", String::class.java)} (${r.get("invoice_no", String::class.java)})",
                detail = "Terlambat $late hari sejak jatuh tempo $due.",
                metricValue = "Rp ${bal.toPlainDecimalString()}",
            )
        }

        // 4. High Credit Limit Utilization Alert
        val crArgs = mutableListOf<Any>()
        val crWhere = StringBuilder("WHERE c.deleted_at IS NULL AND c.is_active = TRUE AND c.credit_limit > 0 ")
        applyBranchFilter(principal, branchId, "c.branch_id", crWhere, crArgs)
        val crRows = tx.dsl().fetch(
            """
            SELECT c.code, c.name, c.credit_limit, COALESCE(SUM(ar.balance_amount), 0) AS open_ar
            FROM customers c
            LEFT JOIN ar_ledgers ar ON ar.customer_id = c.id AND ar.balance_amount > 0
            $crWhere
            GROUP BY c.id, c.code, c.name, c.credit_limit
            """.trimIndent(),
            *crArgs.toTypedArray(),
        )
        crRows.forEach { r ->
            val limit = r.get("credit_limit", BigDecimal::class.java)
            val openAr = r.get("open_ar", BigDecimal::class.java)
            if (limit > BigDecimal.ZERO && openAr > BigDecimal.ZERO) {
                val pct = openAr.multiply(BigDecimal("100")).divide(limit, 2, RoundingMode.HALF_UP)
                if (pct >= creditPct) {
                    alerts += ExecutiveAlertDto(
                        code = "CREDIT_RISK",
                        severity = if (pct >= BigDecimal("100")) AlertSeverity.CRITICAL else AlertSeverity.WARNING,
                        module = "SALES",
                        title = "Utilisasi Limit Kredit Tinggi: ${r.get("name", String::class.java)}",
                        detail = "Piutang terbuka mencapai $pct% dari limit Rp ${Money.of(limit).toPlainDecimalString()}.",
                        metricValue = "$pct%",
                    )
                }
            }
        }

        // 5. Pending Approvals (PO + SO)
        val pendArgs1 = mutableListOf<Any>()
        val pendWhere1 = StringBuilder("WHERE status = 'PENDING_APPROVAL' ")
        applyBranchFilter(principal, branchId, "branch_id", pendWhere1, pendArgs1)
        val pendingPo = tx.dsl().fetchOne("SELECT COUNT(*) FROM purchase_orders $pendWhere1", *pendArgs1.toTypedArray())!!.get(0, Long::class.java)
        val pendArgs2 = mutableListOf<Any>()
        val pendWhere2 = StringBuilder("WHERE status = 'PENDING_APPROVAL' ")
        applyBranchFilter(principal, branchId, "branch_id", pendWhere2, pendArgs2)
        val pendingSo = tx.dsl().fetchOne("SELECT COUNT(*) FROM sales_orders $pendWhere2", *pendArgs2.toTypedArray())!!.get(0, Long::class.java)
        if (pendingPo + pendingSo > 0L) {
            alerts += ExecutiveAlertDto(
                code = "PENDING_APPROVAL",
                severity = AlertSeverity.INFO,
                module = "WORKFLOW",
                title = "Dokumen Menunggu Persetujuan",
                detail = "Terdapat $pendingPo Purchase Order dan $pendingSo Sales Order menunggu approval.",
                metricValue = "${pendingPo + pendingSo} dokumen",
            )
        }

        return alerts
    }

    // =========================================================================
    // Internal Reusable Analytical Queries (Shared with ReportingBiService)
    // =========================================================================

    internal data class SalesAggResult(
        val netSales: Money,
        val netCogs: Money,
        val invoiceCount: Int,
    )

    internal fun querySalesTotals(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
        warehouseId: String?,
        divisionId: String?,
        salesmanId: String?,
    ): SalesAggResult {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE si.invoice_date BETWEEN ? AND ? AND si.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "si.branch_id", where, args)
        if (!warehouseId.isNullOrBlank()) {
            where.append("AND dord.warehouse_id = ? ")
            args.add(parseUuid(warehouseId, "warehouseId"))
        }
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND si.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }
        if (!divisionId.isNullOrBlank()) {
            where.append("AND sm.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }

        val siRow = tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(si.subtotal - si.discount_total), 0) AS net_sales,
                   COALESCE(SUM(si.total_cogs), 0) AS cogs,
                   COUNT(si.id) AS inv_cnt
            FROM sales_invoices si
            JOIN delivery_orders dord ON dord.id = si.delivery_order_id
            LEFT JOIN salesmen sm ON sm.id = si.salesman_id
            $where
            """.trimIndent(),
            *args.toTypedArray(),
        )!!

        // Subtract sales returns in period
        val retArgs = mutableListOf<Any>(from, to)
        val retWhere = StringBuilder("WHERE sr.return_date BETWEEN ? AND ? AND sr.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "sr.branch_id", retWhere, retArgs)
        if (!warehouseId.isNullOrBlank()) {
            retWhere.append("AND sr.warehouse_id = ? ")
            retArgs.add(parseUuid(warehouseId, "warehouseId"))
        }
        if (!salesmanId.isNullOrBlank()) {
            retWhere.append("AND si.salesman_id = ? ")
            retArgs.add(parseUuid(salesmanId, "salesmanId"))
        }
        if (!divisionId.isNullOrBlank()) {
            retWhere.append("AND sm.division_id = ? ")
            retArgs.add(parseUuid(divisionId, "divisionId"))
        }

        val srRow = tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(sr.total_amount), 0) AS ret_amt,
                   COALESCE(SUM(sr.total_cogs), 0) AS ret_cogs
            FROM sales_returns sr
            JOIN sales_invoices si ON si.id = sr.sales_invoice_id
            LEFT JOIN salesmen sm ON sm.id = si.salesman_id
            $retWhere
            """.trimIndent(),
            *retArgs.toTypedArray(),
        )!!

        val netSales = siRow.get("net_sales", BigDecimal::class.java).subtract(srRow.get("ret_amt", BigDecimal::class.java))
        val netCogs = siRow.get("cogs", BigDecimal::class.java).subtract(srRow.get("ret_cogs", BigDecimal::class.java))
        return SalesAggResult(
            netSales = Money.of(netSales),
            netCogs = Money.of(netCogs),
            invoiceCount = siRow.get("inv_cnt", Long::class.java).toInt(),
        )
    }

    internal fun queryPurchaseTotals(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
        warehouseId: String?,
    ): Money {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE pi.invoice_date BETWEEN ? AND ? AND pi.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "pi.branch_id", where, args)
        if (!warehouseId.isNullOrBlank()) {
            where.append("AND gr.warehouse_id = ? ")
            args.add(parseUuid(warehouseId, "warehouseId"))
        }
        val piSub = tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(pi.subtotal), 0)
            FROM purchase_invoices pi
            JOIN goods_receipts gr ON gr.id = pi.goods_receipt_id
            $where
            """.trimIndent(),
            *args.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        val retArgs = mutableListOf<Any>(from, to)
        val retWhere = StringBuilder("WHERE pr.return_date BETWEEN ? AND ? AND pr.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "pr.branch_id", retWhere, retArgs)
        if (!warehouseId.isNullOrBlank()) {
            retWhere.append("AND pr.warehouse_id = ? ")
            retArgs.add(parseUuid(warehouseId, "warehouseId"))
        }
        val prRet = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(pr.total_amount), 0) FROM purchase_returns pr $retWhere",
            *retArgs.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        return Money.of(piSub.subtract(prRet))
    }

    internal fun queryProductPerformance(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
        warehouseId: String?,
        divisionId: String?,
        salesmanId: String?,
        limit: Int = 50,
    ): List<TopProductPerformanceDto> {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE si.invoice_date BETWEEN ? AND ? AND si.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "si.branch_id", where, args)
        if (!warehouseId.isNullOrBlank()) {
            where.append("AND dord.warehouse_id = ? ")
            args.add(parseUuid(warehouseId, "warehouseId"))
        }
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND si.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }
        if (!divisionId.isNullOrBlank()) {
            where.append("AND sm.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }
        args.add(limit)

        return tx.dsl().fetch(
            """
            SELECT p.id, p.sku, p.name,
                   COALESCE(SUM(doi.delivered_qty_base), 0) AS qty_base,
                   COALESCE(SUM(
                       CASE WHEN soi.ordered_qty > 0
                            THEN (soi.line_total - soi.tax_amount) * (doi.delivered_qty / soi.ordered_qty)
                            ELSE 0 END
                   ), 0) AS net_sales,
                   COALESCE(SUM(doi.cogs_amount), 0) AS cogs
            FROM sales_invoices si
            JOIN delivery_orders dord ON dord.id = si.delivery_order_id
            JOIN delivery_order_items doi ON doi.delivery_order_id = dord.id
            JOIN sales_order_items soi ON soi.id = doi.sales_order_item_id
            JOIN products p ON p.id = doi.product_id
            LEFT JOIN salesmen sm ON sm.id = si.salesman_id
            $where
            GROUP BY p.id, p.sku, p.name
            ORDER BY net_sales DESC
            LIMIT ?
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            val sales = Money.of(r.get("net_sales", BigDecimal::class.java))
            val cogs = Money.of(r.get("cogs", BigDecimal::class.java))
            val gp = sales - cogs
            TopProductPerformanceDto(
                productId = r.get("id", UUID::class.java).toString(),
                sku = r.get("sku", String::class.java),
                productName = r.get("name", String::class.java),
                qtySoldBase = r.get("qty_base", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                netSales = sales,
                cogs = cogs,
                grossProfit = gp,
                grossMarginPercent = KpiCalculator.grossMarginPercent(sales, cogs).toPlainString(),
            )
        }
    }

    internal fun queryCustomerPerformance(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
        divisionId: String?,
        salesmanId: String?,
    ): List<Triple<String, Pair<String, String>, Money>> {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE si.invoice_date BETWEEN ? AND ? AND si.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "si.branch_id", where, args)
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND si.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }
        if (!divisionId.isNullOrBlank()) {
            where.append("AND sm.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }

        return tx.dsl().fetch(
            """
            SELECT c.id, c.code, c.name,
                   COALESCE(SUM(si.subtotal - si.discount_total), 0) AS net_sales
            FROM sales_invoices si
            JOIN customers c ON c.id = si.customer_id
            LEFT JOIN salesmen sm ON sm.id = si.salesman_id
            $where
            GROUP BY c.id, c.code, c.name
            ORDER BY net_sales DESC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            Triple(
                r.get("id", UUID::class.java).toString(),
                r.get("code", String::class.java) to r.get("name", String::class.java),
                Money.of(r.get("net_sales", BigDecimal::class.java)),
            )
        }
    }

    internal fun queryBranchPerformance(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
    ): List<BranchPerformanceDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE b.deleted_at IS NULL ")
        applyBranchFilter(principal, branchId, "b.id", where, args)

        val branches = tx.dsl().fetch("SELECT b.id, b.code, b.name FROM branches b $where ORDER BY b.code ASC", *args.toTypedArray())
        return branches.map { b ->
            val bid = b.get("id", UUID::class.java)
            val bStr = bid.toString()
            val agg = querySalesTotals(principal, from, to, bStr, null, null, null)
            val target = queryTargetOmzetTotal(principal, from, to, bStr, null, null)
            val activeOutlets = countActiveOutlets(principal, from, to, bStr, null, null)
            BranchPerformanceDto(
                branchId = bStr,
                branchCode = b.get("code", String::class.java),
                branchName = b.get("name", String::class.java),
                targetOmzet = target,
                actualOmzet = agg.netSales,
                achievementPercent = KpiCalculator.achievementPercent(agg.netSales, target).toPlainString(),
                grossProfit = agg.netSales - agg.netCogs,
                invoiceCount = agg.invoiceCount,
                activeOutlets = activeOutlets,
            )
        }.sortedByDescending { it.actualOmzet.normalized }
    }

    internal fun computeSalesmanKpis(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        prevFrom: LocalDate,
        prevTo: LocalDate,
        branchId: String?,
        divisionId: String?,
        salesmanId: String?,
    ): List<SalesmanKpiRowDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE sm.deleted_at IS NULL ")
        applyBranchFilter(principal, branchId, "sm.branch_id", where, args)
        if (!divisionId.isNullOrBlank()) {
            where.append("AND sm.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND sm.id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }

        val salesmen = tx.dsl().fetch(
            """
            SELECT sm.id, sm.code, sm.name, b.code AS branch_code, d.name AS div_name
            FROM salesmen sm
            JOIN branches b ON b.id = sm.branch_id
            LEFT JOIN divisions d ON d.id = sm.division_id
            $where
            ORDER BY sm.code ASC
            """.trimIndent(),
            *args.toTypedArray(),
        )

        val monthPairs = monthsInRange(from, to)
        val raw = salesmen.map { sm ->
            val sid = sm.get("id", UUID::class.java)
            val sidStr = sid.toString()
            val cur = querySalesTotals(principal, from, to, branchId, null, divisionId, sidStr)
            val prev = querySalesTotals(principal, prevFrom, prevTo, branchId, null, divisionId, sidStr)

            // Target for this salesman in overlapping year/months
            val targetRow = querySalesmanTargetRow(sid, monthPairs)
            val targetOmzet = Money.of(targetRow.first)
            val targetEc = targetRow.second
            val targetOa = targetRow.third

            // Visits & Effective Calls
            val visitRow = tx.dsl().fetchOne(
                """
                SELECT COUNT(*) AS total_visits,
                       COALESCE(SUM(CASE WHEN is_effective_call THEN 1 ELSE 0 END), 0) AS ec_cnt
                FROM sales_visit_logs
                WHERE salesman_id = ? AND visit_date BETWEEN ? AND ?
                """.trimIndent(),
                sid, from, to,
            )!!
            val loggedVisits = visitRow.get("total_visits", Long::class.java).toInt()
            val loggedEc = visitRow.get("ec_cnt", Long::class.java).toInt()
            val effectiveCalls = if (loggedEc > 0) loggedEc else cur.invoiceCount
            val totalVisits = if (loggedVisits > 0) loggedVisits else maxOf(effectiveCalls, targetRow.fourth)

            val oa = tx.dsl().fetchOne(
                """
                SELECT COUNT(DISTINCT customer_id)
                FROM sales_invoices
                WHERE salesman_id = ? AND invoice_date BETWEEN ? AND ? AND status = 'POSTED'
                """.trimIndent(),
                sid, from, to,
            )!!.get(0, Long::class.java).toInt()

            val gp = cur.netSales - cur.netCogs
            SalesmanKpiRowDto(
                rank = 0,
                salesmanId = sidStr,
                salesmanCode = sm.get("code", String::class.java),
                salesmanName = sm.get("name", String::class.java),
                branchCode = sm.get("branch_code", String::class.java),
                divisionName = sm.get("div_name", String::class.java),
                targetOmzet = targetOmzet,
                actualOmzet = cur.netSales,
                achievementPercent = KpiCalculator.achievementPercent(cur.netSales, targetOmzet).toPlainString(),
                targetEc = targetEc,
                effectiveCalls = effectiveCalls,
                targetOa = targetOa,
                outletActive = oa,
                totalVisits = totalVisits,
                strikeRatePercent = KpiCalculator.strikeRatePercent(effectiveCalls, totalVisits).toPlainString(),
                averageOrderValue = KpiCalculator.averageOrderValue(cur.netSales, cur.invoiceCount),
                grossProfit = gp,
                grossMarginPercent = KpiCalculator.grossMarginPercent(cur.netSales, cur.netCogs).toPlainString(),
                previousOmzet = prev.netSales,
                growthPercent = KpiCalculator.growthPercent(cur.netSales, prev.netSales).toPlainString(),
            )
        }

        return raw.sortedByDescending { it.actualOmzet.normalized }
            .mapIndexed { idx, row -> row.copy(rank = idx + 1) }
    }

    private fun querySalesTrend(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        granularity: DashboardGranularity,
        branchId: String?,
        warehouseId: String?,
        divisionId: String?,
        salesmanId: String?,
    ): List<SalesTrendPointDto> {
        val bucketExpr = when (granularity) {
            DashboardGranularity.DAILY -> "TO_CHAR(si.invoice_date, 'YYYY-MM-DD')"
            DashboardGranularity.WEEKLY -> "TO_CHAR(si.invoice_date, 'IYYY-\"W\"IW')"
            DashboardGranularity.MONTHLY -> "TO_CHAR(si.invoice_date, 'YYYY-MM')"
            DashboardGranularity.YEARLY -> "TO_CHAR(si.invoice_date, 'YYYY')"
        }
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE si.invoice_date BETWEEN ? AND ? AND si.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "si.branch_id", where, args)
        if (!warehouseId.isNullOrBlank()) {
            where.append("AND dord.warehouse_id = ? ")
            args.add(parseUuid(warehouseId, "warehouseId"))
        }
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND si.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }
        if (!divisionId.isNullOrBlank()) {
            where.append("AND sm.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }

        return tx.dsl().fetch(
            """
            SELECT $bucketExpr AS bucket,
                   COALESCE(SUM(si.subtotal - si.discount_total), 0) AS sales_amt,
                   COALESCE(SUM(si.total_cogs), 0) AS cogs_amt,
                   COUNT(si.id) AS inv_cnt
            FROM sales_invoices si
            JOIN delivery_orders dord ON dord.id = si.delivery_order_id
            LEFT JOIN salesmen sm ON sm.id = si.salesman_id
            $where
            GROUP BY bucket
            ORDER BY bucket ASC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            val s = Money.of(r.get("sales_amt", BigDecimal::class.java))
            val c = Money.of(r.get("cogs_amt", BigDecimal::class.java))
            SalesTrendPointDto(
                periodLabel = r.get("bucket", String::class.java),
                salesAmount = s,
                cogsAmount = c,
                grossProfit = s - c,
                invoiceCount = r.get("inv_cnt", Long::class.java).toInt(),
            )
        }
    }

    private fun queryLedgerTotals(
        principal: AuthPrincipal,
        table: String,
        asOf: LocalDate,
        branchId: String?,
    ): Pair<Money, Money> {
        val args = mutableListOf<Any>(asOf)
        val where = StringBuilder("WHERE balance_amount > 0 ")
        applyBranchFilter(principal, branchId, "branch_id", where, args)
        val row = tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(balance_amount), 0) AS tot,
                   COALESCE(SUM(CASE WHEN due_date < ? THEN balance_amount ELSE 0 END), 0) AS ovd
            FROM $table
            $where
            """.trimIndent(),
            *args.toTypedArray(),
        )!!
        return Money.of(row.get("tot", BigDecimal::class.java)) to Money.of(row.get("ovd", BigDecimal::class.java))
    }

    private fun queryInventoryValuation(principal: AuthPrincipal, branchId: String?, warehouseId: String?): Money {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE sb.on_hand_qty > 0 ")
        applyBranchFilter(principal, branchId, "w.branch_id", where, args)
        if (!warehouseId.isNullOrBlank()) {
            where.append("AND sb.warehouse_id = ? ")
            args.add(parseUuid(warehouseId, "warehouseId"))
        }
        val amt = tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(sb.on_hand_qty * sb.unit_cost), 0)
            FROM stock_batches sb
            JOIN warehouses w ON w.id = sb.warehouse_id
            $where
            """.trimIndent(),
            *args.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)
        return Money.of(amt)
    }

    private fun queryTargetOmzetTotal(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
        divisionId: String?,
        salesmanId: String?,
    ): Money {
        val months = monthsInRange(from, to)
        if (months.isEmpty()) return Money.ZERO
        val args = mutableListOf<Any>()
        val periodCond = months.joinToString(" OR ") { "(t.fiscal_year = ? AND t.period_month = ?)" }
        months.forEach { (y, m) -> args.add(y); args.add(m) }
        val where = StringBuilder("WHERE ($periodCond) ")
        applyBranchFilter(principal, branchId, "t.branch_id", where, args)
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND t.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        } else {
            // Prefer salesman-level targets if present, otherwise branch-level targets to avoid double counting
            val salesSum = queryTargetRaw(where.toString() + "AND t.salesman_id IS NOT NULL", args)
            if (salesSum > BigDecimal.ZERO) return Money.of(salesSum)
            where.append("AND t.salesman_id IS NULL ")
        }
        if (!divisionId.isNullOrBlank()) {
            where.append("AND t.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }
        return Money.of(queryTargetRaw(where.toString(), args))
    }

    private fun queryTargetRaw(whereClause: String, args: List<Any>): BigDecimal =
        tx.dsl().fetchOne("SELECT COALESCE(SUM(t.target_omzet), 0) FROM sales_targets t $whereClause", *args.toTypedArray())!!
            .get(0, BigDecimal::class.java)

    private data class Quad(val first: BigDecimal, val second: Int, val third: Int, val fourth: Int)

    private fun querySalesmanTargetRow(salesmanId: UUID, months: List<Pair<Int, Int>>): Quad {
        if (months.isEmpty()) return Quad(BigDecimal.ZERO, 0, 0, 0)
        val args = mutableListOf<Any>(salesmanId)
        val cond = months.joinToString(" OR ") { "(fiscal_year = ? AND period_month = ?)" }
        months.forEach { (y, m) -> args.add(y); args.add(m) }
        val r = tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(target_omzet), 0) AS omz,
                   COALESCE(SUM(target_ec), 0) AS ec,
                   COALESCE(SUM(target_oa), 0) AS oa,
                   COALESCE(SUM(target_visits), 0) AS vis
            FROM sales_targets
            WHERE salesman_id = ? AND ($cond)
            """.trimIndent(),
            *args.toTypedArray(),
        )!!
        return Quad(
            r.get("omz", BigDecimal::class.java),
            r.get("ec", Long::class.java).toInt(),
            r.get("oa", Long::class.java).toInt(),
            r.get("vis", Long::class.java).toInt(),
        )
    }

    private fun countActiveOutlets(
        principal: AuthPrincipal,
        from: LocalDate,
        to: LocalDate,
        branchId: String?,
        divisionId: String?,
        salesmanId: String?,
    ): Int {
        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE si.invoice_date BETWEEN ? AND ? AND si.status = 'POSTED' ")
        applyBranchFilter(principal, branchId, "si.branch_id", where, args)
        if (!salesmanId.isNullOrBlank()) {
            where.append("AND si.salesman_id = ? ")
            args.add(parseUuid(salesmanId, "salesmanId"))
        }
        if (!divisionId.isNullOrBlank()) {
            where.append("AND sm.division_id = ? ")
            args.add(parseUuid(divisionId, "divisionId"))
        }
        return tx.dsl().fetchOne(
            "SELECT COUNT(DISTINCT si.customer_id) FROM sales_invoices si LEFT JOIN salesmen sm ON sm.id = si.salesman_id $where",
            *args.toTypedArray(),
        )!!.get(0, Long::class.java).toInt()
    }

    private fun previousPeriodRange(from: LocalDate, to: LocalDate): Pair<LocalDate, LocalDate> {
        val ymFrom = YearMonth.from(from)
        if (from == ymFrom.atDay(1) && to == ymFrom.atEndOfMonth()) {
            val prevYm = ymFrom.minusMonths(1)
            return prevYm.atDay(1) to prevYm.atEndOfMonth()
        }
        val span = ChronoUnit.DAYS.between(from, to) + 1
        return from.minusDays(span) to from.minusDays(1)
    }

    private fun monthsInRange(from: LocalDate, to: LocalDate): List<Pair<Int, Int>> {
        val result = mutableListOf<Pair<Int, Int>>()
        var cur = YearMonth.from(from)
        val end = YearMonth.from(to)
        while (!cur.isAfter(end)) {
            result += cur.year to cur.monthValue
            cur = cur.plusMonths(1)
        }
        return result
    }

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
