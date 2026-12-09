package id.nerp.desktop.application

import com.arkivanov.decompose.ComponentContext
import com.arkivanov.decompose.router.stack.ChildStack
import com.arkivanov.decompose.router.stack.StackNavigation
import com.arkivanov.decompose.router.stack.childStack
import com.arkivanov.decompose.router.stack.replaceAll
import com.arkivanov.decompose.value.Value
import id.nerp.desktop.infrastructure.ApiClientException
import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.desktop.infrastructure.NerpApiClient
import id.nerp.license.HardwareFingerprintProvider
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.AccountingPeriodDto
import id.nerp.shared.dto.ActivateLicenseRequest
import id.nerp.shared.dto.ActiveLicenseSummaryDto
import id.nerp.shared.dto.ActiveSessionDto
import id.nerp.shared.dto.AgingReportDto
import id.nerp.shared.dto.ApLedgerDto
import id.nerp.shared.dto.ArLedgerDto
import id.nerp.shared.dto.AttendanceDto
import id.nerp.shared.dto.AttendanceStatus
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BalanceSheetReportDto
import id.nerp.shared.dto.BankReconciliationDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CashBankAccountType
import id.nerp.shared.dto.CashBankTransactionDto
import id.nerp.shared.dto.CashBankTxType
import id.nerp.shared.dto.CashFlowCategory
import id.nerp.shared.dto.CashFlowStatementDto
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CloseAccountingPeriodRequest
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.ConflictResolutionAction
import id.nerp.shared.dto.CreateAccountingPeriodRequest
import id.nerp.shared.dto.CreateBankReconciliationRequest
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCashBankTxRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateChartOfAccountRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDepartmentRequest
import id.nerp.shared.dto.CreateDistributionRouteRequest
import id.nerp.shared.dto.CreateDivisionRequest
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateJournalEntryRequest
import id.nerp.shared.dto.CreateLeaveRequest
import id.nerp.shared.dto.CreatePaymentMethodRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreatePerformanceReviewRequest
import id.nerp.shared.dto.CreatePositionRequest
import id.nerp.shared.dto.CreateProductPriceRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePromoGroupRequest
import id.nerp.shared.dto.CreateSalesTargetRequest
import id.nerp.shared.dto.CreateSalesVisitLogRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateScheduledReportRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateTaxInvoiceRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.DashboardGranularity
import id.nerp.shared.dto.DepartmentDto
import id.nerp.shared.dto.DistributionRouteDto
import id.nerp.shared.dto.DivisionDto
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.EmploymentStatus
import id.nerp.shared.dto.ExecutiveDashboardDto
import id.nerp.shared.dto.GeneralLedgerReportDto
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.InventoryValuationSummaryDto
import id.nerp.shared.dto.JournalEntryDto
import id.nerp.shared.dto.JournalLineRequest
import id.nerp.shared.dto.LeaveRequestDto
import id.nerp.shared.dto.LeaveType
import id.nerp.shared.dto.LoginHistoryDto
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.NotificationItemDto
import id.nerp.shared.dto.OfflineSyncEventDto
import id.nerp.shared.dto.OrgBranchNodeDto
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.PaymentMethodType
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PerformanceReviewDto
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductPriceDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.ProfitAndLossReportDto
import id.nerp.shared.dto.PromoGroupDto
import id.nerp.shared.dto.PromoType
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.RecordAttendanceRequest
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.ReportType
import id.nerp.shared.dto.ReverseJournalRequest
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.SalesKpiDashboardDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesmanDto
import id.nerp.shared.dto.ScheduledReportDto
import id.nerp.shared.dto.StockBatchDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SystemConfigDto
import id.nerp.shared.dto.TabularReportDto
import id.nerp.shared.dto.TaxInvoiceDto
import id.nerp.shared.dto.TaxInvoiceType
import id.nerp.shared.dto.TaxSummaryReportDto
import id.nerp.shared.dto.TrialBalanceReportDto
import id.nerp.shared.dto.UnreconciledBankLineDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.UpdateEmployeeRequest
import id.nerp.shared.dto.UpdateProductRequest
import id.nerp.shared.dto.UserDto
import id.nerp.shared.dto.UserProfileDto
import id.nerp.shared.dto.WarehouseDto
import id.nerp.shared.dto.WarehouseType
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
import java.io.File
import java.time.LocalDate
import java.util.UUID

const val DESKTOP_APP_VERSION = "1.0.0"

enum class AdminTab(val label: String, val icon: NerpIcon, val requiredPermission: Permission?) {
    Branches("Cabang", NerpIcon.Cabang, Permission.ADMIN_BRANCH_VIEW),
    Users("Pengguna", NerpIcon.User, Permission.ADMIN_USER_VIEW),
    Roles("Role & Hak Akses", NerpIcon.Pengaturan, Permission.ADMIN_ROLE_VIEW),
    AuditLogs("Audit Log", NerpIcon.Audit, Permission.ADMIN_AUDIT_VIEW),
    BackupSync("Backup & Sinkronisasi", NerpIcon.Sinkron, Permission.ADMIN_SYSTEM_CONFIG),
    SecurityConfig("Konfigurasi, Lisensi & Sesi", NerpIcon.Lisensi, Permission.ADMIN_SYSTEM_CONFIG),
    SystemHealth("Kesehatan Server", NerpIcon.Sukses, null),
}

enum class HrmTab(val label: String, val icon: NerpIcon) {
    Employees("Karyawan & Organisasi", NerpIcon.User),
    Positions("Jabatan", NerpIcon.Divisi),
    AttendanceLeave("Kehadiran & Cuti", NerpIcon.Audit),
    Reviews("Penilaian Kinerja", NerpIcon.Target),
    Payroll("Payroll & Jurnal", NerpIcon.Kas),
}

enum class MasterTab(val label: String, val icon: NerpIcon, val requiredPermission: Permission?) {
    Products("Produk & 3-Satuan", NerpIcon.Produk, Permission.MASTER_PRODUCT_VIEW),
    Customers("Pelanggan", NerpIcon.Pelanggan, Permission.MASTER_CUSTOMER_VIEW),
    Suppliers("Supplier", NerpIcon.Supplier, Permission.MASTER_SUPPLIER_VIEW),
    Warehouses("Gudang", NerpIcon.Gudang, Permission.ADMIN_BRANCH_VIEW),
    OrgAndRoutes("Organisasi, Salesman & Rute", NerpIcon.Rute, Permission.MASTER_CUSTOMER_VIEW),
    PromoAndPayment("Promo & Bayar", NerpIcon.Promo, Permission.MASTER_PRODUCT_VIEW),
    ChartOfAccounts("Chart of Accounts", NerpIcon.Coa, Permission.MASTER_COA_VIEW),
}

enum class FinanceTab(val label: String, val icon: NerpIcon) {
    Journals("Jurnal & Reversal", NerpIcon.Coa),
    GeneralLedger("Buku Besar (GL)", NerpIcon.Audit),
    CashBank("Kas & Bank", NerpIcon.Kas),
    Reports("Laporan Keuangan", NerpIcon.Laporan),
    Tax("Pajak PPN", NerpIcon.Pengaturan),
    Periods("Periode & Closing", NerpIcon.Simpan),
}

enum class SidebarModule(
    val label: String,
    val icon: NerpIcon,
    val requiredPermissionsAny: List<Permission>,
) {
    Dashboard("Dashboard Eksekutif", NerpIcon.Dashboard, listOf(Permission.DASHBOARD_EXECUTIVE_VIEW)),
    MasterData(
        "Master Data",
        NerpIcon.Produk,
        listOf(
            Permission.MASTER_PRODUCT_VIEW,
            Permission.MASTER_CUSTOMER_VIEW,
            Permission.MASTER_SUPPLIER_VIEW,
            Permission.MASTER_COA_VIEW,
            Permission.ADMIN_BRANCH_VIEW,
        ),
    ),
    Purchasing("Pembelian", NerpIcon.Pembelian, listOf(Permission.PURCHASING_ORDER_VIEW)),
    Inventory("Persediaan", NerpIcon.Stok, listOf(Permission.INVENTORY_STOCK_VIEW)),
    Sales("Penjualan", NerpIcon.Penjualan, listOf(Permission.SALES_ORDER_VIEW)),
    Receivable("Piutang (AR)", NerpIcon.Piutang, listOf(Permission.AR_RECEIVABLE_VIEW)),
    Payable("Hutang (AP)", NerpIcon.Hutang, listOf(Permission.AP_PAYABLE_VIEW)),
    Finance("Keuangan & Akuntansi", NerpIcon.Kas, listOf(Permission.FINANCE_JOURNAL_VIEW)),
    Kpi("KPI & Target", NerpIcon.Target, listOf(Permission.KPI_SALES_VIEW)),
    Hrm("SDM & Payroll", NerpIcon.User, listOf(Permission.HRM_EMPLOYEE_VIEW)),
    Reporting("Laporan & BI", NerpIcon.Laporan, listOf(Permission.REPORT_VIEW)),
    SystemAdmin("Administrasi Sistem", NerpIcon.Pengaturan, emptyList()),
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
    val activeModule: SidebarModule = SidebarModule.Dashboard,
    val activeAdminTab: AdminTab = AdminTab.Branches,
    val activeMasterTab: MasterTab = MasterTab.Products,
    val activeFinanceTab: FinanceTab = FinanceTab.Journals,
    val activeHrmTab: HrmTab = HrmTab.Employees,
    val sidebarCollapsed: Boolean = false,
    val darkTheme: Boolean = false,
    val online: Boolean = true,
    val pendingSyncCount: Long = 0L,
    val globalSearchQuery: String = "",
    val loadingData: Boolean = false,
    val blockingOverlayMessage: String? = null,
    val errorMessage: String? = null,
    // Admin data
    val health: HealthResponse? = null,
    val branches: List<BranchDto> = emptyList(),
    val branchesTotal: Long = 0L,
    val branchesPage: Int = 1,
    val branchesTotalPages: Int = 1,
    val users: List<UserDto> = emptyList(),
    val usersTotal: Long = 0L,
    val usersPage: Int = 1,
    val usersTotalPages: Int = 1,
    val roles: List<RoleDto> = emptyList(),
    val auditLogs: List<AuditLogDto> = emptyList(),
    val auditTotal: Long = 0L,
    val auditPage: Int = 1,
    val auditTotalPages: Int = 1,
    val showCreateBranchDialog: Boolean = false,
    // Master Data (Phase 3)
    val products: List<ProductDto> = emptyList(),
    val productsTotal: Long = 0L,
    val productsPage: Int = 1,
    val productsTotalPages: Int = 1,
    val categories: List<CategoryDto> = emptyList(),
    val brands: List<BrandDto> = emptyList(),
    val uoms: List<UomDto> = emptyList(),
    val customerGroups: List<CustomerGroupDto> = emptyList(),
    val customers: List<CustomerDto> = emptyList(),
    val customersTotal: Long = 0L,
    val customersPage: Int = 1,
    val customersTotalPages: Int = 1,
    val suppliers: List<SupplierDto> = emptyList(),
    val suppliersTotal: Long = 0L,
    val suppliersPage: Int = 1,
    val suppliersTotalPages: Int = 1,
    val warehouses: List<WarehouseDto> = emptyList(),
    val warehousesTotal: Long = 0L,
    val warehousesPage: Int = 1,
    val warehousesTotalPages: Int = 1,
    val divisions: List<DivisionDto> = emptyList(),
    val salesmen: List<SalesmanDto> = emptyList(),
    val routes: List<DistributionRouteDto> = emptyList(),
    val promoGroups: List<PromoGroupDto> = emptyList(),
    val paymentMethods: List<PaymentMethodDto> = emptyList(),
    val chartOfAccounts: List<ChartOfAccountDto> = emptyList(),
    val activeMasterModal: String? = null,
    // Operational Data (Phase 4)
    val stockBatches: List<StockBatchDto> = emptyList(),
    val inventorySummary: InventoryValuationSummaryDto? = null,
    val purchaseOrders: List<PurchaseOrderDto> = emptyList(),
    val salesOrders: List<SalesOrderDto> = emptyList(),
    val arLedgers: List<ArLedgerDto> = emptyList(),
    val arAging: AgingReportDto? = null,
    val apLedgers: List<ApLedgerDto> = emptyList(),
    val apAging: AgingReportDto? = null,
    // Finance & Accounting Data (Phase 5)
    val journals: List<JournalEntryDto> = emptyList(),
    val cashBankAccounts: List<CashBankAccountDto> = emptyList(),
    val cashBankTransactions: List<CashBankTransactionDto> = emptyList(),
    val trialBalance: TrialBalanceReportDto? = null,
    val balanceSheet: BalanceSheetReportDto? = null,
    val profitAndLoss: ProfitAndLossReportDto? = null,
    val cashFlowStatement: CashFlowStatementDto? = null,
    val taxInvoices: List<TaxInvoiceDto> = emptyList(),
    val taxSummary: TaxSummaryReportDto? = null,
    val accountingPeriods: List<AccountingPeriodDto> = emptyList(),
    val showManualJournalDialog: Boolean = false,
    // Analytics, KPI & BI Reporting Data (Phase 6)
    val dashboardGranularity: DashboardGranularity = DashboardGranularity.MONTHLY,
    val executiveDashboard: ExecutiveDashboardDto? = null,
    val salesKpiDashboard: SalesKpiDashboardDto? = null,
    val selectedReportType: ReportType = ReportType.SALES_REPORT,
    val activeTabularReport: TabularReportDto? = null,
    val scheduledReports: List<ScheduledReportDto> = emptyList(),
    val exportStatusMessage: String? = null,
    // HRM & Enterprise Hardening Data (Phase 7)
    val hrmPositions: List<PositionDto> = emptyList(),
    val hrmEmployees: List<EmployeeDto> = emptyList(),
    val hrmOrgStructure: List<OrgBranchNodeDto> = emptyList(),
    val hrmAttendances: List<AttendanceDto> = emptyList(),
    val hrmLeaves: List<LeaveRequestDto> = emptyList(),
    val hrmReviews: List<PerformanceReviewDto> = emptyList(),
    val hrmPayrolls: List<PayrollRunDto> = emptyList(),
    val showCreateEmployeeDialog: Boolean = false,
    val backupRecords: List<BackupRecordDto> = emptyList(),
    val backupStatusMessage: String? = null,
    val syncEvents: List<OfflineSyncEventDto> = emptyList(),
    val systemConfigs: List<SystemConfigDto> = emptyList(),
    val activeSessions: List<ActiveSessionDto> = emptyList(),
    val loginHistories: List<LoginHistoryDto> = emptyList(),
    val notifications: List<NotificationItemDto> = emptyList(),
    val activeLicense: ActiveLicenseSummaryDto? = null,
    val localHardwareFingerprint: String = HardwareFingerprintProvider.currentFingerprint(),
    val licenseStatusMessage: String? = null,
    // Wave 3 Extended UI State (Admin, Master, Finance, HRM, KPI/BI)
    val showCreateUserDialog: Boolean = false,
    val departments: List<DepartmentDto> = emptyList(),
    val editingProduct: ProductDto? = null,
    val pricingProduct: ProductDto? = null,
    val selectedProductPrices: List<ProductPriceDto> = emptyList(),
    val selectedJournalDetail: JournalEntryDto? = null,
    val generalLedgerReport: GeneralLedgerReportDto? = null,
    val selectedGlCoaId: String? = null,
    val reconciliations: List<BankReconciliationDto> = emptyList(),
    val unreconciledBankLines: List<UnreconciledBankLineDto> = emptyList(),
    val activeFinanceModal: String? = null,
    val activeHrmModal: String? = null,
    val editingEmployee: EmployeeDto? = null,
    val activeKpiModal: String? = null,
    val showCreateScheduleDialog: Boolean = false,
    val scheduleStatusMessage: String? = null,
) {
    /** Mengembalikan cabang terpilih di TopBar, atau cabang pertama yang dimiliki user bila mode Semua Cabang aktif. */
    fun effectiveBranchId(): String = activeBranchId ?: user.branches.firstOrNull()?.id.orEmpty()
}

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
                fun hasPerm(p: Permission): Boolean = res.user.isSuperAdmin || p.code in res.user.permissions
                val initialModule = SidebarModule.entries.firstOrNull { mod ->
                    mod.requiredPermissionsAny.isEmpty() || mod.requiredPermissionsAny.any(::hasPerm)
                } ?: SidebarModule.SystemAdmin
                val initialAdminTab = AdminTab.entries.firstOrNull {
                    it.requiredPermission == null || hasPerm(it.requiredPermission)
                } ?: AdminTab.SystemHealth
                val initialMasterTab = MasterTab.entries.firstOrNull {
                    it.requiredPermission == null || hasPerm(it.requiredPermission)
                } ?: MasterTab.Products

                _workspaceState.value = WorkspaceState(
                    user = res.user,
                    activeBranchId = res.user.defaultBranchId,
                    activeModule = initialModule,
                    activeAdminTab = initialAdminTab,
                    activeMasterTab = initialMasterTab,
                    darkTheme = _darkTheme.value,
                    online = true,
                    pendingSyncCount = pending,
                )
                _loginState.value = LoginState()
                navigation.replaceAll(Config.Workspace)
                refreshActiveScreen()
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

    private fun isNetworkOffline(err: Throwable): Boolean = err !is ApiClientException

    fun selectModule(module: SidebarModule) {
        _workspaceState.update { st ->
            if (st == null) return@update null
            val hasPerm: (Permission) -> Boolean = { st.user.isSuperAdmin || it.code in st.user.permissions }
            val nextAdminTab = if (module == SidebarModule.SystemAdmin && st.activeAdminTab.requiredPermission != null && !hasPerm(st.activeAdminTab.requiredPermission)) {
                AdminTab.entries.firstOrNull { it.requiredPermission == null || hasPerm(it.requiredPermission) } ?: AdminTab.SystemHealth
            } else st.activeAdminTab
            val nextMasterTab = if (module == SidebarModule.MasterData && st.activeMasterTab.requiredPermission != null && !hasPerm(st.activeMasterTab.requiredPermission)) {
                MasterTab.entries.firstOrNull { it.requiredPermission == null || hasPerm(it.requiredPermission) } ?: MasterTab.Products
            } else st.activeMasterTab

            st.copy(
                activeModule = module,
                activeAdminTab = nextAdminTab,
                activeMasterTab = nextMasterTab,
                globalSearchQuery = "",
                errorMessage = null,
            )
        }
        refreshActiveScreen()
    }

    fun selectAdminTab(tab: AdminTab) {
        _workspaceState.update { it?.copy(activeAdminTab = tab, globalSearchQuery = "", errorMessage = null) }
        refreshActiveAdminTab()
    }

    fun selectMasterTab(tab: MasterTab) {
        _workspaceState.update { it?.copy(activeMasterTab = tab, globalSearchQuery = "", errorMessage = null) }
        refreshActiveMasterTab()
    }

    fun selectFinanceTab(tab: FinanceTab) {
        _workspaceState.update { it?.copy(activeFinanceTab = tab, globalSearchQuery = "", errorMessage = null) }
        refreshFinanceTab()
    }

    fun setShowManualJournalDialog(visible: Boolean) {
        _workspaceState.update { it?.copy(showManualJournalDialog = visible, errorMessage = null) }
        if (visible && _workspaceState.value?.chartOfAccounts.isNullOrEmpty()) {
            scope.launch {
                runCatching { apiClient.listChartOfAccounts() }
                    .onSuccess { coas -> _workspaceState.update { it?.copy(chartOfAccounts = coas) } }
            }
        }
    }

    fun selectBranch(branchId: String?) {
        _workspaceState.update { it?.copy(activeBranchId = branchId) }
        refreshActiveScreen()
    }

    fun selectDashboardGranularity(granularity: DashboardGranularity) {
        _workspaceState.update { it?.copy(dashboardGranularity = granularity) }
        refreshExecutiveDashboard()
    }

    fun selectReportType(reportType: ReportType) {
        _workspaceState.update { it?.copy(selectedReportType = reportType, exportStatusMessage = null) }
        refreshReportingBi()
    }

    fun toggleSidebar() {
        _workspaceState.update { it?.copy(sidebarCollapsed = !it.sidebarCollapsed) }
    }

    fun updateSearchQuery(q: String) {
        _workspaceState.update { it?.copy(globalSearchQuery = q) }
    }

    fun clearSearchAndRefresh() {
        _workspaceState.update { it?.copy(globalSearchQuery = "") }
        refreshActiveScreen()
    }

    fun setCreateBranchDialog(visible: Boolean) {
        _workspaceState.update { it?.copy(showCreateBranchDialog = visible, errorMessage = null) }
    }

    fun setActiveMasterModal(modal: String?) {
        _workspaceState.update { it?.copy(activeMasterModal = modal, errorMessage = null) }
    }

    fun refreshActiveScreen(page: Int = 1) {
        val state = _workspaceState.value ?: return
        when (state.activeModule) {
            SidebarModule.Dashboard -> refreshExecutiveDashboard()
            SidebarModule.SystemAdmin -> refreshActiveAdminTab(page)
            SidebarModule.MasterData -> refreshActiveMasterTab(page)
            SidebarModule.Finance -> refreshFinanceTab()
            SidebarModule.Kpi -> refreshSalesKpi()
            SidebarModule.Hrm -> refreshHrmTab()
            SidebarModule.Reporting -> refreshReportingBi()
            SidebarModule.Purchasing,
            SidebarModule.Inventory,
            SidebarModule.Sales,
            SidebarModule.Receivable,
            SidebarModule.Payable,
            -> refreshOperationalModule(state.activeModule)
        }
    }

    fun refreshExecutiveDashboard() {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                val dash = apiClient.getExecutiveDashboard(
                    granularity = state.dashboardGranularity,
                    branchId = state.activeBranchId,
                )
                _workspaceState.update { it?.copy(online = true, loadingData = false, executiveDashboard = dash) }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(online = !isNetworkOffline(err), loadingData = false, errorMessage = err.message ?: "Gagal memuat Dashboard Eksekutif.") }
            }
        }
    }

    fun refreshSalesKpi() {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                val kpi = apiClient.getSalesKpiDashboard(branchId = state.activeBranchId)
                val salesmen = runCatching { apiClient.listSalesmen().data.orEmpty() }.getOrDefault(state.salesmen)
                val customers = runCatching { apiClient.listCustomers(size = 200).data.orEmpty() }.getOrDefault(state.customers)
                _workspaceState.update {
                    it?.copy(online = true, loadingData = false, salesKpiDashboard = kpi, salesmen = salesmen, customers = customers)
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(online = !isNetworkOffline(err), loadingData = false, errorMessage = err.message ?: "Gagal memuat Sales KPI.") }
            }
        }
    }

    fun refreshReportingBi() {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                val report = apiClient.generateBiReport(
                    reportType = state.selectedReportType,
                    branchId = state.activeBranchId,
                    search = state.globalSearchQuery,
                )
                val schedules = runCatching { apiClient.listScheduledReports() }.getOrDefault(emptyList())
                _workspaceState.update {
                    it?.copy(online = true, loadingData = false, activeTabularReport = report, scheduledReports = schedules)
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(online = !isNetworkOffline(err), loadingData = false, errorMessage = err.message ?: "Gagal memuat laporan BI.") }
            }
        }
    }

    fun exportCurrentReport(format: ReportExportFormat) {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update {
                it?.copy(blockingOverlayMessage = "Mengekspor ${state.selectedReportType.title} ke ${format.name}...", errorMessage = null)
            }
            runCatching {
                val bytes = apiClient.exportBiReportBytes(
                    reportType = state.selectedReportType,
                    format = format,
                    branchId = state.activeBranchId,
                    search = state.globalSearchQuery,
                )
                val ext = if (format == ReportExportFormat.EXCEL) "xlsx" else "pdf"
                val exportDir = File(System.getProperty("user.home"), "NERP-Exports").apply { mkdirs() }
                val outFile = File(exportDir, "NERP_${state.selectedReportType.name}_${LocalDate.now()}.$ext")
                outFile.writeBytes(bytes)
                _workspaceState.update {
                    it?.copy(
                        blockingOverlayMessage = null,
                        exportStatusMessage = "Berhasil disimpan ke ${outFile.absolutePath} (${bytes.size} bytes)",
                    )
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mengekspor laporan.") }
            }
        }
    }

    fun refreshFinanceTab() {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                val coas = if (state.chartOfAccounts.isEmpty()) {
                    runCatching { apiClient.listChartOfAccounts() }.getOrDefault(emptyList())
                } else {
                    state.chartOfAccounts
                }
                when (state.activeFinanceTab) {
                    FinanceTab.Journals -> {
                        val journals = apiClient.listJournals()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, journals = journals, chartOfAccounts = coas) }
                    }
                    FinanceTab.GeneralLedger -> {
                        val postableCoas = coas.filter { it.isPostable }
                        val targetCoaId = state.selectedGlCoaId?.takeIf { id -> postableCoas.any { it.id == id } }
                            ?: postableCoas.firstOrNull()?.id
                        val gl = if (targetCoaId != null) {
                            apiClient.getGeneralLedger(coaId = targetCoaId, branchId = state.activeBranchId)
                        } else {
                            null
                        }
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                chartOfAccounts = coas,
                                selectedGlCoaId = targetCoaId,
                                generalLedgerReport = gl,
                            )
                        }
                    }
                    FinanceTab.CashBank -> {
                        val accounts = apiClient.listCashBankAccounts()
                        val txs = apiClient.listCashBankTransactions()
                        val recons = runCatching { apiClient.listReconciliations() }.getOrDefault(emptyList())
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                chartOfAccounts = coas,
                                cashBankAccounts = accounts,
                                cashBankTransactions = txs,
                                reconciliations = recons,
                            )
                        }
                    }
                    FinanceTab.Reports -> {
                        val tb = apiClient.getTrialBalance()
                        val bs = apiClient.getBalanceSheet()
                        val pl = apiClient.getProfitAndLoss()
                        val cf = apiClient.getCashFlowStatement()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                trialBalance = tb,
                                balanceSheet = bs,
                                profitAndLoss = pl,
                                cashFlowStatement = cf,
                            )
                        }
                    }
                    FinanceTab.Tax -> {
                        val invoices = apiClient.listTaxInvoices()
                        val summary = apiClient.getTaxSummary()
                        _workspaceState.update {
                            it?.copy(online = true, loadingData = false, taxInvoices = invoices, taxSummary = summary)
                        }
                    }
                    FinanceTab.Periods -> {
                        val periods = apiClient.listAccountingPeriods()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, accountingPeriods = periods) }
                    }
                }
            }.onFailure { err ->
                _workspaceState.update {
                    it?.copy(online = !isNetworkOffline(err), loadingData = false, errorMessage = err.message ?: "Gagal memuat data keuangan.")
                }
            }
        }
    }

    fun createManualJournal(date: String, description: String, debitCoaId: String, creditCoaId: String, amount: String) {
        val branchId = _workspaceState.value?.activeBranchId
            ?: _workspaceState.value?.user?.branches?.firstOrNull()?.id
            ?: return
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memposting jurnal umum double-entry...", errorMessage = null) }
            runCatching {
                val money = Money.of(amount)
                apiClient.createJournal(
                    CreateJournalEntryRequest(
                        branchId = branchId,
                        entryDate = date,
                        description = description,
                        lines = listOf(
                            JournalLineRequest(coaId = debitCoaId, debit = money),
                            JournalLineRequest(coaId = creditCoaId, credit = money),
                        ),
                    ),
                )
                _workspaceState.update { it?.copy(showManualJournalDialog = false, blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal memposting jurnal.") }
            }
        }
    }

    fun reverseJournal(journalId: String, reason: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Membuat jurnal pembalik (Reversing Journal)...", errorMessage = null) }
            runCatching {
                apiClient.reverseJournal(journalId, ReverseJournalRequest(LocalDate.now().toString(), reason))
                _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membalik jurnal.") }
            }
        }
    }

    fun closeAccountingPeriod(periodCode: String) {
        val branchId = _workspaceState.value?.activeBranchId
            ?: _workspaceState.value?.user?.branches?.firstOrNull()?.id
            ?: return
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menutup periode akuntansi $periodCode...", errorMessage = null) }
            runCatching {
                apiClient.closeAccountingPeriod(periodCode, CloseAccountingPeriodRequest(branchId = branchId, generateClosingJournal = true))
                _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menutup periode.") }
            }
        }
    }

    fun refreshOperationalModule(module: SidebarModule) {
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                when (module) {
                    SidebarModule.Inventory -> {
                        val batches = apiClient.listStockBatches()
                        val summary = apiClient.getInventoryValuation()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, stockBatches = batches, inventorySummary = summary) }
                    }
                    SidebarModule.Purchasing -> {
                        val pos = apiClient.listPurchaseOrders()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, purchaseOrders = pos) }
                    }
                    SidebarModule.Sales -> {
                        val sos = apiClient.listSalesOrders()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, salesOrders = sos) }
                    }
                    SidebarModule.Receivable -> {
                        val ledgers = apiClient.listArLedgers()
                        val aging = apiClient.getArAging()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, arLedgers = ledgers, arAging = aging) }
                    }
                    SidebarModule.Payable -> {
                        val ledgers = apiClient.listApLedgers()
                        val aging = apiClient.getApAging()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, apLedgers = ledgers, apAging = aging) }
                    }
                    else -> _workspaceState.update { it?.copy(loadingData = false) }
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(online = !isNetworkOffline(err), loadingData = false, errorMessage = err.message ?: "Gagal memuat data operasional.") }
            }
        }
    }

    fun approvePurchaseOrder(poId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyetujui Purchase Order...", errorMessage = null) }
            runCatching {
                apiClient.approvePurchaseOrder(poId)
                _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                refreshOperationalModule(SidebarModule.Purchasing)
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyetujui PO.") }
            }
        }
    }

    fun approveSalesOrder(soId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyetujui Sales Order & mereservasi stok FEFO...", errorMessage = null) }
            runCatching {
                apiClient.approveSalesOrder(soId)
                _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                refreshOperationalModule(SidebarModule.Sales)
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyetujui SO.") }
            }
        }
    }

    fun createBranch(code: String, name: String, address: String, phone: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan cabang baru...", errorMessage = null) }
            runCatching {
                apiClient.createBranch(
                    CreateBranchRequest(code, name, address.ifBlank { null }, phone.ifBlank { null }),
                )
                val updatedUser = runCatching { apiClient.me() }.getOrNull()
                _workspaceState.update { st ->
                    st?.copy(
                        user = updatedUser ?: st.user,
                        showCreateBranchDialog = false,
                        blockingOverlayMessage = null,
                    )
                }
                refreshActiveAdminTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat cabang.") }
            }
        }
    }

    fun createCategory(code: String, name: String, closeModal: Boolean = true) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan kategori...", errorMessage = null) }
            runCatching {
                apiClient.createCategory(CreateCategoryRequest(code = code.trim(), name = name.trim()))
                val categories = apiClient.listCategories()
                _workspaceState.update {
                    it?.copy(
                        categories = categories,
                        activeMasterModal = if (closeModal) null else it.activeMasterModal,
                        blockingOverlayMessage = null,
                    )
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan kategori.") }
            }
        }
    }

    fun createBrand(code: String, name: String, closeModal: Boolean = true) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan brand...", errorMessage = null) }
            runCatching {
                apiClient.createBrand(CreateBrandRequest(code = code.trim(), name = name.trim()))
                val brands = apiClient.listBrands()
                _workspaceState.update {
                    it?.copy(
                        brands = brands,
                        activeMasterModal = if (closeModal) null else it.activeMasterModal,
                        blockingOverlayMessage = null,
                    )
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan brand.") }
            }
        }
    }

    fun createProduct(
        sku: String,
        name: String,
        categoryId: String,
        brandId: String,
        buyPrice: String,
        sellPrice: String,
        uom1Id: String,
        uom2Id: String,
        mult2: String,
        uom3Id: String,
        mult3: String,
        minStockQty: String = "0",
    ) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan produk & 3 satuan...", errorMessage = null) }
            runCatching {
                apiClient.createProduct(
                    CreateProductRequest(
                        sku = sku,
                        name = name,
                        categoryId = categoryId,
                        brandId = brandId,
                        defaultBuyPrice = Money.of(buyPrice),
                        defaultSellPrice = Money.of(sellPrice),
                        minStockQty = minStockQty.trim().ifBlank { "0" },
                        uoms = listOf(
                            ProductUomDto(uomId = uom1Id, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = uom2Id, level = 2, baseMultiplier = mult2, isBase = false),
                            ProductUomDto(uomId = uom3Id, level = 3, baseMultiplier = mult3, isBase = false),
                        ),
                    ),
                )
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan produk.") }
            }
        }
    }

    fun createCustomer(
        code: String,
        name: String,
        groupId: String,
        branchId: String,
        creditLimit: String,
        creditDays: Int,
        city: String = "",
        phone: String = "",
    ) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan pelanggan...", errorMessage = null) }
            runCatching {
                apiClient.createCustomer(
                    CreateCustomerRequest(
                        code = code,
                        name = name,
                        customerGroupId = groupId,
                        branchId = branchId,
                        city = city.ifBlank { null },
                        phone = phone.ifBlank { null },
                        creditLimit = Money.of(creditLimit.ifBlank { "0" }),
                        creditDays = creditDays,
                    ),
                )
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan pelanggan.") }
            }
        }
    }

    fun createSupplier(code: String, name: String, city: String, termDays: Int) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan supplier...", errorMessage = null) }
            runCatching {
                apiClient.createSupplier(
                    CreateSupplierRequest(code = code, name = name, city = city.ifBlank { null }, paymentTermDays = termDays),
                )
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan supplier.") }
            }
        }
    }

    fun createWarehouse(branchId: String, code: String, name: String, type: WarehouseType) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan gudang...", errorMessage = null) }
            runCatching {
                apiClient.createWarehouse(CreateWarehouseRequest(branchId = branchId, code = code, name = name, warehouseType = type))
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan gudang.") }
            }
        }
    }

    fun createCoa(code: String, name: String, type: AccountType, normalBalance: NormalBalance, postable: Boolean) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan akun CoA...", errorMessage = null) }
            runCatching {
                apiClient.createChartOfAccount(
                    CreateChartOfAccountRequest(code = code, name = name, accountType = type, normalBalance = normalBalance, isPostable = postable),
                )
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan CoA.") }
            }
        }
    }

    fun refreshActiveMasterTab(page: Int = 1) {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                when (state.activeMasterTab) {
                    MasterTab.Products -> {
                        val resp = apiClient.listProducts(page = page, query = state.globalSearchQuery)
                        val cats = apiClient.listCategories()
                        val brands = apiClient.listBrands()
                        val uoms = apiClient.listUoms()
                        val items = resp.data.orEmpty()
                        if (page == 1 && state.globalSearchQuery.isBlank()) cacheStore.saveProducts(items)
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                products = items,
                                productsPage = resp.meta?.page ?: page,
                                productsTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                productsTotalPages = resp.meta?.totalPages ?: 1,
                                categories = cats,
                                brands = brands,
                                uoms = uoms,
                            )
                        }
                    }

                    MasterTab.Customers -> {
                        val resp = apiClient.listCustomers(page = page, query = state.globalSearchQuery)
                        val groups = apiClient.listCustomerGroups()
                        val items = resp.data.orEmpty()
                        if (page == 1 && state.globalSearchQuery.isBlank()) cacheStore.saveCustomers(items)
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                customers = items,
                                customersPage = resp.meta?.page ?: page,
                                customersTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                customersTotalPages = resp.meta?.totalPages ?: 1,
                                customerGroups = groups,
                            )
                        }
                    }

                    MasterTab.Suppliers -> {
                        val resp = apiClient.listSuppliers(page = page, query = state.globalSearchQuery)
                        val items = resp.data.orEmpty()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                suppliers = items,
                                suppliersPage = resp.meta?.page ?: page,
                                suppliersTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                suppliersTotalPages = resp.meta?.totalPages ?: 1,
                            )
                        }
                    }

                    MasterTab.Warehouses -> {
                        val resp = apiClient.listWarehouses(page = page, query = state.globalSearchQuery)
                        val items = resp.data.orEmpty()
                        if (page == 1 && state.globalSearchQuery.isBlank()) cacheStore.saveWarehouses(items)
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                warehouses = items,
                                warehousesPage = resp.meta?.page ?: page,
                                warehousesTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                warehousesTotalPages = resp.meta?.totalPages ?: 1,
                            )
                        }
                    }

                    MasterTab.OrgAndRoutes -> {
                        val canBranch = state.user.isSuperAdmin || Permission.ADMIN_BRANCH_VIEW.code in state.user.permissions
                        val divs = if (canBranch) runCatching { apiClient.listDivisions() }.getOrDefault(emptyList()) else emptyList()
                        val depts = if (canBranch) runCatching { apiClient.listDepartments() }.getOrDefault(emptyList()) else emptyList()
                        val sales = apiClient.listSalesmen().data.orEmpty()
                        val routes = apiClient.listRoutes()
                        val custs = runCatching { apiClient.listCustomers(size = 200).data.orEmpty() }.getOrDefault(state.customers)
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                divisions = divs,
                                departments = depts,
                                salesmen = sales,
                                routes = routes,
                                customers = custs,
                            )
                        }
                    }

                    MasterTab.PromoAndPayment -> {
                        val promos = apiClient.listPromoGroups()
                        val canCoa = state.user.isSuperAdmin || Permission.MASTER_COA_VIEW.code in state.user.permissions
                        val methods = if (canCoa) runCatching { apiClient.listPaymentMethods() }.getOrDefault(emptyList()) else emptyList()
                        val coas = if (canCoa) runCatching { apiClient.listChartOfAccounts() }.getOrDefault(state.chartOfAccounts) else state.chartOfAccounts
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                promoGroups = promos,
                                paymentMethods = methods,
                                chartOfAccounts = coas,
                            )
                        }
                    }

                    MasterTab.ChartOfAccounts -> {
                        val coa = apiClient.listChartOfAccounts(state.globalSearchQuery)
                        if (state.globalSearchQuery.isBlank()) cacheStore.saveChartOfAccounts(coa)
                        _workspaceState.update { it?.copy(online = true, loadingData = false, chartOfAccounts = coa) }
                    }
                }
            }.onFailure { err ->
                if (!isNetworkOffline(err)) {
                    _workspaceState.update { it?.copy(online = true, loadingData = false, errorMessage = err.message ?: "Gagal memuat Master Data.") }
                    return@onFailure
                }
                // Controlled read-only offline fallback from SQLDelight local cache
                _workspaceState.update { st ->
                    if (st == null) return@update null
                    when (state.activeMasterTab) {
                        MasterTab.Products -> st.copy(
                            online = false, loadingData = false,
                            products = cacheStore.getCachedProducts(),
                            errorMessage = "Mode offline: menampilkan produk dari cache SQLite (${err.message})",
                        )
                        MasterTab.Customers -> st.copy(
                            online = false, loadingData = false,
                            customers = cacheStore.getCachedCustomers(),
                            errorMessage = "Mode offline: menampilkan pelanggan dari cache SQLite (${err.message})",
                        )
                        MasterTab.Warehouses -> st.copy(
                            online = false, loadingData = false,
                            warehouses = cacheStore.getCachedWarehouses(),
                            errorMessage = "Mode offline: menampilkan gudang dari cache SQLite (${err.message})",
                        )
                        MasterTab.ChartOfAccounts -> st.copy(
                            online = false, loadingData = false,
                            chartOfAccounts = cacheStore.getCachedChartOfAccounts(),
                            errorMessage = "Mode offline: menampilkan CoA dari cache SQLite (${err.message})",
                        )
                        else -> st.copy(online = false, loadingData = false, errorMessage = err.message ?: "Server tidak terjangkau.")
                    }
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
                        if (page == 1 && state.globalSearchQuery.isBlank()) cacheStore.saveBranches(items)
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
                        val roles = if (state.roles.isEmpty()) runCatching { apiClient.listRoles() }.getOrDefault(emptyList()) else state.roles
                        val branches = if (state.branches.isEmpty()) runCatching { apiClient.listBranches(size = 200).data.orEmpty() }.getOrDefault(emptyList()) else state.branches
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                users = items,
                                usersPage = resp.meta?.page ?: page,
                                usersTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                usersTotalPages = resp.meta?.totalPages ?: 1,
                                roles = roles,
                                branches = branches,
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
                                auditPage = resp.meta?.page ?: page,
                                auditTotal = resp.meta?.totalItems ?: items.size.toLong(),
                                auditTotalPages = resp.meta?.totalPages ?: 1,
                            )
                        }
                    }

                    AdminTab.BackupSync -> {
                        val backups = apiClient.listBackups()
                        val events = apiClient.listSyncEvents(state.activeBranchId)
                        val pending = cacheStore.countPendingSync()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                backupRecords = backups,
                                syncEvents = events,
                                pendingSyncCount = pending,
                            )
                        }
                    }

                    AdminTab.SecurityConfig -> {
                        val hasUserView = state.user.isSuperAdmin || Permission.ADMIN_USER_VIEW.code in state.user.permissions
                        val hasAuditView = state.user.isSuperAdmin || Permission.ADMIN_AUDIT_VIEW.code in state.user.permissions
                        val configs = apiClient.listSystemConfigs()
                        val sessions = if (hasUserView) runCatching { apiClient.listActiveSessions() }.getOrDefault(emptyList()) else emptyList()
                        val logins = if (hasAuditView) runCatching { apiClient.listLoginHistories() }.getOrDefault(emptyList()) else emptyList()
                        val notifs = runCatching { apiClient.listNotifications(state.activeBranchId) }.getOrDefault(emptyList())
                        val lic = apiClient.getActiveLicense()
                        _workspaceState.update {
                            it?.copy(
                                online = true,
                                loadingData = false,
                                systemConfigs = configs,
                                activeSessions = sessions,
                                loginHistories = logins,
                                notifications = notifs,
                                activeLicense = lic,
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
                val offline = isNetworkOffline(err)
                val cachedBranches = if (offline && state.activeAdminTab == AdminTab.Branches) cacheStore.getCachedBranches() else null
                _workspaceState.update {
                    it?.copy(
                        online = !offline,
                        loadingData = false,
                        branches = cachedBranches ?: it.branches,
                        errorMessage = if (!offline) {
                            err.message ?: "Gagal memuat data administrasi."
                        } else {
                            "Gagal memuat dari server: ${err.message ?: "Offline"}" +
                                if (!cachedBranches.isNullOrEmpty()) " (menampilkan ${cachedBranches.size} cabang dari cache lokal SQLite)" else ""
                        },
                    )
                }
            }
        }
    }

    // --- Phase 7: HRM & Hardening Actions ---
    fun selectHrmTab(tab: HrmTab) {
        _workspaceState.update { it?.copy(activeHrmTab = tab, errorMessage = null) }
        refreshHrmTab()
    }

    fun setCreateEmployeeDialog(visible: Boolean) {
        _workspaceState.update { it?.copy(showCreateEmployeeDialog = visible, errorMessage = null) }
    }

    fun refreshHrmTab() {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching {
                when (state.activeHrmTab) {
                    HrmTab.Employees -> {
                        val positions = apiClient.listPositions()
                        val emps = apiClient.listEmployees(state.activeBranchId, state.globalSearchQuery)
                        val org = apiClient.getOrgStructure(state.activeBranchId)
                        _workspaceState.update {
                            it?.copy(online = true, loadingData = false, hrmPositions = positions, hrmEmployees = emps, hrmOrgStructure = org)
                        }
                    }
                    HrmTab.Positions -> {
                        val positions = apiClient.listPositions()
                        _workspaceState.update { it?.copy(online = true, loadingData = false, hrmPositions = positions) }
                    }
                    HrmTab.AttendanceLeave -> {
                        val emps = if (state.hrmEmployees.isEmpty()) apiClient.listEmployees(state.activeBranchId) else state.hrmEmployees
                        val att = apiClient.listAttendances(state.activeBranchId)
                        val leaves = apiClient.listLeaveRequests(state.activeBranchId)
                        _workspaceState.update {
                            it?.copy(online = true, loadingData = false, hrmEmployees = emps, hrmAttendances = att, hrmLeaves = leaves)
                        }
                    }
                    HrmTab.Reviews -> {
                        val emps = if (state.hrmEmployees.isEmpty()) apiClient.listEmployees(state.activeBranchId) else state.hrmEmployees
                        val reviews = apiClient.listPerformanceReviews(state.activeBranchId)
                        _workspaceState.update {
                            it?.copy(online = true, loadingData = false, hrmEmployees = emps, hrmReviews = reviews)
                        }
                    }
                    HrmTab.Payroll -> {
                        val runs = apiClient.listPayrollRuns(state.activeBranchId)
                        _workspaceState.update { it?.copy(online = true, loadingData = false, hrmPayrolls = runs) }
                    }
                }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(online = !isNetworkOffline(err), loadingData = false, errorMessage = err.message ?: "Gagal memuat data HRM.") }
            }
        }
    }

    fun createEmployee(empNo: String, fullName: String, positionId: String, baseSalary: String, allowance: String) {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan data karyawan...", errorMessage = null) }
            runCatching {
                apiClient.createEmployee(
                    CreateEmployeeRequest(
                        employeeNo = empNo.trim().uppercase(),
                        fullName = fullName.trim(),
                        branchId = branchId,
                        positionId = positionId,
                        hireDate = LocalDate.now().toString(),
                        baseSalary = Money.of(baseSalary.trim()),
                        defaultAllowance = Money.of(allowance.trim().ifBlank { "0" }),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, showCreateEmployeeDialog = false) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat karyawan.") }
            }
        }
    }

    fun decideLeave(leaveId: String, approve: Boolean) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memproses keputusan cuti...", errorMessage = null) }
            runCatching { apiClient.decideLeaveRequest(leaveId, approve) }
                .onSuccess {
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                    refreshHrmTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
                }
        }
    }

    fun createCurrentMonthPayroll() {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        val today = LocalDate.now()
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menghitung draft payroll cabang...", errorMessage = null) }
            runCatching {
                apiClient.createPayrollRun(
                    CreatePayrollRunRequest(
                        branchId = branchId,
                        periodYear = today.year,
                        periodMonth = today.monthValue,
                        paymentDate = today.toString(),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
            }
        }
    }

    fun postPayrollToAccounting(payrollId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memposting payroll & jurnal akuntansi...", errorMessage = null) }
            runCatching {
                apiClient.postPayrollRun(payrollId, "pay-${UUID.randomUUID()}")
            }.onSuccess {
                _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
            }
        }
    }

    fun triggerEncryptedBackup() {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Membuat backup terenkripsi AES-256-GCM...", errorMessage = null) }
            runCatching { apiClient.createBackup("Manual backup dari NERP Desktop") }
                .onSuccess { rec ->
                    _workspaceState.update {
                        it?.copy(
                            blockingOverlayMessage = null,
                            backupStatusMessage = "Backup ${rec.backupCode} berhasil dibuat (${rec.fileSizeBytes} byte, SHA-256: ${rec.sha256Checksum.take(12)}...).",
                        )
                    }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
                }
        }
    }

    fun verifyBackupIntegrity(backupId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memverifikasi SHA-256 & dekripsi AES-256-GCM...", errorMessage = null) }
            runCatching { apiClient.verifyBackup(backupId) }
                .onSuccess { res ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, backupStatusMessage = res.message) }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
                }
        }
    }

    fun dryRunRestoreBackup(backupId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menjalankan simulasi pemulihan (dry-run)...", errorMessage = null) }
            runCatching { apiClient.restoreBackup(backupId, dryRunOnly = true) }
                .onSuccess { res ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, backupStatusMessage = res.message) }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
                }
        }
    }

    fun resolveOfflineConflict(eventId: String, action: ConflictResolutionAction) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyelesaikan konflik sinkronisasi...", errorMessage = null) }
            runCatching { apiClient.resolveSyncConflict(eventId, action) }
                .onSuccess {
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
                }
        }
    }

    fun revokeActiveSession(familyId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Mencabut sesi aktif...", errorMessage = null) }
            runCatching { apiClient.revokeSession(familyId) }
                .onSuccess {
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message) }
                }
        }
    }

    fun activateLicense(signedToken: String, includeHardwareFingerprint: Boolean, onSuccess: () -> Unit = {}) {
        val state = _workspaceState.value ?: return
        val clean = signedToken.trim()
        if (clean.isEmpty()) return
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memverifikasi tanda tangan Ed25519 & mengaktifkan lisensi...", errorMessage = null, licenseStatusMessage = null) }
            runCatching {
                apiClient.activateLicense(
                    ActivateLicenseRequest(
                        signedLicenseToken = clean,
                        hardwareFingerprint = if (includeHardwareFingerprint) state.localHardwareFingerprint else null,
                    ),
                )
            }.onSuccess { status ->
                onSuccess()
                _workspaceState.update {
                    it?.copy(
                        blockingOverlayMessage = null,
                        licenseStatusMessage = "Lisensi ${status.licenseId} (${status.companyName}) aktif sampai ${status.expiresAtUtc?.take(10) ?: "-"}.",
                    )
                }
                refreshActiveAdminTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Aktivasi lisensi gagal.") }
            }
        }
    }

    // =========================================================================
    // Wave 3 Actions: Complete Admin, Master Data, Finance, HRM, & KPI/BI UI
    // =========================================================================

    fun setCreateUserDialog(visible: Boolean) {
        _workspaceState.update { it?.copy(showCreateUserDialog = visible, errorMessage = null) }
    }

    fun createUser(
        username: String,
        fullName: String,
        email: String,
        password: String,
        roleCodes: List<String>,
        branchIds: List<String>,
        defaultBranchId: String?,
    ) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Membuat akun pengguna baru...", errorMessage = null) }
            runCatching {
                apiClient.createUser(
                    CreateUserRequest(
                        username = username.trim(),
                        fullName = fullName.trim(),
                        email = email.trim(),
                        password = password,
                        roleCodes = roleCodes,
                        branchIds = branchIds,
                        defaultBranchId = defaultBranchId?.takeIf { it in branchIds },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, showCreateUserDialog = false) }
                refreshActiveAdminTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat pengguna.") }
            }
        }
    }

    fun updateSystemConfig(key: String, value: String, onSuccess: () -> Unit = {}) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memperbarui konfigurasi '$key'...", errorMessage = null) }
            runCatching { apiClient.updateSystemConfig(key, value.trim()) }
                .onSuccess {
                    onSuccess()
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null) }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal memperbarui konfigurasi.") }
                }
        }
    }

    fun revokeActiveLicense(licenseId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Mencabut lisensi '$licenseId'...", errorMessage = null) }
            runCatching { apiClient.revokeLicense(licenseId) }
                .onSuccess {
                    _workspaceState.update {
                        it?.copy(blockingOverlayMessage = null, licenseStatusMessage = "Lisensi $licenseId telah dicabut.")
                    }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mencabut lisensi.") }
                }
        }
    }

    fun executeFullRestoreBackup(backupId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menjalankan pemulihan penuh ACID dari backup...", errorMessage = null) }
            runCatching { apiClient.restoreBackup(backupId, dryRunOnly = false) }
                .onSuccess { res ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, backupStatusMessage = res.message) }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal memulihkan backup.") }
                }
        }
    }

    fun purgeExpiredBackups() {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Membersihkan backup kedaluwarsa...", errorMessage = null) }
            runCatching { apiClient.purgeExpiredBackups() }
                .onSuccess { res ->
                    val count = res["purgedCount"] ?: 0
                    _workspaceState.update {
                        it?.copy(blockingOverlayMessage = null, backupStatusMessage = "$count file backup kedaluwarsa berhasil dibersihkan.")
                    }
                    refreshActiveAdminTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membersihkan backup.") }
                }
        }
    }

    // --- Wave 3 Master Data Actions ---
    fun openEditProduct(product: ProductDto?) {
        _workspaceState.update { it?.copy(editingProduct = product, errorMessage = null) }
    }

    fun updateProduct(
        product: ProductDto,
        name: String,
        categoryId: String,
        brandId: String,
        buyPrice: String,
        sellPrice: String,
        minStockQty: String,
        isActive: Boolean,
    ) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan perubahan produk ${product.sku}...", errorMessage = null) }
            runCatching {
                apiClient.updateProduct(
                    product.id,
                    UpdateProductRequest(
                        name = name.trim(),
                        description = product.description,
                        categoryId = categoryId,
                        brandId = brandId,
                        defaultBuyPrice = Money.of(buyPrice.trim()),
                        defaultSellPrice = Money.of(sellPrice.trim()),
                        taxRatePercent = product.taxRatePercent,
                        minStockQty = minStockQty.trim().ifBlank { "0" },
                        maxStockQty = product.maxStockQty,
                        reorderPointQty = product.reorderPointQty,
                        isActive = isActive,
                        uoms = product.uoms,
                        version = product.version,
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(editingProduct = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mengubah produk.") }
            }
        }
    }

    fun openProductPrices(product: ProductDto?) {
        _workspaceState.update { it?.copy(pricingProduct = product, selectedProductPrices = emptyList(), errorMessage = null) }
        if (product == null) return
        scope.launch {
            runCatching {
                val prices = apiClient.listProductPrices(product.id)
                val groups = if (_workspaceState.value?.customerGroups.isNullOrEmpty()) {
                    runCatching { apiClient.listCustomerGroups() }.getOrDefault(emptyList())
                } else {
                    _workspaceState.value?.customerGroups.orEmpty()
                }
                _workspaceState.update { it?.copy(selectedProductPrices = prices, customerGroups = groups) }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(errorMessage = err.message ?: "Gagal memuat harga bertingkat.") }
            }
        }
    }

    fun createProductPrice(
        productId: String,
        uomId: String,
        priceType: PriceType,
        customerGroupId: String?,
        minQty: String,
        unitPrice: String,
        effectiveFrom: String,
    ) {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan aturan harga bertingkat...", errorMessage = null) }
            runCatching {
                apiClient.createProductPrice(
                    CreateProductPriceRequest(
                        productId = productId,
                        uomId = uomId,
                        priceType = priceType,
                        branchId = state.activeBranchId,
                        customerGroupId = customerGroupId?.takeIf { it.isNotBlank() },
                        minQty = minQty.trim().ifBlank { "1" },
                        unitPrice = Money.of(unitPrice.trim()),
                        effectiveFrom = effectiveFrom.trim().ifBlank { LocalDate.now().toString() },
                    ),
                )
                val prices = apiClient.listProductPrices(productId)
                _workspaceState.update { it?.copy(selectedProductPrices = prices, blockingOverlayMessage = null) }
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan harga.") }
            }
        }
    }

    fun createDivision(code: String, name: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan divisi...", errorMessage = null) }
            runCatching { apiClient.createDivision(CreateDivisionRequest(code.trim(), name.trim())) }
                .onSuccess {
                    _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                    refreshActiveMasterTab()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan divisi.") }
                }
        }
    }

    fun createDepartment(branchId: String, divisionId: String?, code: String, name: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan departemen...", errorMessage = null) }
            runCatching {
                apiClient.createDepartment(
                    CreateDepartmentRequest(
                        branchId = branchId,
                        divisionId = divisionId?.takeIf { it.isNotBlank() },
                        code = code.trim(),
                        name = name.trim(),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan departemen.") }
            }
        }
    }

    fun createSalesman(code: String, name: String, branchId: String, divisionId: String?, phone: String, salesType: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan salesman...", errorMessage = null) }
            runCatching {
                apiClient.createSalesman(
                    CreateSalesmanRequest(
                        code = code.trim(),
                        name = name.trim(),
                        branchId = branchId,
                        divisionId = divisionId?.takeIf { it.isNotBlank() },
                        phone = phone.trim().ifBlank { null },
                        salesType = salesType,
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan salesman.") }
            }
        }
    }

    fun createDistributionRoute(code: String, name: String, branchId: String, salesmanId: String?, visitDay: String, customerIds: List<String>) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan rute distribusi...", errorMessage = null) }
            runCatching {
                apiClient.createRoute(
                    CreateDistributionRouteRequest(
                        code = code.trim(),
                        name = name.trim(),
                        branchId = branchId,
                        salesmanId = salesmanId?.takeIf { it.isNotBlank() },
                        visitDay = visitDay,
                        customerIds = customerIds,
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan rute.") }
            }
        }
    }

    fun createPromoGroup(code: String, name: String, promoType: PromoType, discountValue: String, effectiveFrom: String, effectiveTo: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan kelompok promo...", errorMessage = null) }
            runCatching {
                apiClient.createPromoGroup(
                    CreatePromoGroupRequest(
                        code = code.trim(),
                        name = name.trim(),
                        promoType = promoType,
                        discountValue = discountValue.trim(),
                        effectiveFrom = effectiveFrom.trim().ifBlank { LocalDate.now().toString() },
                        effectiveTo = effectiveTo.trim().ifBlank { null },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan promo.") }
            }
        }
    }

    fun createPaymentMethod(code: String, name: String, methodType: PaymentMethodType, coaId: String?, requiresClearing: Boolean) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan metode pembayaran...", errorMessage = null) }
            runCatching {
                apiClient.createPaymentMethod(
                    CreatePaymentMethodRequest(
                        code = code.trim(),
                        name = name.trim(),
                        methodType = methodType,
                        coaId = coaId?.takeIf { it.isNotBlank() },
                        requiresClearing = requiresClearing,
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeMasterModal = null, blockingOverlayMessage = null) }
                refreshActiveMasterTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan metode bayar.") }
            }
        }
    }

    // --- Wave 3 Finance Actions ---
    fun setActiveFinanceModal(modal: String?) {
        _workspaceState.update { it?.copy(activeFinanceModal = modal, errorMessage = null) }
    }

    fun openJournalDetail(journalId: String?) {
        if (journalId == null) {
            _workspaceState.update { it?.copy(selectedJournalDetail = null) }
            return
        }
        scope.launch {
            _workspaceState.update { it?.copy(loadingData = true, errorMessage = null) }
            runCatching { apiClient.getJournalById(journalId) }
                .onSuccess { detail ->
                    _workspaceState.update { it?.copy(loadingData = false, selectedJournalDetail = detail) }
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(loadingData = false, errorMessage = err.message ?: "Gagal memuat detail jurnal.") }
                }
        }
    }

    fun selectGeneralLedgerCoa(coaId: String) {
        _workspaceState.update { it?.copy(selectedGlCoaId = coaId) }
        refreshFinanceTab()
    }

    fun createCashBankAccount(
        code: String,
        name: String,
        accountType: CashBankAccountType,
        coaId: String,
        bankName: String,
        accountNumber: String,
        openingBalance: String,
    ) {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Membuat akun kas/bank...", errorMessage = null) }
            runCatching {
                apiClient.createCashBankAccount(
                    CreateCashBankAccountRequest(
                        branchId = branchId,
                        code = code.trim().uppercase(),
                        name = name.trim(),
                        accountType = accountType,
                        bankName = bankName.trim().ifBlank { null },
                        accountNumber = accountNumber.trim().ifBlank { null },
                        coaId = coaId,
                        openingBalance = Money.of(openingBalance.trim().ifBlank { "0" }),
                        openingDate = LocalDate.now().toString(),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeFinanceModal = null, blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat akun kas/bank.") }
            }
        }
    }

    fun createCashBankTransaction(
        txType: CashBankTxType,
        cashBankAccountId: String,
        counterAccountId: String?,
        counterCoaId: String?,
        txDate: String,
        amount: String,
        cashFlowCategory: CashFlowCategory,
        referenceNo: String,
        description: String,
    ) {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Memposting transaksi kas/bank...", errorMessage = null) }
            runCatching {
                apiClient.createCashBankTransaction(
                    CreateCashBankTxRequest(
                        branchId = branchId,
                        txType = txType,
                        cashBankAccountId = cashBankAccountId,
                        counterAccountId = counterAccountId?.takeIf { it.isNotBlank() },
                        counterCoaId = counterCoaId?.takeIf { it.isNotBlank() },
                        txDate = txDate.trim().ifBlank { LocalDate.now().toString() },
                        amount = Money.of(amount.trim()),
                        cashFlowCategory = cashFlowCategory,
                        referenceNo = referenceNo.trim().ifBlank { null },
                        description = description.trim(),
                    ),
                    idempotencyKey = "cb-${UUID.randomUUID()}",
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeFinanceModal = null, blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal memposting transaksi kas/bank.") }
            }
        }
    }

    fun loadUnreconciledBankLines(cashBankAccountId: String) {
        scope.launch {
            runCatching { apiClient.listUnreconciledBankLines(cashBankAccountId, LocalDate.now().toString()) }
                .onSuccess { lines -> _workspaceState.update { it?.copy(unreconciledBankLines = lines) } }
                .onFailure { err -> _workspaceState.update { it?.copy(errorMessage = err.message ?: "Gagal memuat baris bank.") } }
        }
    }

    fun createBankReconciliation(
        cashBankAccountId: String,
        statementDate: String,
        statementBalance: String,
        matchedLineIds: List<String>,
        notes: String,
    ) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan rekonsiliasi bank...", errorMessage = null) }
            runCatching {
                apiClient.createBankReconciliation(
                    CreateBankReconciliationRequest(
                        cashBankAccountId = cashBankAccountId,
                        statementDate = statementDate.trim().ifBlank { LocalDate.now().toString() },
                        statementBalance = Money.of(statementBalance.trim()),
                        matchedJournalLineIds = matchedLineIds,
                        finalize = true,
                        notes = notes.trim().ifBlank { null },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeFinanceModal = null, blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan rekonsiliasi bank.") }
            }
        }
    }

    fun createAccountingPeriod(fiscalYear: Int, periodMonth: Int, notes: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Membuat periode akuntansi...", errorMessage = null) }
            runCatching {
                apiClient.createAccountingPeriod(
                    CreateAccountingPeriodRequest(
                        fiscalYear = fiscalYear,
                        periodMonth = periodMonth,
                        notes = notes.trim().ifBlank { null },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeFinanceModal = null, blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat periode akuntansi.") }
            }
        }
    }

    fun createManualTaxInvoice(
        taxType: TaxInvoiceType,
        taxInvoiceNo: String,
        partnerName: String,
        partnerNpwp: String,
        taxDate: String,
        dppAmount: String,
        ppnRatePercent: String,
    ) {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Mencatat faktur pajak manual...", errorMessage = null) }
            runCatching {
                apiClient.createManualTaxInvoice(
                    CreateTaxInvoiceRequest(
                        branchId = branchId,
                        taxType = taxType,
                        taxInvoiceNo = taxInvoiceNo.trim(),
                        partnerName = partnerName.trim(),
                        partnerNpwp = partnerNpwp.trim().ifBlank { null },
                        taxDate = taxDate.trim().ifBlank { LocalDate.now().toString() },
                        dppAmount = Money.of(dppAmount.trim()),
                        ppnRatePercent = ppnRatePercent.trim().ifBlank { "11" },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeFinanceModal = null, blockingOverlayMessage = null) }
                refreshFinanceTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mencatat faktur pajak.") }
            }
        }
    }

    // --- Wave 3 HRM Actions ---
    fun setActiveHrmModal(modal: String?) {
        _workspaceState.update { it?.copy(activeHrmModal = modal, errorMessage = null) }
    }

    fun openEditEmployee(emp: EmployeeDto?) {
        _workspaceState.update { it?.copy(editingEmployee = emp, errorMessage = null) }
    }

    fun createPosition(code: String, name: String, levelGrade: Int, salaryMin: String, salaryMax: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan jabatan baru...", errorMessage = null) }
            runCatching {
                apiClient.createPosition(
                    CreatePositionRequest(
                        code = code.trim().uppercase(),
                        name = name.trim(),
                        levelGrade = levelGrade,
                        baseSalaryMin = Money.of(salaryMin.trim().ifBlank { "0" }),
                        baseSalaryMax = Money.of(salaryMax.trim().ifBlank { "0" }),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeHrmModal = null, blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat jabatan.") }
            }
        }
    }

    fun updateEmployee(
        emp: EmployeeDto,
        fullName: String,
        positionId: String,
        status: EmploymentStatus,
        baseSalary: String,
        allowance: String,
        changeNotes: String,
    ) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan perubahan karyawan...", errorMessage = null) }
            runCatching {
                apiClient.updateEmployee(
                    emp.id,
                    UpdateEmployeeRequest(
                        version = emp.version,
                        fullName = fullName.trim(),
                        positionId = positionId,
                        employmentStatus = status,
                        baseSalary = Money.of(baseSalary.trim()),
                        defaultAllowance = Money.of(allowance.trim().ifBlank { "0" }),
                        changeNotes = changeNotes.trim().ifBlank { "Pembaruan dari NERP Desktop" },
                        effectiveDate = LocalDate.now().toString(),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(editingEmployee = null, blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal memperbarui karyawan.") }
            }
        }
    }

    fun recordAttendance(employeeId: String, workDate: String, status: AttendanceStatus, overtimeHours: String, notes: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Mencatat kehadiran...", errorMessage = null) }
            runCatching {
                apiClient.recordAttendance(
                    RecordAttendanceRequest(
                        employeeId = employeeId,
                        workDate = workDate.trim().ifBlank { LocalDate.now().toString() },
                        status = status,
                        overtimeHours = overtimeHours.trim().ifBlank { "0" },
                        notes = notes.trim().ifBlank { null },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeHrmModal = null, blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mencatat kehadiran.") }
            }
        }
    }

    fun createLeaveRequest(employeeId: String, leaveType: LeaveType, startDate: String, endDate: String, reason: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Mengajukan cuti karyawan...", errorMessage = null) }
            runCatching {
                apiClient.createLeaveRequest(
                    CreateLeaveRequest(
                        employeeId = employeeId,
                        leaveType = leaveType,
                        startDate = startDate.trim(),
                        endDate = endDate.trim(),
                        reason = reason.trim(),
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeHrmModal = null, blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mengajukan cuti.") }
            }
        }
    }

    fun createPerformanceReview(employeeId: String, periodLabel: String, score: String, strengths: String, improvements: String, goals: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan penilaian kinerja...", errorMessage = null) }
            runCatching {
                apiClient.createPerformanceReview(
                    CreatePerformanceReviewRequest(
                        employeeId = employeeId,
                        periodLabel = periodLabel.trim(),
                        score = score.trim(),
                        strengths = strengths.trim().ifBlank { null },
                        improvements = improvements.trim().ifBlank { null },
                        goals = goals.trim().ifBlank { null },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeHrmModal = null, blockingOverlayMessage = null) }
                refreshHrmTab()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan penilaian kinerja.") }
            }
        }
    }

    // --- Wave 3 Sales KPI & BI Scheduled Reports Actions ---
    fun setActiveKpiModal(modal: String?) {
        _workspaceState.update { it?.copy(activeKpiModal = modal, errorMessage = null) }
    }

    fun upsertSalesTarget(fiscalYear: Int, periodMonth: Int, salesmanId: String?, targetOmzet: String, targetEc: Int, targetOa: Int, targetVisits: Int) {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan target penjualan...", errorMessage = null) }
            runCatching {
                apiClient.upsertSalesTarget(
                    CreateSalesTargetRequest(
                        fiscalYear = fiscalYear,
                        periodMonth = periodMonth,
                        branchId = branchId,
                        salesmanId = salesmanId?.takeIf { it.isNotBlank() },
                        targetOmzet = Money.of(targetOmzet.trim()),
                        targetEc = targetEc,
                        targetOa = targetOa,
                        targetVisits = targetVisits,
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeKpiModal = null, blockingOverlayMessage = null) }
                refreshSalesKpi()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menyimpan target sales.") }
            }
        }
    }

    fun createSalesVisitLog(salesmanId: String, customerId: String, visitDate: String, isEffectiveCall: Boolean, notes: String) {
        val state = _workspaceState.value ?: return
        val branchId = state.effectiveBranchId().ifEmpty { return }
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Mencatat kunjungan salesman...", errorMessage = null) }
            runCatching {
                apiClient.createSalesVisitLog(
                    CreateSalesVisitLogRequest(
                        branchId = branchId,
                        salesmanId = salesmanId,
                        customerId = customerId,
                        visitDate = visitDate.trim().ifBlank { LocalDate.now().toString() },
                        isEffectiveCall = isEffectiveCall,
                        notes = notes.trim().ifBlank { null },
                    ),
                )
            }.onSuccess {
                _workspaceState.update { it?.copy(activeKpiModal = null, blockingOverlayMessage = null) }
                refreshSalesKpi()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal mencatat kunjungan.") }
            }
        }
    }

    fun setCreateScheduleDialog(visible: Boolean) {
        _workspaceState.update { it?.copy(showCreateScheduleDialog = visible, errorMessage = null) }
    }

    fun createScheduledReport(name: String, reportType: ReportType, exportFormat: ReportExportFormat, cronExpression: String, recipientEmails: String) {
        val state = _workspaceState.value ?: return
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menyimpan jadwal laporan Quartz...", errorMessage = null) }
            runCatching {
                apiClient.createScheduledReport(
                    CreateScheduledReportRequest(
                        name = name.trim(),
                        reportType = reportType,
                        exportFormat = exportFormat,
                        cronExpression = cronExpression.trim(),
                        branchId = state.activeBranchId,
                        recipientEmails = recipientEmails.trim(),
                    ),
                )
            }.onSuccess {
                _workspaceState.update {
                    it?.copy(showCreateScheduleDialog = false, blockingOverlayMessage = null, scheduleStatusMessage = "Jadwal laporan '${name.trim()}' berhasil dibuat.")
                }
                refreshReportingBi()
            }.onFailure { err ->
                _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal membuat jadwal laporan.") }
            }
        }
    }

    fun triggerScheduledReportNow(scheduleId: String) {
        scope.launch {
            _workspaceState.update { it?.copy(blockingOverlayMessage = "Menjalankan jadwal laporan sekarang...", errorMessage = null) }
            runCatching { apiClient.triggerScheduledReportNow(scheduleId) }
                .onSuccess { log ->
                    _workspaceState.update {
                        it?.copy(
                            blockingOverlayMessage = null,
                            scheduleStatusMessage = "Jadwal dieksekusi: ${log.reportType.name} (${log.rowCount} baris, ${log.fileSizeBytes} byte, status ${log.status}).",
                        )
                    }
                    refreshReportingBi()
                }.onFailure { err ->
                    _workspaceState.update { it?.copy(blockingOverlayMessage = null, errorMessage = err.message ?: "Gagal menjalankan jadwal laporan.") }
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
