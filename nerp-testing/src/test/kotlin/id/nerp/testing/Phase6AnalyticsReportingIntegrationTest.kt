package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.license.LicenseCrypto
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CashBankAccountType
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSalesTargetRequest
import id.nerp.shared.dto.CreateSalesVisitLogRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateScheduledReportRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.DeliveryOrderItemRequest
import id.nerp.shared.dto.ExecutiveDashboardDto
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseInvoiceItemRequest
import id.nerp.shared.dto.ReportExecutionLogDto
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.ReportType
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesKpiDashboardDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SalesmanDto
import id.nerp.shared.dto.ScheduledReportDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.TabularReportDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.WarehouseDto
import id.nerp.shared.dto.WarehouseType
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.collections.shouldContainAll
import io.kotest.matchers.collections.shouldNotBeEmpty
import io.kotest.matchers.ints.shouldBeGreaterThanOrEqual
import io.kotest.matchers.longs.shouldBeGreaterThan
import io.kotest.matchers.shouldBe
import io.kotest.matchers.string.shouldContain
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
import org.apache.pdfbox.text.PDFTextStripper
import org.apache.poi.xssf.usermodel.XSSFWorkbook
import org.testcontainers.containers.PostgreSQLContainer
import java.io.ByteArrayInputStream

/**
 * Integration Test Suite Phase 6 — Modules 01, 09, 11:
 * Executive Dashboard, Sales KPI & Pareto ABC, 12 Reconciled BI Reports,
 * Native Excel (.xlsx) & PDF (.pdf) Binary Exports, Quartz Scheduled Reports, & Intelligent Alerts
 * pada PostgreSQL 16 nyata via Testcontainers.
 */
class Phase6AnalyticsReportingIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_bi_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()

    var hoId = ""
    var sbyId = ""
    var smAndiId = ""
    var smBudiId = ""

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
    }

    fun testConfig() = ServerConfig(
        host = "127.0.0.1",
        port = 0,
        dbUrl = postgres.jdbcUrl,
        dbUser = postgres.username,
        dbPassword = postgres.password,
        dbPoolSize = 12,
        jwtSecret = "test-nerp-jwt-phase6-secret-key-at-least-32-characters-long!",
        jwtIssuer = "nerp-server-test",
        jwtAudience = "nerp-desktop-test",
        accessTokenTtlSeconds = 900,
        refreshTokenTtlDays = 7,
        licensePublicKeyBase64 = keyPair.publicKeyBase64,
        seedAdminPassword = "AdminNerp#2026",
        loginRateLimitPerMinute = 1000,
    )

    fun io.ktor.server.testing.ApplicationTestBuilder.jsonClient(): HttpClient = createClient {
        install(ContentNegotiation) {
            json(Json { ignoreUnknownKeys = true; encodeDefaults = true })
        }
    }

    suspend fun HttpClient.adminBearer(): Pair<String, LoginResponse> {
        val resp = post("/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(LoginRequest("admin", "AdminNerp#2026"))
        }.body<ApiResponse<LoginResponse>>().data!!
        return "Bearer ${resp.accessToken}" to resp
    }

    test("1. Seed Multi-Branch 2-Bulan & Verifikasi Executive Dashboard (KPI, Growth 50%, Filter Cabang, Intelligent Alerts)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, login) = client.adminBearer()
            hoId = login.user.branches.first { it.code == "HO" }.id

            // Create second branch SBY
            sbyId = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBranchRequest("SBY", "Cabang Surabaya", "Jl. Tunjungan", "031-111"))
            }.body<ApiResponse<BranchDto>>().data!!.id

            val coas = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!.associateBy { it.code }
            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            val pcsId = uoms["PCS"]!!.id
            val boxId = uoms["BOX"]!!.id
            val ctnId = uoms["CTN"]!!.id
            val retailGrp = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!.first { it.code == "RETAIL" }.id

            // Cash account opening balance
            client.post("/api/v1/finance/cash-accounts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCashBankAccountRequest(hoId, "KAS-BI", "Kas Utama", CashBankAccountType.CASH, coaId = coas["1-1100"]!!.id, openingBalance = Money.of("10000000"), openingDate = "2026-03-01"))
            }.body<ApiResponse<CashBankAccountDto>>()

            // Category, Brand, 3 Products (P3 has minStockQty = 50 to trigger LOW_STOCK)
            val cat = client.post("/api/v1/master/categories") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCategoryRequest("BI-CAT", "FMCG"))
            }.body<ApiResponse<CategoryDto>>().data!!
            val brand = client.post("/api/v1/master/brands") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBrandRequest("BI-BR", "Naga"))
            }.body<ApiResponse<BrandDto>>().data!!

            suspend fun createProd(sku: String, name: String, buy: String, sell: String, minStock: String = "0"): ProductDto =
                client.post("/api/v1/master/products") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        CreateProductRequest(
                            sku = sku, name = name, categoryId = cat.id, brandId = brand.id,
                            defaultBuyPrice = Money.of(buy), defaultSellPrice = Money.of(sell),
                            minStockQty = minStock,
                            uoms = listOf(
                                ProductUomDto(uomId = pcsId, level = 1, baseMultiplier = "1", isBase = true),
                                ProductUomDto(uomId = boxId, level = 2, baseMultiplier = "12", isBase = false),
                                ProductUomDto(uomId = ctnId, level = 3, baseMultiplier = "144", isBase = false),
                            ),
                        ),
                    )
                }.body<ApiResponse<ProductDto>>().data!!

            val p1 = createProd("SKU-GOLD", "Produk Emas", "10000", "20000")
            val p2 = createProd("SKU-SILV", "Produk Perak", "5000", "10000")
            val p3 = createProd("SKU-LOW", "Produk Stok Rendah", "2000", "4000", minStock = "50")

            val whHo = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(hoId, "GDG-HO", "Gudang HO", WarehouseType.MAIN))
            }.body<ApiResponse<WarehouseDto>>().data!!.id
            val whSby = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(sbyId, "GDG-SBY", "Gudang SBY", WarehouseType.MAIN))
            }.body<ApiResponse<WarehouseDto>>().data!!.id

            val supplier = client.post("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSupplierRequest("SUP-BI", "PT Sumber Makmur", paymentTermDays = 30))
            }.body<ApiResponse<SupplierDto>>().data!!

            smAndiId = client.post("/api/v1/master/salesmen") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesmanRequest("SM-01", "Andi Pratama", hoId, salesType = "TAKING_ORDER"))
            }.body<ApiResponse<SalesmanDto>>().data!!.id
            smBudiId = client.post("/api/v1/master/salesmen") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesmanRequest("SM-02", "Budi Santoso", sbyId, salesType = "TAKING_ORDER"))
            }.body<ApiResponse<SalesmanDto>>().data!!.id

            val c1 = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("C-ALPHA", "Toko Alpha", retailGrp, hoId, smAndiId, creditLimit = Money.of("50000000"), creditDays = 7))
            }.body<ApiResponse<CustomerDto>>().data!!
            val c2 = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("C-BETA", "Toko Beta", retailGrp, hoId, smAndiId, creditLimit = Money.of("50000000"), creditDays = 30))
            }.body<ApiResponse<CustomerDto>>().data!!
            val c3 = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("C-GAMMA", "Toko Gamma", retailGrp, sbyId, smBudiId, creditLimit = Money.of("50000000"), creditDays = 30))
            }.body<ApiResponse<CustomerDto>>().data!!

            // Helper: Purchase PO -> Approve (if needed) -> GR -> PI
            suspend fun buyStock(branchId: String, whId: String, date: String, invNo: String, lines: List<Triple<String, String, Triple<String, String, String>>>) {
                val po = client.post("/api/v1/purchasing/orders") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        CreatePurchaseOrderRequest(
                            branchId = branchId, warehouseId = whId, supplierId = supplier.id, orderDate = date,
                            items = lines.map { (pid, qty, meta) -> PurchaseOrderItemRequest(pid, pcsId, qty, Money.of(meta.first), taxRatePercent = "11") },
                        ),
                    )
                }.body<ApiResponse<PurchaseOrderDto>>().data!!
                if (po.status.name == "PENDING_APPROVAL") {
                    client.post("/api/v1/purchasing/orders/${po.id}/approve") { header(HttpHeaders.Authorization, bearer) }
                }
                val gr = client.post("/api/v1/purchasing/goods-receipts") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        CreateGoodsReceiptRequest(
                            purchaseOrderId = po.id, receiptDate = date, supplierDeliveryNo = "SJ-$invNo",
                            items = po.items.mapIndexed { idx, itm ->
                                val (_, qty, meta) = lines[idx]
                                GoodsReceiptItemRequest(itm.id, qty, meta.second, meta.third)
                            },
                        ),
                    )
                }.body<ApiResponse<GoodsReceiptDto>>().data!!
                client.post("/api/v1/purchasing/invoices") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        CreatePurchaseInvoiceRequest(
                            purchaseOrderId = po.id, goodsReceiptId = gr.id, supplierInvoiceNo = invNo, invoiceDate = date,
                            items = po.items.mapIndexed { idx, itm ->
                                val (_, qty, meta) = lines[idx]
                                PurchaseInvoiceItemRequest(itm.id, qty, Money.of(meta.first))
                            },
                        ),
                    )
                }.body<ApiResponse<PurchaseInvoiceDto>>()
            }

            // Stock up HO & SBY on 2026-03-05 (P3 expires 2026-05-10 -> NEAR_EXPIRY alert on 2026-04-30!)
            buyStock(
                hoId, whHo, "2026-03-05", "SUP-HO-01",
                listOf(
                    Triple(p1.id, "500", Triple("10000", "B-GOLD-1", "2027-06-01")),
                    Triple(p2.id, "200", Triple("5000", "B-SILV-1", "2027-06-01")),
                    Triple(p3.id, "10", Triple("2000", "B-EXP-SOON", "2026-05-10")),
                ),
            )
            buyStock(
                sbyId, whSby, "2026-03-05", "SUP-SBY-01",
                listOf(Triple(p1.id, "200", Triple("10000", "B-GOLD-SBY", "2027-06-01"))),
            )

            // Helper: Sell SO -> DO -> SI
            suspend fun sell(branchId: String, whId: String, custId: String, smId: String, date: String, items: List<Triple<String, String, String>>) {
                val so = client.post("/api/v1/sales/orders") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(
                        CreateSalesOrderRequest(
                            branchId = branchId, warehouseId = whId, customerId = custId, salesmanId = smId,
                            orderType = SalesOrderType.SALES_ORDER, orderDate = date,
                            items = items.map { (pid, qty, price) -> SalesOrderItemRequest(pid, pcsId, qty, unitPriceOverride = Money.of(price)) },
                        ),
                    )
                }.body<ApiResponse<SalesOrderDto>>().data!!
                val dOrder = client.post("/api/v1/sales/deliveries") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(CreateDeliveryOrderRequest(so.id, date, items = so.items.map { DeliveryOrderItemRequest(it.id, it.orderedQty) }))
                }.body<ApiResponse<DeliveryOrderDto>>().data!!
                client.post("/api/v1/sales/invoices") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(CreateSalesInvoiceRequest(so.id, dOrder.id, date))
                }.body<ApiResponse<SalesInvoiceDto>>()
            }

            // March 2026 Sales (Total = 3,000,000 DPP; C1 due 2026-03-17 -> OVERDUE as of 2026-04-30!)
            sell(hoId, whHo, c1.id, smAndiId, "2026-03-10", listOf(Triple(p1.id, "100", "20000"))) // 2,000,000
            sell(sbyId, whSby, c3.id, smBudiId, "2026-03-12", listOf(Triple(p1.id, "50", "20000"))) // 1,000,000

            // April 2026 Sales (Total = 4,500,000 DPP -> +50.00% Growth vs March!)
            sell(hoId, whHo, c1.id, smAndiId, "2026-04-10", listOf(Triple(p1.id, "150", "20000"))) // 3,000,000
            sell(hoId, whHo, c2.id, smAndiId, "2026-04-15", listOf(Triple(p2.id, "60", "10000"), Triple(p3.id, "5", "4000"))) // 620,000
            sell(sbyId, whSby, c3.id, smBudiId, "2026-04-15", listOf(Triple(p1.id, "44", "20000"))) // 880,000

            // Targets for April 2026 (Andi 4,000,000 + Budi 1,000,000 = 5,000,000 -> 90.00% Achievement)
            client.post("/api/v1/kpi/targets") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesTargetRequest(2026, 4, hoId, smAndiId, targetOmzet = Money.of("4000000"), targetEc = 4, targetOa = 3, targetVisits = 4))
            }.status shouldBe HttpStatusCode.Created
            client.post("/api/v1/kpi/targets") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesTargetRequest(2026, 4, sbyId, smBudiId, targetOmzet = Money.of("1000000"), targetEc = 2, targetOa = 2, targetVisits = 2))
            }.status shouldBe HttpStatusCode.Created

            // Visit Logs for Strike Rate (Andi: 2/4 = 50%, Budi: 1/2 = 50%)
            suspend fun logVisit(branchId: String, smId: String, custId: String, date: String, ec: Boolean) {
                client.post("/api/v1/kpi/visits") {
                    header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                    setBody(CreateSalesVisitLogRequest(branchId, smId, custId, date, ec))
                }.status shouldBe HttpStatusCode.Created
            }
            logVisit(hoId, smAndiId, c1.id, "2026-04-10", true)
            logVisit(hoId, smAndiId, c2.id, "2026-04-11", false)
            logVisit(hoId, smAndiId, c2.id, "2026-04-15", true)
            logVisit(hoId, smAndiId, c1.id, "2026-04-16", false)
            logVisit(sbyId, smBudiId, c3.id, "2026-04-15", true)
            logVisit(sbyId, smBudiId, c3.id, "2026-04-16", false)

            // Verify Executive Dashboard (Company-wide April 2026)
            val dash = client.get("/api/v1/dashboard/executive?dateFrom=2026-04-01&dateTo=2026-04-30&granularity=DAILY") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ExecutiveDashboardDto>>().data!!

            dash.totalSales shouldBe Money.of("4500000")
            dash.previousPeriodSales shouldBe Money.of("3000000")
            dash.salesGrowthPercent shouldBe "50.00"
            dash.grossProfit shouldBe Money.of("2250000")
            dash.grossMarginPercent shouldBe "50.00"
            dash.netProfit shouldBe Money.of("2250000")
            dash.salesTarget shouldBe Money.of("5000000")
            dash.targetAchievementPercent shouldBe "90.00"
            dash.cashAndBankBalance shouldBe Money.of("10000000")
            dash.overdueReceivable shouldBe Money.of("6660000") // Overdue per 2026-04-30: C1 Mar (2.22M) + C3 Mar (1.11M) + C1 Apr (3.33M)
            dash.salesTrend.size shouldBe 2 // 2026-04-10 and 2026-04-15
            dash.topProducts.first().sku shouldBe "SKU-GOLD"

            // Intelligent Alerts must detect LOW_STOCK (P3: 5 <= 50), NEAR_EXPIRY (2026-05-10), & OVERDUE_AR (C1)
            val alertCodes = dash.alerts.map { it.code }.toSet()
            alertCodes.shouldContainAll("LOW_STOCK", "NEAR_EXPIRY", "OVERDUE_AR")

            // Branch filter (SBY only)
            val sbyDash = client.get("/api/v1/dashboard/executive?dateFrom=2026-04-01&dateTo=2026-04-30&branchId=$sbyId") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ExecutiveDashboardDto>>().data!!
            sbyDash.totalSales shouldBe Money.of("880000")
            sbyDash.salesTarget shouldBe Money.of("1000000")
            sbyDash.targetAchievementPercent shouldBe "88.00"
        }
    }

    test("2. Sales KPI & Pareto 80/20 (Module 09): Ranking Salesman, Achievement, EC, OA, Strike Rate, AOV, & ABC Pareto") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            val kpi = client.get("/api/v1/kpi/sales?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<SalesKpiDashboardDto>>().data!!

            kpi.totalTargetOmzet shouldBe Money.of("5000000")
            kpi.totalActualOmzet shouldBe Money.of("4500000")
            kpi.overallAchievementPercent shouldBe "90.00"
            kpi.totalEffectiveCalls shouldBe 3
            kpi.totalOutletActive shouldBe 3
            kpi.overallStrikeRatePercent shouldBe "50.00"
            kpi.overallAov shouldBe Money.of("1500000") // 4,500,000 / 3 invoices
            kpi.overallGrossMarginPercent shouldBe "50.00"
            kpi.overallGrowthPercent shouldBe "50.00"

            // Ranking verification: #1 Andi (3,620,000) vs #2 Budi (880,000)
            kpi.salesmanRankings.size shouldBe 2
            val rank1 = kpi.salesmanRankings[0]
            rank1.rank shouldBe 1
            rank1.salesmanCode shouldBe "SM-01"
            rank1.actualOmzet shouldBe Money.of("3620000")
            rank1.achievementPercent shouldBe "90.50"
            rank1.effectiveCalls shouldBe 2
            rank1.outletActive shouldBe 2
            rank1.strikeRatePercent shouldBe "50.00"
            rank1.averageOrderValue shouldBe Money.of("1810000")

            val rank2 = kpi.salesmanRankings[1]
            rank2.rank shouldBe 2
            rank2.salesmanCode shouldBe "SM-02"
            rank2.actualOmzet shouldBe Money.of("880000")

            // Product Pareto ABC: SKU-GOLD = A, SKU-SILV = B, SKU-LOW = C
            kpi.productPareto.map { it.code to it.paretoClass } shouldBe listOf(
                "SKU-GOLD" to "A",
                "SKU-SILV" to "B",
                "SKU-LOW" to "C",
            )
            // Customer Pareto: C-ALPHA (3,000,000) top contributor
            kpi.customerPareto.first().code shouldBe "C-ALPHA"
            kpi.customerPareto.first().paretoClass shouldBe "A"
        }
    }

    test("3. Seluruh 12 Laporan BI (Module 11) Terekonsiliasi 100% ke Data Sumber + Filter & Sorting Dinamis") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Every single one of the 12 mandatory reports must succeed & reconcile 100%
            for (reportType in ReportType.entries) {
                val resp = client.get("/api/v1/reports/${reportType.name}?dateFrom=2026-03-01&dateTo=2026-04-30") {
                    header(HttpHeaders.Authorization, bearer)
                }
                resp.status shouldBe HttpStatusCode.OK
                val body = resp.body<ApiResponse<TabularReportDto>>().data!!
                body.reportType shouldBe reportType
                body.reconciled shouldBe true
                body.columns.shouldNotBeEmpty()
            }

            // Dynamic search & sorting on SALES_REPORT
            val filtered = client.get("/api/v1/reports/SALES_REPORT?dateFrom=2026-04-01&dateTo=2026-04-30&q=Alpha&sortBy=grandTotal&sortDir=asc") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<TabularReportDto>>().data!!
            filtered.rowCount shouldBe 1
            filtered.rows.first()["customer"] shouldBe "Toko Alpha"
        }
    }

    test("4. Native Binary Export Excel (.xlsx Apache POI) & PDF (.pdf Apache PDFBox) + Quartz Scheduled Reports") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // A. Export Excel (.xlsx) & parse with Apache POI XSSFWorkbook
            val xlsxResp = client.get("/api/v1/reports/SALES_REPORT/export?format=EXCEL&dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }
            xlsxResp.status shouldBe HttpStatusCode.OK
            xlsxResp.headers[HttpHeaders.ContentDisposition] shouldContain ".xlsx"
            val xlsxBytes = xlsxResp.readRawBytes()
            xlsxBytes.size.toLong() shouldBeGreaterThan 1000L

            XSSFWorkbook(ByteArrayInputStream(xlsxBytes)).use { wb ->
                val sheet = wb.getSheet("SALES_REPORT")!!
                sheet.getRow(0).getCell(0).stringCellValue shouldContain "NERP ENTERPRISE"
                sheet.getRow(2).getCell(0).stringCellValue shouldContain "TEREKONSILIASI"
                sheet.lastRowNum shouldBeGreaterThanOrEqual 7
            }

            // B. Export PDF (.pdf) & parse with Apache PDFBox 3 Loader + PDFTextStripper
            val pdfResp = client.get("/api/v1/reports/PROFITABILITY_REPORT/export?format=PDF&dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }
            pdfResp.status shouldBe HttpStatusCode.OK
            pdfResp.headers[HttpHeaders.ContentDisposition] shouldContain ".pdf"
            val pdfBytes = pdfResp.readRawBytes()
            pdfBytes.size.toLong() shouldBeGreaterThan 500L

            Loader.loadPDF(pdfBytes).use { pdDoc ->
                pdDoc.numberOfPages shouldBeGreaterThanOrEqual 1
                val extracted = PDFTextStripper().getText(pdDoc)
                extracted shouldContain "NERP ENTERPRISE"
                extracted shouldContain "TEREKONSILIASI"
                extracted shouldContain "SKU-GOLD"
            }

            // C. Quartz Scheduled Report: reject invalid cron, create valid cron, trigger run now & verify execution log
            val badCron = client.post("/api/v1/reports/schedules") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateScheduledReportRequest("Invalid Cron", ReportType.SALES_REPORT, ReportExportFormat.EXCEL, "not-a-cron", null, "cfo@nerp.local"))
            }
            badCron.status shouldBe HttpStatusCode.BadRequest
            badCron.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.VALIDATION_ERROR.name

            val sched = client.post("/api/v1/reports/schedules") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateScheduledReportRequest("Laporan Penjualan Harian 07:00", ReportType.SALES_REPORT, ReportExportFormat.PDF, "0 0 7 * * ?", hoId, "direksi@nerp.local"))
            }.body<ApiResponse<ScheduledReportDto>>().data!!

            val execLog = client.post("/api/v1/reports/schedules/${sched.id}/run") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ReportExecutionLogDto>>().data!!
            execLog.status shouldBe "SUCCESS"
            execLog.fileSizeBytes shouldBeGreaterThan 500L

            val logs = client.get("/api/v1/reports/executions") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ReportExecutionLogDto>>>().data!!
            logs.size shouldBeGreaterThanOrEqual 3 // Excel export + PDF export + Scheduled run
        }
    }
})
