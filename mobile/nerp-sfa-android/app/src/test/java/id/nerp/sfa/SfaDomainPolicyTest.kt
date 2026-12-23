package id.nerp.sfa

import id.nerp.sfa.domain.AllowedOfflineCommands
import id.nerp.sfa.domain.SfaDomainPolicy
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
}
