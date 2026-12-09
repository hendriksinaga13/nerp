package id.nerp.license

import kotlinx.datetime.Clock
import kotlinx.datetime.Instant
import kotlinx.serialization.Serializable
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import oshi.SystemInfo
import java.security.KeyFactory
import java.security.KeyPairGenerator
import java.security.MessageDigest
import java.security.PrivateKey
import java.security.PublicKey
import java.security.Signature
import java.security.spec.PKCS8EncodedKeySpec
import java.security.spec.X509EncodedKeySpec
import java.util.Base64

@Serializable
data class LicensePayload(
    val licenseId: String,
    val companyName: String,
    val maxBranches: Int,
    val maxUsers: Int,
    val issuedAtEpochSec: Long,
    val expiresAtEpochSec: Long,
    val hardwareFingerprint: String? = null,
)

data class LicenseKeyPair(
    val publicKeyBase64: String,
    val privateKeyBase64: String,
)

sealed interface LicenseVerificationResult {
    data class Valid(val payload: LicensePayload) : LicenseVerificationResult
    data class Invalid(val reason: String) : LicenseVerificationResult
}

/**
 * Manajemen lisensi asimetris Ed25519 (standar JDK 21).
 * Private key HANYA hidup di server penerbit lisensi; desktop client hanya membawa public key.
 */
object LicenseCrypto {
    private const val ALGORITHM = "Ed25519"
    private val json = Json { encodeDefaults = true; ignoreUnknownKeys = false }

    fun generateKeyPair(): LicenseKeyPair {
        val kpg = KeyPairGenerator.getInstance(ALGORITHM)
        val kp = kpg.generateKeyPair()
        return LicenseKeyPair(
            publicKeyBase64 = Base64.getEncoder().encodeToString(kp.public.encoded),
            privateKeyBase64 = Base64.getEncoder().encodeToString(kp.private.encoded),
        )
    }

    fun sign(payload: LicensePayload, privateKeyBase64: String): String {
        val payloadBytes = json.encodeToString(payload).toByteArray(Charsets.UTF_8)
        val privateKey = decodePrivateKey(privateKeyBase64)
        val signature = Signature.getInstance(ALGORITHM).apply {
            initSign(privateKey)
            update(payloadBytes)
        }.sign()
        val enc = Base64.getUrlEncoder().withoutPadding()
        return "${enc.encodeToString(payloadBytes)}.${enc.encodeToString(signature)}"
    }

    fun verify(
        signedToken: String,
        publicKeyBase64: String,
        currentHardwareFingerprint: String? = null,
        revokedLicenseIds: Set<String> = emptySet(),
        clock: Clock = Clock.System,
    ): LicenseVerificationResult {
        val parts = signedToken.trim().split('.')
        if (parts.size != 2) {
            return LicenseVerificationResult.Invalid("Format token lisensi tidak valid.")
        }

        val payloadBytes = runCatching { Base64.getUrlDecoder().decode(parts[0]) }
            .getOrElse { return LicenseVerificationResult.Invalid("Payload lisensi korup.") }
        val signatureBytes = runCatching { Base64.getUrlDecoder().decode(parts[1]) }
            .getOrElse { return LicenseVerificationResult.Invalid("Tanda tangan lisensi korup.") }

        val signatureValid = runCatching {
            val publicKey = decodePublicKey(publicKeyBase64)
            Signature.getInstance(ALGORITHM).apply {
                initVerify(publicKey)
                update(payloadBytes)
            }.verify(signatureBytes)
        }.getOrDefault(false)

        if (!signatureValid) {
            return LicenseVerificationResult.Invalid("Tanda tangan kriptografi Ed25519 tidak valid.")
        }

        val payload = runCatching {
            json.decodeFromString<LicensePayload>(payloadBytes.toString(Charsets.UTF_8))
        }.getOrElse {
            return LicenseVerificationResult.Invalid("Struktur data lisensi tidak dapat dibaca.")
        }

        if (payload.licenseId in revokedLicenseIds) {
            return LicenseVerificationResult.Invalid("Lisensi telah dicabut oleh server.")
        }

        val now = clock.now()
        val expiresAt = Instant.fromEpochSeconds(payload.expiresAtEpochSec)
        if (now > expiresAt) {
            return LicenseVerificationResult.Invalid("Masa berlaku lisensi telah berakhir.")
        }

        if (payload.hardwareFingerprint != null &&
            currentHardwareFingerprint != null &&
            payload.hardwareFingerprint != currentHardwareFingerprint
        ) {
            return LicenseVerificationResult.Invalid("Lisensi tidak terdaftar untuk perangkat ini.")
        }

        return LicenseVerificationResult.Valid(payload)
    }

    private fun decodePrivateKey(base64: String): PrivateKey {
        val spec = PKCS8EncodedKeySpec(Base64.getDecoder().decode(base64))
        return KeyFactory.getInstance(ALGORITHM).generatePrivate(spec)
    }

    private fun decodePublicKey(base64: String): PublicKey {
        val spec = X509EncodedKeySpec(Base64.getDecoder().decode(base64))
        return KeyFactory.getInstance(ALGORITHM).generatePublic(spec)
    }
}

/**
 * Menghasilkan sidik jari perangkat deterministik (SHA-256) menggunakan OSHI.
 */
object HardwareFingerprintProvider {
    fun currentFingerprint(): String {
        val raw = runCatching {
            val si = SystemInfo()
            val hw = si.hardware
            val cs = hw.computerSystem
            val cpu = hw.processor.processorIdentifier
            listOf(
                si.operatingSystem.family,
                cs.hardwareUUID,
                cs.serialNumber,
                cpu.processorID,
                cpu.vendor,
            ).joinToString("|")
        }.getOrElse {
            "${System.getProperty("os.name")}|${System.getProperty("os.arch")}|${System.getProperty("user.name")}"
        }
        val digest = MessageDigest.getInstance("SHA-256").digest(raw.toByteArray(Charsets.UTF_8))
        return digest.joinToString("") { "%02x".format(it) }
    }
}
