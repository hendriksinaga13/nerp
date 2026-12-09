package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchEntity
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.RoleRepository
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.UserEntity
import id.nerp.server.domain.UserRepository
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.security.PasswordHasher
import id.nerp.shared.api.FieldError
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.CreateUserRequest
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.UserDto
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class AdminService(
    private val tx: TransactionManager,
    private val branchRepo: BranchRepository,
    private val userRepo: UserRepository,
    private val roleRepo: RoleRepository,
    private val auditRepo: AuditLogRepository,
    private val passwordHasher: PasswordHasher,
    private val hardeningAdminService: HardeningAdminService? = null,
) {
    private val json = Json { encodeDefaults = true }

    fun listBranches(
        principal: AuthPrincipal,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<BranchDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        val res = branchRepo.findAll(allowed, query, page.coerceAtLeast(1), pageSize.coerceIn(1, 200), sort)
        return PageResult(
            items = res.items.map(::toBranchDto),
            page = res.page,
            pageSize = res.pageSize,
            totalItems = res.totalItems,
            sort = res.sort,
        )
    }

    fun createBranch(req: CreateBranchRequest, ctx: RequestContext): BranchDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        val errors = mutableListOf<FieldError>()
        if (code.length < 2 || code.length > 32) errors += FieldError("code", "Kode cabang harus 2–32 karakter.")
        if (name.length < 3) errors += FieldError("name", "Nama cabang minimal 3 karakter.")
        if (errors.isNotEmpty()) throw ValidationException("Data cabang tidak valid.", errors)

        hardeningAdminService?.enforceBranchQuota()

        if (branchRepo.findByCode(code) != null) {
            throw ConflictException(message = "Kode cabang '$code' sudah terdaftar.")
        }

        val created = tx.inTransaction {
            val entity = BranchEntity(
                id = UUID.randomUUID(),
                code = code,
                name = name,
                address = req.address?.trim()?.takeIf { it.isNotEmpty() },
                phone = req.phone?.trim()?.takeIf { it.isNotEmpty() },
                isHeadOffice = req.isHeadOffice,
                isActive = true,
                version = 0L,
            )
            val saved = branchRepo.create(entity, principal.userId)
            val dto = toBranchDto(saved)
            auditRepo.append(
                AuditLogRecord(
                    id = UUID.randomUUID(),
                    occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                    userId = principal.userId,
                    username = principal.username,
                    ipAddress = ctx.ipAddress,
                    sessionId = principal.sessionId,
                    module = "ADMIN_BRANCH",
                    action = "CREATE",
                    documentId = saved.id.toString(),
                    beforeValue = null,
                    afterValue = json.encodeToString(dto),
                    result = "SUCCESS",
                ),
            )
            dto
        }
        return created
    }

    fun listUsers(
        principal: AuthPrincipal,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<UserDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        val res = userRepo.findAll(allowed, query, page.coerceAtLeast(1), pageSize.coerceIn(1, 200), sort)
        return PageResult(
            items = res.items.map { u ->
                UserDto(
                    id = u.id.toString(),
                    username = u.username,
                    fullName = u.fullName,
                    email = u.email,
                    isActive = u.isActive,
                    isSuperAdmin = u.isSuperAdmin,
                    roles = userRepo.findRoleCodes(u.id),
                    branchIds = userRepo.findBranchIds(u.id).map(UUID::toString),
                    version = u.version,
                )
            },
            page = res.page,
            pageSize = res.pageSize,
            totalItems = res.totalItems,
            sort = res.sort,
        )
    }

    fun createUser(req: CreateUserRequest, ctx: RequestContext): UserDto {
        val principal = requireNotNull(ctx.principal)
        val username = req.username.trim().lowercase()
        val email = req.email.trim().lowercase()
        val fullName = req.fullName.trim()

        val errors = mutableListOf<FieldError>()
        if (username.length < 3 || !username.matches(Regex("^[a-z0-9._-]+$"))) {
            errors += FieldError("username", "Username minimal 3 karakter alfanumerik/titik/underscore.")
        }
        if (fullName.length < 2) errors += FieldError("fullName", "Nama lengkap minimal 2 karakter.")
        if (!email.contains('@')) errors += FieldError("email", "Format email tidak valid.")
        if (req.password.length < 8) errors += FieldError("password", "Password minimal 8 karakter.")
        if (req.roleCodes.isEmpty()) errors += FieldError("roleCodes", "Minimal satu role wajib dipilih.")
        if (req.branchIds.isEmpty()) errors += FieldError("branchIds", "Minimal satu cabang wajib dipilih.")
        if (errors.isNotEmpty()) throw ValidationException("Data pengguna tidak valid.", errors)

        hardeningAdminService?.enforceUserQuota()

        val parsedBranches = req.branchIds.map { rawBranchId ->
            runCatching { UUID.fromString(rawBranchId) }.getOrElse {
                throw ValidationException("Format branchId tidak valid.", listOf(FieldError("branchIds", rawBranchId)))
            }
        }
        parsedBranches.forEach { bId ->
            if (!principal.canAccessBranch(bId)) {
                throw BranchAccessDeniedException("Anda tidak berhak menetapkan pengguna ke cabang $bId.")
            }
        }

        if (userRepo.findByUsername(username) != null) {
            throw ConflictException(message = "Username '$username' sudah digunakan.")
        }
        if (userRepo.findByEmail(email) != null) {
            throw ConflictException(message = "Email '$email' sudah terdaftar.")
        }

        val roles = roleRepo.findByCodes(req.roleCodes)
        if (roles.size != req.roleCodes.map { it.trim().uppercase() }.distinct().size) {
            throw ValidationException("Terdapat kode role yang tidak ditemukan.")
        }
        val assigningSuperAdmin = roles.any { it.code == "SUPER_ADMIN" }
        if (assigningSuperAdmin && !principal.isSuperAdmin) {
            throw ForbiddenException(message = "Hanya Super Administrator yang berhak menetapkan role SUPER_ADMIN.")
        }

        val existingBranches = branchRepo.findByIds(parsedBranches.toSet())
        if (existingBranches.size != parsedBranches.distinct().size) {
            throw ValidationException("Terdapat cabang yang tidak ditemukan.")
        }

        val defaultBranch = req.defaultBranchId?.takeIf { it.isNotBlank() }?.let { raw ->
            runCatching { UUID.fromString(raw) }.getOrElse {
                throw ValidationException("Format defaultBranchId tidak valid.", listOf(FieldError("defaultBranchId", raw)))
            }
        } ?: parsedBranches.first()
        if (defaultBranch !in parsedBranches) {
            throw ValidationException("defaultBranchId harus termasuk dalam daftar branchIds pengguna.")
        }

        return tx.inTransaction {
            val entity = UserEntity(
                id = UUID.randomUUID(),
                username = username,
                fullName = fullName,
                email = email,
                passwordHash = passwordHasher.hash(req.password),
                isActive = true,
                isSuperAdmin = assigningSuperAdmin,
                failedLoginAttempts = 0,
                lockedUntil = null,
                version = 0L,
            )
            userRepo.create(
                entity = entity,
                roleIds = roles.map { it.id },
                branchIds = parsedBranches,
                defaultBranchId = defaultBranch,
                actorId = principal.userId,
            )
            val dto = UserDto(
                id = entity.id.toString(),
                username = entity.username,
                fullName = entity.fullName,
                email = entity.email,
                isActive = entity.isActive,
                isSuperAdmin = entity.isSuperAdmin,
                roles = roles.map { it.code }.sorted(),
                branchIds = parsedBranches.distinct().map(UUID::toString),
                version = entity.version,
            )
            auditRepo.append(
                AuditLogRecord(
                    id = UUID.randomUUID(),
                    occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                    userId = principal.userId,
                    username = principal.username,
                    ipAddress = ctx.ipAddress,
                    sessionId = principal.sessionId,
                    module = "ADMIN_USER",
                    action = "CREATE",
                    documentId = entity.id.toString(),
                    beforeValue = null,
                    afterValue = json.encodeToString(dto), // password never logged
                    result = "SUCCESS",
                ),
            )
            dto
        }
    }

    fun listRoles(): List<RoleDto> = roleRepo.findAll().map {
        RoleDto(
            id = it.id.toString(),
            code = it.code,
            name = it.name,
            description = it.description,
            permissions = it.permissions,
        )
    }

    fun listAuditLogs(
        module: String?,
        action: String?,
        documentId: String?,
        page: Int,
        pageSize: Int,
    ): PageResult<AuditLogDto> {
        val res = auditRepo.findAll(module, action, documentId, page.coerceAtLeast(1), pageSize.coerceIn(1, 200))
        return PageResult(
            items = res.items.map {
                AuditLogDto(
                    id = it.id.toString(),
                    occurredAt = it.occurredAt.toString(),
                    userId = it.userId?.toString(),
                    username = it.username,
                    ipAddress = it.ipAddress,
                    module = it.module,
                    action = it.action,
                    documentId = it.documentId,
                    beforeValue = it.beforeValue,
                    afterValue = it.afterValue,
                    result = it.result,
                )
            },
            page = res.page,
            pageSize = res.pageSize,
            totalItems = res.totalItems,
            sort = res.sort,
        )
    }

    private fun toBranchDto(e: BranchEntity) = BranchDto(
        id = e.id.toString(),
        code = e.code,
        name = e.name,
        address = e.address,
        phone = e.phone,
        isHeadOffice = e.isHeadOffice,
        isActive = e.isActive,
        version = e.version,
    )
}
