package id.nerp.desktop.presentation

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.Permission
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import java.math.BigDecimal
import java.text.NumberFormat
import java.util.Locale

private val idrFormatter: NumberFormat
    get() = NumberFormat.getNumberInstance(Locale.forLanguageTag("id-ID")).apply {
        maximumFractionDigits = 0
        minimumFractionDigits = 0
    }

/** Format konsisten mata uang Rupiah dengan pemisah ribuan lokal Indonesia (contoh: Rp 25.000.000). */
fun formatRupiah(amount: BigDecimal): String = "Rp ${idrFormatter.format(amount)}"

fun formatRupiah(money: Money): String = formatRupiah(money.normalized)

/** Cek izin RBAC tunggal & konsisten di seluruh layar Desktop. */
fun WorkspaceState.hasPermission(permission: Permission): Boolean =
    user.isSuperAdmin || permission.code in user.permissions

/** Cek apakah pengguna memiliki minimal satu dari daftar izin RBAC. */
fun WorkspaceState.hasAnyPermission(vararg permissions: Permission): Boolean =
    user.isSuperAdmin || permissions.any { it.code in user.permissions }

/** Konversi tingkat severity string menjadi BadgeTone terpadu. */
fun severityToBadgeTone(severity: String): BadgeTone = when (severity.uppercase()) {
    "CRITICAL", "DANGER", "ERROR" -> BadgeTone.Danger
    "WARNING", "WARN" -> BadgeTone.Warning
    "SUCCESS", "OK", "ACTIVE" -> BadgeTone.Success
    else -> BadgeTone.Info
}

/** Kartu metrik KPI terpadu menggantikan duplikasi MetricTile, FinanceMetricCard, & ExecMetricTile. */
@Composable
fun NerpMetricCard(
    label: String,
    value: String,
    modifier: Modifier = Modifier,
    subtitle: String? = null,
    valueColor: Color = Color.Unspecified,
) {
    NerpCard(modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(label, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text(
                text = value,
                style = NerpNumberStyle,
                fontWeight = FontWeight.Bold,
                color = valueColor,
            )
            if (!subtitle.isNullOrBlank()) {
                Text(subtitle, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
    }
}

/** Baris sub-tab yang dapat di-scroll horizontal agar tidak pernah terpotong pada lebar jendela sedang. */
@Composable
fun <T> ScrollableSubTabBar(
    tabs: List<T>,
    selectedTab: T,
    labelOf: (T) -> String,
    iconOf: (T) -> NerpIcon,
    onSelect: (T) -> Unit,
    modifier: Modifier = Modifier,
) {
    Row(
        modifier = modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
        horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm),
    ) {
        tabs.forEach { tab ->
            val selected = tab == selectedTab
            NerpButton(
                text = labelOf(tab),
                onClick = { onSelect(tab) },
                kind = if (selected) ButtonKind.Primary else ButtonKind.Secondary,
                size = ButtonSize.Small,
                icon = iconOf(tab).painter(),
            )
        }
    }
}

/** Dialog konfirmasi standar untuk aksi destruktif/permanen (Reverse Jurnal, Tutup Periode, Posting GL, Cabut Sesi/Lisensi). */
@Composable
fun NerpConfirmDialog(
    title: String,
    message: String,
    confirmLabel: String = "Ya, Lanjutkan",
    confirmKind: ButtonKind = ButtonKind.Danger,
    onDismiss: () -> Unit,
    onConfirm: () -> Unit,
) {
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text(title, style = MaterialTheme.typography.titleMedium) },
        text = { Text(message, style = MaterialTheme.typography.bodyMedium) },
        confirmButton = {
            NerpButton(
                text = confirmLabel,
                onClick = {
                    onConfirm()
                    onDismiss()
                },
                kind = confirmKind,
            )
        },
        dismissButton = {
            NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary)
        },
    )
}

/** Dialog standar input Kode + Nama (reusable untuk Kategori, Brand, Divisi, Departemen, Jabatan, dll.). */
@Composable
fun CodeNameCreateDialog(
    title: String,
    codeLabel: String,
    nameLabel: String,
    confirmText: String,
    errorMessage: String? = null,
    submitting: Boolean = false,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text(title, style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!errorMessage.isNullOrBlank()) {
                    Text(errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(
                    value = code,
                    onValueChange = { code = it.uppercase() },
                    label = { Text(codeLabel) },
                    singleLine = true,
                )
                OutlinedTextField(
                    value = name,
                    onValueChange = { name = it },
                    label = { Text(nameLabel) },
                    singleLine = true,
                )
            }
        },
        confirmButton = {
            NerpButton(
                text = confirmText,
                onClick = { onSubmit(code.trim(), name.trim()) },
                enabled = !submitting && code.trim().length >= 2 && name.trim().length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

/** Pemilih opsi horizontal yang dapat di-scroll untuk dropdown/enum/referensi di dalam dialog modal. */
@Composable
fun <T> NerpOptionRow(
    label: String,
    options: List<T>,
    selected: T?,
    labelOf: (T) -> String,
    onSelect: (T) -> Unit,
    emptyText: String = "Belum ada data tersedia.",
) {
    Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
        Text(label, style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        if (options.isEmpty()) {
            Text(emptyText, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
        } else {
            Row(
                modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs),
            ) {
                options.forEach { opt ->
                    NerpButton(
                        text = labelOf(opt),
                        onClick = { onSelect(opt) },
                        kind = if (opt == selected) ButtonKind.Primary else ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                }
            }
        }
    }
}
