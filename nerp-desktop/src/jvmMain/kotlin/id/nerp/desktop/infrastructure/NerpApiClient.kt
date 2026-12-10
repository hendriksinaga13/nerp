package id.nerp.desktop.infrastructure

import id.nerp.shared.api.ApiResponse
import id.nerp.shared.dto.AccountingPeriodDto
import id.nerp.shared.dto.ActivateLicenseRequest
import id.nerp.shared.dto.ActiveLicenseSummaryDto
import id.nerp.shared.dto.ActiveSessionDto
import id.nerp.shared.dto.AgingReportDto
import id.nerp.shared.dto.ApLedgerDto
import id.nerp.shared.dto.ArLedgerDto
import id.nerp.shared.dto.AttendanceDto
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BackupVerificationResultDto
import id.nerp.shared.dto.BalanceSheetReportDto
import id.nerp.shared.dto.BankReconciliationDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.BulkImportEntity
import id.nerp.shared.dto.BulkImportResultDto
import id.nerp.shared.dto.BulkImportUploadRequest
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CashBankTransactionDto
import id.nerp.shared.dto.CashFlowStatementDto
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CloseAccountingPeriodRequest
import id.nerp.shared.dto.CompanyPrintProfileDto
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.ConflictResolutionAction
import id.nerp.shared.dto.CreateAccountingPeriodRequest
import id.nerp.shared.dto.CreateBackupRequest
import id.nerp.shared.dto.CreateBankReconciliationRequest
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCashBankTxRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateChartOfAccountRequest
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateDepartmentRequest
import id.nerp.shared.dto.CreateDistributionRouteRequest
import id.nerp.shared.dto.CreateDivisionRequest
import id.nerp.shared.dto.CreateDocumentCommentRequest
import id.nerp.shared.dto.DeskSearchResultDto
import id.nerp.shared.dto.DocumentTimelineEntryDto
import id.nerp.shared.dto.PrintableDocType
import id.nerp.shared.dto.UpsertPrintProfileRequest
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreateJournalEntryRequest
import id.nerp.shared.dto.CreateLeaveRequest
import id.nerp.shared.dto.CreatePaymentMethodRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreatePerformanceReviewRequest
import id.nerp.shared.dto.CreatePositionRequest
import id.nerp.shared.dto.CreateProductPriceRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePromoGroupRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreatePurchaseRequisitionRequest
import id.nerp.shared.dto.CreatePurchaseReturnRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSalesReturnRequest
import id.nerp.shared.dto.CreateSalesTargetRequest
import id.nerp.shared.dto.CreateSalesVisitLogRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateScheduledReportRequest
import id.nerp.shared.dto.CreateStockAdjustmentRequest
import id.nerp.shared.dto.CreateStockTransferRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateTaxInvoiceRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.CustomerPaymentDto
import id.nerp.shared.dto.DashboardGranularity
import id.nerp.shared.dto.DecideLeaveRequest
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.DepartmentDto
import id.nerp.shared.dto.DistributionRouteDto
import id.nerp.shared.dto.DivisionDto
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.ExecutiveDashboardDto
import id.nerp.shared.dto.GeneralLedgerReportDto
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.InventoryLedgerDto
import id.nerp.shared.dto.InventoryValuationSummaryDto
import id.nerp.shared.dto.JournalEntryDto
import id.nerp.shared.dto.LeaveRequestDto
import id.nerp.shared.dto.LicenseStatusDto
import id.nerp.shared.dto.LoginHistoryDto
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.LogoutRequest
import id.nerp.shared.dto.NotificationItemDto
import id.nerp.shared.dto.OfflineSyncEventDto
import id.nerp.shared.dto.OfflineSyncPushBatchRequest
import id.nerp.shared.dto.OfflineSyncPushResultDto
import id.nerp.shared.dto.OrgBranchNodeDto
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PerformanceReviewDto
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductPriceDto
import id.nerp.shared.dto.ProfitAndLossReportDto
import id.nerp.shared.dto.PromoGroupDto
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseRequisitionDto
import id.nerp.shared.dto.PurchaseReturnDto
import id.nerp.shared.dto.RecordAttendanceRequest
import id.nerp.shared.dto.RefreshTokenRequest
import id.nerp.shared.dto.ReportExecutionLogDto
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.ReportType
import id.nerp.shared.dto.ResolveSyncConflictRequest
import id.nerp.shared.dto.RestoreBackupRequest
import id.nerp.shared.dto.RestoreBackupResultDto
import id.nerp.shared.dto.ReverseJournalRequest
import id.nerp.shared.dto.RevokeLicenseResponse
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesKpiDashboardDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesReturnDto
import id.nerp.shared.dto.SalesTargetDto
import id.nerp.shared.dto.SalesVisitLogDto
import id.nerp.shared.dto.SalesmanDto
import id.nerp.shared.dto.ScheduledReportDto
import id.nerp.shared.dto.StockAdjustmentDto
import id.nerp.shared.dto.StockBatchDto
import id.nerp.shared.dto.StockTransferDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SupplierPaymentDto
import id.nerp.shared.dto.SystemConfigDto
import id.nerp.shared.dto.TabularReportDto
import id.nerp.shared.dto.TaxInvoiceDto
import id.nerp.shared.dto.TaxSummaryReportDto
import id.nerp.shared.dto.TrialBalanceReportDto
import id.nerp.shared.dto.UnreconciledBankLineDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.UpdateEmployeeRequest
import id.nerp.shared.dto.UpdateProductRequest
import id.nerp.shared.dto.UpdateSystemConfigRequest
import id.nerp.shared.dto.UserDto
import id.nerp.shared.dto.UserProfileDto
import id.nerp.shared.dto.WarehouseDto
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.engine.cio.CIO
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.parameter
import io.ktor.client.request.post
import io.ktor.client.request.put
import io.ktor.client.request.setBody
import io.ktor.client.statement.readRawBytes
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.contentType
import io.ktor.serialization.kotlinx.json.json
import kotlinx.serialization.json.Json

class ApiClientException(
    val code: String,
    override val message: String,
    val statusCode: Int,
) : RuntimeException(message)

/**
 * Klien REST API NERP (Desktop -> Backend API v1).
 * Mengelola JWT access token + rotasi refresh token secara otomatis di memori sesi.
 */
class NerpApiClient(
    initialBaseUrl: String = System.getenv("NERP_API_BASE_URL") ?: "http://localhost:8080",
) : AutoCloseable {

    @Volatile
    private var baseUrl: String = initialBaseUrl.trim().trimEnd('/')

    private val jsonConfig = Json {
        ignoreUnknownKeys = true
        encodeDefaults = true
    }

    private val client = HttpClient(CIO) {
        install(ContentNegotiation) { json(jsonConfig) }
        install(HttpTimeout) {
            connectTimeoutMillis = 8_000
            requestTimeoutMillis = 20_000
        }
    }

    @Volatile
    private var accessToken: String? = null

    @Volatile
    private var refreshToken: String? = null

    fun currentBaseUrl(): String = baseUrl

    fun updateBaseUrl(newUrl: String) {
        val normalized = ServerUrlValidator.normalizeAndValidate(newUrl).getOrThrow()
        if (normalized != baseUrl) {
            baseUrl = normalized
            clearSession()
        }
    }

    fun clearSession() {
        accessToken = null
        refreshToken = null
    }

    suspend fun probeServer(candidateUrl: String, clientVersion: String): Pair<HealthResponse, CompatibilityResponse> {
        val normalized = ServerUrlValidator.normalizeAndValidate(candidateUrl).getOrThrow()
        val healthResp: HealthResponse = unwrap(client.get("$normalized/api/v1/system/health").body())
        val compatResp: CompatibilityResponse = unwrap(
            client.get("$normalized/api/v1/system/compatibility") {
                parameter("clientVersion", clientVersion)
            }.body(),
        )
        return healthResp to compatResp
    }

    suspend fun health(): HealthResponse =
        unwrap(client.get("$baseUrl/api/v1/system/health").body())

    suspend fun checkCompatibility(clientVersion: String): CompatibilityResponse =
        unwrap(
            client.get("$baseUrl/api/v1/system/compatibility") {
                parameter("clientVersion", clientVersion)
            }.body(),
        )

    suspend fun login(request: LoginRequest): LoginResponse {
        val resp = client.post("$baseUrl/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(request)
        }
        val envelope = resp.body<ApiResponse<LoginResponse>>()
        val data = unwrap(envelope, resp.status.value)
        accessToken = data.accessToken
        refreshToken = data.refreshToken
        return data
    }

    suspend fun logout() {
        val rt = refreshToken
        val at = accessToken
        runCatching {
            if (at != null) {
                client.post("$baseUrl/api/v1/auth/logout") {
                    header(HttpHeaders.Authorization, "Bearer $at")
                    contentType(ContentType.Application.Json)
                    setBody(LogoutRequest(refreshToken = rt))
                }
            }
        }
        clearSession()
    }

    suspend fun me(): UserProfileDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/auth/me") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body<ApiResponse<UserProfileDto>>()
    }

    suspend fun listBranches(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<BranchDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun createBranch(request: CreateBranchRequest): BranchDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/branches") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(request)
        }
        resp.status to resp.body<ApiResponse<BranchDto>>()
    }

    suspend fun listUsers(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<UserDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/admin/users") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun listRoles(): List<RoleDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/roles") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body<ApiResponse<List<RoleDto>>>()
    }

    suspend fun listAuditLogs(page: Int = 1, size: Int = 50): ApiResponse<List<AuditLogDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/admin/audit-logs") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
            }
            resp.status to resp.body()
        }

    // --- Phase 3: Master Data APIs ---
    suspend fun listProducts(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<ProductDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/master/products") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun createProduct(req: CreateProductRequest): ProductDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/products") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listCategories(): List<CategoryDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/categories?size=200") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun createCategory(req: CreateCategoryRequest): CategoryDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/categories") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listBrands(): List<BrandDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/brands?size=200") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun createBrand(req: CreateBrandRequest): BrandDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/brands") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listUoms(): List<UomDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/uoms?size=200") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listCustomerGroups(): List<CustomerGroupDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/customer-groups") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listCustomers(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<CustomerDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/master/customers") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun createCustomer(req: CreateCustomerRequest): CustomerDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/customers") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listSuppliers(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<SupplierDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun createSupplier(req: CreateSupplierRequest): SupplierDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/suppliers") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listWarehouses(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<WarehouseDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun createWarehouse(req: CreateWarehouseRequest): WarehouseDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/warehouses") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listDivisions(): List<DivisionDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/divisions") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listSalesmen(): ApiResponse<List<SalesmanDto>> = authenticatedEnvelope { token ->
        val resp = client.get("$baseUrl/api/v1/master/salesmen?size=200") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listRoutes(): List<DistributionRouteDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/routes") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listPromoGroups(): List<PromoGroupDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/promo-groups") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listPaymentMethods(): List<PaymentMethodDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/payment-methods") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun listChartOfAccounts(query: String? = null): List<ChartOfAccountDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/coa") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!query.isNullOrBlank()) parameter("q", query)
        }
        resp.status to resp.body()
    }

    suspend fun createChartOfAccount(req: CreateChartOfAccountRequest): ChartOfAccountDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/coa") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    // --- Phase 4: Operational Modules APIs ---
    suspend fun listStockBatches(): List<StockBatchDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/inventory/batches") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getInventoryValuation(): InventoryValuationSummaryDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/inventory/valuation") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listPurchaseOrders(): List<PurchaseOrderDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/purchasing/orders") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun approvePurchaseOrder(poId: String): PurchaseOrderDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/orders/$poId/approve") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listSalesOrders(): List<SalesOrderDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/sales/orders") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun approveSalesOrder(soId: String): SalesOrderDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sales/orders/$soId/approve") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listArLedgers(): List<ArLedgerDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/ar/ledgers") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getArAging(): AgingReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/ar/aging") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listApLedgers(): List<ApLedgerDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/ap/ledgers") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getApAging(): AgingReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/ap/aging") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    // --- Phase 5: Finance & Accounting APIs ---
    suspend fun listJournals(): List<JournalEntryDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/journals") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun createJournal(req: CreateJournalEntryRequest): JournalEntryDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/finance/journals") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun reverseJournal(journalId: String, req: ReverseJournalRequest): JournalEntryDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/finance/journals/$journalId/reverse") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listCashBankAccounts(): List<CashBankAccountDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/cash-accounts") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listCashBankTransactions(): List<CashBankTransactionDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/cash-transactions") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun createCashBankTransaction(req: CreateCashBankTxRequest, idempotencyKey: String? = null): CashBankTransactionDto =
        authenticated { token ->
            val resp = client.post("$baseUrl/api/v1/finance/cash-transactions") {
                header(HttpHeaders.Authorization, "Bearer $token")
                if (!idempotencyKey.isNullOrBlank()) header("Idempotency-Key", idempotencyKey)
                contentType(ContentType.Application.Json)
                setBody(req)
            }
            resp.status to resp.body()
        }

    suspend fun listReconciliations(): List<BankReconciliationDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/reconciliations") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listTaxInvoices(): List<TaxInvoiceDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/tax/invoices") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getTaxSummary(): TaxSummaryReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/tax/summary") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listAccountingPeriods(): List<AccountingPeriodDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/periods") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun closeAccountingPeriod(periodCode: String, req: CloseAccountingPeriodRequest): AccountingPeriodDto =
        authenticated { token ->
            val resp = client.post("$baseUrl/api/v1/finance/periods/$periodCode/close") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(req)
            }
            resp.status to resp.body()
        }

    suspend fun getTrialBalance(): TrialBalanceReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/reports/trial-balance") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getBalanceSheet(): BalanceSheetReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/reports/balance-sheet") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getProfitAndLoss(): ProfitAndLossReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/reports/profit-loss") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun getCashFlowStatement(): CashFlowStatementDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/reports/cash-flow") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    // --- Phase 6: Executive Dashboard, Sales KPI & BI Reporting APIs ---
    suspend fun getExecutiveDashboard(
        granularity: DashboardGranularity = DashboardGranularity.MONTHLY,
        branchId: String? = null,
    ): ExecutiveDashboardDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/dashboard/executive") {
            header(HttpHeaders.Authorization, "Bearer $token")
            parameter("granularity", granularity.name)
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun getSalesKpiDashboard(branchId: String? = null): SalesKpiDashboardDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/kpi/sales") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun generateBiReport(
        reportType: ReportType,
        branchId: String? = null,
        search: String? = null,
    ): TabularReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/reports/${reportType.name}") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
            if (!search.isNullOrBlank()) parameter("q", search)
        }
        resp.status to resp.body()
    }

    suspend fun listScheduledReports(): List<ScheduledReportDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/reports/schedules") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun exportBiReportBytes(
        reportType: ReportType,
        format: ReportExportFormat,
        branchId: String? = null,
        search: String? = null,
    ): ByteArray {
        suspend fun execute(token: String) = client.get("$baseUrl/api/v1/reports/${reportType.name}/export") {
            header(HttpHeaders.Authorization, "Bearer $token")
            parameter("format", format.name)
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
            if (!search.isNullOrBlank()) parameter("q", search)
        }
        val token = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi tidak aktif.", 401)
        var resp = execute(token)
        if (resp.status == HttpStatusCode.Unauthorized && refreshToken != null) {
            rotateRefreshToken()
            val refreshed = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi berakhir.", 401)
            resp = execute(refreshed)
        }
        if (resp.status != HttpStatusCode.OK) {
            throw ApiClientException("EXPORT_FAILED", "Gagal mengekspor laporan (${resp.status}).", resp.status.value)
        }
        return resp.readRawBytes()
    }

    // --- Phase 7: Module 10 (HRM) APIs ---
    suspend fun listPositions(): List<PositionDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/positions") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun createPosition(req: CreatePositionRequest): PositionDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/positions") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listEmployees(branchId: String? = null, search: String? = null): List<EmployeeDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/employees") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
            if (!search.isNullOrBlank()) parameter("search", search)
        }
        resp.status to resp.body()
    }

    suspend fun createEmployee(req: CreateEmployeeRequest): EmployeeDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/employees") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun getOrgStructure(branchId: String? = null): List<OrgBranchNodeDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/org-structure") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun listAttendances(branchId: String? = null): List<AttendanceDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/attendances") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun recordAttendance(req: RecordAttendanceRequest): AttendanceDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/attendances") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listLeaveRequests(branchId: String? = null): List<LeaveRequestDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/leaves") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun createLeaveRequest(req: CreateLeaveRequest): LeaveRequestDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/leaves") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun decideLeaveRequest(leaveId: String, approve: Boolean, notes: String? = null): LeaveRequestDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/leaves/$leaveId/decide") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(DecideLeaveRequest(approve, notes))
        }
        resp.status to resp.body()
    }

    suspend fun listPerformanceReviews(branchId: String? = null): List<PerformanceReviewDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/reviews") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun createPerformanceReview(req: CreatePerformanceReviewRequest): PerformanceReviewDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/reviews") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listPayrollRuns(branchId: String? = null): List<PayrollRunDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/hrm/payrolls") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun createPayrollRun(req: CreatePayrollRunRequest): PayrollRunDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/payrolls") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun postPayrollRun(payrollId: String, idempotencyKey: String): PayrollRunDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/hrm/payrolls/$payrollId/post") {
            header(HttpHeaders.Authorization, "Bearer $token")
            header("Idempotency-Key", idempotencyKey)
        }
        resp.status to resp.body()
    }

    // --- Phase 7: Module 12 (Backup/Restore, Sync, Configs, Sessions, Login History, Notifications) ---
    suspend fun listBackups(): List<BackupRecordDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/backups") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun createBackup(notes: String? = null): BackupRecordDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/backups") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(CreateBackupRequest(triggerType = "MANUAL", notes = notes))
        }
        resp.status to resp.body()
    }

    suspend fun verifyBackup(backupId: String): BackupVerificationResultDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/backups/$backupId/verify") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun restoreBackup(backupId: String, dryRunOnly: Boolean): RestoreBackupResultDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/backups/$backupId/restore") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(RestoreBackupRequest(confirmRestore = !dryRunOnly, dryRunOnly = dryRunOnly))
        }
        resp.status to resp.body()
    }

    suspend fun listSyncEvents(branchId: String? = null): List<OfflineSyncEventDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/sync/events") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun pushOfflineSync(req: OfflineSyncPushBatchRequest): OfflineSyncPushResultDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sync/push") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun resolveSyncConflict(eventId: String, action: ConflictResolutionAction, notes: String? = null): OfflineSyncEventDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sync/events/$eventId/resolve") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(ResolveSyncConflictRequest(action, notes))
        }
        resp.status to resp.body()
    }

    suspend fun listSystemConfigs(): List<SystemConfigDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/configs") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun updateSystemConfig(key: String, value: String): SystemConfigDto = authenticated { token ->
        val resp = client.put("$baseUrl/api/v1/admin/configs/$key") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(UpdateSystemConfigRequest(value))
        }
        resp.status to resp.body()
    }

    suspend fun listActiveSessions(): List<ActiveSessionDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/sessions") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun revokeSession(familyId: String): Map<String, Int> = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/sessions/$familyId/revoke") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listLoginHistories(): List<LoginHistoryDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/login-history") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun listNotifications(branchId: String? = null): List<NotificationItemDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/notifications") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun getActiveLicense(): ActiveLicenseSummaryDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/license/active") { header(HttpHeaders.Authorization, "Bearer $token") }
        resp.status to resp.body()
    }

    suspend fun activateLicense(req: ActivateLicenseRequest): LicenseStatusDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/license/activate") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    // --- Wave 3: Complete Admin, Master Data, Finance, HRM, & BI APIs ---
    suspend fun createUser(req: CreateUserRequest): UserDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/users") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun revokeLicense(licenseId: String): RevokeLicenseResponse = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/license/$licenseId/revoke") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun purgeExpiredBackups(): Map<String, Int> = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/backups/purge-expired") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun updateProduct(productId: String, req: UpdateProductRequest): ProductDto = authenticated { token ->
        val resp = client.put("$baseUrl/api/v1/master/products/$productId") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listProductPrices(productId: String): List<ProductPriceDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/products/$productId/prices") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun createProductPrice(req: CreateProductPriceRequest): ProductPriceDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/prices") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createDivision(req: CreateDivisionRequest): DivisionDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/divisions") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listDepartments(): List<DepartmentDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/master/departments") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun createDepartment(req: CreateDepartmentRequest): DepartmentDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/departments") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createSalesman(req: CreateSalesmanRequest): SalesmanDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/salesmen") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createRoute(req: CreateDistributionRouteRequest): DistributionRouteDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/routes") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createPromoGroup(req: CreatePromoGroupRequest): PromoGroupDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/promo-groups") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createPaymentMethod(req: CreatePaymentMethodRequest): PaymentMethodDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/master/payment-methods") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun getJournalById(journalId: String): JournalEntryDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/journals/$journalId") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun createAccountingPeriod(req: CreateAccountingPeriodRequest): AccountingPeriodDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/finance/periods") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createCashBankAccount(req: CreateCashBankAccountRequest): CashBankAccountDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/finance/cash-accounts") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun listUnreconciledBankLines(cashBankAccountId: String, asOfDate: String? = null): List<UnreconciledBankLineDto> =
        authenticated { token ->
            val resp = client.get("$baseUrl/api/v1/finance/cash-accounts/$cashBankAccountId/unreconciled-lines") {
                header(HttpHeaders.Authorization, "Bearer $token")
                if (!asOfDate.isNullOrBlank()) parameter("asOfDate", asOfDate)
            }
            resp.status to resp.body()
        }

    suspend fun createBankReconciliation(req: CreateBankReconciliationRequest): BankReconciliationDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/finance/reconciliations") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createManualTaxInvoice(req: CreateTaxInvoiceRequest): TaxInvoiceDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/finance/tax/invoices") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun getGeneralLedger(
        coaId: String,
        branchId: String? = null,
        dateFrom: String? = null,
        dateTo: String? = null,
    ): GeneralLedgerReportDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/finance/reports/general-ledger") {
            header(HttpHeaders.Authorization, "Bearer $token")
            parameter("coaId", coaId)
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
            if (!dateFrom.isNullOrBlank()) parameter("dateFrom", dateFrom)
            if (!dateTo.isNullOrBlank()) parameter("dateTo", dateTo)
        }
        resp.status to resp.body()
    }

    suspend fun updateEmployee(employeeId: String, req: UpdateEmployeeRequest): EmployeeDto = authenticated { token ->
        val resp = client.put("$baseUrl/api/v1/hrm/employees/$employeeId") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun upsertSalesTarget(req: CreateSalesTargetRequest): SalesTargetDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/kpi/targets") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createSalesVisitLog(req: CreateSalesVisitLogRequest): SalesVisitLogDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/kpi/visits") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createScheduledReport(req: CreateScheduledReportRequest): ScheduledReportDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/reports/schedules") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun triggerScheduledReportNow(scheduleId: String): ReportExecutionLogDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/reports/schedules/$scheduleId/run") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    // --- Wave 4: Complete Core Operational Transactions (M03-M07) ---

    suspend fun getStockCard(
        warehouseId: String,
        productId: String,
        page: Int = 1,
        size: Int = 50,
    ): ApiResponse<List<InventoryLedgerDto>> = authenticatedEnvelope { token ->
        val resp = client.get("$baseUrl/api/v1/inventory/stock-card") {
            header(HttpHeaders.Authorization, "Bearer $token")
            parameter("warehouseId", warehouseId)
            parameter("productId", productId)
            parameter("page", page)
            parameter("size", size)
        }
        resp.status to resp.body()
    }

    suspend fun createStockTransfer(req: CreateStockTransferRequest): StockTransferDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/inventory/transfers") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createStockAdjustment(req: CreateStockAdjustmentRequest): StockAdjustmentDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/inventory/adjustments") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createPurchaseRequisition(req: CreatePurchaseRequisitionRequest): PurchaseRequisitionDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/requisitions") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun approvePurchaseRequisition(prId: String): PurchaseRequisitionDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/requisitions/$prId/approve") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun createPurchaseOrder(req: CreatePurchaseOrderRequest): PurchaseOrderDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/orders") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createGoodsReceipt(req: CreateGoodsReceiptRequest): GoodsReceiptDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/goods-receipts") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createPurchaseInvoice(req: CreatePurchaseInvoiceRequest): PurchaseInvoiceDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/invoices") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createPurchaseReturn(req: CreatePurchaseReturnRequest): PurchaseReturnDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/purchasing/returns") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createSalesOrder(req: CreateSalesOrderRequest): SalesOrderDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sales/orders") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createDeliveryOrder(req: CreateDeliveryOrderRequest): DeliveryOrderDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sales/deliveries") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createSalesInvoice(req: CreateSalesInvoiceRequest): SalesInvoiceDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sales/invoices") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createSalesReturn(req: CreateSalesReturnRequest): SalesReturnDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/sales/returns") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun createCustomerPayment(
        req: CreateCustomerPaymentRequest,
        idempotencyKey: String,
    ): CustomerPaymentDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/ar/payments") {
            header(HttpHeaders.Authorization, "Bearer $token")
            header("Idempotency-Key", idempotencyKey)
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun clearGiro(giroId: String): Map<String, String> = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/ar/giros/$giroId/clear") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun bounceGiro(giroId: String, reason: String? = null): Map<String, String> = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/ar/giros/$giroId/bounce") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!reason.isNullOrBlank()) parameter("reason", reason)
        }
        resp.status to resp.body()
    }

    suspend fun createSupplierPayment(
        req: CreateSupplierPaymentRequest,
        idempotencyKey: String,
    ): SupplierPaymentDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/ap/payments") {
            header(HttpHeaders.Authorization, "Bearer $token")
            header("Idempotency-Key", idempotencyKey)
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    // --- Phase B: Frappe Desk Productivity APIs ---

    suspend fun deskSearch(query: String, limit: Int = 24): List<DeskSearchResultDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/desk/search") {
            header(HttpHeaders.Authorization, "Bearer $token")
            parameter("q", query)
            parameter("limit", limit)
        }
        resp.status to resp.body()
    }

    suspend fun getDocumentTimeline(entityType: String, entityId: String): List<DocumentTimelineEntryDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/desk/timeline/$entityType/$entityId") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body()
    }

    suspend fun addDocumentComment(req: CreateDocumentCommentRequest): DocumentTimelineEntryDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/desk/comments") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun getPrintProfile(branchId: String? = null): CompanyPrintProfileDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/desk/print-profile") {
            header(HttpHeaders.Authorization, "Bearer $token")
            if (!branchId.isNullOrBlank()) parameter("branchId", branchId)
        }
        resp.status to resp.body()
    }

    suspend fun upsertPrintProfile(req: UpsertPrintProfileRequest): CompanyPrintProfileDto = authenticated { token ->
        val resp = client.put("$baseUrl/api/v1/desk/print-profile") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    suspend fun downloadDocumentPdfBytes(docType: PrintableDocType, id: String): ByteArray =
        authenticatedBytes("PDF_FAILED") { token ->
            client.get("$baseUrl/api/v1/documents/${docType.name}/$id/pdf") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }
        }

    suspend fun downloadImportTemplateBytes(entity: BulkImportEntity): ByteArray =
        authenticatedBytes("TEMPLATE_FAILED") { token ->
            client.get("$baseUrl/api/v1/import/${entity.name}/template") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }
        }

    suspend fun uploadBulkImport(entity: BulkImportEntity, req: BulkImportUploadRequest): BulkImportResultDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/import/${entity.name}") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(req)
        }
        resp.status to resp.body()
    }

    private suspend fun authenticatedBytes(
        errorCode: String,
        call: suspend (String) -> io.ktor.client.statement.HttpResponse,
    ): ByteArray {
        val token = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi tidak aktif.", 401)
        var resp = call(token)
        if (resp.status == HttpStatusCode.Unauthorized && refreshToken != null) {
            rotateRefreshToken()
            val refreshed = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi berakhir.", 401)
            resp = call(refreshed)
        }
        if (resp.status != HttpStatusCode.OK) {
            throw ApiClientException(errorCode, "Gagal mengunduh file dari server (${resp.status}).", resp.status.value)
        }
        return resp.readRawBytes()
    }

    private suspend fun <T> authenticated(call: suspend (String) -> Pair<HttpStatusCode, ApiResponse<T>>): T {
        val envelope = authenticatedEnvelope(call)
        return unwrap(envelope)
    }

    private suspend fun <T> authenticatedEnvelope(
        call: suspend (String) -> Pair<HttpStatusCode, ApiResponse<T>>,
    ): ApiResponse<T> {
        val token = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi tidak aktif.", 401)
        var (status, body) = call(token)
        if (status == HttpStatusCode.Unauthorized && refreshToken != null) {
            rotateRefreshToken()
            val refreshed = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi berakhir.", 401)
            val retried = call(refreshed)
            status = retried.first
            body = retried.second
        }
        return assertSuccess(body, status.value)
    }

    private suspend fun rotateRefreshToken() {
        val rt = refreshToken ?: return
        val resp = client.post("$baseUrl/api/v1/auth/refresh") {
            contentType(ContentType.Application.Json)
            setBody(RefreshTokenRequest(rt))
        }
        val envelope = resp.body<ApiResponse<LoginResponse>>()
        val rotated = unwrap(envelope, resp.status.value)
        accessToken = rotated.accessToken
        refreshToken = rotated.refreshToken
    }

    private fun <T> assertSuccess(envelope: ApiResponse<T>, statusCode: Int = 200): ApiResponse<T> {
        if (!envelope.success) {
            val err = envelope.error
            throw ApiClientException(
                code = err?.code ?: "API_ERROR",
                message = err?.message ?: "Permintaan gagal.",
                statusCode = statusCode,
            )
        }
        return envelope
    }

    private fun <T> unwrap(envelope: ApiResponse<T>, statusCode: Int = 200): T {
        val ok = assertSuccess(envelope, statusCode)
        return ok.data ?: throw ApiClientException(
            code = "API_ERROR",
            message = "Gagal memproses respons server.",
            statusCode = statusCode,
        )
    }

    override fun close() {
        client.close()
    }
}
