package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.license.LicenseCrypto
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AccountingPeriodDto
import id.nerp.shared.dto.AccountingPeriodStatus
import id.nerp.shared.dto.ApLedgerDto
import id.nerp.shared.dto.ArLedgerDto
import id.nerp.shared.dto.BalanceSheetReportDto
import id.nerp.shared.dto.BankReconciliationDto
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
import id.nerp.shared.dto.CreateBankReconciliationRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCashBankTxRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreateJournalEntryRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateStockAdjustmentRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.CustomerPaymentDto
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.DeliveryOrderItemRequest
import id.nerp.shared.dto.GeneralLedgerReportDto
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.InventoryValuationSummaryDto
import id.nerp.shared.dto.JournalEntryDto
import id.nerp.shared.dto.JournalLineRequest
import id.nerp.shared.dto.JournalSourceType
import id.nerp.shared.dto.JournalStatus
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.PaymentAllocationRequest
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.ProfitAndLossReportDto
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseInvoiceItemRequest
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.ReconciliationStatus
import id.nerp.shared.dto.ReverseJournalRequest
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.StockAdjustmentItemRequest
import id.nerp.shared.dto.StockBatchDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SupplierPaymentDto
import id.nerp.shared.dto.TaxSummaryReportDto
import id.nerp.shared.dto.TrialBalanceReportDto
import id.nerp.shared.dto.UnreconciledBankLineDto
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
import kotlinx.serialization.json.Json
import org.postgresql.util.PSQLException
import org.testcontainers.containers.PostgreSQLContainer

/**
 * Integration Test Suite Phase 5 — Module 08: Finance & Accounting
 * Memverifikasi Double-Entry Bookkeeping, Auto-Journal dari Modul 03-07,
 * Rekonsiliasi Sub-Ledger vs General Ledger, Immutability Trigger PostgreSQL,
 * Kas/Bank & Bank Reconciliation, Laporan Keuangan Lengkap (GL, TB, BS, P&L, CF, PPN),
 * serta Period Closing & Closed-Period Lock pada PostgreSQL 16 nyata via Testcontainers.
 */
class Phase5FinanceIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_fin_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()

    // Shared fixture state across sequential accounting lifecycle tests
    var hoId = ""
    var whId = ""
    var productId = ""
    var pcsId = ""
    var cashAccId = ""
    var bankAccId = ""
    var coaByCode: Map<String, ChartOfAccountDto> = emptyMap()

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
        jwtSecret = "test-nerp-jwt-phase5-secret-key-at-least-32-characters-long!",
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

    test("1. Full Operational Auto-Journaling (P2P + O2C + AR/AP + Giro Clearing) dan Rekonsiliasi 100% Sub-Ledger vs GL") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, login) = client.adminBearer()
            hoId = login.user.branches.first { it.code == "HO" }.id

            // Load seeded CoA, UoMs, PaymentMethods
            coaByCode = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!.associateBy { it.code }
            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            pcsId = uoms["PCS"]!!.id
            val boxId = uoms["BOX"]!!.id
            val ctnId = uoms["CTN"]!!.id
            val methods = client.get("/api/v1/master/payment-methods") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PaymentMethodDto>>>().data!!.associateBy { it.code }

            // Seed Master fixtures
            val cat = client.post("/api/v1/master/categories") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateCategoryRequest("FIN-CAT", "Produk Distribusi"))
            }.body<ApiResponse<CategoryDto>>().data!!
            val brand = client.post("/api/v1/master/brands") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateBrandRequest("FIN-BR", "Naga Brand"))
            }.body<ApiResponse<BrandDto>>().data!!
            val prod = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "NG-FIN-01",
                        name = "Kopi Naga 250g",
                        categoryId = cat.id,
                        brandId = brand.id,
                        defaultBuyPrice = Money.of("10000"),
                        defaultSellPrice = Money.of("20000"),
                        uoms = listOf(
                            ProductUomDto(uomId = pcsId, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = boxId, level = 2, baseMultiplier = "12", isBase = false),
                            ProductUomDto(uomId = ctnId, level = 3, baseMultiplier = "144", isBase = false),
                        ),
                    ),
                )
            }.body<ApiResponse<ProductDto>>().data!!
            productId = prod.id

            whId = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(hoId, "GDG-FIN", "Gudang Utama Finance", WarehouseType.MAIN))
            }.body<ApiResponse<WarehouseDto>>().data!!.id

            val supplier = client.post("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSupplierRequest("SUP-FIN-01", "PT Kopi Nusantara", npwp = "01.111.222.3-444.000", paymentTermDays = 30))
            }.body<ApiResponse<SupplierDto>>().data!!

            val retailGroupId = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!.first { it.code == "RETAIL" }.id

            val customer = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerRequest(
                        code = "CUST-FIN-01",
                        name = "Toko Berkah Jaya",
                        customerGroupId = retailGroupId,
                        branchId = hoId,
                        npwp = "02.222.333.4-555.000",
                        creditLimit = Money.of("50000000"),
                        creditDays = 30,
                    ),
                )
            }.body<ApiResponse<CustomerDto>>().data!!

            // A. Opening Capital in Cash & Bank Accounts (2026-04-01)
            val cashAcc = client.post("/api/v1/finance/cash-accounts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCashBankAccountRequest(
                        branchId = hoId,
                        code = "KAS-HO",
                        name = "Kas Operasional HO",
                        accountType = CashBankAccountType.CASH,
                        coaId = coaByCode["1-1100"]!!.id,
                        openingBalance = Money.of("5000000"),
                        openingDate = "2026-04-01",
                    ),
                )
            }.body<ApiResponse<CashBankAccountDto>>().data!!
            cashAccId = cashAcc.id
            cashAcc.currentBookBalance shouldBe Money.of("5000000")

            val bankAcc = client.post("/api/v1/finance/cash-accounts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCashBankAccountRequest(
                        branchId = hoId,
                        code = "BCA-HO",
                        name = "Bank BCA Operasional",
                        accountType = CashBankAccountType.BANK,
                        bankName = "BCA",
                        accountNumber = "1234567890",
                        coaId = coaByCode["1-1200"]!!.id,
                        openingBalance = Money.of("20000000"),
                        openingDate = "2026-04-01",
                    ),
                )
            }.body<ApiResponse<CashBankAccountDto>>().data!!
            bankAccId = bankAcc.id
            bankAcc.currentBookBalance shouldBe Money.of("20000000")

            // B. P2P Flow: PO 100 PCS @ 10,000 + PPN 11% -> GR -> PI -> AP Payment 610,000
            val po = client.post("/api/v1/purchasing/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseOrderRequest(
                        branchId = hoId,
                        warehouseId = whId,
                        supplierId = supplier.id,
                        orderDate = "2026-04-10",
                        items = listOf(PurchaseOrderItemRequest(productId, pcsId, "100", Money.of("10000"), taxRatePercent = "11")),
                    ),
                )
            }.body<ApiResponse<PurchaseOrderDto>>().data!!

            val gr = client.post("/api/v1/purchasing/goods-receipts") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateGoodsReceiptRequest(
                        purchaseOrderId = po.id,
                        receiptDate = "2026-04-10",
                        supplierDeliveryNo = "SJ-SUP-FIN1",
                        items = listOf(GoodsReceiptItemRequest(po.items.first().id, "100", "FIN-B1", "2027-04-10")),
                    ),
                )
            }.body<ApiResponse<GoodsReceiptDto>>().data!!

            val pi = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseInvoiceRequest(
                        purchaseOrderId = po.id,
                        goodsReceiptId = gr.id,
                        supplierInvoiceNo = "INV-SUP-FIN-001",
                        invoiceDate = "2026-04-10",
                        items = listOf(PurchaseInvoiceItemRequest(po.items.first().id, "100", Money.of("10000"))),
                    ),
                )
            }.body<ApiResponse<PurchaseInvoiceDto>>().data!!
            pi.grandTotal shouldBe Money.of("1110000")

            client.post("/api/v1/ap/payments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateSupplierPaymentRequest(
                        branchId = hoId,
                        supplierId = supplier.id,
                        paymentMethodId = methods["BANK_TRF"]!!.id,
                        paymentDate = "2026-04-12",
                        totalAmount = Money.of("610000"),
                        allocations = listOf(PaymentAllocationRequest(pi.apLedgerId!!, Money.of("610000"))),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            // C. O2C Flow: SO 60 PCS @ 20,000 (disc1 10%, PPN 11% -> 1,198,800) -> DO (COGS 600,000) -> SI -> Cash + Giro Cleared
            val so = client.post("/api/v1/sales/orders") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateSalesOrderRequest(
                        branchId = hoId,
                        warehouseId = whId,
                        customerId = customer.id,
                        orderType = SalesOrderType.SALES_ORDER,
                        orderDate = "2026-04-15",
                        items = listOf(
                            SalesOrderItemRequest(
                                productId = productId,
                                uomId = pcsId,
                                qty = "60",
                                unitPriceOverride = Money.of("20000"),
                                discPercent1 = "10",
                            ),
                        ),
                    ),
                )
            }.body<ApiResponse<SalesOrderDto>>().data!!

            val doResp = client.post("/api/v1/sales/deliveries") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateDeliveryOrderRequest(
                        salesOrderId = so.id,
                        deliveryDate = "2026-04-15",
                        items = listOf(DeliveryOrderItemRequest(so.items.first().id, "60")),
                    ),
                )
            }.body<ApiResponse<DeliveryOrderDto>>().data!!
            doResp.totalCogs shouldBe Money.of("600000")

            val si = client.post("/api/v1/sales/invoices") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CreateSalesInvoiceRequest(so.id, doResp.id, "2026-04-15"))
            }.body<ApiResponse<SalesInvoiceDto>>().data!!
            si.grandTotal shouldBe Money.of("1198800")

            // Customer Payment #1 (CASH 500,000)
            client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerPaymentRequest(
                        branchId = hoId,
                        customerId = customer.id,
                        paymentMethodId = methods["CASH"]!!.id,
                        paymentDate = "2026-04-16",
                        totalAmount = Money.of("500000"),
                        allocations = listOf(PaymentAllocationRequest(si.arLedgerId!!, Money.of("500000"))),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            // Customer Payment #2 (GIRO 400,000 -> CLEARED)
            val giroPay = client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerPaymentRequest(
                        branchId = hoId,
                        customerId = customer.id,
                        paymentMethodId = methods["GIRO"]!!.id,
                        paymentDate = "2026-04-17",
                        totalAmount = Money.of("400000"),
                        giroNo = "GR-FIN-001",
                        bankName = "BCA",
                        giroDueDate = "2026-04-20",
                        allocations = listOf(PaymentAllocationRequest(si.arLedgerId!!, Money.of("400000"))),
                    ),
                )
            }.body<ApiResponse<CustomerPaymentDto>>().data!!
            client.post("/api/v1/ar/giros/${giroPay.giroId}/clear") {
                header(HttpHeaders.Authorization, bearer)
            }.status shouldBe HttpStatusCode.OK

            // D. Verify every operational transaction generated a balanced journal & 100% Sub-Ledger <-> GL reconciliation
            val journals = client.get("/api/v1/finance/journals?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<JournalEntryDto>>>().data!!
            journals.map { it.sourceType }.toSet().containsAll(
                setOf(
                    JournalSourceType.OPENING_BALANCE,
                    JournalSourceType.GOODS_RECEIPT,
                    JournalSourceType.PURCHASE_INVOICE,
                    JournalSourceType.AP_PAYMENT,
                    JournalSourceType.DELIVERY_ORDER,
                    JournalSourceType.SALES_INVOICE,
                    JournalSourceType.AR_PAYMENT,
                    JournalSourceType.AR_GIRO_CLEARED,
                ),
            ) shouldBe true
            journals.forEach { j -> j.totalDebit shouldBe j.totalCredit }

            // Reconcile GL 1-1400 (Inventory) vs Inventory Valuation Sub-Ledger
            val invGl = client.get("/api/v1/finance/reports/general-ledger?coaId=${coaByCode["1-1400"]!!.id}&dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<GeneralLedgerReportDto>>().data!!
            val invValuation = client.get("/api/v1/inventory/valuation") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<InventoryValuationSummaryDto>>().data!!
            invGl.endingBalance shouldBe Money.of("400000")
            invGl.endingBalance shouldBe invValuation.totalValuationAmount

            // Reconcile GL 2-1200 (GR/IR) nets to 0
            val grIrGl = client.get("/api/v1/finance/reports/general-ledger?coaId=${coaByCode["2-1200"]!!.id}&dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<GeneralLedgerReportDto>>().data!!
            grIrGl.endingBalance shouldBe Money.ZERO

            // Reconcile GL 1-1300 (AR) vs AR Sub-Ledger
            val arGl = client.get("/api/v1/finance/reports/general-ledger?coaId=${coaByCode["1-1300"]!!.id}&dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<GeneralLedgerReportDto>>().data!!
            val arSubTotal = client.get("/api/v1/ar/ledgers") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ArLedgerDto>>>().data!!.fold(Money.ZERO) { acc, r -> acc + r.balanceAmount }
            arGl.endingBalance shouldBe Money.of("298800")
            arGl.endingBalance shouldBe arSubTotal

            // Reconcile GL 2-1100 (AP) vs AP Sub-Ledger
            val apGl = client.get("/api/v1/finance/reports/general-ledger?coaId=${coaByCode["2-1100"]!!.id}&dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<GeneralLedgerReportDto>>().data!!
            val apSubTotal = client.get("/api/v1/ap/ledgers") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ApLedgerDto>>>().data!!.fold(Money.ZERO) { acc, r -> acc + r.balanceAmount }
            apGl.endingBalance shouldBe Money.of("500000")
            apGl.endingBalance shouldBe apSubTotal
        }
    }

    test("2. Manual Journal: Tolak Unbalanced (422), Trigger PostgreSQL Immutability, dan Jurnal Pembalik (Reversal)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Unbalanced manual journal must fail with 422 JOURNAL_UNBALANCED
            val badResp = client.post("/api/v1/finance/journals") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateJournalEntryRequest(
                        branchId = hoId,
                        entryDate = "2026-04-18",
                        description = "Jurnal cacat tidak seimbang",
                        lines = listOf(
                            JournalLineRequest(coaByCode["6-2000"]!!.id, debit = Money.of("150000")),
                            JournalLineRequest(coaByCode["1-1100"]!!.id, credit = Money.of("100000")),
                        ),
                    ),
                )
            }
            badResp.status shouldBe HttpStatusCode.UnprocessableEntity
            badResp.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.JOURNAL_UNBALANCED.name

            // Valid manual journal
            val manual = client.post("/api/v1/finance/journals") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateJournalEntryRequest(
                        branchId = hoId,
                        entryDate = "2026-04-18",
                        description = "Biaya ekspedisi salah input",
                        lines = listOf(
                            JournalLineRequest(coaByCode["6-2000"]!!.id, debit = Money.of("150000")),
                            JournalLineRequest(coaByCode["1-1100"]!!.id, credit = Money.of("150000")),
                        ),
                    ),
                )
            }.body<ApiResponse<JournalEntryDto>>().data!!
            manual.status shouldBe JournalStatus.POSTED

            // Verify PostgreSQL triggers block direct UPDATE/DELETE on journal_entries & journal_lines
            dataSource!!.connection.use { conn ->
                shouldThrow<PSQLException> {
                    conn.createStatement().execute("UPDATE journal_entries SET total_debit = 999 WHERE id = '${manual.id}'")
                }
                shouldThrow<PSQLException> {
                    conn.createStatement().execute("DELETE FROM journal_entries WHERE id = '${manual.id}'")
                }
                shouldThrow<PSQLException> {
                    conn.createStatement().execute("UPDATE journal_lines SET debit = 999 WHERE journal_entry_id = '${manual.id}'")
                }
            }

            // Correct via Reversing Journal
            val revResp = client.post("/api/v1/finance/journals/${manual.id}/reverse") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(ReverseJournalRequest("2026-04-18", "Salah input nominal ekspedisi"))
            }
            revResp.status shouldBe HttpStatusCode.Created
            val rev = revResp.body<ApiResponse<JournalEntryDto>>().data!!
            rev.sourceType shouldBe JournalSourceType.REVERSAL
            rev.reversedJournalId shouldBe manual.id

            // Original is now marked REVERSED and cannot be reversed twice
            val reloaded = client.get("/api/v1/finance/journals/${manual.id}") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<JournalEntryDto>>().data!!
            reloaded.status shouldBe JournalStatus.REVERSED
            reloaded.reversedByJournalId shouldBe rev.id

            val dupRev = client.post("/api/v1/finance/journals/${manual.id}/reverse") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(ReverseJournalRequest("2026-04-18", "Coba balik dua kali"))
            }
            dupRev.status shouldBe HttpStatusCode.Conflict
            dupRev.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.JOURNAL_ALREADY_REVERSED.name
        }
    }

    test("3. Cash Out (Idempotency-Key), Bank Transfer, dan Bank Reconciliation (Tolak Selisih & Finalisasi Seimbang)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Cash Out 80,000 from Bank BCA (Bank Admin Fee) protected by Idempotency-Key
            val feeReq = CreateCashBankTxRequest(
                branchId = hoId,
                txType = CashBankTxType.CASH_OUT,
                cashBankAccountId = bankAccId,
                counterCoaId = coaByCode["6-9000"]!!.id,
                txDate = "2026-04-20",
                amount = Money.of("80000"),
                cashFlowCategory = CashFlowCategory.OPERATING,
                referenceNo = "ADM-BCA-04",
                description = "Biaya administrasi bank April",
            )
            val tx1 = client.post("/api/v1/finance/cash-transactions") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "idem-bank-fee-04")
                contentType(ContentType.Application.Json)
                setBody(feeReq)
            }.body<ApiResponse<CashBankTransactionDto>>().data!!
            val tx1Replay = client.post("/api/v1/finance/cash-transactions") {
                header(HttpHeaders.Authorization, bearer)
                header("Idempotency-Key", "idem-bank-fee-04")
                contentType(ContentType.Application.Json)
                setBody(feeReq)
            }.body<ApiResponse<CashBankTransactionDto>>().data!!
            tx1Replay.id shouldBe tx1.id
            tx1Replay.txNo shouldBe tx1.txNo

            // Bank Transfer 1,000,000 from Cash HO -> Bank BCA
            client.post("/api/v1/finance/cash-transactions") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCashBankTxRequest(
                        branchId = hoId,
                        txType = CashBankTxType.BANK_TRANSFER,
                        cashBankAccountId = cashAccId,
                        counterAccountId = bankAccId,
                        txDate = "2026-04-21",
                        amount = Money.of("1000000"),
                        cashFlowCategory = CashFlowCategory.OPERATING,
                        description = "Setoran tunai kas ke BCA",
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            // Verify live GL-synced balances: Cash = 4,500,000, Bank = 20,710,000
            val accounts = client.get("/api/v1/finance/cash-accounts") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CashBankAccountDto>>>().data!!.associateBy { it.code }
            accounts["KAS-HO"]!!.currentBookBalance shouldBe Money.of("4500000")
            accounts["BCA-HO"]!!.currentBookBalance shouldBe Money.of("20710000")

            // Bank Reconciliation: fetch 5 unreconciled lines on BCA-HO
            val unrec = client.get("/api/v1/finance/cash-accounts/$bankAccId/unreconciled-lines?asOfDate=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<UnreconciledBankLineDto>>>().data!!
            unrec.size shouldBe 5

            // Leave the 1,000,000 cash deposit (2026-04-21) as deposit in transit; match the first 4 lines (sum = 19,710,000)
            val matched4 = unrec.filterNot { it.entryDate == "2026-04-21" && it.debit == Money.of("1000000") }
            matched4.size shouldBe 4

            // Finalize with wrong statement balance -> 422 RECONCILIATION_UNBALANCED
            val badRecon = client.post("/api/v1/finance/reconciliations") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateBankReconciliationRequest(
                        cashBankAccountId = bankAccId,
                        statementDate = "2026-04-30",
                        statementBalance = Money.of("20000000"),
                        matchedJournalLineIds = matched4.map { it.journalLineId },
                        finalize = true,
                    ),
                )
            }
            badRecon.status shouldBe HttpStatusCode.UnprocessableEntity
            badRecon.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.RECONCILIATION_UNBALANCED.name

            // Finalize with exact statement balance 19,710,000 (difference = 0, outstandingDeposits = 1,000,000)
            val okRecon = client.post("/api/v1/finance/reconciliations") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateBankReconciliationRequest(
                        cashBankAccountId = bankAccId,
                        statementDate = "2026-04-30",
                        statementBalance = Money.of("19710000"),
                        matchedJournalLineIds = matched4.map { it.journalLineId },
                        finalize = true,
                        notes = "Rekonsiliasi Rekening Koran BCA April 2026",
                    ),
                )
            }.body<ApiResponse<BankReconciliationDto>>().data!!
            okRecon.status shouldBe ReconciliationStatus.RECONCILED
            okRecon.bookBalance shouldBe Money.of("20710000")
            okRecon.clearedBalance shouldBe Money.of("19710000")
            okRecon.outstandingDeposits shouldBe Money.of("1000000")
            okRecon.difference shouldBe Money.ZERO

            // Only 1 unreconciled line (deposit in transit) remains
            val remaining = client.get("/api/v1/finance/cash-accounts/$bankAccId/unreconciled-lines?asOfDate=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<UnreconciledBankLineDto>>>().data!!
            remaining.size shouldBe 1
            remaining.first().debit shouldBe Money.of("1000000")
        }
    }

    test("4. Akurasi Matematis Laporan Keuangan: Trial Balance, Profit & Loss, Balance Sheet, Cash Flow, dan Tax Summary") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Trial Balance
            val tb = client.get("/api/v1/finance/reports/trial-balance?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<TrialBalanceReportDto>>().data!!
            tb.balanced shouldBe true
            tb.totalPeriodDebit shouldBe tb.totalPeriodCredit
            tb.totalEndingDebit shouldBe tb.totalEndingCredit
            tb.rows.shouldNotBeEmpty()

            // Profit & Loss: Net Revenue 1,080,000 - COGS 600,000 = Gross Profit 480,000 - Expense 80,000 = Net Profit 400,000
            val pl = client.get("/api/v1/finance/reports/profit-loss?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ProfitAndLossReportDto>>().data!!
            pl.netRevenue shouldBe Money.of("1080000")
            pl.totalCogs shouldBe Money.of("600000")
            pl.grossProfit shouldBe Money.of("480000")
            pl.totalExpenses shouldBe Money.of("80000")
            pl.netProfit shouldBe Money.of("400000")

            // Balance Sheet: Assets 26,018,800 == Liabilities 618,800 + Equity (25,000,000 + NetIncome 400,000)
            val bs = client.get("/api/v1/finance/reports/balance-sheet?asOfDate=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<BalanceSheetReportDto>>().data!!
            bs.balanced shouldBe true
            bs.totalAssets shouldBe Money.of("26018800")
            bs.totalLiabilities shouldBe Money.of("618800")
            bs.currentNetIncome shouldBe Money.of("400000")
            bs.totalEquity shouldBe Money.of("25400000")
            bs.totalLiabilitiesAndEquity shouldBe Money.of("26018800")

            // Cash Flow Statement: Opening 0 + NetChange 25,210,000 == Ending 25,210,000 == GL Cash+Bank (4.5M + 20.71M)
            val cf = client.get("/api/v1/finance/reports/cash-flow?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<CashFlowStatementDto>>().data!!
            cf.reconciledWithGl shouldBe true
            cf.openingCashBalance shouldBe Money.ZERO
            cf.endingCashBalance shouldBe Money.of("25210000")
            cf.glCashEndingBalance shouldBe Money.of("25210000")

            // Tax Summary (PPN Masukan 110,000 vs PPN Keluaran 118,800 -> Kurang Bayar 8,800)
            val tax = client.get("/api/v1/finance/tax/summary?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<TaxSummaryReportDto>>().data!!
            tax.totalInputPpn shouldBe Money.of("110000")
            tax.glInputPpnBalance shouldBe Money.of("110000")
            tax.totalOutputPpn shouldBe Money.of("118800")
            tax.glOutputPpnBalance shouldBe Money.of("118800")
            tax.netPpnPayable shouldBe Money.of("8800")
        }
    }

    test("5. Period Closing (2026-04 -> Laba Ditahan) & Strict Closed-Period Lock (Tolak Jurnal, Kas, dan Operasional)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.adminBearer()

            // Close period 2026-04 with automatic closing journal to Retained Earnings (3-2000)
            val closeResp = client.post("/api/v1/finance/periods/2026-04/close") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(CloseAccountingPeriodRequest(branchId = hoId, generateClosingJournal = true, notes = "Tutup buku April 2026"))
            }
            closeResp.status shouldBe HttpStatusCode.OK
            val closed = closeResp.body<ApiResponse<AccountingPeriodDto>>().data!!
            closed.status shouldBe AccountingPeriodStatus.CLOSED
            closed.closingJournalId shouldNotBe null

            // Post-closing Balance Sheet: CurrentNetIncome == 0, Retained Earnings (3-2000) == 400,000, still 100% balanced!
            val bsAfter = client.get("/api/v1/finance/reports/balance-sheet?asOfDate=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<BalanceSheetReportDto>>().data!!
            bsAfter.balanced shouldBe true
            bsAfter.currentNetIncome shouldBe Money.ZERO
            bsAfter.equity.first { it.coaCode == "3-2000" }.amount shouldBe Money.of("400000")
            bsAfter.totalAssets shouldBe Money.of("26018800")
            bsAfter.totalLiabilitiesAndEquity shouldBe Money.of("26018800")

            // Historical Profit & Loss for 2026-04 still reports accurate 400,000 (CLOSING journal excluded)
            val plAfter = client.get("/api/v1/finance/reports/profit-loss?dateFrom=2026-04-01&dateTo=2026-04-30") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<ProfitAndLossReportDto>>().data!!
            plAfter.netProfit shouldBe Money.of("400000")

            // 1) Manual Journal into CLOSED period -> 409 ACCOUNTING_PERIOD_CLOSED
            val blockedJournal = client.post("/api/v1/finance/journals") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateJournalEntryRequest(
                        branchId = hoId,
                        entryDate = "2026-04-25",
                        description = "Coba selipkan jurnal ke periode tertutup",
                        lines = listOf(
                            JournalLineRequest(coaByCode["6-9000"]!!.id, debit = Money.of("50000")),
                            JournalLineRequest(coaByCode["1-1100"]!!.id, credit = Money.of("50000")),
                        ),
                    ),
                )
            }
            blockedJournal.status shouldBe HttpStatusCode.Conflict
            blockedJournal.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.ACCOUNTING_PERIOD_CLOSED.name

            // 2) Cash Out into CLOSED period -> 409 ACCOUNTING_PERIOD_CLOSED
            val blockedCash = client.post("/api/v1/finance/cash-transactions") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateCashBankTxRequest(
                        branchId = hoId,
                        txType = CashBankTxType.CASH_OUT,
                        cashBankAccountId = cashAccId,
                        counterCoaId = coaByCode["6-9000"]!!.id,
                        txDate = "2026-04-25",
                        amount = Money.of("25000"),
                        description = "Coba kas keluar di periode tutup",
                    ),
                )
            }
            blockedCash.status shouldBe HttpStatusCode.Conflict
            blockedCash.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.ACCOUNTING_PERIOD_CLOSED.name

            // 3) Operational Stock Adjustment into CLOSED period -> 409 ACCOUNTING_PERIOD_CLOSED + FULL ACID ROLLBACK
            val blockedAdj = client.post("/api/v1/inventory/adjustments") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateStockAdjustmentRequest(
                        warehouseId = whId,
                        adjustmentDate = "2026-04-25",
                        adjustmentKind = "OPNAME",
                        notes = "Coba opname mundur ke periode tertutup",
                        items = listOf(StockAdjustmentItemRequest(productId, pcsId, "FIN-B1", qtyDelta = "-5")),
                    ),
                )
            }
            blockedAdj.status shouldBe HttpStatusCode.Conflict
            blockedAdj.body<ApiResponse<Unit>>().error?.code shouldBe ErrorCode.ACCOUNTING_PERIOD_CLOSED.name

            // Verify stock batch rolled back cleanly (still 40 PCS)
            val batches = client.get("/api/v1/inventory/batches?warehouseId=$whId") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<StockBatchDto>>>().data!!
            batches.first().onHandQty shouldBe "40"

            // 4) Next month (2026-05) opens seamlessly and accepts posting
            val mayJournal = client.post("/api/v1/finance/journals") {
                header(HttpHeaders.Authorization, bearer); contentType(ContentType.Application.Json)
                setBody(
                    CreateJournalEntryRequest(
                        branchId = hoId,
                        entryDate = "2026-05-02",
                        description = "Biaya operasional awal Mei 2026",
                        lines = listOf(
                            JournalLineRequest(coaByCode["6-2000"]!!.id, debit = Money.of("100000")),
                            JournalLineRequest(coaByCode["1-1100"]!!.id, credit = Money.of("100000")),
                        ),
                    ),
                )
            }
            mayJournal.status shouldBe HttpStatusCode.Created
            mayJournal.body<ApiResponse<JournalEntryDto>>().data!!.periodCode shouldBe "2026-05"
        }
    }
})
