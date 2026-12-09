package id.nerp.shared.dto

import id.nerp.shared.domain.Money
import kotlinx.serialization.Serializable

// =============================================================================
// Module 08 — Finance & Accounting DTOs
// =============================================================================

@Serializable
enum class AccountingPeriodStatus {
    OPEN,
    CLOSED,
}

@Serializable
enum class JournalStatus {
    POSTED,
    REVERSED,
}

@Serializable
enum class JournalSourceType {
    MANUAL,
    REVERSAL,
    CLOSING,
    OPENING_BALANCE,
    GOODS_RECEIPT,
    PURCHASE_INVOICE,
    PURCHASE_RETURN,
    DELIVERY_ORDER,
    SALES_INVOICE,
    SALES_RETURN,
    STOCK_ADJUSTMENT,
    AR_PAYMENT,
    AR_GIRO_CLEARED,
    AR_GIRO_BOUNCED,
    AP_PAYMENT,
    CASH_IN,
    CASH_OUT,
    BANK_TRANSFER,
    HRM_PAYROLL,
}

@Serializable
enum class CashBankAccountType {
    CASH,
    BANK,
}

@Serializable
enum class CashBankTxType {
    CASH_IN,
    CASH_OUT,
    BANK_TRANSFER,
}

@Serializable
enum class CashFlowCategory {
    OPERATING,
    INVESTING,
    FINANCING,
}

@Serializable
enum class ReconciliationStatus {
    DRAFT,
    RECONCILED,
}

@Serializable
enum class TaxInvoiceType {
    INPUT_VAT,
    OUTPUT_VAT,
}

@Serializable
enum class TaxInvoiceStatus {
    RECORDED,
    REPORTED,
    CREDITED,
}

// --- Accounting Periods ---

@Serializable
data class AccountingPeriodDto(
    val id: String,
    val periodCode: String,
    val fiscalYear: Int,
    val periodMonth: Int,
    val startDate: String,
    val endDate: String,
    val status: AccountingPeriodStatus,
    val closedAt: String? = null,
    val closingJournalId: String? = null,
    val notes: String? = null,
)

@Serializable
data class CreateAccountingPeriodRequest(
    val fiscalYear: Int,
    val periodMonth: Int,
    val notes: String? = null,
)

@Serializable
data class CloseAccountingPeriodRequest(
    val branchId: String,
    val generateClosingJournal: Boolean = true,
    val notes: String? = null,
)

// --- Account Mappings ---

@Serializable
data class AccountMappingDto(
    val mappingKey: String,
    val description: String,
    val coaId: String,
    val coaCode: String,
    val coaName: String,
)

@Serializable
data class UpdateAccountMappingRequest(
    val coaId: String,
)

// --- General Journal & Double-Entry ---

@Serializable
data class JournalLineRequest(
    val coaId: String,
    val debit: Money = Money.ZERO,
    val credit: Money = Money.ZERO,
    val description: String? = null,
)

@Serializable
data class CreateJournalEntryRequest(
    val branchId: String,
    val entryDate: String,
    val description: String,
    val cashFlowCategory: CashFlowCategory = CashFlowCategory.OPERATING,
    val lines: List<JournalLineRequest>,
)

@Serializable
data class ReverseJournalRequest(
    val reversalDate: String,
    val reason: String,
)

@Serializable
data class JournalLineDto(
    val id: String,
    val lineNo: Int,
    val coaId: String,
    val coaCode: String,
    val coaName: String,
    val accountType: AccountType,
    val description: String? = null,
    val debit: Money,
    val credit: Money,
    val isReconciled: Boolean = false,
)

@Serializable
data class JournalEntryDto(
    val id: String,
    val journalNo: String,
    val branchId: String,
    val periodCode: String,
    val entryDate: String,
    val sourceType: JournalSourceType,
    val sourceId: String? = null,
    val sourceNo: String? = null,
    val cashFlowCategory: CashFlowCategory,
    val description: String,
    val status: JournalStatus,
    val totalDebit: Money,
    val totalCredit: Money,
    val reversedJournalId: String? = null,
    val reversedByJournalId: String? = null,
    val lines: List<JournalLineDto> = emptyList(),
)

// --- Cash & Bank Management ---

@Serializable
data class CashBankAccountDto(
    val id: String,
    val branchId: String,
    val code: String,
    val name: String,
    val accountType: CashBankAccountType,
    val bankName: String? = null,
    val accountNumber: String? = null,
    val coaId: String,
    val coaCode: String,
    val coaName: String,
    val openingBalance: Money,
    val currentBookBalance: Money,
    val isActive: Boolean = true,
)

@Serializable
data class CreateCashBankAccountRequest(
    val branchId: String,
    val code: String,
    val name: String,
    val accountType: CashBankAccountType,
    val bankName: String? = null,
    val accountNumber: String? = null,
    val coaId: String,
    val openingBalance: Money = Money.ZERO,
    val openingDate: String? = null,
)

@Serializable
data class CreateCashBankTxRequest(
    val branchId: String,
    val txType: CashBankTxType,
    val cashBankAccountId: String,
    val counterAccountId: String? = null,
    val counterCoaId: String? = null,
    val txDate: String,
    val amount: Money,
    val cashFlowCategory: CashFlowCategory = CashFlowCategory.OPERATING,
    val referenceNo: String? = null,
    val description: String,
)

@Serializable
data class CashBankTransactionDto(
    val id: String,
    val txNo: String,
    val branchId: String,
    val txType: CashBankTxType,
    val cashBankAccountId: String,
    val cashBankAccountName: String,
    val counterAccountId: String? = null,
    val counterCoaId: String,
    val txDate: String,
    val amount: Money,
    val cashFlowCategory: CashFlowCategory,
    val referenceNo: String? = null,
    val description: String,
    val journalEntryId: String,
    val journalNo: String,
)

// --- Bank Reconciliation ---

@Serializable
data class UnreconciledBankLineDto(
    val journalLineId: String,
    val journalEntryId: String,
    val journalNo: String,
    val entryDate: String,
    val description: String,
    val debit: Money,
    val credit: Money,
    val signedAmount: Money,
)

@Serializable
data class CreateBankReconciliationRequest(
    val cashBankAccountId: String,
    val statementDate: String,
    val statementBalance: Money,
    val matchedJournalLineIds: List<String>,
    val finalize: Boolean = true,
    val notes: String? = null,
)

@Serializable
data class BankReconciliationDto(
    val id: String,
    val reconciliationNo: String,
    val branchId: String,
    val cashBankAccountId: String,
    val accountName: String,
    val statementDate: String,
    val statementBalance: Money,
    val bookBalance: Money,
    val clearedBalance: Money,
    val outstandingDeposits: Money,
    val outstandingWithdrawals: Money,
    val difference: Money,
    val matchedLineCount: Int,
    val status: ReconciliationStatus,
    val notes: String? = null,
)

// --- Tax Management (PPN / Faktur Pajak) ---

@Serializable
data class TaxInvoiceDto(
    val id: String,
    val taxInvoiceNo: String,
    val taxType: TaxInvoiceType,
    val branchId: String,
    val partnerName: String,
    val partnerNpwp: String? = null,
    val sourceType: String,
    val sourceNo: String,
    val taxDate: String,
    val dppAmount: Money,
    val ppnRatePercent: String,
    val ppnAmount: Money,
    val status: TaxInvoiceStatus,
)

@Serializable
data class CreateTaxInvoiceRequest(
    val branchId: String,
    val taxType: TaxInvoiceType,
    val taxInvoiceNo: String,
    val partnerName: String,
    val partnerNpwp: String? = null,
    val taxDate: String,
    val dppAmount: Money,
    val ppnRatePercent: String = "11",
)

@Serializable
data class TaxSummaryReportDto(
    val dateFrom: String,
    val dateTo: String,
    val totalInputDpp: Money,
    val totalInputPpn: Money,
    val totalOutputDpp: Money,
    val totalOutputPpn: Money,
    val netPpnPayable: Money,
    val glInputPpnBalance: Money,
    val glOutputPpnBalance: Money,
    val inputInvoiceCount: Int,
    val outputInvoiceCount: Int,
)

// --- Financial Reports (GL, Trial Balance, Balance Sheet, P&L, Cash Flow) ---

@Serializable
data class GeneralLedgerEntryDto(
    val journalEntryId: String,
    val journalNo: String,
    val entryDate: String,
    val sourceType: JournalSourceType,
    val sourceNo: String? = null,
    val description: String,
    val debit: Money,
    val credit: Money,
    val runningBalance: Money,
)

@Serializable
data class GeneralLedgerReportDto(
    val coaId: String,
    val coaCode: String,
    val coaName: String,
    val accountType: AccountType,
    val normalBalance: NormalBalance,
    val dateFrom: String,
    val dateTo: String,
    val openingBalance: Money,
    val totalDebit: Money,
    val totalCredit: Money,
    val endingBalance: Money,
    val entries: List<GeneralLedgerEntryDto>,
)

@Serializable
data class TrialBalanceRowDto(
    val coaId: String,
    val coaCode: String,
    val coaName: String,
    val accountType: AccountType,
    val normalBalance: NormalBalance,
    val openingDebit: Money,
    val openingCredit: Money,
    val periodDebit: Money,
    val periodCredit: Money,
    val endingDebit: Money,
    val endingCredit: Money,
)

@Serializable
data class TrialBalanceReportDto(
    val dateFrom: String,
    val dateTo: String,
    val totalOpeningDebit: Money,
    val totalOpeningCredit: Money,
    val totalPeriodDebit: Money,
    val totalPeriodCredit: Money,
    val totalEndingDebit: Money,
    val totalEndingCredit: Money,
    val balanced: Boolean,
    val rows: List<TrialBalanceRowDto>,
)

@Serializable
data class FinancialStatementLineDto(
    val coaId: String,
    val coaCode: String,
    val coaName: String,
    val accountType: AccountType,
    val amount: Money,
)

@Serializable
data class BalanceSheetReportDto(
    val asOfDate: String,
    val assets: List<FinancialStatementLineDto>,
    val liabilities: List<FinancialStatementLineDto>,
    val equity: List<FinancialStatementLineDto>,
    val currentNetIncome: Money,
    val totalAssets: Money,
    val totalLiabilities: Money,
    val totalEquity: Money,
    val totalLiabilitiesAndEquity: Money,
    val balanced: Boolean,
)

@Serializable
data class ProfitAndLossReportDto(
    val dateFrom: String,
    val dateTo: String,
    val revenueLines: List<FinancialStatementLineDto>,
    val cogsLines: List<FinancialStatementLineDto>,
    val expenseLines: List<FinancialStatementLineDto>,
    val netRevenue: Money,
    val totalCogs: Money,
    val grossProfit: Money,
    val grossMarginPercent: String,
    val totalExpenses: Money,
    val netProfit: Money,
)

@Serializable
data class CashFlowItemDto(
    val label: String,
    val amount: Money,
)

@Serializable
data class CashFlowStatementDto(
    val dateFrom: String,
    val dateTo: String,
    val openingCashBalance: Money,
    val operatingItems: List<CashFlowItemDto>,
    val netOperatingCash: Money,
    val investingItems: List<CashFlowItemDto>,
    val netInvestingCash: Money,
    val financingItems: List<CashFlowItemDto>,
    val netFinancingCash: Money,
    val netCashChange: Money,
    val endingCashBalance: Money,
    val glCashEndingBalance: Money,
    val reconciledWithGl: Boolean,
)
