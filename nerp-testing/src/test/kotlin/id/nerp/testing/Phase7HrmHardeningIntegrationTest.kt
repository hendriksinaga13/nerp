package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.license.LicenseCrypto
import id.nerp.license.LicensePayload
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.ActivateLicenseRequest
import id.nerp.shared.dto.ActiveSessionDto
import id.nerp.shared.dto.AttendanceDto
import id.nerp.shared.dto.AttendanceStatus
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BackupStatus
import id.nerp.shared.dto.BackupVerificationResultDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CashBankAccountType
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CloseAccountingPeriodRequest
import id.nerp.shared.dto.ConflictResolutionAction
import id.nerp.shared.dto.CreateAccountingPeriodRequest
import id.nerp.shared.dto.CreateBackupRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreateLeaveRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreatePerformanceReviewRequest
import id.nerp.shared.dto.CreatePositionRequest
import id.nerp.shared.dto.CreateProductPriceRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.DecideLeaveRequest
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.EmploymentEventType
import id.nerp.shared.dto.EmploymentHistoryDto
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.LeaveRequestDto
import id.nerp.shared.dto.LeaveStatus
import id.nerp.shared.dto.LeaveType
import id.nerp.shared.dto.LicenseStatusDto
import id.nerp.shared.dto.LoginHistoryDto
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.NotificationItemDto
import id.nerp.shared.dto.OfflineSalesOrderPayload
import id.nerp.shared.dto.OfflineSyncEventDto
import id.nerp.shared.dto.OfflineSyncPushBatchRequest
import id.nerp.shared.dto.OfflineSyncPushItemRequest
import id.nerp.shared.dto.OfflineSyncPushResultDto
import id.nerp.shared.dto.OrgBranchNodeDto
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PayrollStatus
import id.nerp.shared.dto.PerformanceReviewDto
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.ProfitAndLossReportDto
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.RecordAttendanceRequest
import id.nerp.shared.dto.RefreshTokenRequest
import id.nerp.shared.dto.ResolveSyncConflictRequest
import id.nerp.shared.dto.RestoreBackupRequest
import id.nerp.shared.dto.RestoreBackupResultDto
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SyncEntityType
import id.nerp.shared.dto.SyncEventStatus
import id.nerp.shared.dto.SystemConfigDto
import id.nerp.shared.dto.TrialBalanceReportDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.UpdateEmployeeRequest
import id.nerp.shared.dto.UpdateSystemConfigRequest
import id.nerp.shared.dto.WarehouseDto
import id.nerp.shared.dto.WarehouseType
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.booleans.shouldBeFalse
import io.kotest.matchers.booleans.shouldBeTrue
import io.kotest.matchers.collections.shouldNotBeEmpty
import io.kotest.matchers.ints.shouldBeGreaterThanOrEqual
import io.kotest.matchers.longs.shouldBeGreaterThan
import io.kotest.matchers.longs.shouldBeLessThan
import io.kotest.matchers.nulls.shouldNotBeNull
import io.kotest.matchers.shouldBe
import io.kotest.matchers.string.shouldContain
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.post
import io.ktor.client.request.put
import io.ktor.client.request.setBody
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.contentType
import io.ktor.serialization.kotlinx.json.json
import io.ktor.server.testing.testApplication
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import org.testcontainers.containers.PostgreSQLContainer
import java.io.File
import java.nio.file.Files
import java.time.Instant
import java.util.UUID

/**
 * Integration Test Suite Phase 7 — Modules 10 & 12 Enterprise Hardening:
 * 1. Module 10 HRM End-to-End (Positions, Employees + Optimistic Locking + History, Org Tree, Attendance, Leave, Reviews, Payroll + Auto-Journal + Closed-Period Lock)
 * 2. Offline Synchronization & Conflict Resolution Engine (Mandatory Test #15 & ADR-003 + SQLDelight LocalCacheStore)
 * 3. AES-256-GCM Encrypted Backup, Tamper Detection, & Verified Full ACID Restore (Mandatory Test #16)
 * 4. System Hardening (Configs, Session Revoke, Login History, Notifications, License Lifecycle, Least-Privilege RBAC, SQLi Safety, & 40-Coroutine Concurrent Load Test)
 */
class Phase7HrmHardeningIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_p7_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()
    val tempBackupDir: File = Files.createTempDirectory("nerp-p7-backups").toFile()
    val json = Json { ignoreUnknownKeys = true; encodeDefaults = true }

    var hoId = ""
    var prodId = ""
    var pcsId = ""
    var whId = ""
    var custId = ""
    var emp1Id = ""

    beforeSpec {
        postgres.start()
        dataSource = HikariDataSource(
            HikariConfig().apply {
                jdbcUrl = postgres.jdbcUrl
                username = postgres.username
                password = postgres.password
                driverClassName = "org.postgresql.Driver"
                maximumPoolSize = 20
            },
        )
    }

    afterSpec {
        dataSource?.close()
        postgres.stop()
        tempBackupDir.deleteRecursively()
    }

    fun testConfig() = ServerConfig(
        host = "127.0.0.1",
        port = 0,
        dbUrl = postgres.jdbcUrl,
        dbUser = postgres.username,
        dbPassword = postgres.password,
        dbPoolSize = 15,
        jwtSecret = "test-nerp-p7-jwt-signing-secret-must-be-at-least-32-chars-long!",
        jwtIssuer = "nerp-server-test",
        jwtAudience = "nerp-desktop-test",
        accessTokenTtlSeconds = 900,
        refreshTokenTtlDays = 7,
        licensePublicKeyBase64 = keyPair.publicKeyBase64,
        seedAdminPassword = "AdminNerp#2026",
        loginRateLimitPerMinute = 5000,
        backupMasterKey = "test-master-key-aes-256-gcm-enterprise-recovery-secret-key!",
        backupStorageDir = tempBackupDir.absolutePath,
    )

    fun io.ktor.server.testing.ApplicationTestBuilder.jsonClient(): HttpClient = createClient {
        install(ContentNegotiation) { json(json) }
    }

    suspend fun HttpClient.loginAs(username: String, password: String): LoginResponse =
        post("/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(LoginRequest(username, password, deviceFingerprint = "dev-p7-$username"))
        }.body<ApiResponse<LoginResponse>>().data!!

    test("1. Module 10 HRM End-to-End: Karyawan, Optimistic Lock, Riwayat, Cuti, Review, & Payroll Auto-Journal (GL/P&L + Period Lock)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val login = client.loginAs("admin", "AdminNerp#2026")
            val bearer = "Bearer ${login.accessToken}"
            hoId = login.user.branches.first().id

            // Seed opening Bank balance so Cash/Bank is funded
            val coas = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!.associateBy { it.code }
            client.post("/api/v1/finance/cash-accounts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCashBankAccountRequest(hoId, "BNK-HR", "Bank Operasional Payroll", CashBankAccountType.BANK, coaId = coas["1-1200"]!!.id, openingBalance = Money.of("50000000"), openingDate = "2026-05-01"))
            }.status shouldBe HttpStatusCode.Created

            // Create custom Position & list seeded Positions
            val customPos = client.post("/api/v1/hrm/positions") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePositionRequest("DEV", "Software Engineer ERP", 7, Money.of("8000000"), Money.of("18000000")))
            }.body<ApiResponse<PositionDto>>().data!!

            val positions = client.get("/api/v1/hrm/positions") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PositionDto>>>().data!!
            positions.size shouldBeGreaterThanOrEqual 6

            // Create Employee (Base = 8,650,000 -> hourly 50,000 -> 4h OT = 300,000; Allowance = 1,050,000 -> Gross = 10,000,000; PPh21 5% = 500,000; Net = 9,500,000)
            val emp = client.post("/api/v1/hrm/employees") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateEmployeeRequest(
                        employeeNo = "EMP-2026-001",
                        fullName = "Rina Kartika",
                        email = "rina@nerp.local",
                        branchId = hoId,
                        positionId = customPos.id,
                        hireDate = "2026-01-15",
                        baseSalary = Money.of("8650000"),
                        defaultAllowance = Money.of("1050000"),
                        taxRatePercent = "5.0000",
                    ),
                )
            }.body<ApiResponse<EmployeeDto>>().data!!
            emp1Id = emp.id
            emp.version shouldBe 0L

            // Update Employee (Optimistic Locking check + Employment History append)
            val updatedEmp = client.put("/api/v1/hrm/employees/${emp.id}") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(UpdateEmployeeRequest(version = 0L, phone = "08123456789", baseSalary = Money.of("8650000"), positionId = positions.first { it.code == "BM" }.id, changeNotes = "Promosi Branch Manager"))
            }.body<ApiResponse<EmployeeDto>>().data!!
            updatedEmp.version shouldBe 1L

            // Stale version update must fail 409 CONCURRENCY_VERSION_MISMATCH
            val staleResp = client.put("/api/v1/hrm/employees/${emp.id}") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(UpdateEmployeeRequest(version = 0L, phone = "08999"))
            }
            staleResp.status shouldBe HttpStatusCode.Conflict
            staleResp.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.CONCURRENCY_VERSION_MISMATCH.name

            // Verify Employment Histories contain HIRED & PROMOTED
            val histories = client.get("/api/v1/hrm/employees/${emp.id}/histories") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<EmploymentHistoryDto>>>().data!!
            histories.map { it.eventType }.toSet() shouldBe setOf(EmploymentEventType.HIRED, EmploymentEventType.PROMOTED)

            // Org structure tree
            val org = client.get("/api/v1/hrm/org-structure") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<OrgBranchNodeDto>>>().data!!
            org.first().headcount shouldBe 1

            // Attendance with 4 hours overtime in May 2026
            val att = client.post("/api/v1/hrm/attendances") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(RecordAttendanceRequest(emp.id, "2026-05-05", AttendanceStatus.PRESENT, "08:00", "21:00", overtimeHours = "4.00"))
            }.body<ApiResponse<AttendanceDto>>().data!!
            att.overtimeHours shouldBe "4.00"

            // Leave Request & Approval
            val leave = client.post("/api/v1/hrm/leaves") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateLeaveRequest(emp.id, LeaveType.ANNUAL, "2026-05-12", "2026-05-13", "Keperluan keluarga"))
            }.body<ApiResponse<LeaveRequestDto>>().data!!
            leave.totalDays shouldBe 2

            val decided = client.post("/api/v1/hrm/leaves/${leave.id}/decide") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(DecideLeaveRequest(approve = true, notes = "Disetujui"))
            }.body<ApiResponse<LeaveRequestDto>>().data!!
            decided.status shouldBe LeaveStatus.APPROVED

            // Performance Review
            val review = client.post("/api/v1/hrm/reviews") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePerformanceReviewRequest(emp.id, "Q2-2026", "92.50", strengths = "Kepemimpinan kuat"))
            }.body<ApiResponse<PerformanceReviewDto>>().data!!
            review.rating shouldBe "OUTSTANDING"

            // Create Draft Payroll Run for May 2026
            val draftRun = client.post("/api/v1/hrm/payrolls") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePayrollRunRequest(hoId, 2026, 5, "2026-05-25", notes = "Payroll Mei 2026"))
            }.body<ApiResponse<PayrollRunDto>>().data!!
            draftRun.status shouldBe PayrollStatus.DRAFT
            draftRun.totalGross shouldBe Money.of("10000000")
            draftRun.totalTax shouldBe Money.of("500000")
            draftRun.totalNet shouldBe Money.of("9500000")

            // Post Payroll Run -> Auto-Journal Dr 6-1000 (10M), Cr 2-1600 (500k), Cr 1-1200 (9.5M)
            val postedRun = client.post("/api/v1/hrm/payrolls/${draftRun.id}/post") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "payroll-post-may-2026")
            }.body<ApiResponse<PayrollRunDto>>().data!!
            postedRun.status shouldBe PayrollStatus.POSTED
            postedRun.journalEntryId.shouldNotBeNull()

            // Duplicate post without same idempotency key must be rejected 409 PAYROLL_ALREADY_POSTED
            val dupPost = client.post("/api/v1/hrm/payrolls/${draftRun.id}/post") {
                header(HttpHeaders.Authorization, bearer)
            }
            dupPost.status shouldBe HttpStatusCode.Conflict
            dupPost.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.PAYROLL_ALREADY_POSTED.name

            // Verify Trial Balance is balanced & Profit & Loss reflects exact 10,000,000 salary expense
            val tb = client.get("/api/v1/finance/reports/trial-balance?dateFrom=2026-05-01&dateTo=2026-05-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<TrialBalanceReportDto>>().data!!
            tb.balanced.shouldBeTrue()

            val pnl = client.get("/api/v1/finance/reports/profit-loss?dateFrom=2026-05-01&dateTo=2026-05-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ProfitAndLossReportDto>>().data!!
            pnl.totalExpenses shouldBe Money.of("10000000")

            // Verify Closed Accounting Period blocks Payroll Posting!
            client.post("/api/v1/finance/periods") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateAccountingPeriodRequest(2026, 6))
            }.status shouldBe HttpStatusCode.Created
            client.post("/api/v1/finance/periods/2026-06/close") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CloseAccountingPeriodRequest(branchId = hoId, notes = "Tutup periode Juni"))
            }.status shouldBe HttpStatusCode.OK

            val juneDraft = client.post("/api/v1/hrm/payrolls") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePayrollRunRequest(hoId, 2026, 6, "2026-06-25"))
            }.body<ApiResponse<PayrollRunDto>>().data!!

            val closedPost = client.post("/api/v1/hrm/payrolls/${juneDraft.id}/post") {
                header(HttpHeaders.Authorization, bearer)
            }
            closedPost.status shouldBe HttpStatusCode.Conflict
            closedPost.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.ACCOUNTING_PERIOD_CLOSED.name
        }
    }

    test("2. Offline Synchronization & Conflict Resolution (Mandatory Test #15 & ADR-003 + SQLDelight Outbox)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val bearer = "Bearer ${client.loginAs("admin", "AdminNerp#2026").accessToken}"

            // Seed product, warehouse, customer, supplier & 10 PCS initial stock at sell price 25,000
            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            pcsId = uoms["PCS"]!!.id
            val retailGrp = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!.first { it.code == "RETAIL" }.id

            val cat = client.post("/api/v1/master/categories") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCategoryRequest("SYNC-CAT", "Offline Test Cat"))
            }.body<ApiResponse<CategoryDto>>().data!!
            val brand = client.post("/api/v1/master/brands") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBrandRequest("SYNC-BR", "Offline Test Brand"))
            }.body<ApiResponse<BrandDto>>().data!!
            val prod = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "SKU-SYNC-01", name = "Beras Premium Offline", categoryId = cat.id, brandId = brand.id,
                        defaultBuyPrice = Money.of("18000"), defaultSellPrice = Money.of("25000"),
                        uoms = listOf(
                            ProductUomDto(uomId = pcsId, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = uoms["BOX"]!!.id, level = 2, baseMultiplier = "10", isBase = false),
                            ProductUomDto(uomId = uoms["CTN"]!!.id, level = 3, baseMultiplier = "100", isBase = false),
                        ),
                    ),
                )
            }.body<ApiResponse<ProductDto>>().data!!
            prodId = prod.id

            whId = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(hoId, "GDG-SYNC", "Gudang Sync", WarehouseType.MAIN))
            }.body<ApiResponse<WarehouseDto>>().data!!.id

            val supplier = client.post("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSupplierRequest("SUP-SYNC", "PT Pemasok Sync", paymentTermDays = 30))
            }.body<ApiResponse<SupplierDto>>().data!!

            custId = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("CUST-SYNC", "Toko Offline Mandiri", retailGrp, hoId, creditLimit = Money.of("50000000"), creditDays = 14))
            }.body<ApiResponse<CustomerDto>>().data!!.id

            // Receive 10 PCS into stock
            val po = client.post("/api/v1/purchasing/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePurchaseOrderRequest(branchId = hoId, warehouseId = whId, supplierId = supplier.id, orderDate = "2026-05-02", items = listOf(PurchaseOrderItemRequest(prodId, pcsId, "10", Money.of("18000")))))
            }.body<ApiResponse<PurchaseOrderDto>>().data!!
            client.post("/api/v1/purchasing/goods-receipts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateGoodsReceiptRequest(purchaseOrderId = po.id, receiptDate = "2026-05-02", supplierDeliveryNo = "SJ-SYNC", items = listOf(GoodsReceiptItemRequest(po.items.first().id, "10", "B-SYNC-1", "2027-06-01"))))
            }.status shouldBe HttpStatusCode.Created

            // Enqueue 4 realistic offline operations into desktop SQLDelight LocalCacheStore
            LocalCacheStore.openInMemory().use { cache ->
                // Item 1: Valid Taking Order (qty 3, exact price 25,000) -> expected SYNCED
                val validPayload = json.encodeToString(
                    OfflineSalesOrderPayload(
                        orderRequest = CreateSalesOrderRequest(hoId, whId, custId, orderType = SalesOrderType.TAKING_ORDER, orderDate = "2026-05-10", items = listOf(SalesOrderItemRequest(prodId, pcsId, "3"))),
                        clientCapturedUnitPrices = mapOf(prodId to Money.of("25000")),
                    ),
                )
                val out1 = cache.enqueueOfflineOperation("sync-idem-ok-1", SyncEntityType.OFFLINE_TAKING_ORDER.name, validPayload)

                // Item 2: Stale offline price (captured 25,000, but server updates price to 28,000!) -> expected CONFLICT_REVIEW
                val stalePricePayload = json.encodeToString(
                    OfflineSalesOrderPayload(
                        orderRequest = CreateSalesOrderRequest(hoId, whId, custId, orderType = SalesOrderType.TAKING_ORDER, orderDate = "2026-05-10", items = listOf(SalesOrderItemRequest(prodId, pcsId, "2"))),
                        clientCapturedUnitPrices = mapOf(prodId to Money.of("25000")),
                    ),
                )
                val out2 = cache.enqueueOfflineOperation("sync-idem-price-2", SyncEntityType.OFFLINE_TAKING_ORDER.name, stalePricePayload)

                // Item 3: Exceeds warehouse stock (qty 50 > 7 remaining) -> expected CONFLICT_REVIEW (zero silent negative stock!)
                val lowStockPayload = json.encodeToString(
                    OfflineSalesOrderPayload(
                        orderRequest = CreateSalesOrderRequest(hoId, whId, custId, orderType = SalesOrderType.TAKING_ORDER, orderDate = "2026-05-10", items = listOf(SalesOrderItemRequest(prodId, pcsId, "50"))),
                        clientCapturedUnitPrices = mapOf(prodId to Money.of("28000")),
                    ),
                )
                val out3 = cache.enqueueOfflineOperation("sync-idem-stock-3", SyncEntityType.OFFLINE_TAKING_ORDER.name, lowStockPayload)

                // Item 4: Forbidden offline posting (SALES_INVOICE) -> expected REJECTED_FORBIDDEN
                val out4 = cache.enqueueOfflineOperation("sync-idem-forbid-4", SyncEntityType.SALES_INVOICE.name, """{"forbid":true}""")

                cache.countPendingSync() shouldBe 4L

                // First push Item 1 while price is still 25,000 -> SYNCED
                val push1 = client.post("/api/v1/sync/push") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        OfflineSyncPushBatchRequest(
                            deviceId = "TABLET-SALES-01",
                            items = listOf(OfflineSyncPushItemRequest(out1, "sync-idem-ok-1", SyncEntityType.OFFLINE_TAKING_ORDER, hoId, validPayload)),
                        ),
                    )
                }.body<ApiResponse<OfflineSyncPushResultDto>>().data!!
                push1.syncedCount shouldBe 1
                push1.events.first().resultingDocumentNo.shouldNotBeNull()
                cache.updateOutboxStatus(out1, "SYNCED")

                // Replay Item 1 with same Idempotency-Key -> DUPLICATE_IDEMPOTENT (no duplicate order!)
                val replay = client.post("/api/v1/sync/push") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        OfflineSyncPushBatchRequest(
                            deviceId = "TABLET-SALES-01",
                            items = listOf(OfflineSyncPushItemRequest(out1, "sync-idem-ok-1", SyncEntityType.OFFLINE_TAKING_ORDER, hoId, validPayload)),
                        ),
                    )
                }.body<ApiResponse<OfflineSyncPushResultDto>>().data!!
                replay.duplicateCount shouldBe 1
                replay.events.first().status shouldBe SyncEventStatus.DUPLICATE_IDEMPOTENT

                // Now server changes authoritative price to 28,000 (simulating price update while salesman was offline)
                client.post("/api/v1/master/prices") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(CreateProductPriceRequest(prodId, pcsId, PriceType.SELL, branchId = hoId, unitPrice = Money.of("28000"), effectiveFrom = "2026-05-01"))
                }.status shouldBe HttpStatusCode.Created

                // Push remaining 3 items from SQLDelight outbox!
                val remaining = cache.getPendingOutboxItems()
                remaining.size shouldBe 3
                val batchRes = client.post("/api/v1/sync/push") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        OfflineSyncPushBatchRequest(
                            deviceId = "TABLET-SALES-01",
                            items = remaining.map {
                                OfflineSyncPushItemRequest(it.id, it.idempotencyKey, SyncEntityType.valueOf(it.entityType), hoId, it.payloadJson)
                            },
                        ),
                    )
                }.body<ApiResponse<OfflineSyncPushResultDto>>().data!!

                batchRes.conflictCount shouldBe 2
                batchRes.rejectedCount shouldBe 1

                val priceConflict = batchRes.events.first { it.idempotencyKey == "sync-idem-price-2" }
                priceConflict.status shouldBe SyncEventStatus.CONFLICT_REVIEW
                priceConflict.conflictReason!! shouldContain "PRICE_CHANGED"

                val stockConflict = batchRes.events.first { it.idempotencyKey == "sync-idem-stock-3" }
                stockConflict.status shouldBe SyncEventStatus.CONFLICT_REVIEW
                stockConflict.conflictReason!! shouldContain "INSUFFICIENT_STOCK"

                val forbiddenEv = batchRes.events.first { it.idempotencyKey == "sync-idem-forbid-4" }
                forbiddenEv.status shouldBe SyncEventStatus.REJECTED_FORBIDDEN

                // Explicitly resolve price conflict -> ACCEPT_SERVER_PRICE -> creates real SalesOrder at 28,000!
                val resolvedPrice = client.post("/api/v1/sync/events/${priceConflict.id}/resolve") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(ResolveSyncConflictRequest(ConflictResolutionAction.ACCEPT_SERVER_PRICE, "Pelanggan setuju harga baru"))
                }.body<ApiResponse<OfflineSyncEventDto>>().data!!
                resolvedPrice.status shouldBe SyncEventStatus.SYNCED
                resolvedPrice.resultingDocumentNo.shouldNotBeNull()
                cache.updateOutboxStatus(out2, "SYNCED")

                // Explicitly resolve stock conflict -> DISCARD_LOCAL
                val discarded = client.post("/api/v1/sync/events/${stockConflict.id}/resolve") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(ResolveSyncConflictRequest(ConflictResolutionAction.DISCARD_LOCAL, "Stok gudang tidak cukup"))
                }.body<ApiResponse<OfflineSyncEventDto>>().data!!
                discarded.status shouldBe SyncEventStatus.RESOLVED_DISCARDED
                cache.updateOutboxStatus(out3, "SYNCED")
                cache.updateOutboxStatus(out4, "FAILED", "Forbidden offline")
                cache.countPendingSync() shouldBe 0L
            }
        }
    }

    test("3. Encrypted Database Backup (AES-256-GCM), Tamper Detection, & Verified Full ACID Restore (Mandatory Test #16)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val bearer = "Bearer ${client.loginAs("admin", "AdminNerp#2026").accessToken}"

            // 1. Create AES-256-GCM Encrypted Backup
            val backup = client.post("/api/v1/admin/backups") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBackupRequest("MANUAL", retentionDays = 30, notes = "Pre-disaster snapshot"))
            }.body<ApiResponse<BackupRecordDto>>().data!!

            backup.encryptionAlg shouldBe "AES-256-GCM"
            backup.schemaVersion shouldBe "010"
            backup.fileSizeBytes shouldBeGreaterThan 100L
            backup.tableCounts["employees"] shouldBe 1
            backup.tableCounts["payroll_runs"] shouldBe 2

            // Verify raw encrypted file on disk does NOT leak plaintext business data!
            val backupFile = File(tempBackupDir, backup.fileName)
            backupFile.exists().shouldBeTrue()
            val rawText = backupFile.readBytes().toString(Charsets.ISO_8859_1)
            rawText.contains("Rina Kartika").shouldBeFalse()
            rawText.contains("SKU-SYNC-01").shouldBeFalse()

            // 2. Verify Integrity (SHA-256 + AES-256-GCM Auth Tag + Schema Version)
            val verifyOk = client.post("/api/v1/admin/backups/${backup.id}/verify") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<BackupVerificationResultDto>>().data!!
            verifyOk.verified.shouldBeTrue()
            verifyOk.checksumValid.shouldBeTrue()
            verifyOk.decryptionValid.shouldBeTrue()
            verifyOk.schemaCompatible.shouldBeTrue()

            // 3. Dry-Run Restore
            val dryRun = client.post("/api/v1/admin/backups/${backup.id}/restore") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(RestoreBackupRequest(confirmRestore = false, dryRunOnly = true))
            }.body<ApiResponse<RestoreBackupResultDto>>().data!!
            dryRun.dryRun.shouldBeTrue()
            dryRun.verified.shouldBeTrue()
            dryRun.totalRowsRestored shouldBeGreaterThanOrEqual 50

            // 4. Tamper Detection Test: create second backup, flip 1 byte on disk -> MUST FAIL 422 BACKUP_INTEGRITY_FAILED!
            val tamperedRec = client.post("/api/v1/admin/backups") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBackupRequest("MANUAL", notes = "Tamper test"))
            }.body<ApiResponse<BackupRecordDto>>().data!!
            val tamperedFile = File(tempBackupDir, tamperedRec.fileName)
            val bytes = tamperedFile.readBytes()
            bytes[bytes.size - 1] = (bytes[bytes.size - 1].toInt() xor 0xFF).toByte()
            tamperedFile.writeBytes(bytes)

            val tamperResp = client.post("/api/v1/admin/backups/${tamperedRec.id}/verify") {
                header(HttpHeaders.Authorization, bearer)
            }
            tamperResp.status shouldBe HttpStatusCode.UnprocessableEntity
            tamperResp.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.BACKUP_INTEGRITY_FAILED.name

            // 5. Simulate Disaster Data Corruption in PostgreSQL (delete employee & payroll rows directly!)
            dataSource!!.connection.use { conn ->
                conn.createStatement().use { st ->
                    st.execute("DELETE FROM payroll_items")
                    st.execute("DELETE FROM payroll_runs")
                    st.execute("DELETE FROM performance_reviews")
                    st.execute("DELETE FROM leave_requests")
                    st.execute("DELETE FROM attendances")
                    st.execute("DELETE FROM employment_histories")
                    st.execute("DELETE FROM employees")
                }
            }
            val afterDisaster = client.get("/api/v1/hrm/employees") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<EmployeeDto>>>().data!!
            afterDisaster.size shouldBe 0

            // 6. Execute Verified Full ACID Restore from genuine encrypted backup -> 100% Data Restored!
            val restoreRes = client.post("/api/v1/admin/backups/${backup.id}/restore") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(RestoreBackupRequest(confirmRestore = true, dryRunOnly = false))
            }.body<ApiResponse<RestoreBackupResultDto>>().data!!
            restoreRes.dryRun.shouldBeFalse()
            restoreRes.verified.shouldBeTrue()

            val restoredEmps = client.get("/api/v1/hrm/employees") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<EmployeeDto>>>().data!!
            restoredEmps.size shouldBe 1
            restoredEmps.first().fullName shouldBe "Rina Kartika"
            restoredEmps.first().id shouldBe emp1Id

            val restoredPayrolls = client.get("/api/v1/hrm/payrolls") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PayrollRunDto>>>().data!!
            restoredPayrolls.size shouldBe 2
            restoredPayrolls.any { it.status == PayrollStatus.POSTED && it.totalNet == Money.of("9500000") }.shouldBeTrue()
        }
    }

    test("4. Security Hardening, System Admin (Configs, Sessions, Login History, Notifications, License), & 40-Coroutine Load Test") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val adminLogin = client.loginAs("admin", "AdminNerp#2026")
            val bearer = "Bearer ${adminLogin.accessToken}"

            // 1. System Config Update + Read
            val updatedCfg = client.put("/api/v1/admin/configs/backup_retention_days") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(UpdateSystemConfigRequest("45"))
            }.body<ApiResponse<SystemConfigDto>>().data!!
            updatedCfg.configValue shouldBe "45"

            // 2. Least-Privilege RBAC: Create SALES_STAFF user -> MUST be denied HRM Payroll & Backup APIs (403 AUTH_FORBIDDEN)
            client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateUserRequest("sales_p7", "Sales Lapangan", "sales_p7@nerp.local", "SalesPass#2026", roleCodes = listOf("SALES_STAFF"), branchIds = listOf(hoId)))
            }.status shouldBe HttpStatusCode.Created

            val salesLogin = client.loginAs("sales_p7", "SalesPass#2026")
            val salesBearer = "Bearer ${salesLogin.accessToken}"

            client.get("/api/v1/hrm/payrolls") { header(HttpHeaders.Authorization, salesBearer) }.status shouldBe HttpStatusCode.Forbidden
            client.post("/api/v1/admin/backups") {
                header(HttpHeaders.Authorization, salesBearer); contentType(ContentType.Application.Json)
                setBody(CreateBackupRequest())
            }.status shouldBe HttpStatusCode.Forbidden

            // 3. Active Sessions Monitoring & Remote Revocation
            val sessions = client.get("/api/v1/admin/sessions") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ActiveSessionDto>>>().data!!
            val salesSession = sessions.first { it.username == "sales_p7" }

            client.post("/api/v1/admin/sessions/${salesSession.familyId}/revoke") {
                header(HttpHeaders.Authorization, bearer)
            }.status shouldBe HttpStatusCode.OK

            // Revoked refresh token must immediately fail 401!
            val refreshAfterRevoke = client.post("/api/v1/auth/refresh") {
                contentType(ContentType.Application.Json)
                setBody(RefreshTokenRequest(salesLogin.refreshToken))
            }
            refreshAfterRevoke.status shouldBe HttpStatusCode.Unauthorized

            // 4. Login Histories & Notification Center
            val loginHist = client.get("/api/v1/admin/login-history") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<LoginHistoryDto>>>().data!!
            loginHist.shouldNotBeEmpty()

            val notifs = client.get("/api/v1/admin/notifications") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<NotificationItemDto>>>().data!!
            notifs.shouldNotBeNull()

            // 5. License Activation & Revocation Lifecycle
            val payload = LicensePayload(
                licenseId = "LIC-P7-ENT-001",
                companyName = "PT NERP Distribusi Nusantara",
                maxBranches = 25,
                maxUsers = 200,
                issuedAtEpochSec = Instant.now().epochSecond - 60,
                expiresAtEpochSec = Instant.now().epochSecond + 86400 * 365,
                hardwareFingerprint = "hw-fp-enterprise-01",
            )
            val signedToken = LicenseCrypto.sign(payload, keyPair.privateKeyBase64)
            val act = client.post("/api/v1/license/activate") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(ActivateLicenseRequest(signedToken, "hw-fp-enterprise-01"))
            }.body<ApiResponse<LicenseStatusDto>>().data!!
            act.valid.shouldBeTrue()

            client.post("/api/v1/license/LIC-P7-ENT-001/revoke") { header(HttpHeaders.Authorization, bearer) }.status shouldBe HttpStatusCode.OK

            // Re-activating a revoked license must fail!
            val revokedCheck = client.post("/api/v1/license/activate") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(ActivateLicenseRequest(signedToken, "hw-fp-enterprise-01"))
            }
            revokedCheck.status shouldBe HttpStatusCode.UnprocessableEntity

            // 6. SQL Injection Prevention Check (parameterized search queries must return safely with 200 OK)
            val sqliResp = client.get("/api/v1/hrm/employees?search=' OR '1'='1'; DROP TABLE employees;--") {
                header(HttpHeaders.Authorization, bearer)
            }
            sqliResp.status shouldBe HttpStatusCode.OK
            sqliResp.body<ApiResponse<List<EmployeeDto>>>().data!!.size shouldBe 0

            // 7. Concurrent Load & Throughput Benchmark (40 Parallel Coroutines across ERP endpoints)
            val startMs = System.currentTimeMillis()
            val statuses = coroutineScope {
                (1..40).map { idx ->
                    async {
                        val path = when (idx % 4) {
                            0 -> "/api/v1/hrm/employees"
                            1 -> "/api/v1/dashboard/executive?dateFrom=2026-05-01&dateTo=2026-05-31"
                            2 -> "/api/v1/master/products"
                            else -> "/api/v1/finance/reports/trial-balance?dateFrom=2026-05-01&dateTo=2026-05-31"
                        }
                        client.get(path) { header(HttpHeaders.Authorization, bearer) }.status
                    }
                }.awaitAll()
            }
            val elapsedMs = System.currentTimeMillis() - startMs
            statuses.all { it == HttpStatusCode.OK }.shouldBeTrue()
            elapsedMs shouldBeLessThan 15000L
        }
    }
})
