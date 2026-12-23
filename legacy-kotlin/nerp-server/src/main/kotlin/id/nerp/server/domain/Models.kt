package id.nerp.server.domain

import java.time.OffsetDateTime
import java.util.UUID

data class AuthPrincipal(
    val userId: UUID,
    val username: String,
    val isSuperAdmin: Boolean,
    val roles: Set<String>,
    val permissions: Set<String>,
    val branchIds: Set<UUID>,
    val sessionId: String,
) {
    fun hasPermission(code: String): Boolean = isSuperAdmin || code in permissions
    fun canAccessBranch(branchId: UUID): Boolean = isSuperAdmin || branchId in branchIds
}

data class RequestContext(
    val principal: AuthPrincipal?,
    val ipAddress: String?,
    val requestId: String,
)

data class BranchEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val address: String?,
    val phone: String?,
    val isHeadOffice: Boolean,
    val isActive: Boolean,
    val version: Long,
)

data class UserEntity(
    val id: UUID,
    val username: String,
    val fullName: String,
    val email: String,
    val passwordHash: String,
    val isActive: Boolean,
    val isSuperAdmin: Boolean,
    val failedLoginAttempts: Int,
    val lockedUntil: OffsetDateTime?,
    val version: Long,
)

data class RoleEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val description: String?,
    val permissions: List<String>,
)

data class RefreshTokenEntity(
    val id: UUID,
    val userId: UUID,
    val familyId: UUID,
    val tokenHash: String,
    val issuedAt: OffsetDateTime,
    val expiresAt: OffsetDateTime,
    val revokedAt: OffsetDateTime?,
    val replacedById: UUID?,
    val ipAddress: String?,
    val deviceFingerprint: String?,
)

data class AuditLogRecord(
    val id: UUID,
    val occurredAt: OffsetDateTime,
    val userId: UUID?,
    val username: String?,
    val ipAddress: String?,
    val sessionId: String?,
    val module: String,
    val action: String,
    val documentId: String?,
    val beforeValue: String?,
    val afterValue: String?,
    val result: String,
)

data class PageResult<T>(
    val items: List<T>,
    val page: Int,
    val pageSize: Int,
    val totalItems: Long,
    val sort: String,
) {
    val totalPages: Int
        get() = if (totalItems == 0L) 0 else ((totalItems + pageSize - 1) / pageSize).toInt()
}
