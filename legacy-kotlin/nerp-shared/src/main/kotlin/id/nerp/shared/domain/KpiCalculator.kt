package id.nerp.shared.domain

import java.math.BigDecimal
import java.math.RoundingMode

data class ParetoResult(
    val id: String,
    val code: String,
    val name: String,
    val amount: Money,
    val sharePercent: BigDecimal,
    val cumulativePercent: BigDecimal,
    val paretoClass: String, // A (<= 80%), B (<= 95%), C (> 95%)
)

/**
 * Mesin kalkulasi murni KPI Penjualan & Pareto ABC berbasis BigDecimal.
 */
object KpiCalculator {

    private val HUNDRED = BigDecimal("100")

    fun achievementPercent(actual: Money, target: Money): BigDecimal {
        if (!target.isPositive) return BigDecimal.ZERO.setScale(2, RoundingMode.HALF_UP)
        return actual.normalized.multiply(HUNDRED).divide(target.normalized, 2, RoundingMode.HALF_UP)
    }

    fun growthPercent(current: Money, previous: Money): BigDecimal {
        if (previous.normalized.compareTo(BigDecimal.ZERO) == 0) {
            return if (current.isPositive) BigDecimal("100.00") else BigDecimal("0.00")
        }
        return current.normalized.subtract(previous.normalized)
            .multiply(HUNDRED)
            .divide(previous.normalized.abs(), 2, RoundingMode.HALF_UP)
    }

    fun strikeRatePercent(effectiveCalls: Int, totalVisits: Int): BigDecimal {
        if (totalVisits <= 0) return BigDecimal.ZERO.setScale(2, RoundingMode.HALF_UP)
        return BigDecimal(effectiveCalls).multiply(HUNDRED)
            .divide(BigDecimal(totalVisits), 2, RoundingMode.HALF_UP)
    }

    fun averageOrderValue(totalOmzet: Money, orderCount: Int): Money {
        if (orderCount <= 0) return Money.ZERO
        return Money.of(totalOmzet.normalized.divide(BigDecimal(orderCount), 4, RoundingMode.HALF_UP))
    }

    fun grossMarginPercent(netSales: Money, cogs: Money): BigDecimal {
        if (!netSales.isPositive) return BigDecimal.ZERO.setScale(2, RoundingMode.HALF_UP)
        val gross = netSales.normalized.subtract(cogs.normalized)
        return gross.multiply(HUNDRED).divide(netSales.normalized, 2, RoundingMode.HALF_UP)
    }

    /**
     * Klasifikasi Pareto 80/20 (ABC Analysis):
     * - Kelas A: kontributor kumulatif teratas hingga 80% (item pertama selalu A bila > 0)
     * - Kelas B: kontributor kumulatif > 80% s/d 95%
     * - Kelas C: sisanya (> 95%)
     */
    fun classifyPareto(entries: List<Triple<String, Pair<String, String>, Money>>): List<ParetoResult> {
        val sorted = entries.filter { it.third.isPositive }.sortedByDescending { it.third.normalized }
        val grandTotal = sorted.fold(BigDecimal.ZERO) { acc, e -> acc.add(e.third.normalized) }
        if (grandTotal.compareTo(BigDecimal.ZERO) <= 0) return emptyList()

        var cumulative = BigDecimal.ZERO
        return sorted.mapIndexed { idx, (id, codeName, amount) ->
            val share = amount.normalized.multiply(HUNDRED).divide(grandTotal, 2, RoundingMode.HALF_UP)
            val prevCum = cumulative
            cumulative = cumulative.add(share).min(BigDecimal("100.00"))
            val pClass = when {
                idx == 0 || prevCum < BigDecimal("80.00") -> "A"
                prevCum < BigDecimal("95.00") -> "B"
                else -> "C"
            }
            ParetoResult(
                id = id,
                code = codeName.first,
                name = codeName.second,
                amount = amount,
                sharePercent = share,
                cumulativePercent = cumulative,
                paretoClass = pClass,
            )
        }
    }
}
