package id.nerp.server.infrastructure.config

import id.nerp.license.LicenseCrypto

data class ServerConfig(
    val host: String,
    val port: Int,
    val dbUrl: String,
    val dbUser: String,
    val dbPassword: String,
    val dbPoolSize: Int,
    val jwtSecret: String,
    val jwtIssuer: String,
    val jwtAudience: String,
    val accessTokenTtlSeconds: Long,
    val refreshTokenTtlDays: Long,
    val licensePublicKeyBase64: String,
    val seedAdminPassword: String,
    val serverVersion: String = "1.0.0",
    val apiVersion: String = "v1",
    val loginRateLimitPerMinute: Int = 30,
    val backupMasterKey: String = "dev-only-change-in-production-nerp-aes256-backup-master-key!",
    val backupStorageDir: String = System.getProperty("java.io.tmpdir") + "/nerp-backups",
) {
    companion object {
        fun fromEnv(env: Map<String, String> = System.getenv()): ServerConfig {
            val defaultKeyPair by lazy { LicenseCrypto.generateKeyPair() }
            return ServerConfig(
                host = env["NERP_SERVER_HOST"] ?: "0.0.0.0",
                port = env["NERP_SERVER_PORT"]?.toIntOrNull() ?: 8080,
                dbUrl = env["NERP_DB_URL"] ?: "jdbc:postgresql://localhost:5432/nerp",
                dbUser = env["NERP_DB_USER"] ?: "nerp_app",
                dbPassword = env["NERP_DB_PASSWORD"] ?: "nerp_dev_password",
                dbPoolSize = env["NERP_DB_POOL_SIZE"]?.toIntOrNull() ?: 16,
                jwtSecret = env["NERP_JWT_SECRET"]
                    ?: "dev-only-change-in-production-nerp-jwt-secret-key-min-32-bytes!",
                jwtIssuer = env["NERP_JWT_ISSUER"] ?: "nerp-server",
                jwtAudience = env["NERP_JWT_AUDIENCE"] ?: "nerp-desktop",
                accessTokenTtlSeconds = env["NERP_ACCESS_TTL_SEC"]?.toLongOrNull() ?: 900L,
                refreshTokenTtlDays = env["NERP_REFRESH_TTL_DAYS"]?.toLongOrNull() ?: 14L,
                licensePublicKeyBase64 = env["NERP_LICENSE_PUBLIC_KEY"] ?: defaultKeyPair.publicKeyBase64,
                seedAdminPassword = env["NERP_SEED_ADMIN_PASSWORD"] ?: "AdminNerp#2026",
                loginRateLimitPerMinute = env["NERP_LOGIN_RATE_LIMIT"]?.toIntOrNull() ?: 30,
                backupMasterKey = env["NERP_BACKUP_MASTER_KEY"]
                    ?: "dev-only-change-in-production-nerp-aes256-backup-master-key!",
                backupStorageDir = env["NERP_BACKUP_DIR"]
                    ?: (System.getProperty("java.io.tmpdir") + "/nerp-backups"),
            )
        }
    }
}
