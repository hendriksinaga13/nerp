package id.nerp.shared.domain

import java.math.BigDecimal
import java.math.RoundingMode

/**
 * Kalkulator Payroll murni berbasis BigDecimal (skala 4) sesuai standar ketenagakerjaan Indonesia
 * (standar 173 jam kerja/bulan untuk upah lembur & 22 hari kerja/bulan untuk potongan absen tanpa izin).
 */
data class PayrollLineInput(
    val baseSalary: Money,
    val allowances: Money = Money.ZERO,
    val overtimeHours: BigDecimal = BigDecimal.ZERO,
    val absentDays: Int = 0,
    val additionalDeductions: Money = Money.ZERO,
    val taxRatePercent: BigDecimal = BigDecimal.ZERO,
)

data class PayrollLineCalculation(
    val baseSalary: Money,
    val allowances: Money,
    val overtimePay: Money,
    val grossPay: Money,
    val deductions: Money,
    val taxableIncome: Money,
    val taxWithholding: Money,
    val netPay: Money,
)

object PayrollCalculator {
    private const val MONEY_SCALE = 4
    private val STANDARD_MONTHLY_HOURS = BigDecimal("173")
    private val STANDARD_WORK_DAYS = BigDecimal("22")
    private val OVERTIME_MULTIPLIER = BigDecimal("1.5")
    private val HUNDRED = BigDecimal("100")

    fun calculate(input: PayrollLineInput): PayrollLineCalculation {
        require(!input.baseSalary.isNegative) { "Gaji pokok tidak boleh negatif." }
        require(!input.allowances.isNegative) { "Tunjangan tidak boleh negatif." }
        require(input.overtimeHours >= BigDecimal.ZERO) { "Jam lembur tidak boleh negatif." }
        require(input.absentDays >= 0) { "Hari absen tidak boleh negatif." }
        require(!input.additionalDeductions.isNegative) { "Potongan tambahan tidak boleh negatif." }
        require(input.taxRatePercent >= BigDecimal.ZERO && input.taxRatePercent <= BigDecimal("50")) {
            "Tarif PPh 21 harus di antara 0% sampai 50%."
        }

        val hourlyRate = input.baseSalary.normalized.divide(STANDARD_MONTHLY_HOURS, 6, RoundingMode.HALF_UP)
        val overtimeRaw = hourlyRate.multiply(input.overtimeHours).multiply(OVERTIME_MULTIPLIER)
        val overtimePay = Money.of(overtimeRaw.setScale(MONEY_SCALE, RoundingMode.HALF_UP))

        val grossPay = input.baseSalary + input.allowances + overtimePay

        val dailyRate = input.baseSalary.normalized.divide(STANDARD_WORK_DAYS, 6, RoundingMode.HALF_UP)
        val absentDeductionRaw = dailyRate.multiply(BigDecimal(input.absentDays))
        val absentDeduction = Money.of(absentDeductionRaw.setScale(MONEY_SCALE, RoundingMode.HALF_UP))
        val totalDeductions = absentDeduction + input.additionalDeductions

        val earnedAfterDeduction = grossPay - totalDeductions
        val taxableIncome = if (earnedAfterDeduction.isPositive) earnedAfterDeduction else Money.ZERO

        val taxRaw = taxableIncome.normalized
            .multiply(input.taxRatePercent)
            .divide(HUNDRED, MONEY_SCALE, RoundingMode.HALF_UP)
        val taxWithholding = Money.of(taxRaw)

        val rawNet = taxableIncome - taxWithholding
        val netPay = if (rawNet.isPositive) rawNet else Money.ZERO

        return PayrollLineCalculation(
            baseSalary = input.baseSalary,
            allowances = input.allowances,
            overtimePay = overtimePay,
            grossPay = grossPay,
            deductions = totalDeductions,
            taxableIncome = taxableIncome,
            taxWithholding = taxWithholding,
            netPay = netPay,
        )
    }
}
