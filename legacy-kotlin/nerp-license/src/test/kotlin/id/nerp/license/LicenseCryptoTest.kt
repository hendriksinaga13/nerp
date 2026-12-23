package id.nerp.license

import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.shouldBe
import io.kotest.matchers.string.shouldHaveLength
import io.kotest.matchers.types.shouldBeInstanceOf
import kotlinx.datetime.Clock
import kotlinx.datetime.Instant

class LicenseCryptoTest : FunSpec({

    val fixedClock = object : Clock {
        override fun now(): Instant = Instant.fromEpochSeconds(1_800_000_000L)
    }

    test("Ed25519 menandatangani dan memverifikasi lisensi valid") {
        val keys = LicenseCrypto.generateKeyPair()
        val fp = HardwareFingerprintProvider.currentFingerprint()
        fp shouldHaveLength 64

        val payload = LicensePayload(
            licenseId = "LIC-NAGA-001",
            companyName = "PT Naga Distribusi Nusantara",
            maxBranches = 10,
            maxUsers = 150,
            issuedAtEpochSec = 1_790_000_000L,
            expiresAtEpochSec = 1_850_000_000L,
            hardwareFingerprint = fp,
        )

        val token = LicenseCrypto.sign(payload, keys.privateKeyBase64)
        val result = LicenseCrypto.verify(token, keys.publicKeyBase64, fp, clock = fixedClock)

        result.shouldBeInstanceOf<LicenseVerificationResult.Valid>()
        result.payload shouldBe payload
    }

    test("Verifikasi menolak lisensi yang dimodifikasi, kedaluwarsa, dicabut, atau beda perangkat") {
        val keys = LicenseCrypto.generateKeyPair()
        val payload = LicensePayload(
            licenseId = "LIC-NAGA-002",
            companyName = "PT Naga",
            maxBranches = 3,
            maxUsers = 25,
            issuedAtEpochSec = 1_700_000_000L,
            expiresAtEpochSec = 1_850_000_000L,
            hardwareFingerprint = "hw-device-A",
        )
        val token = LicenseCrypto.sign(payload, keys.privateKeyBase64)

        // Tampered token
        val tampered = token.dropLast(2) + "XX"
        LicenseCrypto.verify(tampered, keys.publicKeyBase64, "hw-device-A", clock = fixedClock)
            .shouldBeInstanceOf<LicenseVerificationResult.Invalid>()

        // Revoked
        LicenseCrypto.verify(token, keys.publicKeyBase64, "hw-device-A", revokedLicenseIds = setOf("LIC-NAGA-002"), clock = fixedClock)
            .shouldBeInstanceOf<LicenseVerificationResult.Invalid>()

        // Wrong device
        LicenseCrypto.verify(token, keys.publicKeyBase64, "hw-device-B", clock = fixedClock)
            .shouldBeInstanceOf<LicenseVerificationResult.Invalid>()

        // Missing hardware fingerprint on hardware-bound license must NEVER bypass check
        LicenseCrypto.verify(token, keys.publicKeyBase64, null, clock = fixedClock)
            .shouldBeInstanceOf<LicenseVerificationResult.Invalid>()

        // Expired
        val expiredClock = object : Clock {
            override fun now(): Instant = Instant.fromEpochSeconds(1_900_000_000L)
        }
        LicenseCrypto.verify(token, keys.publicKeyBase64, "hw-device-A", clock = expiredClock)
            .shouldBeInstanceOf<LicenseVerificationResult.Invalid>()
    }

    test("Developer License CLI menjalankan keygen, issue, verify, penolakan tamper, & fingerprint secara end-to-end") {
        val tempDir = java.nio.file.Files.createTempDirectory("nerp-lic-cli-test").toFile()
        try {
            val keygen = LicenseCli.execute(arrayOf("keygen", "--out-dir", tempDir.absolutePath), fixedClock)
            keygen.exitCode shouldBe 0
            val privFile = java.io.File(tempDir, "vendor_private.key")
            val pubFile = java.io.File(tempDir, "vendor_public.key")
            privFile.exists() shouldBe true
            pubFile.exists() shouldBe true

            val tokenFile = java.io.File(tempDir, "client.lic")
            val issued = LicenseCli.execute(
                arrayOf(
                    "issue",
                    "--company", "PT Maju Distribusi",
                    "--branches", "5",
                    "--users", "40",
                    "--days", "365",
                    "--id", "LIC-CLI-001",
                    "--key-file", privFile.absolutePath,
                    "--out", tokenFile.absolutePath,
                ),
                fixedClock,
            )
            issued.exitCode shouldBe 0
            val token = issued.generatedToken!!
            tokenFile.readText().trim() shouldBe token

            val verified = LicenseCli.execute(
                arrayOf("verify", "--token-file", tokenFile.absolutePath, "--pub-file", pubFile.absolutePath),
                fixedClock,
            )
            verified.exitCode shouldBe 0
            verified.output.contains("STATUS: VALID") shouldBe true
            verified.output.contains("PT Maju Distribusi") shouldBe true

            val tampered = LicenseCli.execute(
                arrayOf("verify", "--token", token.dropLast(3) + "ZZZ", "--pub", keygen.publicKeyBase64!!),
                fixedClock,
            )
            tampered.exitCode shouldBe 2

            val fpRes = LicenseCli.execute(arrayOf("fingerprint"))
            fpRes.exitCode shouldBe 0
            fpRes.output.contains("HARDWARE_FINGERPRINT_SHA256=") shouldBe true
        } finally {
            tempDir.deleteRecursively()
        }
    }

    test("VendorWorkspace auto-inisialisasi aman (tidak menimpa kunci lama), mencatat CSV, dan menghasilkan token valid") {
        val tempDir = java.nio.file.Files.createTempDirectory("nerp-vendor-ws-test").toFile()
        try {
            val init1 = VendorWorkspace.ensureInitialized(tempDir)
            init1.createdNew shouldBe true
            init1.clientEnvFile.readText().contains("NERP_LICENSE_PUBLIC_KEY=${init1.publicKeyBase64}") shouldBe true

            // Second init must NEVER overwrite existing vendor keypair
            val init2 = VendorWorkspace.ensureInitialized(tempDir)
            init2.createdNew shouldBe false
            init2.publicKeyBase64 shouldBe init1.publicKeyBase64

            val issued = VendorWorkspace.issueAndRecord(
                dir = tempDir,
                companyName = "PT Nusantara Maju",
                maxBranches = 10,
                maxUsers = 50,
                days = 365,
                clock = fixedClock,
            )
            issued.savedFile.exists() shouldBe true
            java.io.File(tempDir, "issued_licenses.csv").readText().contains("PT Nusantara Maju") shouldBe true

            val verify = LicenseCrypto.verify(issued.token, init1.publicKeyBase64, clock = fixedClock)
            verify.shouldBeInstanceOf<LicenseVerificationResult.Valid>()
            verify.payload.companyName shouldBe "PT Nusantara Maju"
            verify.payload.maxBranches shouldBe 10
        } finally {
            tempDir.deleteRecursively()
        }
    }
})
