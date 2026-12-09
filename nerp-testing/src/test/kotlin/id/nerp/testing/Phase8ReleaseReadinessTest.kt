package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.desktop.application.DESKTOP_APP_VERSION
import id.nerp.license.LicenseCrypto
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.BalanceSheetReportDto
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BackupVerificationResultDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CashBankAccountType
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.CreateBackupRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSalesTargetRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.CustomerPaymentDto
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.DeliveryOrderItemRequest
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.ExecutiveDashboardDto
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.PaymentAllocationRequest
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PayrollStatus
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.ProfitAndLossReportDto
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseInvoiceItemRequest
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.RestoreBackupRequest
import id.nerp.shared.dto.RestoreBackupResultDto
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesKpiDashboardDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SalesmanDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SupplierPaymentDto
import id.nerp.shared.dto.TabularReportDto
import id.nerp.shared.dto.TrialBalanceReportDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.WarehouseDto
import id.nerp.shared.dto.WarehouseType
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.booleans.shouldBeFalse
import io.kotest.matchers.booleans.shouldBeTrue
import io.kotest.matchers.ints.shouldBeGreaterThan
import io.kotest.matchers.shouldBe
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.post
import io.ktor.client.request.setBody
import io.ktor.client.statement.readRawBytes
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.contentType
import io.ktor.serialization.kotlinx.json.json
import io.ktor.server.testing.testApplication
import kotlinx.serialization.json.Json
import org.apache.pdfbox.Loader
import org.apache.poi.xssf.usermodel.XSSFWorkbook
import org.testcontainers.containers.PostgreSQLContainer
import java.io.ByteArrayInputStream
import java.io.File
import java.nio.file.Files

/**
 * Phase 8 — Production Release (`v1.0.0`) End-to-End Acceptance Suite.
 * Memverifikasi keselarasan versi `1.0.0` (Server, Desktop, Flyway V007) serta
 * alur bisnis terpadu lintas seluruh 12 modul NERP (`M01`–`M12`) pada PostgreSQL 16 nyata.
 */
class Phase8ReleaseReadinessTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_v1_ga_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()
    val tempBackupDir: File = Files.createTempDirectory("nerp-v1-ga-backups").toFile()
    val json = Json { ignoreUnknownKeys = true; encodeDefaults = true }

    beforeSpec {
        postgres.start()
        dataSource = HikariDataSource(
            HikariConfig().apply {
                jdbcUrl = postgres.jdbcUrl
                username = postgres.username
                password = postgres.password
                driverClassName = "org.postgresql.Driver"
                maximumPoolSize = 15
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
        jwtSecret = "prod-release-v1-nerp-jwt-signing-secret-must-be-32-chars-minimum!",
        jwtIssuer = "nerp-server",
        jwtAudience = "nerp-desktop",
        accessTokenTtlSeconds = 900,
        refreshTokenTtlDays = 14,
        licensePublicKeyBase64 = keyPair.publicKeyBase64,
        seedAdminPassword = "AdminNerp#2026",
        loginRateLimitPerMinute = 1000,
        backupMasterKey = "prod-release-v1-backup-aes256-gcm-master-secret-key!",
        backupStorageDir = tempBackupDir.absolutePath,
    )

    fun io.ktor.server.testing.ApplicationTestBuilder.jsonClient(): HttpClient = createClient {
        install(ContentNegotiation) { json(json) }
    }

    test("1. Release v1.0.0 Version Alignment, Health Check, & Client Compatibility Contract") {
        DESKTOP_APP_VERSION shouldBe "1.0.0"

        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            val health = client.get("/api/v1/system/health").body<ApiResponse<HealthResponse>>().data!!
            health.status shouldBe "UP"
            health.version shouldBe "1.0.0"
            health.apiVersion shouldBe "v1"
            health.databaseStatus shouldBe "CONNECTED"
            health.schemaVersion shouldBe "007"

            val compatCurrent = client.get("/api/v1/system/compatibility?clientVersion=$DESKTOP_APP_VERSION")
                .body<ApiResponse<CompatibilityResponse>>().data!!
            compatCurrent.compatible.shouldBeTrue()
            compatCurrent.serverVersion shouldBe "1.0.0"
            compatCurrent.schemaVersion shouldBe "007"

            val compatLegacy = client.get("/api/v1/system/compatibility?clientVersion=0.1.0")
                .body<ApiResponse<CompatibilityResponse>>().data!!
            compatLegacy.compatible.shouldBeFalse()
        }
    }

    test("2. Full Enterprise Golden Path E2E Lintas 12 Modul (M01-M12): P2P -> FEFO -> O2C -> AR/AP -> HRM Payroll -> GL/BS/P&L -> Dashboard/KPI/BI -> Encrypted Backup") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            // M12: Auth & Head Office
            val login = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026", deviceFingerprint = "ga-v1-workstation"))
            }.body<ApiResponse<LoginResponse>>().data!!
            val bearer = "Bearer ${login.accessToken}"
            val hoId = login.user.branches.first().id

            // M02 & M08: Reference Masters + Bank Account Opening Balance (100,000,000)
            val coas = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!.associateBy { it.code }
            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            val payMethods = client.get("/api/v1/master/payment-methods") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PaymentMethodDto>>>().data!!.associateBy { it.code }
            val retailGrp = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!.first { it.code == "RETAIL" }.id

            client.post("/api/v1/finance/cash-accounts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCashBankAccountRequest(hoId, "BNK-GA", "Bank Utama NERP", CashBankAccountType.BANK, coaId = coas["1-1200"]!!.id, openingBalance = Money.of("100000000"), openingDate = "2026-07-01"))
            }.status shouldBe HttpStatusCode.Created

            val cat = client.post("/api/v1/master/categories") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCategoryRequest("GA-CAT", "Distribusi Utama"))
            }.body<ApiResponse<CategoryDto>>().data!!
            val brand = client.post("/api/v1/master/brands") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBrandRequest("GA-BR", "Naga Gold"))
            }.body<ApiResponse<BrandDto>>().data!!
            val prod = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "GA-SKU-001", name = "Minyak Goreng 1L", categoryId = cat.id, brandId = brand.id,
                        defaultBuyPrice = Money.of("15000"), defaultSellPrice = Money.of("25000"),
                        uoms = listOf(
                            ProductUomDto(uomId = uoms["PCS"]!!.id, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = uoms["BOX"]!!.id, level = 2, baseMultiplier = "12", isBase = false),
                            ProductUomDto(uomId = uoms["CTN"]!!.id, level = 3, baseMultiplier = "144", isBase = false),
                        ),
                    ),
                )
            }.body<ApiResponse<ProductDto>>().data!!
            val wh = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(hoId, "GDG-GA", "Gudang Pusat GA", WarehouseType.MAIN))
            }.body<ApiResponse<WarehouseDto>>().data!!
            val supplier = client.post("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSupplierRequest("SUP-GA", "PT Pabrik Nusantara", paymentTermDays = 30))
            }.body<ApiResponse<SupplierDto>>().data!!
            val salesman = client.post("/api/v1/master/salesmen") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesmanRequest("SM-GA", "Hendra Wijaya", hoId, salesType = "TAKING_ORDER"))
            }.body<ApiResponse<SalesmanDto>>().data!!
            val customer = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("CUST-GA", "Supermarket Sejahtera", retailGrp, hoId, salesman.id, creditLimit = Money.of("50000000"), creditDays = 14))
            }.body<ApiResponse<CustomerDto>>().data!!

            // M03 & M04: Procurement (PO -> GR -> Three-Way Matched PI: 1,000 PCS @ 15,000 = 15,000,000 + 11% PPN = 16,650,000)
            val po = client.post("/api/v1/purchasing/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePurchaseOrderRequest(branchId = hoId, warehouseId = wh.id, supplierId = supplier.id, orderDate = "2026-07-02", items = listOf(PurchaseOrderItemRequest(prod.id, uoms["PCS"]!!.id, "1000", Money.of("15000"), taxRatePercent = "11"))))
            }.body<ApiResponse<PurchaseOrderDto>>().data!!
            if (po.status.name == "PENDING_APPROVAL") {
                client.post("/api/v1/purchasing/orders/${po.id}/approve") { header(HttpHeaders.Authorization, bearer) }.status shouldBe HttpStatusCode.OK
            }
            val gr = client.post("/api/v1/purchasing/goods-receipts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateGoodsReceiptRequest(purchaseOrderId = po.id, receiptDate = "2026-07-02", supplierDeliveryNo = "SJ-GA-01", items = listOf(GoodsReceiptItemRequest(po.items.first().id, "1000", "B-GA-01", "2027-12-31"))))
            }.body<ApiResponse<GoodsReceiptDto>>().data!!
            val pi = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePurchaseInvoiceRequest(purchaseOrderId = po.id, goodsReceiptId = gr.id, supplierInvoiceNo = "INV-SUP-GA-01", invoiceDate = "2026-07-02", items = listOf(PurchaseInvoiceItemRequest(po.items.first().id, "1000", Money.of("15000")))))
            }.body<ApiResponse<PurchaseInvoiceDto>>().data!!

            // M07: Pay Supplier AP in full (16,650,000)
            client.post("/api/v1/ap/payments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                header("Idempotency-Key", "ga-ap-pay-1")
                setBody(CreateSupplierPaymentRequest(hoId, supplier.id, payMethods["BANK_TRF"]!!.id, "2026-07-05", pi.grandTotal, allocations = listOf(PaymentAllocationRequest(pi.apLedgerId!!, pi.grandTotal))))
            }.body<ApiResponse<SupplierPaymentDto>>().data!!.totalAmount shouldBe Money.of("16650000")

            // M05: Sales O2C (SO -> DO -> SI: 800 PCS @ 25,000 = 20,000,000 DPP; COGS = 12,000,000; GP = 8,000,000; GrandTotal = 22,200,000)
            val so = client.post("/api/v1/sales/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesOrderRequest(hoId, wh.id, customer.id, salesman.id, SalesOrderType.SALES_ORDER, "2026-07-10", items = listOf(SalesOrderItemRequest(prod.id, uoms["PCS"]!!.id, "800", unitPriceOverride = Money.of("25000")))))
            }.body<ApiResponse<SalesOrderDto>>().data!!
            val dOrder = client.post("/api/v1/sales/deliveries") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateDeliveryOrderRequest(so.id, "2026-07-10", items = listOf(DeliveryOrderItemRequest(so.items.first().id, "800"))))
            }.body<ApiResponse<DeliveryOrderDto>>().data!!
            val si = client.post("/api/v1/sales/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesInvoiceRequest(so.id, dOrder.id, "2026-07-10"))
            }.body<ApiResponse<SalesInvoiceDto>>().data!!

            // M06: Collect Customer AR in full (22,200,000)
            client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                header("Idempotency-Key", "ga-ar-pay-1")
                setBody(CreateCustomerPaymentRequest(hoId, customer.id, salesman.id, payMethods["BANK_TRF"]!!.id, "2026-07-15", si.grandTotal, allocations = listOf(PaymentAllocationRequest(si.arLedgerId!!, si.grandTotal))))
            }.body<ApiResponse<CustomerPaymentDto>>().data!!.totalAmount shouldBe Money.of("22200000")

            // M10: HRM Employee & Payroll Posting (Base 5,000,000, Tax 0% -> Expense 5,000,000 -> Net Profit = 8M - 5M = 3,000,000)
            val positions = client.get("/api/v1/hrm/positions") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PositionDto>>>().data!!
            client.post("/api/v1/hrm/employees") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateEmployeeRequest("EMP-GA-01", "Budi Hartono", branchId = hoId, positionId = positions.first().id, hireDate = "2026-01-01", baseSalary = Money.of("5000000"), defaultAllowance = Money.ZERO, taxRatePercent = "0.0000"))
            }.body<ApiResponse<EmployeeDto>>().data!!.employeeNo shouldBe "EMP-GA-01"

            val payrollDraft = client.post("/api/v1/hrm/payrolls") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePayrollRunRequest(hoId, 2026, 7, "2026-07-25"))
            }.body<ApiResponse<PayrollRunDto>>().data!!
            val payrollPosted = client.post("/api/v1/hrm/payrolls/${payrollDraft.id}/post") {
                header(HttpHeaders.Authorization, bearer); header("Idempotency-Key", "ga-pay-jul")
            }.body<ApiResponse<PayrollRunDto>>().data!!
            payrollPosted.status shouldBe PayrollStatus.POSTED

            // M08: Accounting Financial Statements Reconciliation (100% Mathematical Accuracy!)
            val tb = client.get("/api/v1/finance/reports/trial-balance?dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<TrialBalanceReportDto>>().data!!
            tb.balanced.shouldBeTrue()

            val pnl = client.get("/api/v1/finance/reports/profit-loss?dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ProfitAndLossReportDto>>().data!!
            pnl.netRevenue shouldBe Money.of("20000000")
            pnl.totalCogs shouldBe Money.of("12000000")
            pnl.grossProfit shouldBe Money.of("8000000")
            pnl.totalExpenses shouldBe Money.of("5000000")
            pnl.netProfit shouldBe Money.of("3000000")

            val bs = client.get("/api/v1/finance/reports/balance-sheet?asOfDate=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<BalanceSheetReportDto>>().data!!
            bs.balanced.shouldBeTrue()

            // M01 & M09: Executive Dashboard & Sales KPI (Target 20,000,000 -> 100.00% Achievement!)
            client.post("/api/v1/kpi/targets") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesTargetRequest(2026, 7, hoId, salesman.id, targetOmzet = Money.of("20000000"), targetEc = 1, targetOa = 1, targetVisits = 1))
            }.status shouldBe HttpStatusCode.Created

            val dash = client.get("/api/v1/dashboard/executive?dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ExecutiveDashboardDto>>().data!!
            dash.totalSales shouldBe Money.of("20000000")
            dash.grossProfit shouldBe Money.of("8000000")
            dash.netProfit shouldBe Money.of("3000000")
            dash.targetAchievementPercent shouldBe "100.00"
            dash.inventoryValuation shouldBe Money.of("3000000") // 200 PCS remaining * 15,000

            val kpi = client.get("/api/v1/kpi/sales?dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<SalesKpiDashboardDto>>().data!!
            kpi.overallAchievementPercent shouldBe "100.00"

            // M11: BI Report + Native Excel (.xlsx) & PDF (.pdf) Binary Exports
            val salesRpt = client.get("/api/v1/reports/SALES_REPORT?dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<TabularReportDto>>().data!!
            salesRpt.rowCount shouldBe 1
            salesRpt.reconciled.shouldBeTrue()

            val xlsxBytes = client.get("/api/v1/reports/SALES_REPORT/export?format=${ReportExportFormat.EXCEL.name}&dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.readRawBytes()
            XSSFWorkbook(ByteArrayInputStream(xlsxBytes)).use { wb -> wb.numberOfSheets shouldBeGreaterThan 0 }

            val pdfBytes = client.get("/api/v1/reports/PROFITABILITY_REPORT/export?format=${ReportExportFormat.PDF.name}&dateFrom=2026-07-01&dateTo=2026-07-31") {
                header(HttpHeaders.Authorization, bearer)
            }.readRawBytes()
            Loader.loadPDF(pdfBytes).use { doc -> doc.numberOfPages shouldBeGreaterThan 0 }

            // M12: Encrypted AES-256-GCM Backup + SHA-256 Verify + Dry-Run Restore
            val bak = client.post("/api/v1/admin/backups") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBackupRequest("MANUAL", notes = "Release v1.0.0 GA Backup"))
            }.body<ApiResponse<BackupRecordDto>>().data!!
            val verified = client.post("/api/v1/admin/backups/${bak.id}/verify") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<BackupVerificationResultDto>>().data!!
            verified.verified.shouldBeTrue()
            val dryRestore = client.post("/api/v1/admin/backups/${bak.id}/restore") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(RestoreBackupRequest(confirmRestore = false, dryRunOnly = true))
            }.body<ApiResponse<RestoreBackupResultDto>>().data!!
            dryRestore.verified.shouldBeTrue()
        }
    }

    test("3. Developer License CLI -> Aktivasi di Server -> Penegakan Kuota Cabang (maxBranches) & Pengguna (maxUsers)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val login = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026"))
            }.body<ApiResponse<LoginResponse>>().data!!
            val bearer = "Bearer ${login.accessToken}"
            val hoId = login.user.branches.first().id

            // 1. Developer menerbitkan lisensi lewat LicenseCli (kuota ketat: maxBranches = 2, maxUsers = 2)
            val cliResult = id.nerp.license.LicenseCli.execute(
                arrayOf(
                    "issue",
                    "--company", "PT Klien Kuota Ketat",
                    "--branches", "2",
                    "--users", "2",
                    "--days", "365",
                    "--id", "LIC-QUOTA-GA-01",
                    "--key", keyPair.privateKeyBase64,
                ),
            )
            cliResult.exitCode shouldBe 0
            val signedToken = cliResult.generatedToken!!

            // 2. Admin klien mengaktifkan lisensi via REST API
            client.post("/api/v1/license/activate") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(id.nerp.shared.dto.ActivateLicenseRequest(signedLicenseToken = signedToken))
            }.status shouldBe HttpStatusCode.OK

            // 3. Cek GET /api/v1/license/active (saat ini: 1 cabang HO & 1 user admin)
            val summary1 = client.get("/api/v1/license/active") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<id.nerp.shared.dto.ActiveLicenseSummaryDto>>().data!!
            summary1.status shouldBe "ACTIVE"
            summary1.maxBranches shouldBe 2
            summary1.currentBranches shouldBe 1
            summary1.maxUsers shouldBe 2
            summary1.currentUsers shouldBe 1

            // 4. Tambah cabang ke-2 -> HARUS SUKSES (21 -> 2/2)
            client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(id.nerp.shared.dto.CreateBranchRequest("BDG", "Cabang Bandung"))
            }.status shouldBe HttpStatusCode.Created

            // 5. Tambah cabang ke-3 -> HARUS DITOLAK 403 LICENSE_INVALID (kuota 2/2 tercapai!)
            val overBranch = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(id.nerp.shared.dto.CreateBranchRequest("MDN", "Cabang Medan"))
            }
            overBranch.status shouldBe HttpStatusCode.Forbidden
            overBranch.body<ApiResponse<Unit>>().error?.code shouldBe id.nerp.shared.api.ErrorCode.LICENSE_INVALID.name

            // 6. Tambah user ke-2 -> HARUS SUKSES (2/2), user ke-3 -> HARUS DITOLAK 403 LICENSE_INVALID!
            client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(id.nerp.shared.dto.CreateUserRequest("kasir1", "Kasir Satu", "kasir1@nerp.local", "KasirPass#2026", listOf("SALES_STAFF"), listOf(hoId)))
            }.status shouldBe HttpStatusCode.Created

            val overUser = client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(id.nerp.shared.dto.CreateUserRequest("kasir2", "Kasir Dua", "kasir2@nerp.local", "KasirPass#2026", listOf("SALES_STAFF"), listOf(hoId)))
            }
            overUser.status shouldBe HttpStatusCode.Forbidden
            overUser.body<ApiResponse<Unit>>().error?.code shouldBe id.nerp.shared.api.ErrorCode.LICENSE_INVALID.name
        }
    }
})
