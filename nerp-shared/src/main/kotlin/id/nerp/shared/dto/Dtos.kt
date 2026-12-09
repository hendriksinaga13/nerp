package id.nerp.shared.dto

import kotlinx.serialization.Serializable

@Serializable
data class LoginRequest(
    val username: String,
    val password: String,
    val deviceFingerprint: String? = null,
    val deviceName: String? = null,
    val clientVersion: String? = null,
)

@Serializable
data class LoginResponse(
    val accessToken: String,
    val refreshToken: String,
    val expiresInSeconds: Long,
    val user: UserProfileDto,
)

@Serializable
data class RefreshTokenRequest(
    val refreshToken: String,
)

@Serializable
data class LogoutRequest(
    val refreshToken: String? = null,
)

@Serializable
data class UserProfileDto(
    val id: String,
    val username: String,
    val fullName: String,
    val email: String,
    val isSuperAdmin: Boolean,
    val roles: List<String>,
    val permissions: List<String>,
    val branches: List<BranchSummaryDto>,
    val defaultBranchId: String?,
)

@Serializable
data class BranchSummaryDto(
    val id: String,
    val code: String,
    val name: String,
    val isHeadOffice: Boolean,
)

@Serializable
data class BranchDto(
    val id: String,
    val code: String,
    val name: String,
    val address: String?,
    val phone: String?,
    val isHeadOffice: Boolean,
    val isActive: Boolean,
    val version: Long,
)

@Serializable
data class CreateBranchRequest(
    val code: String,
    val name: String,
    val address: String? = null,
    val phone: String? = null,
    val isHeadOffice: Boolean = false,
)

@Serializable
data class UserDto(
    val id: String,
    val username: String,
    val fullName: String,
    val email: String,
    val isActive: Boolean,
    val isSuperAdmin: Boolean,
    val roles: List<String>,
    val branchIds: List<String>,
    val version: Long,
)

@Serializable
data class CreateUserRequest(
    val username: String,
    val fullName: String,
    val email: String,
    val password: String,
    val roleCodes: List<String>,
    val branchIds: List<String>,
    val defaultBranchId: String? = null,
)

@Serializable
data class RoleDto(
    val id: String,
    val code: String,
    val name: String,
    val description: String?,
    val permissions: List<String>,
)

@Serializable
data class AuditLogDto(
    val id: String,
    val occurredAt: String,
    val userId: String?,
    val username: String?,
    val ipAddress: String?,
    val module: String,
    val action: String,
    val documentId: String?,
    val beforeValue: String?,
    val afterValue: String?,
    val result: String,
)

@Serializable
data class NextSequenceRequest(
    val branchId: String,
    val docType: String,
    val periodYm: String,
)

@Serializable
data class NextSequenceResponse(
    val branchId: String,
    val docType: String,
    val periodYm: String,
    val sequence: Long,
    val documentNumber: String,
)

@Serializable
data class HealthResponse(
    val status: String,
    val service: String,
    val version: String,
    val apiVersion: String,
    val databaseStatus: String,
    val schemaVersion: String,
    val serverTimeUtc: String,
)

@Serializable
data class CompatibilityResponse(
    val compatible: Boolean,
    val serverVersion: String,
    val minSupportedClientVersion: String,
    val apiVersion: String,
    val schemaVersion: String,
    val message: String,
)

@Serializable
data class VerifyLicenseRequest(
    val signedLicenseToken: String,
    val hardwareFingerprint: String,
)

@Serializable
data class LicenseStatusDto(
    val valid: Boolean,
    val licenseId: String?,
    val companyName: String?,
    val maxBranches: Int?,
    val maxUsers: Int?,
    val expiresAtUtc: String?,
    val reason: String,
)
