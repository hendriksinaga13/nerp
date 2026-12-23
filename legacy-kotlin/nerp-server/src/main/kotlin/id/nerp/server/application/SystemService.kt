package id.nerp.server.application

import id.nerp.license.LicenseCrypto
import id.nerp.license.LicenseVerificationResult
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.shared.api.FieldError
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.LicenseStatusDto
import id.nerp.shared.dto.NextSequenceRequest
import id.nerp.shared.dto.NextSequenceResponse
import id.nerp.shared.dto.VerifyLicenseRequest
import kotlinx.datetime.Instant
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class SystemService(
    private val config: ServerConfig,
    private val tx: TransactionManager,
    private val systemRepo: SystemRepository,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
) {

    fun health(): HealthResponse {
        val (dbOk, schemaVersion) = systemRepo.checkDatabaseAndSchemaVersion()
        return HealthResponse(
            status = if (dbOk) "UP" else "DEGRADED",
            service = "nerp-server",
            version = config.serverVersion,
            apiVersion = config.apiVersion,
            databaseStatus = if (dbOk) "CONNECTED" else "DISCONNECTED",
            schemaVersion = schemaVersion,
            serverTimeUtc = OffsetDateTime.now(ZoneOffset.UTC).toString(),
        )
    }

    fun checkCompatibility(clientVersion: String): CompatibilityResponse {
        val (_, schemaVersion) = systemRepo.checkDatabaseAndSchemaVersion()
        val minSupported = systemRepo.getConfig("min_supported_client_version") ?: config.serverVersion
        val compatible = compareSemVer(clientVersion.trim(), minSupported) >= 0
        return CompatibilityResponse(
            compatible = compatible,
            serverVersion = config.serverVersion,
            minSupportedClientVersion = minSupported,
            apiVersion = config.apiVersion,
            schemaVersion = schemaVersion,
            message = if (compatible) {
                "Versi aplikasi desktop kompatibel dengan server dan skema database."
            } else {
                "Versi aplikasi desktop ($clientVersion) di bawah batas minimum ($minSupported). Silakan perbarui aplikasi."
            },
        )
    }

    fun nextDocumentNumber(req: NextSequenceRequest, principal: AuthPrincipal): NextSequenceResponse {
        val branchId = runCatching { UUID.fromString(req.branchId) }.getOrElse {
            throw ValidationException("branchId tidak valid.", listOf(FieldError("branchId", "Harus UUID")))
        }
        val docType = req.docType.trim().uppercase()
        val periodYm = req.periodYm.trim()
        if (!docType.matches(Regex("^[A-Z0-9_]{2,16}$"))) {
            throw ValidationException("docType tidak valid.", listOf(FieldError("docType", "2–16 huruf kapital/angka")))
        }
        if (!periodYm.matches(Regex("^[0-9]{6}$"))) {
            throw ValidationException("periodYm tidak valid.", listOf(FieldError("periodYm", "Format YYYYMM")))
        }
        if (!principal.canAccessBranch(branchId)) {
            throw BranchAccessDeniedException("Tidak memiliki akses penomoran dokumen untuk cabang tersebut.")
        }

        val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
        val seq = tx.inTransaction {
            sequenceRepo.nextSequence(branchId, docType, periodYm)
        }
        val formatted = "%s/%s/%s/%06d".format(docType, branch.code, periodYm, seq)
        return NextSequenceResponse(
            branchId = branchId.toString(),
            docType = docType,
            periodYm = periodYm,
            sequence = seq,
            documentNumber = formatted,
        )
    }

    fun verifyLicense(req: VerifyLicenseRequest): LicenseStatusDto {
        val revoked = systemRepo.findRevokedLicenseIds()
        return when (
            val res = LicenseCrypto.verify(
                signedToken = req.signedLicenseToken,
                publicKeyBase64 = config.licensePublicKeyBase64,
                currentHardwareFingerprint = req.hardwareFingerprint,
                revokedLicenseIds = revoked,
            )
        ) {
            is LicenseVerificationResult.Valid -> LicenseStatusDto(
                valid = true,
                licenseId = res.payload.licenseId,
                companyName = res.payload.companyName,
                maxBranches = res.payload.maxBranches,
                maxUsers = res.payload.maxUsers,
                expiresAtUtc = Instant.fromEpochSeconds(res.payload.expiresAtEpochSec).toString(),
                reason = "Lisensi valid dan aktif.",
            )

            is LicenseVerificationResult.Invalid -> LicenseStatusDto(
                valid = false,
                licenseId = null,
                companyName = null,
                maxBranches = null,
                maxUsers = null,
                expiresAtUtc = null,
                reason = res.reason,
            )
        }
    }

    private fun compareSemVer(a: String, b: String): Int {
        val pa = a.split('.').map { it.toIntOrNull() ?: 0 }
        val pb = b.split('.').map { it.toIntOrNull() ?: 0 }
        val len = maxOf(pa.size, pb.size)
        for (i in 0 until len) {
            val va = pa.getOrElse(i) { 0 }
            val vb = pb.getOrElse(i) { 0 }
            if (va != vb) return va.compareTo(vb)
        }
        return 0
    }
}
