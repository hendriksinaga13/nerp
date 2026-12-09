package id.nerp.desktop.presentation

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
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
import id.nerp.desktop.application.FinanceTab
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AccountingPeriodStatus
import id.nerp.shared.dto.JournalStatus
import id.nerp.shared.dto.TaxInvoiceType
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpDataGrid
import id.nerp.ui.components.NerpErrorBanner
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import java.time.LocalDate

@Composable
fun FinanceModuleView(state: WorkspaceState, root: RootComponent) {
    val canPost = state.hasPermission(Permission.FINANCE_JOURNAL_POST)
    val canClose = state.hasPermission(Permission.FINANCE_PERIOD_CLOSE)

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("Keuangan & Akuntansi (Double-Entry Bookkeeping)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Jurnal otomatis terintegrasi operasional, Kas & Bank, Laporan Keuangan real-time, Pajak PPN, dan Period Closing.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (state.activeFinanceTab == FinanceTab.Journals && canPost) {
                NerpButton(
                    text = "Buat Jurnal Umum",
                    onClick = { root.setShowManualJournalDialog(true) },
                    kind = ButtonKind.Accent,
                    icon = NerpIcon.Tambah.painter(),
                )
            }
        }

        ScrollableSubTabBar(
            tabs = FinanceTab.entries,
            selectedTab = state.activeFinanceTab,
            labelOf = { it.label },
            iconOf = { it.icon },
            onSelect = root::selectFinanceTab,
        )

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshFinanceTab() })
        }

        when (state.activeFinanceTab) {
            FinanceTab.Journals -> JournalsSubTab(state, root, canPost)
            FinanceTab.CashBank -> CashBankSubTab(state)
            FinanceTab.Reports -> FinancialReportsSubTab(state)
            FinanceTab.Tax -> TaxSubTab(state)
            FinanceTab.Periods -> PeriodsSubTab(state, root, canClose)
        }
    }

    if (state.showManualJournalDialog) {
        ManualJournalModal(
            state = state,
            onDismiss = { root.setShowManualJournalDialog(false) },
            onSubmit = { date, desc, debitCoaId, creditCoaId, amount ->
                root.createManualJournal(date, desc, debitCoaId, creditCoaId, amount)
            },
        )
    }
}

@Composable
private fun JournalsSubTab(state: WorkspaceState, root: RootComponent, canPost: Boolean) {
    NerpDataGrid(
        items = state.journals,
        loading = state.loadingData,
        emptyTitle = "Belum ada jurnal akuntansi",
        emptySubtitle = "Jurnal otomatis terbentuk dari transaksi Pembelian, Penjualan, Pengiriman, Pembayaran, dan Kas/Bank.",
        page = 1,
        totalPages = 1,
        totalItems = state.journals.size.toLong(),
        onPageChange = {},
        header = {
            Text("No Jurnal / Tanggal", Modifier.width(195.dp), style = MaterialTheme.typography.labelLarge)
            Text("Sumber & Deskripsi", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
            Text("Debit / Kredit", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
            Text("Status", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
            Text("Aksi", Modifier.width(105.dp), style = MaterialTheme.typography.labelLarge)
        },
        rowContent = { j ->
            Column(Modifier.width(195.dp)) {
                Text(j.journalNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                Text("${j.entryDate} • ${j.periodCode}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
            Column(Modifier.weight(1f)) {
                Text(j.description, style = MaterialTheme.typography.bodyMedium)
                Text(
                    "${j.sourceType.name}${j.sourceNo?.let { " • $it" } ?: ""} (${j.lines.size} baris)",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Text(formatRupiah(j.totalDebit), Modifier.width(160.dp), style = NerpNumberStyle)
            Box(Modifier.width(115.dp)) {
                NerpStatusBadge(
                    j.status.name,
                    if (j.status == JournalStatus.POSTED) BadgeTone.Success else BadgeTone.Warning,
                )
            }
            Box(Modifier.width(105.dp)) {
                if (canPost && j.status == JournalStatus.POSTED) {
                    var confirmReverse by remember { mutableStateOf(false) }
                    NerpButton(
                        text = "Reverse",
                        onClick = { confirmReverse = true },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                    if (confirmReverse) {
                        var reason by remember { mutableStateOf("Koreksi jurnal via Desktop") }
                        AlertDialog(
                            onDismissRequest = { confirmReverse = false },
                            shape = NerpShapes.dialog,
                            title = { Text("Konfirmasi Reverse Jurnal ${j.journalNo}", style = MaterialTheme.typography.titleMedium) },
                            text = {
                                Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                                    Text("Buat jurnal pembalik permanen untuk ${j.journalNo} (${formatRupiah(j.totalDebit)})?", style = MaterialTheme.typography.bodySmall)
                                    OutlinedTextField(
                                        value = reason,
                                        onValueChange = { reason = it },
                                        label = { Text("Alasan Reversal") },
                                        singleLine = true,
                                    )
                                }
                            },
                            confirmButton = {
                                NerpButton(
                                    text = "Ya, Reverse Jurnal",
                                    onClick = {
                                        root.reverseJournal(j.id, reason.trim().ifEmpty { "Koreksi jurnal via Desktop" })
                                        confirmReverse = false
                                    },
                                    kind = ButtonKind.Danger,
                                )
                            },
                            dismissButton = { NerpButton("Batal", onClick = { confirmReverse = false }, kind = ButtonKind.Secondary) },
                        )
                    }
                }
            }
        },
    )
}

@Composable
private fun CashBankSubTab(state: WorkspaceState) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        if (state.cashBankAccounts.isNotEmpty()) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                state.cashBankAccounts.take(4).forEach { acc ->
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Text("${acc.code} • ${acc.accountType.name}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text(acc.name, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                            Text("Rp ${acc.currentBookBalance.toPlainDecimalString()}", style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                        }
                    }
                }
            }
        }

        NerpDataGrid(
            items = state.cashBankTransactions,
            loading = state.loadingData,
            emptyTitle = "Belum ada transaksi Kas/Bank manual",
            emptySubtitle = "Penerimaan (Cash In), Pengeluaran (Cash Out), dan Transfer Antar Bank tampil di sini beserta nomor jurnal.",
            page = 1,
            totalPages = 1,
            totalItems = state.cashBankTransactions.size.toLong(),
            onPageChange = {},
            header = {
                Text("No Transaksi / Tanggal", Modifier.width(195.dp), style = MaterialTheme.typography.labelLarge)
                Text("Tipe", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                Text("Akun & Keterangan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Nominal", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                Text("Jurnal", Modifier.width(165.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { tx ->
                Column(Modifier.width(195.dp)) {
                    Text(tx.txNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text(tx.txDate, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Box(Modifier.width(120.dp)) { NerpStatusBadge(tx.txType.name, BadgeTone.Info) }
                Column(Modifier.weight(1f)) {
                    Text(tx.cashBankAccountName, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                    Text(tx.description, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text("Rp ${tx.amount.toPlainDecimalString()}", Modifier.width(160.dp), style = NerpNumberStyle)
                Text(tx.journalNo, Modifier.width(165.dp), style = NerpNumberStyle)
            },
        )
    }
}

@Composable
private fun FinancialReportsSubTab(state: WorkspaceState) {
    var selectedReport by remember { mutableStateOf("TB") }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
            listOf(
                "TB" to "Trial Balance",
                "BS" to "Neraca (Balance Sheet)",
                "PL" to "Laba Rugi (P&L)",
                "CF" to "Arus Kas (Cash Flow)",
            ).forEach { (code, label) ->
                NerpButton(
                    text = label,
                    onClick = { selectedReport = code },
                    kind = if (selectedReport == code) ButtonKind.Accent else ButtonKind.Secondary,
                    size = ButtonSize.Small,
                )
            }
        }

        Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
            when (selectedReport) {
                "TB" -> {
                    val tb = state.trialBalance
                    if (tb != null) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                            FinanceMetricCard("Total Debit Akhir", "Rp ${tb.totalEndingDebit.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Total Kredit Akhir", "Rp ${tb.totalEndingCredit.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Status Neraca Saldo", if (tb.balanced) "SEIMBANG (BALANCED)" else "TIDAK SEIMBANG", Modifier.weight(1f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("Neraca Saldo (${tb.dateFrom} s/d ${tb.dateTo})", style = MaterialTheme.typography.titleMedium)
                                HorizontalDivider()
                                tb.rows.forEach { row ->
                                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                        Text("${row.coaCode} — ${row.coaName}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                                        Text("Dr Rp ${row.endingDebit.toPlainDecimalString()}", Modifier.width(170.dp), style = NerpNumberStyle)
                                        Text("Cr Rp ${row.endingCredit.toPlainDecimalString()}", Modifier.width(170.dp), style = NerpNumberStyle)
                                    }
                                }
                            }
                        }
                    }
                }
                "BS" -> {
                    val bs = state.balanceSheet
                    if (bs != null) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                            FinanceMetricCard("Total Aset", "Rp ${bs.totalAssets.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Total Liabilitas", "Rp ${bs.totalLiabilities.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Total Ekuitas + Laba Berjalan", "Rp ${bs.totalEquity.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Aset == Liabilitas + Ekuitas", if (bs.balanced) "SEIMBANG" else "SELISIH", Modifier.weight(0.9f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("ASET (per ${bs.asOfDate})", style = MaterialTheme.typography.titleMedium)
                                bs.assets.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", "Rp ${l.amount.toPlainDecimalString()}") }
                                Spacer(Modifier.height(NerpSpace.sm))
                                HorizontalDivider()
                                Text("LIABILITAS", style = MaterialTheme.typography.titleMedium)
                                bs.liabilities.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", "Rp ${l.amount.toPlainDecimalString()}") }
                                Spacer(Modifier.height(NerpSpace.sm))
                                HorizontalDivider()
                                Text("EKUITAS", style = MaterialTheme.typography.titleMedium)
                                bs.equity.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", "Rp ${l.amount.toPlainDecimalString()}") }
                                StatementRow("Laba/Rugi Tahun Berjalan (Unclosed)", "Rp ${bs.currentNetIncome.toPlainDecimalString()}", bold = true)
                            }
                        }
                    }
                }
                "PL" -> {
                    val pl = state.profitAndLoss
                    if (pl != null) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                            FinanceMetricCard("Pendapatan Bersih", "Rp ${pl.netRevenue.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Total HPP (COGS)", "Rp ${pl.totalCogs.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Laba Kotor (${pl.grossMarginPercent}%)", "Rp ${pl.grossProfit.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Laba Bersih", "Rp ${pl.netProfit.toPlainDecimalString()}", Modifier.weight(1f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("PENDAPATAN (${pl.dateFrom} s/d ${pl.dateTo})", style = MaterialTheme.typography.titleMedium)
                                pl.revenueLines.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", "Rp ${l.amount.toPlainDecimalString()}") }
                                HorizontalDivider()
                                Text("HARGA POKOK PENJUALAN", style = MaterialTheme.typography.titleMedium)
                                pl.cogsLines.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", "Rp ${l.amount.toPlainDecimalString()}") }
                                HorizontalDivider()
                                Text("BEBAN OPERASIONAL", style = MaterialTheme.typography.titleMedium)
                                pl.expenseLines.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", "Rp ${l.amount.toPlainDecimalString()}") }
                            }
                        }
                    }
                }
                "CF" -> {
                    val cf = state.cashFlowStatement
                    if (cf != null) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                            FinanceMetricCard("Kas Awal", "Rp ${cf.openingCashBalance.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Arus Kas Operasi", "Rp ${cf.netOperatingCash.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Kas Akhir", "Rp ${cf.endingCashBalance.toPlainDecimalString()}", Modifier.weight(1f))
                            FinanceMetricCard("Rekonsiliasi GL", if (cf.reconciledWithGl) "COCOK 100%" else "SELISIH", Modifier.weight(0.9f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("Aktivitas Operasi", style = MaterialTheme.typography.titleMedium)
                                cf.operatingItems.forEach { i -> StatementRow(i.label, "Rp ${i.amount.toPlainDecimalString()}") }
                                HorizontalDivider()
                                Text("Aktivitas Investasi", style = MaterialTheme.typography.titleMedium)
                                cf.investingItems.forEach { i -> StatementRow(i.label, "Rp ${i.amount.toPlainDecimalString()}") }
                                HorizontalDivider()
                                Text("Aktivitas Pendanaan", style = MaterialTheme.typography.titleMedium)
                                cf.financingItems.forEach { i -> StatementRow(i.label, "Rp ${i.amount.toPlainDecimalString()}") }
                            }
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun TaxSubTab(state: WorkspaceState) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        state.taxSummary?.let { t ->
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                FinanceMetricCard("PPN Masukan (${t.inputInvoiceCount})", "Rp ${t.totalInputPpn.toPlainDecimalString()}", Modifier.weight(1f))
                FinanceMetricCard("PPN Keluaran (${t.outputInvoiceCount})", "Rp ${t.totalOutputPpn.toPlainDecimalString()}", Modifier.weight(1f))
                FinanceMetricCard("Kurang / Lebih Bayar PPN", "Rp ${t.netPpnPayable.toPlainDecimalString()}", Modifier.weight(1.2f))
            }
        }
        NerpDataGrid(
            items = state.taxInvoices,
            loading = state.loadingData,
            emptyTitle = "Belum ada faktur pajak PPN",
            emptySubtitle = "PPN Masukan & Keluaran otomatis tercatat dari Faktur Pembelian dan Faktur Penjualan.",
            page = 1,
            totalPages = 1,
            totalItems = state.taxInvoices.size.toLong(),
            onPageChange = {},
            header = {
                Text("No Faktur Pajak", Modifier.width(210.dp), style = MaterialTheme.typography.labelLarge)
                Text("Jenis", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                Text("Lawan Transaksi", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("DPP", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                Text("PPN", Modifier.width(140.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { f ->
                Column(Modifier.width(210.dp)) {
                    Text(f.taxInvoiceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("${f.taxDate} • ${f.sourceNo}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Box(Modifier.width(120.dp)) {
                    NerpStatusBadge(
                        if (f.taxType == TaxInvoiceType.OUTPUT_VAT) "PPN KELUARAN" else "PPN MASUKAN",
                        if (f.taxType == TaxInvoiceType.OUTPUT_VAT) BadgeTone.Warning else BadgeTone.Info,
                    )
                }
                Text(f.partnerName, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text("Rp ${f.dppAmount.toPlainDecimalString()}", Modifier.width(150.dp), style = NerpNumberStyle)
                Text("Rp ${f.ppnAmount.toPlainDecimalString()}", Modifier.width(140.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
            },
        )
    }
}

@Composable
private fun PeriodsSubTab(state: WorkspaceState, root: RootComponent, canClose: Boolean) {
    NerpDataGrid(
        items = state.accountingPeriods,
        loading = state.loadingData,
        emptyTitle = "Belum ada periode akuntansi",
        emptySubtitle = "Periode akuntansi otomatis terbentuk saat transaksi diposting dan dapat ditutup (Period Closing) untuk mengunci perubahan.",
        page = 1,
        totalPages = 1,
        totalItems = state.accountingPeriods.size.toLong(),
        onPageChange = {},
        header = {
            Text("Periode", Modifier.width(130.dp), style = MaterialTheme.typography.labelLarge)
            Text("Rentang Tanggal", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
            Text("Status", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
            Text("Aksi", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
        },
        rowContent = { p ->
            Text(p.periodCode, Modifier.width(130.dp), style = NerpNumberStyle, fontWeight = FontWeight.Bold)
            Text("${p.startDate} s/d ${p.endDate}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
            Box(Modifier.width(120.dp)) {
                NerpStatusBadge(
                    p.status.name,
                    if (p.status == AccountingPeriodStatus.OPEN) BadgeTone.Success else BadgeTone.Danger,
                )
            }
            Box(Modifier.width(150.dp)) {
                if (canClose && p.status == AccountingPeriodStatus.OPEN) {
                    var confirmClose by remember { mutableStateOf(false) }
                    NerpButton(
                        text = "Tutup Periode",
                        onClick = { confirmClose = true },
                        kind = ButtonKind.Danger,
                        size = ButtonSize.Small,
                    )
                    if (confirmClose) {
                        NerpConfirmDialog(
                            title = "Konfirmasi Tutup Periode ${p.periodCode}",
                            message = "Tutup periode akuntansi ${p.periodCode} (${p.startDate} s/d ${p.endDate})? Setelah ditutup, tidak ada transaksi atau jurnal baru yang dapat diposting pada periode ini.",
                            confirmLabel = "Ya, Tutup Periode",
                            confirmKind = ButtonKind.Danger,
                            onDismiss = { confirmClose = false },
                            onConfirm = { root.closeAccountingPeriod(p.periodCode) },
                        )
                    }
                }
            }
        },
    )
}

@Composable
private fun ManualJournalModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (date: String, description: String, debitCoaId: String, creditCoaId: String, amount: String) -> Unit,
) {
    val postable = remember(state.chartOfAccounts) { state.chartOfAccounts.filter { it.isPostable && it.isActive } }
    var date by remember { mutableStateOf(LocalDate.now().toString()) }
    var desc by remember { mutableStateOf("") }
    var amount by remember { mutableStateOf("") }
    var debitIdx by remember(postable) { mutableStateOf(0) }
    var creditIdx by remember(postable) { mutableStateOf(if (postable.size > 1) 1 else 0) }
    val safeDebit = postable.getOrNull(debitIdx)
    val safeCredit = postable.getOrNull(creditIdx)

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Jurnal Umum Manual (Double-Entry)") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(date, { date = it }, label = { Text("Tanggal (YYYY-MM-DD)") }, singleLine = true)
                OutlinedTextField(desc, { desc = it }, label = { Text("Deskripsi Jurnal") }, singleLine = true)
                OutlinedTextField(amount, { amount = it }, label = { Text("Nominal (IDR)") }, singleLine = true)
                if (postable.size >= 2 && safeDebit != null && safeCredit != null) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                        Text("Debit: ${safeDebit.code} ${safeDebit.name}", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        NerpButton("Ganti", onClick = { debitIdx = (debitIdx + 1) % postable.size }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                        Text("Kredit: ${safeCredit.code} ${safeCredit.name}", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        NerpButton("Ganti", onClick = { creditIdx = (creditIdx + 1) % postable.size }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    }
                } else {
                    Text("Memuat Chart of Accounts...", color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Posting Jurnal",
                onClick = {
                    if (safeDebit != null && safeCredit != null) {
                        onSubmit(date, desc, safeDebit.id, safeCredit.id, amount)
                    }
                },
                enabled = state.blockingOverlayMessage == null && safeDebit != null && safeCredit != null && desc.isNotBlank() && amount.isNotBlank() && safeDebit.id != safeCredit.id,
                kind = ButtonKind.Accent,
            )
        },
        dismissButton = {
            NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary)
        },
    )
}

@Composable
private fun FinanceMetricCard(label: String, value: String, modifier: Modifier = Modifier) =
    NerpMetricCard(label = label, value = value, modifier = modifier)

@Composable
private fun StatementRow(label: String, value: String, bold: Boolean = false) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        Text(label, style = MaterialTheme.typography.bodyMedium, fontWeight = if (bold) FontWeight.Bold else FontWeight.Normal)
        Text(value, style = NerpNumberStyle, fontWeight = if (bold) FontWeight.Bold else FontWeight.Normal)
    }
}
