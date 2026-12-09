package id.nerp.server.presentation

import id.nerp.server.application.DashboardKpiService
import id.nerp.server.application.ReportingBiService
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.CreateSalesTargetRequest
import id.nerp.shared.dto.CreateSalesVisitLogRequest
import id.nerp.shared.dto.CreateScheduledReportRequest
import id.nerp.shared.dto.DashboardGranularity
import id.nerp.shared.dto.ReportExportFormat
import id.nerp.shared.dto.ReportType
import io.ktor.http.ContentDisposition
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.request.receive
import io.ktor.server.response.header
import io.ktor.server.response.respond
import io.ktor.server.response.respondBytes
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.route
import java.time.LocalDate

fun Route.analyticsRoutes(
    dashboardKpiService: DashboardKpiService,
    reportingBiService: ReportingBiService,
) {
    // =========================================================================
    // Module 01: Executive Dashboard & Intelligent Alerts
    // =========================================================================
    route("/dashboard") {
        get("/executive") {
            val p = call.requireAnalyticsPerm(Permission.DASHBOARD_EXECUTIVE_VIEW)
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfMonth(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val gran = call.request.queryParameters["granularity"]?.let { raw ->
                runCatching { DashboardGranularity.valueOf(raw.trim().uppercase()) }
                    .getOrElse { throw ValidationException("granularity harus DAILY, WEEKLY, MONTHLY, atau YEARLY.") }
            } ?: DashboardGranularity.MONTHLY

            val dto = dashboardKpiService.getExecutiveDashboard(
                principal = p,
                dateFromStr = from,
                dateToStr = to,
                granularity = gran,
                branchId = call.request.queryParameters["branchId"],
                warehouseId = call.request.queryParameters["warehouseId"],
                divisionId = call.request.queryParameters["divisionId"],
                salesmanId = call.request.queryParameters["salesmanId"],
            )
            call.respond(ApiResponse.ok(dto, ResponseMeta(requestId = call.callId)))
        }

        get("/alerts") {
            val p = call.requireAnalyticsPerm(Permission.DASHBOARD_EXECUTIVE_VIEW)
            val asOf = call.request.queryParameters["asOfDate"]?.let { LocalDate.parse(it) } ?: LocalDate.now()
            val alerts = dashboardKpiService.evaluateIntelligentAlerts(
                principal = p,
                asOfDate = asOf,
                branchId = call.request.queryParameters["branchId"],
                warehouseId = call.request.queryParameters["warehouseId"],
            )
            call.respond(ApiResponse.ok(alerts, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 09: Sales Performance & KPI (Targets, Visits, Rankings, Pareto)
    // =========================================================================
    route("/kpi") {
        get("/sales") {
            val p = call.requireAnalyticsPerm(Permission.KPI_SALES_VIEW)
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfMonth(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val dto = dashboardKpiService.getSalesKpiDashboard(
                principal = p,
                dateFromStr = from,
                dateToStr = to,
                branchId = call.request.queryParameters["branchId"],
                divisionId = call.request.queryParameters["divisionId"],
                salesmanId = call.request.queryParameters["salesmanId"],
            )
            call.respond(ApiResponse.ok(dto, ResponseMeta(requestId = call.callId)))
        }

        get("/targets") {
            val p = call.requireAnalyticsPerm(Permission.KPI_SALES_VIEW)
            val yr = call.request.queryParameters["fiscalYear"]?.toIntOrNull()
            val mo = call.request.queryParameters["periodMonth"]?.toIntOrNull()
            call.respond(ApiResponse.ok(dashboardKpiService.listSalesTargets(p, yr, mo), ResponseMeta(requestId = call.callId)))
        }

        post("/targets") {
            val p = call.requireAnalyticsPerm(Permission.SALES_ORDER_APPROVE)
            val saved = dashboardKpiService.upsertSalesTarget(call.receive<CreateSalesTargetRequest>(), call.biCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(saved, ResponseMeta(requestId = call.callId)))
        }

        post("/visits") {
            val p = call.requireAnalyticsPerm(Permission.SALES_ORDER_CREATE)
            val saved = dashboardKpiService.createSalesVisitLog(call.receive<CreateSalesVisitLogRequest>(), call.biCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(saved, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 11: Reporting & Business Intelligence (12 Reports + Excel/PDF + Quartz)
    // =========================================================================
    route("/reports") {
        get("/schedules") {
            val p = call.requireAnalyticsPerm(Permission.REPORT_VIEW)
            call.respond(ApiResponse.ok(reportingBiService.listScheduledReports(p), ResponseMeta(requestId = call.callId)))
        }
        post("/schedules") {
            val p = call.requireAnalyticsPerm(Permission.REPORT_EXPORT)
            val created = reportingBiService.createScheduledReport(call.receive<CreateScheduledReportRequest>(), call.biCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/schedules/{id}/run") {
            val p = call.requireAnalyticsPerm(Permission.REPORT_EXPORT)
            val log = reportingBiService.triggerScheduledReportNow(call.parameters["id"] ?: "", call.biCtx(p))
            call.respond(ApiResponse.ok(log, ResponseMeta(requestId = call.callId)))
        }
        get("/executions") {
            call.requireAnalyticsPerm(Permission.REPORT_VIEW)
            call.respond(ApiResponse.ok(reportingBiService.listExecutionLogs(), ResponseMeta(requestId = call.callId)))
        }

        get("/{reportType}") {
            val p = call.requireAnalyticsPerm(Permission.REPORT_VIEW)
            val type = parseReportType(call.parameters["reportType"])
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfMonth(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val report = reportingBiService.generateReport(
                principal = p,
                reportType = type,
                dateFromStr = from,
                dateToStr = to,
                branchId = call.request.queryParameters["branchId"],
                salesmanId = call.request.queryParameters["salesmanId"],
                search = call.request.queryParameters["q"],
                sortBy = call.request.queryParameters["sortBy"],
                sortDir = call.request.queryParameters["sortDir"] ?: "desc",
            )
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }

        get("/{reportType}/export") {
            val p = call.requireAnalyticsPerm(Permission.REPORT_EXPORT)
            val type = parseReportType(call.parameters["reportType"])
            val format = call.request.queryParameters["format"]?.let { raw ->
                runCatching { ReportExportFormat.valueOf(raw.trim().uppercase()) }
                    .getOrElse { throw ValidationException("format harus EXCEL atau PDF.") }
            } ?: ReportExportFormat.EXCEL
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfMonth(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()

            val (filename, bytes) = reportingBiService.exportReport(
                principal = p,
                reportType = type,
                format = format,
                dateFromStr = from,
                dateToStr = to,
                branchId = call.request.queryParameters["branchId"],
                salesmanId = call.request.queryParameters["salesmanId"],
                search = call.request.queryParameters["q"],
                sortBy = call.request.queryParameters["sortBy"],
                sortDir = call.request.queryParameters["sortDir"] ?: "desc",
                ctx = call.biCtx(p),
            )
            val contentType = when (format) {
                ReportExportFormat.EXCEL -> ContentType.parse("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
                ReportExportFormat.PDF -> ContentType.Application.Pdf
            }
            call.response.header(
                HttpHeaders.ContentDisposition,
                ContentDisposition.Attachment.withParameter(ContentDisposition.Parameters.FileName, filename).toString(),
            )
            call.respondBytes(bytes = bytes, contentType = contentType, status = HttpStatusCode.OK)
        }
    }
}

private fun parseReportType(raw: String?): ReportType =
    runCatching { ReportType.valueOf((raw ?: "").trim().uppercase()) }
        .getOrElse { throw ValidationException("Tipe laporan '${raw ?: ""}' tidak dikenali.") }

private fun ApplicationCall.requireAnalyticsPerm(permission: Permission): AuthPrincipal {
    val p = principal<NerpJwtPrincipal>()?.principal
        ?: throw ForbiddenException(message = "Konteks autentikasi tidak ditemukan.")
    if (!p.hasPermission(permission.code)) {
        throw ForbiddenException(message = "Izin '${permission.code}' diperlukan untuk tindakan ini.")
    }
    return p
}

private fun ApplicationCall.biCtx(principal: AuthPrincipal): RequestContext = RequestContext(
    principal = principal,
    ipAddress = request.origin.remoteAddress,
    requestId = callId ?: "unknown",
)
