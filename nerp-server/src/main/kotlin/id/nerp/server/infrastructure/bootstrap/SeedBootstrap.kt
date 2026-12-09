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
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.server.infrastructure.security.PasswordHasher
import io.github.oshai.kotlinlogging.KotlinLogging
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

private val logger = KotlinLogging.logger {}

/**
 * Inisialisasi awal Kantor Pusat (HO), akun SuperAdmin, dan master operasional bawaan
 * (gudang utama, kas/bank utama, divisi/departemen default) secara idempoten.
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

            if (userRepo.countAll() == 0L) {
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

            ensureHeadOfficeOperationalDefaults(headOffice.id)
        }
    }

    private fun ensureHeadOfficeOperationalDefaults(hoBranchId: UUID) {
        val jooq = tx as? JooqTransactionManager ?: return
        val dsl = jooq.dsl()

        // 1. Default Division & Department (idempoten, aman untuk DB baru maupun lama)
        val divId = UUID.fromString("00000000-0000-4000-d100-000000000001")
        dsl.execute(
            """
            INSERT INTO divisions (id, code, name, is_active)
            VALUES (?, 'DIV-GEN', 'Divisi Operasional Umum', TRUE)
            ON CONFLICT (code) DO NOTHING
            """.trimIndent(),
            divId,
        )
        val actualDivId = dsl.fetchOne("SELECT id FROM divisions WHERE code = 'DIV-GEN'")
            ?.get("id", UUID::class.java) ?: divId

        dsl.execute(
            """
            INSERT INTO departments (id, branch_id, division_id, code, name, is_active)
            VALUES (?, ?, ?, 'DEPT-GEN', 'Departemen Operasional Umum', TRUE)
            ON CONFLICT (branch_id, code) DO NOTHING
            """.trimIndent(),
            UUID.fromString("00000000-0000-4000-d200-000000000001"),
            hoBranchId,
            actualDivId,
        )

        // 2. Default Main Warehouse untuk HO jika HO belum memiliki gudang sama sekali
        val existingWhCount = dsl.fetchOne(
            "SELECT COUNT(*) AS c FROM warehouses WHERE branch_id = ? AND deleted_at IS NULL",
            hoBranchId,
        )?.get("c", Int::class.java) ?: 0
        if (existingWhCount == 0) {
            dsl.execute(
                """
                INSERT INTO warehouses (id, branch_id, code, name, warehouse_type, address, is_active)
                VALUES (?, ?, 'WH-MAIN', 'Gudang Utama HO', 'MAIN', 'Kantor Pusat', TRUE)
                ON CONFLICT (branch_id, code) DO NOTHING
                """.trimIndent(),
                UUID.fromString("00000000-0000-4000-d300-000000000001"),
                hoBranchId,
            )
        }

        // 3. Default Cash & Bank Accounts untuk HO jika belum ada akun kas/bank sama sekali
        val existingCashCount = dsl.fetchOne("SELECT COUNT(*) AS c FROM cash_bank_accounts")?.get("c", Int::class.java) ?: 0
        if (existingCashCount == 0) {
            val cashCoaId = dsl.fetchOne("SELECT id FROM chart_of_accounts WHERE code = '1-1100' AND deleted_at IS NULL")
                ?.get("id", UUID::class.java)
            val bankCoaId = dsl.fetchOne("SELECT id FROM chart_of_accounts WHERE code = '1-1200' AND deleted_at IS NULL")
                ?.get("id", UUID::class.java)
            if (cashCoaId != null) {
                dsl.execute(
                    """
                    INSERT INTO cash_bank_accounts (id, branch_id, code, name, account_type, coa_id, opening_balance, is_active)
                    VALUES (?, ?, 'CASH-MAIN', 'Kas Operasional HO', 'CASH', ?, 0, TRUE)
                    ON CONFLICT (code) DO NOTHING
                    """.trimIndent(),
                    UUID.fromString("00000000-0000-4000-d400-000000000001"),
                    hoBranchId,
                    cashCoaId,
                )
            }
            if (bankCoaId != null) {
                dsl.execute(
                    """
                    INSERT INTO cash_bank_accounts (id, branch_id, code, name, account_type, bank_name, coa_id, opening_balance, is_active)
                    VALUES (?, ?, 'BANK-MAIN', 'Bank Operasional HO', 'BANK', 'Bank Operasional', ?, 0, TRUE)
                    ON CONFLICT (code) DO NOTHING
                    """.trimIndent(),
                    UUID.fromString("00000000-0000-4000-d400-000000000002"),
                    hoBranchId,
                    bankCoaId,
                )
            }
        }
    }
}
