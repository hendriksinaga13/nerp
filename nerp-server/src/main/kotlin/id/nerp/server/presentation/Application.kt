package id.nerp.server.presentation

import id.nerp.server.application.AccountingService
import id.nerp.server.application.AdminService
import id.nerp.server.application.AuthService
import id.nerp.server.application.BackupRestoreService
import id.nerp.server.application.BulkImportService
import id.nerp.server.application.DashboardKpiService
import id.nerp.server.application.DeskProductivityService
import id.nerp.server.application.FinanceTreasuryReportService
import id.nerp.server.application.HardeningAdminService
import id.nerp.server.application.HrmService
import id.nerp.server.application.IdempotencyService
import id.nerp.server.application.InventoryService
import id.nerp.server.application.MasterCatalogService
import id.nerp.server.application.MasterPartnerOrgService
import id.nerp.server.application.OfflineSyncService
import id.nerp.server.application.PurchasingService
import id.nerp.server.application.ReceivablePayableService
import id.nerp.server.application.ReportingBiService
import id.nerp.server.application.SalesService
import id.nerp.server.application.SystemService
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.AuthTokenRepository
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.RoleRepository
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.UserRepository
import id.nerp.server.infrastructure.bootstrap.SeedBootstrap
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.infrastructure.persistence.DatabaseFactory
import id.nerp.server.infrastructure.persistence.JooqAuditLogRepository
import id.nerp.server.infrastructure.persistence.JooqAuthTokenRepository
import id.nerp.server.infrastructure.persistence.JooqBranchRepository
import id.nerp.server.infrastructure.persistence.JooqDocumentSequenceRepository
import id.nerp.server.infrastructure.persistence.JooqMasterCatalogRepository
import id.nerp.server.infrastructure.persistence.JooqMasterPartnerOrgRepository
import id.nerp.server.infrastructure.persistence.JooqRoleRepository
import id.nerp.server.infrastructure.persistence.JooqSystemRepository
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.server.infrastructure.persistence.JooqUserRepository
import id.nerp.server.infrastructure.security.Argon2idPasswordHasher
import id.nerp.server.infrastructure.security.JwtService
import id.nerp.server.infrastructure.security.PasswordHasher
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ErrorCode
import io.github.oshai.kotlinlogging.KotlinLogging
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.serialization.kotlinx.json.json
import io.ktor.server.application.Application
import io.ktor.server.application.ApplicationStopped
import io.ktor.server.application.install
import io.ktor.server.auth.Authentication
import io.ktor.server.auth.jwt.jwt
import io.ktor.server.plugins.callid.CallId
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.callid.callIdMdc
import io.ktor.server.plugins.calllogging.CallLogging
import io.ktor.server.plugins.contentnegotiation.ContentNegotiation
import io.ktor.server.plugins.defaultheaders.DefaultHeaders
import io.ktor.server.plugins.ratelimit.RateLimit
import io.ktor.server.plugins.ratelimit.RateLimitName
import io.ktor.server.plugins.statuspages.StatusPages
import io.ktor.server.response.respond
import kotlinx.serialization.json.Json
import org.koin.dsl.module
import org.koin.ktor.ext.inject
import org.koin.ktor.plugin.Koin
import org.koin.logger.slf4jLogger
import java.util.UUID
import javax.sql.DataSource
import kotlin.time.Duration.Companion.minutes

private val logger = KotlinLogging.logger {}

const val JWT_AUTH_NAME = "nerp-jwt"
val LOGIN_RATE_LIMIT = RateLimitName("login-rate-limit")

fun Application.nerpModule(
    config: ServerConfig = ServerConfig.fromEnv(),
    externalDataSource: DataSource? = null,
    passwordHasherOverride: PasswordHasher? = null,
) {
    val ownedDataSource = if (externalDataSource == null) DatabaseFactory.createDataSource(config) else null
    val dataSource = externalDataSource ?: ownedDataSource!!

    DatabaseFactory.migrate(dataSource)

    install(DefaultHeaders) {
        header("X-Content-Type-Options", "nosniff")
        header("X-Frame-Options", "DENY")
        header("X-Nerp-Api-Version", config.apiVersion)
    }

    install(CallId) {
        header(HttpHeaders.XRequestId)
        generate { "req-${UUID.randomUUID()}" }
        verify { it.isNotEmpty() && it.length <= 128 }
    }

    install(CallLogging) {
        callIdMdc("callId")
    }

    install(ContentNegotiation) {
        json(
            Json {
                encodeDefaults = true
                ignoreUnknownKeys = true
                prettyPrint = false
            },
        )
    }

    attributes.put(TrustProxyHeadersKey, config.trustProxyHeaders)

    install(RateLimit) {
        register(LOGIN_RATE_LIMIT) {
            rateLimiter(limit = config.loginRateLimitPerMinute, refillPeriod = 1.minutes)
            requestKey { call -> call.resolveClientIp(config.trustProxyHeaders) }
        }
    }

    install(Koin) {
        slf4jLogger()
        modules(
            module {
                single { config }
                single<DataSource> { dataSource }
                single { JooqTransactionManager(get()) }
                single<TransactionManager> { get<JooqTransactionManager>() }
                single<BranchRepository> { JooqBranchRepository(get()) }
                single<UserRepository> { JooqUserRepository(get()) }
                single<RoleRepository> { JooqRoleRepository(get()) }
                single<AuthTokenRepository> { JooqAuthTokenRepository(get()) }
                single<AuditLogRepository> { JooqAuditLogRepository(get()) }
                single<DocumentSequenceRepository> { JooqDocumentSequenceRepository(get()) }
                single<SystemRepository> { JooqSystemRepository(get()) }
                single<MasterCatalogRepository> { JooqMasterCatalogRepository(get()) }
                single<MasterPartnerOrgRepository> { JooqMasterPartnerOrgRepository(get()) }
                single<PasswordHasher> { passwordHasherOverride ?: Argon2idPasswordHasher() }
                single { JwtService(get()) }
                single { SeedBootstrap(get(), get(), get(), get(), get(), get(), get()) }
                single { AuthService(get(), get(), get(), get(), get(), get(), get(), get(), get()) }
                single { AdminService(get(), get(), get(), get(), get(), get(), get()) }
                single { SystemService(get(), get(), get(), get(), get()) }
                single { MasterCatalogService(get(), get(), get(), get(), get()) }
                single { MasterPartnerOrgService(get(), get(), get(), get()) }
                single { IdempotencyService(get()) }
                single { AccountingService(get(), get(), get(), get()) }
                single { FinanceTreasuryReportService(get(), get(), get(), get(), get(), get()) }
                single { InventoryService(get(), get(), get(), get(), get(), get()) }
                single { PurchasingService(get(), get(), get(), get(), get(), get(), get(), get()) }
                single { SalesService(get(), get(), get(), get(), get(), get(), get(), get(), get()) }
                single { ReceivablePayableService(get(), get(), get(), get(), get(), get()) }
                single { DashboardKpiService(get(), get(), get(), get()) }
                single { ReportingBiService(get(), get(), get(), get()) }
                single { HrmService(get(), get(), get(), get(), get(), get()) }
                single { BackupRestoreService(get(), get(), get(), get(), get()) }
                single { OfflineSyncService(get(), get(), get(), get(), get(), get()) }
                single { HardeningAdminService(get(), get(), get(), get(), get(), get()) }
                single { DeskProductivityService(get(), get()) }
                single { BulkImportService(get(), get(), get(), get(), get(), get()) }
            },
        )
    }

    val jwtService by inject<JwtService>()
    val seedBootstrap by inject<SeedBootstrap>()
    val reportingBiService by inject<ReportingBiService>()
    seedBootstrap.ensureInitialAdmin()
    reportingBiService.startScheduler()

    install(Authentication) {
        jwt(JWT_AUTH_NAME) {
            realm = "NERP Enterprise API"
            verifier(jwtService.verifier)
            validate { credential ->
                val payload = credential.payload
                val sub = payload.subject ?: return@validate null
                val username = payload.getClaim("username").asString() ?: return@validate null
                val superAdmin = payload.getClaim("superAdmin").asBoolean() ?: false
                val sid = payload.getClaim("sid").asString() ?: ""
                val roles = payload.getClaim("roles").asList(String::class.java) ?: emptyList()
                val permissions = payload.getClaim("permissions").asList(String::class.java) ?: emptyList()
                val branchIds = payload.getClaim("branchIds").asList(String::class.java) ?: emptyList()
                NerpJwtPrincipal(
                    jwtService.principalFromPayload(sub, username, superAdmin, sid, roles, permissions, branchIds),
                )
            }
            challenge { _, _ ->
                call.respond(
                    HttpStatusCode.Unauthorized,
                    ApiResponse.fail(
                        code = ErrorCode.AUTH_TOKEN_INVALID,
                        message = "Token autentikasi tidak valid atau telah kedaluwarsa.",
                        requestId = call.callId,
                    ),
                )
            }
        }
    }

    install(StatusPages) {
        exception<DomainException> { call, cause ->
            call.respond(
                HttpStatusCode.fromValue(cause.httpStatus),
                ApiResponse.fail(
                    code = cause.errorCode,
                    message = cause.message,
                    details = cause.details,
                    requestId = call.callId,
                ),
            )
        }
        exception<io.ktor.server.plugins.BadRequestException> { call, cause ->
            call.respond(
                HttpStatusCode.BadRequest,
                ApiResponse.fail(
                    code = ErrorCode.VALIDATION_ERROR,
                    message = cause.cause?.message ?: cause.message ?: "Format permintaan JSON tidak valid.",
                    requestId = call.callId,
                ),
            )
        }
        exception<kotlinx.serialization.SerializationException> { call, cause ->
            call.respond(
                HttpStatusCode.BadRequest,
                ApiResponse.fail(
                    code = ErrorCode.VALIDATION_ERROR,
                    message = cause.message ?: "Struktur data JSON tidak valid.",
                    requestId = call.callId,
                ),
            )
        }
        exception<IllegalArgumentException> { call, cause ->
            call.respond(
                HttpStatusCode.BadRequest,
                ApiResponse.fail(
                    code = ErrorCode.VALIDATION_ERROR,
                    message = cause.message ?: "Parameter permintaan tidak valid.",
                    requestId = call.callId,
                ),
            )
        }
        status(HttpStatusCode.TooManyRequests) { call, _ ->
            call.respond(
                HttpStatusCode.TooManyRequests,
                ApiResponse.fail(
                    code = ErrorCode.RATE_LIMIT_EXCEEDED,
                    message = "Terlalu banyak permintaan. Coba beberapa saat lagi.",
                    requestId = call.callId,
                ),
            )
        }
        exception<Throwable> { call, cause ->
            logger.error(cause) { "Unhandled server error on requestId=${call.callId}" }
            call.respond(
                HttpStatusCode.InternalServerError,
                ApiResponse.fail(
                    code = ErrorCode.INTERNAL_SERVER_ERROR,
                    message = "Terjadi kesalahan internal pada server.",
                    requestId = call.callId,
                ),
            )
        }
    }

    configureNerpRoutes()

    monitor.subscribe(ApplicationStopped) {
        reportingBiService.shutdownScheduler()
        ownedDataSource?.close()
    }
}

data class NerpJwtPrincipal(val principal: AuthPrincipal)
