package id.nerp.server.infrastructure.persistence

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthTokenRepository
import id.nerp.server.domain.BranchEntity
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.RefreshTokenEntity
import id.nerp.server.domain.RoleEntity
import id.nerp.server.domain.RoleRepository
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.UserEntity
import id.nerp.server.domain.UserRepository
import id.nerp.server.infrastructure.persistence.NerpTables.AuditLogs
import id.nerp.server.infrastructure.persistence.NerpTables.Branches
import id.nerp.server.infrastructure.persistence.NerpTables.LicenseActivations
import id.nerp.server.infrastructure.persistence.NerpTables.LoginHistories
import id.nerp.server.infrastructure.persistence.NerpTables.Permissions
import id.nerp.server.infrastructure.persistence.NerpTables.RefreshTokens
import id.nerp.server.infrastructure.persistence.NerpTables.RolePermissions
import id.nerp.server.infrastructure.persistence.NerpTables.Roles
import id.nerp.server.infrastructure.persistence.NerpTables.SystemConfigs
import id.nerp.server.infrastructure.persistence.NerpTables.UserBranchAccess
import id.nerp.server.infrastructure.persistence.NerpTables.UserRoles
import id.nerp.server.infrastructure.persistence.NerpTables.Users
import org.jooq.Condition
import org.jooq.JSONB
import org.jooq.Record
import org.jooq.impl.DSL
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class JooqBranchRepository(
    private val tx: JooqTransactionManager,
) : BranchRepository {

    override fun findById(id: UUID): BranchEntity? =
        tx.dsl().selectFrom(Branches.TABLE)
            .where(Branches.ID.eq(id).and(Branches.DELETED_AT.isNull))
            .fetchOne(::mapBranch)

    override fun findByCode(code: String): BranchEntity? =
        tx.dsl().selectFrom(Branches.TABLE)
            .where(DSL.upper(Branches.CODE).eq(code.uppercase()).and(Branches.DELETED_AT.isNull))
            .fetchOne(::mapBranch)

    override fun findByIds(ids: Set<UUID>): List<BranchEntity> {
        if (ids.isEmpty()) return emptyList()
        return tx.dsl().selectFrom(Branches.TABLE)
            .where(Branches.ID.`in`(ids).and(Branches.DELETED_AT.isNull))
            .orderBy(Branches.IS_HEAD_OFFICE.desc(), Branches.CODE.asc())
            .fetch(::mapBranch)
    }

    override fun findAll(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<BranchEntity> {
        var condition: Condition = Branches.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) {
                return PageResult(emptyList(), page, pageSize, 0L, sort)
            }
            condition = condition.and(Branches.ID.`in`(allowedBranchIds))
        }
        if (!query.isNullOrBlank()) {
            val pattern = "%${query.trim()}%"
            condition = condition.and(
                Branches.CODE.likeIgnoreCase(pattern).or(Branches.NAME.likeIgnoreCase(pattern)),
            )
        }

        val total = tx.dsl().fetchCount(Branches.TABLE, condition).toLong()
        val sortField = when (sort.lowercase()) {
            "code:desc" -> Branches.CODE.desc()
            "name:asc" -> Branches.NAME.asc()
            "name:desc" -> Branches.NAME.desc()
            else -> Branches.CODE.asc()
        }
        val items = tx.dsl().selectFrom(Branches.TABLE)
            .where(condition)
            .orderBy(sortField)
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapBranch)

        return PageResult(items, page, pageSize, total, sort)
    }

    override fun create(entity: BranchEntity, actorId: UUID?): BranchEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Branches.TABLE)
            .set(Branches.ID, entity.id)
            .set(Branches.CODE, entity.code)
            .set(Branches.NAME, entity.name)
            .set(Branches.ADDRESS, entity.address)
            .set(Branches.PHONE, entity.phone)
            .set(Branches.IS_HEAD_OFFICE, entity.isHeadOffice)
            .set(Branches.IS_ACTIVE, entity.isActive)
            .set(Branches.VERSION, entity.version)
            .set(Branches.CREATED_AT, now)
            .set(Branches.UPDATED_AT, now)
            .set(Branches.CREATED_BY, actorId)
            .set(Branches.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    private fun mapBranch(r: Record): BranchEntity = BranchEntity(
        id = r.get(Branches.ID)!!,
        code = r.get(Branches.CODE)!!,
        name = r.get(Branches.NAME)!!,
        address = r.get(Branches.ADDRESS),
        phone = r.get(Branches.PHONE),
        isHeadOffice = r.get(Branches.IS_HEAD_OFFICE) ?: false,
        isActive = r.get(Branches.IS_ACTIVE) ?: true,
        version = r.get(Branches.VERSION) ?: 0L,
    )
}

class JooqUserRepository(
    private val tx: JooqTransactionManager,
) : UserRepository {

    override fun countAll(): Long =
        tx.dsl().fetchCount(Users.TABLE).toLong()

    override fun findById(id: UUID): UserEntity? =
        tx.dsl().selectFrom(Users.TABLE)
            .where(Users.ID.eq(id).and(Users.DELETED_AT.isNull))
            .fetchOne(::mapUser)

    override fun findByUsername(username: String): UserEntity? =
        tx.dsl().selectFrom(Users.TABLE)
            .where(DSL.lower(Users.USERNAME).eq(username.trim().lowercase()).and(Users.DELETED_AT.isNull))
            .fetchOne(::mapUser)

    override fun findByEmail(email: String): UserEntity? =
        tx.dsl().selectFrom(Users.TABLE)
            .where(DSL.lower(Users.EMAIL).eq(email.trim().lowercase()).and(Users.DELETED_AT.isNull))
            .fetchOne(::mapUser)

    override fun findRoleCodes(userId: UUID): List<String> =
        tx.dsl().select(Roles.CODE)
            .from(Roles.TABLE)
            .join(UserRoles.TABLE).on(Roles.ID.eq(UserRoles.ROLE_ID))
            .where(UserRoles.USER_ID.eq(userId))
            .orderBy(Roles.CODE.asc())
            .fetch(Roles.CODE)

    override fun findPermissionCodes(userId: UUID): List<String> =
        tx.dsl().selectDistinct(Permissions.CODE)
            .from(Permissions.TABLE)
            .join(RolePermissions.TABLE).on(Permissions.ID.eq(RolePermissions.PERMISSION_ID))
            .join(UserRoles.TABLE).on(RolePermissions.ROLE_ID.eq(UserRoles.ROLE_ID))
            .where(UserRoles.USER_ID.eq(userId))
            .orderBy(Permissions.CODE.asc())
            .fetch(Permissions.CODE)

    override fun findBranchIds(userId: UUID): List<UUID> =
        tx.dsl().select(UserBranchAccess.BRANCH_ID)
            .from(UserBranchAccess.TABLE)
            .where(UserBranchAccess.USER_ID.eq(userId))
            .orderBy(UserBranchAccess.IS_DEFAULT.desc())
            .fetch(UserBranchAccess.BRANCH_ID)

    override fun findDefaultBranchId(userId: UUID): UUID? =
        tx.dsl().select(UserBranchAccess.BRANCH_ID)
            .from(UserBranchAccess.TABLE)
            .where(UserBranchAccess.USER_ID.eq(userId))
            .orderBy(UserBranchAccess.IS_DEFAULT.desc())
            .limit(1)
            .fetchOne(UserBranchAccess.BRANCH_ID)

    override fun findAll(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<UserEntity> {
        var condition: Condition = Users.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) return PageResult(emptyList(), page, pageSize, 0L, sort)
            condition = condition.and(
                DSL.exists(
                    DSL.selectOne()
                        .from(UserBranchAccess.TABLE)
                        .where(
                            UserBranchAccess.USER_ID.eq(Users.ID)
                                .and(UserBranchAccess.BRANCH_ID.`in`(allowedBranchIds)),
                        ),
                ),
            )
        }
        if (!query.isNullOrBlank()) {
            val pattern = "%${query.trim()}%"
            condition = condition.and(
                Users.USERNAME.likeIgnoreCase(pattern)
                    .or(Users.FULL_NAME.likeIgnoreCase(pattern))
                    .or(Users.EMAIL.likeIgnoreCase(pattern)),
            )
        }
        val total = tx.dsl().fetchCount(Users.TABLE, condition).toLong()
        val sortField = when (sort.lowercase()) {
            "username:desc" -> Users.USERNAME.desc()
            "fullname:asc" -> Users.FULL_NAME.asc()
            "fullname:desc" -> Users.FULL_NAME.desc()
            else -> Users.USERNAME.asc()
        }
        val items = tx.dsl().selectFrom(Users.TABLE)
            .where(condition)
            .orderBy(sortField)
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapUser)

        return PageResult(items, page, pageSize, total, sort)
    }

    override fun create(
        entity: UserEntity,
        roleIds: List<UUID>,
        branchIds: List<UUID>,
        defaultBranchId: UUID?,
        actorId: UUID?,
    ): UserEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val dsl = tx.dsl()
        dsl.insertInto(Users.TABLE)
            .set(Users.ID, entity.id)
            .set(Users.USERNAME, entity.username)
            .set(Users.FULL_NAME, entity.fullName)
            .set(Users.EMAIL, entity.email)
            .set(Users.PASSWORD_HASH, entity.passwordHash)
            .set(Users.IS_ACTIVE, entity.isActive)
            .set(Users.IS_SUPER_ADMIN, entity.isSuperAdmin)
            .set(Users.FAILED_LOGIN_ATTEMPTS, 0)
            .set(Users.VERSION, entity.version)
            .set(Users.CREATED_AT, now)
            .set(Users.UPDATED_AT, now)
            .set(Users.CREATED_BY, actorId)
            .set(Users.UPDATED_BY, actorId)
            .execute()

        roleIds.distinct().forEach { roleId ->
            dsl.insertInto(UserRoles.TABLE)
                .set(UserRoles.USER_ID, entity.id)
                .set(UserRoles.ROLE_ID, roleId)
                .execute()
        }

        val resolvedDefault = defaultBranchId ?: branchIds.firstOrNull()
        branchIds.distinct().forEach { branchId ->
            dsl.insertInto(UserBranchAccess.TABLE)
                .set(UserBranchAccess.USER_ID, entity.id)
                .set(UserBranchAccess.BRANCH_ID, branchId)
                .set(UserBranchAccess.IS_DEFAULT, branchId == resolvedDefault)
                .execute()
        }
        return entity
    }

    override fun recordLoginSuccess(userId: UUID, at: OffsetDateTime) {
        tx.dsl().update(Users.TABLE)
            .set(Users.FAILED_LOGIN_ATTEMPTS, 0)
            .set(Users.LOCKED_UNTIL, null as OffsetDateTime?)
            .set(Users.LAST_LOGIN_AT, at)
            .set(Users.UPDATED_AT, at)
            .where(Users.ID.eq(userId))
            .execute()
    }

    override fun recordLoginFailure(userId: UUID, newAttempts: Int, lockedUntil: OffsetDateTime?) {
        tx.dsl().update(Users.TABLE)
            .set(Users.FAILED_LOGIN_ATTEMPTS, newAttempts)
            .set(Users.LOCKED_UNTIL, lockedUntil)
            .set(Users.UPDATED_AT, OffsetDateTime.now(ZoneOffset.UTC))
            .where(Users.ID.eq(userId))
            .execute()
    }

    private fun mapUser(r: Record): UserEntity = UserEntity(
        id = r.get(Users.ID)!!,
        username = r.get(Users.USERNAME)!!,
        fullName = r.get(Users.FULL_NAME)!!,
        email = r.get(Users.EMAIL)!!,
        passwordHash = r.get(Users.PASSWORD_HASH)!!,
        isActive = r.get(Users.IS_ACTIVE) ?: true,
        isSuperAdmin = r.get(Users.IS_SUPER_ADMIN) ?: false,
        failedLoginAttempts = r.get(Users.FAILED_LOGIN_ATTEMPTS) ?: 0,
        lockedUntil = r.get(Users.LOCKED_UNTIL),
        version = r.get(Users.VERSION) ?: 0L,
    )
}

class JooqRoleRepository(
    private val tx: JooqTransactionManager,
) : RoleRepository {

    override fun findAll(): List<RoleEntity> {
        val roles = tx.dsl().selectFrom(Roles.TABLE).orderBy(Roles.CODE.asc()).fetch()
        return roles.map { r ->
            val roleId = r.get(Roles.ID)!!
            val perms = tx.dsl().select(Permissions.CODE)
                .from(Permissions.TABLE)
                .join(RolePermissions.TABLE).on(Permissions.ID.eq(RolePermissions.PERMISSION_ID))
                .where(RolePermissions.ROLE_ID.eq(roleId))
                .orderBy(Permissions.CODE.asc())
                .fetch(Permissions.CODE)
            RoleEntity(
                id = roleId,
                code = r.get(Roles.CODE)!!,
                name = r.get(Roles.NAME)!!,
                description = r.get(Roles.DESCRIPTION),
                permissions = perms,
            )
        }
    }

    override fun findByCodes(codes: List<String>): List<RoleEntity> {
        if (codes.isEmpty()) return emptyList()
        val normalized = codes.map { it.trim().uppercase() }
        return findAll().filter { it.code.uppercase() in normalized }
    }
}

class JooqAuthTokenRepository(
    private val tx: JooqTransactionManager,
) : AuthTokenRepository {

    override fun saveRefreshToken(token: RefreshTokenEntity) {
        tx.dsl().insertInto(RefreshTokens.TABLE)
            .set(RefreshTokens.ID, token.id)
            .set(RefreshTokens.USER_ID, token.userId)
            .set(RefreshTokens.FAMILY_ID, token.familyId)
            .set(RefreshTokens.TOKEN_HASH, token.tokenHash)
            .set(RefreshTokens.ISSUED_AT, token.issuedAt)
            .set(RefreshTokens.EXPIRES_AT, token.expiresAt)
            .set(RefreshTokens.REVOKED_AT, token.revokedAt)
            .set(RefreshTokens.REPLACED_BY_ID, token.replacedById)
            .set(RefreshTokens.IP_ADDRESS, token.ipAddress)
            .set(RefreshTokens.DEVICE_FINGERPRINT, token.deviceFingerprint)
            .execute()
    }

    override fun findRefreshTokenByHash(tokenHash: String): RefreshTokenEntity? =
        tx.dsl().selectFrom(RefreshTokens.TABLE)
            .where(RefreshTokens.TOKEN_HASH.eq(tokenHash))
            .fetchOne { r ->
                RefreshTokenEntity(
                    id = r.get(RefreshTokens.ID)!!,
                    userId = r.get(RefreshTokens.USER_ID)!!,
                    familyId = r.get(RefreshTokens.FAMILY_ID)!!,
                    tokenHash = r.get(RefreshTokens.TOKEN_HASH)!!,
                    issuedAt = r.get(RefreshTokens.ISSUED_AT)!!,
                    expiresAt = r.get(RefreshTokens.EXPIRES_AT)!!,
                    revokedAt = r.get(RefreshTokens.REVOKED_AT),
                    replacedById = r.get(RefreshTokens.REPLACED_BY_ID),
                    ipAddress = r.get(RefreshTokens.IP_ADDRESS),
                    deviceFingerprint = r.get(RefreshTokens.DEVICE_FINGERPRINT),
                )
            }

    override fun markTokenRotated(oldTokenId: UUID, newTokenId: UUID, revokedAt: OffsetDateTime) {
        tx.dsl().update(RefreshTokens.TABLE)
            .set(RefreshTokens.REVOKED_AT, revokedAt)
            .set(RefreshTokens.REPLACED_BY_ID, newTokenId)
            .where(RefreshTokens.ID.eq(oldTokenId))
            .execute()
    }

    override fun revokeToken(tokenId: UUID, revokedAt: OffsetDateTime) {
        tx.dsl().update(RefreshTokens.TABLE)
            .set(RefreshTokens.REVOKED_AT, revokedAt)
            .where(RefreshTokens.ID.eq(tokenId).and(RefreshTokens.REVOKED_AT.isNull))
            .execute()
    }

    override fun revokeFamily(familyId: UUID, revokedAt: OffsetDateTime) {
        tx.dsl().update(RefreshTokens.TABLE)
            .set(RefreshTokens.REVOKED_AT, revokedAt)
            .where(RefreshTokens.FAMILY_ID.eq(familyId).and(RefreshTokens.REVOKED_AT.isNull))
            .execute()
    }

    override fun recordLoginHistory(
        userId: UUID?,
        username: String,
        eventType: String,
        success: Boolean,
        ipAddress: String?,
        deviceFingerprint: String?,
        deviceName: String?,
        failureReason: String?,
    ) {
        tx.dsl().insertInto(LoginHistories.TABLE)
            .set(LoginHistories.ID, UUID.randomUUID())
            .set(LoginHistories.USER_ID, userId)
            .set(LoginHistories.USERNAME, username)
            .set(LoginHistories.EVENT_TYPE, eventType)
            .set(LoginHistories.SUCCESS, success)
            .set(LoginHistories.IP_ADDRESS, ipAddress)
            .set(LoginHistories.DEVICE_FINGERPRINT, deviceFingerprint)
            .set(LoginHistories.DEVICE_NAME, deviceName)
            .set(LoginHistories.FAILURE_REASON, failureReason)
            .set(LoginHistories.OCCURRED_AT, OffsetDateTime.now(ZoneOffset.UTC))
            .execute()
    }
}

class JooqAuditLogRepository(
    private val tx: JooqTransactionManager,
) : AuditLogRepository {

    override fun append(record: AuditLogRecord) {
        tx.dsl().insertInto(AuditLogs.TABLE)
            .set(AuditLogs.ID, record.id)
            .set(AuditLogs.OCCURRED_AT, record.occurredAt)
            .set(AuditLogs.USER_ID, record.userId)
            .set(AuditLogs.USERNAME, record.username)
            .set(AuditLogs.IP_ADDRESS, record.ipAddress)
            .set(AuditLogs.SESSION_ID, record.sessionId)
            .set(AuditLogs.MODULE, record.module)
            .set(AuditLogs.ACTION, record.action)
            .set(AuditLogs.DOCUMENT_ID, record.documentId)
            .set(AuditLogs.BEFORE_VALUE, record.beforeValue?.let { JSONB.valueOf(it) })
            .set(AuditLogs.AFTER_VALUE, record.afterValue?.let { JSONB.valueOf(it) })
            .set(AuditLogs.RESULT, record.result)
            .execute()
    }

    override fun findAll(
        module: String?,
        action: String?,
        documentId: String?,
        page: Int,
        pageSize: Int,
    ): PageResult<AuditLogRecord> {
        var condition: Condition = DSL.noCondition()
        if (!module.isNullOrBlank()) {
            condition = condition.and(AuditLogs.MODULE.eq(module.trim().uppercase()))
        }
        if (!action.isNullOrBlank()) {
            condition = condition.and(AuditLogs.ACTION.eq(action.trim().uppercase()))
        }
        if (!documentId.isNullOrBlank()) {
            condition = condition.and(AuditLogs.DOCUMENT_ID.eq(documentId.trim()))
        }

        val total = tx.dsl().fetchCount(AuditLogs.TABLE, condition).toLong()
        val items = tx.dsl().selectFrom(AuditLogs.TABLE)
            .where(condition)
            .orderBy(AuditLogs.OCCURRED_AT.desc())
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch { r ->
                AuditLogRecord(
                    id = r.get(AuditLogs.ID)!!,
                    occurredAt = r.get(AuditLogs.OCCURRED_AT)!!,
                    userId = r.get(AuditLogs.USER_ID),
                    username = r.get(AuditLogs.USERNAME),
                    ipAddress = r.get(AuditLogs.IP_ADDRESS),
                    sessionId = r.get(AuditLogs.SESSION_ID),
                    module = r.get(AuditLogs.MODULE)!!,
                    action = r.get(AuditLogs.ACTION)!!,
                    documentId = r.get(AuditLogs.DOCUMENT_ID),
                    beforeValue = r.get(AuditLogs.BEFORE_VALUE)?.data(),
                    afterValue = r.get(AuditLogs.AFTER_VALUE)?.data(),
                    result = r.get(AuditLogs.RESULT)!!,
                )
            }
        return PageResult(items, page, pageSize, total, "occurredAt:desc")
    }
}

class JooqDocumentSequenceRepository(
    private val tx: JooqTransactionManager,
) : DocumentSequenceRepository {

    override fun nextSequence(branchId: UUID, docType: String, periodYm: String): Long {
        val seq = tx.dsl().fetchSingle(
            """
            INSERT INTO document_sequences (branch_id, doc_type, period_ym, last_seq, updated_at)
            VALUES (?, ?, ?, 1, NOW())
            ON CONFLICT (branch_id, doc_type, period_ym)
            DO UPDATE SET last_seq = document_sequences.last_seq + 1, updated_at = NOW()
            RETURNING last_seq
            """.trimIndent(),
            branchId,
            docType.uppercase(),
            periodYm,
        ).get(0, Long::class.java)
        return seq ?: error("Gagal menghasilkan nomor urut dokumen atomik.")
    }
}

class JooqSystemRepository(
    private val tx: JooqTransactionManager,
) : SystemRepository {

    override fun checkDatabaseAndSchemaVersion(): Pair<Boolean, String> {
        return runCatching {
            val version = tx.dsl().fetchOne(
                "SELECT version FROM flyway_schema_history WHERE success = TRUE ORDER BY installed_rank DESC LIMIT 1",
            )?.get(0, String::class.java) ?: "UNKNOWN"
            true to version
        }.getOrDefault(false to "UNAVAILABLE")
    }

    override fun getConfig(key: String): String? =
        tx.dsl().select(SystemConfigs.CONFIG_VALUE)
            .from(SystemConfigs.TABLE)
            .where(SystemConfigs.CONFIG_KEY.eq(key))
            .fetchOne(SystemConfigs.CONFIG_VALUE)

    override fun findRevokedLicenseIds(): Set<String> =
        tx.dsl().select(LicenseActivations.LICENSE_ID)
            .from(LicenseActivations.TABLE)
            .where(LicenseActivations.IS_REVOKED.isTrue)
            .fetchSet(LicenseActivations.LICENSE_ID)
}
