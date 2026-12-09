package id.nerp.server.infrastructure.bootstrap

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.BranchEntity
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.RoleRepository
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.UserEntity
import id.nerp.server.domain.UserRepository
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.infrastructure.security.PasswordHasher
import io.github.oshai.kotlinlogging.KotlinLogging
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

private val logger = KotlinLogging.logger {}

/**
 * Inisialisasi awal Kantor Pusat (HO) dan akun SuperAdmin jika database benar-benar baru (0 user).
 * Idempotent: tidak melakukan apa pun jika sistem sudah memiliki pengguna.
 */
class SeedBootstrap(
    private val config: ServerConfig,
    private val tx: TransactionManager,
    private val branchRepo: BranchRepository,
    private val userRepo: UserRepository,
    private val roleRepo: RoleRepository,
    private val auditRepo: AuditLogRepository,
    private val passwordHasher: PasswordHasher,
) {
    fun ensureInitialAdmin() {
        tx.inTransaction {
            if (userRepo.countAll() > 0L) return@inTransaction

            val headOffice = branchRepo.findByCode("HO") ?: branchRepo.create(
                BranchEntity(
                    id = UUID.randomUUID(),
                    code = "HO",
                    name = "Kantor Pusat NAGA",
                    address = "Head Office",
                    phone = null,
                    isHeadOffice = true,
                    isActive = true,
                    version = 0L,
                ),
                actorId = null,
            )

            val superAdminRole = roleRepo.findByCodes(listOf("SUPER_ADMIN")).firstOrNull()
                ?: error("Role sistem SUPER_ADMIN tidak ditemukan. Pastikan migrasi V001 telah berjalan.")

            val adminId = UUID.randomUUID()
            val admin = UserEntity(
                id = adminId,
                username = "admin",
                fullName = "Super Administrator",
                email = "admin@nerp.local",
                passwordHash = passwordHasher.hash(config.seedAdminPassword),
                isActive = true,
                isSuperAdmin = true,
                failedLoginAttempts = 0,
                lockedUntil = null,
                version = 0L,
            )
            userRepo.create(
                entity = admin,
                roleIds = listOf(superAdminRole.id),
                branchIds = listOf(headOffice.id),
                defaultBranchId = headOffice.id,
                actorId = null,
            )

            auditRepo.append(
                AuditLogRecord(
                    id = UUID.randomUUID(),
                    occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                    userId = adminId,
                    username = "SYSTEM_BOOTSTRAP",
                    ipAddress = "127.0.0.1",
                    sessionId = "bootstrap",
                    module = "SYSTEM",
                    action = "BOOTSTRAP_ADMIN",
                    documentId = adminId.toString(),
                    beforeValue = null,
                    afterValue = """{"username":"admin","branchCode":"HO"}""",
                    result = "SUCCESS",
                ),
            )
            logger.info { "Bootstrap awal selesai: cabang HO dan SuperAdmin 'admin' dibuat." }
        }
    }
}
