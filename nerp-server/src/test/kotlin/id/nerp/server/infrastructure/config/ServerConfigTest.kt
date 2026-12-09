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
})
