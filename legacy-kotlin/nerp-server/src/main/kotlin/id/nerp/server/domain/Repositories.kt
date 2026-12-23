package id.nerp.server.domain

import java.time.OffsetDateTime
import java.util.UUID

interface TransactionManager {
    fun <T> inTransaction(block: () -> T): T
}

interface BranchRepository {
    fun findById(id: UUID): BranchEntity?
    fun findByCode(code: String): BranchEntity?
    fun findAll(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<BranchEntity>

    fun findByIds(ids: Set<UUID>): List<BranchEntity>
    fun create(entity: BranchEntity, actorId: UUID?): BranchEntity
}

interface UserRepository {
    fun countAll(): Long
    fun findById(id: UUID): UserEntity?
    fun findByUsername(username: String): UserEntity?
    fun findByEmail(email: String): UserEntity?
    fun findRoleCodes(userId: UUID): List<String>
    fun findPermissionCodes(userId: UUID): List<String>
    fun findBranchIds(userId: UUID): List<UUID>
    fun findDefaultBranchId(userId: UUID): UUID?
    fun findAll(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<UserEntity>

    fun create(
        entity: UserEntity,
        roleIds: List<UUID>,
        branchIds: List<UUID>,
        defaultBranchId: UUID?,
        actorId: UUID?,
    ): UserEntity

    fun recordLoginSuccess(userId: UUID, at: OffsetDateTime)
    fun recordLoginFailure(userId: UUID, newAttempts: Int, lockedUntil: OffsetDateTime?)
}

interface RoleRepository {
    fun findAll(): List<RoleEntity>
    fun findByCodes(codes: List<String>): List<RoleEntity>
}

interface AuthTokenRepository {
    fun saveRefreshToken(token: RefreshTokenEntity)
    fun findRefreshTokenByHash(tokenHash: String): RefreshTokenEntity?
    fun markTokenRotated(oldTokenId: UUID, newTokenId: UUID, revokedAt: OffsetDateTime)
    fun revokeToken(tokenId: UUID, revokedAt: OffsetDateTime)
    fun revokeFamily(familyId: UUID, revokedAt: OffsetDateTime): Int
    fun recordLoginHistory(
        userId: UUID?,
        username: String,
        eventType: String,
        success: Boolean,
        ipAddress: String?,
        deviceFingerprint: String?,
        deviceName: String?,
        failureReason: String?,
    )
}

interface AuditLogRepository {
    fun append(record: AuditLogRecord)
    fun findAll(
        module: String?,
        action: String?,
        documentId: String?,
        page: Int,
        pageSize: Int,
    ): PageResult<AuditLogRecord>
}

interface DocumentSequenceRepository {
    fun nextSequence(branchId: UUID, docType: String, periodYm: String): Long
}

interface SystemRepository {
    fun checkDatabaseAndSchemaVersion(): Pair<Boolean, String>
    fun getConfig(key: String): String?
    fun findRevokedLicenseIds(): Set<String>
}
