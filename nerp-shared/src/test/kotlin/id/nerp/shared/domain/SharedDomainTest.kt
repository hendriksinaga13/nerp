package id.nerp.shared.domain

import io.kotest.assertions.throwables.shouldThrow
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.shouldBe
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal

class SharedDomainTest : FunSpec({

    test("Money menjaga presisi BigDecimal skala 4 dan menghitung PPN secara akurat") {
        val subtotal = Money.of("1000000")
        val ppn11 = subtotal.percentage(BigDecimal("11"))
        val total = subtotal + ppn11

        ppn11 shouldBe Money.of("110000.0000")
        total shouldBe Money.of("1110000.0000")

        val json = Json.encodeToString(total)
        json shouldBe "\"1110000.0000\""
        Json.decodeFromString<Money>(json) shouldBe total
    }

    test("Money menolak operasi lintas mata uang dan pembagian nol") {
        shouldThrow<IllegalArgumentException> {
            Money.of("100", "IDR") + Money.of("10", "USD")
        }
        shouldThrow<IllegalArgumentException> {
            Money.of("100").divide(BigDecimal.ZERO)
        }
    }

    test("DocumentStateMachine menolak lompatan ilegal dan mengunci status POSTED") {
        DocumentStateMachine.canTransition(DocumentStatus.DRAFT, DocumentStatus.PENDING_APPROVAL) shouldBe true
        DocumentStateMachine.canTransition(DocumentStatus.DRAFT, DocumentStatus.POSTED) shouldBe false
        DocumentStateMachine.canTransition(DocumentStatus.POSTED, DocumentStatus.DRAFT) shouldBe false
        DocumentStateMachine.canTransition(DocumentStatus.POSTED, DocumentStatus.REVERSED) shouldBe true
        DocumentStateMachine.isImmutable(DocumentStatus.POSTED) shouldBe true

        shouldThrow<IllegalArgumentException> {
            DocumentStateMachine.requireTransition(DocumentStatus.POSTED, DocumentStatus.CANCELLED)
        }
    }

    test("UomConverter menegakkan minimal 3 satuan konsisten dan konversi BigDecimal akurat") {
        val validUoms = listOf(
            ProductUomSpec("u1", "PCS", level = 1, baseMultiplier = "1", isBase = true),
            ProductUomSpec("u2", "BOX", level = 2, baseMultiplier = "12", isBase = false),
            ProductUomSpec("u3", "CTN", level = 3, baseMultiplier = "144", isBase = false),
        )
        UomConverter.validateProductUoms(validUoms) shouldBe emptyList()

        // 2 CTN = 288 PCS = 24 BOX
        UomConverter.toBaseQty(BigDecimal("2"), BigDecimal("144")) shouldBe BigDecimal("288.000000")
        UomConverter.convert(BigDecimal("2"), BigDecimal("144"), BigDecimal("12")) shouldBe BigDecimal("24.000000")

        // Reject < 3 UoMs
        UomConverter.validateProductUoms(validUoms.take(2)).isNotEmpty() shouldBe true

        // Reject non-divisible inconsistent multiplier (e.g. BOX=12, CTN=25)
        val inconsistent = listOf(
            ProductUomSpec("u1", "PCS", level = 1, baseMultiplier = "1", isBase = true),
            ProductUomSpec("u2", "BOX", level = 2, baseMultiplier = "12", isBase = false),
            ProductUomSpec("u3", "CTN", level = 3, baseMultiplier = "25", isBase = false),
        )
        UomConverter.validateProductUoms(inconsistent).isNotEmpty() shouldBe true
    }
})
