package id.nerp.sfa.data.remote

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import java.math.BigDecimal
import java.math.RoundingMode

@Serializable
data class LoginRequest(
    val tenantCode: String,
    val username: String,
    val password: String,
    val deviceKey: String,
    val deviceName: String
)

@Serializable
data class RefreshTokenRequest(
    val refreshToken: String
)

@Serializable
data class AuthTokenResponse(
    val accessToken: String,
    val accessTokenExpiresAtUtc: String,
    val refreshToken: String,
    val tenantId: String,
    val userId: String,
    val deviceId: String,
    val mustChangePassword: Boolean = false,
    val permissions: List<String> = emptyList()
)

@Serializable
data class OfflineSyncPolicyDto(
    val tenantId: String,
    val maxOfflineGraceHours: Int,
    val maxOfflineOrderExposure: JsonElement,
    val updatedAtUtc: String
)

@Serializable
data class IncomingSyncEventInputDto(
    val clientEventId: String,
    val localSequence: Long,
    val commandType: String,
    val payloadJson: String,
    val monetaryAmount: JsonElement,
    val clientCreatedAtUtc: String,
    val hasVersionConflict: Boolean = false
)

@Serializable
data class SubmitSyncBatchRequest(
    val events: List<IncomingSyncEventInputDto>
)

@Serializable
data class SyncEventOutcomeDto(
    val clientEventId: String,
    val localSequence: Long,
    val status: JsonElement,
    val reason: String? = null,
    val conflictTicketId: String? = null
)

@Serializable
data class SyncBatchResponseDto(
    val deviceId: String,
    val totalReceived: Int,
    val appliedCount: Int,
    val duplicateCount: Int,
    val conflictCount: Int,
    val rejectedCount: Int,
    val outcomes: List<SyncEventOutcomeDto> = emptyList()
)

@Serializable
data class DeviceSyncHealthDto(
    val tenantId: String,
    val deviceId: String,
    val lastLocalSequence: Long,
    val appliedCount: Long,
    val duplicateCount: Long,
    val pendingConflictsCount: Long,
    val lastSyncedAtUtc: String
)

@Serializable
data class CustomerDto(
    val id: String,
    val code: String,
    val name: String,
    val creditLimit: JsonElement? = null,
    val paymentTermsDays: Int = 0
)

@Serializable
data class ProductDto(
    val id: String,
    val sku: String,
    val name: String,
    val baseUomId: String = "",
    val barcode: String? = null,
    val standardPrice: JsonElement? = null,
    val isActive: Boolean = true
)

@Serializable
data class PriceListDto(
    val id: String,
    val code: String,
    val name: String,
    val currencyCode: String = "IDR",
    val isDefault: Boolean = false
)

/**
 * Crash-safe JSON value extractors bridging .NET domain value objects (e.g. Money { amount, currency })
 * and numeric/string C# enum encodings without IllegalArgumentException (BUG-P0-36 & BUG-P0-37).
 */
object SfaJsonParsers {
    fun extractMoneyAmount(element: JsonElement?): String {
        if (element == null || element is JsonNull) return "0.00"
        return when (element) {
            is JsonPrimitive -> normalizeDecimalString(element.content)
            is JsonObject -> {
                val nested = element["amount"] ?: element["Amount"] ?: element["value"] ?: element["Value"]
                if (nested is JsonPrimitive && nested !is JsonNull) {
                    normalizeDecimalString(nested.content)
                } else {
                    "0.00"
                }
            }
            else -> "0.00"
        }
    }

    fun extractStatusToken(element: JsonElement?): String {
        if (element == null || element is JsonNull) return ""
        return if (element is JsonPrimitive) element.content.trim() else element.toString().trim()
    }

    private fun normalizeDecimalString(raw: String?): String {
        val trimmed = raw?.trim().orEmpty()
        if (trimmed.isEmpty()) return "0.00"
        return runCatching { BigDecimal(trimmed).setScale(2, RoundingMode.HALF_UP).toPlainString() }
            .getOrDefault("0.00")
    }
}
