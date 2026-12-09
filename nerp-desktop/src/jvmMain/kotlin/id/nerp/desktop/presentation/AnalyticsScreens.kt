package id.nerp.desktop.presentation

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AlertSeverity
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
import id.nerp.ui.theme.NerpSpace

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
                ExecMetricTile("Total Penjualan (DPP)", "Rp ${dash.totalSales.toPlainDecimalString()}", "Growth: ${dash.salesGrowthPercent}%", Modifier.weight(1f))
                ExecMetricTile("Total Pembelian", "Rp ${dash.totalPurchases.toPlainDecimalString()}", "${dash.dateFrom}..${dash.dateTo}", Modifier.weight(1f))
                ExecMetricTile("Gross Profit (${dash.grossMarginPercent}%)", "Rp ${dash.grossProfit.toPlainDecimalString()}", "Net Profit: Rp ${dash.netProfit.toPlainDecimalString()}", Modifier.weight(1f))
                ExecMetricTile("Saldo Kas & Bank", "Rp ${dash.cashAndBankBalance.toPlainDecimalString()}", "Valuasi Stok: Rp ${dash.inventoryValuation.toPlainDecimalString()}", Modifier.weight(1f))
            }

            // Row 2 AR/AP + Target vs Realization
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                ExecMetricTile("Total Piutang (AR)", "Rp ${dash.totalReceivable.toPlainDecimalString()}", "Overdue: Rp ${dash.overdueReceivable.toPlainDecimalString()}", Modifier.weight(1f))
                ExecMetricTile("Total Hutang (AP)", "Rp ${dash.totalPayable.toPlainDecimalString()}", "Overdue: Rp ${dash.overduePayable.toPlainDecimalString()}", Modifier.weight(1f))
                NerpTargetProgressBar(
                    label = "Target vs Realisasi Penjualan",
                    actualText = "Rp ${dash.totalSales.toPlainDecimalString()}",
                    targetText = "Rp ${dash.salesTarget.toPlainDecimalString()}",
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
                        "${it.sku} ${it.productName}" to (it.netSales.normalized.toDouble() to "Rp ${it.netSales.toPlainDecimalString()}")
                    },
                    accentColor = NerpPalette.Orange500,
                    modifier = Modifier.weight(1f),
                )
            }

            // Branch Performance & Intelligent Alerts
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
                                    Text("Rp ${b.actualOmzet.toPlainDecimalString()} (${b.achievementPercent}%)", style = NerpNumberStyle)
                                }
                            }
                        }
                    }
                }

                NerpCard(Modifier.weight(1f)) {
                    Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("Peringatan & Aktivitas Penting (${dash.alerts.size})", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                        HorizontalDivider()
                        if (dash.alerts.isEmpty()) {
                            Text("Seluruh indikator operasional berada dalam batas aman.", style = MaterialTheme.typography.bodySmall, color = NerpPalette.Success)
                        } else {
                            dash.alerts.take(6).forEach { a ->
                                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                    Column(Modifier.weight(1f)) {
                                        Text(a.title, style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                                        Text(a.detail, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                    }
                                    NerpStatusBadge(
                                        a.severity.name,
                                        when (a.severity) {
                                            AlertSeverity.CRITICAL -> BadgeTone.Danger
                                            AlertSeverity.WARNING -> BadgeTone.Warning
                                            AlertSeverity.INFO -> BadgeTone.Info
                                        },
                                    )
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

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
    ) {
        Text("Sales Performance & KPI (Target, EC, OA, Strike Rate, Pareto 80/20)", style = MaterialTheme.typography.titleLarge)

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshSalesKpi() })
        }

        if (kpi != null) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                ExecMetricTile("Realisasi Omzet", "Rp ${kpi.totalActualOmzet.toPlainDecimalString()}", "Target: Rp ${kpi.totalTargetOmzet.toPlainDecimalString()} (${kpi.overallAchievementPercent}%)", Modifier.weight(1.2f))
                ExecMetricTile("EC / OA", "${kpi.totalEffectiveCalls} EC / ${kpi.totalOutletActive} OA", "Strike Rate: ${kpi.overallStrikeRatePercent}%", Modifier.weight(1f))
                ExecMetricTile("Average Order Value", "Rp ${kpi.overallAov.toPlainDecimalString()}", "Gross Margin: ${kpi.overallGrossMarginPercent}%", Modifier.weight(1f))
                ExecMetricTile("Sales Growth", "${kpi.overallGrowthPercent}%", "vs Periode Sebelumnya", Modifier.weight(0.9f))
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
                                Text("Rp ${sm.actualOmzet.toPlainDecimalString()} (${sm.achievementPercent}%)", Modifier.width(210.dp), style = NerpNumberStyle)
                                Text("EC ${sm.effectiveCalls} | OA ${sm.outletActive} | SR ${sm.strikeRatePercent}%", Modifier.width(210.dp), style = NerpNumberStyle)
                                Text("AOV Rp ${sm.averageOrderValue.toPlainDecimalString()}", Modifier.width(160.dp), style = NerpNumberStyle)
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
}

// =============================================================================
// Module 11: Reporting & Business Intelligence (12 Reports + Excel/PDF + Quartz)
// =============================================================================

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ReportingBiView(state: WorkspaceState, root: RootComponent) {
    val canExport = state.user.isSuperAdmin || Permission.REPORT_EXPORT.code in state.user.permissions
    val report = state.activeTabularReport

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("Pusat Pelaporan & Business Intelligence (12 Laporan)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Filter dinamis, rekonsiliasi data sumber, ekspor Excel (.xlsx) & PDF (.pdf), serta Scheduled Reports Quartz.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (canExport) {
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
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

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshReportingBi() })
        }

        if (report != null) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md), verticalAlignment = Alignment.CenterVertically) {
                Text(report.title, Modifier.weight(1f), style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                NerpStatusBadge(
                    if (report.reconciled) "TEREKONSILIASI 100%" else "SELISIH REKONSILIASI",
                    if (report.reconciled) BadgeTone.Success else BadgeTone.Danger,
                )
            }

            if (report.summaryMetrics.isNotEmpty()) {
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                    report.summaryMetrics.take(4).forEach { m ->
                        ExecMetricTile(m.label, m.value, report.reconciliationNote.take(42), Modifier.weight(1f))
                    }
                }
            }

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
                    report.columns.take(6).forEach { col ->
                        Text(col.label, Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    }
                },
                rowContent = { rowMap ->
                    report.columns.take(6).forEach { col ->
                        Text(
                            text = rowMap[col.key] ?: "-",
                            modifier = Modifier.weight(1f),
                            style = if (col.numeric) NerpNumberStyle else MaterialTheme.typography.bodySmall,
                        )
                    }
                },
            )
        }
    }
}

@Composable
private fun ExecMetricTile(title: String, value: String, subtitle: String, modifier: Modifier = Modifier) {
    NerpCard(modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(title, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text(value, style = NerpNumberStyle, fontWeight = FontWeight.Bold)
            Text(subtitle, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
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
                            Text("Rp ${p.amount.toPlainDecimalString()}", style = NerpNumberStyle)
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
