package id.nerp.server.infrastructure.config

import id.nerp.license.LicenseCrypto
import java.io.File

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
    val licensePublicKeySource: String = "custom",
    val trustProxyHeaders: Boolean = false,
) {
    companion object {
        fun fromEnv(
            env: Map<String, String> = System.getenv(),
            baseDir: File = File("."),
        ): ServerConfig {
            val fileCandidates = listOfNotNull(
                File(baseDir, ".env"),
                File(baseDir, "client-server.env"),
                File(baseDir, "vendor-keys/client-server.env"),
                baseDir.canonicalFile.parentFile?.let { File(it, ".env") },
                baseDir.canonicalFile.parentFile?.let { File(it, "client-server.env") },
            ).distinctBy { it.canonicalPath }

            val mergedFromFiles = linkedMapOf<String, String>()
            val keySources = linkedMapOf<String, String>()
            for (file in fileCandidates) {
                if (file.isFile) {
                    for ((k, v) in parseEnvFile(file)) {
                        if (v.isNotBlank() && k !in mergedFromFiles) {
                            mergedFromFiles[k] = v
                            keySources[k] = file.path
                        }
                    }
                }
            }

            fun readSecretFile(pathRaw: String?): String? {
                val p = pathRaw?.trim()?.takeIf { it.isNotEmpty() } ?: return null
                val f = File(p).let { if (it.isAbsolute) it else File(baseDir, p) }
                if (!f.isFile) return null
                return runCatching { f.readText(Charsets.UTF_8).trim() }.getOrNull()?.takeIf { it.isNotEmpty() }
            }

            fun get(key: String): String? =
                env[key]?.trim()?.takeIf { it.isNotEmpty() }
                    ?: readSecretFile(env["${key}_FILE"])
                    ?: mergedFromFiles[key]
                    ?: readSecretFile(mergedFromFiles["${key}_FILE"])

            val defaultKeyPair by lazy { LicenseCrypto.generateKeyPair() }
            val envPub = env["NERP_LICENSE_PUBLIC_KEY"]?.trim()?.takeIf { it.isNotEmpty() }
            val envFilePubPath = env["NERP_LICENSE_PUBLIC_KEY_FILE"]?.trim()?.takeIf { it.isNotEmpty() }
            val envFilePub = readSecretFile(envFilePubPath)
            val filePub = mergedFromFiles["NERP_LICENSE_PUBLIC_KEY"]
            val dotenvFilePubPath = mergedFromFiles["NERP_LICENSE_PUBLIC_KEY_FILE"]
            val dotenvFilePub = readSecretFile(dotenvFilePubPath)
            val (licensePub, licensePubSource) = when {
                envPub != null -> envPub to "ENV (NERP_LICENSE_PUBLIC_KEY)"
                envFilePub != null -> envFilePub to "SECRET_FILE ($envFilePubPath)"
                filePub != null -> filePub to (keySources["NERP_LICENSE_PUBLIC_KEY"] ?: "env-file")
                dotenvFilePub != null -> dotenvFilePub to "SECRET_FILE ($dotenvFilePubPath)"
                else -> defaultKeyPair.publicKeyBase64 to "EPHEMERAL_DEV_KEY (belum terhubung ke License Generator)"
            }

            return ServerConfig(
                host = get("NERP_SERVER_HOST") ?: "0.0.0.0",
                port = get("NERP_SERVER_PORT")?.toIntOrNull() ?: 8080,
                dbUrl = get("NERP_DB_URL") ?: "jdbc:postgresql://localhost:5432/nerp",
                dbUser = get("NERP_DB_USER") ?: "nerp_app",
                dbPassword = get("NERP_DB_PASSWORD") ?: "nerp_dev_password",
                dbPoolSize = get("NERP_DB_POOL_SIZE")?.toIntOrNull() ?: 16,
                jwtSecret = get("NERP_JWT_SECRET")
                    ?: "dev-only-change-in-production-nerp-jwt-secret-key-min-32-bytes!",
                jwtIssuer = get("NERP_JWT_ISSUER") ?: "nerp-server",
                jwtAudience = get("NERP_JWT_AUDIENCE") ?: "nerp-desktop",
                accessTokenTtlSeconds = get("NERP_ACCESS_TTL_SEC")?.toLongOrNull() ?: 900L,
                refreshTokenTtlDays = get("NERP_REFRESH_TTL_DAYS")?.toLongOrNull() ?: 14L,
                licensePublicKeyBase64 = licensePub,
                seedAdminPassword = get("NERP_SEED_ADMIN_PASSWORD") ?: "AdminNerp#2026",
                loginRateLimitPerMinute = get("NERP_LOGIN_RATE_LIMIT")?.toIntOrNull() ?: 30,
                backupMasterKey = get("NERP_BACKUP_MASTER_KEY")
                    ?: "dev-only-change-in-production-nerp-aes256-backup-master-key!",
                backupStorageDir = get("NERP_BACKUP_DIR")
                    ?: (System.getProperty("java.io.tmpdir") + "/nerp-backups"),
                licensePublicKeySource = licensePubSource,
                trustProxyHeaders = get("NERP_TRUST_PROXY_HEADERS")?.equals("true", ignoreCase = true) == true,
            )
        }

        internal fun parseEnvFile(file: File): Map<String, String> {
            val map = linkedMapOf<String, String>()
            file.readLines().forEach { raw ->
                val line = raw.trim()
                if (line.isEmpty() || line.startsWith("#")) return@forEach
                val eq = line.indexOf('=')
                if (eq <= 0) return@forEach
                val key = line.substring(0, eq).trim().removePrefix("export ").trim()
                val rawVal = line.substring(eq + 1).trim()
                val unquoted = if (
                    (rawVal.startsWith("\"") && rawVal.endsWith("\"") && rawVal.length >= 2) ||
                    (rawVal.startsWith("'") && rawVal.endsWith("'") && rawVal.length >= 2)
                ) rawVal.substring(1, rawVal.length - 1) else rawVal
                if (key.isNotEmpty() && unquoted.isNotEmpty()) {
                    map[key] = unquoted
                }
            }
            return map
        }
    }
}
