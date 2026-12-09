package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.AuthTokenRepository
import id.nerp.server.domain.AuthenticationException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.RefreshTokenEntity
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.UserEntity
import id.nerp.server.domain.UserRepository
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.infrastructure.security.JwtService
import id.nerp.server.infrastructure.security.PasswordHasher
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.api.FieldError
import id.nerp.shared.dto.BranchSummaryDto
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.LogoutRequest
import id.nerp.shared.dto.RefreshTokenRequest
import id.nerp.shared.dto.UserProfileDto
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class AuthService(
    private val config: ServerConfig,
    private val tx: TransactionManager,
    private val userRepo: UserRepository,
    private val branchRepo: BranchRepository,
    private val tokenRepo: AuthTokenRepository,
    private val auditRepo: AuditLogRepository,
    private val systemRepo: SystemRepository,
    private val passwordHasher: PasswordHasher,
    private val jwtService: JwtService,
) {

    fun login(req: LoginRequest, ctx: RequestContext): LoginResponse {
        val errors = mutableListOf<FieldError>()
        if (req.username.isBlank()) errors += FieldError("username", "Username wajib diisi.")
        if (req.password.isBlank()) errors += FieldError("password", "Password wajib diisi.")
        if (errors.isNotEmpty()) throw ValidationException("Data login tidak valid.", errors)

        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val user = userRepo.findByUsername(req.username)
        if (user == null) {
            tokenRepo.recordLoginHistory(
                userId = null,
                username = req.username.trim(),
                eventType = "LOGIN",
                success = false,
                ipAddress = ctx.ipAddress,
                deviceFingerprint = req.deviceFingerprint,
                deviceName = req.deviceName,
                failureReason = "USER_NOT_FOUND",
            )
            throw AuthenticationException(
                ErrorCode.AUTH_INVALID_CREDENTIALS,
                "Username atau password tidak valid.",
            )
        }

        if (!user.isActive) {
            tokenRepo.recordLoginHistory(
                userId = user.id,
                username = user.username,
                eventType = "LOGIN",
                success = false,
                ipAddress = ctx.ipAddress,
                deviceFingerprint = req.deviceFingerprint,
                deviceName = req.deviceName,
                failureReason = "ACCOUNT_INACTIVE",
            )
            throw AuthenticationException(
                ErrorCode.AUTH_ACCOUNT_INACTIVE,
                "Akun pengguna dinonaktifkan. Hubungi Administrator.",
            )
        }

        if (user.lockedUntil != null && user.lockedUntil.isAfter(now)) {
            tokenRepo.recordLoginHistory(
                userId = user.id,
                username = user.username,
                eventType = "LOGIN",
                success = false,
                ipAddress = ctx.ipAddress,
                deviceFingerprint = req.deviceFingerprint,
                deviceName = req.deviceName,
                failureReason = "ACCOUNT_LOCKED",
            )
            throw AuthenticationException(
                ErrorCode.AUTH_ACCOUNT_LOCKED,
                "Akun terkunci sementara hingga ${user.lockedUntil} karena kegagalan login berulang.",
            )
        }

        if (!passwordHasher.verify(user.passwordHash, req.password)) {
            val maxAttempts = systemRepo.getConfig("max_failed_login_attempts")?.toIntOrNull() ?: 5
            val lockoutMinutes = systemRepo.getConfig("lockout_minutes")?.toLongOrNull() ?: 15L
            val nextAttempts = user.failedLoginAttempts + 1
            val lockUntil = if (nextAttempts >= maxAttempts) now.plusMinutes(lockoutMinutes) else null

            tx.inTransaction {
                userRepo.recordLoginFailure(user.id, nextAttempts, lockUntil)
                tokenRepo.recordLoginHistory(
                    userId = user.id,
                    username = user.username,
                    eventType = "LOGIN",
                    success = false,
                    ipAddress = ctx.ipAddress,
                    deviceFingerprint = req.deviceFingerprint,
                    deviceName = req.deviceName,
                    failureReason = if (lockUntil != null) "LOCKED_AFTER_MAX_ATTEMPTS" else "INVALID_PASSWORD",
                )
            }
            if (lockUntil != null) {
                throw AuthenticationException(
                    ErrorCode.AUTH_ACCOUNT_LOCKED,
                    "Akun terkunci selama $lockoutMinutes menit karena $maxAttempts kali kegagalan login.",
                )
            }
            throw AuthenticationException(
                ErrorCode.AUTH_INVALID_CREDENTIALS,
                "Username atau password tidak valid.",
            )
        }

        return tx.inTransaction {
            userRepo.recordLoginSuccess(user.id, now)
            val familyId = UUID.randomUUID()
            val response = issueSessionTokens(
                user = user,
                familyId = familyId,
                ipAddress = ctx.ipAddress,
                deviceFingerprint = req.deviceFingerprint,
                now = now,
            )
            tokenRepo.recordLoginHistory(
                userId = user.id,
                username = user.username,
                eventType = "LOGIN",
                success = true,
                ipAddress = ctx.ipAddress,
                deviceFingerprint = req.deviceFingerprint,
                deviceName = req.deviceName,
                failureReason = null,
            )
            auditRepo.append(
                AuditLogRecord(
                    id = UUID.randomUUID(),
                    occurredAt = now,
                    userId = user.id,
                    username = user.username,
                    ipAddress = ctx.ipAddress,
                    sessionId = familyId.toString(),
                    module = "AUTH",
                    action = "LOGIN",
                    documentId = user.id.toString(),
                    beforeValue = null,
                    afterValue = kotlinx.serialization.json.Json.encodeToString(
                        kotlinx.serialization.serializer<Map<String, String?>>(),
                        mapOf("deviceName" to req.deviceName),
                    ),
                    result = "SUCCESS",
                ),
            )
            response
        }
    }

    /**
     * Rotasi refresh token dengan deteksi reuse:
     * Jika refresh token yang sudah dicabut/dirotasi dipakai lagi, SELURUH family token langsung dicabut.
     */
    fun refresh(req: RefreshTokenRequest, ctx: RequestContext): LoginResponse {
        if (req.refreshToken.isBlank()) {
            throw ValidationException("Refresh token wajib diisi.", listOf(FieldError("refreshToken", "Kosong")))
        }
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val tokenHash = jwtService.hashRefreshToken(req.refreshToken)

        val stored = tokenRepo.findRefreshTokenByHash(tokenHash)
            ?: throw AuthenticationException(ErrorCode.AUTH_TOKEN_INVALID, "Refresh token tidak dikenal.")

        if (stored.revokedAt != null) {
            // Reuse attack detected! Revoke entire token family immediately.
            tx.inTransaction {
                tokenRepo.revokeFamily(stored.familyId, now)
                auditRepo.append(
                    AuditLogRecord(
                        id = UUID.randomUUID(),
                        occurredAt = now,
                        userId = stored.userId,
                        username = null,
                        ipAddress = ctx.ipAddress,
                        sessionId = stored.familyId.toString(),
                        module = "AUTH",
                        action = "REFRESH_TOKEN_REUSE_DETECTED",
                        documentId = stored.familyId.toString(),
                        beforeValue = null,
                        afterValue = """{"revokedFamilyId":"${stored.familyId}"}""",
                        result = "BLOCKED",
                    ),
                )
            }
            throw AuthenticationException(
                ErrorCode.AUTH_TOKEN_REUSE_DETECTED,
                "Pemakaian ulang refresh token terdeteksi. Seluruh sesi telah dicabut demi keamanan.",
            )
        }

        if (stored.expiresAt.isBefore(now)) {
            tx.inTransaction { tokenRepo.revokeToken(stored.id, now) }
            throw AuthenticationException(ErrorCode.AUTH_TOKEN_EXPIRED, "Refresh token telah kedaluwarsa.")
        }

        val user = userRepo.findById(stored.userId)
            ?: throw AuthenticationException(ErrorCode.AUTH_TOKEN_INVALID, "Pengguna tidak ditemukan.")
        if (!user.isActive) {
            tx.inTransaction { tokenRepo.revokeFamily(stored.familyId, now) }
            throw AuthenticationException(ErrorCode.AUTH_ACCOUNT_INACTIVE, "Akun pengguna tidak aktif.")
        }

        return tx.inTransaction {
            val newRefreshId = UUID.randomUUID()
            val response = issueSessionTokens(
                user = user,
                familyId = stored.familyId,
                ipAddress = ctx.ipAddress,
                deviceFingerprint = stored.deviceFingerprint,
                now = now,
                explicitRefreshTokenId = newRefreshId,
            )
            tokenRepo.markTokenRotated(stored.id, newRefreshId, now)
            response
        }
    }

    fun logout(req: LogoutRequest, ctx: RequestContext) {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val principal = ctx.principal
        tx.inTransaction {
            var revokedAny = false
            val rawRefreshToken = req.refreshToken
            if (!rawRefreshToken.isNullOrBlank()) {
                val hash = jwtService.hashRefreshToken(rawRefreshToken)
                val stored = tokenRepo.findRefreshTokenByHash(hash)
                if (stored != null) {
                    tokenRepo.revokeFamily(stored.familyId, now)
                    revokedAny = true
                }
            }
            if (!revokedAny && principal != null) {
                runCatching { UUID.fromString(principal.sessionId) }.getOrNull()?.let { sid ->
                    tokenRepo.revokeFamily(sid, now)
                }
            }
            if (principal != null) {
                tokenRepo.recordLoginHistory(
                    userId = principal.userId,
                    username = principal.username,
                    eventType = "LOGOUT",
                    success = true,
                    ipAddress = ctx.ipAddress,
                    deviceFingerprint = null,
                    deviceName = null,
                    failureReason = null,
                )
                auditRepo.append(
                    AuditLogRecord(
                        id = UUID.randomUUID(),
                        occurredAt = now,
                        userId = principal.userId,
                        username = principal.username,
                        ipAddress = ctx.ipAddress,
                        sessionId = principal.sessionId,
                        module = "AUTH",
                        action = "LOGOUT",
                        documentId = principal.userId.toString(),
                        beforeValue = null,
                        afterValue = null,
                        result = "SUCCESS",
                    ),
                )
            }
        }
    }

    fun getCurrentProfile(principal: AuthPrincipal): UserProfileDto {
        val user = userRepo.findById(principal.userId)
            ?: throw AuthenticationException(ErrorCode.AUTH_TOKEN_INVALID, "Pengguna tidak ditemukan.")
        return buildUserProfile(user)
    }

    private fun issueSessionTokens(
        user: UserEntity,
        familyId: UUID,
        ipAddress: String?,
        deviceFingerprint: String?,
        now: OffsetDateTime,
        explicitRefreshTokenId: UUID = UUID.randomUUID(),
    ): LoginResponse {
        val profile = buildUserProfile(user)
        val principal = AuthPrincipal(
            userId = user.id,
            username = user.username,
            isSuperAdmin = user.isSuperAdmin,
            roles = profile.roles.toSet(),
            permissions = profile.permissions.toSet(),
            branchIds = profile.branches.map { UUID.fromString(it.id) }.toSet(),
            sessionId = familyId.toString(),
        )
        val accessToken = jwtService.issueAccessToken(principal)
        val rawRefresh = jwtService.generateOpaqueRefreshToken()
        val refreshHash = jwtService.hashRefreshToken(rawRefresh)

        tokenRepo.saveRefreshToken(
            RefreshTokenEntity(
                id = explicitRefreshTokenId,
                userId = user.id,
                familyId = familyId,
                tokenHash = refreshHash,
                issuedAt = now,
                expiresAt = now.plusDays(config.refreshTokenTtlDays),
                revokedAt = null,
                replacedById = null,
                ipAddress = ipAddress,
                deviceFingerprint = deviceFingerprint,
            ),
        )

        return LoginResponse(
            accessToken = accessToken,
            refreshToken = rawRefresh,
            expiresInSeconds = config.accessTokenTtlSeconds,
            user = profile,
        )
    }

    private fun buildUserProfile(user: UserEntity): UserProfileDto {
        val roles = userRepo.findRoleCodes(user.id)
        val permissions = userRepo.findPermissionCodes(user.id)
        val branches = if (user.isSuperAdmin) {
            branchRepo.findAll(null, null, 1, 200, "code:asc").items
        } else {
            val ids = userRepo.findBranchIds(user.id).toSet()
            branchRepo.findByIds(ids)
        }
        val defaultBranchId = userRepo.findDefaultBranchId(user.id)?.toString() ?: branches.firstOrNull()?.id?.toString()
        return UserProfileDto(
            id = user.id.toString(),
            username = user.username,
            fullName = user.fullName,
            email = user.email,
            isSuperAdmin = user.isSuperAdmin,
            roles = roles,
            permissions = permissions,
            branches = branches.map {
                BranchSummaryDto(
                    id = it.id.toString(),
                    code = it.code,
                    name = it.name,
                    isHeadOffice = it.isHeadOffice,
                )
            },
            defaultBranchId = defaultBranchId,
        )
    }
}
