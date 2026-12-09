package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import kotlinx.serialization.json.Json
import org.jooq.Condition
import org.jooq.Field
import java.security.MessageDigest
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.UUID

/**
 * Utilitas bersama tunggal untuk seluruh lapisan Application Service di `nerp-server`.
 * Menghilangkan duplikasi `Json {}`, `ymFmt`, `parseUuid`, `parseIsoDate`, `sha256Hex`,
 * `appendAudit`, dan `applyBranchFilter` di 14+ service.
 */
object NerpServiceSupport {
    val json: Json = Json {
        encodeDefaults = true
        ignoreUnknownKeys = true
    }

    val yearMonthFmt: DateTimeFormatter = DateTimeFormatter.ofPattern("yyyyMM")

    fun parseUuid(raw: String, field: String = "id"): UUID =
        runCatching { UUID.fromString(raw.trim()) }
            .getOrElse { throw ValidationException("Format UUID '$field' tidak valid: $raw") }

    fun parseIsoDate(raw: String, field: String = "date"): LocalDate =
        runCatching { LocalDate.parse(raw.trim()) }
            .getOrElse { throw ValidationException("Format tanggal '$field' harus YYYY-MM-DD: $raw") }

    fun sha256Hex(bytes: ByteArray): String =
        MessageDigest.getInstance("SHA-256").digest(bytes).joinToString("") { "%02x".format(it) }

    fun sha256Hex(text: String): String = sha256Hex(text.toByteArray(Charsets.UTF_8))

    fun applyBranchFilter(
        principal: AuthPrincipal,
        requestedBranchId: String?,
        columnExpr: String,
        where: StringBuilder,
        args: MutableList<Any>,
    ) {
        if (!requestedBranchId.isNullOrBlank()) {
            val bid = parseUuid(requestedBranchId, "branchId")
            if (!principal.canAccessBranch(bid)) {
                throw BranchAccessDeniedException("Tidak berhak mengakses cabang $requestedBranchId.")
            }
            where.append("AND $columnExpr = ? ")
            args.add(bid)
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) {
                where.append("AND 1=0 ")
            } else {
                where.append("AND $columnExpr IN (${principal.branchIds.joinToString(",") { "?" }}) ")
                args.addAll(principal.branchIds)
            }
        }
    }

    fun applyBranchFilter(
        principal: AuthPrincipal,
        requestedBranchId: String?,
        col: Field<UUID>,
        where: Condition,
    ): Condition {
        if (!requestedBranchId.isNullOrBlank()) {
            val bid = parseUuid(requestedBranchId, "branchId")
            if (!principal.canAccessBranch(bid)) {
                throw BranchAccessDeniedException("Tidak berhak mengakses cabang $requestedBranchId.")
            }
            return where.and(col.eq(bid))
        }
        return if (principal.isSuperAdmin) {
            where
        } else {
            where.and(col.`in`(principal.branchIds))
        }
    }
}

internal fun AuditLogRepository.appendForContext(
    ctx: RequestContext,
    module: String,
    action: String,
    docId: String?,
    after: String? = null,
    before: String? = null,
    result: String = "SUCCESS",
) {
    val p = ctx.principal
    append(
        AuditLogRecord(
            id = UUID.randomUUID(),
            occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
            userId = p?.userId,
            username = p?.username,
            ipAddress = ctx.ipAddress,
            sessionId = p?.sessionId,
            module = module,
            action = action,
            documentId = docId,
            beforeValue = before,
            afterValue = after,
            result = result,
        ),
    )
}
