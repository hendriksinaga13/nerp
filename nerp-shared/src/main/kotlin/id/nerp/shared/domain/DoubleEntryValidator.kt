package id.nerp.shared.domain

import java.math.BigDecimal

/**
 * Validator murni untuk kaidah akuntansi Double-Entry Bookkeeping:
 * 1. Minimal 2 baris jurnal.
 * 2. Setiap baris hanya boleh memiliki Debit > 0 ATAU Credit > 0 (tidak keduanya, tidak negatif, tidak nol).
 * 3. Total Debit wajib sama persis dengan Total Kredit (presisi BigDecimal skala 4) dan > 0.
 */
data class DoubleEntryLine(
    val coaId: String,
    val debit: Money = Money.ZERO,
    val credit: Money = Money.ZERO,
    val description: String? = null,
)

data class DoubleEntryValidationResult(
    val valid: Boolean,
    val totalDebit: Money,
    val totalCredit: Money,
    val errors: List<String>,
)

object DoubleEntryValidator {

    fun validate(lines: List<DoubleEntryLine>): DoubleEntryValidationResult {
        val errors = mutableListOf<String>()
        if (lines.size < 2) {
            errors += "Jurnal double-entry minimal membutuhkan 2 baris akun."
        }

        var totalDebit = BigDecimal.ZERO
        var totalCredit = BigDecimal.ZERO

        lines.forEachIndexed { idx, line ->
            val lineNo = idx + 1
            if (line.coaId.isBlank()) {
                errors += "Baris #$lineNo: Akun CoA wajib diisi."
            }
            val d = line.debit.normalized
            val c = line.credit.normalized
            if (d < BigDecimal.ZERO || c < BigDecimal.ZERO) {
                errors += "Baris #$lineNo: Nilai debit/kredit tidak boleh negatif."
            }
            val hasDebit = d.compareTo(BigDecimal.ZERO) > 0
            val hasCredit = c.compareTo(BigDecimal.ZERO) > 0
            if (hasDebit && hasCredit) {
                errors += "Baris #$lineNo: Tidak boleh mengisi debit dan kredit sekaligus pada satu baris."
            }
            if (!hasDebit && !hasCredit) {
                errors += "Baris #$lineNo: Salah satu dari debit atau kredit harus lebih besar dari nol."
            }
            totalDebit = totalDebit.add(d)
            totalCredit = totalCredit.add(c)
        }

        if (totalDebit.compareTo(BigDecimal.ZERO) <= 0) {
            errors += "Total nilai jurnal harus lebih besar dari nol."
        }
        if (totalDebit.compareTo(totalCredit) != 0) {
            errors += "Jurnal tidak seimbang: Total Debit ($totalDebit) != Total Kredit ($totalCredit)."
        }

        return DoubleEntryValidationResult(
            valid = errors.isEmpty(),
            totalDebit = Money.of(totalDebit),
            totalCredit = Money.of(totalCredit),
            errors = errors,
        )
    }
}
