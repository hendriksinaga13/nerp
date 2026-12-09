package id.nerp.shared.domain

import java.math.BigDecimal

/**
 * Kalkulator diskon bertingkat (multi-level discount: disc1% -> disc2% -> discAmount)
 * dan PPN menggunakan [Money] / [BigDecimal] skala internal 4 desimal.
 */
data class LinePriceCalculation(
    val grossAmount: Money,
    val discountAmount: Money,
    val netBeforeTax: Money,
    val taxAmount: Money,
    val lineTotal: Money,
)

object PricingCalculator {
    fun calculateLine(
        qty: BigDecimal,
        unitPrice: Money,
        discPercent1: BigDecimal = BigDecimal.ZERO,
        discPercent2: BigDecimal = BigDecimal.ZERO,
        discFlatAmount: Money = Money.ZERO,
        taxRatePercent: BigDecimal = BigDecimal("11"),
        isBonus: Boolean = false,
    ): LinePriceCalculation {
        require(qty > BigDecimal.ZERO) { "Kuantitas baris harus > 0." }
        require(discPercent1 >= BigDecimal.ZERO && discPercent1 <= BigDecimal("100")) { "Diskon 1 harus 0–100%." }
        require(discPercent2 >= BigDecimal.ZERO && discPercent2 <= BigDecimal("100")) { "Diskon 2 harus 0–100%." }
        require(!discFlatAmount.isNegative) { "Diskon nominal tidak boleh negatif." }

        if (isBonus) {
            return LinePriceCalculation(Money.ZERO, Money.ZERO, Money.ZERO, Money.ZERO, Money.ZERO)
        }

        val gross = unitPrice.multiply(qty)
        val d1 = gross.percentage(discPercent1)
        val afterD1 = gross - d1
        val d2 = afterD1.percentage(discPercent2)
        val afterD2 = afterD1 - d2
        val effectiveFlat = if (discFlatAmount > afterD2) afterD2 else discFlatAmount
        val net = afterD2 - effectiveFlat
        val totalDiscount = gross - net
        val tax = net.percentage(taxRatePercent)
        val total = net + tax

        return LinePriceCalculation(
            grossAmount = gross,
            discountAmount = totalDiscount,
            netBeforeTax = net,
            taxAmount = tax,
            lineTotal = total,
        )
    }
}
