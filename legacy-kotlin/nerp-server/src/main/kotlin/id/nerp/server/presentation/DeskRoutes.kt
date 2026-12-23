package id.nerp.server.presentation

import id.nerp.server.application.BulkImportService
import id.nerp.server.application.DeskProductivityService
import id.nerp.server.application.NerpServiceSupport
import id.nerp.server.domain.ValidationException
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.BulkImportEntity
import id.nerp.shared.dto.BulkImportUploadRequest
import id.nerp.shared.dto.CreateDocumentCommentRequest
import id.nerp.shared.dto.PrintableDocType
import id.nerp.shared.dto.UpsertPrintProfileRequest
import io.ktor.http.ContentDisposition
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.server.plugins.callid.callId
import io.ktor.server.request.receive
import io.ktor.server.response.header
import io.ktor.server.response.respond
import io.ktor.server.response.respondBytes
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.put
import io.ktor.server.routing.route

/**
 * Endpoint Produktivitas Frappe Desk Native NERP (Phase B):
 * - Global Search (`GET /api/v1/desk/search`)
 * - Activity Timeline & Comments (`GET /api/v1/desk/timeline/{entityType}/{entityId}`, `POST /api/v1/desk/comments`)
 * - Company Print Profile (`GET/PUT /api/v1/desk/print-profile`)
 * - Printable PDF Business Documents (`GET /api/v1/documents/{docType}/{id}/pdf`)
 * - Bulk Data Import Excel/CSV (`GET /api/v1/import/{entity}/template`, `POST /api/v1/import/{entity}`)
 */
fun Route.deskProductivityRoutes(
    deskService: DeskProductivityService,
    bulkImportService: BulkImportService,
) {
    route("/desk") {
        get("/search") {
            val principal = call.requirePrincipal()
            val q = call.queryParam().orEmpty()
            val limit = call.request.queryParameters["limit"]?.toIntOrNull()?.coerceIn(1, 50) ?: 24
            val results = deskService.globalSearch(principal, q, limit)
            call.respond(ApiResponse.ok(results, ResponseMeta(requestId = call.callId)))
        }

        get("/timeline/{entityType}/{entityId}") {
            call.requirePrincipal()
            val entityType = call.parameters["entityType"].orEmpty()
            val entityId = call.parameters["entityId"].orEmpty()
            val entries = deskService.getTimeline(entityType, entityId)
            call.respond(ApiResponse.ok(entries, ResponseMeta(requestId = call.callId)))
        }

        post("/comments") {
            val principal = call.requirePrincipal()
            val req = call.receive<CreateDocumentCommentRequest>()
            val created = deskService.addComment(req, call.toRequestContext(principal))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        get("/print-profile") {
            call.requirePrincipal()
            val branchId = call.request.queryParameters["branchId"]
                ?.takeIf { it.isNotBlank() }
                ?.let { NerpServiceSupport.parseUuid(it, "branchId") }
            val profile = deskService.getPrintProfile(branchId)
            call.respond(ApiResponse.ok(profile, ResponseMeta(requestId = call.callId)))
        }

        put("/print-profile") {
            val principal = call.requirePermission(Permission.ADMIN_SYSTEM_CONFIG)
            val req = call.receive<UpsertPrintProfileRequest>()
            val saved = deskService.upsertPrintProfile(req, call.toRequestContext(principal))
            call.respond(ApiResponse.ok(saved, ResponseMeta(requestId = call.callId)))
        }
    }

    route("/documents") {
        get("/{docType}/{id}/pdf") {
            val principal = call.requirePrincipal()
            val rawType = call.parameters["docType"].orEmpty().trim().uppercase()
            val docType = runCatching { PrintableDocType.valueOf(rawType) }
                .getOrElse { throw ValidationException("Tipe dokumen cetak '$rawType' tidak dikenal.") }
            val id = call.parameters["id"].orEmpty()
            val (fileName, pdfBytes) = deskService.renderDocumentPdf(principal, docType, id)
            call.response.header(
                HttpHeaders.ContentDisposition,
                ContentDisposition.Attachment.withParameter(ContentDisposition.Parameters.FileName, fileName).toString(),
            )
            call.respondBytes(pdfBytes, ContentType.Application.Pdf, HttpStatusCode.OK)
        }
    }

    route("/import") {
        get("/{entity}/template") {
            call.requirePrincipal()
            val rawEntity = call.parameters["entity"].orEmpty().trim().uppercase()
            val entity = runCatching { BulkImportEntity.valueOf(rawEntity) }
                .getOrElse { throw ValidationException("Entitas impor '$rawEntity' tidak dikenal.") }
            val bytes = bulkImportService.generateTemplateExcel(entity)
            val fileName = "NERP_Template_${entity.name}.xlsx"
            call.response.header(
                HttpHeaders.ContentDisposition,
                ContentDisposition.Attachment.withParameter(ContentDisposition.Parameters.FileName, fileName).toString(),
            )
            call.respondBytes(
                bytes,
                ContentType.parse("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
                HttpStatusCode.OK,
            )
        }

        post("/{entity}") {
            val rawEntity = call.parameters["entity"].orEmpty().trim().uppercase()
            val entity = runCatching { BulkImportEntity.valueOf(rawEntity) }
                .getOrElse { throw ValidationException("Entitas impor '$rawEntity' tidak dikenal.") }
            val requiredPerm = when (entity) {
                BulkImportEntity.PRODUCTS -> Permission.MASTER_PRODUCT_CREATE
                BulkImportEntity.CUSTOMERS -> Permission.MASTER_CUSTOMER_MANAGE
                BulkImportEntity.SUPPLIERS -> Permission.MASTER_SUPPLIER_MANAGE
                BulkImportEntity.CHART_OF_ACCOUNTS -> Permission.MASTER_COA_MANAGE
            }
            val principal = call.requirePermission(requiredPerm)
            val req = call.receive<BulkImportUploadRequest>()
            val result = bulkImportService.importBulk(entity, req, call.toRequestContext(principal))
            call.respond(ApiResponse.ok(result, ResponseMeta(requestId = call.callId)))
        }
    }
}
