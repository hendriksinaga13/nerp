package id.nerp.shared.domain

import kotlinx.serialization.KSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.descriptors.PrimitiveKind
import kotlinx.serialization.descriptors.PrimitiveSerialDescriptor
import kotlinx.serialization.descriptors.SerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import java.math.BigDecimal
import java.math.RoundingMode

/**
 * Representasi nilai uang berbasis [BigDecimal] dengan skala internal 4 desimal (NUMERIC(19,4)).
 * Dilarang menggunakan Double/Float untuk seluruh kalkulasi finansial di NERP.
 */
@Serializable(with = MoneySerializer::class)
data class Money(
    val amount: BigDecimal,
    val currency: String = DEFAULT_CURRENCY,
) : Comparable<Money> {

    init {
        require(currency.isNotBlank() && currency.length == 3) {
            "Kode mata uang harus 3 karakter ISO-4217 (mis. IDR)."
        }
    }

    val normalized: BigDecimal
        get() = amount.setScale(INTERNAL_SCALE, ROUNDING_MODE)

    operator fun plus(other: Money): Money {
        requireSameCurrency(other)
        return of(normalized.add(other.normalized), currency)
    }

    operator fun minus(other: Money): Money {
        requireSameCurrency(other)
        return of(normalized.subtract(other.normalized), currency)
    }

    operator fun unaryMinus(): Money = of(normalized.negate(), currency)

    fun multiply(factor: BigDecimal): Money =
        of(normalized.multiply(factor), currency)

    fun divide(divisor: BigDecimal): Money {
        require(divisor.compareTo(BigDecimal.ZERO) != 0) { "Pembagi tidak boleh nol." }
        return of(normalized.divide(divisor, INTERNAL_SCALE, ROUNDING_MODE), currency)
    }

    /** Menghitung persentase (misal 11% -> percent = BigDecimal("11")). */
    fun percentage(percent: BigDecimal): Money =
        of(normalized.multiply(percent).divide(ONE_HUNDRED, INTERNAL_SCALE, ROUNDING_MODE), currency)

    val isZero: Boolean get() = normalized.compareTo(BigDecimal.ZERO) == 0
    val isPositive: Boolean get() = normalized.compareTo(BigDecimal.ZERO) > 0
    val isNegative: Boolean get() = normalized.compareTo(BigDecimal.ZERO) < 0

    override fun compareTo(other: Money): Int {
        requireSameCurrency(other)
        return normalized.compareTo(other.normalized)
    }

    override fun equals(other: Any?): Boolean {
        if (this === other) return true
        if (other !is Money) return false
        return currency == other.currency && normalized.compareTo(other.normalized) == 0
    }

    override fun hashCode(): Int = 31 * normalized.stripTrailingZeros().hashCode() + currency.hashCode()

    fun toPlainDecimalString(): String = normalized.toPlainString()

    private fun requireSameCurrency(other: Money) {
        require(currency == other.currency) {
            "Tidak dapat mengoperasikan mata uang berbeda: $currency vs ${other.currency}"
        }
    }

    companion object {
        const val DEFAULT_CURRENCY: String = "IDR"
        const val INTERNAL_SCALE: Int = 4
        val ROUNDING_MODE: RoundingMode = RoundingMode.HALF_UP
        val ONE_HUNDRED: BigDecimal = BigDecimal("100")

        val ZERO: Money = of(BigDecimal.ZERO)

        fun of(value: BigDecimal, currency: String = DEFAULT_CURRENCY): Money =
            Money(value.setScale(INTERNAL_SCALE, ROUNDING_MODE), currency.uppercase())

        fun of(value: String, currency: String = DEFAULT_CURRENCY): Money =
            of(BigDecimal(value.trim()), currency)

        fun of(value: Long, currency: String = DEFAULT_CURRENCY): Money =
            of(BigDecimal.valueOf(value), currency)
    }
}

/**
 * Serialisasi [Money] sebagai string desimal presisi penuh ("150000.0000")
 * untuk mencegah hilangnya akurasi floating-point pada parser JSON.
 */
object MoneySerializer : KSerializer<Money> {
    override val descriptor: SerialDescriptor =
        PrimitiveSerialDescriptor("id.nerp.shared.domain.Money", PrimitiveKind.STRING)

    override fun serialize(encoder: Encoder, value: Money) {
        encoder.encodeString(value.toPlainDecimalString())
    }

    override fun deserialize(decoder: Decoder): Money {
        return Money.of(decoder.decodeString())
    }
}
