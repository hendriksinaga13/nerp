package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.license.LicenseCrypto
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AgingReportDto
import id.nerp.shared.dto.ApLedgerDto
import id.nerp.shared.dto.ArLedgerDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreatePurchaseRequisitionRequest
import id.nerp.shared.dto.CreatePurchaseReturnRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSalesReturnRequest
import id.nerp.shared.dto.CreateStockAdjustmentRequest
import id.nerp.shared.dto.CreateStockTransferRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.CustomerPaymentDto
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.DeliveryOrderItemRequest
import id.nerp.shared.dto.GiroStatus
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.InventoryLedgerDto
import id.nerp.shared.dto.LedgerStatus
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.PaymentAllocationRequest
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseInvoiceItemRequest
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.PurchaseRequisitionDto
import id.nerp.shared.dto.PurchaseRequisitionItemRequest
import id.nerp.shared.dto.PurchaseReturnDto
import id.nerp.shared.dto.PurchaseReturnItemRequest
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SalesReturnDto
import id.nerp.shared.dto.SalesReturnItemRequest
import id.nerp.shared.dto.StockAdjustmentDto
import id.nerp.shared.dto.StockAdjustmentItemRequest
import id.nerp.shared.dto.StockBatchDto
import id.nerp.shared.dto.StockTransferDto
import id.nerp.shared.dto.StockTransferItemRequest
import id.nerp.shared.dto.StockValuationStrategy
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SupplierPaymentDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.WarehouseDto
import id.nerp.shared.dto.WarehouseType
import io.kotest.assertions.throwables.shouldThrow
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.collections.shouldNotBeEmpty
import io.kotest.matchers.shouldBe
import io.kotest.matchers.shouldNotBe
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.post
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
import kotlinx.serialization.json.Json
import org.postgresql.util.PSQLException
import org.testcontainers.containers.PostgreSQLContainer
import java.math.BigDecimal

/**
 * Integration & Concurrency Test Suite Phase 4 (Modules 03–07: Purchasing, Inventory FEFO,
 * Sales & Credit Blocking, Delivery, Returns, AR, AP, Giro, Idempotency)
 * pada PostgreSQL 16 nyata via Testcontainers.
 */
class Phase4OperationalIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_ops_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()

    // Shared fixture IDs across sequential end-to-end operational flow
    var hoId = ""
    var whMainId = ""
    var whSubId = ""
    var supplierId = ""
    var customerId = ""
    var productId = ""
    var pcsId = ""
    var boxId = ""
    var ctnId = ""
    var cashMethodId = ""
    var giroMethodId = ""
    var ap1Id = ""
    var ap2Id = ""
    var ar1Id = ""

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
    }

    fun testConfig() = ServerConfig(
        host = "127.0.0.1",
        port = 0,
        dbUrl = postgres.jdbcUrl,
        dbUser = postgres.username,
        dbPassword = postgres.password,
        dbPoolSize = 18,
        jwtSecret = "test-nerp-jwt-phase4-secret-key-at-least-32-characters-long!",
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

    test("1. Full P2P Flow: PR -> PO -> Partial Goods Receiving (2 Batch FEFO) -> Three-Way Matching -> AP -> Purchase Return + Immutable Ledger") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, login) = client.adminBearer()
            hoId = login.user.branches.first { it.code == "HO" }.id

            // Seed Master Data fixtures
            val cat = client.post("/api/v1/master/categories") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCategoryRequest("FOOD", "Makanan & Minuman"))
            }.body<ApiResponse<CategoryDto>>().data!!
            val brand = client.post("/api/v1/master/brands") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBrandRequest("NGF", "Naga Food"))
            }.body<ApiResponse<BrandDto>>().data!!
            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            pcsId = uoms["PCS"]!!.id
            boxId = uoms["BOX"]!!.id
            ctnId = uoms["CTN"]!!.id

            val prod = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "NG-MILK-01",
                        name = "Susu Naga 250ml",
                        categoryId = cat.id,
                        brandId = brand.id,
                        defaultBuyPrice = Money.of("10000"),
                        defaultSellPrice = Money.of("15000"),
                        uoms = listOf(
                            ProductUomDto(uomId = pcsId, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = boxId, level = 2, baseMultiplier = "12", isBase = false),
                            ProductUomDto(uomId = ctnId, level = 3, baseMultiplier = "144", isBase = false),
                        ),
                    ),
                )
            }.body<ApiResponse<ProductDto>>().data!!
            productId = prod.id

            whMainId = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(hoId, "GDG-MAIN", "Gudang Utama HO", WarehouseType.MAIN))
            }.body<ApiResponse<WarehouseDto>>().data!!.id

            whSubId = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(hoId, "GDG-SUB", "Gudang Transit HO", WarehouseType.TRANSIT))
            }.body<ApiResponse<WarehouseDto>>().data!!.id

            supplierId = client.post("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSupplierRequest("SUP-NG01", "PT Dairy Nusantara", paymentTermDays = 30))
            }.body<ApiResponse<SupplierDto>>().data!!.id

            val retailGroupId = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!.first { it.code == "RETAIL" }.id

            customerId = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerRequest(
                        code = "CUST-OPS-01",
                        name = "Minimarket Naga",
                        customerGroupId = retailGroupId,
                        branchId = hoId,
                        creditLimit = Money.of("1500000"), // Intentionally Rp 1.500.000 to test auto credit approval
                        creditDays = 30,
                    ),
                )
            }.body<ApiResponse<CustomerDto>>().data!!.id

            val methods = client.get("/api/v1/master/payment-methods") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PaymentMethodDto>>>().data!!.associateBy { it.code }
            cashMethodId = methods["CASH"]!!.id
            giroMethodId = methods["GIRO"]!!.id

            // 1) PR -> Approve
            val pr = client.post("/api/v1/purchasing/requisitions") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePurchaseRequisitionRequest(hoId, "2026-12-01", "Restock awal", listOf(PurchaseRequisitionItemRequest(productId, boxId, "20", Money.of("120000")))))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PurchaseRequisitionDto>>().data!!
            pr.status shouldBe DocumentStatus.PENDING_APPROVAL

            val prApproved = client.post("/api/v1/purchasing/requisitions/${pr.id}/approve") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<PurchaseRequisitionDto>>().data!!
            prApproved.status shouldBe DocumentStatus.APPROVED

            // 2) PO (20 BOX @ Rp 120.000 = Rp 2.400.000 + PPN 11% = Rp 2.664.000 -> auto-approved < Rp 10jt threshold)
            val po = client.post("/api/v1/purchasing/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseOrderRequest(
                        branchId = hoId, warehouseId = whMainId, supplierId = supplierId, prId = pr.id,
                        orderDate = "2026-12-02",
                        items = listOf(PurchaseOrderItemRequest(productId, boxId, "20", Money.of("120000"), taxRatePercent = "11")),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PurchaseOrderDto>>().data!!
            po.status shouldBe DocumentStatus.APPROVED
            val poItemId = po.items.first().id

            // 3) Partial Goods Receipt #1: 8 BOX (96 PCS), BATCH-EARLY exp 2027-01-15
            val gr1 = client.post("/api/v1/purchasing/goods-receipts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateGoodsReceiptRequest(
                        purchaseOrderId = po.id, receiptDate = "2026-12-03", supplierDeliveryNo = "SJ-SUP-01",
                        items = listOf(GoodsReceiptItemRequest(poItemId, "8", "BATCH-EARLY", "2027-01-15")),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<GoodsReceiptDto>>().data!!
            gr1.totalCost shouldBe Money.of("960000") // 96 PCS * Rp 10.000

            val poMid = client.get("/api/v1/purchasing/orders") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PurchaseOrderDto>>>().data!!.first { it.id == po.id }
            poMid.status shouldBe DocumentStatus.PARTIAL

            // 4) Partial Goods Receipt #2: 12 BOX (144 PCS), BATCH-LATE exp 2027-06-30 -> completes PO
            val gr2 = client.post("/api/v1/purchasing/goods-receipts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateGoodsReceiptRequest(
                        purchaseOrderId = po.id, receiptDate = "2026-12-04", supplierDeliveryNo = "SJ-SUP-02",
                        items = listOf(GoodsReceiptItemRequest(poItemId, "12", "BATCH-LATE", "2027-06-30")),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<GoodsReceiptDto>>().data!!
            gr2.totalCost shouldBe Money.of("1440000")

            val poDone = client.get("/api/v1/purchasing/orders") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PurchaseOrderDto>>>().data!!.first { it.id == po.id }
            poDone.status shouldBe DocumentStatus.POSTED

            // 5) Three-Way Matching Rejections: Over-quantity & Price Variance
            val badQtyPi = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseInvoiceRequest(
                        po.id, gr1.id, "INV-SUP-ERR1", "2026-12-05",
                        items = listOf(PurchaseInvoiceItemRequest(poItemId, "9", Money.of("120000"))), // GR1 only had 8!
                    ),
                )
            }
            badQtyPi.status shouldBe HttpStatusCode.UnprocessableEntity
            badQtyPi.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.THREE_WAY_MATCH_FAILED.name

            val badPricePi = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseInvoiceRequest(
                        po.id, gr1.id, "INV-SUP-ERR2", "2026-12-05",
                        items = listOf(PurchaseInvoiceItemRequest(poItemId, "8", Money.of("125000"))), // PO price was 120000!
                    ),
                )
            }
            badPricePi.status shouldBe HttpStatusCode.UnprocessableEntity
            badPricePi.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.THREE_WAY_MATCH_FAILED.name

            // 6) Valid Purchase Invoices for GR1 & GR2 -> Create AP Ledgers
            val pi1 = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePurchaseInvoiceRequest(po.id, gr1.id, "INV-SUP-001", "2026-12-05", items = listOf(PurchaseInvoiceItemRequest(poItemId, "8", Money.of("120000")))))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PurchaseInvoiceDto>>().data!!
            ap1Id = pi1.apLedgerId!!

            val pi2 = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreatePurchaseInvoiceRequest(po.id, gr2.id, "INV-SUP-002", "2026-12-06", items = listOf(PurchaseInvoiceItemRequest(poItemId, "12", Money.of("120000")))))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PurchaseInvoiceDto>>().data!!
            ap2Id = pi2.apLedgerId!!

            // 7) Purchase Return: 1 BOX (12 PCS) from BATCH-LATE reduces stock & AP2 balance
            val pret = client.post("/api/v1/purchasing/returns") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseReturnRequest(
                        purchaseInvoiceId = pi2.id, warehouseId = whMainId, returnDate = "2026-12-06", reason = "Kemasan penyok",
                        items = listOf(PurchaseReturnItemRequest(productId, boxId, "BATCH-LATE", "1", Money.of("120000"))),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PurchaseReturnDto>>().data!!
            pret.totalAmount shouldBe Money.of("120000")

            // 8) Verify immutable inventory_ledger PostgreSQL trigger blocks UPDATE and DELETE
            dataSource!!.connection.use { conn ->
                shouldThrow<PSQLException> {
                    conn.createStatement().use { it.executeUpdate("UPDATE inventory_ledger SET qty_delta_base = 999") }
                }
                shouldThrow<PSQLException> {
                    conn.createStatement().use { it.executeUpdate("DELETE FROM inventory_ledger") }
                }
            }
        }
    }

    test("2. Full O2C Flow: Credit Limit Auto-Approval, Multi-level Discount + Bonus, FEFO Deduction & COGS, Sales Invoice -> AR, Sales Return") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Available right now in GDG-MAIN: BATCH-EARLY = 96 PCS (exp 2027-01-15), BATCH-LATE = 132 PCS (exp 2027-06-30)
            // Order: 10 BOX (120 PCS) @ Rp 180.000 disc1=10% -> Net = 1.620.000 + PPN 11% = 1.798.200 (> Rp 1.500.000 Credit Limit!)
            // Plus 1 BOX (12 PCS) Bonus Product (price 0) => Total qty = 132 PCS!
            val so = client.post("/api/v1/sales/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateSalesOrderRequest(
                        branchId = hoId, warehouseId = whMainId, customerId = customerId,
                        orderType = SalesOrderType.TAKING_ORDER, orderDate = "2026-12-07",
                        strategy = StockValuationStrategy.FEFO,
                        items = listOf(
                            SalesOrderItemRequest(productId, boxId, "10", unitPriceOverride = Money.of("180000"), discPercent1 = "10"),
                            SalesOrderItemRequest(productId, boxId, "1", unitPriceOverride = Money.of("180000"), isBonus = true),
                        ),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<SalesOrderDto>>().data!!

            so.status shouldBe DocumentStatus.PENDING_APPROVAL
            so.creditApprovalReason shouldNotBe null
            so.grandTotal shouldBe Money.of("1798200")

            // Manager approves SO -> reserves 132 PCS via FEFO (all 96 PCS of BATCH-EARLY + 36 PCS of BATCH-LATE)
            val approvedSo = client.post("/api/v1/sales/orders/${so.id}/approve") {
                header(HttpHeaders.Authorization, bearer)
            }.also { it.status shouldBe HttpStatusCode.OK }.body<ApiResponse<SalesOrderDto>>().data!!
            approvedSo.status shouldBe DocumentStatus.APPROVED

            val batchesAfterRes = client.get("/api/v1/inventory/batches?warehouseId=$whMainId&productId=$productId") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<StockBatchDto>>>().data!!.associateBy { it.batchNo }
            batchesAfterRes["BATCH-EARLY"]!!.reservedQty shouldBe "96"
            batchesAfterRes["BATCH-EARLY"]!!.availableQty shouldBe "0"
            batchesAfterRes["BATCH-LATE"]!!.reservedQty shouldBe "36"
            batchesAfterRes["BATCH-LATE"]!!.availableQty shouldBe "96"

            // Delivery Order (Surat Jalan) deducts reserved FEFO layers and computes exact COGS (132 * Rp 10.000 = Rp 1.320.000)
            val delivery = client.post("/api/v1/sales/deliveries") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateDeliveryOrderRequest(
                        salesOrderId = so.id, deliveryDate = "2026-12-07", driverName = "Pak Joko", vehicleNo = "B 1234 NRP",
                        items = approvedSo.items.map { DeliveryOrderItemRequest(it.id, it.orderedQty) },
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<DeliveryOrderDto>>().data!!
            delivery.totalCogs shouldBe Money.of("1320000")

            val batchesAfterDel = client.get("/api/v1/inventory/batches?warehouseId=$whMainId&productId=$productId") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<StockBatchDto>>>().data!!.associateBy { it.batchNo }
            batchesAfterDel["BATCH-EARLY"]!!.onHandQty shouldBe "0"
            batchesAfterDel["BATCH-LATE"]!!.onHandQty shouldBe "96"

            // Sales Invoice -> Creates AR Ledger
            val si = client.post("/api/v1/sales/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesInvoiceRequest(so.id, delivery.id, "2026-12-07"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<SalesInvoiceDto>>().data!!
            si.grandTotal shouldBe Money.of("1798200")
            si.totalCogs shouldBe Money.of("1320000")
            ar1Id = si.arLedgerId!!

            // Sales Return: 1 BOX (12 PCS) restores stock & reduces AR1 balance by Rp 179.820
            val sret = client.post("/api/v1/sales/returns") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateSalesReturnRequest(
                        salesInvoiceId = si.id, warehouseId = whMainId, returnDate = "2026-12-08", reason = "Salah kirim varian",
                        items = listOf(SalesReturnItemRequest(productId, boxId, "BATCH-LATE", "2027-06-30", "1", Money.of("179820"), Money.of("120000"))),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<SalesReturnDto>>().data!!
            sret.totalAmount shouldBe Money.of("179820")

            val arAfterReturn = client.get("/api/v1/ar/ledgers?customerId=$customerId") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ArLedgerDto>>>().data!!.first { it.id == ar1Id }
            arAfterReturn.balanceAmount shouldBe Money.of("1618380") // 1.798.200 - 179.820
        }
    }

    test("3. AR & AP Multi-Invoice Payment Allocation, Overpayment, Giro Bounce Reversal, Aging Reports & Idempotency-Key") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Create a 2nd small order (2 BOX = 24 PCS) -> deliver -> invoice -> AR2
            val so2 = client.post("/api/v1/sales/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateSalesOrderRequest(
                        hoId, whMainId, customerId, orderType = SalesOrderType.CANVAS, orderDate = "2026-12-08",
                        items = listOf(SalesOrderItemRequest(productId, boxId, "2", unitPriceOverride = Money.of("180000"))),
                    ),
                )
            }.body<ApiResponse<SalesOrderDto>>().data!!
            val approvedSo2 = if (so2.status == DocumentStatus.PENDING_APPROVAL) {
                client.post("/api/v1/sales/orders/${so2.id}/approve") { header(HttpHeaders.Authorization, bearer) }
                    .body<ApiResponse<SalesOrderDto>>().data!!
            } else so2

            val do2 = client.post("/api/v1/sales/deliveries") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateDeliveryOrderRequest(so2.id, "2026-12-08", items = approvedSo2.items.map { DeliveryOrderItemRequest(it.id, it.orderedQty) }))
            }.body<ApiResponse<DeliveryOrderDto>>().data!!
            val si2 = client.post("/api/v1/sales/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesInvoiceRequest(so2.id, do2.id, "2026-12-08"))
            }.body<ApiResponse<SalesInvoiceDto>>().data!!
            val ar2Id = si2.arLedgerId!! // 2 * 180.000 + 11% = 399.600

            // Multi-invoice AR payment + Rp 50.000 overpayment with Idempotency-Key
            val payReq = CreateCustomerPaymentRequest(
                branchId = hoId, customerId = customerId, paymentMethodId = cashMethodId, paymentDate = "2026-12-09",
                totalAmount = Money.of("1868380"), // 1.618.380 (AR1 full) + 200.000 (AR2 partial) + 50.000 overpayment
                allocations = listOf(
                    PaymentAllocationRequest(ar1Id, Money.of("1618380")),
                    PaymentAllocationRequest(ar2Id, Money.of("200000")),
                ),
            )
            val pay1 = client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "idem-ar-pay-001")
                contentType(ContentType.Application.Json)
                setBody(payReq)
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<CustomerPaymentDto>>().data!!
            pay1.overpaymentAmount shouldBe Money.of("50000")

            // Exact same Idempotency-Key replay returns exact same paymentId without double-allocating!
            val payReplay = client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "idem-ar-pay-001")
                contentType(ContentType.Application.Json)
                setBody(payReq)
            }.body<ApiResponse<CustomerPaymentDto>>().data!!
            payReplay.id shouldBe pay1.id

            // Different payload with same Idempotency-Key -> 409 IDEMPOTENCY_CONFLICT
            val payConflict = client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "idem-ar-pay-001")
                contentType(ContentType.Application.Json)
                setBody(payReq.copy(notes = "Payload diubah!"))
            }
            payConflict.status shouldBe HttpStatusCode.Conflict
            payConflict.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.IDEMPOTENCY_CONFLICT.name

            // Pay remaining AR2 (199.600) using GIRO -> then BOUNCE giro -> AR2 balance must restore to 199.600!
            val giroPay = client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerPaymentRequest(
                        branchId = hoId, customerId = customerId, paymentMethodId = giroMethodId, paymentDate = "2026-12-09",
                        totalAmount = Money.of("199600"), giroNo = "BG-998877", giroDueDate = "2026-12-25", bankName = "BCA",
                        allocations = listOf(PaymentAllocationRequest(ar2Id, Money.of("199600"))),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<CustomerPaymentDto>>().data!!
            giroPay.giroStatus shouldBe GiroStatus.PENDING

            client.post("/api/v1/ar/giros/${giroPay.giroId}/bounce?reason=Saldo%20kurang") {
                header(HttpHeaders.Authorization, bearer)
            }.status shouldBe HttpStatusCode.OK

            val arMap = client.get("/api/v1/ar/ledgers?customerId=$customerId") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ArLedgerDto>>>().data!!.associateBy { it.id }
            arMap[ar1Id]!!.status shouldBe LedgerStatus.PAID
            arMap[ar2Id]!!.status shouldBe LedgerStatus.PARTIAL
            arMap[ar2Id]!!.balanceAmount shouldBe Money.of("199600")

            // AR Aging as of 2027-02-01 (AR2 due 2027-01-07 -> 25 days overdue -> days1To30 bucket!)
            val arAging = client.get("/api/v1/ar/aging?asOfDate=2027-02-01") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<AgingReportDto>>().data!!
            arAging.days1To30 shouldBe Money.of("199600")
            arAging.totalOutstanding shouldBe Money.of("199600")

            // Multi-Invoice Supplier Payment on AP1 & AP2 + AP Aging verification
            val apBefore = client.get("/api/v1/ap/ledgers?supplierId=$supplierId") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ApLedgerDto>>>().data!!.associateBy { it.id }
            val ap1Bal = apBefore[ap1Id]!!.balanceAmount

            val supPay = client.post("/api/v1/ap/payments") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "idem-ap-pay-001")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateSupplierPaymentRequest(
                        branchId = hoId, supplierId = supplierId, paymentMethodId = cashMethodId, paymentDate = "2026-12-09",
                        totalAmount = ap1Bal + Money.of("500000"),
                        allocations = listOf(
                            PaymentAllocationRequest(ap1Id, ap1Bal),
                            PaymentAllocationRequest(ap2Id, Money.of("500000")),
                        ),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<SupplierPaymentDto>>().data!!
            supPay.unallocatedAmount shouldBe Money.ZERO

            val apAfter = client.get("/api/v1/ap/ledgers?supplierId=$supplierId") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ApLedgerDto>>>().data!!.associateBy { it.id }
            apAfter[ap1Id]!!.status shouldBe LedgerStatus.PAID
            apAfter[ap2Id]!!.status shouldBe LedgerStatus.PARTIAL
        }
    }

    test("4. Stock Transfer antar Gudang (FEFO menjaga batch & cost), Stock Opname/Adjustment, dan Stock Card") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Transfer 2 BOX (24 PCS) from GDG-MAIN -> GDG-SUB
            val trf = client.post("/api/v1/inventory/transfers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateStockTransferRequest(
                        sourceWarehouseId = whMainId, destinationWarehouseId = whSubId,
                        transferDate = "2026-12-09", strategy = StockValuationStrategy.FEFO, notes = "Distribusi gudang transit",
                        items = listOf(StockTransferItemRequest(productId, boxId, "2")),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<StockTransferDto>>().data!!
            trf.totalCost shouldBe Money.of("240000") // 24 * Rp 10.000

            // Stock Opname on GDG-SUB: +6 PCS surplus, -2 PCS damaged
            val adj = client.post("/api/v1/inventory/adjustments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateStockAdjustmentRequest(
                        warehouseId = whSubId, adjustmentDate = "2026-12-09", adjustmentKind = "OPNAME", notes = "Stock opname akhir bulan",
                        items = listOf(
                            StockAdjustmentItemRequest(productId, pcsId, "BATCH-LATE", "2027-06-30", "6", Money.of("10000")),
                            StockAdjustmentItemRequest(productId, pcsId, "BATCH-LATE", "2027-06-30", "-2"),
                        ),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<StockAdjustmentDto>>().data!!
            adj.status shouldBe DocumentStatus.POSTED

            val subBatches = client.get("/api/v1/inventory/batches?warehouseId=$whSubId&productId=$productId") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<StockBatchDto>>>().data!!
            subBatches.first().onHandQty shouldBe "28" // 24 + 6 - 2

            val card = client.get("/api/v1/inventory/stock-card?warehouseId=$whSubId&productId=$productId") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<InventoryLedgerDto>>>().data!!
            card.shouldNotBeEmpty()
            card.size shouldBe 3 // TRANSFER_IN + ADJUSTMENT_IN + ADJUSTMENT_OUT
        }
    }

    test("5. Concurrency Stress Test (SELECT FOR UPDATE): 20 coroutine paralel memesan 10 PCS dari stok 100 PCS -> TEPAT 10 sukses, 10 gagal, 0 stok negatif") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Dedicated high-limit customer + fresh product with exactly 100 PCS in GDG-SUB
            val catId = client.get("/api/v1/master/categories") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CategoryDto>>>().data!!.first().id
            val brandId = client.get("/api/v1/master/brands") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<BrandDto>>>().data!!.first().id
            val groupId = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!.first().id

            val stressProd = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "STRESS-100", name = "Produk Uji Concurrency", categoryId = catId, brandId = brandId,
                        defaultBuyPrice = Money.of("1000"), defaultSellPrice = Money.of("2000"),
                        uoms = listOf(
                            ProductUomDto(uomId = pcsId, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = boxId, level = 2, baseMultiplier = "12", isBase = false),
                            ProductUomDto(uomId = ctnId, level = 3, baseMultiplier = "144", isBase = false),
                        ),
                    ),
                )
            }.body<ApiResponse<ProductDto>>().data!!

            val vipCust = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("CUST-VIP-CONC", "Distributor VIP", groupId, hoId, creditLimit = Money.of("999999999")))
            }.body<ApiResponse<CustomerDto>>().data!!

            // Seed exactly 100 PCS into GDG-SUB via Stock Adjustment
            client.post("/api/v1/inventory/adjustments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateStockAdjustmentRequest(
                        whSubId, "2026-12-09", "ADJUSTMENT", "Initial 100 PCS",
                        listOf(StockAdjustmentItemRequest(stressProd.id, pcsId, "BATCH-CONC", "2027-12-31", "100", Money.of("1000"))),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            // Fire 20 parallel coroutines each ordering 10 PCS simultaneously (200 PCS demanded vs 100 PCS available!)
            val statuses = coroutineScope {
                (1..20).map {
                    async {
                        client.post("/api/v1/sales/orders") {
                            header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                            setBody(
                                CreateSalesOrderRequest(
                                    hoId, whSubId, vipCust.id, orderType = SalesOrderType.SALES_ORDER, orderDate = "2026-12-09",
                                    items = listOf(SalesOrderItemRequest(stressProd.id, pcsId, "10")),
                                ),
                            )
                        }.status
                    }
                }.awaitAll()
            }

            statuses.count { it == HttpStatusCode.Created } shouldBe 10
            statuses.count { it == HttpStatusCode.Conflict } shouldBe 10

            val finalBatch = client.get("/api/v1/inventory/batches?warehouseId=$whSubId&productId=${stressProd.id}") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<StockBatchDto>>>().data!!.first()

            BigDecimal(finalBatch.onHandQty).compareTo(BigDecimal("100")) shouldBe 0
            BigDecimal(finalBatch.reservedQty).compareTo(BigDecimal("100")) shouldBe 0
            BigDecimal(finalBatch.availableQty).compareTo(BigDecimal.ZERO) shouldBe 0
        }
    }
})
