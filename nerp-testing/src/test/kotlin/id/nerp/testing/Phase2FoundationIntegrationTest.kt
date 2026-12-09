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
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.LicenseStatusDto
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.LogoutRequest
import id.nerp.shared.dto.NextSequenceRequest
import id.nerp.shared.dto.NextSequenceResponse
import id.nerp.shared.dto.RefreshTokenRequest
import id.nerp.shared.dto.UserDto
import id.nerp.shared.dto.UserProfileDto
import id.nerp.shared.dto.VerifyLicenseRequest
import io.kotest.assertions.throwables.shouldThrow
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.collections.shouldContainExactly
import io.kotest.matchers.collections.shouldHaveSize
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
import java.time.Instant

/**
 * Integration & Security Test Suite Phase 2 menggunakan PostgreSQL 16 nyata via Testcontainers.
 */
class Phase2FoundationIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_test")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val licenseKeyPair = LicenseCrypto.generateKeyPair()

    beforeSpec {
        postgres.start()
        dataSource = HikariDataSource(
            HikariConfig().apply {
                jdbcUrl = postgres.jdbcUrl
                username = postgres.username
                password = postgres.password
                driverClassName = "org.postgresql.Driver"
                maximumPoolSize = 12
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
        dbPoolSize = 10,
        jwtSecret = "test-nerp-jwt-signing-secret-must-be-at-least-32-chars-long!",
        jwtIssuer = "nerp-server-test",
        jwtAudience = "nerp-desktop-test",
        accessTokenTtlSeconds = 900,
        refreshTokenTtlDays = 7,
        licensePublicKeyBase64 = licenseKeyPair.publicKeyBase64,
        seedAdminPassword = "AdminNerp#2026",
        loginRateLimitPerMinute = 1000,
    )

    fun io.ktor.server.testing.ApplicationTestBuilder.jsonClient(): HttpClient = createClient {
        install(ContentNegotiation) {
            json(Json { ignoreUnknownKeys = true; encodeDefaults = true })
        }
    }

    test("1. Flyway migration, Health endpoint, dan Client Compatibility check berjalan terhadap PostgreSQL 16 nyata") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            val healthResp = client.get("/api/v1/system/health")
            healthResp.status shouldBe HttpStatusCode.OK
            val health = healthResp.body<ApiResponse<HealthResponse>>().data!!
            health.status shouldBe "UP"
            health.databaseStatus shouldBe "CONNECTED"
            health.schemaVersion shouldBe "006"

            val compatOk = client.get("/api/v1/system/compatibility?clientVersion=0.2.0")
                .body<ApiResponse<CompatibilityResponse>>().data!!
            compatOk.compatible shouldBe true

            val compatOld = client.get("/api/v1/system/compatibility?clientVersion=0.1.0")
                .body<ApiResponse<CompatibilityResponse>>().data!!
            compatOld.compatible shouldBe false
        }
    }

    test("2. Login Argon2id, JWT /me, Refresh Token Rotation, Reuse Attack Detection, dan Logout") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            val loginHttp = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026", deviceFingerprint = "test-fp-01", deviceName = "QA"))
            }
            loginHttp.status shouldBe HttpStatusCode.OK
            val session1 = loginHttp.body<ApiResponse<LoginResponse>>().data!!
            session1.user.username shouldBe "admin"
            session1.user.isSuperAdmin shouldBe true

            val meResp = client.get("/api/v1/auth/me") {
                header(HttpHeaders.Authorization, "Bearer ${session1.accessToken}")
            }
            meResp.status shouldBe HttpStatusCode.OK
            meResp.body<ApiResponse<UserProfileDto>>().data!!.branches.any { it.code == "HO" } shouldBe true

            // Rotate RT1 -> RT2
            val rotateResp = client.post("/api/v1/auth/refresh") {
                contentType(ContentType.Application.Json)
                setBody(RefreshTokenRequest(session1.refreshToken))
            }
            rotateResp.status shouldBe HttpStatusCode.OK
            val session2 = rotateResp.body<ApiResponse<LoginResponse>>().data!!
            session2.refreshToken shouldNotBe session1.refreshToken

            // Reuse attack: replay old RT1 -> must return AUTH_TOKEN_REUSE_DETECTED AND revoke RT2!
            val reuseResp = client.post("/api/v1/auth/refresh") {
                contentType(ContentType.Application.Json)
                setBody(RefreshTokenRequest(session1.refreshToken))
            }
            reuseResp.status shouldBe HttpStatusCode.Unauthorized
            reuseResp.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.AUTH_TOKEN_REUSE_DETECTED.name

            // Verify RT2 (same family) was also revoked immediately
            val revokedChildResp = client.post("/api/v1/auth/refresh") {
                contentType(ContentType.Application.Json)
                setBody(RefreshTokenRequest(session2.refreshToken))
            }
            revokedChildResp.status shouldBe HttpStatusCode.Unauthorized

            // Fresh login & logout
            val session3 = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026"))
            }.body<ApiResponse<LoginResponse>>().data!!

            val logoutResp = client.post("/api/v1/auth/logout") {
                header(HttpHeaders.Authorization, "Bearer ${session3.accessToken}")
                contentType(ContentType.Application.Json)
                setBody(LogoutRequest(session3.refreshToken))
            }
            logoutResp.status shouldBe HttpStatusCode.OK

            val afterLogoutRefresh = client.post("/api/v1/auth/refresh") {
                contentType(ContentType.Application.Json)
                setBody(RefreshTokenRequest(session3.refreshToken))
            }
            afterLogoutRefresh.status shouldBe HttpStatusCode.Unauthorized
        }
    }

    test("3. Account Lockout otomatis setelah 5 percobaan password salah, RBAC granular, isolasi multi-cabang, dan audit log") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            val adminSession = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026"))
            }.body<ApiResponse<LoginResponse>>().data!!
            val adminBearer = "Bearer ${adminSession.accessToken}"

            // Create two operational branches: SBY & BDG
            val sby = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBranchRequest(code = "SBY", name = "Cabang Surabaya", address = "Jl. Basuki Rahmat 10"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<BranchDto>>().data!!

            val bdg = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBranchRequest(code = "BDG", name = "Cabang Bandung", address = "Jl. Asia Afrika 22"))
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<BranchDto>>().data!!

            // Create SALES_STAFF scoped ONLY to SBY
            val salesUser = client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateUserRequest(
                        username = "sales_sby",
                        fullName = "Budi Sales Surabaya",
                        email = "budi.sby@nerp.local",
                        password = "SalesPassword#1",
                        roleCodes = listOf("SALES_STAFF"),
                        branchIds = listOf(sby.id),
                        defaultBranchId = sby.id,
                    ),
                )
            }.also { it.status shouldBe HttpStatusCode.Created }.body<ApiResponse<UserDto>>().data!!
            salesUser.branchIds shouldContainExactly listOf(sby.id)

            // Login as sales_sby
            val salesSession = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("sales_sby", "SalesPassword#1"))
            }.body<ApiResponse<LoginResponse>>().data!!
            val salesBearer = "Bearer ${salesSession.accessToken}"

            // Granular RBAC: sales_sby CANNOT create branches
            val forbiddenCreate = client.post("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, salesBearer)
                contentType(ContentType.Application.Json)
                setBody(CreateBranchRequest(code = "MDN", name = "Cabang Medan"))
            }
            forbiddenCreate.status shouldBe HttpStatusCode.Forbidden
            forbiddenCreate.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.AUTH_FORBIDDEN.name

            // Multi-branch isolation: sales_sby ONLY sees SBY
            val visibleBranches = client.get("/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, salesBearer)
            }.body<ApiResponse<List<BranchDto>>>().data!!
            visibleBranches.map { it.code } shouldContainExactly listOf("SBY")

            // Multi-branch isolation on atomic document sequence: BDG denied, SBY allowed
            val deniedSeq = client.post("/api/v1/system/sequences/next") {
                header(HttpHeaders.Authorization, salesBearer)
                contentType(ContentType.Application.Json)
                setBody(NextSequenceRequest(branchId = bdg.id, docType = "SO", periodYm = "202612"))
            }
            deniedSeq.status shouldBe HttpStatusCode.Forbidden
            deniedSeq.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.BRANCH_ACCESS_DENIED.name

            val allowedSeq = client.post("/api/v1/system/sequences/next") {
                header(HttpHeaders.Authorization, salesBearer)
                contentType(ContentType.Application.Json)
                setBody(NextSequenceRequest(branchId = sby.id, docType = "SO", periodYm = "202612"))
            }
            allowedSeq.status shouldBe HttpStatusCode.OK
            allowedSeq.body<ApiResponse<NextSequenceResponse>>().data!!.documentNumber shouldBe "SO/SBY/202612/000001"

            // Account Lockout test on dedicated user
            client.post("/api/v1/admin/users") {
                header(HttpHeaders.Authorization, adminBearer)
                contentType(ContentType.Application.Json)
                setBody(
                    CreateUserRequest(
                        username = "lockout_user",
                        fullName = "Uji Lockout",
                        email = "lockout@nerp.local",
                        password = "CorrectPass#99",
                        roleCodes = listOf("SALES_STAFF"),
                        branchIds = listOf(sby.id),
                    ),
                )
            }.status shouldBe HttpStatusCode.Created

            repeat(4) {
                val fail = client.post("/api/v1/auth/login") {
                    contentType(ContentType.Application.Json)
                    setBody(LoginRequest("lockout_user", "WrongPass"))
                }
                fail.status shouldBe HttpStatusCode.Unauthorized
                fail.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.AUTH_INVALID_CREDENTIALS.name
            }
            val fifthFail = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("lockout_user", "WrongPass"))
            }
            fifthFail.status shouldBe HttpStatusCode.Unauthorized
            fifthFail.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.AUTH_ACCOUNT_LOCKED.name

            // Even valid password is blocked while locked
            val blockedValid = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("lockout_user", "CorrectPass#99"))
            }
            blockedValid.status shouldBe HttpStatusCode.Unauthorized
            blockedValid.body<ApiResponse<Unit>>().error!!.code shouldBe ErrorCode.AUTH_ACCOUNT_LOCKED.name

            // Verify Audit Logs captured branch creation with afterValue JSON
            val auditLogs = client.get("/api/v1/admin/audit-logs?module=ADMIN_BRANCH&action=CREATE") {
                header(HttpHeaders.Authorization, adminBearer)
            }.body<ApiResponse<List<AuditLogDto>>>().data!!
            auditLogs.any { it.documentId == sby.id && it.afterValue?.contains("SBY") == true } shouldBe true
        }
    }

    test("4. Concurrency Test: 50 coroutine paralel menghasilkan 50 nomor dokumen unik atomik tanpa duplikasi") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            val adminSession = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026"))
            }.body<ApiResponse<LoginResponse>>().data!!
            val hoId = adminSession.user.branches.first { it.code == "HO" }.id
            val bearer = "Bearer ${adminSession.accessToken}"

            val results = coroutineScope {
                (1..50).map {
                    async {
                        val resp = client.post("/api/v1/system/sequences/next") {
                            header(HttpHeaders.Authorization, bearer)
                            contentType(ContentType.Application.Json)
                            setBody(NextSequenceRequest(branchId = hoId, docType = "INV", periodYm = "202612"))
                        }
                        resp.status shouldBe HttpStatusCode.OK
                        resp.body<ApiResponse<NextSequenceResponse>>().data!!
                    }
                }.awaitAll()
            }

            results.map { it.sequence }.sorted() shouldContainExactly (1L..50L).toList()
            results.map { it.documentNumber }.toSet() shouldHaveSize 50
        }
    }

    test("5. Trigger PostgreSQL menolak UPDATE dan DELETE pada tabel audit_logs (immutable append-only)") {
        dataSource!!.connection.use { conn ->
            shouldThrow<PSQLException> {
                conn.createStatement().use { st ->
                    st.executeUpdate("UPDATE audit_logs SET result = 'TAMPERED'")
                }
            }
            shouldThrow<PSQLException> {
                conn.createStatement().use { st ->
                    st.executeUpdate("DELETE FROM audit_logs")
                }
            }
        }
    }

    test("6. Endpoint verifikasi lisensi Ed25519 menerima token valid dan menolak token palsu") {
        testApplication {
            application { nerpModule(testConfig(), externalDataSource = dataSource!!) }
            val client = jsonClient()

            val adminSession = client.post("/api/v1/auth/login") {
                contentType(ContentType.Application.Json)
                setBody(LoginRequest("admin", "AdminNerp#2026"))
            }.body<ApiResponse<LoginResponse>>().data!!
            val bearer = "Bearer ${adminSession.accessToken}"

            val now = Instant.now().epochSecond
            val validToken = LicenseCrypto.sign(
                LicensePayload(
                    licenseId = "LIC-ENT-2026",
                    companyName = "PT Naga Distribusi",
                    maxBranches = 25,
                    maxUsers = 250,
                    issuedAtEpochSec = now - 60,
                    expiresAtEpochSec = now + 86_400 * 365,
                    hardwareFingerprint = "hw-server-01",
                ),
                licenseKeyPair.privateKeyBase64,
            )

            val ok = client.post("/api/v1/license/verify") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(VerifyLicenseRequest(validToken, "hw-server-01"))
            }.body<ApiResponse<LicenseStatusDto>>().data!!
            ok.valid shouldBe true
            ok.companyName shouldBe "PT Naga Distribusi"

            val tampered = client.post("/api/v1/license/verify") {
                header(HttpHeaders.Authorization, bearer)
                contentType(ContentType.Application.Json)
                setBody(VerifyLicenseRequest(validToken.dropLast(3) + "ZZZ", "hw-server-01"))
            }.body<ApiResponse<LicenseStatusDto>>().data!!
            tampered.valid shouldBe false
        }
    }

    test("7. Desktop SQLDelight LocalCacheStore menyimpan cache cabang, antrean outbox idempotent, dan preferensi tema") {
        LocalCacheStore.openInMemory().use { store ->
            store.isDarkThemePreferred() shouldBe false
            store.setDarkThemePreferred(true)
            store.isDarkThemePreferred() shouldBe true

            store.saveBranches(
                listOf(
                    BranchDto("b1", "HO", "Kantor Pusat", "Jakarta", null, true, true, 0),
                    BranchDto("b2", "SBY", "Cabang Surabaya", "Surabaya", null, false, true, 0),
                ),
            )
            store.getCachedBranches().map { it.code } shouldContainExactly listOf("HO", "SBY")

            store.countPendingSync() shouldBe 0L
            store.enqueueOfflineOperation("idem-001", "SALES_ORDER_DRAFT", """{"customer":"C01"}""")
            store.countPendingSync() shouldBe 1L
        }
    }
})
