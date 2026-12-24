package id.nerp.sfa.domain

import java.math.BigDecimal
import java.math.RoundingMode
import java.text.NumberFormat
import java.time.Duration
import java.time.Instant
import java.util.Locale

/**
 * Strictly allowed offline commands per NERP Enterprise V3 ADR-012.
 * Forbidden offline: GL journal posting, final stock ledger mutation, credit override, fiscal period close/reopen.
 */
object AllowedOfflineCommands {
    const val SALES_VISIT_CHECKIN = "SALES_VISIT_CHECKIN"
    const val OUTLET_REGISTRATION = "OUTLET_REGISTRATION"
    const val DRAFT_SALES_ORDER = "DRAFT_SALES_ORDER"
    const val FIELD_COLLECTION_RECEIPT = "FIELD_COLLECTION_RECEIPT"
    const val PROOF_OF_DELIVERY = "PROOF_OF_DELIVERY"

    val ALL: Set<String> = setOf(
        SALES_VISIT_CHECKIN,
        OUTLET_REGISTRATION,
        DRAFT_SALES_ORDER,
        FIELD_COLLECTION_RECEIPT,
        PROOF_OF_DELIVERY
    )

    fun isAllowed(commandType: String): Boolean = ALL.contains(commandType.trim().uppercase(Locale.US))
}

enum class OutboxSyncStatus {
    PENDING,
    APPLIED,
    DUPLICATE_IGNORED,
    CONFLICT_REVIEW,
    REJECTED_POLICY
}

data class ExposureEvaluation(
    val currentPendingExposure: BigDecimal,
    val maxAllowedExposure: BigDecimal,
    val wouldExceedLimit: Boolean,
    val utilizationPercent: Int
)

/**
 * Pure Kotlin domain policy engine using BigDecimal exclusively for monetary precision.
 */
object SfaDomainPolicy {
    private val ZERO: BigDecimal = BigDecimal.ZERO.setScale(2, RoundingMode.HALF_UP)

    fun parseMoney(raw: String): BigDecimal {
        val cleaned = raw.trim().replace(",", "").replace(" ", "")
        if (cleaned.isEmpty()) return ZERO
        return BigDecimal(cleaned).setScale(2, RoundingMode.HALF_UP)
    }

    /**
     * Parses backend SyncEventStatus regardless of whether .NET serialized it as an integer
     * (0=Applied, 1=DuplicateIgnored, 2=ConflictReview, 3=RejectedPolicy, 4=Resolved) or a string name.
     * Closes BUG-P0-37: unknown values FAIL CLOSED to CONFLICT_REVIEW (never silently APPLIED) per ADR-012 Non-LWW.
     */
    fun parseSyncEventStatus(rawStatus: String?): OutboxSyncStatus {
        val token = rawStatus?.trim()?.uppercase(Locale.US) ?: return OutboxSyncStatus.CONFLICT_REVIEW
        return when (token) {
            "0", "APPLIED", "4", "RESOLVED" -> OutboxSyncStatus.APPLIED
            "1", "DUPLICATEIGNORED", "DUPLICATE_IGNORED" -> OutboxSyncStatus.DUPLICATE_IGNORED
            "2", "CONFLICTREVIEW", "CONFLICT_REVIEW" -> OutboxSyncStatus.CONFLICT_REVIEW
            "3", "REJECTEDPOLICY", "REJECTED_POLICY" -> OutboxSyncStatus.REJECTED_POLICY
            else -> OutboxSyncStatus.CONFLICT_REVIEW
        }
    }

    fun calculateOrderSubtotal(lines: List<Pair<BigDecimal, BigDecimal>>): BigDecimal {
        var total = ZERO
        for ((qty, unitPrice) in lines) {
            require(qty > BigDecimal.ZERO) { "Kuantitas harus lebih besar dari 0." }
            require(unitPrice >= BigDecimal.ZERO) { "Harga satuan tidak boleh negatif." }
            total = total.add(qty.multiply(unitPrice)).setScale(2, RoundingMode.HALF_UP)
        }
        return total
    }

    fun evaluateExposure(
        pendingAmounts: List<BigDecimal>,
        newOrderAmount: BigDecimal,
        maxOfflineOrderExposure: BigDecimal
    ): ExposureEvaluation {
        val current = pendingAmounts.fold(ZERO) { acc, item -> acc.add(item) }
        val projected = current.add(newOrderAmount).setScale(2, RoundingMode.HALF_UP)
        val exceeds = maxOfflineOrderExposure > BigDecimal.ZERO && projected > maxOfflineOrderExposure
        val pct = if (maxOfflineOrderExposure > BigDecimal.ZERO) {
            current.multiply(BigDecimal(100))
                .divide(maxOfflineOrderExposure, 0, RoundingMode.HALF_UP)
                .toInt()
                .coerceIn(0, 100)
        } else {
            0
        }
        return ExposureEvaluation(
            currentPendingExposure = current,
            maxAllowedExposure = maxOfflineOrderExposure,
            wouldExceedLimit = exceeds,
            utilizationPercent = pct
        )
    }

    fun isGracePeriodExceeded(
        oldestPendingUtcIso: String?,
        nowUtc: Instant,
        maxOfflineGraceHours: Int
    ): Boolean {
        if (oldestPendingUtcIso.isNullOrBlank()) return false
        val created = runCatching { Instant.parse(oldestPendingUtcIso) }.getOrNull() ?: return false
        val ageHours = Duration.between(created, nowUtc).toHours()
        return ageHours >= maxOfflineGraceHours
    }

    fun formatIdr(amount: BigDecimal): String {
        val nf = NumberFormat.getCurrencyInstance(Locale("id", "ID"))
        nf.maximumFractionDigits = 0
        return nf.format(amount)
    }
}
