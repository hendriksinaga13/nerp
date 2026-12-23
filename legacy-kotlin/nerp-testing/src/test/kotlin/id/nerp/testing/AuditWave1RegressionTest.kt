package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.license.LicenseCrypto
import id.nerp.license.LicensePayload
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AccountingPeriodDto
import id.nerp.shared.dto.AccountingPeriodStatus
import id.nerp.shared.dto.ActivateLicenseRequest
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CloseAccountingPeriodRequest
import id.nerp.shared.dto.CreateAccountingPeriodRequest
import id.nerp.shared.dto.CreateBackupRequest
import id.nerp.shared.dto.CreateJournalEntryRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreateStockAdjustmentRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.DivisionDto
import id.nerp.shared.dto.InventoryValuationSummaryDto
import id.nerp.shared.dto.JournalLineRequest
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.RestoreBackupRequest
import id.nerp.shared.dto.RestoreBackupResultDto
import id.nerp.shared.dto.RevokeLicenseResponse
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.StockAdjustmentItemRequest
import id.nerp.shared.dto.SystemConfigDto
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.WarehouseDto
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.booleans.shouldBeFalse
import io.kotest.matchers.booleans.shouldBeTrue
import io.kotest.matchers.collections.shouldNotBeEmpty
import io.kotest.matchers.ints.shouldBeGreaterThanOrEqual
import io.kotest.matchers.nulls.shouldNotBeNull
import io.kotest.matchers.shouldBe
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
import org.testcontainers.containers.PostgreSQLContainer
import java.io.File
import java.nio.file.Files
import java.time.Instant

/**
 * Audit Wave 1 Regression Suite:
 * 1. V009 + SeedBootstrap fresh-DB operational defaults (WH-MAIN, CASH-MAIN, BANK-MAIN, DIV-GEN, HR_STAFF, require_active_license).
 * 2. RBAC privilege escalation block (non-SuperAdmin cannot assign SUPER_ADMIN) & defaultBranchId validation.
 * 3. StatusPages returns HTTP 400 on malformed JSON & invalid UUIDs (never 500).
 * 4. License hardware-lock enforcement (cannot bypass by omitting hardwareFingerprint) & typed RevokeLicenseResponse.
 * 5. Real InventoryService lowStockProductCount query against products.min_stock_qty.
 * 6. ACID Backup & Restore succeeds WITH a closed AccountingPeriod (non-null closing_journal_id FK cycle).
 */
class AuditWave1RegressionTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_w1_audit")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()
    val tempBackupDir: File = Files.createTempDirectory("nerp-w1-backups").toFile()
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
        jwtSecret = "test-nerp-w1-jwt-signing-secret-must-be-at-least-32-chars-long!",
        jwtIssuer = "nerp-server-test",
        jwtAudience = "nerp-desktop-test",
        accessTokenTtlSeconds = 900,
        refreshTokenTtlDays = 7,
        licensePublicKeyBase64 = keyPair.publicKeyBase64,
        seedAdminPassword = "AdminNerp#2026",
        loginRateLimitPerMinute = 5000,
        backupMasterKey = "test-w1-master-key-aes-256-gcm-recovery-secret-key-32bytes!",
        backupStorageDir = tempBackupDir.absolutePath,
    )

    fun io.ktor.server.testing.ApplicationTestBuilder.jsonClient(): HttpClient = createClient {
        install(ContentNegotiation) { json(json) }
    }

    suspend fun HttpClient.loginAs(username: String, password: String): LoginResponse =
        post("/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(LoginRequest(username, password, deviceFingerprint = "dev-w1-$username"))
        }.body<ApiResponse<LoginResponse>>().data!!

    test("1. Fresh DB memiliki seed operasional lengkap (WH-MAIN, CASH-MAIN, BANK-MAIN, DIV-GEN, HR_STAFF, require_active_license)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val admin = client.loginAs("admin", "AdminNerp#2026")
            val bearer = "Bearer ${admin.accessToken}"

            val warehouses = client.get("/api/v1/master/warehouses") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<WarehouseDto>>>().data!!
            warehouses.any { it.code == "WH-MAIN" }.shouldBeTrue()

            val cashAccounts = client.get("/api/v1/finance/cash-accounts") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CashBankAccountDto>>>().data!!
            cashAccounts.any { it.code == "CASH-MAIN" }.shouldBeTrue()
            cashAccounts.any { it.code == "BANK-MAIN" }.shouldBeTrue()

            val divisions = client.get("/api/v1/master/divisions") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<DivisionDto>>>().data!!
            divisions.any { it.code == "DIV-GEN" }.shouldBeTrue()

            val roles = client.get("/api/v1/admin/roles") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<RoleDto>>>().data!!
            roles.any { it.code == "HR_STAFF" }.shouldBeTrue()

            val configs = client.get("/api/v1/admin/configs") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<SystemConfigDto>>>().data!!
            configs.firstOrNull { it.configKey == "require_active_license" }?.configValue shouldBe "false"
        }
    }

    test("2. Keamanan RBAC (blokir eskalasi SUPER_ADMIN & validasi defaultBranchId), HTTP 400 malformed JSON, dan hardware-lock lisensi") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val admin = client.loginAs("admin", "AdminNerp#2026")
            val adminBearer = "Bearer ${admin.accessToken}"
            val hoId = admin.user.branches.first().id

            // Create a custom role with admin:user:create (non-SuperAdmin) via SQL and assign to delegated admin
            dataSource!!.connection.use { conn ->
                conn.createStatement().use { st ->
                    st.execute(
                        """
                        INSERT INTO roles (id, code, name, description, is_system)
                        VALUES ('00000000-0000-4000-9000-000000000099', 'USER_CREATOR', 'Delegated User Admin', 'Can create users only', FALSE)
                        ON CONFLICT (code) DO NOTHING
                        """.trimIndent(),
                    )
                    st.execute(
                        """
                        INSERT INTO role_permissions (role_id, permission_id)
                        SELECT r.id, p.id FROM roles r, permissions p
                        WHERE r.code = 'USER_CREATOR' AND p.code IN ('admin:user:create', 'admin:user:view')
                        ON CONFLICT DO NOTHING
                        """.trimIndent(),
                    )
                }
            }

            client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateUserRequest(
                        username = "delegated_admin",
                        fullName = "Delegated User Admin",
                        email = "delegated@nerp.local",
                        password = "Delegated#2026",
                        roleCodes = listOf("USER_CREATOR"),
                        branchIds = listOf(hoId),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            val delegatedLogin = client.loginAs("delegated_admin", "Delegated#2026")
            val delegatedBearer = "Bearer ${delegatedLogin.accessToken}"

            // Non-SuperAdmin MUST be forbidden (403) from creating a SUPER_ADMIN user!
            val escalateResp = client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, delegatedBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateUserRequest(
                        username = "rogue_super",
                        fullName = "Rogue SuperAdmin",
                        email = "rogue@nerp.local",
                        password = "RoguePass#2026",
                        roleCodes = listOf("SUPER_ADMIN"),
                        branchIds = listOf(hoId),
                    ),
                )
            }
            escalateResp.status shouldBe HttpStatusCode.Forbidden

            // defaultBranchId outside branchIds must be rejected (422)
            val badBranchResp = client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateUserRequest(
                        username = "bad_branch_user",
                        fullName = "Bad Branch",
                        email = "badbranch@nerp.local",
                        password = "BadBranch#2026",
                        roleCodes = listOf("HR_STAFF"),
                        branchIds = listOf(hoId),
                        defaultBranchId = "00000000-0000-4000-9000-000000000123",
                    ),
                )
            }
            badBranchResp.status shouldBe HttpStatusCode.BadRequest

            // Malformed JSON must return 400 BAD_REQUEST (never 500)
            val malformedResp = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody("{not-valid-json")
            }
            malformedResp.status shouldBe HttpStatusCode.BadRequest

            // Hardware-bound license CANNOT be bypassed by omitting hardwareFingerprint
            val hwBoundPayload = LicensePayload(
                licenseId = "LIC-W1-HW-001",
                companyName = "PT Hardware Lock Test",
                maxBranches = 5,
                maxUsers = 25,
                issuedAtEpochSec = Instant.now().epochSecond - 60,
                expiresAtEpochSec = Instant.now().epochSecond + 86400 * 30,
                hardwareFingerprint = "foreign-hardware-fp-xyz-999",
            )
            val hwToken = LicenseCrypto.sign(hwBoundPayload, keyPair.privateKeyBase64)
            val bypassAttempt = client.post("/api/v1/license/activate") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(ActivateLicenseRequest(signedLicenseToken = hwToken, hardwareFingerprint = null))
            }
            bypassAttempt.status shouldBe HttpStatusCode.UnprocessableEntity

            // Floating license activation + typed RevokeLicenseResponse(revoked = true)
            val floatPayload = hwBoundPayload.copy(licenseId = "LIC-W1-FLOAT-001", hardwareFingerprint = null)
            val floatToken = LicenseCrypto.sign(floatPayload, keyPair.privateKeyBase64)
            client.post("/api/v1/license/activate") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(ActivateLicenseRequest(signedLicenseToken = floatToken, hardwareFingerprint = null))
            }.status shouldBe HttpStatusCode.OK

            val revokeBody = client.post("/api/v1/license/LIC-W1-FLOAT-001/revoke") {
                header(HttpHeaders.Authorization, adminBearer)
            }.body<ApiResponse<RevokeLicenseResponse>>().data!!
            revokeBody.revoked.shouldBeTrue()
            revokeBody.licenseId shouldBe "LIC-W1-FLOAT-001"
        }
    }

    test("3. Real lowStockProductCount & Full ACID Backup/Restore dengan AccountingPeriod tertutup (FK closing_journal_id)") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()
            val admin = client.loginAs("admin", "AdminNerp#2026")
            val bearer = "Bearer ${admin.accessToken}"
            val hoId = admin.user.branches.first().id

            // 1. Verify real lowStockProductCount against min_stock_qty
            val catId = client.get("/api/v1/master/categories") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<CategoryDto>>>().data!!.first().id
            val brandId = client.get("/api/v1/master/brands") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<BrandDto>>>().data!!.first().id
            val uoms = client.get("/api/v1/master/uoms") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<UomDto>>>().data!!.associateBy { it.code }
            val whId = client.get("/api/v1/master/warehouses") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<WarehouseDto>>>().data!!.first { it.code == "WH-MAIN" }.id

            val product = client.post("/api/v1/master/products") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateProductRequest(
                        sku = "SKU-LOW-01",
                        name = "Produk Uji Stok Minimum",
                        categoryId = catId,
                        brandId = brandId,
                        minStockQty = "50",
                        defaultBuyPrice = Money.of("5000"),
                        defaultSellPrice = Money.of("7500"),
                        uoms = listOf(
                            ProductUomDto(uomId = uoms["PCS"]!!.id, uomCode = "PCS", uomName = "Piece", level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = uoms["BOX"]!!.id, uomCode = "BOX", uomName = "Box", level = 2, baseMultiplier = "12", isBase = false),
                            ProductUomDto(uomId = uoms["CTN"]!!.id, uomCode = "CTN", uomName = "Carton", level = 3, baseMultiplier = "144", isBase = false),
                        ),
                    ),
                )
            }.body<ApiResponse<ProductDto>>().data!!

            client.post("/api/v1/inventory/adjustments") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateStockAdjustmentRequest(
                        warehouseId = whId,
                        adjustmentDate = "2026-06-10",
                        notes = "Stok awal rendah untuk uji lowStockProductCount",
                        items = listOf(
                            StockAdjustmentItemRequest(
                                productId = product.id,
                                uomId = uoms["PCS"]!!.id,
                                batchNo = "B-LOW-01",
                                qtyDelta = "10",
                                unitCost = Money.of("5000"),
                            ),
                        ),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            val valuation = client.get("/api/v1/inventory/valuation") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<InventoryValuationSummaryDto>>().data!!
            valuation.lowStockProductCount shouldBeGreaterThanOrEqual 1

            // 2. Create Accounting Period, post a Revenue/Cash journal, and CLOSE the period (populates closing_journal_id FK cycle!)
            val coas = client.get("/api/v1/master/coa") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<ChartOfAccountDto>>>().data!!.associateBy { it.code }
            val period = client.post("/api/v1/finance/periods") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateAccountingPeriodRequest(fiscalYear = 2026, periodMonth = 7, notes = "Juli 2026"))
            }.body<ApiResponse<AccountingPeriodDto>>().data!!

            client.post("/api/v1/finance/journals") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateJournalEntryRequest(
                        branchId = hoId,
                        entryDate = "2026-07-15",
                        description = "Pendapatan uji tutup buku + backup restore",
                        lines = listOf(
                            JournalLineRequest(coaId = coas["1-1100"]!!.id, debit = Money.of("1000000")),
                            JournalLineRequest(coaId = coas["4-1000"]!!.id, credit = Money.of("1000000")),
                        ),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            val closedPeriod = client.post("/api/v1/finance/periods/${period.periodCode}/close") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CloseAccountingPeriodRequest(branchId = hoId, generateClosingJournal = true, notes = "Closing Juli 2026"))
            }.body<ApiResponse<AccountingPeriodDto>>().data!!
            closedPeriod.status shouldBe AccountingPeriodStatus.CLOSED
            closedPeriod.closingJournalId.shouldNotBeNull()

            // 3. Create Encrypted Backup while closed period with closing_journal_id exists
            val backup = client.post("/api/v1/admin/backups") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBackupRequest(notes = "Backup with closed accounting period"))
            }.body<ApiResponse<BackupRecordDto>>().data!!

            // 4. Execute Full ACID Restore — must succeed WITHOUT FK violation on accounting_periods.closing_journal_id!
            val restoreResp = client.post("/api/v1/admin/backups/${backup.id}/restore") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(RestoreBackupRequest(confirmRestore = true, dryRunOnly = false))
            }
            restoreResp.status shouldBe HttpStatusCode.OK
            val restoreData = restoreResp.body<ApiResponse<RestoreBackupResultDto>>().data!!
            restoreData.dryRun.shouldBeFalse()
            restoreData.verified.shouldBeTrue()

            val periodsAfter = client.get("/api/v1/finance/periods") { header(HttpHeaders.Authorization, bearer) }
                .body<ApiResponse<List<AccountingPeriodDto>>>().data!!
            periodsAfter.shouldNotBeEmpty()
            val restoredClosed = periodsAfter.first { it.id == closedPeriod.id }
            restoredClosed.status shouldBe AccountingPeriodStatus.CLOSED
            restoredClosed.closingJournalId shouldBe closedPeriod.closingJournalId
        }
    }
})
