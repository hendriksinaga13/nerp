package id.nerp.desktop.presentation

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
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
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.AdminTab
import id.nerp.desktop.application.FinanceTab
import id.nerp.desktop.application.HrmTab
import id.nerp.desktop.application.MasterTab
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.SidebarModule
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.BulkImportEntity
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import id.nerp.ui.theme.NerpThemeTokens
import java.awt.FileDialog
import java.awt.Frame
import java.io.File

private data class QuickCommandItem(
    val title: String,
    val subtitle: String,
    val badge: String,
    val keywords: String,
    val action: () -> Unit,
)

/**
 * Awesome Bar (`Ctrl+K`) — Command Palette ala Frappe Desk untuk navigasi instan ke modul/tab,
 * aksi cepat buat dokumen, serta pencarian real-time lintas entitas (Produk, Pelanggan, PO, SO, Faktur, Jurnal, Karyawan).
 */
@Composable
fun AwesomeBarModal(
    state: WorkspaceState,
    root: RootComponent,
) {
    val desk by root.deskState.collectAsState()
    if (!desk.awesomeBarOpen) return

    val tokens = NerpThemeTokens.colors
    val focusRequester = remember { FocusRequester() }
    LaunchedEffect(Unit) {
        runCatching { focusRequester.requestFocus() }
    }

    val quickCommands = remember(state.user.permissions, state.user.isSuperAdmin) {
        buildList {
            // Aksi Cepat (Quick Create & Tools)
            if (state.hasPermission(Permission.SALES_ORDER_CREATE)) {
                add(
                    QuickCommandItem(
                        title = "+ Buat Sales Order (SO) Baru",
                        subtitle = "Buka modul Penjualan & formulir pesanan pelanggan",
                        badge = "AKSI",
                        keywords = "buat so sales order penjualan pesanan baru",
                    ) {
                        root.openAwesomeBar(false)
                        root.selectModule(SidebarModule.Sales)
                        root.setActiveOperationalModal("CREATE_SO")
                    },
                )
            }
            if (state.hasPermission(Permission.PURCHASING_ORDER_CREATE)) {
                add(
                    QuickCommandItem(
                        title = "+ Buat Purchase Order (PO) Baru",
                        subtitle = "Buka modul Pembelian & formulir pesanan supplier",
                        badge = "AKSI",
                        keywords = "buat po purchase order pembelian supplier baru",
                    ) {
                        root.openAwesomeBar(false)
                        root.selectModule(SidebarModule.Purchasing)
                        root.setActiveOperationalModal("CREATE_PO")
                    },
                )
            }
            if (state.hasPermission(Permission.MASTER_PRODUCT_CREATE)) {
                add(
                    QuickCommandItem(
                        title = "+ Buat Produk Baru (3-Satuan)",
                        subtitle = "Buka Master Data -> Produk",
                        badge = "AKSI",
                        keywords = "buat produk barang sku baru master",
                    ) {
                        root.openAwesomeBar(false)
                        root.selectModule(SidebarModule.MasterData)
                        root.selectMasterTab(MasterTab.Products)
                        root.setActiveMasterModal("PRODUCT")
                    },
                )
                add(
                    QuickCommandItem(
                        title = "Impor Massal Data Excel / CSV",
                        subtitle = "Buka Wizard Impor Produk, Pelanggan, Supplier, atau CoA",
                        badge = "IMPOR",
                        keywords = "impor import excel xlsx csv bulk massal upload template",
                    ) {
                        root.openAwesomeBar(false)
                        root.openBulkImportWizard(BulkImportEntity.PRODUCTS)
                    },
                )
            }
            if (state.hasPermission(Permission.FINANCE_JOURNAL_POST)) {
                add(
                    QuickCommandItem(
                        title = "+ Buat Jurnal Umum (GL)",
                        subtitle = "Posting jurnal double-entry manual",
                        badge = "AKSI",
                        keywords = "buat jurnal umum gl akuntansi finance",
                    ) {
                        root.openAwesomeBar(false)
                        root.selectModule(SidebarModule.Finance)
                        root.selectFinanceTab(FinanceTab.Journals)
                        root.setShowManualJournalDialog(true)
                    },
                )
            }
            add(
                QuickCommandItem(
                    title = "Pengaturan Server & Docker Lokal 1-Klik",
                    subtitle = "Ganti URL server Lokal/LAN/VPS HTTPS atau kelola container pwd.yml",
                    badge = "SERVER",
                    keywords = "server docker pwd url lan vps https traefik koneksi",
                ) {
                    root.openAwesomeBar(false)
                    root.openServerSettingsDialog(true)
                },
            )

            // Navigasi Modul Sidebar
            SidebarModule.entries
                .filter { mod -> mod.requiredPermissionsAny.isEmpty() || state.hasAnyPermission(*mod.requiredPermissionsAny.toTypedArray()) }
                .forEach { mod ->
                    add(
                        QuickCommandItem(
                            title = "Buka Modul: ${mod.label}",
                            subtitle = "Navigasi langsung ke ${mod.label}",
                            badge = "MODUL",
                            keywords = "${mod.label} ${mod.name} modul menu",
                        ) {
                            root.openAwesomeBar(false)
                            root.selectModule(mod)
                        },
                    )
                }

            // Navigasi Sub-Tab Populer
            MasterTab.entries
                .filter { it.requiredPermission == null || state.hasPermission(it.requiredPermission) }
                .forEach { tab ->
                    add(
                        QuickCommandItem(
                            title = "Master Data → ${tab.label}",
                            subtitle = "Buka tab ${tab.label}",
                            badge = "TAB",
                            keywords = "master ${tab.label} ${tab.name}",
                        ) {
                            root.openAwesomeBar(false)
                            root.selectModule(SidebarModule.MasterData)
                            root.selectMasterTab(tab)
                        },
                    )
                }
            if (state.hasPermission(Permission.FINANCE_JOURNAL_VIEW)) {
                FinanceTab.entries.forEach { tab ->
                    add(
                        QuickCommandItem(
                            title = "Keuangan → ${tab.label}",
                            subtitle = "Buka tab ${tab.label}",
                            badge = "TAB",
                            keywords = "keuangan finance akuntansi ${tab.label} ${tab.name}",
                        ) {
                            root.openAwesomeBar(false)
                            root.selectModule(SidebarModule.Finance)
                            root.selectFinanceTab(tab)
                        },
                    )
                }
            }
            if (state.hasPermission(Permission.HRM_EMPLOYEE_VIEW)) {
                HrmTab.entries.forEach { tab ->
                    add(
                        QuickCommandItem(
                            title = "SDM & Payroll → ${tab.label}",
                            subtitle = "Buka tab ${tab.label}",
                            badge = "TAB",
                            keywords = "hrm sdm karyawan gaji ${tab.label} ${tab.name}",
                        ) {
                            root.openAwesomeBar(false)
                            root.selectModule(SidebarModule.Hrm)
                            root.selectHrmTab(tab)
                        },
                    )
                }
            }
            AdminTab.entries
                .filter { it.requiredPermission == null || state.hasPermission(it.requiredPermission) }
                .forEach { tab ->
                    add(
                        QuickCommandItem(
                            title = "Administrasi → ${tab.label}",
                            subtitle = "Buka tab ${tab.label}",
                            badge = "ADMIN",
                            keywords = "admin sistem ${tab.label} ${tab.name}",
                        ) {
                            root.openAwesomeBar(false)
                            root.selectModule(SidebarModule.SystemAdmin)
                            root.selectAdminTab(tab)
                        },
                    )
                }
        }
    }

    val q = desk.awesomeQuery.trim().lowercase()
    val filteredCommands = remember(q, quickCommands) {
        if (q.isEmpty()) quickCommands.take(10)
        else quickCommands.filter {
            it.title.lowercase().contains(q) ||
                it.subtitle.lowercase().contains(q) ||
                it.keywords.lowercase().contains(q)
        }.take(10)
    }

    AlertDialog(
        onDismissRequest = { root.openAwesomeBar(false) },
        shape = NerpShapes.dialog,
        modifier = Modifier.widthIn(min = 600.dp, max = 760.dp),
        title = {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                Text("Awesome Bar NERP (Ctrl+K)", style = MaterialTheme.typography.titleMedium)
                NerpStatusBadge("Lompat Modul • Aksi Cepat • Cari Dokumen", BadgeTone.Info)
            }
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(
                    value = desk.awesomeQuery,
                    onValueChange = root::updateAwesomeQuery,
                    placeholder = { Text("Ketik nama modul, aksi cepat, SKU, pelanggan, nomor PO/SO/SI/Jurnal...") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth().focusRequester(focusRequester),
                )

                Column(
                    modifier = Modifier.fillMaxWidth().heightIn(max = 420.dp).verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(6.dp),
                ) {
                    if (desk.searching) {
                        Text("Mencari dokumen di server...", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }

                    if (desk.searchResults.isNotEmpty()) {
                        Text("Hasil Dokumen & Data Server (${desk.searchResults.size})", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.primary)
                        desk.searchResults.forEach { res ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(NerpShapes.control)
                                    .border(1.dp, tokens.border, NerpShapes.control)
                                    .clickable { root.navigateFromSearchResult(res) }
                                    .padding(horizontal = 10.dp, vertical = 8.dp),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically,
                            ) {
                                Column(Modifier.weight(1f)) {
                                    Text("${res.code} — ${res.title}", style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                                    Text(res.subtitle, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                }
                                Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                    res.printableDocType?.let { docType ->
                                        NerpButton(
                                            text = "PDF",
                                            onClick = {
                                                root.openAwesomeBar(false)
                                                root.printBusinessDocument(docType, res.entityId, res.code)
                                            },
                                            kind = ButtonKind.Secondary,
                                            size = ButtonSize.Small,
                                        )
                                    }
                                    NerpButton(
                                        text = "Timeline",
                                        onClick = {
                                            root.openAwesomeBar(false)
                                            root.openDocumentTimeline(res.entityType, res.entityId, "${res.code} — ${res.title}")
                                        },
                                        kind = ButtonKind.Ghost,
                                        size = ButtonSize.Small,
                                    )
                                }
                            }
                        }
                        Spacer(Modifier.height(4.dp))
                    }

                    Text(
                        if (q.isEmpty()) "Aksi Cepat & Navigasi Populer" else "Menu & Perintah Cocok (${filteredCommands.size})",
                        style = MaterialTheme.typography.labelMedium,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                    if (filteredCommands.isEmpty()) {
                        Text("Tidak ada menu lokal yang cocok. Ketik minimal 2 karakter untuk mencari data di server.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    } else {
                        filteredCommands.forEach { cmd ->
                            Row(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(NerpShapes.control)
                                    .background(MaterialTheme.colorScheme.surfaceVariant.copy(alpha = 0.35f))
                                    .clickable { cmd.action() }
                                    .padding(horizontal = 10.dp, vertical = 8.dp),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically,
                            ) {
                                Column(Modifier.weight(1f)) {
                                    Text(cmd.title, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.Medium)
                                    Text(cmd.subtitle, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                }
                                NerpStatusBadge(cmd.badge, if (cmd.badge == "AKSI") BadgeTone.Success else BadgeTone.Neutral)
                            }
                        }
                    }
                }
            }
        },
        confirmButton = {
            NerpButton("Tutup (Esc)", onClick = { root.openAwesomeBar(false) }, kind = ButtonKind.Secondary)
        },
    )
}

/**
 * Panel Activity Timeline & Komentar Internal (menggabungkan Audit Log + catatan tim per dokumen).
 */
@Composable
fun DocumentTimelineModal(root: RootComponent) {
    val desk by root.deskState.collectAsState()
    if (!desk.timelineOpen) return

    val tokens = NerpThemeTokens.colors
    var commentText by remember(desk.timelineEntityId) { mutableStateOf("") }
    var isInternal by remember(desk.timelineEntityId) { mutableStateOf(true) }

    AlertDialog(
        onDismissRequest = root::closeDocumentTimeline,
        shape = NerpShapes.dialog,
        modifier = Modifier.widthIn(min = 560.dp, max = 720.dp),
        title = {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text("Activity Timeline & Komentar", style = MaterialTheme.typography.titleMedium)
                Text(
                    "${desk.timelineTitle} (${desk.timelineEntityType})",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!desk.timelineError.isNullOrBlank()) {
                    Text(desk.timelineError!!, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }

                OutlinedTextField(
                    value = commentText,
                    onValueChange = { commentText = it },
                    label = { Text("Tulis catatan / komentar kolaborasi tim...") },
                    modifier = Modifier.fillMaxWidth(),
                    minLines = 2,
                    maxLines = 4,
                )
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = isInternal, onCheckedChange = { isInternal = it })
                        Text("Catatan Internal", style = MaterialTheme.typography.bodySmall)
                    }
                    NerpButton(
                        text = "Kirim Komentar",
                        onClick = {
                            val toSend = commentText.trim()
                            if (toSend.length >= 2) {
                                root.submitDocumentComment(toSend, isInternal)
                                commentText = ""
                            }
                        },
                        kind = ButtonKind.Primary,
                        size = ButtonSize.Small,
                        loading = desk.submittingComment,
                        enabled = !desk.submittingComment && commentText.trim().length >= 2,
                    )
                }

                HorizontalDivider()

                Column(
                    modifier = Modifier.fillMaxWidth().heightIn(min = 160.dp, max = 340.dp).verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    if (desk.timelineLoading) {
                        Text("Memuat timeline aktivitas dokumen...", style = MaterialTheme.typography.bodySmall)
                    } else if (desk.timelineEntries.isEmpty()) {
                        Text("Belum ada aktivitas atau komentar pada dokumen ini.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    } else {
                        desk.timelineEntries.forEach { item ->
                            Column(
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .clip(NerpShapes.control)
                                    .border(1.dp, tokens.border, NerpShapes.control)
                                    .background(
                                        if (item.entryType == "COMMENT") MaterialTheme.colorScheme.surface
                                        else MaterialTheme.colorScheme.surfaceVariant.copy(alpha = 0.35f),
                                    )
                                    .padding(10.dp),
                                verticalArrangement = Arrangement.spacedBy(4.dp),
                            ) {
                                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                    Text(
                                        "${item.authorName} (@${item.authorUsername})",
                                        style = MaterialTheme.typography.labelMedium,
                                        fontWeight = FontWeight.SemiBold,
                                    )
                                    Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                        NerpStatusBadge(
                                            label = if (item.entryType == "COMMENT") "KOMENTAR" else "AUDIT",
                                            tone = if (item.entryType == "COMMENT") BadgeTone.Info else BadgeTone.Neutral,
                                        )
                                        Text(
                                            item.occurredAt.take(19).replace('T', ' '),
                                            style = MaterialTheme.typography.labelSmall,
                                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                                        )
                                    }
                                }
                                Text(item.summary, style = MaterialTheme.typography.bodySmall)
                            }
                        }
                    }
                }
            }
        },
        confirmButton = {
            NerpButton("Tutup", onClick = root::closeDocumentTimeline, kind = ButtonKind.Secondary)
        },
    )
}

/**
 * Wizard Impor Massal Excel (.xlsx) & CSV (Produk, Pelanggan, Supplier, CoA).
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun BulkImportWizardModal(root: RootComponent) {
    val desk by root.deskState.collectAsState()
    if (!desk.importDialogOpen) return

    var manualPath by remember(desk.importFileName) { mutableStateOf(desk.importFileName) }

    AlertDialog(
        onDismissRequest = root::closeBulkImportWizard,
        shape = NerpShapes.dialog,
        modifier = Modifier.widthIn(min = 580.dp, max = 760.dp),
        title = {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text("Wizard Impor Data Massal (Excel .xlsx / CSV)", style = MaterialTheme.typography.titleMedium)
                Text(
                    "1. Unduh Template Excel  →  2. Pilih File & Validasi (Dry-Run)  →  3. Impor Atomik ke PostgreSQL.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        },
        text = {
            Column(
                modifier = Modifier.fillMaxWidth().heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                Text("Pilih Target Master Data", style = MaterialTheme.typography.labelLarge)
                FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    BulkImportEntity.entries.forEach { entity ->
                        NerpButton(
                            text = entity.label,
                            onClick = { root.selectBulkImportEntity(entity) },
                            kind = if (desk.importEntity == entity) ButtonKind.Primary else ButtonKind.Secondary,
                            size = ButtonSize.Small,
                        )
                    }
                }

                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs), verticalAlignment = Alignment.CenterVertically) {
                    NerpButton(
                        text = "Unduh Template Excel (.xlsx)",
                        onClick = root::downloadBulkImportTemplate,
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                        enabled = !desk.importBusy,
                    )
                    NerpButton(
                        text = "Pilih File .xlsx / .csv...",
                        onClick = {
                            runCatching {
                                val fd = FileDialog(null as Frame?, "Pilih File Impor NERP (.xlsx atau .csv)", FileDialog.LOAD)
                                fd.isVisible = true
                                if (fd.directory != null && fd.file != null) {
                                    val chosen = File(fd.directory, fd.file)
                                    manualPath = chosen.absolutePath
                                    root.loadBulkImportFile(chosen)
                                }
                            }
                        },
                        kind = ButtonKind.Accent,
                        size = ButtonSize.Small,
                        enabled = !desk.importBusy,
                    )
                }

                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs), verticalAlignment = Alignment.CenterVertically) {
                    OutlinedTextField(
                        value = manualPath,
                        onValueChange = { manualPath = it },
                        label = { Text("Atau masukkan path lengkap file .xlsx / .csv") },
                        singleLine = true,
                        modifier = Modifier.weight(1f),
                    )
                    NerpButton(
                        text = "Muat",
                        onClick = {
                            val f = File(manualPath.trim())
                            root.loadBulkImportFile(f)
                        },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                        enabled = !desk.importBusy && manualPath.isNotBlank(),
                    )
                }

                if (!desk.importStatusMessage.isNullOrBlank()) {
                    NerpCard(Modifier.fillMaxWidth()) {
                        Text(
                            desk.importStatusMessage!!,
                            modifier = Modifier.padding(NerpSpace.sm),
                            style = MaterialTheme.typography.bodySmall,
                        )
                    }
                }

                desk.importResult?.let { res ->
                    HorizontalDivider()
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                        Text("Total Baris: ${res.totalRows}", style = NerpNumberStyle)
                        Text("Valid: ${res.validRows}", style = NerpNumberStyle, color = NerpThemeTokens.colors.success)
                        Text("Galat: ${res.failedRows}", style = NerpNumberStyle, color = if (res.failedRows > 0) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface)
                        if (!res.dryRun) {
                            Text("Tersimpan: ${res.importedRows}", style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                        }
                    }
                    if (res.errors.isNotEmpty()) {
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Text("Rincian Kesalahan Validasi (maks. 20):", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.error)
                            res.errors.take(20).forEach { e ->
                                Text("• Baris ${e.rowNumber} [${e.identifier}]: ${e.errorMessage}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                            }
                        }
                    }
                }
            }
        },
        confirmButton = {
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                NerpButton(
                    text = "Validasi (Dry-Run)",
                    onClick = { root.runBulkImport(dryRun = true) },
                    kind = ButtonKind.Secondary,
                    loading = desk.importBusy,
                    enabled = !desk.importBusy && desk.importFileBase64.isNotBlank(),
                )
                NerpButton(
                    text = "Impor Sekarang",
                    onClick = { root.runBulkImport(dryRun = false) },
                    kind = ButtonKind.Primary,
                    icon = NerpIcon.Simpan.painter(),
                    loading = desk.importBusy,
                    enabled = !desk.importBusy && desk.importFileBase64.isNotBlank(),
                )
            }
        },
        dismissButton = {
            NerpButton("Tutup", onClick = root::closeBulkImportWizard, kind = ButtonKind.Ghost)
        },
    )
}
