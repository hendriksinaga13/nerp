package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.license.LicenseCrypto
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateChartOfAccountRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDepartmentRequest
import id.nerp.shared.dto.CreateDistributionRouteRequest
import id.nerp.shared.dto.CreateDivisionRequest
import id.nerp.shared.dto.CreatePaymentMethodRequest
import id.nerp.shared.dto.CreateProductPriceRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePromoGroupRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.DepartmentDto
import id.nerp.shared.dto.DistributionRouteDto
import id.nerp.shared.dto.DivisionDto
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.PaymentMethodType
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductPriceDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.PromoGroupDto
import id.nerp.shared.dto.PromoType
import id.nerp.shared.dto.ResolvePriceRequest
import id.nerp.shared.dto.ResolvedPriceResponse
import id.nerp.shared.dto.SalesmanDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.UpdateProductRequest
import id.nerp.shared.dto.WarehouseDto
import id.nerp.shared.dto.WarehouseType
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.collections.shouldContainExactly
import io.kotest.matchers.collections.shouldNotBeEmpty
import io.kotest.matchers.ints.shouldBeGreaterThanOrEqual
import io.kotest.matchers.shouldBe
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
import kotlinx.serialization.json.Json
import org.testcontainers.containers.PostgreSQLContainer

/**
 * Integration Test Suite Phase 3 (Core Master Data — Module 02)
 * menggunakan PostgreSQL 16 nyata via Testcontainers.
 */
class Phase3MasterDataIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_master_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()

    beforeSpec {
        postgres.start()
        dataSource = HikariDataSource(
            HikariConfig().apply {
                jdbcUrl = postgres.jdbcUrl
                username = postgres.username
                password = postgres.password
                driverClassName = "org.postgresql.Driver"
                maximumPoolSize = 10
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
        dbPoolSize = 8,
        jwtSecret = "test-nerp-jwt-phase3-secret-key-at-least-32-characters-long!",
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

    suspend fun HttpClient.loginBearer(username: String, password: String): Pair<String, LoginResponse> {
        val resp = post("/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(LoginRequest(username, password))
        }.body<ApiResponse<LoginResponse>>().data!!
        return "Bearer ${resp.accessToken}" to resp
    }

    test("1. Migrasi V002 menyemai UoM dasar, Customer Group, Chart of Accounts standar Indonesia, dan Payment Method") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.loginBearer("admin", "AdminNerp#2026")

            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!
            uoms.map { it.code }.containsAll(listOf("PCS", "BOX", "CTN")) shouldBe true

            val groups = client.get("/api/v1/master/customer-groups") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CustomerGroupDto>>>().data!!
            groups.map { it.code }.containsAll(listOf("GENERAL", "RETAIL", "WHOLESALE", "MODERN_TRADE")) shouldBe true

            val coa = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!
            coa.size shouldBeGreaterThanOrEqual 25
            coa.any { it.code == "1-1400" && it.isPostable } shouldBe true
            coa.any { it.code == "1-0000" && !it.isPostable } shouldBe true

            val methods = client.get("/api/v1/master/payment-methods") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<PaymentMethodDto>>>().data!!
            methods.any { it.code == "GIRO" && it.requiresClearing } shouldBe true
        }
    }

    test("2. Produk wajib minimal 3 satuan konsisten, Optimistic Locking menolak versi usang, dan audit log mencatat before/after") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, _) = client.loginBearer("admin", "AdminNerp#2026")

            val cat = client.post("/api/v1/master/categories") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateCategoryRequest("BEV", "Minuman Kemasan"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<CategoryDto>>().data!!

            val brand = client.post("/api/v1/master/brands") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBrandRequest("NAGA", "Naga Fresh"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<BrandDto>>().data!!

            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            val pcs = uoms["PCS"]!!.id
            val box = uoms["BOX"]!!.id
            val ctn = uoms["CTN"]!!.id

            // Reject < 3 UoMs
            val tooFewResp = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "NF-TEA-01",
                        name = "Teh Naga 350ml",
                        categoryId = cat.id,
                        brandId = brand.id,
                        defaultBuyPrice = Money.of("2500"),
                        defaultSellPrice = Money.of("3500"),
                        uoms = listOf(
                            ProductUomDto(uomId = pcs, level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = box, level = 2, baseMultiplier = "12", isBase = false),
                        ),
                    ),
                )
            }
            tooFewResp.status shouldBe HttpStatusCode.BadRequest
            tooFewResp.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.VALIDATION_ERROR.name

            // Create valid 3-level product (PCS=1, BOX=12, CTN=144)
            val created = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "NF-TEA-01",
                        name = "Teh Naga 350ml",
                        categoryId = cat.id,
                        brandId = brand.id,
                        defaultBuyPrice = Money.of("2500"),
                        defaultSellPrice = Money.of("3500"),
                        uoms = listOf(
                            ProductUomDto(uomId = pcs, level = 1, baseMultiplier = "1", isBase = true, barcode = "8990001000011"),
                            ProductUomDto(uomId = box, level = 2, baseMultiplier = "12", isBase = false, barcode = "8990001000028"),
                            ProductUomDto(uomId = ctn, level = 3, baseMultiplier = "144", isBase = false, barcode = "8990001000035"),
                        ),
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<ProductDto>>().data!!

            created.uoms.map { it.uomCode } shouldContainExactly listOf("PCS", "BOX", "CTN")
            created.version shouldBe 0L

            // Update with valid version 0 -> increments version to 1
            val updated = client.put("/api/v1/master/products/${created.id}") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    UpdateProductRequest(
                        name = "Teh Naga Original 350ml",
                        categoryId = cat.id,
                        brandId = brand.id,
                        defaultBuyPrice = Money.of("2600"),
                        defaultSellPrice = Money.of("3700"),
                        taxRatePercent = "11.0000",
                        minStockQty = "100",
                        maxStockQty = "5000",
                        reorderPointQty = "300",
                        uoms = created.uoms,
                        version = 0L,
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.OK }.body<ApiResponse<ProductDto>>().data!!
            updated.version shouldBe 1L
            updated.defaultSellPrice shouldBe Money.of("3700")

            // Stale version update (version=0 again) -> must fail with 409 CONCURRENCY_VERSION_MISMATCH
            val conflictResp = client.put("/api/v1/master/products/${created.id}") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    UpdateProductRequest(
                        name = "Stale Edit",
                        categoryId = cat.id,
                        brandId = brand.id,
                        defaultBuyPrice = Money.of("2600"),
                        defaultSellPrice = Money.of("3900"),
                        taxRatePercent = "11.0000",
                        minStockQty = "100",
                        maxStockQty = "5000",
                        reorderPointQty = "300",
                        uoms = created.uoms,
                        version = 0L,
                    ),
                )
            }
            conflictResp.status shouldBe HttpStatusCode.Conflict
            conflictResp.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.CONCURRENCY_VERSION_MISMATCH.name

            // Verify Audit Log captured both beforeValue and afterValue on UPDATE
            val logs = client.get("/api/v1/admin/audit-logs?module=MASTER_PRODUCT&action=UPDATE&documentId=${created.id}") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<AuditLogDto>>>().data!!
            logs.shouldNotBeEmpty()
            logs.first().beforeValue!!.contains("Teh Naga 350ml") shouldBe true
            logs.first().afterValue!!.contains("Teh Naga Original 350ml") shouldBe true
        }
    }

    test("3. Mesin Resolusi Harga Bertingkat memilih aturan paling spesifik (Cabang + Group + MinQty + Periode + Satuan)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (bearer, adminSession) = client.loginBearer("admin", "AdminNerp#2026")
            val hoId = adminSession.user.branches.first { it.code == "HO" }.id

            val product = client.get("/api/v1/master/products?q=NF-TEA-01") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<ProductDto>>>().data!!.first()
            val ctnId = product.uoms.first { it.uomCode == "CTN" }.uomId
            val boxId = product.uoms.first { it.uomCode == "BOX" }.uomId

            val groups = client.get("/api/v1/master/customer-groups") {
                header(HttpHeaders.Authorization, bearer)
            }.body<ApiResponse<List<CustomerGroupDto>>>().data!!.associateBy { it.code }
            val wholesaleId = groups["WHOLESALE"]!!.id
            val retailId = groups["RETAIL"]!!.id

            // Rule 1: Global CTN minQty=1 -> Rp 480.000
            client.post("/api/v1/master/prices") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateProductPriceRequest(product.id, ctnId, PriceType.SELL, null, null, "1", Money.of("480000"), "2026-01-01", "2026-12-31"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<ProductPriceDto>>()

            // Rule 2: Wholesale (any branch) CTN minQty=10 -> Rp 450.000
            client.post("/api/v1/master/prices") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateProductPriceRequest(product.id, ctnId, PriceType.SELL, null, wholesaleId, "10", Money.of("450000"), "2026-01-01", "2026-12-31"))
            }.status shouldBe HttpStatusCode.Created

            // Rule 3: HO + Wholesale CTN minQty=1 -> Rp 465.000
            client.post("/api/v1/master/prices") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateProductPriceRequest(product.id, ctnId, PriceType.SELL, hoId, wholesaleId, "1", Money.of("465000"), "2026-12-01", "2026-12-31"))
            }.status shouldBe HttpStatusCode.Created

            // Rule 4: HO + Wholesale CTN minQty=50 -> Rp 435.000
            client.post("/api/v1/master/prices") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateProductPriceRequest(product.id, ctnId, PriceType.SELL, hoId, wholesaleId, "50", Money.of("435000"), "2026-12-01", "2026-12-31"))
            }.status shouldBe HttpStatusCode.Created

            // Case A: HO + Wholesale qty=60 on 2026-12-10 -> matches Rule 4 (BRANCH_GROUP_TIER, minQty 50, Rp 435.000)
            val resA = client.post("/api/v1/master/prices/resolve") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(ResolvePriceRequest(product.id, ctnId, PriceType.SELL, hoId, wholesaleId, "60", "2026-12-10"))
            }.body<ApiResponse<ResolvedPriceResponse>>().data!!
            resA.resolvedPrice shouldBe Money.of("435000")
            resA.matchedScope shouldBe "BRANCH_GROUP_TIER"

            // Case B: HO + Wholesale qty=20 on 2026-11-15 (before Dec HO rule) -> matches Rule 2 (GROUP_TIER, Rp 450.000)
            val resB = client.post("/api/v1/master/prices/resolve") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(ResolvePriceRequest(product.id, ctnId, PriceType.SELL, hoId, wholesaleId, "20", "2026-11-15"))
            }.body<ApiResponse<ResolvedPriceResponse>>().data!!
            resB.resolvedPrice shouldBe Money.of("450000")
            resB.matchedScope shouldBe "GROUP_TIER"

            // Case C: Retail qty=5 on 2026-12-10 -> falls back to Rule 1 (GLOBAL_TIER, Rp 480.000)
            val resC = client.post("/api/v1/master/prices/resolve") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(ResolvePriceRequest(product.id, ctnId, PriceType.SELL, hoId, retailId, "5", "2026-12-10"))
            }.body<ApiResponse<ResolvedPriceResponse>>().data!!
            resC.resolvedPrice shouldBe Money.of("480000")
            resC.matchedScope shouldBe "GLOBAL_TIER"

            // Case D: BOX (no explicit price rule) -> falls back to defaultSellPrice (3700) × 12 = Rp 44.400
            val resD = client.post("/api/v1/master/prices/resolve") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(ResolvePriceRequest(product.id, boxId, PriceType.SELL, hoId, retailId, "1", "2026-12-10"))
            }.body<ApiResponse<ResolvedPriceResponse>>().data!!
            resD.resolvedPrice shouldBe Money.of("44400")
            resD.matchedScope shouldBe "DEFAULT_PRODUCT_SCALED"
        }
    }

    test("4. Pelanggan, Supplier, Gudang, Divisi, Departemen, Salesman, Rute, Promo, PaymentMethod, CoA & Isolasi Cabang") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val (adminBearer, _) = client.loginBearer("admin", "AdminNerp#2026")

            // Create two branches
            val jkt = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBranchRequest("JKT", "Cabang Jakarta"))
            }.body<ApiResponse<BranchDto>>().data!!

            val sby = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBranchRequest("SBY", "Cabang Surabaya"))
            }.body<ApiResponse<BranchDto>>().data!!

            // Division, Department, Warehouse, Salesman, Customer, Supplier, Route, Promo, PaymentMethod, CoA
            val div = client.post("/api/v1/master/divisions") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateDivisionRequest("FMCG", "Divisi FMCG"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<DivisionDto>>().data!!

            client.post("/api/v1/master/departments") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateDepartmentRequest(jkt.id, div.id, "SLS-JKT", "Departemen Penjualan JKT"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<DepartmentDto>>()

            val whJkt = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(jkt.id, "GDG-JKT-01", "Gudang Utama Jakarta", WarehouseType.MAIN))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<WarehouseDto>>().data!!

            val whSby = client.post("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateWarehouseRequest(sby.id, "GDG-SBY-01", "Gudang Utama Surabaya", WarehouseType.MAIN))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<WarehouseDto>>().data!!

            val salesman = client.post("/api/v1/master/salesmen") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateSalesmanRequest("SLM-01", "Andi Pratama", jkt.id, div.id, salesType = "TAKING_ORDER"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<SalesmanDto>>().data!!

            val retailGroupId = client.get("/api/v1/master/customer-groups") {
                header(HttpHeaders.Authorization, adminBearer)
            }.body<ApiResponse<List<CustomerGroupDto>>>().data!!.first { it.code == "RETAIL" }.id

            val custJkt = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerRequest(
                        code = "CUST-JKT-01",
                        name = "Toko Makmur Jaya",
                        customerGroupId = retailGroupId,
                        branchId = jkt.id,
                        salesmanId = salesman.id,
                        city = "Jakarta",
                        creditLimit = Money.of("50000000"),
                        creditDays = 30,
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<CustomerDto>>().data!!

            val custSby = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerRequest(
                        code = "CUST-SBY-01",
                        name = "CV Surya Abadi",
                        customerGroupId = retailGroupId,
                        branchId = sby.id,
                        city = "Surabaya",
                        creditLimit = Money.of("75000000"),
                        creditDays = 45,
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<CustomerDto>>().data!!

            client.post("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateSupplierRequest("SUP-01", "PT Pabrik Minuman Nusantara", city = "Bekasi", paymentTermDays = 30))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<SupplierDto>>()

            val route = client.post("/api/v1/master/routes") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateDistributionRouteRequest("RUTE-JKT-SEN", "Rute Jakarta Utara Senin", jkt.id, salesman.id, "MONDAY", listOf(custJkt.id)))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<DistributionRouteDto>>().data!!
            route.customerIds shouldContainExactly listOf(custJkt.id)

            client.post("/api/v1/master/promo-groups") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreatePromoGroupRequest("PRM-DES26", "Promo Akhir Tahun 5%", PromoType.DISCOUNT_PERCENT, "5.0000", "2026-12-01", "2026-12-31"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PromoGroupDto>>()

            // CoA hierarchy validation: creating under a postable account must fail, under header succeeds
            val coas = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, adminBearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!.associateBy { it.code }
            val expenseHeader = coas["6-0000"]!!.id
            val cashPostable = coas["1-1100"]!!.id

            val badParentCoa = client.post("/api/v1/master/coa") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateChartOfAccountRequest("1-1101", "Kas Sub Salah", AccountType.ASSET, NormalBalance.DEBIT, cashPostable, true))
            }
            badParentCoa.status shouldBe HttpStatusCode.BadRequest

            val newCoa = client.post("/api/v1/master/coa") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateChartOfAccountRequest("6-3000", "Beban Promosi & Pemasaran", AccountType.EXPENSE, NormalBalance.DEBIT, expenseHeader, true))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<ChartOfAccountDto>>().data!!

            client.post("/api/v1/master/payment-methods") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreatePaymentMethodRequest("VA_BCA", "Virtual Account BCA", PaymentMethodType.BANK_TRANSFER, coas["1-1200"]!!.id, false))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<PaymentMethodDto>>()

            // Branch Manager scoped ONLY to JKT cannot see SBY warehouses/customers or create customer in SBY
            client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateUserRequest(
                        username = "bm_jkt",
                        fullName = "Branch Manager Jakarta",
                        email = "bm.jkt@nerp.local",
                        password = "ManagerPass#1",
                        roleCodes = listOf("BRANCH_MANAGER"),
                        branchIds = listOf(jkt.id),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            val (jktBearer, _) = client.loginBearer("bm_jkt", "ManagerPass#1")

            val jktCustomers = client.get("/api/v1/master/customers") { header(HttpHeaders.Authorization, jktBearer) }
                .body<ApiResponse<List<CustomerDto>>>().data!!
            jktCustomers.map { it.code } shouldContainExactly listOf("CUST-JKT-01")

            val jktWarehouses = client.get("/api/v1/master/warehouses") { header(HttpHeaders.Authorization, jktBearer) }
                .body<ApiResponse<List<WarehouseDto>>>().data!!
            jktWarehouses.map { it.code } shouldContainExactly listOf("GDG-JKT-01")

            val crossBranchCust = client.post("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, jktBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateCustomerRequest("CUST-ILLEGAL", "Toko Ilegal", retailGroupId, sby.id))
            }
            crossBranchCust.status shouldBe HttpStatusCode.Forbidden
            crossBranchCust.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.BRANCH_ACCESS_DENIED.name

            // Verify SQLDelight Desktop LocalCacheStore caches real Master Data entities cleanly
            val products = client.get("/api/v1/master/products") { header(HttpHeaders.Authorization, adminBearer) }
                .body<ApiResponse<List<ProductDto>>>().data!!
            LocalCacheStore.openInMemory().use { cache ->
                cache.saveProducts(products)
                cache.saveCustomers(listOf(custJkt, custSby))
                cache.saveWarehouses(listOf(whJkt, whSby))
                cache.saveChartOfAccounts(listOf(newCoa))

                cache.getCachedProducts().first().uoms.size shouldBe 3
                cache.getCachedCustomers().map { it.code } shouldContainExactly listOf("CUST-JKT-01", "CUST-SBY-01")
                cache.getCachedWarehouses().map { it.code } shouldContainExactly listOf("GDG-JKT-01", "GDG-SBY-01")
                cache.getCachedChartOfAccounts().first().code shouldBe "6-3000"
            }
        }
    }
})
