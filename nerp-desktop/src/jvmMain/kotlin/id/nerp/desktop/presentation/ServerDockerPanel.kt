package id.nerp.desktop.presentation

import androidx.compose.foundation.background
import androidx.compose.foundation.border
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
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.infrastructure.ServerProfileMode
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import id.nerp.ui.theme.NerpThemeTokens

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ServerSettingsAndDockerModal(root: RootComponent) {
    val state by root.serverSettingsState.collectAsState()
    if (!state.dialogOpen) return

    AlertDialog(
        onDismissRequest = { root.openServerSettingsDialog(false) },
        shape = NerpShapes.dialog,
        modifier = Modifier.widthIn(min = 560.dp, max = 760.dp),
        title = {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text("Konfigurasi Server & Docker Lokal 1-Klik", style = MaterialTheme.typography.titleMedium)
                Text(
                    "Pilih mode Lokal PC Pelanggan (pwd.yml), Server LAN Kantor, atau VPS HTTPS (Traefik).",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        },
        text = {
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .heightIn(max = 560.dp)
                    .verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
            ) {
                Text("Mode Koneksi Server", style = MaterialTheme.typography.labelLarge)
                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                    verticalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                ) {
                    ServerProfileMode.entries.forEach { mode ->
                        val selected = state.draftMode == mode
                        NerpButton(
                            text = mode.label,
                            onClick = { root.updateDraftServerMode(mode) },
                            kind = if (selected) ButtonKind.Primary else ButtonKind.Secondary,
                            size = ButtonSize.Small,
                        )
                    }
                }
                Text(
                    state.draftMode.description,
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )

                OutlinedTextField(
                    value = state.draftUrl,
                    onValueChange = root::updateDraftServerUrl,
                    label = { Text("Alamat URL NERP API Server") },
                    placeholder = { Text(state.draftMode.defaultUrl) },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )

                if (state.activeProfile.recentUrls.isNotEmpty()) {
                    FlowRow(
                        horizontalArrangement = Arrangement.spacedBy(6.dp),
                        verticalArrangement = Arrangement.spacedBy(6.dp),
                    ) {
                        Text(
                            "Riwayat:",
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            modifier = Modifier.align(Alignment.CenterVertically),
                        )
                        state.activeProfile.recentUrls.forEach { recentUrl ->
                            NerpButton(
                                text = recentUrl,
                                onClick = { root.updateDraftServerUrl(recentUrl) },
                                kind = ButtonKind.Ghost,
                                size = ButtonSize.Small,
                            )
                        }
                    }
                }

                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                    NerpButton(
                        text = if (state.testing) "Menguji..." else "Tes Koneksi Server",
                        onClick = root::testDraftServerConnection,
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                        loading = state.testing,
                        enabled = !state.testing && state.draftUrl.isNotBlank(),
                    )
                    if (state.testStatusMessage != null) {
                        NerpStatusBadge(
                            label = if (state.testSuccess == true) "Terhubung" else if (state.testSuccess == false) "Gagal" else "Menguji",
                            tone = when (state.testSuccess) {
                                true -> BadgeTone.Success
                                false -> BadgeTone.Danger
                                null -> BadgeTone.Info
                            },
                        )
                    }
                }

                if (!state.testStatusMessage.isNullOrBlank()) {
                    Text(
                        text = state.testStatusMessage!!,
                        style = MaterialTheme.typography.bodySmall,
                        color = if (state.testSuccess == false) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface,
                    )
                }

                HorizontalDivider()

                OutlinedTextField(
                    value = state.draftComposeDir,
                    onValueChange = root::updateDraftComposeDir,
                    label = { Text("Folder Proyek NERP / Lokasi pwd.yml (opsional, auto-deteksi bila kosong)") },
                    placeholder = { Text("Kosongkan untuk deteksi otomatis") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )

                DockerStackManagerCard(root = root, compact = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan & Hubungkan",
                onClick = root::applyServerConnectionAndReconnect,
                kind = ButtonKind.Primary,
                icon = NerpIcon.Simpan.painter(),
                enabled = state.draftUrl.isNotBlank(),
            )
        },
        dismissButton = {
            NerpButton(
                text = "Tutup",
                onClick = { root.openServerSettingsDialog(false) },
                kind = ButtonKind.Secondary,
            )
        },
    )
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun DockerStackManagerCard(
    root: RootComponent,
    compact: Boolean = false,
) {
    val docker by root.dockerControlState.collectAsState()
    val tokens = NerpThemeTokens.colors
    val st = docker.status

    NerpCard(Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(if (compact) NerpSpace.md else NerpSpace.xl),
            verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                    Text(
                        "Manajer Docker Lokal 1-Klik (pwd.yml)",
                        style = MaterialTheme.typography.titleSmall,
                        fontWeight = FontWeight.SemiBold,
                    )
                    Text(
                        st.summaryMessage,
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
                NerpStatusBadge(
                    label = when {
                        docker.loading -> "Memproses..."
                        st.allServicesRunning -> "Stack Aktif"
                        st.daemonRunning -> "Docker Siap"
                        st.dockerInstalled -> "Docker Mati"
                        else -> "Tidak Ada Docker"
                    },
                    tone = when {
                        st.allServicesRunning -> BadgeTone.Success
                        st.daemonRunning -> BadgeTone.Info
                        else -> BadgeTone.Warning
                    },
                )
            }

            if (st.composeFilePath != null) {
                Text(
                    "File Compose: ${st.composeFilePath}",
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }

            if (st.containers.isNotEmpty()) {
                FlowRow(
                    horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                    verticalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                ) {
                    st.containers.forEach { c ->
                        NerpStatusBadge(
                            label = "${c.service.ifBlank { c.name }}: ${c.state}${if (c.health.isNotBlank()) " (${c.health})" else ""}",
                            tone = if (c.isHealthyOrRunning) BadgeTone.Success else BadgeTone.Warning,
                        )
                    }
                }
            }

            FlowRow(
                horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.xs),
            ) {
                NerpButton(
                    text = "1-Klik Nyalakan",
                    onClick = { root.startLocalDockerStack(buildIfNeeded = false) },
                    kind = ButtonKind.Primary,
                    size = ButtonSize.Small,
                    loading = docker.loading && docker.busyActionLabel?.contains("Menyalakan") == true,
                    enabled = !docker.loading && st.daemonRunning && st.composeFilePath != null,
                )
                NerpButton(
                    text = "Build & Start",
                    onClick = { root.startLocalDockerStack(buildIfNeeded = true) },
                    kind = ButtonKind.Accent,
                    size = ButtonSize.Small,
                    enabled = !docker.loading && st.daemonRunning && st.composeFilePath != null,
                )
                NerpButton(
                    text = "Restart",
                    onClick = root::restartLocalDockerStack,
                    kind = ButtonKind.Secondary,
                    size = ButtonSize.Small,
                    enabled = !docker.loading && st.daemonRunning && st.composeFilePath != null,
                )
                NerpButton(
                    text = "Hentikan",
                    onClick = root::stopLocalDockerStack,
                    kind = ButtonKind.Danger,
                    size = ButtonSize.Small,
                    enabled = !docker.loading && st.daemonRunning && st.composeFilePath != null,
                )
                NerpButton(
                    text = "Segarkan Status",
                    onClick = root::refreshDockerStatus,
                    kind = ButtonKind.Ghost,
                    size = ButtonSize.Small,
                    enabled = !docker.loading,
                )
                NerpButton(
                    text = if (docker.showLogs) "Sembunyikan Log" else "Lihat Log",
                    onClick = { root.refreshDockerLogs(togglePanel = true) },
                    kind = ButtonKind.Ghost,
                    size = ButtonSize.Small,
                    enabled = !docker.loading && st.daemonRunning && st.composeFilePath != null,
                )
            }

            val feedback = docker.busyActionLabel ?: docker.lastActionMessage
            if (!feedback.isNullOrBlank()) {
                Text(
                    text = feedback,
                    style = MaterialTheme.typography.bodySmall,
                    color = if (docker.lastActionSuccess == false && docker.busyActionLabel == null) {
                        MaterialTheme.colorScheme.error
                    } else {
                        MaterialTheme.colorScheme.onSurfaceVariant
                    },
                )
            }

            if (docker.showLogs) {
                Spacer(Modifier.height(4.dp))
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .heightIn(min = 110.dp, max = 210.dp)
                        .clip(NerpShapes.card)
                        .background(MaterialTheme.colorScheme.surfaceVariant.copy(alpha = 0.55f))
                        .border(1.dp, tokens.border, NerpShapes.card)
                        .verticalScroll(rememberScrollState())
                        .padding(NerpSpace.sm),
                ) {
                    Text(
                        text = docker.logsText.ifBlank { "Memuat log container..." },
                        fontFamily = FontFamily.Monospace,
                        fontSize = 11.sp,
                        lineHeight = 15.sp,
                        color = MaterialTheme.colorScheme.onSurface,
                    )
                }
            }
        }
    }
}
