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

        // Expired
        val expiredClock = object : Clock {
            override fun now(): Instant = Instant.fromEpochSeconds(1_900_000_000L)
        }
        LicenseCrypto.verify(token, keys.publicKeyBase64, "hw-device-A", clock = expiredClock)
            .shouldBeInstanceOf<LicenseVerificationResult.Invalid>()
    }
})
