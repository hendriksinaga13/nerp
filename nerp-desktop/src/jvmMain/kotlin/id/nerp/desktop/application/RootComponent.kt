package id.nerp.desktop.application

import com.arkivanov.decompose.ComponentContext
import com.arkivanov.decompose.router.stack.ChildStack
import com.arkivanov.decompose.router.stack.StackNavigation
import com.arkivanov.decompose.router.stack.childStack
import com.arkivanov.decompose.router.stack.replaceAll
import com.arkivanov.decompose.value.Value
import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.desktop.infrastructure.NerpApiClient
import id.nerp.license.HardwareFingerprintProvider
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.UserDto
import id.nerp.shared.dto.UserProfileDto
import id.nerp.ui.components.NerpIcon
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable

const val DESKTOP_APP_VERSION = "0.2.0"

enum class AdminTab(val label: String, val icon: NerpIcon, val requiredPermission: Permission?) {
    Branches("Cabang", NerpIcon.Cabang, Permission.ADMIN_BRANCH_VIEW),
    Users("Pengguna", NerpIcon.User, Permission.ADMIN_USER_VIEW),
    Roles("Role & Hak Akses", NerpIcon.Pengaturan, Permission.ADMIN_ROLE_VIEW),
    AuditLogs("Audit Log", NerpIcon.Audit, Permission.ADMIN_AUDIT_VIEW),
    SystemHealth("Kesehatan & Sinkronisasi", NerpIcon.Sinkron, null),
}

enum class SidebarModule(
    val label: String,
    val icon: NerpIcon,
    val requiredPermission: Permission?,
    val readyInCurrentPhase: Boolean,
) {
    Dashboard("Dashboard Eksekutif", NerpIcon.Dashboard, Permission.DASHBOARD_EXECUTIVE_VIEW, false),
    MasterData("Master Data", NerpIcon.Produk, Permission.MASTER_PRODUCT_VIEW, false),
    Purchasing("Pembelian", NerpIcon.Pembelian, Permission.PURCHASING_ORDER_VIEW, false),
    Inventory("Persediaan", NerpIcon.Stok, Permission.INVENTORY_STOCK_VIEW, false),
    Sales("Penjualan", NerpIcon.Penjualan, Permission.SALES_ORDER_VIEW, false),
    Receivable("Piutang (AR)", NerpIcon.Piutang, Permission.AR_RECEIVABLE_VIEW, false),
    Payable("Hutang (AP)", NerpIcon.Hutang, Permission.AP_PAYABLE_VIEW, false),
    Finance("Keuangan & Akuntansi", NerpIcon.Kas, Permission.FINANCE_JOURNAL_VIEW, false),
    Kpi("KPI & Target", NerpIcon.Target, Permission.KPI_SALES_VIEW, false),
    Reporting("Laporan & BI", NerpIcon.Laporan, Permission.REPORT_VIEW, false),
    SystemAdmin("Administrasi Sistem", NerpIcon.Pengaturan, null, true),
}

data class SplashState(
    val progress: Float = 0.2f,
    val status: String = "Memeriksa koneksi & kompatibilitas server...",
    val error: String? = null,
    val compatibility: CompatibilityResponse? = null,
)

data class LoginState(
    val username: String = "",
    val password: String = "",
    val loading: Boolean = false,
    val error: String? = null,
    val serverOnline: Boolean = true,
)

data class WorkspaceState(
    val user: UserProfileDto,
    val activeBranchId: String?,
    val activeModule: SidebarModule = SidebarModule.SystemAdmin,
    val activeAdminTab: AdminTab = AdminTab.Branches,
    val sidebarCollapsed: Boolean = false,
    val darkTheme: Boolean = false,
    val online: Boolean = true,
    val pendingSyncCount: Long = 0L,
    val globalSearchQuery: String = "",
    val loadingData: Boolean = false,
    val blockingOverlayMessage: String? = null,
    val errorMessage: String? = null,
    val health: HealthResponse? = null,
    val branches: List<BranchDto> = emptyList(),
    val branchesTotal: Long = 0L,
    val branchesPage: Int = 1,
    val branchesTotalPages: Int = 1,
    val users: List<UserDto> = emptyList(),
    val usersTotal: Long = 0L,
    val roles: List<RoleDto> = emptyList(),
    val auditLogs: List<AuditLogDto> = emptyList(),
    val auditTotal: Long = 0L,
    val showCreateBranchDialog: Boolean = false,
)

class RootComponent(
    componentContext: ComponentContext,
    private val apiClient: NerpApiClient,
    private val cacheStore: LocalCacheStore,
) : ComponentContext by componentContext {

    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val navigation = StackNavigation<Config>()

    val stack: Value<ChildStack<Config, Child>> = childStack(
        source = navigation,
        serializer = Config.serializer(),
        initialConfiguration = Config.Splash,
        handleBackButton = false,
        childFactory = ::createChild,
    )

    private val _darkTheme = MutableStateFlow(cacheStore.isDarkThemePreferred())
    val darkTheme: StateFlow<Boolean> = _darkTheme.asStateFlow()

    private val _splashState = MutableStateFlow(SplashState())
    val splashState: StateFlow<SplashState> = _splashState.asStateFlow()

    private val _loginState = MutableStateFlow(LoginState())
    val loginState: StateFlow<LoginState> = _loginState.asStateFlow()

    private val _workspaceState = MutableStateFlow<WorkspaceState?>(null)
    val workspaceState: StateFlow<WorkspaceState?> = _workspaceState.asStateFlow()

    init {
        runStartupChecks()
    }

    fun runStartupChecks() {
        scope.launch {
            _splashState.value = SplashState(progress = 0.25f, status = "Memuat cache lokal SQLite...")
            val pending = cacheStore.countPendingSync()
            _splashState.value = SplashState(progress = 0.55f, status = "Memeriksa kompatibilitas API & database...")

            runCatching {
                val compat = apiClient.checkCompatibility(DESKTOP_APP_VERSION)
                if (!compat.compatible) {
                    _splashState.value = SplashState(
                        progress = 1f,
                        status = compat.message,
                        error = compat.message,
                        compatibility = compat,
                    )
                    return@launch
                }
                _splashState.value = SplashState(progress = 1f, status = "Siap digunakan ($pending pending sync)")
                _loginState.update { it.copy(serverOnline = true) }
                navigation.replaceAll(Config.Login)
            }.onFailure { err ->
                _loginState.update {
                    it.copy(
                        serverOnline = false,
                        error = "Server belum terjangkau (${err.message ?: "offline"}). Periksa koneksi atau mulai nerp-server.",
                    )
                }
                navigation.replaceAll(Config.Login)
            }
        }
    }

    fun toggleDarkTheme() {
        val next = !_darkTheme.value
        _darkTheme.value = next
        cacheStore.setDarkThemePreferred(next)
        _workspaceState.update { it?.copy(darkTheme = next) }
    }

    fun updateLoginUsername(value: String) = _loginState.update { it.copy(username = value, error = null) }
    fun updateLoginPassword(value: String) = _loginState.update { it.copy(password = value, error = null) }

    fun submitLogin() {
        val current = _loginState.value
        if (current.loading) return
        scope.launch {
            _loginState.update { it.copy(loading = true, error = null) }
            runCatching {
                val fp = HardwareFingerprintProvider.currentFingerprint()
                val res = apiClient.login(
                    LoginRequest(
                        username = current.username.trim(),
                        password = current.password,
                        deviceFingerprint = fp,
                        deviceName = "${System.getProperty("os.name")} Desktop",
                        clientVersion = DESKTOP_APP_VERSION,
                    ),
                )
                val pending = cacheStore.countPendingSync()
                _workspaceState.value = WorkspaceState(
                    user = res.user,
                    activeBranchId = res.user.defaultBranchId,
                    darkTheme = _darkTheme.value,
                    online = true,
                    pendingSyncCount = pending,
                )
                _loginState.value = LoginState()
                navigation.replaceAll(Config.Workspace)
                refreshActiveAdminTab()
            }.onFailure { err ->
                _loginState.update {
                    it.copy(
                        loading = false,
                        error = err.message ?: "Gagal login ke server.",
                    )
                }
            }
        }
    }

    fun selectModule(module: SidebarModule) {
        _workspaceState.update { it?.copy(activeModule = module, errorMessage = null) }
    }

    fun selectAdminTab(tab: AdminTab) {
        _workspaceState.update { it?.copy(activeAdminTab = tab, errorMessage = null) }
        refreshActiveAdminTab()
    }

    fun selectBranch(branchId: String) {
        _workspaceState.update { it?.copy(activeBranchId = branchId) }
    }

    fun toggleSidebar() {
        _workspaceState.update { it?.copy(sidebarCollapsed = !it.sidebarCollapsed) }
    }

    fun updateSearchQuery(q: String) {
        _workspaceState.update { it?.copy(globalSearchQuery = q) }
    }

    fun setCreateBranchDialog(visible: Boolean) {
        _workspaceState.update { it?.copy(showCreateBranchDialog = visible) }
    }

    fun createBranch(code: String, name: String, address: String, phone: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan cabang baru...", errorMessage = null) }
            runCatching {
                apiClient.createBranch(
                    CreateBranchRequest(
                        code = code,
                        name = name,
                        address = address.ifBlank { null },
                        phone = phone.ifBlank { null },
                    ),
                )
                _workspaceState.update { it?.copy(showCreateBranchDialog = false, blockingOverlayMessage = null) }
                refreshActiveAdminTab()
            }.onFailure { err ->
                _workspaceState.update {
                    it?.copy(
                        blockingOverlayMessage = null,
                        errorMessage = err.message ?: "Gagal membuat cabang.",
                    )
                }
            }
        }
    }

    fun refreshActiveAdminTab(page: Int = 1) {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                when (state.activeAdminTab) {
                    AdminTab.Branches -> {
                        val resp = apiClient.listBranches(page = page, query = state.globalSearchQuery)
                        val items = resp.data.orEmpty()
                        if (page == 1 && state.globalSearchQuery.isBlank()) {
                            cacheStore.saveBranches(items)
                        }
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                branches = items,
                                branchesPage = resp.meta?.page ?: page,
                                branchesTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                branchesTotalPages = resp.meta?.totalPages ?: 1,
                            )
                        }
                    }

                    AdminTab.Users -> {
                        val resp = apiClient.listUsers(page = page, query = state.globalSearchQuery)
                        val items = resp.data.orEmpty()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                users = items,
                                usersTotal = resp.meta?.totalItems ?: items.size.toLong(),
                            )
                        }
                    }

                    AdminTab.Roles -> {
                        val roles = apiClient.listRoles()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, roles = roles) }
                    }

                    AdminTab.AuditLogs -> {
                        val resp = apiClient.listAuditLogs(page = page)
                        val items = resp.data.orEmpty()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                auditLogs = items,
                                auditTotal = resp.meta?.totalItems ?: items.size.toLong(),
                            )
                        }
                    }

                    AdminTab.SystemHealth -> {
                        val h = apiClient.health()
                        val pending = cacheStore.countPendingSync()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                health = h,
                                pendingSyncCount = pending,
                            )
                        }
                    }
                }
            }.onFailure { err ->
                // Controlled offline fallback ONLY for read-only cached branches
                val cachedBranches = if (state.activeAdminTab == AdminTab.Branches) cacheStore.getCachedBranches() else null
                _workspaceState.update {
                    it?.copy(
                        online = false,
                        loadingData = false,
                        branches = cachedBranches ?: it.branches,
                        errorMessage = "Gagal memuat dari server: ${err.message ?: "Offline"}" +
                            if (!cachedBranches.isNullOrEmpty()) " (menampilkan ${cachedBranches.size} cabang dari cache lokal SQLite)" else "",
                    )
                }
            }
        }
    }

    fun logout() {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menutup sesi aman...") }
            apiClient.logout()
            _workspaceState.value = null
            navigation.replaceAll(Config.Login)
        }
    }

    private fun createChild(config: Config, ctx: ComponentContext): Child = when (config) {
        Config.Splash -> Child.Splash
        Config.Login -> Child.Login
        Config.Workspace -> Child.Workspace
    }

    @Serializable
    sealed interface Config {
        @Serializable
        data object Splash : Config

        @Serializable
        data object Login : Config

        @Serializable
        data object Workspace : Config
    }

    sealed interface Child {
        data object Splash : Child
        data object Login : Child
        data object Workspace : Child
    }
}
