package id.nerp.server.presentation

import id.nerp.server.application.BackupRestoreService
import id.nerp.server.application.HardeningAdminService
import id.nerp.server.application.HrmService
import id.nerp.server.application.OfflineSyncService
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.RequestContext
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.ActivateLicenseRequest
import id.nerp.shared.dto.CreateBackupRequest
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateLeaveRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreatePerformanceReviewRequest
import id.nerp.shared.dto.CreatePositionRequest
import id.nerp.shared.dto.DecideLeaveRequest
import id.nerp.shared.dto.OfflineSyncPushBatchRequest
import id.nerp.shared.dto.RecordAttendanceRequest
import id.nerp.shared.dto.ResolveSyncConflictRequest
import id.nerp.shared.dto.RestoreBackupRequest
import id.nerp.shared.dto.UpdateEmployeeRequest
import id.nerp.shared.dto.UpdateSystemConfigRequest
import io.ktor.http.HttpStatusCode
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.request.receive
import io.ktor.server.response.respond
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.put
import io.ktor.server.routing.route

/**
 * Phase 7 Routes:
 * - Module 10: Human Resource Management (`/api/v1/hrm/...`)
 * - ADR-003: Controlled Offline Sync & Conflict Resolution (`/api/v1/sync/...`)
 * - Module 12: Encrypted Backups, Restore, Configs, Sessions, Login History, Notifications, License Lifecycle (`/api/v1/admin/...`, `/api/v1/license/...`)
 */
fun Route.hrmHardeningRoutes(
    hrmService: HrmService,
    backupService: BackupRestoreService,
    syncService: OfflineSyncService,
    hardeningAdminService: HardeningAdminService,
) {
    // =========================================================================
    // Module 10 — HRM
    // =========================================================================
    route("/hrm") {
        route("/positions") {
            get {
                call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val data = hrmService.listPositions()
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val req = call.receive<CreatePositionRequest>()
                val data = hrmService.createPosition(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }

        route("/employees") {
            get {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val branchId = call.request.queryParameters["branchId"]
                val search = call.request.queryParameters["search"]
                val data = hrmService.listEmployees(p, branchId, search)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val req = call.receive<CreateEmployeeRequest>()
                val data = hrmService.createEmployee(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            get("/{id}") {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val id = call.parameters["id"] ?: ""
                val data = hrmService.getEmployeeById(p, id)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            put("/{id}") {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val id = call.parameters["id"] ?: ""
                val req = call.receive<UpdateEmployeeRequest>()
                val data = hrmService.updateEmployee(id, req, call.toRequestContext(p))
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            get("/{id}/histories") {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val id = call.parameters["id"] ?: ""
                val data = hrmService.listEmploymentHistories(p, id)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }

        get("/org-structure") {
            val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
            val branchId = call.request.queryParameters["branchId"]
            val data = hrmService.getOrgStructure(p, branchId)
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }

        route("/attendances") {
            get {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val branchId = call.request.queryParameters["branchId"]
                val dateFrom = call.request.queryParameters["dateFrom"]
                val dateTo = call.request.queryParameters["dateTo"]
                val data = hrmService.listAttendances(p, branchId, dateFrom, dateTo)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val req = call.receive<RecordAttendanceRequest>()
                val data = hrmService.recordAttendance(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }

        route("/leaves") {
            get {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val branchId = call.request.queryParameters["branchId"]
                val status = call.request.queryParameters["status"]
                val data = hrmService.listLeaveRequests(p, branchId, status)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val req = call.receive<CreateLeaveRequest>()
                val data = hrmService.createLeaveRequest(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post("/{id}/decide") {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val id = call.parameters["id"] ?: ""
                val req = call.receive<DecideLeaveRequest>()
                val data = hrmService.decideLeaveRequest(id, req, call.toRequestContext(p))
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }

        route("/reviews") {
            get {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val branchId = call.request.queryParameters["branchId"]
                val empId = call.request.queryParameters["employeeId"]
                val data = hrmService.listPerformanceReviews(p, branchId, empId)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val req = call.receive<CreatePerformanceReviewRequest>()
                val data = hrmService.createPerformanceReview(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }

        route("/payrolls") {
            get {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_VIEW)
                val branchId = call.request.queryParameters["branchId"]
                val data = hrmService.listPayrollRuns(p, branchId)
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val req = call.receive<CreatePayrollRunRequest>()
                val data = hrmService.createPayrollRun(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post("/{id}/post") {
                val p = call.requirePermission(Permission.HRM_EMPLOYEE_MANAGE)
                val id = call.parameters["id"] ?: ""
                val idempotencyKey = call.request.headers["Idempotency-Key"]
                val data = hrmService.postPayrollRun(id, idempotencyKey, call.toRequestContext(p))
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }
    }

    // =========================================================================
    // ADR-003 — Controlled Offline Sync & Conflict Resolution
    // =========================================================================
    route("/sync") {
        get("/events") {
            val p = call.requirePrincipal()
            val branchId = call.request.queryParameters["branchId"]
            val status = call.request.queryParameters["status"]
            val data = syncService.listSyncEvents(p, branchId, status)
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/push") {
            val p = call.requirePermission(Permission.SALES_ORDER_CREATE)
            val req = call.receive<OfflineSyncPushBatchRequest>()
            val data = syncService.pushBatch(req, call.toRequestContext(p))
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/events/{id}/resolve") {
            val p = call.requirePermission(Permission.SALES_ORDER_CREATE)
            val id = call.parameters["id"] ?: ""
            val req = call.receive<ResolveSyncConflictRequest>()
            val data = syncService.resolveConflict(id, req, call.toRequestContext(p))
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 12 — Encrypted Backups, Configs, Sessions, Login History, Notifications
    // =========================================================================
    route("/admin") {
        route("/backups") {
            get {
                call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val data = backupService.listBackups()
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post {
                val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val req = runCatching { call.receive<CreateBackupRequest>() }.getOrDefault(CreateBackupRequest())
                val data = backupService.createBackup(req, call.toRequestContext(p))
                call.respond(HttpStatusCode.Created, ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post("/{id}/verify") {
                val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val id = call.parameters["id"] ?: ""
                val data = backupService.verifyBackup(id, call.toRequestContext(p))
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post("/{id}/restore") {
                val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val id = call.parameters["id"] ?: ""
                val req = call.receive<RestoreBackupRequest>()
                val data = backupService.restoreBackup(id, req, call.toRequestContext(p))
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post("/purge-expired") {
                val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val purged = backupService.purgeExpiredBackups(call.toRequestContext(p))
                call.respond(ApiResponse.ok(mapOf("purgedCount" to purged), ResponseMeta(requestId = call.callId)))
            }
        }

        route("/configs") {
            get {
                call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val data = hardeningAdminService.listSystemConfigs()
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            put("/{key}") {
                val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
                val key = call.parameters["key"] ?: ""
                val req = call.receive<UpdateSystemConfigRequest>()
                val data = hardeningAdminService.updateSystemConfig(key, req, call.toRequestContext(p))
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
        }

        route("/sessions") {
            get {
                call.requirePermission(Permission.ADMIN_USER_VIEW)
                val data = hardeningAdminService.listActiveSessions()
                call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
            }
            post("/{familyId}/revoke") {
                val p = call.requirePermission(Permission.ADMIN_USER_EDIT)
                val familyId = call.parameters["familyId"] ?: ""
                val revoked = hardeningAdminService.revokeSessionFamily(familyId, call.toRequestContext(p))
                call.respond(ApiResponse.ok(mapOf("revokedCount" to revoked), ResponseMeta(requestId = call.callId)))
            }
        }

        get("/login-history") {
            call.requirePermission(Permission.ADMIN_AUDIT_VIEW)
            val limit = call.request.queryParameters["limit"]?.toIntOrNull() ?: 100
            val data = hardeningAdminService.listLoginHistories(limit)
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }

        get("/notifications") {
            val p = call.requirePrincipal()
            val branchId = call.request.queryParameters["branchId"]
            val data = hardeningAdminService.listNotifications(p, branchId)
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
    }

    route("/license") {
        get("/active") {
            call.requirePrincipal()
            val data = hardeningAdminService.getActiveLicenseSummary()
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/activate") {
            val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
            val req = call.receive<ActivateLicenseRequest>()
            val data = hardeningAdminService.activateLicense(req, call.toRequestContext(p))
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/{licenseId}/revoke") {
            val p = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
            val licenseId = call.parameters["licenseId"] ?: ""
            hardeningAdminService.revokeLicense(licenseId, call.toRequestContext(p))
            call.respond(
                ApiResponse.ok(
                    id.nerp.shared.dto.RevokeLicenseResponse(revoked = true, licenseId = licenseId),
                    ResponseMeta(requestId = call.callId),
                ),
            )
        }
    }
}

private fun ApplicationCall.requirePrincipal(): AuthPrincipal =
    principal<NerpJwtPrincipal>()?.principal
        ?: throw ForbiddenException(message = "Konteks autentikasi tidak ditemukan.")

private fun ApplicationCall.requirePermission(permission: Permission): AuthPrincipal {
    val p = requirePrincipal()
    if (!p.hasPermission(permission.code)) {
        throw ForbiddenException(message = "Izin '${permission.code}' diperlukan untuk tindakan ini.")
    }
    return p
}

private fun ApplicationCall.toRequestContext(principal: AuthPrincipal): RequestContext = RequestContext(
    principal = principal,
    ipAddress = request.origin.remoteAddress,
    requestId = callId ?: "unknown",
)
