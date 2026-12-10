package id.nerp.server.presentation

import id.nerp.server.application.BackupRestoreService
import id.nerp.server.domain.RequestContext
import id.nerp.server.infrastructure.bootstrap.SeedBootstrap
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.infrastructure.persistence.DatabaseFactory
import id.nerp.server.infrastructure.persistence.JooqAuditLogRepository
import id.nerp.server.infrastructure.persistence.JooqBranchRepository
import id.nerp.server.infrastructure.persistence.JooqRoleRepository
import id.nerp.server.infrastructure.persistence.JooqSystemRepository
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.server.infrastructure.persistence.JooqUserRepository
import id.nerp.server.infrastructure.security.Argon2idPasswordHasher
import id.nerp.shared.dto.CreateBackupRequest
import io.github.oshai.kotlinlogging.KotlinLogging
import io.ktor.server.engine.embeddedServer
import io.ktor.server.netty.Netty
import java.util.UUID

private val logger = KotlinLogging.logger {}

fun main(args: Array<String>) {
    val config = ServerConfig.fromEnv()
    val runMode = when {
        "--migrate-only" in args -> "migrate"
        "--backup-now" in args -> "backup"
        else -> System.getenv("NERP_RUN_MODE")?.trim()?.lowercase().orEmpty().ifEmpty { "server" }
    }

    when (runMode) {
        "migrate" -> runMigrateOnly(config)
        "backup" -> runBackupNow(config)
        else -> {
            logger.info { "Memulai NERP Backend API Server v${config.serverVersion} pada ${config.host}:${config.port}" }
            logger.info { "Sumber License Public Key (Ed25519): ${config.licensePublicKeySource}" }
            logger.info { "Trust Proxy Headers (Traefik/Reverse Proxy): ${config.trustProxyHeaders}" }
            embeddedServer(Netty, host = config.host, port = config.port) {
                nerpModule(config)
            }.start(wait = true)
        }
    }
}

private fun runMigrateOnly(config: ServerConfig) {
    logger.info { "[NERP Migrator] Menjalankan migrasi skema Flyway & seed bootstrap..." }
    DatabaseFactory.createDataSource(config).use { ds ->
        DatabaseFactory.migrate(ds)
        val tx = JooqTransactionManager(ds)
        SeedBootstrap(
            config = config,
            tx = tx,
            branchRepo = JooqBranchRepository(tx),
            userRepo = JooqUserRepository(tx),
            roleRepo = JooqRoleRepository(tx),
            auditRepo = JooqAuditLogRepository(tx),
            passwordHasher = Argon2idPasswordHasher(),
        ).ensureInitialAdmin()
    }
    logger.info { "[NERP Migrator] Selesai tanpa galat." }
}

private fun runBackupNow(config: ServerConfig) {
    logger.info { "[NERP Backup CLI] Menjalankan backup terenkripsi AES-256-GCM terjadwal..." }
    DatabaseFactory.createDataSource(config).use { ds ->
        DatabaseFactory.migrate(ds)
        val tx = JooqTransactionManager(ds)
        val backupService = BackupRestoreService(
            config = config,
            dataSource = ds,
            tx = tx,
            systemRepo = JooqSystemRepository(tx),
            auditRepo = JooqAuditLogRepository(tx),
        )
        val result = backupService.createBackup(
            req = CreateBackupRequest(
                triggerType = "SCHEDULED",
                notes = "Automated Docker Backup Cron (--backup-now)",
            ),
            ctx = RequestContext(
                principal = null,
                ipAddress = "127.0.0.1",
                requestId = "cli-backup-${UUID.randomUUID()}",
            ),
        )
        logger.info {
            "[NERP Backup CLI] Backup sukses: code=${result.backupCode}, file=${result.fileName}, " +
                "bytes=${result.fileSizeBytes}, sha256=${result.sha256Checksum}"
        }
    }
}

