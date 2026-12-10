package id.nerp.server.infrastructure.config

import id.nerp.license.LicenseCrypto
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.shouldBe
import io.kotest.matchers.string.shouldContain
import java.io.File
import java.nio.file.Files

class ServerConfigTest : FunSpec({

    test("ServerConfig otomatis membaca client-server.env dan memprioritaskan ENV > .env > client-server.env") {
        val tempDir = Files.createTempDirectory("nerp-server-config-test").toFile()
        try {
            val kpClient = LicenseCrypto.generateKeyPair()
            val kpDotEnv = LicenseCrypto.generateKeyPair()
            val kpOsEnv = LicenseCrypto.generateKeyPair()

            // 1. Hanya menaruh file client-server.env (unduhan 1-klik dari License Generator)
            val clientEnv = File(tempDir, "client-server.env")
            clientEnv.writeText(
                """
                # File unduhan dari NERP License Generator
                NERP_LICENSE_PUBLIC_KEY=${kpClient.publicKeyBase64}
                """.trimIndent() + "\n",
            )

            // OS env kosong (termasuk nilai string kosong seperti dari Docker Compose `${NERP_LICENSE_PUBLIC_KEY:-}`)
            val fromClientEnv = ServerConfig.fromEnv(mapOf("NERP_LICENSE_PUBLIC_KEY" to "   "), baseDir = tempDir)
            fromClientEnv.licensePublicKeyBase64 shouldBe kpClient.publicKeyBase64
            fromClientEnv.licensePublicKeySource shouldContain "client-server.env"

            // 2. File .env meng-override client-server.env
            val dotEnv = File(tempDir, ".env")
            dotEnv.writeText("NERP_LICENSE_PUBLIC_KEY=\"${kpDotEnv.publicKeyBase64}\"\nNERP_SERVER_PORT=9090\n")
            val fromDotEnv = ServerConfig.fromEnv(emptyMap(), baseDir = tempDir)
            fromDotEnv.licensePublicKeyBase64 shouldBe kpDotEnv.publicKeyBase64
            fromDotEnv.port shouldBe 9090
            fromDotEnv.licensePublicKeySource shouldContain ".env"

            // 3. OS ENV meng-override seluruh file
            val fromOsEnv = ServerConfig.fromEnv(
                mapOf("NERP_LICENSE_PUBLIC_KEY" to kpOsEnv.publicKeyBase64),
                baseDir = tempDir,
            )
            fromOsEnv.licensePublicKeyBase64 shouldBe kpOsEnv.publicKeyBase64
            fromOsEnv.licensePublicKeySource shouldBe "ENV (NERP_LICENSE_PUBLIC_KEY)"
        } finally {
            tempDir.deleteRecursively()
        }
    }

    test("ServerConfig mendukung Docker Secrets berbasis file (*_FILE) dan NERP_TRUST_PROXY_HEADERS") {
        val tempDir = Files.createTempDirectory("nerp-docker-secrets-test").toFile()
        try {
            val secretsDir = File(tempDir, "secrets").apply { mkdirs() }
            val dbPassFile = File(secretsDir, "db_password.txt").apply { writeText("SuperSecretDbPass!2026\n") }
            val jwtFile = File(secretsDir, "jwt_secret.txt").apply { writeText("ultra-strong-jwt-signing-secret-min-32-chars-2026\n") }
            val backupKeyFile = File(secretsDir, "backup_key.txt").apply { writeText("aes256-master-backup-key-from-docker-secret!\n") }

            val cfg = ServerConfig.fromEnv(
                env = mapOf(
                    "NERP_DB_PASSWORD" to "",
                    "NERP_DB_PASSWORD_FILE" to dbPassFile.absolutePath,
                    "NERP_JWT_SECRET_FILE" to jwtFile.absolutePath,
                    "NERP_BACKUP_MASTER_KEY_FILE" to backupKeyFile.absolutePath,
                    "NERP_TRUST_PROXY_HEADERS" to "true",
                ),
                baseDir = tempDir,
            )

            cfg.dbPassword shouldBe "SuperSecretDbPass!2026"
            cfg.jwtSecret shouldBe "ultra-strong-jwt-signing-secret-min-32-chars-2026"
            cfg.backupMasterKey shouldBe "aes256-master-backup-key-from-docker-secret!"
            cfg.trustProxyHeaders shouldBe true
        } finally {
            tempDir.deleteRecursively()
        }
    }
})

