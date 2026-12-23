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

    test("PricingCalculator menghitung diskon bertingkat (disc1% -> disc2% -> flat) + PPN dan bonus produk") {
        // Gross = 10 * 100.000 = 1.000.000
        // Disc1 10% = 100.000 -> 900.000
        // Disc2 5% = 45.000 -> 855.000
        // Flat = 5.000 -> Net = 850.000
        // PPN 11% = 93.500 -> Total = 943.500
        val calc = PricingCalculator.calculateLine(
            qty = BigDecimal("10"),
            unitPrice = Money.of("100000"),
            discPercent1 = BigDecimal("10"),
            discPercent2 = BigDecimal("5"),
            discFlatAmount = Money.of("5000"),
            taxRatePercent = BigDecimal("11"),
        )
        calc.grossAmount shouldBe Money.of("1000000")
        calc.discountAmount shouldBe Money.of("150000")
        calc.netBeforeTax shouldBe Money.of("850000")
        calc.taxAmount shouldBe Money.of("93500")
        calc.lineTotal shouldBe Money.of("943500")

        val bonus = PricingCalculator.calculateLine(
            qty = BigDecimal("2"),
            unitPrice = Money.of("100000"),
            isBonus = true,
        )
        bonus.lineTotal shouldBe Money.ZERO
    }

    test("DoubleEntryValidator menegakkan keseimbangan debit==kredit dan menolak jurnal cacat") {
        val valid = DoubleEntryValidator.validate(
            listOf(
                DoubleEntryLine("coa-ar", debit = Money.of("1110000")),
                DoubleEntryLine("coa-rev", credit = Money.of("1000000")),
                DoubleEntryLine("coa-ppn", credit = Money.of("110000")),
            ),
        )
        valid.valid shouldBe true
        valid.totalDebit shouldBe Money.of("1110000")
        valid.totalCredit shouldBe Money.of("1110000")

        val unbalanced = DoubleEntryValidator.validate(
            listOf(
                DoubleEntryLine("coa-ar", debit = Money.of("1110000")),
                DoubleEntryLine("coa-rev", credit = Money.of("1000000")),
            ),
        )
        unbalanced.valid shouldBe false
        unbalanced.errors.any { it.contains("tidak seimbang") } shouldBe true

        val bothSides = DoubleEntryValidator.validate(
            listOf(
                DoubleEntryLine("coa-1", debit = Money.of("100"), credit = Money.of("100")),
                DoubleEntryLine("coa-2", debit = Money.of("0"), credit = Money.of("0")),
            ),
        )
        bothSides.valid shouldBe false
    }

    test("KpiCalculator menghitung achievement, growth, strike rate, AOV, margin, dan Pareto 80/20 ABC secara presisi") {
        KpiCalculator.achievementPercent(Money.of("7500000"), Money.of("10000000")) shouldBe BigDecimal("75.00")
        KpiCalculator.growthPercent(Money.of("12500000"), Money.of("10000000")) shouldBe BigDecimal("25.00")
        KpiCalculator.strikeRatePercent(effectiveCalls = 15, totalVisits = 20) shouldBe BigDecimal("75.00")
        KpiCalculator.averageOrderValue(Money.of("6000000"), orderCount = 4) shouldBe Money.of("1500000")
        KpiCalculator.grossMarginPercent(Money.of("1000000"), Money.of("650000")) shouldBe BigDecimal("35.00")

        val pareto = KpiCalculator.classifyPareto(
            listOf(
                Triple("p1", "SKU-1" to "Top Item", Money.of("750000")),
                Triple("p2", "SKU-2" to "Mid Item", Money.of("150000")),
                Triple("p3", "SKU-3" to "Small Item", Money.of("70000")),
                Triple("p4", "SKU-4" to "Tail Item", Money.of("30000")),
            ),
        )
        pareto.map { it.code to it.paretoClass } shouldBe listOf(
            "SKU-1" to "A",
            "SKU-2" to "A",
            "SKU-3" to "B",
            "SKU-4" to "C",
        )
    }

    test("PayrollCalculator menghitung gaji, tunjangan, lembur (173 jam), potongan absen (22 hari), PPh 21, dan THP presisi BigDecimal") {
        // Base = 8,650,000 -> hourly = 50,000 -> 4h overtime * 1.5 = 300,000
        // Allowances = 1,050,000 -> Gross = 10,000,000
        // Additional deduction = 500,000 -> Taxable = 9,500,000 -> PPh21 5% = 475,000 -> Net = 9,025,000
        val calc = PayrollCalculator.calculate(
            PayrollLineInput(
                baseSalary = Money.of("8650000"),
                allowances = Money.of("1050000"),
                overtimeHours = BigDecimal("4"),
                absentDays = 0,
                additionalDeductions = Money.of("500000"),
                taxRatePercent = BigDecimal("5"),
            ),
        )
        calc.overtimePay shouldBe Money.of("300000")
        calc.grossPay shouldBe Money.of("10000000")
        calc.deductions shouldBe Money.of("500000")
        calc.taxableIncome shouldBe Money.of("9500000")
        calc.taxWithholding shouldBe Money.of("475000")
        calc.netPay shouldBe Money.of("9025000")
        (calc.netPay + calc.taxWithholding) shouldBe calc.taxableIncome
    }
})
