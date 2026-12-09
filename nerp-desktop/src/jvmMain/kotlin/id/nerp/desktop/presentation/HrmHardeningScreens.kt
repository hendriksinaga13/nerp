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
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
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
import id.nerp.desktop.application.HrmTab
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.BackupStatus
import id.nerp.shared.dto.ConflictResolutionAction
import id.nerp.shared.dto.LeaveStatus
import id.nerp.shared.dto.PayrollStatus
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.SyncEventStatus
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
import id.nerp.ui.theme.NerpPalette
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import java.math.BigDecimal
import java.text.NumberFormat
import java.util.Locale

private val hrmIdrFmt = NumberFormat.getNumberInstance(Locale.forLanguageTag("id-ID")).apply {
    maximumFractionDigits = 0
}

private fun formatRpHrm(amount: BigDecimal): String = "Rp ${hrmIdrFmt.format(amount)}"

// =============================================================================
// Module 10 — Human Resource Management (HRM) View
// =============================================================================

@Composable
fun HrmModuleView(state: WorkspaceState, root: RootComponent) {
    val canManage = state.user.isSuperAdmin || Permission.HRM_EMPLOYEE_MANAGE.code in state.user.permissions

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("SDM & Payroll (HRM)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Karyawan, struktur organisasi, jabatan, kehadiran, cuti, kinerja, & payroll terintegrasi auto-journal akuntansi.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (canManage && state.activeHrmTab == HrmTab.Employees) {
                    NerpButton(
                        text = "Tambah Karyawan",
                        onClick = { root.setCreateEmployeeDialog(true) },
                        kind = ButtonKind.Primary,
                        icon = NerpIcon.Tambah.painter(),
                    )
                }
                if (canManage && state.activeHrmTab == HrmTab.Payroll) {
                    NerpButton(
                        text = "Buat Payroll Bulan Ini",
                        onClick = { root.createCurrentMonthPayroll() },
                        kind = ButtonKind.Primary,
                        icon = NerpIcon.Kas.painter(),
                    )
                }
            }
        }

        Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
            HrmTab.entries.forEach { tab ->
                NerpButton(
                    text = tab.label,
                    onClick = { root.selectHrmTab(tab) },
                    kind = if (state.activeHrmTab == tab) ButtonKind.Primary else ButtonKind.Secondary,
                    size = ButtonSize.Small,
                    icon = tab.icon.painter(),
                )
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(message = state.errorMessage, onRetry = { root.refreshHrmTab() })
        }

        when (state.activeHrmTab) {
            HrmTab.Employees -> {
                NerpDataGrid(
                    items = state.hrmEmployees,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada data karyawan",
                    emptySubtitle = "Tambahkan data karyawan cabang untuk memulai manajemen HRM dan payroll.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.hrmEmployees.size.toLong(),
                    onPageChange = {},
                    header = {
                        Text("NIK", Modifier.width(105.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Lengkap", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Cabang / Jabatan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Gaji Pokok", Modifier.width(140.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Status", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { emp ->
                        Text(emp.employeeNo, Modifier.width(105.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Column(Modifier.weight(1f)) {
                            Text(emp.fullName, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.Medium)
                            Text("Sisa Cuti: ${emp.annualLeaveQuota - emp.usedAnnualLeaveDays}/${emp.annualLeaveQuota} hr", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Text("${emp.branchCode} • ${emp.positionName}", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        Text(formatRpHrm(emp.baseSalary.normalized), Modifier.width(140.dp), style = NerpNumberStyle)
                        Box(Modifier.width(110.dp)) {
                            NerpStatusBadge(
                                label = emp.employmentStatus.name,
                                tone = if (emp.employmentStatus.name == "ACTIVE") BadgeTone.Success else BadgeTone.Neutral,
                            )
                        }
                    },
                )
            }

            HrmTab.Positions -> {
                NerpDataGrid(
                    items = state.hrmPositions,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada data jabatan",
                    emptySubtitle = "Standar jabatan perusahaan akan tampil di sini.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.hrmPositions.size.toLong(),
                    onPageChange = {},
                    header = {
                        Text("Kode", Modifier.width(90.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Jabatan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Grade", Modifier.width(75.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Rentang Gaji", Modifier.width(240.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { pos ->
                        Text(pos.code, Modifier.width(90.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text(pos.name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                        Text("Lv ${pos.levelGrade}", Modifier.width(75.dp), style = NerpNumberStyle)
                        Text(
                            "${formatRpHrm(pos.baseSalaryMin.normalized)} – ${formatRpHrm(pos.baseSalaryMax.normalized)}",
                            Modifier.width(240.dp),
                            style = NerpNumberStyle,
                        )
                    },
                )
            }

            HrmTab.AttendanceLeave -> {
                Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                    Text("Pengajuan Cuti (${state.hrmLeaves.size})", style = MaterialTheme.typography.titleMedium)
                    Box(Modifier.weight(1f)) {
                        NerpDataGrid(
                            items = state.hrmLeaves,
                            loading = state.loadingData,
                            emptyTitle = "Belum ada pengajuan cuti",
                            emptySubtitle = "Pengajuan cuti karyawan akan muncul untuk ditinjau di sini.",
                            page = 1,
                            totalPages = 1,
                            totalItems = state.hrmLeaves.size.toLong(),
                            onPageChange = {},
                            header = {
                                Text("Karyawan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                                Text("Jenis / Tanggal", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                                Text("Status", Modifier.width(105.dp), style = MaterialTheme.typography.labelLarge)
                                Text("Aksi", Modifier.width(170.dp), style = MaterialTheme.typography.labelLarge)
                            },
                            rowContent = { lv ->
                                Text("${lv.employeeNo} — ${lv.employeeName}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                                Text("${lv.leaveType} (${lv.startDate} s/d ${lv.endDate}, ${lv.totalDays} hr)", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                                Box(Modifier.width(105.dp)) {
                                    NerpStatusBadge(
                                        label = lv.status.name,
                                        tone = when (lv.status) {
                                            LeaveStatus.APPROVED -> BadgeTone.Success
                                            LeaveStatus.REJECTED -> BadgeTone.Danger
                                            else -> BadgeTone.Warning
                                        },
                                    )
                                }
                                Row(Modifier.width(170.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                    if (canManage && lv.status == LeaveStatus.PENDING) {
                                        NerpButton("Setuju", { root.decideLeave(lv.id, true) }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                                        NerpButton("Tolak", { root.decideLeave(lv.id, false) }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                                    } else {
                                        Text("-", style = MaterialTheme.typography.bodySmall)
                                    }
                                }
                            },
                        )
                    }
                }
            }

            HrmTab.Reviews -> {
                NerpDataGrid(
                    items = state.hrmReviews,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada penilaian kinerja",
                    emptySubtitle = "Evaluasi kinerja berkala karyawan tampil di sini.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.hrmReviews.size.toLong(),
                    onPageChange = {},
                    header = {
                        Text("Periode", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Karyawan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Skor", Modifier.width(80.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Rating", Modifier.width(170.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { rv ->
                        Text(rv.periodLabel, Modifier.width(110.dp), style = NerpNumberStyle)
                        Text("${rv.employeeNo} — ${rv.employeeName}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                        Text(rv.score, Modifier.width(80.dp), style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                        Box(Modifier.width(170.dp)) {
                            NerpStatusBadge(rv.rating, BadgeTone.Info)
                        }
                    },
                )
            }

            HrmTab.Payroll -> {
                NerpDataGrid(
                    items = state.hrmPayrolls,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada periode payroll",
                    emptySubtitle = "Klik 'Buat Payroll Bulan Ini' untuk menghitung gaji & memposting otomatis ke jurnal akuntansi.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.hrmPayrolls.size.toLong(),
                    onPageChange = {},
                    header = {
                        Text("No. Payroll", Modifier.width(175.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Periode", Modifier.width(85.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Bruto", Modifier.width(130.dp), style = MaterialTheme.typography.labelLarge)
                        Text("PPh 21", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Net (THP)", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Status / Aksi", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { run ->
                        Text(run.payrollNo, Modifier.width(175.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text("${run.periodYear}-${"%02d".format(run.periodMonth)}", Modifier.width(85.dp), style = NerpNumberStyle)
                        Text(formatRpHrm(run.totalGross.normalized), Modifier.width(130.dp), style = NerpNumberStyle)
                        Text(formatRpHrm(run.totalTax.normalized), Modifier.width(115.dp), style = NerpNumberStyle)
                        Text(formatRpHrm(run.totalNet.normalized), Modifier.weight(1f), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold, color = NerpPalette.Success)
                        Box(Modifier.width(160.dp)) {
                            if (run.status == PayrollStatus.DRAFT && canManage) {
                                NerpButton(
                                    text = "Posting GL",
                                    onClick = { root.postPayrollToAccounting(run.id) },
                                    kind = ButtonKind.Primary,
                                    size = ButtonSize.Small,
                                )
                            } else {
                                NerpStatusBadge("POSTED (GL)", BadgeTone.Success)
                            }
                        }
                    },
                )
            }
        }
    }

    if (state.showCreateEmployeeDialog) {
        CreateEmployeeModal(
            positions = state.hrmPositions,
            onDismiss = { root.setCreateEmployeeDialog(false) },
            onSubmit = root::createEmployee,
        )
    }
}

@Composable
private fun CreateEmployeeModal(
    positions: List<PositionDto>,
    onDismiss: () -> Unit,
    onSubmit: (empNo: String, fullName: String, positionId: String, baseSalary: String, allowance: String) -> Unit,
) {
    var empNo by remember { mutableStateOf("") }
    var fullName by remember { mutableStateOf("") }
    var selectedPos by remember { mutableStateOf(positions.firstOrNull()) }
    var posMenuOpen by remember { mutableStateOf(false) }
    var baseSalary by remember { mutableStateOf("6000000") }
    var allowance by remember { mutableStateOf("500000") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Karyawan Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = empNo, onValueChange = { empNo = it }, label = { Text("NIK (mis. EMP-001)") }, singleLine = true)
                OutlinedTextField(value = fullName, onValueChange = { fullName = it }, label = { Text("Nama Lengkap") }, singleLine = true)
                Box {
                    NerpButton(
                        text = selectedPos?.let { "Jabatan: ${it.code} — ${it.name}" } ?: "Pilih Jabatan",
                        onClick = { posMenuOpen = true },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                    DropdownMenu(expanded = posMenuOpen, onDismissRequest = { posMenuOpen = false }) {
                        positions.forEach { p ->
                            DropdownMenuItem(
                                text = { Text("${p.code} — ${p.name}") },
                                onClick = { selectedPos = p; posMenuOpen = false },
                            )
                        }
                    }
                }
                OutlinedTextField(value = baseSalary, onValueChange = { baseSalary = it }, label = { Text("Gaji Pokok (IDR)") }, singleLine = true)
                OutlinedTextField(value = allowance, onValueChange = { allowance = it }, label = { Text("Tunjangan Tetap (IDR)") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Karyawan",
                onClick = { selectedPos?.let { onSubmit(empNo, fullName, it.id, baseSalary, allowance) } },
                kind = ButtonKind.Primary,
                enabled = empNo.trim().length >= 3 && fullName.trim().length >= 3 && selectedPos != null,
            )
        },
        dismissButton = { NerpButton("Batal", onDismiss, kind = ButtonKind.Secondary) },
    )
}

// =============================================================================
// Module 12 — Encrypted Backup & Offline Sync Conflict Admin View
// =============================================================================

@Composable
fun BackupSyncAdminView(state: WorkspaceState, root: RootComponent) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("Encrypted Backup (AES-256-GCM) & Offline Sync", style = MaterialTheme.typography.titleMedium)
                Text(
                    "Verifikasi integritas SHA-256, dry-run pemulihan, dan tinjauan konflik sinkronisasi (ADR-003).",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            NerpButton(
                text = "Backup Terenkripsi Sekarang",
                onClick = { root.triggerEncryptedBackup() },
                kind = ButtonKind.Primary,
                icon = NerpIcon.Simpan.painter(),
            )
        }

        if (state.backupStatusMessage != null) {
            NerpCard(Modifier.fillMaxWidth()) {
                Text(
                    state.backupStatusMessage,
                    modifier = Modifier.padding(NerpSpace.md),
                    style = MaterialTheme.typography.bodySmall,
                    color = NerpPalette.Success,
                    fontWeight = FontWeight.Medium,
                )
            }
        }

        Box(Modifier.weight(1f)) {
            NerpDataGrid(
                items = state.backupRecords,
                loading = state.loadingData,
                emptyTitle = "Belum ada catatan backup terenkripsi",
                emptySubtitle = "Buat backup AES-256-GCM manual untuk menguji verifikasi SHA-256 & kesiapan pemulihan.",
                page = 1,
                totalPages = 1,
                totalItems = state.backupRecords.size.toLong(),
                onPageChange = {},
                header = {
                    Text("Kode Backup", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Skema / Enkripsi", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                    Text("SHA-256", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    Text("Status", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Aksi", Modifier.width(195.dp), style = MaterialTheme.typography.labelLarge)
                },
                rowContent = { b ->
                    Text(b.backupCode, Modifier.width(190.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("V${b.schemaVersion} • ${b.encryptionAlg}", Modifier.width(150.dp), style = MaterialTheme.typography.bodySmall)
                    Text("${b.sha256Checksum.take(18)}... (${b.fileSizeBytes} B)", Modifier.weight(1f), style = NerpNumberStyle)
                    Box(Modifier.width(100.dp)) {
                        NerpStatusBadge(
                            label = b.status.name,
                            tone = when (b.status) {
                                BackupStatus.VERIFIED, BackupStatus.RESTORED -> BadgeTone.Success
                                BackupStatus.FAILED -> BadgeTone.Danger
                                else -> BadgeTone.Info
                            },
                        )
                    }
                    Row(Modifier.width(195.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        NerpButton("Verifikasi", { root.verifyBackupIntegrity(b.id) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("Dry-Run", { root.dryRunRestoreBackup(b.id) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    }
                },
            )
        }

        HorizontalDivider()
        Text("Log Sinkronisasi Offline & Resolusi Konflik (${state.syncEvents.size})", style = MaterialTheme.typography.titleSmall)

        Box(Modifier.weight(1f)) {
            NerpDataGrid(
                items = state.syncEvents,
                loading = state.loadingData,
                emptyTitle = "Tidak ada event sinkronisasi offline",
                emptySubtitle = "Antrean draft Taking Order offline dan konflik harga/stok akan tampil di sini.",
                page = 1,
                totalPages = 1,
                totalItems = state.syncEvents.size.toLong(),
                onPageChange = {},
                header = {
                    Text("Perangkat / Tipe", Modifier.width(200.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Keterangan / Konflik", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    Text("Status", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Resolusi", Modifier.width(210.dp), style = MaterialTheme.typography.labelLarge)
                },
                rowContent = { ev ->
                    Text("${ev.deviceId}\n${ev.entityType}", Modifier.width(200.dp), style = MaterialTheme.typography.bodySmall)
                    Text(ev.conflictReason ?: ev.resultingDocumentNo ?: "-", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                    Box(Modifier.width(145.dp)) {
                        NerpStatusBadge(
                            label = ev.status.name,
                            tone = when (ev.status) {
                                SyncEventStatus.SYNCED -> BadgeTone.Success
                                SyncEventStatus.CONFLICT_REVIEW -> BadgeTone.Warning
                                SyncEventStatus.REJECTED_FORBIDDEN -> BadgeTone.Danger
                                else -> BadgeTone.Neutral
                            },
                        )
                    }
                    Row(Modifier.width(210.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        if (ev.status == SyncEventStatus.CONFLICT_REVIEW) {
                            NerpButton("Harga Server", { root.resolveOfflineConflict(ev.id, ConflictResolutionAction.ACCEPT_SERVER_PRICE) }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                            NerpButton("Buang", { root.resolveOfflineConflict(ev.id, ConflictResolutionAction.DISCARD_LOCAL) }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                        } else {
                            Text(ev.resolutionAction ?: "-", style = MaterialTheme.typography.bodySmall)
                        }
                    }
                },
            )
        }
    }
}

// =============================================================================
// Module 12 — System Configuration, Active Sessions & Notifications View
// =============================================================================

@Composable
fun SecurityConfigAdminView(state: WorkspaceState, root: RootComponent) {
    var licenseTokenInput by remember { mutableStateOf("") }
    var bindHardware by remember { mutableStateOf(false) }

    Column(
        Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
    ) {
        // Panel Lisensi Ed25519 & Aktivasi
        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                val lic = state.activeLicense
                Row(
                    Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Column {
                        Text("Lisensi Enterprise & Aktivasi (Ed25519)", style = MaterialTheme.typography.titleMedium)
                        Text(
                            lic?.message ?: "Memuat status lisensi server...",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                    }
                    NerpStatusBadge(
                        label = lic?.status ?: "LOADING",
                        tone = when (lic?.status) {
                            "ACTIVE" -> BadgeTone.Success
                            "UNLICENSED" -> BadgeTone.Warning
                            else -> BadgeTone.Danger
                        },
                    )
                }

                if (lic != null) {
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.xl)) {
                        Column {
                            Text("Perusahaan / ID", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text("${lic.companyName ?: "-"} (${lic.licenseId ?: "-"})", style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                        }
                        Column {
                            Text("Kuota Cabang", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text("${lic.currentBranches} / ${lic.maxBranches ?: "∞"}", style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                        }
                        Column {
                            Text("Kuota Pengguna", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text("${lic.currentUsers} / ${lic.maxUsers ?: "∞"}", style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                        }
                        Column {
                            Text("Berlaku Sampai (UTC)", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text(lic.expiresAtUtc?.take(10) ?: "-", style = NerpNumberStyle)
                        }
                    }
                }

                HorizontalDivider()
                Text("Hardware Fingerprint Perangkat Ini (kirim ke developer jika lisensi dikunci ke perangkat):", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                SelectionContainer {
                    Text(state.localHardwareFingerprint, style = NerpNumberStyle, color = MaterialTheme.colorScheme.primary)
                }

                OutlinedTextField(
                    value = licenseTokenInput,
                    onValueChange = { licenseTokenInput = it },
                    modifier = Modifier.fillMaxWidth(),
                    label = { Text("Tempel Token Lisensi Ed25519 dari Developer (SIGNED_LICENSE_TOKEN)") },
                    minLines = 2,
                    maxLines = 4,
                )

                Row(
                    Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(checked = bindHardware, onCheckedChange = { bindHardware = it })
                        Text("Kunci verifikasi ke Hardware Fingerprint perangkat ini", style = MaterialTheme.typography.bodySmall)
                    }
                    NerpButton(
                        text = "Aktivasi Lisensi",
                        onClick = {
                            root.activateLicense(licenseTokenInput, bindHardware)
                            licenseTokenInput = ""
                        },
                        kind = ButtonKind.Primary,
                        icon = NerpIcon.Lisensi.painter(),
                        enabled = licenseTokenInput.trim().contains('.'),
                    )
                }

                if (state.licenseStatusMessage != null) {
                    Text(
                        state.licenseStatusMessage,
                        style = MaterialTheme.typography.bodySmall,
                        color = NerpPalette.Success,
                        fontWeight = FontWeight.Medium,
                    )
                }
            }
        }

        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Konfigurasi Sistem (${state.systemConfigs.size})", style = MaterialTheme.typography.titleMedium)
                state.systemConfigs.forEach { cfg ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                        Column(Modifier.weight(1f)) {
                            Text(cfg.configKey, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                            Text(cfg.description ?: "-", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Text(cfg.configValue, style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                    }
                    HorizontalDivider()
                }
            }
        }

        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Sesi Aktif Pengguna (${state.activeSessions.size})", style = MaterialTheme.typography.titleMedium)
                state.activeSessions.take(15).forEach { ses ->
                    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.SpaceBetween) {
                        Column(Modifier.weight(1f)) {
                            Text("${ses.username} (${ses.fullName})", style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                            Text("IP: ${ses.ipAddress ?: "-"} • Device: ${ses.deviceFingerprint ?: "-"}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        NerpButton(
                            text = "Cabut Sesi",
                            onClick = { root.revokeActiveSession(ses.familyId) },
                            kind = ButtonKind.Danger,
                            size = ButtonSize.Small,
                        )
                    }
                    HorizontalDivider()
                }
            }
        }

        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Pusat Notifikasi & Peringatan (${state.notifications.size})", style = MaterialTheme.typography.titleMedium)
                if (state.notifications.isEmpty()) {
                    Text("Tidak ada peringatan kritis aktif.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    state.notifications.take(20).forEach { n ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text(n.title, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                                Text(n.message, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            Spacer(Modifier.width(NerpSpace.sm))
                            NerpStatusBadge(
                                label = n.severity,
                                tone = when (n.severity) {
                                    "CRITICAL" -> BadgeTone.Danger
                                    "WARNING" -> BadgeTone.Warning
                                    else -> BadgeTone.Info
                                },
                            )
                        }
                        Spacer(Modifier.height(4.dp))
                    }
                }
            }
        }
    }
}
