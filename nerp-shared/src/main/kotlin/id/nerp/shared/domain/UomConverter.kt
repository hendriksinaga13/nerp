package id.nerp.shared.domain

import kotlinx.serialization.Serializable
import java.math.BigDecimal
import java.math.RoundingMode

/**
 * Definisi konversi satuan produk terhadap satuan dasar (base unit).
 * Contoh: PCS = 1 (level 1, isBase = true), BOX = 12 (level 2), CTN = 144 (level 3).
 */
@Serializable
data class ProductUomSpec(
    val uomId: String,
    val uomCode: String,
    val level: Int,
    val baseMultiplier: String, // Decimal string NUMERIC(19,6)
    val isBase: Boolean,
    val barcode: String? = null,
) {
    fun multiplierDecimal(): BigDecimal = BigDecimal(baseMultiplier.trim())
}

/**
 * Validator dan kalkulator konversi satuan berbasis [BigDecimal] (skala 6 desimal).
 * Menegakkan standar NERP: setiap produk wajib memiliki minimal 3 satuan dengan konversi konsisten.
 */
object UomConverter {
    const val MIN_REQUIRED_UOMS: Int = 3
    const val QTY_SCALE: Int = 6
    val ROUNDING: RoundingMode = RoundingMode.HALF_UP

    fun validateProductUoms(uoms: List<ProductUomSpec>): List<String> {
        val errors = mutableListOf<String>()
        if (uoms.size < MIN_REQUIRED_UOMS) {
            errors += "Produk wajib memiliki minimal $MIN_REQUIRED_UOMS satuan (saat ini: ${uoms.size})."
            return errors
        }
        if (uoms.map { it.uomId }.distinct().size != uoms.size) {
            errors += "Terdapat satuan (UoM) duplikat pada produk yang sama."
        }
        if (uoms.map { it.level }.distinct().size != uoms.size) {
            errors += "Level satuan (1, 2, 3, ...) harus unik."
        }
        val baseUnits = uoms.filter { it.isBase }
        if (baseUnits.size != 1) {
            errors += "Produk harus memiliki tepat satu satuan dasar (isBase = true)."
        }

        val sorted = uoms.sortedBy { it.level }
        var prevMultiplier: BigDecimal? = null
        for (spec in sorted) {
            val mult = runCatching { spec.multiplierDecimal() }.getOrNull()
            if (mult == null || mult <= BigDecimal.ZERO) {
                errors += "Faktor konversi satuan '${spec.uomCode}' harus berupa angka positif > 0."
                continue
            }
            if (spec.isBase && mult.compareTo(BigDecimal.ONE) != 0) {
                errors += "Satuan dasar '${spec.uomCode}' wajib memiliki faktor konversi tepat 1."
            }
            if (!spec.isBase && mult.compareTo(BigDecimal.ONE) <= 0) {
                errors += "Satuan non-dasar '${spec.uomCode}' harus memiliki faktor konversi > 1 terhadap satuan dasar."
            }
            if (prevMultiplier != null && mult <= prevMultiplier) {
                errors += "Konversi satuan harus naik konsisten sesuai level (${spec.uomCode} <= level sebelumnya)."
            }
            // Pastikan kelipatan antar-level konsisten (terbagi habis untuk satuan diskrit)
            if (prevMultiplier != null && prevMultiplier > BigDecimal.ZERO) {
                val remainder = mult.remainder(prevMultiplier)
                if (remainder.compareTo(BigDecimal.ZERO) != 0) {
                    errors += "Faktor konversi '${spec.uomCode}' ($mult) harus merupakan kelipatan konsisten dari level sebelumnya ($prevMultiplier)."
                }
            }
            prevMultiplier = mult
        }
        return errors
    }

    /** Mengonversi kuantitas dari satuan sumber ke satuan dasar (base unit). */
    fun toBaseQty(qty: BigDecimal, sourceMultiplier: BigDecimal): BigDecimal {
        require(qty >= BigDecimal.ZERO) { "Kuantitas tidak boleh negatif." }
        require(sourceMultiplier > BigDecimal.ZERO) { "Faktor konversi harus > 0." }
        return qty.multiply(sourceMultiplier).setScale(QTY_SCALE, ROUNDING)
    }

    /** Mengonversi kuantitas dari satu satuan ke satuan lain pada produk yang sama. */
    fun convert(qty: BigDecimal, fromMultiplier: BigDecimal, toMultiplier: BigDecimal): BigDecimal {
        require(qty >= BigDecimal.ZERO) { "Kuantitas tidak boleh negatif." }
        require(fromMultiplier > BigDecimal.ZERO && toMultiplier > BigDecimal.ZERO) { "Faktor konversi harus > 0." }
        return qty.multiply(fromMultiplier).divide(toMultiplier, QTY_SCALE, ROUNDING)
    }
}
