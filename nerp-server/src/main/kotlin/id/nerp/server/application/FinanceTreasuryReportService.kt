package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.DoubleEntryLine
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.BalanceSheetReportDto
import id.nerp.shared.dto.BankReconciliationDto
import id.nerp.shared.dto.CashBankAccountDto
import id.nerp.shared.dto.CashBankAccountType
import id.nerp.shared.dto.CashBankTransactionDto
import id.nerp.shared.dto.CashBankTxType
import id.nerp.shared.dto.CashFlowCategory
import id.nerp.shared.dto.CashFlowItemDto
import id.nerp.shared.dto.CashFlowStatementDto
import id.nerp.shared.dto.CreateBankReconciliationRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCashBankTxRequest
import id.nerp.shared.dto.CreateTaxInvoiceRequest
import id.nerp.shared.dto.FinancialStatementLineDto
import id.nerp.shared.dto.GeneralLedgerEntryDto
import id.nerp.shared.dto.GeneralLedgerReportDto
import id.nerp.shared.dto.JournalSourceType
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.ProfitAndLossReportDto
import id.nerp.shared.dto.ReconciliationStatus
import id.nerp.shared.dto.TaxInvoiceDto
import id.nerp.shared.dto.TaxInvoiceStatus
import id.nerp.shared.dto.TaxInvoiceType
import id.nerp.shared.dto.TaxSummaryReportDto
import id.nerp.shared.dto.TrialBalanceReportDto
import id.nerp.shared.dto.TrialBalanceRowDto
import id.nerp.shared.dto.UnreconciledBankLineDto
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.math.RoundingMode
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.UUID

/**
 * Module 08 — Treasury (Cash/Bank Management, Cash In/Out/Transfer, Bank Reconciliation),
 * Tax Management (PPN Masukan/Keluaran), and Financial Statements
 * (General Ledger, Trial Balance, Balance Sheet, Profit & Loss, Cash Flow Statement).
 */
class FinanceTreasuryReportService(
    private val tx: JooqTransactionManager,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val accountingService: AccountingService,
    private val idempotencyService: IdempotencyService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    // =========================================================================
    // 1. Cash & Bank Accounts
    // =========================================================================

    fun listCashBankAccounts(principal: AuthPrincipal, branchId: String? = null): List<CashBankAccountDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "cba.branch_id", where, args)

        return tx.dsl().fetch(
            """
            SELECT cba.id, cba.branch_id, cba.code, cba.name, cba.account_type, cba.bank_name,
                   cba.account_number, cba.coa_id, coa.code AS coa_code, coa.name AS coa_name,
                   cba.opening_balance, cba.is_active,
                   COALESCE((
                       SELECT SUM(jl.debit - jl.credit)
                       FROM journal_lines jl
                       JOIN journal_entries je ON je.id = jl.journal_entry_id
                       WHERE jl.coa_id = cba.coa_id AND je.branch_id = cba.branch_id
                   ), 0) AS gl_balance
            FROM cash_bank_accounts cba
            JOIN chart_of_accounts coa ON coa.id = cba.coa_id
            $where
            ORDER BY cba.account_type ASC, cba.code ASC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            CashBankAccountDto(
                id = r.get("id", UUID::class.java).toString(),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                code = r.get("code", String::class.java),
                name = r.get("name", String::class.java),
                accountType = CashBankAccountType.valueOf(r.get("account_type", String::class.java)),
                bankName = r.get("bank_name", String::class.java),
                accountNumber = r.get("account_number", String::class.java),
                coaId = r.get("coa_id", UUID::class.java).toString(),
                coaCode = r.get("coa_code", String::class.java),
                coaName = r.get("coa_name", String::class.java),
                openingBalance = Money.of(r.get("opening_balance", BigDecimal::class.java)),
                currentBookBalance = Money.of(r.get("gl_balance", BigDecimal::class.java)),
                isActive = r.get("is_active", Boolean::class.java) ?: true,
            )
        }
    }

    fun createCashBankAccount(req: CreateCashBankAccountRequest, ctx: RequestContext): CashBankAccountDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val coaId = parseUuid(req.coaId, "coaId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.code.isBlank() || req.name.isBlank()) throw ValidationException("Kode dan nama akun kas/bank wajib diisi.")
        if (req.openingBalance.isNegative) throw ValidationException("Saldo awal tidak boleh negatif.")

        return tx.inTransaction {
            val cleanCode = req.code.trim().uppercase()
            val dup = tx.dsl().fetchOne("SELECT id FROM cash_bank_accounts WHERE code = ?", cleanCode)
            if (dup != null) throw ConflictException(message = "Kode akun kas/bank '$cleanCode' sudah digunakan.")

            val coa = tx.dsl().fetchOne(
                "SELECT code, name, account_type, is_postable, is_active FROM chart_of_accounts WHERE id = ? AND deleted_at IS NULL",
                coaId,
            ) ?: throw NotFoundException("Akun CoA tidak ditemukan.")
            if (coa.get("account_type", String::class.java) != AccountType.ASSET.name || coa.get("is_postable", Boolean::class.java) != true) {
                throw ValidationException("Akun kas/bank wajib tertaut ke akun CoA bertipe ASSET yang postable.")
            }

            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO cash_bank_accounts (
                    id, branch_id, code, name, account_type, bank_name, account_number, coa_id, opening_balance, is_active, created_at, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, TRUE, NOW(), ?)
                """.trimIndent(),
                id, branchId, cleanCode, req.name.trim(), req.accountType.name, req.bankName,
                req.accountNumber, coaId, req.openingBalance.normalized, principal.userId,
            )

            // Post opening balance journal if openingBalance > 0 so GL and CashBook stay 100% synced
            if (req.openingBalance.isPositive) {
                val openingDate = req.openingDate?.takeIf { it.isNotBlank() }?.let { parseDate(it, "openingDate") } ?: LocalDate.now()
                val equityCoa = accountingService.resolveMappedCoaId("OPENING_EQUITY").toString()
                accountingService.postJournalInCurrentTx(
                    branchId = branchId,
                    entryDate = openingDate,
                    sourceType = JournalSourceType.OPENING_BALANCE,
                    sourceId = id,
                    sourceNo = cleanCode,
                    cashFlowCategory = CashFlowCategory.FINANCING,
                    description = "Saldo Awal Kas/Bank ${req.name.trim()} ($cleanCode)",
                    lines = listOf(
                        DoubleEntryLine(coaId.toString(), debit = req.openingBalance, description = "Saldo Awal $cleanCode"),
                        DoubleEntryLine(equityCoa, credit = req.openingBalance, description = "Modal / Saldo Awal $cleanCode"),
                    ),
                    ctx = ctx,
                )
            }

            val glBalance = tx.dsl().fetchOne(
                """
                SELECT COALESCE(SUM(jl.debit - jl.credit), 0)
                FROM journal_lines jl
                JOIN journal_entries je ON je.id = jl.journal_entry_id
                WHERE jl.coa_id = ? AND je.branch_id = ?
                """.trimIndent(),
                coaId, branchId,
            )!!.get(0, BigDecimal::class.java)

            val dto = CashBankAccountDto(
                id = id.toString(),
                branchId = branchId.toString(),
                code = cleanCode,
                name = req.name.trim(),
                accountType = req.accountType,
                bankName = req.bankName,
                accountNumber = req.accountNumber,
                coaId = coaId.toString(),
                coaCode = coa.get("code", String::class.java),
                coaName = coa.get("name", String::class.java),
                openingBalance = req.openingBalance,
                currentBookBalance = Money.of(glBalance),
                isActive = true,
            )
            appendAudit(ctx, "FINANCE_CASH_ACCOUNT", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 2. Cash In / Cash Out / Bank Transfer (Auto-Journal + Idempotency)
    // =========================================================================

    fun listCashBankTransactions(principal: AuthPrincipal, branchId: String? = null): List<CashBankTransactionDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "t.branch_id", where, args)

        return tx.dsl().fetch(
            """
            SELECT t.id, t.tx_no, t.branch_id, t.tx_type, t.cash_bank_account_id, cba.name AS acc_name,
                   t.counter_account_id, t.counter_coa_id, t.tx_date, t.amount, t.cash_flow_category,
                   t.reference_no, t.description, t.journal_entry_id, je.journal_no
            FROM cash_bank_transactions t
            JOIN cash_bank_accounts cba ON cba.id = t.cash_bank_account_id
            JOIN journal_entries je ON je.id = t.journal_entry_id
            $where
            ORDER BY t.tx_date DESC, t.created_at DESC
            LIMIT 200
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            CashBankTransactionDto(
                id = r.get("id", UUID::class.java).toString(),
                txNo = r.get("tx_no", String::class.java),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                txType = CashBankTxType.valueOf(r.get("tx_type", String::class.java)),
                cashBankAccountId = r.get("cash_bank_account_id", UUID::class.java).toString(),
                cashBankAccountName = r.get("acc_name", String::class.java),
                counterAccountId = r.get("counter_account_id", UUID::class.java)?.toString(),
                counterCoaId = r.get("counter_coa_id", UUID::class.java).toString(),
                txDate = r.get("tx_date", LocalDate::class.java).toString(),
                amount = Money.of(r.get("amount", BigDecimal::class.java)),
                cashFlowCategory = CashFlowCategory.valueOf(r.get("cash_flow_category", String::class.java)),
                referenceNo = r.get("reference_no", String::class.java),
                description = r.get("description", String::class.java),
                journalEntryId = r.get("journal_entry_id", UUID::class.java).toString(),
                journalNo = r.get("journal_no", String::class.java),
            )
        }
    }

    fun createCashBankTransaction(
        req: CreateCashBankTxRequest,
        idempotencyKey: String?,
        ctx: RequestContext,
    ): CashBankTransactionDto {
        val principal = requireNotNull(ctx.principal)
        return idempotencyService.execute(
            idempotencyKey = idempotencyKey,
            userId = principal.userId,
            endpoint = "POST:/api/v1/finance/cash-transactions",
            canonicalPayload = json.encodeToString(req),
            serializer = CashBankTransactionDto.serializer(),
        ) {
            executeCashBankTx(req, ctx)
        }
    }

    private fun executeCashBankTx(req: CreateCashBankTxRequest, ctx: RequestContext): CashBankTransactionDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val accountId = parseUuid(req.cashBankAccountId, "cashBankAccountId")
        val txDate = parseDate(req.txDate, "txDate")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (!req.amount.isPositive) throw ValidationException("Nominal transaksi kas/bank harus lebih besar dari nol.")
        if (req.description.isBlank()) throw ValidationException("Deskripsi transaksi wajib diisi.")

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val mainAcc = tx.dsl().fetchOne(
                "SELECT id, branch_id, name, coa_id, is_active FROM cash_bank_accounts WHERE id = ?",
                accountId,
            ) ?: throw NotFoundException("Akun kas/bank tidak ditemukan.")
            if (mainAcc.get("branch_id", UUID::class.java) != branchId) {
                throw ValidationException("Akun kas/bank tidak berada pada cabang yang dipilih.")
            }
            val mainCoaId = mainAcc.get("coa_id", UUID::class.java)
            val mainAccName = mainAcc.get("name", String::class.java)

            val counterAccId: UUID?
            val counterCoaId: UUID
            val prefix: String
            val journalSource: JournalSourceType
            val lines: List<DoubleEntryLine>

            when (req.txType) {
                CashBankTxType.CASH_IN -> {
                    counterAccId = null
                    counterCoaId = parseUuid(req.counterCoaId ?: "", "counterCoaId")
                    prefix = "CIN"
                    journalSource = JournalSourceType.CASH_IN
                    lines = listOf(
                        DoubleEntryLine(mainCoaId.toString(), debit = req.amount, description = req.description.trim()),
                        DoubleEntryLine(counterCoaId.toString(), credit = req.amount, description = req.description.trim()),
                    )
                }
                CashBankTxType.CASH_OUT -> {
                    counterAccId = null
                    counterCoaId = parseUuid(req.counterCoaId ?: "", "counterCoaId")
                    prefix = "COUT"
                    journalSource = JournalSourceType.CASH_OUT
                    lines = listOf(
                        DoubleEntryLine(counterCoaId.toString(), debit = req.amount, description = req.description.trim()),
                        DoubleEntryLine(mainCoaId.toString(), credit = req.amount, description = req.description.trim()),
                    )
                }
                CashBankTxType.BANK_TRANSFER -> {
                    val dstId = parseUuid(req.counterAccountId ?: "", "counterAccountId")
                    if (dstId == accountId) throw ValidationException("Akun asal dan akun tujuan transfer tidak boleh sama.")
                    val dstAcc = tx.dsl().fetchOne(
                        "SELECT id, coa_id FROM cash_bank_accounts WHERE id = ?",
                        dstId,
                    ) ?: throw NotFoundException("Akun tujuan transfer tidak ditemukan.")
                    counterAccId = dstId
                    counterCoaId = dstAcc.get("coa_id", UUID::class.java)
                    prefix = "BTR"
                    journalSource = JournalSourceType.BANK_TRANSFER
                    lines = listOf(
                        DoubleEntryLine(counterCoaId.toString(), debit = req.amount, description = "Transfer Masuk: ${req.description.trim()}"),
                        DoubleEntryLine(mainCoaId.toString(), credit = req.amount, description = "Transfer Keluar: ${req.description.trim()}"),
                    )
                }
            }

            val periodYm = txDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, prefix, periodYm)
            val txNo = "$prefix/${branch.code}/$periodYm/%06d".format(seq)
            val txId = UUID.randomUUID()

            val journal = accountingService.postJournalInCurrentTx(
                branchId = branchId,
                entryDate = txDate,
                sourceType = journalSource,
                sourceId = txId,
                sourceNo = txNo,
                cashFlowCategory = req.cashFlowCategory,
                description = "${req.txType.name} $txNo — ${req.description.trim()}",
                lines = lines,
                ctx = ctx,
            )

            tx.dsl().execute(
                """
                INSERT INTO cash_bank_transactions (
                    id, tx_no, branch_id, tx_type, cash_bank_account_id, counter_account_id, counter_coa_id,
                    tx_date, amount, cash_flow_category, reference_no, description, journal_entry_id, created_at, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                """.trimIndent(),
                txId, txNo, branchId, req.txType.name, accountId, counterAccId, counterCoaId,
                txDate, req.amount.normalized, req.cashFlowCategory.name, req.referenceNo,
                req.description.trim(), UUID.fromString(journal.id), principal.userId,
            )

            val dto = CashBankTransactionDto(
                id = txId.toString(),
                txNo = txNo,
                branchId = branchId.toString(),
                txType = req.txType,
                cashBankAccountId = accountId.toString(),
                cashBankAccountName = mainAccName,
                counterAccountId = counterAccId?.toString(),
                counterCoaId = counterCoaId.toString(),
                txDate = txDate.toString(),
                amount = req.amount,
                cashFlowCategory = req.cashFlowCategory,
                referenceNo = req.referenceNo,
                description = req.description.trim(),
                journalEntryId = journal.id,
                journalNo = journal.journalNo,
            )
            appendAudit(ctx, "FINANCE_CASH_TX", "POST", txId.toString(), json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 3. Bank Reconciliation
    // =========================================================================

    fun listUnreconciledBankLines(
        principal: AuthPrincipal,
        cashBankAccountId: String,
        asOfDateStr: String?,
    ): List<UnreconciledBankLineDto> {
        val accId = parseUuid(cashBankAccountId, "cashBankAccountId")
        val asOf = asOfDateStr?.takeIf { it.isNotBlank() }?.let { parseDate(it, "asOfDate") } ?: LocalDate.now()
        val acc = tx.dsl().fetchOne("SELECT branch_id, coa_id FROM cash_bank_accounts WHERE id = ?", accId)
            ?: throw NotFoundException("Akun kas/bank tidak ditemukan.")
        val branchId = acc.get("branch_id", UUID::class.java)
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        val coaId = acc.get("coa_id", UUID::class.java)

        return tx.dsl().fetch(
            """
            SELECT jl.id, je.id AS je_id, je.journal_no, je.entry_date,
                   COALESCE(jl.description, je.description) AS line_desc, jl.debit, jl.credit
            FROM journal_lines jl
            JOIN journal_entries je ON je.id = jl.journal_entry_id
            WHERE jl.coa_id = ? AND je.branch_id = ? AND je.entry_date <= ? AND jl.is_reconciled = FALSE
            ORDER BY je.entry_date ASC, je.journal_no ASC
            """.trimIndent(),
            coaId, branchId, asOf,
        ).map { r ->
            val debit = r.get("debit", BigDecimal::class.java)
            val credit = r.get("credit", BigDecimal::class.java)
            UnreconciledBankLineDto(
                journalLineId = r.get("id", UUID::class.java).toString(),
                journalEntryId = r.get("je_id", UUID::class.java).toString(),
                journalNo = r.get("journal_no", String::class.java),
                entryDate = r.get("entry_date", LocalDate::class.java).toString(),
                description = r.get("line_desc", String::class.java),
                debit = Money.of(debit),
                credit = Money.of(credit),
                signedAmount = Money.of(debit.subtract(credit)),
            )
        }
    }

    fun listReconciliations(principal: AuthPrincipal, branchId: String? = null): List<BankReconciliationDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "br.branch_id", where, args)

        return tx.dsl().fetch(
            """
            SELECT br.id, br.reconciliation_no, br.branch_id, br.cash_bank_account_id, cba.name AS acc_name,
                   br.statement_date, br.statement_balance, br.book_balance, br.cleared_balance,
                   br.outstanding_deposits, br.outstanding_withdrawals, br.difference, br.status, br.notes,
                   (SELECT COUNT(*) FROM bank_reconciliation_items bri WHERE bri.reconciliation_id = br.id) AS item_cnt
            FROM bank_reconciliations br
            JOIN cash_bank_accounts cba ON cba.id = br.cash_bank_account_id
            $where
            ORDER BY br.statement_date DESC, br.created_at DESC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            BankReconciliationDto(
                id = r.get("id", UUID::class.java).toString(),
                reconciliationNo = r.get("reconciliation_no", String::class.java),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                cashBankAccountId = r.get("cash_bank_account_id", UUID::class.java).toString(),
                accountName = r.get("acc_name", String::class.java),
                statementDate = r.get("statement_date", LocalDate::class.java).toString(),
                statementBalance = Money.of(r.get("statement_balance", BigDecimal::class.java)),
                bookBalance = Money.of(r.get("book_balance", BigDecimal::class.java)),
                clearedBalance = Money.of(r.get("cleared_balance", BigDecimal::class.java)),
                outstandingDeposits = Money.of(r.get("outstanding_deposits", BigDecimal::class.java)),
                outstandingWithdrawals = Money.of(r.get("outstanding_withdrawals", BigDecimal::class.java)),
                difference = Money.of(r.get("difference", BigDecimal::class.java)),
                matchedLineCount = r.get("item_cnt", Long::class.java).toInt(),
                status = ReconciliationStatus.valueOf(r.get("status", String::class.java)),
                notes = r.get("notes", String::class.java),
            )
        }
    }

    fun createBankReconciliation(req: CreateBankReconciliationRequest, ctx: RequestContext): BankReconciliationDto {
        val principal = requireNotNull(ctx.principal)
        val accId = parseUuid(req.cashBankAccountId, "cashBankAccountId")
        val stmtDate = parseDate(req.statementDate, "statementDate")
        val matchedIds = req.matchedJournalLineIds.map { parseUuid(it, "matchedJournalLineIds") }.distinct()

        return tx.inTransaction {
            val acc = tx.dsl().fetchOne(
                "SELECT branch_id, name, coa_id FROM cash_bank_accounts WHERE id = ?",
                accId,
            ) ?: throw NotFoundException("Akun kas/bank tidak ditemukan.")
            val branchId = acc.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
            val coaId = acc.get("coa_id", UUID::class.java)
            val accName = acc.get("name", String::class.java)

            // Fetch all journal lines for this bank CoA up to statementDate
            val allLines = tx.dsl().fetch(
                """
                SELECT jl.id, jl.debit, jl.credit, jl.is_reconciled
                FROM journal_lines jl
                JOIN journal_entries je ON je.id = jl.journal_entry_id
                WHERE jl.coa_id = ? AND je.branch_id = ? AND je.entry_date <= ?
                FOR UPDATE OF jl
                """.trimIndent(),
                coaId, branchId, stmtDate,
            )

            val lineMap = allLines.associateBy { it.get("id", UUID::class.java) }
            for (mid in matchedIds) {
                val target = lineMap[mid]
                    ?: throw ValidationException("Baris jurnal '$mid' tidak ditemukan pada akun bank ini s/d $stmtDate.")
                if (target.get("is_reconciled", Boolean::class.java) == true) {
                    throw ConflictException(message = "Baris jurnal '$mid' sudah direkonsiliasi sebelumnya.")
                }
            }
            val matchedSet = matchedIds.toSet()

            var bookBalance = BigDecimal.ZERO
            var clearedBalance = BigDecimal.ZERO
            var outstandingDeposits = BigDecimal.ZERO
            var outstandingWithdrawals = BigDecimal.ZERO

            for (r in allLines) {
                val lid = r.get("id", UUID::class.java)
                val debit = r.get("debit", BigDecimal::class.java)
                val credit = r.get("credit", BigDecimal::class.java)
                val signed = debit.subtract(credit)
                bookBalance = bookBalance.add(signed)

                val alreadyCleared = r.get("is_reconciled", Boolean::class.java) == true
                if (alreadyCleared || lid in matchedSet) {
                    clearedBalance = clearedBalance.add(signed)
                } else {
                    if (debit > BigDecimal.ZERO) outstandingDeposits = outstandingDeposits.add(debit)
                    if (credit > BigDecimal.ZERO) outstandingWithdrawals = outstandingWithdrawals.add(credit)
                }
            }

            // difference = clearedBalance - statementBalance (equivalently bookBalance - (statementBalance + deposits - withdrawals))
            val difference = clearedBalance.subtract(req.statementBalance.normalized).setScale(4, RoundingMode.HALF_UP)
            val status = if (req.finalize) {
                if (difference.compareTo(BigDecimal.ZERO) != 0) {
                    throw DomainException(
                        errorCode = ErrorCode.RECONCILIATION_UNBALANCED,
                        httpStatus = 422,
                        message = "Rekonsiliasi bank belum seimbang: selisih sebesar $difference (Cleared=$clearedBalance vs Statement=${req.statementBalance.normalized}).",
                    )
                }
                ReconciliationStatus.RECONCILED
            } else {
                ReconciliationStatus.DRAFT
            }

            val branch = branchRepo.findById(branchId)!!
            val periodYm = stmtDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "REC", periodYm)
            val recNo = "REC/${branch.code}/$periodYm/%06d".format(seq)
            val recId = UUID.randomUUID()

            tx.dsl().execute(
                """
                INSERT INTO bank_reconciliations (
                    id, reconciliation_no, branch_id, cash_bank_account_id, statement_date,
                    statement_balance, book_balance, cleared_balance, outstanding_deposits,
                    outstanding_withdrawals, difference, status, notes, created_at, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                """.trimIndent(),
                recId, recNo, branchId, accId, stmtDate,
                req.statementBalance.normalized, bookBalance.setScale(4, RoundingMode.HALF_UP),
                clearedBalance.setScale(4, RoundingMode.HALF_UP),
                outstandingDeposits.setScale(4, RoundingMode.HALF_UP),
                outstandingWithdrawals.setScale(4, RoundingMode.HALF_UP),
                difference, status.name, req.notes, principal.userId,
            )

            for (mid in matchedIds) {
                val r = lineMap[mid]!!
                val signed = r.get("debit", BigDecimal::class.java).subtract(r.get("credit", BigDecimal::class.java))
                tx.dsl().execute(
                    "INSERT INTO bank_reconciliation_items (id, reconciliation_id, journal_line_id, amount_signed) VALUES (?, ?, ?, ?)",
                    UUID.randomUUID(), recId, mid, signed.setScale(4, RoundingMode.HALF_UP),
                )
                if (status == ReconciliationStatus.RECONCILED) {
                    tx.dsl().execute(
                        "UPDATE journal_lines SET is_reconciled = TRUE, reconciled_at = NOW() WHERE id = ?",
                        mid,
                    )
                }
            }

            val dto = BankReconciliationDto(
                id = recId.toString(),
                reconciliationNo = recNo,
                branchId = branchId.toString(),
                cashBankAccountId = accId.toString(),
                accountName = accName,
                statementDate = stmtDate.toString(),
                statementBalance = req.statementBalance,
                bookBalance = Money.of(bookBalance),
                clearedBalance = Money.of(clearedBalance),
                outstandingDeposits = Money.of(outstandingDeposits),
                outstandingWithdrawals = Money.of(outstandingWithdrawals),
                difference = Money.of(difference),
                matchedLineCount = matchedIds.size,
                status = status,
                notes = req.notes,
            )
            appendAudit(ctx, "FINANCE_RECONCILIATION", status.name, recId.toString(), json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 4. Tax Management (PPN Masukan / PPN Keluaran / Faktur Pajak)
    // =========================================================================

    fun listTaxInvoices(
        principal: AuthPrincipal,
        branchId: String? = null,
        taxType: String? = null,
        dateFrom: String? = null,
        dateTo: String? = null,
    ): List<TaxInvoiceDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        applyBranchFilter(principal, branchId, "branch_id", where, args)
        if (!taxType.isNullOrBlank()) {
            where.append("AND tax_type = ? ")
            args.add(taxType.trim().uppercase())
        }
        if (!dateFrom.isNullOrBlank()) {
            where.append("AND tax_date >= ? ")
            args.add(parseDate(dateFrom, "dateFrom"))
        }
        if (!dateTo.isNullOrBlank()) {
            where.append("AND tax_date <= ? ")
            args.add(parseDate(dateTo, "dateTo"))
        }

        return tx.dsl().fetch(
            """
            SELECT id, tax_invoice_no, tax_type, branch_id, partner_name, partner_npwp,
                   source_type, source_no, tax_date, dpp_amount, ppn_rate_percent, ppn_amount, status
            FROM tax_invoices
            $where
            ORDER BY tax_date DESC, created_at DESC
            LIMIT 200
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            TaxInvoiceDto(
                id = r.get("id", UUID::class.java).toString(),
                taxInvoiceNo = r.get("tax_invoice_no", String::class.java),
                taxType = TaxInvoiceType.valueOf(r.get("tax_type", String::class.java)),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                partnerName = r.get("partner_name", String::class.java),
                partnerNpwp = r.get("partner_npwp", String::class.java),
                sourceType = r.get("source_type", String::class.java),
                sourceNo = r.get("source_no", String::class.java),
                taxDate = r.get("tax_date", LocalDate::class.java).toString(),
                dppAmount = Money.of(r.get("dpp_amount", BigDecimal::class.java)),
                ppnRatePercent = r.get("ppn_rate_percent", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                ppnAmount = Money.of(r.get("ppn_amount", BigDecimal::class.java)),
                status = TaxInvoiceStatus.valueOf(r.get("status", String::class.java)),
            )
        }
    }

    fun createManualTaxInvoice(req: CreateTaxInvoiceRequest, ctx: RequestContext): TaxInvoiceDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.taxInvoiceNo.isBlank() || req.partnerName.isBlank()) {
            throw ValidationException("Nomor faktur pajak dan nama lawan transaksi wajib diisi.")
        }
        val taxDate = parseDate(req.taxDate, "taxDate")
        val rate = runCatching { BigDecimal(req.ppnRatePercent.trim()) }.getOrElse {
            throw ValidationException("Tarif PPN tidak valid.")
        }
        val ppnAmt = req.dppAmount.percentage(rate)

        return tx.inTransaction {
            accountingService.ensurePeriodOpenInTx(taxDate)
            val id = accountingService.recordTaxInvoiceInTx(
                taxInvoiceNo = req.taxInvoiceNo.trim(),
                taxType = req.taxType,
                branchId = branchId,
                partnerName = req.partnerName.trim(),
                partnerNpwp = req.partnerNpwp?.trim(),
                sourceType = "MANUAL",
                sourceId = null,
                sourceNo = req.taxInvoiceNo.trim(),
                taxDate = taxDate,
                dppAmount = req.dppAmount,
                ppnAmount = ppnAmt,
                ppnRatePercent = rate,
                actorId = principal.userId,
            )
            val dto = TaxInvoiceDto(
                id = id.toString(),
                taxInvoiceNo = req.taxInvoiceNo.trim(),
                taxType = req.taxType,
                branchId = branchId.toString(),
                partnerName = req.partnerName.trim(),
                partnerNpwp = req.partnerNpwp?.trim(),
                sourceType = "MANUAL",
                sourceNo = req.taxInvoiceNo.trim(),
                taxDate = taxDate.toString(),
                dppAmount = req.dppAmount,
                ppnRatePercent = rate.stripTrailingZeros().toPlainString(),
                ppnAmount = ppnAmt,
                status = TaxInvoiceStatus.RECORDED,
            )
            appendAudit(ctx, "FINANCE_TAX", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun getTaxSummaryReport(
        principal: AuthPrincipal,
        branchId: String?,
        dateFromStr: String,
        dateToStr: String,
    ): TaxSummaryReportDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        val invoices = listTaxInvoices(principal, branchId, null, from.toString(), to.toString())

        val inputs = invoices.filter { it.taxType == TaxInvoiceType.INPUT_VAT }
        val outputs = invoices.filter { it.taxType == TaxInvoiceType.OUTPUT_VAT }
        val totalInputDpp = inputs.fold(Money.ZERO) { acc, i -> acc + i.dppAmount }
        val totalInputPpn = inputs.fold(Money.ZERO) { acc, i -> acc + i.ppnAmount }
        val totalOutputDpp = outputs.fold(Money.ZERO) { acc, i -> acc + i.dppAmount }
        val totalOutputPpn = outputs.fold(Money.ZERO) { acc, i -> acc + i.ppnAmount }

        val ppnInCoa = accountingService.resolveMappedCoaId("PPN_INPUT")
        val ppnOutCoa = accountingService.resolveMappedCoaId("PPN_OUTPUT")

        val argsIn = mutableListOf<Any>(ppnInCoa, from, to)
        val whereIn = StringBuilder("WHERE jl.coa_id = ? AND je.entry_date BETWEEN ? AND ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", whereIn, argsIn)
        val glInput = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(jl.debit - jl.credit), 0) FROM journal_lines jl JOIN journal_entries je ON je.id = jl.journal_entry_id $whereIn",
            *argsIn.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        val argsOut = mutableListOf<Any>(ppnOutCoa, from, to)
        val whereOut = StringBuilder("WHERE jl.coa_id = ? AND je.entry_date BETWEEN ? AND ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", whereOut, argsOut)
        val glOutput = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(jl.credit - jl.debit), 0) FROM journal_lines jl JOIN journal_entries je ON je.id = jl.journal_entry_id $whereOut",
            *argsOut.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        return TaxSummaryReportDto(
            dateFrom = from.toString(),
            dateTo = to.toString(),
            totalInputDpp = totalInputDpp,
            totalInputPpn = totalInputPpn,
            totalOutputDpp = totalOutputDpp,
            totalOutputPpn = totalOutputPpn,
            netPpnPayable = totalOutputPpn - totalInputPpn,
            glInputPpnBalance = Money.of(glInput),
            glOutputPpnBalance = Money.of(glOutput),
            inputInvoiceCount = inputs.size,
            outputInvoiceCount = outputs.size,
        )
    }

    // =========================================================================
    // 5. Financial Reports (General Ledger, Trial Balance, Balance Sheet, P&L, Cash Flow)
    // =========================================================================

    fun getGeneralLedger(
        principal: AuthPrincipal,
        coaIdStr: String,
        branchId: String?,
        dateFromStr: String,
        dateToStr: String,
    ): GeneralLedgerReportDto {
        val coaId = parseUuid(coaIdStr, "coaId")
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")

        val coa = tx.dsl().fetchOne(
            "SELECT code, name, account_type, normal_balance FROM chart_of_accounts WHERE id = ?",
            coaId,
        ) ?: throw NotFoundException("Akun CoA tidak ditemukan.")
        val normalBalance = NormalBalance.valueOf(coa.get("normal_balance", String::class.java))

        val openArgs = mutableListOf<Any>(coaId, from)
        val openWhere = StringBuilder("WHERE jl.coa_id = ? AND je.entry_date < ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", openWhere, openArgs)
        val openRow = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(jl.debit), 0) AS sd, COALESCE(SUM(jl.credit), 0) AS sc FROM journal_lines jl JOIN journal_entries je ON je.id = jl.journal_entry_id $openWhere",
            *openArgs.toTypedArray(),
        )!!
        val openDr = openRow.get("sd", BigDecimal::class.java)
        val openCr = openRow.get("sc", BigDecimal::class.java)
        val openingBalance = signedByNormal(openDr, openCr, normalBalance)

        val lineArgs = mutableListOf<Any>(coaId, from, to)
        val lineWhere = StringBuilder("WHERE jl.coa_id = ? AND je.entry_date BETWEEN ? AND ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", lineWhere, lineArgs)
        val rows = tx.dsl().fetch(
            """
            SELECT je.id, je.journal_no, je.entry_date, je.source_type, je.source_no,
                   COALESCE(jl.description, je.description) AS desc_text, jl.debit, jl.credit
            FROM journal_lines jl
            JOIN journal_entries je ON je.id = jl.journal_entry_id
            $lineWhere
            ORDER BY je.entry_date ASC, je.created_at ASC, jl.line_no ASC
            """.trimIndent(),
            *lineArgs.toTypedArray(),
        )

        var running = openingBalance
        var totalDr = BigDecimal.ZERO
        var totalCr = BigDecimal.ZERO
        val entries = rows.map { r ->
            val dr = r.get("debit", BigDecimal::class.java)
            val cr = r.get("credit", BigDecimal::class.java)
            totalDr = totalDr.add(dr)
            totalCr = totalCr.add(cr)
            running = running.add(signedByNormal(dr, cr, normalBalance))
            GeneralLedgerEntryDto(
                journalEntryId = r.get("id", UUID::class.java).toString(),
                journalNo = r.get("journal_no", String::class.java),
                entryDate = r.get("entry_date", LocalDate::class.java).toString(),
                sourceType = JournalSourceType.valueOf(r.get("source_type", String::class.java)),
                sourceNo = r.get("source_no", String::class.java),
                description = r.get("desc_text", String::class.java),
                debit = Money.of(dr),
                credit = Money.of(cr),
                runningBalance = Money.of(running),
            )
        }

        return GeneralLedgerReportDto(
            coaId = coaId.toString(),
            coaCode = coa.get("code", String::class.java),
            coaName = coa.get("name", String::class.java),
            accountType = AccountType.valueOf(coa.get("account_type", String::class.java)),
            normalBalance = normalBalance,
            dateFrom = from.toString(),
            dateTo = to.toString(),
            openingBalance = Money.of(openingBalance),
            totalDebit = Money.of(totalDr),
            totalCredit = Money.of(totalCr),
            endingBalance = Money.of(running),
            entries = entries,
        )
    }

    fun getTrialBalance(
        principal: AuthPrincipal,
        branchId: String?,
        dateFromStr: String,
        dateToStr: String,
    ): TrialBalanceReportDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")

        val args = mutableListOf<Any>(from, from, from, to, from, to, to)
        val branchClause = StringBuilder("")
        applyBranchFilter(principal, branchId, "je.branch_id", branchClause, args)

        val records = tx.dsl().fetch(
            """
            SELECT coa.id, coa.code, coa.name, coa.account_type, coa.normal_balance,
                   COALESCE(SUM(CASE WHEN je.entry_date < ? THEN jl.debit ELSE 0 END), 0) AS open_dr,
                   COALESCE(SUM(CASE WHEN je.entry_date < ? THEN jl.credit ELSE 0 END), 0) AS open_cr,
                   COALESCE(SUM(CASE WHEN je.entry_date BETWEEN ? AND ? THEN jl.debit ELSE 0 END), 0) AS per_dr,
                   COALESCE(SUM(CASE WHEN je.entry_date BETWEEN ? AND ? THEN jl.credit ELSE 0 END), 0) AS per_cr
            FROM chart_of_accounts coa
            LEFT JOIN journal_lines jl ON jl.coa_id = coa.id
            LEFT JOIN journal_entries je ON je.id = jl.journal_entry_id AND je.entry_date <= ? $branchClause
            WHERE coa.is_postable = TRUE AND coa.deleted_at IS NULL
            GROUP BY coa.id, coa.code, coa.name, coa.account_type, coa.normal_balance
            ORDER BY coa.code ASC
            """.trimIndent(),
            *args.toTypedArray(),
        )

        var totOpenDr = BigDecimal.ZERO
        var totOpenCr = BigDecimal.ZERO
        var totPerDr = BigDecimal.ZERO
        var totPerCr = BigDecimal.ZERO
        var totEndDr = BigDecimal.ZERO
        var totEndCr = BigDecimal.ZERO

        val rows = records.mapNotNull { r ->
            val oDrRaw = r.get("open_dr", BigDecimal::class.java)
            val oCrRaw = r.get("open_cr", BigDecimal::class.java)
            val pDr = r.get("per_dr", BigDecimal::class.java)
            val pCr = r.get("per_cr", BigDecimal::class.java)
            if (oDrRaw.compareTo(BigDecimal.ZERO) == 0 && oCrRaw.compareTo(BigDecimal.ZERO) == 0 &&
                pDr.compareTo(BigDecimal.ZERO) == 0 && pCr.compareTo(BigDecimal.ZERO) == 0
            ) {
                return@mapNotNull null
            }

            val openNet = oDrRaw.subtract(oCrRaw)
            val openDr = if (openNet > BigDecimal.ZERO) openNet else BigDecimal.ZERO
            val openCr = if (openNet < BigDecimal.ZERO) openNet.abs() else BigDecimal.ZERO

            val endNet = oDrRaw.add(pDr).subtract(oCrRaw.add(pCr))
            val endDr = if (endNet > BigDecimal.ZERO) endNet else BigDecimal.ZERO
            val endCr = if (endNet < BigDecimal.ZERO) endNet.abs() else BigDecimal.ZERO

            totOpenDr = totOpenDr.add(openDr)
            totOpenCr = totOpenCr.add(openCr)
            totPerDr = totPerDr.add(pDr)
            totPerCr = totPerCr.add(pCr)
            totEndDr = totEndDr.add(endDr)
            totEndCr = totEndCr.add(endCr)

            TrialBalanceRowDto(
                coaId = r.get("id", UUID::class.java).toString(),
                coaCode = r.get("code", String::class.java),
                coaName = r.get("name", String::class.java),
                accountType = AccountType.valueOf(r.get("account_type", String::class.java)),
                normalBalance = NormalBalance.valueOf(r.get("normal_balance", String::class.java)),
                openingDebit = Money.of(openDr),
                openingCredit = Money.of(openCr),
                periodDebit = Money.of(pDr),
                periodCredit = Money.of(pCr),
                endingDebit = Money.of(endDr),
                endingCredit = Money.of(endCr),
            )
        }

        val balanced = totOpenDr.compareTo(totOpenCr) == 0 &&
            totPerDr.compareTo(totPerCr) == 0 &&
            totEndDr.compareTo(totEndCr) == 0

        return TrialBalanceReportDto(
            dateFrom = from.toString(),
            dateTo = to.toString(),
            totalOpeningDebit = Money.of(totOpenDr),
            totalOpeningCredit = Money.of(totOpenCr),
            totalPeriodDebit = Money.of(totPerDr),
            totalPeriodCredit = Money.of(totPerCr),
            totalEndingDebit = Money.of(totEndDr),
            totalEndingCredit = Money.of(totEndCr),
            balanced = balanced,
            rows = rows,
        )
    }

    /**
     * Neraca (Balance Sheet) per `asOfDate`.
     * Menghitung saldo kumulatif ASSET, LIABILITY, EQUITY serta Current Net Income
     * (laba/rugi berjalan dari akun sementara yang belum ditutup ke Laba Ditahan),
     * sehingga `Total Assets == Total Liabilities + Total Equity + Current Net Income`.
     */
    fun getBalanceSheet(
        principal: AuthPrincipal,
        branchId: String?,
        asOfDateStr: String,
    ): BalanceSheetReportDto {
        val asOf = parseDate(asOfDateStr, "asOfDate")
        val args = mutableListOf<Any>(asOf)
        val where = StringBuilder("WHERE je.entry_date <= ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", where, args)

        val rows = tx.dsl().fetch(
            """
            SELECT coa.id, coa.code, coa.name, coa.account_type,
                   COALESCE(SUM(jl.debit), 0) AS sum_dr,
                   COALESCE(SUM(jl.credit), 0) AS sum_cr
            FROM journal_lines jl
            JOIN journal_entries je ON je.id = jl.journal_entry_id
            JOIN chart_of_accounts coa ON coa.id = jl.coa_id
            $where
            GROUP BY coa.id, coa.code, coa.name, coa.account_type
            ORDER BY coa.code ASC
            """.trimIndent(),
            *args.toTypedArray(),
        )

        val assets = mutableListOf<FinancialStatementLineDto>()
        val liabilities = mutableListOf<FinancialStatementLineDto>()
        val equity = mutableListOf<FinancialStatementLineDto>()
        var totalAssets = BigDecimal.ZERO
        var totalLiabilities = BigDecimal.ZERO
        var totalEquity = BigDecimal.ZERO
        var currentNetIncome = BigDecimal.ZERO

        for (r in rows) {
            val type = AccountType.valueOf(r.get("account_type", String::class.java))
            val dr = r.get("sum_dr", BigDecimal::class.java)
            val cr = r.get("sum_cr", BigDecimal::class.java)
            val coaId = r.get("id", UUID::class.java).toString()
            val code = r.get("code", String::class.java)
            val name = r.get("name", String::class.java)

            when (type) {
                AccountType.ASSET -> {
                    val amt = dr.subtract(cr)
                    if (amt.compareTo(BigDecimal.ZERO) != 0) {
                        assets += FinancialStatementLineDto(coaId, code, name, type, Money.of(amt))
                        totalAssets = totalAssets.add(amt)
                    }
                }
                AccountType.LIABILITY -> {
                    val amt = cr.subtract(dr)
                    if (amt.compareTo(BigDecimal.ZERO) != 0) {
                        liabilities += FinancialStatementLineDto(coaId, code, name, type, Money.of(amt))
                        totalLiabilities = totalLiabilities.add(amt)
                    }
                }
                AccountType.EQUITY -> {
                    val amt = cr.subtract(dr)
                    if (amt.compareTo(BigDecimal.ZERO) != 0) {
                        equity += FinancialStatementLineDto(coaId, code, name, type, Money.of(amt))
                        totalEquity = totalEquity.add(amt)
                    }
                }
                AccountType.REVENUE, AccountType.COGS, AccountType.EXPENSE -> {
                    // Net credit minus debit on temporary accounts = unclosed net income
                    currentNetIncome = currentNetIncome.add(cr.subtract(dr))
                }
            }
        }

        val equityWithNetIncome = totalEquity.add(currentNetIncome)
        val totalLiabAndEq = totalLiabilities.add(equityWithNetIncome)
        val balanced = totalAssets.setScale(4, RoundingMode.HALF_UP)
            .compareTo(totalLiabAndEq.setScale(4, RoundingMode.HALF_UP)) == 0

        return BalanceSheetReportDto(
            asOfDate = asOf.toString(),
            assets = assets,
            liabilities = liabilities,
            equity = equity,
            currentNetIncome = Money.of(currentNetIncome),
            totalAssets = Money.of(totalAssets),
            totalLiabilities = Money.of(totalLiabilities),
            totalEquity = Money.of(equityWithNetIncome),
            totalLiabilitiesAndEquity = Money.of(totalLiabAndEq),
            balanced = balanced,
        )
    }

    /**
     * Laporan Laba Rugi (Profit & Loss) untuk rentang `dateFrom..dateTo`.
     * Mengecualikan jurnal penutup (`CLOSING`) agar laporan historis periode yang sudah tutup
     * tetap menyajikan Pendapatan, HPP, dan Beban aktual.
     */
    fun getProfitAndLoss(
        principal: AuthPrincipal,
        branchId: String?,
        dateFromStr: String,
        dateToStr: String,
    ): ProfitAndLossReportDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")

        val args = mutableListOf<Any>(from, to)
        val where = StringBuilder("WHERE je.entry_date BETWEEN ? AND ? AND je.source_type <> 'CLOSING' ")
        applyBranchFilter(principal, branchId, "je.branch_id", where, args)

        val rows = tx.dsl().fetch(
            """
            SELECT coa.id, coa.code, coa.name, coa.account_type,
                   COALESCE(SUM(jl.debit), 0) AS sum_dr,
                   COALESCE(SUM(jl.credit), 0) AS sum_cr
            FROM journal_lines jl
            JOIN journal_entries je ON je.id = jl.journal_entry_id
            JOIN chart_of_accounts coa ON coa.id = jl.coa_id
            $where
              AND coa.account_type IN ('REVENUE', 'COGS', 'EXPENSE')
            GROUP BY coa.id, coa.code, coa.name, coa.account_type
            ORDER BY coa.code ASC
            """.trimIndent(),
            *args.toTypedArray(),
        )

        val revenueLines = mutableListOf<FinancialStatementLineDto>()
        val cogsLines = mutableListOf<FinancialStatementLineDto>()
        val expenseLines = mutableListOf<FinancialStatementLineDto>()
        var netRevenue = BigDecimal.ZERO
        var totalCogs = BigDecimal.ZERO
        var totalExpenses = BigDecimal.ZERO

        for (r in rows) {
            val type = AccountType.valueOf(r.get("account_type", String::class.java))
            val dr = r.get("sum_dr", BigDecimal::class.java)
            val cr = r.get("sum_cr", BigDecimal::class.java)
            val coaId = r.get("id", UUID::class.java).toString()
            val code = r.get("code", String::class.java)
            val name = r.get("name", String::class.java)

            when (type) {
                AccountType.REVENUE -> {
                    // Revenue accounts: credit adds to net revenue, contra-revenue (4-2000, 4-3000) debits reduce net revenue
                    val amt = cr.subtract(dr)
                    if (amt.compareTo(BigDecimal.ZERO) != 0) {
                        revenueLines += FinancialStatementLineDto(coaId, code, name, type, Money.of(amt))
                        netRevenue = netRevenue.add(amt)
                    }
                }
                AccountType.COGS -> {
                    val amt = dr.subtract(cr)
                    if (amt.compareTo(BigDecimal.ZERO) != 0) {
                        cogsLines += FinancialStatementLineDto(coaId, code, name, type, Money.of(amt))
                        totalCogs = totalCogs.add(amt)
                    }
                }
                AccountType.EXPENSE -> {
                    val amt = dr.subtract(cr)
                    if (amt.compareTo(BigDecimal.ZERO) != 0) {
                        expenseLines += FinancialStatementLineDto(coaId, code, name, type, Money.of(amt))
                        totalExpenses = totalExpenses.add(amt)
                    }
                }
                else -> Unit
            }
        }

        val grossProfit = netRevenue.subtract(totalCogs)
        val grossMarginPct = if (netRevenue.compareTo(BigDecimal.ZERO) > 0) {
            grossProfit.multiply(BigDecimal("100")).divide(netRevenue, 2, RoundingMode.HALF_UP).toPlainString()
        } else {
            "0.00"
        }
        val netProfit = grossProfit.subtract(totalExpenses)

        return ProfitAndLossReportDto(
            dateFrom = from.toString(),
            dateTo = to.toString(),
            revenueLines = revenueLines,
            cogsLines = cogsLines,
            expenseLines = expenseLines,
            netRevenue = Money.of(netRevenue),
            totalCogs = Money.of(totalCogs),
            grossProfit = Money.of(grossProfit),
            grossMarginPercent = grossMarginPct,
            totalExpenses = Money.of(totalExpenses),
            netProfit = Money.of(netProfit),
        )
    }

    /**
     * Laporan Arus Kas (Cash Flow Statement — Metode Langsung) berbasis seluruh akun Kas & Bank.
     * Menjamin `openingCashBalance + netCashChange == endingCashBalance == glCashEndingBalance`.
     */
    fun getCashFlowStatement(
        principal: AuthPrincipal,
        branchId: String?,
        dateFromStr: String,
        dateToStr: String,
    ): CashFlowStatementDto {
        val from = parseDate(dateFromStr, "dateFrom")
        val to = parseDate(dateToStr, "dateTo")
        if (to.isBefore(from)) throw ValidationException("dateTo tidak boleh sebelum dateFrom.")

        val cashCoaIds = resolveAllCashBankCoaIds()
        if (cashCoaIds.isEmpty()) {
            return CashFlowStatementDto(
                from.toString(), to.toString(), Money.ZERO,
                emptyList(), Money.ZERO, emptyList(), Money.ZERO, emptyList(), Money.ZERO,
                Money.ZERO, Money.ZERO, Money.ZERO, true,
            )
        }
        val coaPlaceholders = cashCoaIds.joinToString(",") { "?" }

        // Opening cash balance before dateFrom
        val openArgs = mutableListOf<Any>()
        openArgs.addAll(cashCoaIds)
        openArgs.add(from)
        val openWhere = StringBuilder("WHERE jl.coa_id IN ($coaPlaceholders) AND je.entry_date < ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", openWhere, openArgs)
        val openingCash = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(jl.debit - jl.credit), 0) FROM journal_lines jl JOIN journal_entries je ON je.id = jl.journal_entry_id $openWhere",
            *openArgs.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        // Period cash movements grouped by category & source type
        val periodArgs = mutableListOf<Any>()
        periodArgs.addAll(cashCoaIds)
        periodArgs.add(from)
        periodArgs.add(to)
        val periodWhere = StringBuilder("WHERE jl.coa_id IN ($coaPlaceholders) AND je.entry_date BETWEEN ? AND ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", periodWhere, periodArgs)
        val rows = tx.dsl().fetch(
            """
            SELECT je.cash_flow_category, je.source_type,
                   COALESCE(SUM(jl.debit - jl.credit), 0) AS net_cash
            FROM journal_lines jl
            JOIN journal_entries je ON je.id = jl.journal_entry_id
            $periodWhere
            GROUP BY je.cash_flow_category, je.source_type
            ORDER BY je.cash_flow_category, je.source_type
            """.trimIndent(),
            *periodArgs.toTypedArray(),
        )

        val opItems = mutableListOf<CashFlowItemDto>()
        val invItems = mutableListOf<CashFlowItemDto>()
        val finItems = mutableListOf<CashFlowItemDto>()
        var netOp = BigDecimal.ZERO
        var netInv = BigDecimal.ZERO
        var netFin = BigDecimal.ZERO

        for (r in rows) {
            val net = r.get("net_cash", BigDecimal::class.java).setScale(4, RoundingMode.HALF_UP)
            if (net.compareTo(BigDecimal.ZERO) == 0) continue
            val cat = CashFlowCategory.valueOf(r.get("cash_flow_category", String::class.java))
            val src = JournalSourceType.valueOf(r.get("source_type", String::class.java))
            val item = CashFlowItemDto(label = cashFlowLabel(src), amount = Money.of(net))
            when (cat) {
                CashFlowCategory.OPERATING -> {
                    opItems += item
                    netOp = netOp.add(net)
                }
                CashFlowCategory.INVESTING -> {
                    invItems += item
                    netInv = netInv.add(net)
                }
                CashFlowCategory.FINANCING -> {
                    finItems += item
                    netFin = netFin.add(net)
                }
            }
        }

        // Direct GL ending balance verification as of dateTo
        val endArgs = mutableListOf<Any>()
        endArgs.addAll(cashCoaIds)
        endArgs.add(to)
        val endWhere = StringBuilder("WHERE jl.coa_id IN ($coaPlaceholders) AND je.entry_date <= ? ")
        applyBranchFilter(principal, branchId, "je.branch_id", endWhere, endArgs)
        val glEnding = tx.dsl().fetchOne(
            "SELECT COALESCE(SUM(jl.debit - jl.credit), 0) FROM journal_lines jl JOIN journal_entries je ON je.id = jl.journal_entry_id $endWhere",
            *endArgs.toTypedArray(),
        )!!.get(0, BigDecimal::class.java)

        val netChange = netOp.add(netInv).add(netFin)
        val endingCash = openingCash.add(netChange)
        val reconciled = endingCash.setScale(4, RoundingMode.HALF_UP)
            .compareTo(glEnding.setScale(4, RoundingMode.HALF_UP)) == 0

        return CashFlowStatementDto(
            dateFrom = from.toString(),
            dateTo = to.toString(),
            openingCashBalance = Money.of(openingCash),
            operatingItems = opItems,
            netOperatingCash = Money.of(netOp),
            investingItems = invItems,
            netInvestingCash = Money.of(netInv),
            financingItems = finItems,
            netFinancingCash = Money.of(netFin),
            netCashChange = Money.of(netChange),
            endingCashBalance = Money.of(endingCash),
            glCashEndingBalance = Money.of(glEnding),
            reconciledWithGl = reconciled,
        )
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private fun resolveAllCashBankCoaIds(): Set<UUID> {
        val ids = mutableSetOf<UUID>()
        runCatching { ids += accountingService.resolveMappedCoaId("CASH_DEFAULT") }
        runCatching { ids += accountingService.resolveMappedCoaId("BANK_DEFAULT") }
        tx.dsl().fetch("SELECT DISTINCT coa_id FROM cash_bank_accounts WHERE is_active = TRUE")
            .forEach { ids += it.get("coa_id", UUID::class.java) }
        return ids
    }

    private fun signedByNormal(debit: BigDecimal, credit: BigDecimal, normalBalance: NormalBalance): BigDecimal =
        when (normalBalance) {
            NormalBalance.DEBIT -> debit.subtract(credit)
            NormalBalance.CREDIT -> credit.subtract(debit)
        }

    private fun cashFlowLabel(src: JournalSourceType): String = when (src) {
        JournalSourceType.AR_PAYMENT -> "Penerimaan Kas/Bank dari Pelanggan (AR)"
        JournalSourceType.AR_GIRO_CLEARED -> "Pencairan Giro Pelanggan"
        JournalSourceType.AP_PAYMENT -> "Pembayaran Kas/Bank ke Pemasok (AP)"
        JournalSourceType.CASH_IN -> "Penerimaan Kas/Bank Lainnya"
        JournalSourceType.CASH_OUT -> "Pengeluaran Kas/Bank Operasional/Lainnya"
        JournalSourceType.OPENING_BALANCE -> "Saldo Awal / Setoran Kas & Bank"
        JournalSourceType.MANUAL -> "Transaksi Jurnal Umum Kas/Bank"
        JournalSourceType.REVERSAL -> "Jurnal Pembalik Kas/Bank"
        else -> src.name
    }

    private fun applyBranchFilter(
        principal: AuthPrincipal,
        requestedBranchId: String?,
        columnExpr: String,
        where: StringBuilder,
        args: MutableList<Any>,
    ) {
        if (!requestedBranchId.isNullOrBlank()) {
            val bid = parseUuid(requestedBranchId, "branchId")
            if (!principal.canAccessBranch(bid)) throw BranchAccessDeniedException()
            where.append("AND $columnExpr = ? ")
            args.add(bid)
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) {
                where.append("AND 1=0 ")
            } else {
                where.append("AND $columnExpr IN (${principal.branchIds.joinToString(",") { "?" }}) ")
                args.addAll(principal.branchIds)
            }
        }
    }

    private fun appendAudit(ctx: RequestContext, module: String, action: String, docId: String, after: String) {
        val p = ctx.principal
        auditRepo.append(
            AuditLogRecord(
                id = UUID.randomUUID(),
                occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                userId = p?.userId,
                username = p?.username,
                ipAddress = ctx.ipAddress,
                sessionId = p?.sessionId,
                module = module,
                action = action,
                documentId = docId,
                beforeValue = null,
                afterValue = after,
                result = "SUCCESS",
            ),
        )
    }
}
