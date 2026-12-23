package id.nerp.server.presentation

import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.RequestContext
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.request.header
import io.ktor.server.response.respond
import io.ktor.util.AttributeKey

internal val TrustProxyHeadersKey = AttributeKey<Boolean>("nerp.trustProxyHeaders")

/**
 * Helper tunggal untuk seluruh Route Ktor (`Routes`, `MasterRoutes`, `OperationalRoutes`,
 * `FinanceRoutes`, `AnalyticsRoutes`, `HrmHardeningRoutes`, `DeskRoutes`) guna menghilangkan duplikasi
 * autentikasi RBAC, pembuatan RequestContext, parsing parameter pagination, dan respons berhalaman.
 */
internal fun ApplicationCall.requirePrincipal(): AuthPrincipal =
    principal<NerpJwtPrincipal>()?.principal
        ?: throw ForbiddenException(message = "Konteks autentikasi tidak ditemukan.")

internal fun AuthPrincipal.requirePermission(permission: Permission) {
    if (!hasPermission(permission.code)) {
        throw ForbiddenException(message = "Izin '${permission.code}' diperlukan untuk tindakan ini.")
    }
}

internal fun ApplicationCall.requirePermission(permission: Permission): AuthPrincipal =
    requirePrincipal().also { it.requirePermission(permission) }

internal fun ApplicationCall.resolveClientIp(
    trustProxy: Boolean = application.attributes.getOrNull(TrustProxyHeadersKey) == true,
): String {
    if (trustProxy) {
        val xff = request.header("X-Forwarded-For")
            ?.split(',')
            ?.firstOrNull()
            ?.trim()
            ?.takeIf { it.isNotEmpty() }
        if (xff != null) return xff
        val realIp = request.header("X-Real-IP")?.trim()?.takeIf { it.isNotEmpty() }
        if (realIp != null) return realIp
    }
    return request.origin.remoteAddress
}

internal fun ApplicationCall.toRequestContext(principal: AuthPrincipal?): RequestContext = RequestContext(
    principal = principal,
    ipAddress = resolveClientIp(),
    requestId = callId ?: "unknown",
)

internal fun ApplicationCall.queryParam(): String? = request.queryParameters["q"]
internal fun ApplicationCall.pageParam(default: Int = 1): Int = request.queryParameters["page"]?.toIntOrNull() ?: default
internal fun ApplicationCall.sizeParam(default: Int = 50): Int = request.queryParameters["size"]?.toIntOrNull() ?: default

internal suspend inline fun <reified T> ApplicationCall.respondPaged(res: PageResult<T>) {
    respond(
        ApiResponse.ok(
            res.items,
            ResponseMeta(
                page = res.page,
                pageSize = res.pageSize,
                totalItems = res.totalItems,
                totalPages = res.totalPages,
                sort = res.sort,
                requestId = callId,
            ),
        ),
    )
}
