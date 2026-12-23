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
import id.nerp.server.application.InventoryService
import id.nerp.server.application.MasterCatalogService
import id.nerp.server.application.MasterPartnerOrgService
import id.nerp.server.application.OfflineSyncService
import id.nerp.server.application.PurchasingService
import id.nerp.server.application.ReceivablePayableService
import id.nerp.server.application.ReportingBiService
import id.nerp.server.application.SalesService
import id.nerp.server.application.SystemService
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.RequestContext
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LogoutRequest
import id.nerp.shared.dto.NextSequenceRequest
import id.nerp.shared.dto.RefreshTokenRequest
import id.nerp.shared.dto.VerifyLicenseRequest
import io.ktor.http.HttpStatusCode
import io.ktor.server.application.Application
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.authenticate
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.plugins.ratelimit.rateLimit
import io.ktor.server.request.receive
import io.ktor.server.response.respond
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.route
import io.ktor.server.routing.routing
import org.koin.ktor.ext.inject

fun Application.configureNerpRoutes() {
    val authService by inject<AuthService>()
    val adminService by inject<AdminService>()
    val systemService by inject<SystemService>()
    val masterCatalogService by inject<MasterCatalogService>()
    val masterPartnerOrgService by inject<MasterPartnerOrgService>()
    val inventoryService by inject<InventoryService>()
    val purchasingService by inject<PurchasingService>()
    val salesService by inject<SalesService>()
    val rpService by inject<ReceivablePayableService>()
    val accountingService by inject<AccountingService>()
    val treasuryReportService by inject<FinanceTreasuryReportService>()
    val dashboardKpiService by inject<DashboardKpiService>()
    val reportingBiService by inject<ReportingBiService>()
    val hrmService by inject<HrmService>()
    val backupService by inject<BackupRestoreService>()
    val syncService by inject<OfflineSyncService>()
    val hardeningAdminService by inject<HardeningAdminService>()
    val deskProductivityService by inject<DeskProductivityService>()
    val bulkImportService by inject<BulkImportService>()

    routing {
        route("/api/v1") {
            // Public System Endpoints
            route("/system") {
                get("/health") {
                    val data = systemService.health()
                    call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
                }
                get("/compatibility") {
                    val clientVersion = call.request.queryParameters["clientVersion"] ?: "0.0.0"
                    val data = systemService.checkCompatibility(clientVersion)
                    call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
                }
            }

            // Authentication Endpoints
            route("/auth") {
                rateLimit(LOGIN_RATE_LIMIT) {
                    post("/login") {
                        val req = call.receive<LoginRequest>()
                        val result = authService.login(req, call.toRequestContext(null))
                        call.respond(ApiResponse.ok(result, ResponseMeta(requestId = call.callId)))
                    }
                }
                post("/refresh") {
                    val req = call.receive<RefreshTokenRequest>()
                    val result = authService.refresh(req, call.toRequestContext(null))
                    call.respond(ApiResponse.ok(result, ResponseMeta(requestId = call.callId)))
                }
            }

            // Protected Endpoints (JWT + Granular RBAC + Branch Scope)
            authenticate(JWT_AUTH_NAME) {
                masterDataRoutes(masterCatalogService, masterPartnerOrgService)
                operationalRoutes(inventoryService, purchasingService, salesService, rpService)
                financeRoutes(accountingService, treasuryReportService)
                analyticsRoutes(dashboardKpiService, reportingBiService)
                hrmHardeningRoutes(hrmService, backupService, syncService, hardeningAdminService)
                deskProductivityRoutes(deskProductivityService, bulkImportService)
                route("/auth") {
                    get("/me") {
                        val principal = call.requirePrincipal()
                        val profile = authService.getCurrentProfile(principal)
                        call.respond(ApiResponse.ok(profile, ResponseMeta(requestId = call.callId)))
                    }
                    post("/logout") {
                        val principal = call.requirePrincipal()
                        val req = runCatching { call.receive<LogoutRequest>() }.getOrDefault(LogoutRequest())
                        authService.logout(req, call.toRequestContext(principal))
                        call.respond(ApiResponse.ok(mapOf("loggedOut" to true), ResponseMeta(requestId = call.callId)))
                    }
                }

                route("/system") {
                    post("/sequences/next") {
                        val principal = call.requirePrincipal()
                        val req = call.receive<NextSequenceRequest>()
                        val data = systemService.nextDocumentNumber(req, principal)
                        call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
                    }
                }

                route("/license") {
                    post("/verify") {
                        val principal = call.requirePrincipal()
                        principal.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                        val req = call.receive<VerifyLicenseRequest>()
                        val status = systemService.verifyLicense(req)
                        call.respond(ApiResponse.ok(status, ResponseMeta(requestId = call.callId)))
                    }
                }

                route("/admin") {
                    get("/branches") {
                        val principal = call.requirePermission(Permission.ADMIN_BRANCH_VIEW)
                        val sort = call.request.queryParameters["sort"] ?: "code:asc"
                        val res = adminService.listBranches(principal, call.queryParam(), call.pageParam(), call.sizeParam(), sort)
                        call.respondPaged(res)
                    }

                    post("/branches") {
                        val principal = call.requirePermission(Permission.ADMIN_BRANCH_CREATE)
                        val req = call.receive<CreateBranchRequest>()
                        val created = adminService.createBranch(req, call.toRequestContext(principal))
                        call.respond(
                            HttpStatusCode.Created,
                            ApiResponse.ok(created, ResponseMeta(requestId = call.callId)),
                        )
                    }

                    get("/users") {
                        val principal = call.requirePermission(Permission.ADMIN_USER_VIEW)
                        val sort = call.request.queryParameters["sort"] ?: "username:asc"
                        val res = adminService.listUsers(principal, call.queryParam(), call.pageParam(), call.sizeParam(), sort)
                        call.respondPaged(res)
                    }

                    post("/users") {
                        val principal = call.requirePermission(Permission.ADMIN_USER_CREATE)
                        val req = call.receive<CreateUserRequest>()
                        val created = adminService.createUser(req, call.toRequestContext(principal))
                        call.respond(
                            HttpStatusCode.Created,
                            ApiResponse.ok(created, ResponseMeta(requestId = call.callId)),
                        )
                    }

                    get("/roles") {
                        call.requirePermission(Permission.ADMIN_ROLE_VIEW)
                        val roles = adminService.listRoles()
                        call.respond(ApiResponse.ok(roles, ResponseMeta(requestId = call.callId)))
                    }

                    get("/audit-logs") {
                        call.requirePermission(Permission.ADMIN_AUDIT_VIEW)
                        val module = call.request.queryParameters["module"]
                        val action = call.request.queryParameters["action"]
                        val documentId = call.request.queryParameters["documentId"]
                        val res = adminService.listAuditLogs(module, action, documentId, call.pageParam(), call.sizeParam())
                        call.respondPaged(res)
                    }
                }
            }
        }
    }
}
