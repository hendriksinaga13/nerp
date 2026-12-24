package id.nerp.sfa

import id.nerp.sfa.data.remote.SfaJsonParsers
import id.nerp.sfa.domain.AllowedOfflineCommands
import id.nerp.sfa.domain.OutboxSyncStatus
import id.nerp.sfa.domain.SfaDomainPolicy
import kotlinx.serialization.json.Json
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.math.BigDecimal
import java.time.Instant

class SfaDomainPolicyTest {
    @Test
    fun allowlistPermitsExactFiveAdr012CommandsOnly() {
        assertTrue(AllowedOfflineCommands.isAllowed("SALES_VISIT_CHECKIN"))
        assertTrue(AllowedOfflineCommands.isAllowed("OUTLET_REGISTRATION"))
        assertTrue(AllowedOfflineCommands.isAllowed("DRAFT_SALES_ORDER"))
        assertTrue(AllowedOfflineCommands.isAllowed("FIELD_COLLECTION_RECEIPT"))
        assertTrue(AllowedOfflineCommands.isAllowed("PROOF_OF_DELIVERY"))

        // Forbidden offline commands must be rejected
        assertFalse(AllowedOfflineCommands.isAllowed("POST_GL_JOURNAL"))
        assertFalse(AllowedOfflineCommands.isAllowed("STOCK_LEDGER_MUTATION"))
        assertFalse(AllowedOfflineCommands.isAllowed("CREDIT_LIMIT_OVERRIDE"))
    }

    @Test
    fun bigDecimalOrderSubtotalIsExactWithoutFloatingPointDrift() {
        val total = SfaDomainPolicy.calculateOrderSubtotal(
            listOf(
                BigDecimal("3") to BigDecimal("19999.99"),
                BigDecimal("2") to BigDecimal("15000.01")
            )
        )
        assertEquals(BigDecimal("89999.99"), total)
    }

    @Test
    fun exposureGuardFlagsBreachOfMaxOfflineLimit() {
        val eval = SfaDomainPolicy.evaluateExposure(
            pendingAmounts = listOf(BigDecimal("20000000.00")),
            newOrderAmount = BigDecimal("6000000.00"),
            maxOfflineOrderExposure = BigDecimal("25000000.00")
        )
        assertTrue(eval.wouldExceedLimit)
        assertEquals(80, eval.utilizationPercent)
    }

    @Test
    fun gracePeriodExceededAfter24Hours() {
        val now = Instant.parse("2026-12-23T12:00:00Z")
        assertTrue(SfaDomainPolicy.isGracePeriodExceeded("2026-12-22T11:00:00Z", now, 24))
        assertFalse(SfaDomainPolicy.isGracePeriodExceeded("2026-12-23T06:00:00Z", now, 24))
    }

    @Test
    fun moneyJsonObjectAndPrimitiveParseWithoutIllegalArgumentException() {
        // Closes BUG-P0-36: .NET Money record serializes as { "amount": 50000000, "currency": "IDR" }
        val moneyObj = Json.parseToJsonElement("""{"amount": 50000000.5, "currency": "IDR"}""")
        val primitiveNum = Json.parseToJsonElement("125000")
        val nullEl = Json.parseToJsonElement("null")

        assertEquals("50000000.50", SfaJsonParsers.extractMoneyAmount(moneyObj))
        assertEquals("125000.00", SfaJsonParsers.extractMoneyAmount(primitiveNum))
        assertEquals("0.00", SfaJsonParsers.extractMoneyAmount(nullEl))
        assertEquals("0.00", SfaJsonParsers.extractMoneyAmount(null))
    }

    @Test
    fun syncEventStatusParsesIntegersStringsAndFailsClosedToConflictReview() {
        // Closes BUG-P0-37: .NET SyncEventStatus integer enum (0..4) must NEVER fall into APPLIED on conflict/reject/unknown
        assertEquals(OutboxSyncStatus.APPLIED, SfaDomainPolicy.parseSyncEventStatus(SfaJsonParsers.extractStatusToken(Json.parseToJsonElement("0"))))
        assertEquals(OutboxSyncStatus.DUPLICATE_IGNORED, SfaDomainPolicy.parseSyncEventStatus(SfaJsonParsers.extractStatusToken(Json.parseToJsonElement("1"))))
        assertEquals(OutboxSyncStatus.CONFLICT_REVIEW, SfaDomainPolicy.parseSyncEventStatus(SfaJsonParsers.extractStatusToken(Json.parseToJsonElement("2"))))
        assertEquals(OutboxSyncStatus.REJECTED_POLICY, SfaDomainPolicy.parseSyncEventStatus(SfaJsonParsers.extractStatusToken(Json.parseToJsonElement("3"))))
        assertEquals(OutboxSyncStatus.APPLIED, SfaDomainPolicy.parseSyncEventStatus(SfaJsonParsers.extractStatusToken(Json.parseToJsonElement("4"))))

        assertEquals(OutboxSyncStatus.CONFLICT_REVIEW, SfaDomainPolicy.parseSyncEventStatus("ConflictReview"))
        assertEquals(OutboxSyncStatus.REJECTED_POLICY, SfaDomainPolicy.parseSyncEventStatus("RejectedPolicy"))
        // Fail-closed on unknown value per ADR-012 Non-LWW
        assertEquals(OutboxSyncStatus.CONFLICT_REVIEW, SfaDomainPolicy.parseSyncEventStatus("999"))
        assertEquals(OutboxSyncStatus.CONFLICT_REVIEW, SfaDomainPolicy.parseSyncEventStatus("UNKNOWN_STATUS"))
        assertEquals(OutboxSyncStatus.CONFLICT_REVIEW, SfaDomainPolicy.parseSyncEventStatus(null))
    }
}
