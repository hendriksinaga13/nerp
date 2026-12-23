package id.nerp.desktop.presentation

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
import id.nerp.shared.dto.AttendanceStatus
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BackupStatus
import id.nerp.shared.dto.ConflictResolutionAction
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.EmploymentStatus
import id.nerp.shared.dto.LeaveStatus
import id.nerp.shared.dto.LeaveType
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PayrollStatus
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.PrintableDocType
import id.nerp.shared.dto.SyncEventStatus
import id.nerp.shared.dto.SystemConfigDto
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
import id.nerp.ui.theme.NerpThemeTokens
import java.time.LocalDate

// =============================================================================
// Module 10 — Human Resource Management (HRM) View
// =============================================================================

@Composable
fun HrmModuleView(state: WorkspaceState, root: RootComponent) {
    val canManage = state.hasPermission(Permission.HRM_EMPLOYEE_MANAGE)

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("SDM & Payroll (HRM)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Karyawan, struktur organisasi, jabatan, kehadiran, cuti, kinerja, & payroll terintegrasi auto-journal akuntansi.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (canManage) {
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                    when (state.activeHrmTab) {
                        HrmTab.Employees -> NerpButton(
                            text = "Tambah Karyawan",
                            onClick = { root.setCreateEmployeeDialog(true) },
                            kind = ButtonKind.Primary,
                            icon = NerpIcon.Tambah.painter(),
                        )
                        HrmTab.Positions -> NerpButton(
                            text = "Tambah Jabatan",
                            onClick = { root.setActiveHrmModal("POSITION") },
                            kind = ButtonKind.Primary,
                            icon = NerpIcon.Tambah.painter(),
                        )
                        HrmTab.AttendanceLeave -> {
                            NerpButton(
                                text = "Catat Kehadiran",
                                onClick = { root.setActiveHrmModal("ATTENDANCE") },
                                kind = ButtonKind.Secondary,
                                size = ButtonSize.Small,
                                icon = NerpIcon.Tambah.painter(),
                            )
                            NerpButton(
                                text = "Ajukan Cuti",
                                onClick = { root.setActiveHrmModal("LEAVE") },
                                kind = ButtonKind.Primary,
                                size = ButtonSize.Small,
                                icon = NerpIcon.Tambah.painter(),
                            )
                        }
                        HrmTab.Reviews -> NerpButton(
                            text = "Tambah Penilaian",
                            onClick = { root.setActiveHrmModal("REVIEW") },
                            kind = ButtonKind.Primary,
                            icon = NerpIcon.Tambah.painter(),
                        )
                        HrmTab.Payroll -> NerpButton(
                            text = "Buat Payroll Bulan Ini",
                            onClick = { root.createCurrentMonthPayroll() },
                            kind = ButtonKind.Primary,
                            icon = NerpIcon.Kas.painter(),
                        )
                    }
                }
            }
        }

        ScrollableSubTabBar(
            tabs = HrmTab.entries,
            selectedTab = state.activeHrmTab,
            labelOf = { it.label },
            iconOf = { it.icon },
            onSelect = root::selectHrmTab,
        )

        if (state.errorMessage != null) {
            NerpErrorBanner(message = state.errorMessage, onRetry = { root.refreshHrmTab() })
        }

        when (state.activeHrmTab) {
            HrmTab.Employees -> {
                var showOrgTree by remember { mutableStateOf(false) }
                Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                        Text("Daftar Karyawan (${state.hrmEmployees.size})", style = MaterialTheme.typography.titleSmall)
                        NerpButton(
                            text = if (showOrgTree) "Sembunyikan Struktur Organisasi" else "Lihat Struktur Organisasi (${state.hrmOrgStructure.size} Cabang)",
                            onClick = { showOrgTree = !showOrgTree },
                            kind = ButtonKind.Secondary,
                            size = ButtonSize.Small,
                        )
                    }
                    if (showOrgTree) {
                        NerpCard(Modifier.fillMaxWidth()) {
                            Column(
                                Modifier.padding(NerpSpace.md).heightIn(max = 220.dp).verticalScroll(rememberScrollState()),
                                verticalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                            ) {
                                Text("Struktur Organisasi per Cabang & Departemen", style = MaterialTheme.typography.titleSmall, fontWeight = FontWeight.SemiBold)
                                HorizontalDivider()
                                if (state.hrmOrgStructure.isEmpty()) {
                                    Text("Belum ada data struktur organisasi.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                } else {
                                    state.hrmOrgStructure.forEach { br ->
                                        Text("${br.branchCode} — ${br.branchName} (${br.headcount} karyawan)", style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                                        br.departments.forEach { dept ->
                                            val names = dept.employees.joinToString(", ") { "${it.fullName} (${it.positionName})" }
                                            Text("  • ${dept.departmentName} (${dept.headcount}): $names", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                        }
                                    }
                                }
                            }
                        }
                    }
                    Box(Modifier.weight(1f)) {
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
                                Text("Cabang / Jabatan", Modifier.weight(0.95f), style = MaterialTheme.typography.labelLarge)
                                Text("Gaji Pokok", Modifier.width(135.dp), style = MaterialTheme.typography.labelLarge)
                                Text("Status", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
                                Text("Aksi", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                            },
                            rowContent = { emp ->
                                Text(emp.employeeNo, Modifier.width(105.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                                Column(Modifier.weight(1f)) {
                                    Text(emp.fullName, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.Medium)
                                    Text("Sisa Cuti: ${emp.annualLeaveQuota - emp.usedAnnualLeaveDays}/${emp.annualLeaveQuota} hr", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                }
                                Text("${emp.branchCode} • ${emp.positionName}", Modifier.weight(0.95f), style = MaterialTheme.typography.bodySmall)
                                Text(formatRupiah(emp.baseSalary), Modifier.width(135.dp), style = NerpNumberStyle)
                                Box(Modifier.width(100.dp)) {
                                    NerpStatusBadge(
                                        label = emp.employmentStatus.name,
                                        tone = if (emp.employmentStatus == EmploymentStatus.ACTIVE) BadgeTone.Success else BadgeTone.Neutral,
                                    )
                                }
                                Row(Modifier.width(160.dp), horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                                    if (canManage) {
                                        NerpButton("Edit", onClick = { root.openEditEmployee(emp) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                                    }
                                    NerpButton(
                                        "Timeline",
                                        onClick = { root.openDocumentTimeline("EMPLOYEE", emp.id, "${emp.employeeNo} — ${emp.fullName}") },
                                        kind = ButtonKind.Ghost,
                                        size = ButtonSize.Small,
                                    )
                                }
                            },
                        )
                    }
                }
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
                            "${formatRupiah(pos.baseSalaryMin)} – ${formatRupiah(pos.baseSalaryMax)}",
                            Modifier.width(240.dp),
                            style = NerpNumberStyle,
                        )
                    },
                )
            }

            HrmTab.AttendanceLeave -> {
                Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    Text("Log Kehadiran Karyawan (${state.hrmAttendances.size})", style = MaterialTheme.typography.titleSmall)
                    Box(Modifier.weight(1f)) {
                        NerpDataGrid(
                            items = state.hrmAttendances,
                            loading = state.loadingData,
                            emptyTitle = "Belum ada catatan kehadiran",
                            emptySubtitle = "Klik 'Catat Kehadiran' untuk merekam absensi & lembur karyawan.",
                            page = 1,
                            totalPages = 1,
                            totalItems = state.hrmAttendances.size.toLong(),
                            onPageChange = {},
                            header = {
                                Text("Tanggal", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
                                Text("Karyawan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                                Text("Status", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
                                Text("Lembur", Modifier.width(95.dp), style = MaterialTheme.typography.labelLarge)
                                Text("Catatan", Modifier.weight(0.8f), style = MaterialTheme.typography.labelLarge)
                            },
                            rowContent = { att ->
                                Text(att.workDate, Modifier.width(115.dp), style = NerpNumberStyle)
                                Text("${att.employeeNo} — ${att.employeeName}", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                                Box(Modifier.width(115.dp)) {
                                    NerpStatusBadge(
                                        att.status.name,
                                        when (att.status) {
                                            AttendanceStatus.PRESENT -> BadgeTone.Success
                                            AttendanceStatus.LATE, AttendanceStatus.SICK, AttendanceStatus.LEAVE -> BadgeTone.Warning
                                            AttendanceStatus.ABSENT -> BadgeTone.Danger
                                        },
                                    )
                                }
                                Text("${att.overtimeHours} jam", Modifier.width(95.dp), style = NerpNumberStyle)
                                Text(att.notes ?: "-", Modifier.weight(0.8f), style = MaterialTheme.typography.bodySmall)
                            },
                        )
                    }

                    HorizontalDivider()
                    Text("Pengajuan Cuti (${state.hrmLeaves.size})", style = MaterialTheme.typography.titleSmall)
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
                var pendingPostRun by remember { mutableStateOf<PayrollRunDto?>(null) }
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
                        Text("Status / Aksi", Modifier.width(235.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { run ->
                        Text(run.payrollNo, Modifier.width(175.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text("${run.periodYear}-${"%02d".format(run.periodMonth)}", Modifier.width(85.dp), style = NerpNumberStyle)
                        Text(formatRupiah(run.totalGross), Modifier.width(130.dp), style = NerpNumberStyle)
                        Text(formatRupiah(run.totalTax), Modifier.width(115.dp), style = NerpNumberStyle)
                        Text(formatRupiah(run.totalNet), Modifier.weight(1f), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold, color = NerpThemeTokens.colors.success)
                        Row(Modifier.width(235.dp), horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                            when {
                                run.status == PayrollStatus.DRAFT && canManage -> {
                                    NerpButton(
                                        text = "Posting GL",
                                        onClick = { pendingPostRun = run },
                                        kind = ButtonKind.Primary,
                                        size = ButtonSize.Small,
                                    )
                                }
                                run.status == PayrollStatus.DRAFT -> {
                                    NerpStatusBadge("DRAFT", BadgeTone.Warning)
                                }
                                else -> {
                                    NerpStatusBadge("POSTED (GL)", BadgeTone.Success)
                                }
                            }
                            NerpButton(
                                text = "Slip PDF",
                                onClick = { root.printBusinessDocument(PrintableDocType.PAYROLL_RUN, run.id, run.payrollNo) },
                                kind = ButtonKind.Secondary,
                                size = ButtonSize.Small,
                            )
                        }
                    },
                )
                pendingPostRun?.let { run ->
                    NerpConfirmDialog(
                        title = "Konfirmasi Posting Payroll ke GL",
                        message = "Posting payroll ${run.payrollNo} (THP ${formatRupiah(run.totalNet)}) ke jurnal akuntansi? Tindakan ini bersifat permanen.",
                        confirmLabel = "Ya, Posting ke GL",
                        confirmKind = ButtonKind.Primary,
                        onDismiss = { pendingPostRun = null },
                        onConfirm = { root.postPayrollToAccounting(run.id) },
                    )
                }
            }
        }
    }

    if (state.showCreateEmployeeDialog) {
        CreateEmployeeModal(
            positions = state.hrmPositions,
            errorMessage = state.errorMessage,
            submitting = state.blockingOverlayMessage != null,
            onDismiss = { root.setCreateEmployeeDialog(false) },
            onSubmit = root::createEmployee,
        )
    }

    state.editingEmployee?.let { emp ->
        EditEmployeeModal(
            employee = emp,
            state = state,
            onDismiss = { root.openEditEmployee(null) },
            onSubmit = { fullName, posId, status, baseSalary, allowance, notes ->
                root.updateEmployee(emp, fullName, posId, status, baseSalary, allowance, notes)
            },
        )
    }

    when (state.activeHrmModal) {
        "POSITION" -> CreatePositionModal(state = state, onDismiss = { root.setActiveHrmModal(null) }, onSubmit = root::createPosition)
        "ATTENDANCE" -> RecordAttendanceModal(state = state, onDismiss = { root.setActiveHrmModal(null) }, onSubmit = root::recordAttendance)
        "LEAVE" -> CreateLeaveModal(state = state, onDismiss = { root.setActiveHrmModal(null) }, onSubmit = root::createLeaveRequest)
        "REVIEW" -> CreateReviewModal(state = state, onDismiss = { root.setActiveHrmModal(null) }, onSubmit = root::createPerformanceReview)
    }
}

@Composable
private fun CreateEmployeeModal(
    positions: List<PositionDto>,
    errorMessage: String? = null,
    submitting: Boolean = false,
    onDismiss: () -> Unit,
    onSubmit: (empNo: String, fullName: String, positionId: String, baseSalary: String, allowance: String) -> Unit,
) {
    var empNo by remember { mutableStateOf("") }
    var fullName by remember { mutableStateOf("") }
    var selectedPos by remember(positions) { mutableStateOf(positions.firstOrNull()) }
    var posMenuOpen by remember { mutableStateOf(false) }
    var baseSalary by remember { mutableStateOf("6000000") }
    var allowance by remember { mutableStateOf("500000") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Karyawan Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!errorMessage.isNullOrBlank()) {
                    Text(errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = empNo, onValueChange = { empNo = it.uppercase() }, label = { Text("NIK (mis. EMP-001)") }, singleLine = true)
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
                enabled = !submitting && empNo.trim().length >= 3 && fullName.trim().length >= 3 && selectedPos != null,
            )
        },
        dismissButton = { NerpButton("Batal", onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun EditEmployeeModal(
    employee: EmployeeDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (fullName: String, positionId: String, status: EmploymentStatus, baseSalary: String, allowance: String, notes: String) -> Unit,
) {
    var fullName by remember(employee.id) { mutableStateOf(employee.fullName) }
    var positionId by remember(employee.id) { mutableStateOf(employee.positionId) }
    var status by remember(employee.id) { mutableStateOf(employee.employmentStatus) }
    var baseSalary by remember(employee.id) { mutableStateOf(employee.baseSalary.toPlainDecimalString()) }
    var allowance by remember(employee.id) { mutableStateOf(employee.defaultAllowance.toPlainDecimalString()) }
    var notes by remember(employee.id) { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Ubah Karyawan ${employee.employeeNo}", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(fullName, { fullName = it }, label = { Text("Nama Lengkap") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Jabatan",
                    options = state.hrmPositions,
                    selected = state.hrmPositions.find { it.id == positionId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { positionId = it.id },
                )
                NerpOptionRow(
                    label = "Status Kepegawaian",
                    options = EmploymentStatus.entries,
                    selected = status,
                    labelOf = { it.name },
                    onSelect = { status = it },
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(baseSalary, { baseSalary = it }, label = { Text("Gaji Pokok (IDR)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(allowance, { allowance = it }, label = { Text("Tunjangan (IDR)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Perubahan (Promosi/Penyesuaian)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Perubahan",
                onClick = { onSubmit(fullName, positionId, status, baseSalary, allowance, notes) },
                enabled = state.blockingOverlayMessage == null && fullName.trim().length >= 3 && positionId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreatePositionModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, levelGrade: Int, salaryMin: String, salaryMax: String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var grade by remember { mutableStateOf("2") }
    var minSal by remember { mutableStateOf("5000000") }
    var maxSal by remember { mutableStateOf("9000000") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Jabatan Perusahaan", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(code, { code = it.uppercase() }, label = { Text("Kode Jabatan (mis. SPV-SLS)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(name, { name = it }, label = { Text("Nama Jabatan") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(grade, { grade = it }, label = { Text("Level / Grade (1-10)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(minSal, { minSal = it }, label = { Text("Gaji Min (IDR)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(maxSal, { maxSal = it }, label = { Text("Gaji Max (IDR)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Jabatan",
                onClick = { onSubmit(code, name, grade.toIntOrNull() ?: 1, minSal, maxSal) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun RecordAttendanceModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (employeeId: String, workDate: String, status: AttendanceStatus, overtimeHours: String, notes: String) -> Unit,
) {
    var empId by remember(state.hrmEmployees) { mutableStateOf(state.hrmEmployees.firstOrNull()?.id ?: "") }
    var workDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var status by remember { mutableStateOf(AttendanceStatus.PRESENT) }
    var overtime by remember { mutableStateOf("0") }
    var notes by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Catat Kehadiran Karyawan", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Karyawan",
                    options = state.hrmEmployees,
                    selected = state.hrmEmployees.find { it.id == empId },
                    labelOf = { "${it.employeeNo} — ${it.fullName}" },
                    onSelect = { empId = it.id },
                    emptyText = "Tambahkan karyawan terlebih dahulu.",
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(workDate, { workDate = it }, label = { Text("Tanggal Kerja") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(overtime, { overtime = it }, label = { Text("Jam Lembur") }, modifier = Modifier.weight(0.7f), singleLine = true)
                }
                NerpOptionRow(
                    label = "Status Kehadiran",
                    options = AttendanceStatus.entries,
                    selected = status,
                    labelOf = { it.name },
                    onSelect = { status = it },
                )
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Kehadiran",
                onClick = { onSubmit(empId, workDate, status, overtime, notes) },
                enabled = state.blockingOverlayMessage == null && empId.isNotEmpty() && workDate.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateLeaveModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (employeeId: String, leaveType: LeaveType, startDate: String, endDate: String, reason: String) -> Unit,
) {
    val today = remember { LocalDate.now().toString() }
    var empId by remember(state.hrmEmployees) { mutableStateOf(state.hrmEmployees.firstOrNull()?.id ?: "") }
    var leaveType by remember { mutableStateOf(LeaveType.ANNUAL) }
    var startDate by remember { mutableStateOf(today) }
    var endDate by remember { mutableStateOf(today) }
    var reason by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Ajukan Cuti Karyawan", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Karyawan",
                    options = state.hrmEmployees,
                    selected = state.hrmEmployees.find { it.id == empId },
                    labelOf = { "${it.employeeNo} — ${it.fullName}" },
                    onSelect = { empId = it.id },
                    emptyText = "Tambahkan karyawan terlebih dahulu.",
                )
                NerpOptionRow(
                    label = "Jenis Cuti",
                    options = LeaveType.entries,
                    selected = leaveType,
                    labelOf = { it.name },
                    onSelect = { leaveType = it },
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(startDate, { startDate = it }, label = { Text("Mulai (YYYY-MM-DD)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(endDate, { endDate = it }, label = { Text("Sampai (YYYY-MM-DD)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(reason, { reason = it }, label = { Text("Alasan Cuti") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Ajukan Cuti",
                onClick = { onSubmit(empId, leaveType, startDate, endDate, reason) },
                enabled = state.blockingOverlayMessage == null && empId.isNotEmpty() && startDate.isNotBlank() && endDate.isNotBlank() && reason.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateReviewModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (employeeId: String, periodLabel: String, score: String, strengths: String, improvements: String, goals: String) -> Unit,
) {
    val defaultPeriod = remember { "${LocalDate.now().year}-Q${((LocalDate.now().monthValue - 1) / 3) + 1}" }
    var empId by remember(state.hrmEmployees) { mutableStateOf(state.hrmEmployees.firstOrNull()?.id ?: "") }
    var periodLabel by remember { mutableStateOf(defaultPeriod) }
    var score by remember { mutableStateOf("85") }
    var strengths by remember { mutableStateOf("") }
    var improvements by remember { mutableStateOf("") }
    var goals by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Penilaian Kinerja", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (!state.errorMessage.isNullOrBlank()) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                NerpOptionRow(
                    label = "Karyawan",
                    options = state.hrmEmployees,
                    selected = state.hrmEmployees.find { it.id == empId },
                    labelOf = { "${it.employeeNo} — ${it.fullName}" },
                    onSelect = { empId = it.id },
                    emptyText = "Tambahkan karyawan terlebih dahulu.",
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(periodLabel, { periodLabel = it }, label = { Text("Periode (mis. 2026-Q4)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(score, { score = it }, label = { Text("Skor (0-100)") }, modifier = Modifier.weight(0.7f), singleLine = true)
                }
                OutlinedTextField(strengths, { strengths = it }, label = { Text("Keunggulan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(improvements, { improvements = it }, label = { Text("Area Perbaikan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(goals, { goals = it }, label = { Text("Target Periode Berikutnya (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Penilaian",
                onClick = { onSubmit(empId, periodLabel, score, strengths, improvements, goals) },
                enabled = state.blockingOverlayMessage == null && empId.isNotEmpty() && periodLabel.isNotBlank() && score.isNotBlank(),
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
    var pendingFullRestore by remember { mutableStateOf<BackupRecordDto?>(null) }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Encrypted Backup (AES-256-GCM) & Offline Sync", style = MaterialTheme.typography.titleMedium)
                Text(
                    "Verifikasi integritas SHA-256, dry-run & full ACID restore, pembersihan kedaluwarsa, dan tinjauan konflik sinkronisasi.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                NerpButton(
                    text = "Bersihkan Kedaluwarsa",
                    onClick = { root.purgeExpiredBackups() },
                    kind = ButtonKind.Secondary,
                    size = ButtonSize.Small,
                )
                NerpButton(
                    text = "Backup Terenkripsi Sekarang",
                    onClick = { root.triggerEncryptedBackup() },
                    kind = ButtonKind.Primary,
                    icon = NerpIcon.Simpan.painter(),
                )
            }
        }

        if (state.backupStatusMessage != null) {
            NerpCard(Modifier.fillMaxWidth()) {
                Text(
                    state.backupStatusMessage,
                    modifier = Modifier.padding(NerpSpace.md),
                    style = MaterialTheme.typography.bodySmall,
                    color = NerpThemeTokens.colors.success,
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
                    Text("Kode Backup", Modifier.width(180.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Skema / Enkripsi", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                    Text("SHA-256", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    Text("Status", Modifier.width(95.dp), style = MaterialTheme.typography.labelLarge)
                    Text("Aksi", Modifier.width(275.dp), style = MaterialTheme.typography.labelLarge)
                },
                rowContent = { b ->
                    Text(b.backupCode, Modifier.width(180.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("V${b.schemaVersion} • ${b.encryptionAlg}", Modifier.width(145.dp), style = MaterialTheme.typography.bodySmall)
                    Text("${b.sha256Checksum.take(16)}... (${b.fileSizeBytes} B)", Modifier.weight(1f), style = NerpNumberStyle)
                    Box(Modifier.width(95.dp)) {
                        NerpStatusBadge(
                            label = b.status.name,
                            tone = when (b.status) {
                                BackupStatus.VERIFIED, BackupStatus.RESTORED -> BadgeTone.Success
                                BackupStatus.FAILED -> BadgeTone.Danger
                                else -> BadgeTone.Info
                            },
                        )
                    }
                    Row(Modifier.width(275.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        NerpButton("Verifikasi", { root.verifyBackupIntegrity(b.id) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("Dry-Run", { root.dryRunRestoreBackup(b.id) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("Restore", { pendingFullRestore = b }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                    }
                },
            )
        }

        HorizontalDivider()
        Text("Log Sinkronisasi Offline & Resolusi Konflik (${state.syncEvents.size})", style = MaterialTheme.typography.titleSmall)

        val canResolveSync = state.hasPermission(Permission.SALES_ORDER_CREATE)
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
                        if (ev.status == SyncEventStatus.CONFLICT_REVIEW && canResolveSync) {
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

    pendingFullRestore?.let { b ->
        var confirmText by remember(b.id) { mutableStateOf("") }
        AlertDialog(
            onDismissRequest = { pendingFullRestore = null },
            shape = NerpShapes.dialog,
            title = { Text("PERINGATAN: Full ACID Restore ${b.backupCode}", style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.error) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    Text(
                        "Tindakan ini akan MENIMPA seluruh database produksi dengan snapshot backup ${b.backupCode} (skema V${b.schemaVersion}) dalam satu transaksi ACID. Disarankan menjalankan Dry-Run terlebih dahulu.",
                        style = MaterialTheme.typography.bodySmall,
                    )
                    OutlinedTextField(
                        value = confirmText,
                        onValueChange = { confirmText = it.uppercase() },
                        label = { Text("Ketik RESTORE untuk mengonfirmasi") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                }
            },
            confirmButton = {
                NerpButton(
                    text = "Jalankan Full Restore",
                    onClick = {
                        root.executeFullRestoreBackup(b.id)
                        pendingFullRestore = null
                    },
                    kind = ButtonKind.Danger,
                    enabled = confirmText.trim() == "RESTORE",
                )
            },
            dismissButton = { NerpButton("Batal", onClick = { pendingFullRestore = null }, kind = ButtonKind.Secondary) },
        )
    }
}

// =============================================================================
// Module 12 — System Configuration, Active Sessions, Login History & Notifications
// =============================================================================

@Composable
fun SecurityConfigAdminView(state: WorkspaceState, root: RootComponent) {
    var licenseTokenInput by remember { mutableStateOf("") }
    var bindHardware by remember { mutableStateOf(false) }
    var confirmRevokeLicenseId by remember { mutableStateOf<String?>(null) }
    var editingConfig by remember { mutableStateOf<SystemConfigDto?>(null) }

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
                    Column(Modifier.weight(1f)) {
                        Text("Lisensi Enterprise & Aktivasi (Ed25519)", style = MaterialTheme.typography.titleMedium)
                        Text(
                            lic?.message ?: "Memuat status lisensi server...",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                        if (lic?.status == "ACTIVE" && !lic.licenseId.isNullOrBlank()) {
                            NerpButton(
                                text = "Cabut Lisensi",
                                onClick = { confirmRevokeLicenseId = lic.licenseId },
                                kind = ButtonKind.Danger,
                                size = ButtonSize.Small,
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
                            root.activateLicense(licenseTokenInput, bindHardware) {
                                licenseTokenInput = ""
                            }
                        },
                        kind = ButtonKind.Primary,
                        icon = NerpIcon.Lisensi.painter(),
                        enabled = state.blockingOverlayMessage == null && licenseTokenInput.trim().contains('.'),
                    )
                }

                if (state.licenseStatusMessage != null) {
                    Text(
                        state.licenseStatusMessage,
                        style = MaterialTheme.typography.bodySmall,
                        color = NerpThemeTokens.colors.success,
                        fontWeight = FontWeight.Medium,
                    )
                }
            }
        }

        confirmRevokeLicenseId?.let { licId ->
            NerpConfirmDialog(
                title = "Cabut Lisensi $licId?",
                message = "Lisensi aktif $licId akan dicabut secara permanen dari server ini. Jika mode require_active_license aktif, penambahan cabang/user baru akan diblokir hingga lisensi baru diaktifkan.",
                confirmLabel = "Ya, Cabut Lisensi",
                confirmKind = ButtonKind.Danger,
                onDismiss = { confirmRevokeLicenseId = null },
                onConfirm = { root.revokeActiveLicense(licId) },
            )
        }

        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Konfigurasi Sistem (${state.systemConfigs.size})", style = MaterialTheme.typography.titleMedium)
                state.systemConfigs.forEach { cfg ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text(cfg.configKey, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                            Text(cfg.description ?: "-", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                            Text(cfg.configValue, style = NerpNumberStyle, fontWeight = FontWeight.Bold)
                            NerpButton("Ubah", onClick = { editingConfig = cfg }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        }
                    }
                    HorizontalDivider()
                }
            }
        }

        editingConfig?.let { cfg ->
            var newVal by remember(cfg.configKey) { mutableStateOf(cfg.configValue) }
            AlertDialog(
                onDismissRequest = { editingConfig = null },
                shape = NerpShapes.dialog,
                title = { Text("Ubah Konfigurasi: ${cfg.configKey}", style = MaterialTheme.typography.titleMedium) },
                text = {
                    Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                        if (!cfg.description.isNullOrBlank()) {
                            Text(cfg.description!!, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        OutlinedTextField(
                            value = newVal,
                            onValueChange = { newVal = it },
                            label = { Text("Nilai Baru") },
                            singleLine = true,
                            modifier = Modifier.fillMaxWidth(),
                        )
                    }
                },
                confirmButton = {
                    NerpButton(
                        text = "Simpan Konfigurasi",
                        onClick = {
                            root.updateSystemConfig(cfg.configKey, newVal) { editingConfig = null }
                        },
                        enabled = state.blockingOverlayMessage == null && newVal.isNotBlank(),
                    )
                },
                dismissButton = { NerpButton("Batal", onClick = { editingConfig = null }, kind = ButtonKind.Secondary) },
            )
        }

        val canRevokeSession = state.hasPermission(Permission.ADMIN_USER_EDIT)
        var pendingRevokeSession by remember { mutableStateOf<id.nerp.shared.dto.ActiveSessionDto?>(null) }
        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Sesi Aktif Pengguna (${state.activeSessions.size})", style = MaterialTheme.typography.titleMedium)
                if (state.activeSessions.isEmpty()) {
                    Text("Tidak ada sesi aktif terdaftar.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    state.activeSessions.forEach { ses ->
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.SpaceBetween) {
                            Column(Modifier.weight(1f)) {
                                Text("${ses.username} (${ses.fullName})", style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                                Text("IP: ${ses.ipAddress ?: "-"} • Device: ${ses.deviceFingerprint ?: "-"}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            if (canRevokeSession) {
                                NerpButton(
                                    text = "Cabut Sesi",
                                    onClick = { pendingRevokeSession = ses },
                                    kind = ButtonKind.Danger,
                                    size = ButtonSize.Small,
                                )
                            }
                        }
                        HorizontalDivider()
                    }
                }
            }
        }
        pendingRevokeSession?.let { ses ->
            NerpConfirmDialog(
                title = "Cabut Sesi Aktif?",
                message = "Cabut seluruh sesi login aktif milik ${ses.username} (${ses.fullName}) dari IP ${ses.ipAddress ?: "-"}?",
                confirmLabel = "Ya, Cabut Sesi",
                confirmKind = ButtonKind.Danger,
                onDismiss = { pendingRevokeSession = null },
                onConfirm = { root.revokeActiveSession(ses.familyId) },
            )
        }

        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Riwayat Login Sistem (${state.loginHistories.size})", style = MaterialTheme.typography.titleMedium)
                if (state.loginHistories.isEmpty()) {
                    Text("Belum ada catatan riwayat login.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    state.loginHistories.take(25).forEach { lh ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text("${lh.username} • ${lh.occurredAt.take(19).replace('T', ' ')}", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                                Text(
                                    "IP: ${lh.ipAddress ?: "-"} • Device: ${lh.deviceFingerprint ?: "-"}${lh.failureReason?.let { " • Alasan: $it" } ?: ""}",
                                    style = MaterialTheme.typography.labelSmall,
                                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                                )
                            }
                            Spacer(Modifier.width(NerpSpace.sm))
                            NerpStatusBadge(
                                label = if (lh.success) "SUKSES" else "GAGAL",
                                tone = if (lh.success) BadgeTone.Success else BadgeTone.Danger,
                            )
                        }
                        HorizontalDivider()
                    }
                }
            }
        }

        NerpCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                Text("Pusat Notifikasi & Peringatan (${state.notifications.size})", style = MaterialTheme.typography.titleMedium)
                if (state.notifications.isEmpty()) {
                    Text("Tidak ada peringatan kritis aktif.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    state.notifications.forEach { n ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text(n.title, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                                Text(n.message, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            Spacer(Modifier.width(NerpSpace.sm))
                            NerpStatusBadge(
                                label = n.severity,
                                tone = severityToBadgeTone(n.severity),
                            )
                        }
                        Spacer(Modifier.height(4.dp))
                    }
                }
            }
        }
    }
}

