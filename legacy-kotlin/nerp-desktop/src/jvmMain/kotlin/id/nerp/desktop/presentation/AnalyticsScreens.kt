package id.nerp.desktop.presentation

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.AdminTab
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.SidebarModule
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.DashboardGranularity
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.ReportType
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.ChartBarPoint
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpDataGrid
import id.nerp.ui.components.NerpErrorBanner
import id.nerp.ui.components.NerpHorizontalBarChart
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.components.NerpTargetProgressBar
import id.nerp.ui.components.NerpTrendBarChart
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpPalette
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import id.nerp.ui.theme.NerpThemeTokens
import java.time.LocalDate

// =============================================================================
// Module 01: Executive Dashboard
// =============================================================================

@Composable
fun ExecutiveDashboardView(state: WorkspaceState, root: RootComponent) {
    val dash = state.executiveDashboard

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("Dashboard Eksekutif", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Ringkasan real-time berbasis transaksi & jurnal aktual (tanpa data statis).",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                DashboardGranularity.entries.forEach { g ->
                    NerpButton(
                        text = g.name,
                        onClick = { root.selectDashboardGranularity(g) },
                        kind = if (state.dashboardGranularity == g) ButtonKind.Primary else ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                }
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshExecutiveDashboard() })
        }

        if (dash != null) {
            // Row 1 KPI Tiles
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpMetricCard("Total Penjualan (DPP)", formatRupiah(dash.totalSales), Modifier.weight(1f), subtitle = "Growth: ${dash.salesGrowthPercent}%")
                NerpMetricCard("Total Pembelian", formatRupiah(dash.totalPurchases), Modifier.weight(1f), subtitle = "${dash.dateFrom}..${dash.dateTo}")
                NerpMetricCard("Gross Profit (${dash.grossMarginPercent}%)", formatRupiah(dash.grossProfit), Modifier.weight(1f), subtitle = "Net Profit: ${formatRupiah(dash.netProfit)}")
                NerpMetricCard("Saldo Kas & Bank", formatRupiah(dash.cashAndBankBalance), Modifier.weight(1f), subtitle = "Valuasi Stok: ${formatRupiah(dash.inventoryValuation)}")
            }

            // Row 2 AR/AP + Target vs Realization
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpMetricCard("Total Piutang (AR)", formatRupiah(dash.totalReceivable), Modifier.weight(1f), subtitle = "Overdue: ${formatRupiah(dash.overdueReceivable)}")
                NerpMetricCard("Total Hutang (AP)", formatRupiah(dash.totalPayable), Modifier.weight(1f), subtitle = "Overdue: ${formatRupiah(dash.overduePayable)}")
                NerpTargetProgressBar(
                    label = "Target vs Realisasi Penjualan",
                    actualText = formatRupiah(dash.totalSales),
                    targetText = formatRupiah(dash.salesTarget),
                    percentValue = dash.targetAchievementPercent.toDoubleOrNull() ?: 0.0,
                    modifier = Modifier.weight(2f),
                )
            }

            // Charts Row
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpTrendBarChart(
                    title = "Tren Penjualan & Gross Profit (${dash.granularity.name})",
                    primaryLabel = "Penjualan",
                    secondaryLabel = "Gross Profit",
                    points = dash.salesTrend.map {
                        ChartBarPoint(
                            label = it.periodLabel,
                            primaryValue = it.salesAmount.normalized.toDouble(),
                            secondaryValue = it.grossProfit.normalized.toDouble().coerceAtLeast(0.0),
                        )
                    },
                    modifier = Modifier.weight(1.4f),
                )
                NerpHorizontalBarChart(
                    title = "Produk Terlaris",
                    items = dash.topProducts.map {
                        "${it.sku} ${it.productName}" to (it.netSales.normalized.toDouble() to formatRupiah(it.netSales))
                    },
                    accentColor = NerpPalette.Orange500,
                    modifier = Modifier.weight(1f),
                )
            }

            // Branch Performance & Intelligent Alerts (ringkasan maks 5 + tautan ke Pusat Notifikasi)
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpCard(Modifier.weight(1f)) {
                    Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("Performa Cabang", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                        HorizontalDivider()
                        if (dash.branchPerformances.isEmpty()) {
                            Text("Belum ada data cabang.", style = MaterialTheme.typography.bodySmall)
                        } else {
                            dash.branchPerformances.forEach { b ->
                                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                    Text("${b.branchCode} — ${b.branchName}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                                    Text("${formatRupiah(b.actualOmzet)} (${b.achievementPercent}%)", style = NerpNumberStyle)
                                }
                            }
                        }
                    }
                }

                NerpCard(Modifier.weight(1f)) {
                    Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Row(
                            Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically,
                        ) {
                            Text("Ringkasan Peringatan Kritis (${dash.alerts.size})", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                            if (state.hasPermission(Permission.ADMIN_SYSTEM_CONFIG)) {
                                NerpButton(
                                    text = "Pusat Notifikasi",
                                    onClick = {
                                        root.selectModule(SidebarModule.SystemAdmin)
                                        root.selectAdminTab(AdminTab.SecurityConfig)
                                    },
                                    kind = ButtonKind.Secondary,
                                    size = ButtonSize.Small,
                                )
                            }
                        }
                        HorizontalDivider()
                        if (dash.alerts.isEmpty()) {
                            Text("Seluruh indikator operasional berada dalam batas aman.", style = MaterialTheme.typography.bodySmall, color = NerpThemeTokens.colors.success)
                        } else {
                            dash.alerts.take(5).forEach { a ->
                                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                    Column(Modifier.weight(1f)) {
                                        Text(a.title, style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                                        Text(a.detail, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                    }
                                    NerpStatusBadge(a.severity.name, severityToBadgeTone(a.severity.name))
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}

// =============================================================================
// Module 09: Sales Performance & KPI (Ranking, EC, OA, Strike Rate, Pareto)
// =============================================================================

@Composable
fun SalesKpiView(state: WorkspaceState, root: RootComponent) {
    val kpi = state.salesKpiDashboard
    val canSetTarget = state.hasPermission(Permission.SALES_ORDER_APPROVE)
    val canLogVisit = state.hasPermission(Permission.SALES_ORDER_CREATE)

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Sales Performance & KPI (Target, EC, OA, Strike Rate, Pareto 80/20)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Kelola target bulanan cabang/salesman, catat kunjungan lapangan (EC/OA), dan pantau Pareto ABC.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                if (canSetTarget) {
                    NerpButton("+ Atur Target", onClick = { root.setActiveKpiModal("TARGET") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Target.painter())
                }
                if (canLogVisit) {
                    NerpButton("+ Catat Kunjungan", onClick = { root.setActiveKpiModal("VISIT") }, kind = ButtonKind.Accent, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                }
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshSalesKpi() })
        }

        if (kpi != null) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpMetricCard("Realisasi Omzet", formatRupiah(kpi.totalActualOmzet), Modifier.weight(1.2f), subtitle = "Target: ${formatRupiah(kpi.totalTargetOmzet)} (${kpi.overallAchievementPercent}%)")
                NerpMetricCard("EC / OA", "${kpi.totalEffectiveCalls} EC / ${kpi.totalOutletActive} OA", Modifier.weight(1f), subtitle = "Strike Rate: ${kpi.overallStrikeRatePercent}%")
                NerpMetricCard("Average Order Value", formatRupiah(kpi.overallAov), Modifier.weight(1f), subtitle = "Gross Margin: ${kpi.overallGrossMarginPercent}%")
                NerpMetricCard("Sales Growth", "${kpi.overallGrowthPercent}%", Modifier.weight(0.9f), subtitle = "vs Periode Sebelumnya")
            }

            // Salesman Ranking Table
            NerpCard(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text("Peringkat Performa Salesman", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                    HorizontalDivider()
                    if (kpi.salesmanRankings.isEmpty()) {
                        Text("Belum ada data transaksi salesman pada periode ini.", style = MaterialTheme.typography.bodySmall)
                    } else {
                        kpi.salesmanRankings.forEach { sm ->
                            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                Text("#${sm.rank} ${sm.salesmanCode} — ${sm.salesmanName} (${sm.branchCode})", Modifier.weight(1.4f), style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                                Text("${formatRupiah(sm.actualOmzet)} (${sm.achievementPercent}%)", Modifier.width(210.dp), style = NerpNumberStyle)
                                Text("EC ${sm.effectiveCalls} | OA ${sm.outletActive} | SR ${sm.strikeRatePercent}%", Modifier.width(210.dp), style = NerpNumberStyle)
                                Text("AOV ${formatRupiah(sm.averageOrderValue)}", Modifier.width(160.dp), style = NerpNumberStyle)
                            }
                        }
                    }
                }
            }

            // Product & Customer Pareto 80/20
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                ParetoCard("Product Pareto (ABC 80/20)", kpi.productPareto, Modifier.weight(1f))
                ParetoCard("Customer Pareto (ABC 80/20)", kpi.customerPareto, Modifier.weight(1f))
            }
        }
    }

    when (state.activeKpiModal) {
        "TARGET" -> UpsertSalesTargetModal(
            state = state,
            onDismiss = { root.setActiveKpiModal(null) },
            onSubmit = root::upsertSalesTarget,
        )
        "VISIT" -> CreateSalesVisitModal(
            state = state,
            onDismiss = { root.setActiveKpiModal(null) },
            onSubmit = root::createSalesVisitLog,
        )
    }
}

@Composable
private fun UpsertSalesTargetModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (fiscalYear: Int, periodMonth: Int, salesmanId: String?, targetOmzet: String, targetEc: Int, targetOa: Int, targetVisits: Int) -> Unit,
) {
    val today = remember { LocalDate.now() }
    var yearStr by remember { mutableStateOf(today.year.toString()) }
    var monthStr by remember { mutableStateOf(today.monthValue.toString()) }
    var selectedSalesmanId by remember { mutableStateOf<String?>(null) }
    var targetOmzet by remember { mutableStateOf("100000000") }
    var targetEc by remember { mutableStateOf("40") }
    var targetOa by remember { mutableStateOf("25") }
    var targetVisits by remember { mutableStateOf("60") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Atur Target Penjualan Bulanan", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(yearStr, { yearStr = it }, label = { Text("Tahun") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(monthStr, { monthStr = it }, label = { Text("Bulan (1-12)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                val smOpts: List<Pair<String?, String>> = listOf(null to "Target Cabang (Umum)") + state.salesmen.map { it.id to "${it.code} — ${it.name}" }
                NerpOptionRow(
                    label = "Cakupan Target (Cabang / Salesman)",
                    options = smOpts,
                    selected = smOpts.find { it.first == selectedSalesmanId } ?: smOpts.first(),
                    labelOf = { it.second },
                    onSelect = { selectedSalesmanId = it.first },
                )
                OutlinedTextField(targetOmzet, { targetOmzet = it }, label = { Text("Target Omzet (IDR)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(targetEc, { targetEc = it }, label = { Text("Target EC") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(targetOa, { targetOa = it }, label = { Text("Target OA") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(targetVisits, { targetVisits = it }, label = { Text("Target Kunjungan") }, modifier = Modifier.weight(1f), singleLine = true)
                }
            }
        },
        confirmButton = {
            val yr = yearStr.toIntOrNull()
            val mo = monthStr.toIntOrNull()
            NerpButton(
                text = "Simpan Target",
                onClick = {
                    if (yr != null && mo != null) {
                        onSubmit(yr, mo, selectedSalesmanId, targetOmzet, targetEc.toIntOrNull() ?: 0, targetOa.toIntOrNull() ?: 0, targetVisits.toIntOrNull() ?: 0)
                    }
                },
                enabled = state.blockingOverlayMessage == null && yr != null && mo != null && mo in 1..12 && targetOmzet.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateSalesVisitModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (salesmanId: String, customerId: String, visitDate: String, isEffectiveCall: Boolean, notes: String) -> Unit,
) {
    var salesmanId by remember(state.salesmen) { mutableStateOf(state.salesmen.firstOrNull()?.id ?: "") }
    var customerId by remember(state.customers) { mutableStateOf(state.customers.firstOrNull()?.id ?: "") }
    var visitDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var isEffectiveCall by remember { mutableStateOf(true) }
    var notes by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Catat Kunjungan Salesman", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Salesman",
                    options = state.salesmen,
                    selected = state.salesmen.find { it.id == salesmanId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { salesmanId = it.id },
                    emptyText = "Tambahkan salesman di Master Data -> Organisasi & Rute terlebih dahulu.",
                )
                NerpOptionRow(
                    label = "Pelanggan / Outlet",
                    options = state.customers,
                    selected = state.customers.find { it.id == customerId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { customerId = it.id },
                    emptyText = "Tambahkan pelanggan di Master Data terlebih dahulu.",
                )
                OutlinedTextField(visitDate, { visitDate = it }, label = { Text("Tanggal Kunjungan (YYYY-MM-DD)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = isEffectiveCall, onCheckedChange = { isEffectiveCall = it })
                    Text("Effective Call (EC — menghasilkan order/transaksi)", style = MaterialTheme.typography.bodySmall)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Kunjungan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Kunjungan",
                onClick = { onSubmit(salesmanId, customerId, visitDate, isEffectiveCall, notes) },
                enabled = state.blockingOverlayMessage == null && salesmanId.isNotEmpty() && customerId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

// =============================================================================
// Module 11: Reporting & Business Intelligence (12 Reports + Excel/PDF + Quartz)
// =============================================================================

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ReportingBiView(state: WorkspaceState, root: RootComponent) {
    val canExport = state.hasPermission(Permission.REPORT_EXPORT)
    val report = state.activeTabularReport

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Pusat Pelaporan & Business Intelligence (12 Laporan)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Filter dinamis, rekonsiliasi data sumber, ekspor Excel (.xlsx) & PDF (.pdf), serta Scheduled Reports Quartz.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (canExport) {
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                    NerpButton(
                        text = "+ Buat Jadwal",
                        onClick = { root.setCreateScheduleDialog(true) },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                        icon = NerpIcon.Tambah.painter(),
                    )
                    NerpButton(
                        text = "Export Excel (.xlsx)",
                        onClick = { root.exportCurrentReport(ReportExportFormat.EXCEL) },
                        kind = ButtonKind.Primary,
                        size = ButtonSize.Small,
                        icon = NerpIcon.Ekspor.painter(),
                    )
                    NerpButton(
                        text = "Export PDF (.pdf)",
                        onClick = { root.exportCurrentReport(ReportExportFormat.PDF) },
                        kind = ButtonKind.Accent,
                        size = ButtonSize.Small,
                        icon = NerpIcon.Cetak.painter(),
                    )
                }
            }
        }

        // Selector for all 12 Mandatory Reports
        FlowRow(
            horizontalArrangement = Arrangement.spacedBy(6.dp),
            verticalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            ReportType.entries.forEach { rt ->
                NerpButton(
                    text = rt.name.replace("_REPORT", "").replace("_", " "),
                    onClick = { root.selectReportType(rt) },
                    kind = if (state.selectedReportType == rt) ButtonKind.Primary else ButtonKind.Secondary,
                    size = ButtonSize.Small,
                )
            }
        }

        if (state.exportStatusMessage != null) {
            NerpCard(Modifier.fillMaxWidth()) {
                Row(Modifier.padding(NerpSpace.sm), horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                    NerpStatusBadge("EXPORT SELESAI", BadgeTone.Success)
                    Text(state.exportStatusMessage, style = MaterialTheme.typography.bodySmall)
                }
            }
        }

        if (state.scheduleStatusMessage != null) {
            NerpCard(Modifier.fillMaxWidth()) {
                Row(Modifier.padding(NerpSpace.sm), horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                    NerpStatusBadge("QUARTZ SCHEDULE", BadgeTone.Info)
                    Text(state.scheduleStatusMessage, style = MaterialTheme.typography.bodySmall)
                }
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshReportingBi() })
        }

        if (report != null) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md), verticalAlignment = Alignment.CenterVertically) {
                Text("${report.title} (${report.columns.size} kolom)", Modifier.weight(1f), style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                NerpStatusBadge(
                    if (report.reconciled) "TEREKONSILIASI 100%" else "SELISIH REKONSILIASI",
                    if (report.reconciled) BadgeTone.Success else BadgeTone.Danger,
                )
            }

            if (report.summaryMetrics.isNotEmpty()) {
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                    report.summaryMetrics.take(4).forEach { m ->
                        NerpMetricCard(m.label, m.value, Modifier.weight(1f), subtitle = report.reconciliationNote.take(42))
                    }
                }
            }

            // Full-column scrollable data grid (menghapus pemotongan .take(6) agar seluruh kolom laporan tampil)
            val colWidth = 155.dp
            val tableWidth = (colWidth * report.columns.size + 48.dp).coerceAtLeast(860.dp)
            Box(Modifier.weight(1.3f).fillMaxWidth().horizontalScroll(rememberScrollState())) {
                Box(Modifier.width(tableWidth).fillMaxHeight()) {
                    NerpDataGrid(
                        items = report.rows,
                        loading = state.loadingData,
                        emptyTitle = "Tidak ada data laporan pada periode terpilih",
                        emptySubtitle = "Ubah filter periode atau cabang lalu tekan F5 untuk memuat ulang.",
                        page = 1,
                        totalPages = 1,
                        totalItems = report.rowCount.toLong(),
                        onPageChange = {},
                        header = {
                            report.columns.forEach { col ->
                                Text(col.label, Modifier.width(colWidth).padding(end = 8.dp), style = MaterialTheme.typography.labelLarge)
                            }
                        },
                        rowContent = { rowMap ->
                            report.columns.forEach { col ->
                                Text(
                                    text = rowMap[col.key] ?: "-",
                                    modifier = Modifier.width(colWidth).padding(end = 8.dp),
                                    style = if (col.numeric) NerpNumberStyle else MaterialTheme.typography.bodySmall,
                                )
                            }
                        },
                    )
                }
            }
        }

        // Scheduled Reports Quartz Panel
        NerpCard(Modifier.fillMaxWidth()) {
            Column(
                Modifier.padding(NerpSpace.md).heightIn(max = 200.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.xs),
            ) {
                Text("Jadwal Laporan Otomatis Quartz (${state.scheduledReports.size})", style = MaterialTheme.typography.titleSmall, fontWeight = FontWeight.SemiBold)
                HorizontalDivider()
                if (state.scheduledReports.isEmpty()) {
                    Text(
                        "Belum ada jadwal laporan otomatis. Klik '+ Buat Jadwal' untuk menjadwalkan ekspor Excel/PDF berkala via Quartz.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                } else {
                    state.scheduledReports.forEach { sch ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text("${sch.name} — ${sch.reportType.title} (${sch.exportFormat.name})", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                                Text(
                                    "Cron: ${sch.cronExpression} • Penerima: ${sch.recipientEmails} • Terakhir: ${sch.lastRunAt?.take(19)?.replace('T', ' ') ?: "Belum pernah"} (${sch.lastStatus ?: "-"})",
                                    style = MaterialTheme.typography.labelSmall,
                                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                                )
                            }
                            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs), verticalAlignment = Alignment.CenterVertically) {
                                NerpStatusBadge(if (sch.isActive) "AKTIF" else "NONAKTIF", if (sch.isActive) BadgeTone.Success else BadgeTone.Neutral)
                                if (canExport) {
                                    NerpButton("Jalankan Sekarang", onClick = { root.triggerScheduledReportNow(sch.id) }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                                }
                            }
                        }
                        HorizontalDivider()
                    }
                }
            }
        }
    }

    if (state.showCreateScheduleDialog) {
        CreateScheduledReportModal(
            state = state,
            onDismiss = { root.setCreateScheduleDialog(false) },
            onSubmit = root::createScheduledReport,
        )
    }
}

@Composable
private fun CreateScheduledReportModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (name: String, reportType: ReportType, exportFormat: ReportExportFormat, cronExpression: String, recipientEmails: String) -> Unit,
) {
    var name by remember { mutableStateOf("") }
    var reportType by remember { mutableStateOf(state.selectedReportType) }
    var exportFormat by remember { mutableStateOf(ReportExportFormat.EXCEL) }
    var cron by remember { mutableStateOf("0 0 7 * * ?") }
    var recipients by remember { mutableStateOf("direksi@nerp.local") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Jadwal Laporan Otomatis (Quartz)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(name, { name = it }, label = { Text("Nama Jadwal (mis. Penjualan Harian 07:00)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Jenis Laporan",
                    options = ReportType.entries,
                    selected = reportType,
                    labelOf = { it.name.replace("_REPORT", "").replace("_", " ") },
                    onSelect = { reportType = it },
                )
                NerpOptionRow(
                    label = "Format Ekspor",
                    options = ReportExportFormat.entries,
                    selected = exportFormat,
                    labelOf = { it.name },
                    onSelect = { exportFormat = it },
                )
                OutlinedTextField(cron, { cron = it }, label = { Text("Ekspresi Cron Quartz (6 field, mis. 0 0 7 * * ?)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(recipients, { recipients = it }, label = { Text("Email Penerima (pisahkan dengan koma)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Jadwal",
                onClick = { onSubmit(name, reportType, exportFormat, cron, recipients) },
                enabled = state.blockingOverlayMessage == null && name.trim().length >= 3 && cron.isNotBlank() && recipients.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun ParetoCard(
    title: String,
    items: List<id.nerp.shared.dto.ParetoItemDto>,
    modifier: Modifier = Modifier,
) {
    NerpCard(modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
            HorizontalDivider()
            if (items.isEmpty()) {
                Text("Belum ada data Pareto pada periode ini.", style = MaterialTheme.typography.bodySmall)
            } else {
                items.take(8).forEach { p ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text("${p.code} — ${p.name}", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                            Text("Share ${p.sharePercent}% | Kumulatif ${p.cumulativePercent}%", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                            Text(formatRupiah(p.amount), style = NerpNumberStyle)
                            NerpStatusBadge(
                                "KELAS ${p.paretoClass}",
                                when (p.paretoClass) {
                                    "A" -> BadgeTone.Success
                                    "B" -> BadgeTone.Warning
                                    else -> BadgeTone.Neutral
                                },
                            )
                        }
                    }
                }
            }
        }
    }
}

