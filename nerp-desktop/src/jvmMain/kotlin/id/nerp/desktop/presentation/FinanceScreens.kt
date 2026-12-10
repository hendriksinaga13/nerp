package id.nerp.desktop.presentation

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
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
import androidx.compose.runtime.LaunchedEffect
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
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.AccountingPeriodStatus
import id.nerp.shared.dto.CashBankAccountType
import id.nerp.shared.dto.CashBankTxType
import id.nerp.shared.dto.CashFlowCategory
import id.nerp.shared.dto.JournalEntryDto
import id.nerp.shared.dto.JournalStatus
import id.nerp.shared.dto.ReconciliationStatus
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
            Column(Modifier.weight(1f)) {
                Text("Keuangan & Akuntansi (Double-Entry Bookkeeping)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Jurnal umum & detail, Buku Besar (GL), Kas & Bank + Rekonsiliasi, Laporan Keuangan real-time, Pajak PPN, dan Period Closing.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            when (state.activeFinanceTab) {
                FinanceTab.Journals -> if (canPost) {
                    NerpButton(
                        text = "Buat Jurnal Umum",
                        onClick = { root.setShowManualJournalDialog(true) },
                        kind = ButtonKind.Accent,
                        icon = NerpIcon.Tambah.painter(),
                    )
                }
                FinanceTab.CashBank -> if (canPost) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton("+ Akun Kas/Bank", onClick = { root.setActiveFinanceModal("CASH_ACCOUNT") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("+ Transaksi Kas/Bank", onClick = { root.setActiveFinanceModal("CASH_TX") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        NerpButton("Rekonsiliasi Bank", onClick = { root.setActiveFinanceModal("BANK_RECON") }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                    }
                }
                FinanceTab.Tax -> if (canPost) {
                    NerpButton("+ Faktur Pajak Manual", onClick = { root.setActiveFinanceModal("TAX_INVOICE") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                }
                FinanceTab.Periods -> if (canClose || canPost) {
                    NerpButton("+ Buat Periode", onClick = { root.setActiveFinanceModal("PERIOD") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                }
                else -> Unit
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
            FinanceTab.GeneralLedger -> GeneralLedgerSubTab(state, root)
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

    state.selectedJournalDetail?.let { detail ->
        JournalDetailModal(journal = detail, onDismiss = { root.openJournalDetail(null) })
    }

    when (state.activeFinanceModal) {
        "CASH_ACCOUNT" -> CreateCashBankAccountModal(
            state = state,
            onDismiss = { root.setActiveFinanceModal(null) },
            onSubmit = root::createCashBankAccount,
        )
        "CASH_TX" -> CreateCashBankTxModal(
            state = state,
            onDismiss = { root.setActiveFinanceModal(null) },
            onSubmit = root::createCashBankTransaction,
        )
        "BANK_RECON" -> BankReconciliationModal(
            state = state,
            root = root,
            onDismiss = { root.setActiveFinanceModal(null) },
            onSubmit = root::createBankReconciliation,
        )
        "TAX_INVOICE" -> CreateTaxInvoiceModal(
            state = state,
            onDismiss = { root.setActiveFinanceModal(null) },
            onSubmit = root::createManualTaxInvoice,
        )
        "PERIOD" -> CreateAccountingPeriodModal(
            state = state,
            onDismiss = { root.setActiveFinanceModal(null) },
            onSubmit = root::createAccountingPeriod,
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
            Text("No Jurnal / Tanggal", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
            Text("Sumber & Deskripsi", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
            Text("Debit / Kredit", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
            Text("Status", Modifier.width(105.dp), style = MaterialTheme.typography.labelLarge)
            Text("Aksi", Modifier.width(235.dp), style = MaterialTheme.typography.labelLarge)
        },
        rowContent = { j ->
            Column(Modifier.width(190.dp)) {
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
            Text(formatRupiah(j.totalDebit), Modifier.width(150.dp), style = NerpNumberStyle)
            Box(Modifier.width(105.dp)) {
                NerpStatusBadge(
                    j.status.name,
                    if (j.status == JournalStatus.POSTED) BadgeTone.Success else BadgeTone.Warning,
                )
            }
            Row(Modifier.width(235.dp), horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                NerpButton(
                    text = "Detail",
                    onClick = { root.openJournalDetail(j.id) },
                    kind = ButtonKind.Secondary,
                    size = ButtonSize.Small,
                )
                NerpButton(
                    text = "Timeline",
                    onClick = { root.openDocumentTimeline("JOURNAL_ENTRY", j.id, "${j.journalNo} — ${j.description}") },
                    kind = ButtonKind.Ghost,
                    size = ButtonSize.Small,
                )
                if (canPost && j.status == JournalStatus.POSTED) {
                    var confirmReverse by remember { mutableStateOf(false) }
                    NerpButton(
                        text = "Reverse",
                        onClick = { confirmReverse = true },
                        kind = ButtonKind.Danger,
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
private fun JournalDetailModal(journal: JournalEntryDto, onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                Text("Detail Jurnal ${journal.journalNo}", style = MaterialTheme.typography.titleMedium)
                NerpStatusBadge(journal.status.name, if (journal.status == JournalStatus.POSTED) BadgeTone.Success else BadgeTone.Warning)
            }
        },
        text = {
            Column(
                Modifier.width(620.dp).heightIn(max = 460.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                Text(
                    "Tanggal: ${journal.entryDate} • Periode: ${journal.periodCode} • Sumber: ${journal.sourceType.name}${journal.sourceNo?.let { " ($it)" } ?: ""}",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
                Text(journal.description, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.Medium)
                HorizontalDivider()
                Row(Modifier.fillMaxWidth()) {
                    Text("#", Modifier.width(28.dp), style = MaterialTheme.typography.labelMedium)
                    Text("Akun CoA & Keterangan", Modifier.weight(1f), style = MaterialTheme.typography.labelMedium)
                    Text("Debit", Modifier.width(135.dp), style = MaterialTheme.typography.labelMedium)
                    Text("Kredit", Modifier.width(135.dp), style = MaterialTheme.typography.labelMedium)
                }
                HorizontalDivider()
                journal.lines.forEach { ln ->
                    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                        Text("${ln.lineNo}", Modifier.width(28.dp), style = NerpNumberStyle)
                        Column(Modifier.weight(1f)) {
                            Text("${ln.coaCode} — ${ln.coaName}", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                            if (!ln.description.isNullOrBlank()) {
                                Text(ln.description!!, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                        Text(formatRupiah(ln.debit), Modifier.width(135.dp), style = NerpNumberStyle)
                        Text(formatRupiah(ln.credit), Modifier.width(135.dp), style = NerpNumberStyle)
                    }
                    HorizontalDivider()
                }
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End) {
                    Text("Total Debit: ${formatRupiah(journal.totalDebit)}   |   Total Kredit: ${formatRupiah(journal.totalCredit)}", style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                }
            }
        },
        confirmButton = { NerpButton("Tutup", onClick = onDismiss, kind = ButtonKind.Primary) },
    )
}

@Composable
private fun GeneralLedgerSubTab(state: WorkspaceState, root: RootComponent) {
    val postable = remember(state.chartOfAccounts) { state.chartOfAccounts.filter { it.isPostable && it.isActive } }
    val selectedCoa = postable.find { it.id == (state.selectedGlCoaId ?: state.generalLedgerReport?.coaId) } ?: postable.firstOrNull()
    val gl = state.generalLedgerReport

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        NerpOptionRow(
            label = "Pilih Akun Buku Besar (General Ledger)",
            options = postable,
            selected = selectedCoa,
            labelOf = { "${it.code} — ${it.name}" },
            onSelect = { root.selectGeneralLedgerCoa(it.id) },
            emptyText = "Memuat daftar Chart of Accounts...",
        )

        if (gl != null) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpMetricCard("Saldo Awal (${gl.dateFrom})", formatRupiah(gl.openingBalance), Modifier.weight(1f), subtitle = "${gl.coaCode} (${gl.normalBalance})")
                NerpMetricCard("Total Mutasi Debit", formatRupiah(gl.totalDebit), Modifier.weight(1f))
                NerpMetricCard("Total Mutasi Kredit", formatRupiah(gl.totalCredit), Modifier.weight(1f))
                NerpMetricCard("Saldo Akhir (${gl.dateTo})", formatRupiah(gl.endingBalance), Modifier.weight(1f), subtitle = "${gl.entries.size} mutasi")
            }

            NerpDataGrid(
                items = gl.entries,
                loading = state.loadingData,
                emptyTitle = "Belum ada mutasi pada akun ${gl.coaCode} — ${gl.coaName}",
                emptySubtitle = "Pilih akun lain atau buat jurnal pada rentang tanggal aktif.",
                page = 1,
                totalPages = 1,
                totalItems = gl.entries.size.toLong(),
                onPageChange = {},
                header = {
                    Text("Tanggal / Jurnal", Modifier.width(185.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Sumber & Keterangan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    Text("Debit", Modifier.width(135.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Kredit", Modifier.width(135.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Saldo Berjalan", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                },
                rowContent = { e ->
                    Column(Modifier.width(185.dp)) {
                        Text(e.journalNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text(e.entryDate, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    Column(Modifier.weight(1f)) {
                        Text(e.description, style = MaterialTheme.typography.bodySmall)
                        Text("${e.sourceType.name}${e.sourceNo?.let { " • $it" } ?: ""}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    Text(formatRupiah(e.debit), Modifier.width(135.dp), style = NerpNumberStyle)
                    Text(formatRupiah(e.credit), Modifier.width(135.dp), style = NerpNumberStyle)
                    Text(formatRupiah(e.runningBalance), Modifier.width(150.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                },
            )
        }
    }
}

@Composable
private fun CashBankSubTab(state: WorkspaceState) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        if (state.cashBankAccounts.isNotEmpty()) {
            Row(
                Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(NerpSpace.md),
            ) {
                state.cashBankAccounts.forEach { acc ->
                    NerpCard(Modifier.width(240.dp)) {
                        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Text("${acc.code} • ${acc.accountType.name}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text(acc.name, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                            Text(formatRupiah(acc.currentBookBalance), style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                            Text("CoA ${acc.coaCode}${acc.bankName?.let { " • $it" } ?: ""}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                    }
                }
            }
        }

        Box(Modifier.weight(1.2f)) {
            NerpDataGrid(
                items = state.cashBankTransactions,
                loading = state.loadingData,
                emptyTitle = "Belum ada transaksi Kas/Bank manual",
                emptySubtitle = "Gunakan tombol '+ Transaksi Kas/Bank' untuk Cash In, Cash Out, dan Transfer Antar Bank.",
                page = 1,
                totalPages = 1,
                totalItems = state.cashBankTransactions.size.toLong(),
                onPageChange = {},
                header = {
                    Text("No Transaksi / Tanggal", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Tipe", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Akun & Keterangan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    Text("Nominal", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Jurnal", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                },
                rowContent = { tx ->
                    Column(Modifier.width(190.dp)) {
                        Text(tx.txNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text(tx.txDate, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    Box(Modifier.width(120.dp)) { NerpStatusBadge(tx.txType.name, BadgeTone.Info) }
                    Column(Modifier.weight(1f)) {
                        Text(tx.cashBankAccountName, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                        Text(tx.description, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    Text(formatRupiah(tx.amount), Modifier.width(150.dp), style = NerpNumberStyle)
                    Text(tx.journalNo, Modifier.width(160.dp), style = NerpNumberStyle)
                },
            )
        }

        Text("Riwayat Rekonsiliasi Bank (${state.reconciliations.size})", style = MaterialTheme.typography.titleSmall)
        Box(Modifier.weight(0.75f)) {
            NerpDataGrid(
                items = state.reconciliations,
                loading = state.loadingData,
                emptyTitle = "Belum ada rekonsiliasi bank",
                emptySubtitle = "Klik 'Rekonsiliasi Bank' untuk mencocokkan saldo rekening koran dengan buku besar.",
                page = 1,
                totalPages = 1,
                totalItems = state.reconciliations.size.toLong(),
                onPageChange = {},
                header = {
                    Text("No Rekonsiliasi / Tgl", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Akun Bank", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    Text("Saldo Bank", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Selisih", Modifier.width(135.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Status", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
                },
                rowContent = { rec ->
                    Column(Modifier.width(190.dp)) {
                        Text(rec.reconciliationNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text("${rec.statementDate} • ${rec.matchedLineCount} cocok", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                    Text(rec.accountName, Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                    Text(formatRupiah(rec.statementBalance), Modifier.width(145.dp), style = NerpNumberStyle)
                    Text(formatRupiah(rec.difference), Modifier.width(135.dp), style = NerpNumberStyle)
                    Box(Modifier.width(115.dp)) {
                        NerpStatusBadge(
                            rec.status.name,
                            if (rec.status == ReconciliationStatus.RECONCILED) BadgeTone.Success else BadgeTone.Warning,
                        )
                    }
                },
            )
        }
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
                            NerpMetricCard("Total Debit Akhir", formatRupiah(tb.totalEndingDebit), Modifier.weight(1f))
                            NerpMetricCard("Total Kredit Akhir", formatRupiah(tb.totalEndingCredit), Modifier.weight(1f))
                            NerpMetricCard("Status Neraca Saldo", if (tb.balanced) "SEIMBANG (BALANCED)" else "TIDAK SEIMBANG", Modifier.weight(1f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("Neraca Saldo (${tb.dateFrom} s/d ${tb.dateTo})", style = MaterialTheme.typography.titleMedium)
                                HorizontalDivider()
                                tb.rows.forEach { row ->
                                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                        Text("${row.coaCode} — ${row.coaName}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                                        Text("Dr ${formatRupiah(row.endingDebit)}", Modifier.width(170.dp), style = NerpNumberStyle)
                                        Text("Cr ${formatRupiah(row.endingCredit)}", Modifier.width(170.dp), style = NerpNumberStyle)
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
                            NerpMetricCard("Total Aset", formatRupiah(bs.totalAssets), Modifier.weight(1f))
                            NerpMetricCard("Total Liabilitas", formatRupiah(bs.totalLiabilities), Modifier.weight(1f))
                            NerpMetricCard("Total Ekuitas + Laba Berjalan", formatRupiah(bs.totalEquity), Modifier.weight(1f))
                            NerpMetricCard("Aset == Liabilitas + Ekuitas", if (bs.balanced) "SEIMBANG" else "SELISIH", Modifier.weight(0.9f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("ASET (per ${bs.asOfDate})", style = MaterialTheme.typography.titleMedium)
                                bs.assets.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", formatRupiah(l.amount)) }
                                Spacer(Modifier.height(NerpSpace.sm))
                                HorizontalDivider()
                                Text("LIABILITAS", style = MaterialTheme.typography.titleMedium)
                                bs.liabilities.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", formatRupiah(l.amount)) }
                                Spacer(Modifier.height(NerpSpace.sm))
                                HorizontalDivider()
                                Text("EKUITAS", style = MaterialTheme.typography.titleMedium)
                                bs.equity.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", formatRupiah(l.amount)) }
                                StatementRow("Laba/Rugi Tahun Berjalan (Unclosed)", formatRupiah(bs.currentNetIncome), bold = true)
                            }
                        }
                    }
                }
                "PL" -> {
                    val pl = state.profitAndLoss
                    if (pl != null) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                            NerpMetricCard("Pendapatan Bersih", formatRupiah(pl.netRevenue), Modifier.weight(1f))
                            NerpMetricCard("Total HPP (COGS)", formatRupiah(pl.totalCogs), Modifier.weight(1f))
                            NerpMetricCard("Laba Kotor (${pl.grossMarginPercent}%)", formatRupiah(pl.grossProfit), Modifier.weight(1f))
                            NerpMetricCard("Laba Bersih", formatRupiah(pl.netProfit), Modifier.weight(1f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("PENDAPATAN (${pl.dateFrom} s/d ${pl.dateTo})", style = MaterialTheme.typography.titleMedium)
                                pl.revenueLines.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", formatRupiah(l.amount)) }
                                HorizontalDivider()
                                Text("HARGA POKOK PENJUALAN", style = MaterialTheme.typography.titleMedium)
                                pl.cogsLines.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", formatRupiah(l.amount)) }
                                HorizontalDivider()
                                Text("BEBAN OPERASIONAL", style = MaterialTheme.typography.titleMedium)
                                pl.expenseLines.forEach { l -> StatementRow("${l.coaCode} ${l.coaName}", formatRupiah(l.amount)) }
                            }
                        }
                    }
                }
                "CF" -> {
                    val cf = state.cashFlowStatement
                    if (cf != null) {
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                            NerpMetricCard("Kas Awal", formatRupiah(cf.openingCashBalance), Modifier.weight(1f))
                            NerpMetricCard("Arus Kas Operasi", formatRupiah(cf.netOperatingCash), Modifier.weight(1f))
                            NerpMetricCard("Kas Akhir", formatRupiah(cf.endingCashBalance), Modifier.weight(1f))
                            NerpMetricCard("Rekonsiliasi GL", if (cf.reconciledWithGl) "COCOK 100%" else "SELISIH", Modifier.weight(0.9f))
                        }
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                                Text("Aktivitas Operasi", style = MaterialTheme.typography.titleMedium)
                                cf.operatingItems.forEach { i -> StatementRow(i.label, formatRupiah(i.amount)) }
                                HorizontalDivider()
                                Text("Aktivitas Investasi", style = MaterialTheme.typography.titleMedium)
                                cf.investingItems.forEach { i -> StatementRow(i.label, formatRupiah(i.amount)) }
                                HorizontalDivider()
                                Text("Aktivitas Pendanaan", style = MaterialTheme.typography.titleMedium)
                                cf.financingItems.forEach { i -> StatementRow(i.label, formatRupiah(i.amount)) }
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
                NerpMetricCard("PPN Masukan (${t.inputInvoiceCount})", formatRupiah(t.totalInputPpn), Modifier.weight(1f))
                NerpMetricCard("PPN Keluaran (${t.outputInvoiceCount})", formatRupiah(t.totalOutputPpn), Modifier.weight(1f))
                NerpMetricCard("Kurang / Lebih Bayar PPN", formatRupiah(t.netPpnPayable), Modifier.weight(1.2f))
            }
        }
        NerpDataGrid(
            items = state.taxInvoices,
            loading = state.loadingData,
            emptyTitle = "Belum ada faktur pajak PPN",
            emptySubtitle = "PPN Masukan & Keluaran otomatis tercatat dari Faktur Pembelian/Penjualan atau input manual.",
            page = 1,
            totalPages = 1,
            totalItems = state.taxInvoices.size.toLong(),
            onPageChange = {},
            header = {
                Text("No Faktur Pajak", Modifier.width(210.dp), style = MaterialTheme.typography.labelLarge)
                Text("Jenis", Modifier.width(125.dp), style = MaterialTheme.typography.labelLarge)
                Text("Lawan Transaksi", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("DPP", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                Text("PPN", Modifier.width(140.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { f ->
                Column(Modifier.width(210.dp)) {
                    Text(f.taxInvoiceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("${f.taxDate} • ${f.sourceNo}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Box(Modifier.width(125.dp)) {
                    NerpStatusBadge(
                        if (f.taxType == TaxInvoiceType.OUTPUT_VAT) "PPN KELUARAN" else "PPN MASUKAN",
                        if (f.taxType == TaxInvoiceType.OUTPUT_VAT) BadgeTone.Warning else BadgeTone.Info,
                    )
                }
                Text(f.partnerName, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text(formatRupiah(f.dppAmount), Modifier.width(150.dp), style = NerpNumberStyle)
                Text(formatRupiah(f.ppnAmount), Modifier.width(140.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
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
        emptySubtitle = "Klik '+ Buat Periode' atau posting transaksi untuk membuka periode akuntansi.",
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
    var debitCoaId by remember(postable) { mutableStateOf(postable.getOrNull(0)?.id ?: "") }
    var creditCoaId by remember(postable) { mutableStateOf(postable.getOrNull(1)?.id ?: postable.getOrNull(0)?.id ?: "") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Jurnal Umum Manual (Double-Entry)") },
        text = {
            Column(
                Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(date, { date = it }, label = { Text("Tanggal (YYYY-MM-DD)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(desc, { desc = it }, label = { Text("Deskripsi Jurnal") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(amount, { amount = it }, label = { Text("Nominal (IDR)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Akun Debit",
                    options = postable,
                    selected = postable.find { it.id == debitCoaId },
                    labelOf = { "${it.code} ${it.name}" },
                    onSelect = { debitCoaId = it.id },
                )
                NerpOptionRow(
                    label = "Akun Kredit",
                    options = postable,
                    selected = postable.find { it.id == creditCoaId },
                    labelOf = { "${it.code} ${it.name}" },
                    onSelect = { creditCoaId = it.id },
                )
                if (debitCoaId.isNotEmpty() && debitCoaId == creditCoaId) {
                    Text("Akun Debit dan Akun Kredit harus berbeda.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Posting Jurnal",
                onClick = { onSubmit(date, desc, debitCoaId, creditCoaId, amount) },
                enabled = state.blockingOverlayMessage == null && debitCoaId.isNotEmpty() && creditCoaId.isNotEmpty() && debitCoaId != creditCoaId && desc.isNotBlank() && amount.isNotBlank(),
                kind = ButtonKind.Accent,
            )
        },
        dismissButton = {
            NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary)
        },
    )
}

@Composable
private fun CreateCashBankAccountModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, accountType: CashBankAccountType, coaId: String, bankName: String, accountNumber: String, openingBalance: String) -> Unit,
) {
    val assetCoas = remember(state.chartOfAccounts) { state.chartOfAccounts.filter { it.isPostable && it.isActive && it.accountType == AccountType.ASSET } }
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var accountType by remember { mutableStateOf(CashBankAccountType.BANK) }
    var selectedCoaId by remember(assetCoas) { mutableStateOf(assetCoas.firstOrNull()?.id ?: "") }
    var bankName by remember { mutableStateOf("") }
    var accountNumber by remember { mutableStateOf("") }
    var openingBalance by remember { mutableStateOf("0") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Akun Kas / Bank", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(code, { code = it.uppercase() }, label = { Text("Kode Akun (mis. BCA-01, KAS-HO)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(name, { name = it }, label = { Text("Nama Akun Kas / Bank") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Jenis Akun",
                    options = CashBankAccountType.entries,
                    selected = accountType,
                    labelOf = { it.name },
                    onSelect = { accountType = it },
                )
                NerpOptionRow(
                    label = "Link Akun CoA (Aset Kas/Bank)",
                    options = assetCoas,
                    selected = assetCoas.find { it.id == selectedCoaId },
                    labelOf = { "${it.code} ${it.name}" },
                    onSelect = { selectedCoaId = it.id },
                )
                if (accountType == CashBankAccountType.BANK) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                        OutlinedTextField(bankName, { bankName = it }, label = { Text("Nama Bank") }, modifier = Modifier.weight(1f), singleLine = true)
                        OutlinedTextField(accountNumber, { accountNumber = it }, label = { Text("No. Rekening") }, modifier = Modifier.weight(1f), singleLine = true)
                    }
                }
                OutlinedTextField(openingBalance, { openingBalance = it }, label = { Text("Saldo Awal (IDR)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Akun",
                onClick = { onSubmit(code, name, accountType, selectedCoaId, bankName, accountNumber, openingBalance) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2 && selectedCoaId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateCashBankTxModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (CashBankTxType, String, String?, String?, String, String, CashFlowCategory, String, String) -> Unit,
) {
    val postable = remember(state.chartOfAccounts) { state.chartOfAccounts.filter { it.isPostable && it.isActive } }
    var txType by remember { mutableStateOf(CashBankTxType.CASH_OUT) }
    var accountId by remember(state.cashBankAccounts) { mutableStateOf(state.cashBankAccounts.firstOrNull()?.id ?: "") }
    var counterAccountId by remember(state.cashBankAccounts) { mutableStateOf(state.cashBankAccounts.getOrNull(1)?.id ?: "") }
    var counterCoaId by remember(postable) { mutableStateOf(postable.firstOrNull()?.id ?: "") }
    var txDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var amount by remember { mutableStateOf("") }
    var cfCat by remember { mutableStateOf(CashFlowCategory.OPERATING) }
    var referenceNo by remember { mutableStateOf("") }
    var description by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Catat Transaksi Kas & Bank", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 520.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Jenis Transaksi",
                    options = CashBankTxType.entries,
                    selected = txType,
                    labelOf = { it.name },
                    onSelect = { txType = it },
                )
                NerpOptionRow(
                    label = if (txType == CashBankTxType.BANK_TRANSFER) "Akun Sumber" else "Akun Kas / Bank",
                    options = state.cashBankAccounts,
                    selected = state.cashBankAccounts.find { it.id == accountId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { accountId = it.id },
                )
                if (txType == CashBankTxType.BANK_TRANSFER) {
                    NerpOptionRow(
                        label = "Akun Tujuan Transfer",
                        options = state.cashBankAccounts.filter { it.id != accountId },
                        selected = state.cashBankAccounts.find { it.id == counterAccountId && it.id != accountId },
                        labelOf = { "${it.code} — ${it.name}" },
                        onSelect = { counterAccountId = it.id },
                        emptyText = "Minimal perlu 2 akun Kas/Bank untuk transfer.",
                    )
                } else {
                    NerpOptionRow(
                        label = "Akun Lawan (CoA)",
                        options = postable,
                        selected = postable.find { it.id == counterCoaId },
                        labelOf = { "${it.code} ${it.name}" },
                        onSelect = { counterCoaId = it.id },
                    )
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(txDate, { txDate = it }, label = { Text("Tanggal") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(amount, { amount = it }, label = { Text("Nominal (IDR)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                NerpOptionRow(
                    label = "Kategori Arus Kas",
                    options = CashFlowCategory.entries,
                    selected = cfCat,
                    labelOf = { it.name },
                    onSelect = { cfCat = it },
                )
                OutlinedTextField(referenceNo, { referenceNo = it }, label = { Text("No. Referensi / Bukti (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(description, { description = it }, label = { Text("Keterangan Transaksi") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            val counterValid = if (txType == CashBankTxType.BANK_TRANSFER) {
                counterAccountId.isNotEmpty() && counterAccountId != accountId
            } else {
                counterCoaId.isNotEmpty()
            }
            NerpButton(
                text = "Posting Transaksi",
                onClick = {
                    onSubmit(
                        txType,
                        accountId,
                        if (txType == CashBankTxType.BANK_TRANSFER) counterAccountId else null,
                        if (txType != CashBankTxType.BANK_TRANSFER) counterCoaId else null,
                        txDate,
                        amount,
                        cfCat,
                        referenceNo,
                        description,
                    )
                },
                enabled = state.blockingOverlayMessage == null && accountId.isNotEmpty() && counterValid && amount.isNotBlank() && description.isNotBlank(),
                kind = ButtonKind.Accent,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun BankReconciliationModal(
    state: WorkspaceState,
    root: RootComponent,
    onDismiss: () -> Unit,
    onSubmit: (cashBankAccountId: String, statementDate: String, statementBalance: String, matchedLineIds: List<String>, notes: String) -> Unit,
) {
    var selectedAccountId by remember(state.cashBankAccounts) { mutableStateOf(state.cashBankAccounts.firstOrNull()?.id ?: "") }
    var statementDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var statementBalance by remember { mutableStateOf("") }
    var notes by remember { mutableStateOf("") }
    var matchedIds by remember(selectedAccountId) { mutableStateOf<Set<String>>(emptySet()) }

    LaunchedEffect(selectedAccountId) {
        if (selectedAccountId.isNotEmpty()) {
            root.loadUnreconciledBankLines(selectedAccountId)
        }
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Rekonsiliasi Rekening Bank", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.width(560.dp).heightIn(max = 520.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Akun Kas / Bank",
                    options = state.cashBankAccounts,
                    selected = state.cashBankAccounts.find { it.id == selectedAccountId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedAccountId = it.id },
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(statementDate, { statementDate = it }, label = { Text("Tgl Rekening Koran") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(statementBalance, { statementBalance = it }, label = { Text("Saldo Akhir Bank (IDR)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())

                HorizontalDivider()
                Text("Baris Jurnal Belum Direkonsiliasi (${state.unreconciledBankLines.size}, dipilih ${matchedIds.size})", style = MaterialTheme.typography.labelLarge)
                if (state.unreconciledBankLines.isEmpty()) {
                    Text("Tidak ada mutasi jurnal yang belum dicocokkan untuk akun ini.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    state.unreconciledBankLines.forEach { ln ->
                        val checked = ln.journalLineId in matchedIds
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                            Checkbox(
                                checked = checked,
                                onCheckedChange = { matchedIds = if (it) matchedIds + ln.journalLineId else matchedIds - ln.journalLineId },
                            )
                            Column(Modifier.weight(1f)) {
                                Text("${ln.journalNo} (${ln.entryDate})", style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                                Text(ln.description, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            Text(formatRupiah(ln.signedAmount), style = NerpNumberStyle)
                        }
                    }
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Finalisasi Rekonsiliasi",
                onClick = { onSubmit(selectedAccountId, statementDate, statementBalance, matchedIds.toList(), notes) },
                enabled = state.blockingOverlayMessage == null && selectedAccountId.isNotEmpty() && statementBalance.isNotBlank(),
                kind = ButtonKind.Primary,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateTaxInvoiceModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (TaxInvoiceType, String, String, String, String, String, String) -> Unit,
) {
    var taxType by remember { mutableStateOf(TaxInvoiceType.OUTPUT_VAT) }
    var taxNo by remember { mutableStateOf("") }
    var partnerName by remember { mutableStateOf("") }
    var partnerNpwp by remember { mutableStateOf("") }
    var taxDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var dppAmount by remember { mutableStateOf("") }
    var ppnRate by remember { mutableStateOf("11") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Catat Faktur Pajak Manual (PPN)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Jenis Faktur Pajak",
                    options = TaxInvoiceType.entries,
                    selected = taxType,
                    labelOf = { if (it == TaxInvoiceType.OUTPUT_VAT) "PPN Keluaran" else "PPN Masukan" },
                    onSelect = { taxType = it },
                )
                OutlinedTextField(taxNo, { taxNo = it }, label = { Text("Nomor Faktur Pajak (e-Faktur)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(partnerName, { partnerName = it }, label = { Text("Nama Lawan Transaksi") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(partnerNpwp, { partnerNpwp = it }, label = { Text("NPWP Lawan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(taxDate, { taxDate = it }, label = { Text("Tanggal Pajak") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(ppnRate, { ppnRate = it }, label = { Text("Tarif PPN (%)") }, modifier = Modifier.weight(0.7f), singleLine = true)
                }
                OutlinedTextField(dppAmount, { dppAmount = it }, label = { Text("Dasar Pengenaan Pajak / DPP (IDR)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Faktur Pajak",
                onClick = { onSubmit(taxType, taxNo, partnerName, partnerNpwp, taxDate, dppAmount, ppnRate) },
                enabled = state.blockingOverlayMessage == null && taxNo.trim().length >= 3 && partnerName.trim().length >= 2 && dppAmount.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateAccountingPeriodModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (fiscalYear: Int, periodMonth: Int, notes: String) -> Unit,
) {
    val today = remember { LocalDate.now() }
    var yearStr by remember { mutableStateOf(today.year.toString()) }
    var monthStr by remember { mutableStateOf(today.monthValue.toString()) }
    var notes by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buka Periode Akuntansi Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(yearStr, { yearStr = it }, label = { Text("Tahun Fiskal (YYYY)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(monthStr, { monthStr = it }, label = { Text("Bulan (1-12)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            val yr = yearStr.toIntOrNull()
            val mo = monthStr.toIntOrNull()
            NerpButton(
                text = "Buat Periode",
                onClick = { if (yr != null && mo != null) onSubmit(yr, mo, notes) },
                enabled = state.blockingOverlayMessage == null && yr != null && yr in 2020..2100 && mo != null && mo in 1..12,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun StatementRow(label: String, value: String, bold: Boolean = false) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        Text(label, style = MaterialTheme.typography.bodyMedium, fontWeight = if (bold) FontWeight.Bold else FontWeight.Normal)
        Text(value, style = NerpNumberStyle, fontWeight = if (bold) FontWeight.Bold else FontWeight.Normal)
    }
}

