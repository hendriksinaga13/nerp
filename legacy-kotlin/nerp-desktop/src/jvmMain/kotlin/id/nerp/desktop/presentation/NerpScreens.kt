package id.nerp.desktop.presentation

import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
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
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.input.key.KeyEventType
import androidx.compose.ui.input.key.isCtrlPressed
import androidx.compose.ui.input.key.key
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.input.key.type
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import com.arkivanov.decompose.extensions.compose.stack.Children
import id.nerp.desktop.application.AdminTab
import id.nerp.desktop.application.DESKTOP_APP_VERSION
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.SidebarModule
import id.nerp.desktop.application.WorkspaceState
import id.nerp.desktop.resources.Res
import id.nerp.desktop.resources.logo_nerp_mark
import id.nerp.shared.domain.Permission
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpDataGrid
import id.nerp.ui.components.NerpErrorBanner
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.NerpIconButton
import id.nerp.ui.components.NerpIconView
import id.nerp.ui.components.NerpLoadingOverlay
import id.nerp.ui.components.NerpSplash
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpPalette
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace
import id.nerp.ui.theme.NerpTheme
import id.nerp.ui.theme.NerpThemeTokens
import org.jetbrains.compose.resources.painterResource

@Composable
fun NerpAppRoot(root: RootComponent) {
    val darkTheme by root.darkTheme.collectAsState()
    NerpTheme(darkTheme = darkTheme) {
        Children(stack = root.stack) { child ->
            when (child.instance) {
                RootComponent.Child.Splash -> SplashScreen(root)
                RootComponent.Child.Login -> LoginScreen(root)
                RootComponent.Child.Workspace -> WorkspaceScreen(root)
            }
        }
        ServerSettingsAndDockerModal(root)
    }
}

@Composable
private fun SplashScreen(root: RootComponent) {
    val state by root.splashState.collectAsState()
    val statusText = state.compatibility?.let { c ->
        "${state.status} (Server v${c.serverVersion} • Schema V${c.schemaVersion})"
    } ?: state.status
    Box(Modifier.fillMaxSize()) {
        NerpSplash(
            progress = state.progress,
            status = statusText,
            version = DESKTOP_APP_VERSION,
            logo = {
                Image(
                    painter = painterResource(Res.drawable.logo_nerp_mark),
                    contentDescription = "Logo NERP",
                    modifier = Modifier.size(96.dp),
                )
            },
        )
        if (state.error != null) {
            Row(
                modifier = Modifier.align(Alignment.BottomCenter).padding(bottom = 68.dp),
                horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                NerpButton("Coba Periksa Ulang", onClick = root::runStartupChecks, kind = ButtonKind.Accent)
                NerpButton(
                    "Atur Server & Docker 1-Klik",
                    onClick = { root.openServerSettingsDialog(true) },
                    kind = ButtonKind.Secondary,
                )
            }
        }
    }
}

@Composable
private fun LoginScreen(root: RootComponent) {
    val state by root.loginState.collectAsState()
    val darkTheme by root.darkTheme.collectAsState()
    val serverSettings by root.serverSettingsState.collectAsState()

    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(MaterialTheme.colorScheme.background),
    ) {
        Row(Modifier.fillMaxSize()) {
            // Left Brand Panel
            Box(
                modifier = Modifier
                    .weight(0.45f)
                    .fillMaxHeight()
                    .background(NerpPalette.Navy900)
                    .padding(NerpSpace.xxl),
                contentAlignment = Alignment.Center,
            ) {
                Column(horizontalAlignment = Alignment.CenterHorizontally) {
                    Image(
                        painter = painterResource(Res.drawable.logo_nerp_mark),
                        contentDescription = "Logo NERP",
                        modifier = Modifier.size(112.dp),
                    )
                    Spacer(Modifier.height(NerpSpace.lg))
                    Text(
                        "NERP",
                        style = MaterialTheme.typography.headlineSmall,
                        color = NerpPalette.White,
                        fontWeight = FontWeight.Bold,
                    )
                    Spacer(Modifier.height(NerpSpace.xs))
                    Text(
                        "Naga Enterprise Resource Planning System",
                        style = MaterialTheme.typography.bodyMedium,
                        color = NerpPalette.Navy200,
                    )
                    Spacer(Modifier.height(NerpSpace.xl))
                    NerpStatusBadge(
                        label = if (state.serverOnline) "API Server Online" else "API Server Tidak Terjangkau",
                        tone = if (state.serverOnline) BadgeTone.Success else BadgeTone.Warning,
                    )
                    Spacer(Modifier.height(NerpSpace.sm))
                    Text(
                        "${serverSettings.activeProfile.mode.label} • ${serverSettings.activeProfile.baseUrl}",
                        style = MaterialTheme.typography.bodySmall,
                        color = NerpPalette.Navy200,
                    )
                    Spacer(Modifier.height(NerpSpace.md))
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton(
                            text = "Atur Server / Docker",
                            onClick = { root.openServerSettingsDialog(true) },
                            kind = if (state.serverOnline) ButtonKind.Secondary else ButtonKind.Accent,
                            size = ButtonSize.Small,
                        )
                        if (!state.serverOnline) {
                            NerpButton(
                                text = "Periksa Ulang",
                                onClick = root::runStartupChecks,
                                kind = ButtonKind.Secondary,
                                size = ButtonSize.Small,
                            )
                        }
                    }
                }
            }

            // Right Login Form
            Box(
                modifier = Modifier.weight(0.55f).fillMaxHeight().padding(NerpSpace.xxl),
                contentAlignment = Alignment.Center,
            ) {
                Box(Modifier.align(Alignment.TopEnd)) {
                    NerpIconButton(
                        icon = (if (darkTheme) NerpIcon.LightMode else NerpIcon.DarkMode).painter(),
                        description = if (darkTheme) "Mode Terang" else "Mode Gelap",
                        onClick = root::toggleDarkTheme,
                    )
                }

                NerpCard(modifier = Modifier.width(420.dp)) {
                    Column(
                        modifier = Modifier.padding(NerpSpace.xl),
                        verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
                    ) {
                        Text("Masuk ke NERP", style = MaterialTheme.typography.titleLarge)
                        Text(
                            "Gunakan akun perusahaan Anda. Autentikasi dilindungi Argon2id dan rotasi sesi JWT.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )

                        if (state.error != null) {
                            NerpErrorBanner(message = state.error!!)
                        }

                        OutlinedTextField(
                            value = state.username,
                            onValueChange = root::updateLoginUsername,
                            label = { Text("Username") },
                            singleLine = true,
                            modifier = Modifier.fillMaxWidth(),
                        )

                        OutlinedTextField(
                            value = state.password,
                            onValueChange = root::updateLoginPassword,
                            label = { Text("Password") },
                            singleLine = true,
                            visualTransformation = PasswordVisualTransformation(),
                            modifier = Modifier.fillMaxWidth().onPreviewKeyEvent { evt ->
                                if (evt.type == KeyEventType.KeyUp && evt.key == Key.Enter) {
                                    root.submitLogin()
                                    true
                                } else {
                                    false
                                }
                            },
                        )

                        Spacer(Modifier.height(NerpSpace.xs))
                        NerpButton(
                            text = "Masuk",
                            onClick = root::submitLogin,
                            kind = ButtonKind.Primary,
                            size = ButtonSize.Large,
                            loading = state.loading,
                            enabled = state.username.isNotBlank() && state.password.isNotBlank(),
                            modifier = Modifier.fillMaxWidth(),
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun WorkspaceScreen(root: RootComponent) {
    val state = root.workspaceState.collectAsState().value ?: return
    val tokens = NerpThemeTokens.colors
    val searchFocusRequester = remember { FocusRequester() }

    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(MaterialTheme.colorScheme.background)
            .onPreviewKeyEvent { evt ->
                if (state.blockingOverlayMessage != null) return@onPreviewKeyEvent true
                if (evt.type != KeyEventType.KeyDown) return@onPreviewKeyEvent false
                when {
                    evt.isCtrlPressed && evt.key == Key.K -> {
                        root.openAwesomeBar(!root.deskState.value.awesomeBarOpen)
                        true
                    }
                    evt.key == Key.F2 -> {
                        runCatching { searchFocusRequester.requestFocus() }
                        true
                    }
                    evt.key == Key.F5 -> {
                        root.refreshActiveScreen()
                        true
                    }
                    evt.isCtrlPressed && evt.key == Key.N &&
                        state.activeModule == SidebarModule.SystemAdmin &&
                        state.activeAdminTab == AdminTab.Branches &&
                        state.hasPermission(Permission.ADMIN_BRANCH_CREATE) -> {
                        root.setCreateBranchDialog(true)
                        true
                    }
                    evt.key == Key.Escape && (
                        state.showCreateBranchDialog ||
                            state.activeMasterModal != null ||
                            root.deskState.value.awesomeBarOpen ||
                            root.deskState.value.timelineOpen ||
                            root.deskState.value.importDialogOpen
                        ) -> {
                        root.setCreateBranchDialog(false)
                        root.setActiveMasterModal(null)
                        root.openAwesomeBar(false)
                        root.closeDocumentTimeline()
                        root.closeBulkImportWizard()
                        true
                    }
                    else -> false
                }
            },
    ) {
        Row(Modifier.fillMaxSize()) {
            // Modular Collapsible Sidebar
            Sidebar(state = state, root = root)

            // Main Content Column
            Column(Modifier.weight(1f).fillMaxHeight()) {
                TopBar(state = state, root = root, searchFocusRequester = searchFocusRequester)
                HorizontalDivider(color = tokens.border)

                // Workspace Body
                Box(Modifier.weight(1f).fillMaxWidth().padding(NerpSpace.lg)) {
                    when (state.activeModule) {
                        SidebarModule.Dashboard -> ExecutiveDashboardView(state = state, root = root)
                        SidebarModule.MasterData -> MasterDataView(state = state, root = root)
                        SidebarModule.Inventory -> InventoryView(state = state, root = root)
                        SidebarModule.Purchasing -> PurchasingView(state = state, root = root)
                        SidebarModule.Sales -> SalesView(state = state, root = root)
                        SidebarModule.Receivable -> ReceivableView(state = state, root = root)
                        SidebarModule.Payable -> PayableView(state = state, root = root)
                        SidebarModule.Finance -> FinanceModuleView(state = state, root = root)
                        SidebarModule.Kpi -> SalesKpiView(state = state, root = root)
                        SidebarModule.Hrm -> HrmModuleView(state = state, root = root)
                        SidebarModule.Reporting -> ReportingBiView(state = state, root = root)
                        SidebarModule.SystemAdmin -> SystemAdminView(state = state, root = root)
                    }
                }

                // Bottom Status Bar
                val serverProfile = root.serverSettingsState.collectAsState().value.activeProfile
                HorizontalDivider(color = tokens.border)
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .background(MaterialTheme.colorScheme.surface)
                        .padding(horizontal = NerpSpace.lg, vertical = 6.dp),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Text(
                        text = "NERP v$DESKTOP_APP_VERSION • ${if (state.online) "Terhubung" else "Mode Offline Terkontrol"} (${serverProfile.baseUrl}) • Antrean Sinkron: ${state.pendingSyncCount}",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                    Text(
                        text = "Shortcut: Ctrl+K Awesome Bar • F2 Cari • F5 Muat Ulang • Esc Tutup",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
            }
        }

        if (state.showCreateBranchDialog) {
            CreateBranchModal(
                errorMessage = state.errorMessage,
                submitting = state.blockingOverlayMessage != null,
                onDismiss = { root.setCreateBranchDialog(false) },
                onSubmit = root::createBranch,
            )
        }

        AwesomeBarModal(state = state, root = root)
        DocumentTimelineModal(root = root)
        BulkImportWizardModal(root = root)

        NerpLoadingOverlay(
            visible = state.blockingOverlayMessage != null,
            message = state.blockingOverlayMessage ?: "Memproses...",
        )
    }
}

@Composable
private fun Sidebar(state: WorkspaceState, root: RootComponent) {
    val tokens = NerpThemeTokens.colors
    val width = if (state.sidebarCollapsed) 68.dp else 232.dp
    val allowedModules = SidebarModule.entries.filter { mod ->
        mod.requiredPermissionsAny.isEmpty() || state.hasAnyPermission(*mod.requiredPermissionsAny.toTypedArray())
    }

    Column(
        modifier = Modifier
            .width(width)
            .fillMaxHeight()
            .background(tokens.sidebarBg)
            .padding(vertical = NerpSpace.md),
    ) {
        Row(
            modifier = Modifier
                .fillMaxWidth()
                .clickable { root.toggleSidebar() }
                .padding(horizontal = NerpSpace.md, vertical = NerpSpace.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm),
        ) {
            Image(
                painter = painterResource(Res.drawable.logo_nerp_mark),
                contentDescription = "Logo NERP",
                modifier = Modifier.size(30.dp),
            )
            if (!state.sidebarCollapsed) {
                Column {
                    Text("NERP", color = tokens.sidebarText, fontWeight = FontWeight.Bold, style = MaterialTheme.typography.titleMedium)
                    Text("Enterprise ERP", color = tokens.sidebarMuted, style = MaterialTheme.typography.bodySmall)
                }
            }
        }

        Spacer(Modifier.height(NerpSpace.md))
        Column(
            modifier = Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = NerpSpace.sm),
            verticalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            allowedModules.forEach { mod ->
                val active = state.activeModule == mod
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clip(NerpShapes.control)
                        .background(if (active) tokens.sidebarActiveBg else androidx.compose.ui.graphics.Color.Transparent)
                        .clickable { root.selectModule(mod) }
                        .padding(horizontal = NerpSpace.md, vertical = 10.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(NerpSpace.md),
                ) {
                    NerpIconView(
                        icon = mod.icon,
                        size = 18.dp,
                        tint = if (active) tokens.accent else tokens.sidebarMuted,
                    )
                    if (!state.sidebarCollapsed) {
                        Text(
                            text = mod.label,
                            style = MaterialTheme.typography.bodyMedium,
                            color = if (active) tokens.sidebarText else tokens.sidebarMuted,
                            fontWeight = if (active) FontWeight.SemiBold else FontWeight.Normal,
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun TopBar(
    state: WorkspaceState,
    root: RootComponent,
    searchFocusRequester: FocusRequester,
) {
    var branchMenuExpanded by remember { mutableStateOf(false) }
    val activeBranch = state.user.branches.find { it.id == state.activeBranchId }

    Surface(color = MaterialTheme.colorScheme.surface) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = NerpSpace.lg, vertical = NerpSpace.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(NerpSpace.md),
        ) {
            // Breadcrumb & Branch Switcher
            Box {
                NerpButton(
                    text = activeBranch?.let { "${it.code} — ${it.name}" } ?: "Semua Cabang",
                    onClick = { branchMenuExpanded = true },
                    kind = ButtonKind.Secondary,
                    size = ButtonSize.Small,
                    icon = NerpIcon.Cabang.painter(),
                )
                DropdownMenu(
                    expanded = branchMenuExpanded,
                    onDismissRequest = { branchMenuExpanded = false },
                ) {
                    if (state.user.isSuperAdmin || state.user.branches.size > 1) {
                        DropdownMenuItem(
                            text = { Text("Semua Cabang (Konsolidasi)", fontWeight = FontWeight.SemiBold) },
                            onClick = {
                                root.selectBranch(null)
                                branchMenuExpanded = false
                            },
                        )
                    }
                    state.user.branches.forEach { br ->
                        DropdownMenuItem(
                            text = { Text("${br.code} — ${br.name}") },
                            onClick = {
                                root.selectBranch(br.id)
                                branchMenuExpanded = false
                            },
                        )
                    }
                }
            }

            // Global Search (F2)
            OutlinedTextField(
                value = state.globalSearchQuery,
                onValueChange = root::updateSearchQuery,
                placeholder = { Text("Cari data (F2, Enter)...", style = MaterialTheme.typography.bodySmall) },
                singleLine = true,
                trailingIcon = if (state.globalSearchQuery.isNotEmpty()) {
                    {
                        NerpIconButton(
                            icon = NerpIcon.Tutup.painter(),
                            description = "Bersihkan pencarian",
                            onClick = root::clearSearchAndRefresh,
                        )
                    }
                } else null,
                modifier = Modifier
                    .weight(1f)
                    .focusRequester(searchFocusRequester)
                    .onPreviewKeyEvent { evt ->
                        if (evt.type == KeyEventType.KeyUp && evt.key == Key.Enter) {
                            root.refreshActiveScreen()
                            true
                        } else {
                            false
                        }
                    },
            )

            NerpButton(
                text = "Awesome Bar (Ctrl+K)",
                onClick = { root.openAwesomeBar(true) },
                kind = ButtonKind.Secondary,
                size = ButtonSize.Small,
            )
            NerpIconButton(
                icon = NerpIcon.Refresh.painter(),
                description = "Muat ulang data",
                shortcut = "F5",
                onClick = { root.refreshActiveScreen() },
            )
            NerpIconButton(
                icon = (if (state.darkTheme) NerpIcon.LightMode else NerpIcon.DarkMode).painter(),
                description = if (state.darkTheme) "Ganti ke Mode Terang" else "Ganti ke Mode Gelap",
                onClick = root::toggleDarkTheme,
            )
            Text(
                text = "${state.user.fullName} (${state.user.roles.joinToString("/").ifEmpty { "USER" }})",
                style = MaterialTheme.typography.bodySmall,
                fontWeight = FontWeight.Medium,
            )
            NerpIconButton(
                icon = NerpIcon.Keluar.painter(),
                description = "Keluar dari sesi",
                onClick = root::logout,
            )
        }
    }
}

@Composable
private fun SystemAdminView(state: WorkspaceState, root: RootComponent) {
    val visibleTabs = AdminTab.entries.filter { it.requiredPermission == null || state.hasPermission(it.requiredPermission) }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("Administrasi Sistem", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Manajemen cabang, pengguna, RBAC granular, audit trail immutable, dan status server.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            when (state.activeAdminTab) {
                AdminTab.Branches -> if (state.hasPermission(Permission.ADMIN_BRANCH_CREATE)) {
                    NerpButton(
                        text = "Tambah Cabang",
                        onClick = { root.setCreateBranchDialog(true) },
                        kind = ButtonKind.Primary,
                        icon = NerpIcon.Tambah.painter(),
                    )
                }
                AdminTab.Users -> if (state.hasPermission(Permission.ADMIN_USER_CREATE)) {
                    NerpButton(
                        text = "Tambah Pengguna",
                        onClick = { root.setCreateUserDialog(true) },
                        kind = ButtonKind.Primary,
                        icon = NerpIcon.Tambah.painter(),
                    )
                }
                else -> Unit
            }
        }

        // Scrollable Sub-tab bar
        ScrollableSubTabBar(
            tabs = visibleTabs,
            selectedTab = state.activeAdminTab,
            labelOf = { it.label },
            iconOf = { it.icon },
            onSelect = root::selectAdminTab,
        )

        if (state.errorMessage != null) {
            NerpErrorBanner(
                message = state.errorMessage,
                onRetry = { root.refreshActiveAdminTab() },
            )
        }

        when (state.activeAdminTab) {
            AdminTab.Branches -> {
                NerpDataGrid(
                    items = state.branches,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada cabang",
                    emptySubtitle = "Tambahkan cabang operasional untuk memulai transaksi multi-cabang.",
                    page = state.branchesPage,
                    totalPages = state.branchesTotalPages,
                    totalItems = state.branchesTotal,
                    onPageChange = { root.refreshActiveAdminTab(it) },
                    header = {
                        Text("Kode", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Cabang", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Alamat", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Status", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { b ->
                        Text(b.code, Modifier.width(110.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text(b.name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                        Text(b.address ?: "-", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        Box(Modifier.width(120.dp)) {
                            NerpStatusBadge(
                                label = if (b.isHeadOffice) "Kantor Pusat" else if (b.isActive) "Aktif" else "Nonaktif",
                                tone = if (b.isHeadOffice) BadgeTone.Info else if (b.isActive) BadgeTone.Success else BadgeTone.Neutral,
                            )
                        }
                    },
                )
            }

            AdminTab.Users -> {
                NerpDataGrid(
                    items = state.users,
                    loading = state.loadingData,
                    emptyTitle = "Tidak ada data pengguna",
                    emptySubtitle = "Pengguna sesuai lingkup cabang akan tampil di sini.",
                    page = state.usersPage,
                    totalPages = state.usersTotalPages,
                    totalItems = state.usersTotal,
                    onPageChange = { root.refreshActiveAdminTab(it) },
                    header = {
                        Text("Username", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Lengkap", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Role", Modifier.weight(0.8f), style = MaterialTheme.typography.labelLarge)
                        Text("Status", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { u ->
                        Text(u.username, Modifier.width(150.dp), style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                        Text("${u.fullName}\n${u.email}", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        Text(u.roles.joinToString(", "), Modifier.weight(0.8f), style = MaterialTheme.typography.bodySmall)
                        Box(Modifier.width(100.dp)) {
                            NerpStatusBadge(if (u.isActive) "Aktif" else "Nonaktif", if (u.isActive) BadgeTone.Success else BadgeTone.Danger)
                        }
                    },
                )
            }

            AdminTab.Roles -> {
                NerpDataGrid(
                    items = state.roles,
                    loading = state.loadingData,
                    emptyTitle = "Tidak ada role",
                    emptySubtitle = "Role RBAC sistem akan tampil di sini.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.roles.size.toLong(),
                    onPageChange = {},
                    header = {
                        Text("Kode Role", Modifier.width(180.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama", Modifier.width(200.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Jumlah Izin Granular", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { r ->
                        Text(r.code, Modifier.width(180.dp), style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                        Text(r.name, Modifier.width(200.dp), style = MaterialTheme.typography.bodyMedium)
                        Text("${r.permissions.size} permission (${r.permissions.take(4).joinToString(", ")}...)", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                    },
                )
            }

            AdminTab.AuditLogs -> {
                NerpDataGrid(
                    items = state.auditLogs,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada audit log",
                    emptySubtitle = "Aktivitas sistem dan perubahan dokumen akan tercatat secara otomatis.",
                    page = state.auditPage,
                    totalPages = state.auditTotalPages,
                    totalItems = state.auditTotal,
                    onPageChange = { root.refreshActiveAdminTab(it) },
                    header = {
                        Text("Waktu (UTC)", Modifier.width(200.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Pengguna", Modifier.width(130.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Modul / Aksi", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Hasil", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { log ->
                        Text(log.occurredAt.take(19), Modifier.width(200.dp), style = NerpNumberStyle)
                        Text(log.username ?: "-", Modifier.width(130.dp), style = MaterialTheme.typography.bodySmall)
                        Text("${log.module} • ${log.action} (${log.documentId ?: "-"})", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        Box(Modifier.width(100.dp)) {
                            NerpStatusBadge(
                                label = log.result,
                                tone = if (log.result == "SUCCESS") BadgeTone.Success else BadgeTone.Danger,
                            )
                        }
                    },
                )
            }

            AdminTab.BackupSync -> BackupSyncAdminView(state = state, root = root)

            AdminTab.SecurityConfig -> SecurityConfigAdminView(state = state, root = root)

            AdminTab.SystemHealth -> {
                val serverSettings by root.serverSettingsState.collectAsState()
                Column(
                    modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
                ) {
                    NerpCard(Modifier.fillMaxWidth()) {
                        Column(Modifier.padding(NerpSpace.xl), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically,
                            ) {
                                Text("Status Infrastruktur, Server & Sinkronisasi", style = MaterialTheme.typography.titleMedium)
                                NerpButton(
                                    text = "Ganti Alamat Server (Lokal / LAN / VPS)",
                                    onClick = { root.openServerSettingsDialog(true) },
                                    kind = ButtonKind.Secondary,
                                    size = ButtonSize.Small,
                                )
                            }
                            val h = state.health
                            Text(
                                "Profil Koneksi Aktif: ${serverSettings.activeProfile.mode.label} (${serverSettings.activeProfile.baseUrl})",
                                style = MaterialTheme.typography.bodyMedium,
                                fontWeight = FontWeight.Medium,
                            )
                            Text("Server Status: ${h?.status ?: "Memuat..."}", style = MaterialTheme.typography.bodyMedium)
                            Text("Versi Server / API: ${h?.version ?: "-"} (${h?.apiVersion ?: "-"})", style = MaterialTheme.typography.bodyMedium)
                            Text("Database PostgreSQL: ${h?.databaseStatus ?: "-"} (Flyway Schema V${h?.schemaVersion ?: "-"})", style = MaterialTheme.typography.bodyMedium)
                            Text("Antrean Outbox Lokal SQLite: ${state.pendingSyncCount} item", style = NerpNumberStyle)
                        }
                    }

                    DockerStackManagerCard(root = root, compact = false)
                }
            }
        }
    }

    if (state.showCreateUserDialog) {
        CreateUserModal(
            state = state,
            onDismiss = { root.setCreateUserDialog(false) },
            onSubmit = root::createUser,
        )
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun CreateUserModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, String, List<String>, List<String>, String?) -> Unit,
) {
    var username by remember { mutableStateOf("") }
    var fullName by remember { mutableStateOf("") }
    var email by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    val availableRoles = remember(state.roles, state.user.isSuperAdmin) {
        state.roles.filter { state.user.isSuperAdmin || it.code != "SUPER_ADMIN" }
    }
    val availableBranches = remember(state.branches, state.user.branches) {
        if (state.branches.isNotEmpty()) state.branches.map { it.id to "${it.code} — ${it.name}" }
        else state.user.branches.map { it.id to "${it.code} — ${it.name}" }
    }
    var selectedRoles by remember(availableRoles) {
        mutableStateOf(availableRoles.firstOrNull()?.code?.let { setOf(it) } ?: emptySet())
    }
    var selectedBranches by remember(availableBranches) {
        mutableStateOf(
            (state.activeBranchId ?: availableBranches.firstOrNull()?.first)?.let { setOf(it) } ?: emptySet(),
        )
    }
    var defaultBranchId by remember(selectedBranches) {
        mutableStateOf(selectedBranches.firstOrNull())
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Pengguna Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                modifier = Modifier.verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = username, onValueChange = { username = it.trim() }, label = { Text("Username (min. 3 karakter)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = fullName, onValueChange = { fullName = it }, label = { Text("Nama Lengkap") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = email, onValueChange = { email = it }, label = { Text("Email") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(
                    value = password,
                    onValueChange = { password = it },
                    label = { Text("Password (min. 8 karakter)") },
                    visualTransformation = PasswordVisualTransformation(),
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )

                Text("Pilih Role RBAC (minimal 1)", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                FlowRow(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    availableRoles.forEach { role ->
                        val checked = role.code in selectedRoles
                        NerpButton(
                            text = if (checked) "✓ ${role.code}" else role.code,
                            onClick = {
                                selectedRoles = if (checked) selectedRoles - role.code else selectedRoles + role.code
                            },
                            kind = if (checked) ButtonKind.Primary else ButtonKind.Secondary,
                            size = ButtonSize.Small,
                        )
                    }
                }

                Text("Akses Cabang (minimal 1)", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                availableBranches.forEach { (id, label) ->
                    val checked = id in selectedBranches
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(
                            checked = checked,
                            onCheckedChange = { isChecked ->
                                selectedBranches = if (isChecked) selectedBranches + id else selectedBranches - id
                                if (defaultBranchId !in selectedBranches) defaultBranchId = selectedBranches.firstOrNull()
                            },
                        )
                        Text(label, style = MaterialTheme.typography.bodySmall)
                    }
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Buat Pengguna",
                onClick = {
                    onSubmit(
                        username,
                        fullName,
                        email,
                        password,
                        selectedRoles.toList(),
                        selectedBranches.toList(),
                        defaultBranchId ?: selectedBranches.firstOrNull(),
                    )
                },
                enabled = state.blockingOverlayMessage == null &&
                    username.length >= 3 &&
                    fullName.trim().length >= 2 &&
                    email.contains("@") &&
                    password.length >= 8 &&
                    selectedRoles.isNotEmpty() &&
                    selectedBranches.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateBranchModal(
    errorMessage: String? = null,
    submitting: Boolean = false,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, address: String, phone: String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var address by remember { mutableStateOf("") }
    var phone by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Cabang Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!errorMessage.isNullOrBlank()) {
                    Text(errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Cabang (mis. SBY)") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Cabang") }, singleLine = true)
                OutlinedTextField(value = address, onValueChange = { address = it }, label = { Text("Alamat") })
                OutlinedTextField(value = phone, onValueChange = { phone = it }, label = { Text("Telepon") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Cabang",
                onClick = { onSubmit(code, name, address, phone) },
                kind = ButtonKind.Primary,
                icon = NerpIcon.Simpan.painter(),
                enabled = !submitting && code.trim().length >= 2 && name.trim().length >= 3,
            )
        },
        dismissButton = {
            NerpButton(text = "Batal", onClick = onDismiss, kind = ButtonKind.Secondary)
        },
    )
}
