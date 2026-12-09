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
import id.nerp.shared.domain.DoubleEntryValidator
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AccountMappingDto
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.AccountingPeriodDto
import id.nerp.shared.dto.AccountingPeriodStatus
import id.nerp.shared.dto.CashFlowCategory
import id.nerp.shared.dto.CloseAccountingPeriodRequest
import id.nerp.shared.dto.CreateAccountingPeriodRequest
import id.nerp.shared.dto.CreateJournalEntryRequest
import id.nerp.shared.dto.JournalEntryDto
import id.nerp.shared.dto.JournalLineDto
import id.nerp.shared.dto.JournalSourceType
import id.nerp.shared.dto.JournalStatus
import id.nerp.shared.dto.ReverseJournalRequest
import id.nerp.shared.dto.TaxInvoiceStatus
import id.nerp.shared.dto.TaxInvoiceType
import id.nerp.shared.dto.UpdateAccountMappingRequest
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.math.RoundingMode
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.YearMonth
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.UUID

/**
 * Module 08 — Core Double-Entry Accounting Engine, Auto-Journaling Hooks,
 * Account Mappings, and Accounting Period Closing Lock.
 *
 * Menegakkan aturan wajib NERP:
 * 1. Total Debit wajib sama persis dengan Total Kredit (BigDecimal skala 4).
 * 2. Jurnal POSTED bersifat immutable (koreksi wajib melalui Reversing Journal).
 * 3. Periode berstatus CLOSED menolak seluruh posting jurnal manual maupun transaksi operasional.
 */
class AccountingService(
    private val tx: JooqTransactionManager,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    // =========================================================================
    // Accounting Period Management & Closing Lock
    // =========================================================================

    fun listPeriods(): List<AccountingPeriodDto> = tx.dsl().fetch(
        """
        SELECT id, period_code, fiscal_year, period_month, start_date, end_date,
               status, closed_at, closing_journal_id, notes
        FROM accounting_periods
        ORDER BY fiscal_year DESC, period_month DESC
        """.trimIndent(),
    ).map { r ->
        AccountingPeriodDto(
            id = r.get("id", UUID::class.java).toString(),
            periodCode = r.get("period_code", String::class.java),
            fiscalYear = r.get("fiscal_year", Int::class.java),
            periodMonth = r.get("period_month", Int::class.java),
            startDate = r.get("start_date", LocalDate::class.java).toString(),
            endDate = r.get("end_date", LocalDate::class.java).toString(),
            status = AccountingPeriodStatus.valueOf(r.get("status", String::class.java)),
            closedAt = r.get("closed_at", OffsetDateTime::class.java)?.toString(),
            closingJournalId = r.get("closing_journal_id", UUID::class.java)?.toString(),
            notes = r.get("notes", String::class.java),
        )
    }

    fun createPeriod(req: CreateAccountingPeriodRequest, ctx: RequestContext): AccountingPeriodDto {
        if (req.fiscalYear !in 2000..2100) throw ValidationException("Tahun fiskal tidak valid.")
        if (req.periodMonth !in 1..12) throw ValidationException("Bulan periode harus 1..12.")
        val ym = YearMonth.of(req.fiscalYear, req.periodMonth)
        val code = "%04d-%02d".format(req.fiscalYear, req.periodMonth)

        return tx.inTransaction {
            val existing = tx.dsl().fetchOne("SELECT id FROM accounting_periods WHERE period_code = ?", code)
            if (existing != null) throw ConflictException(message = "Periode akuntansi '$code' sudah terdaftar.")

            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO accounting_periods (id, period_code, fiscal_year, period_month, start_date, end_date, status, notes, created_at, updated_at)
                VALUES (?, ?, ?, ?, ?, ?, 'OPEN', ?, NOW(), NOW())
                """.trimIndent(),
                id, code, req.fiscalYear, req.periodMonth, ym.atDay(1), ym.atEndOfMonth(), req.notes,
            )
            val dto = AccountingPeriodDto(
                id = id.toString(),
                periodCode = code,
                fiscalYear = req.fiscalYear,
                periodMonth = req.periodMonth,
                startDate = ym.atDay(1).toString(),
                endDate = ym.atEndOfMonth().toString(),
                status = AccountingPeriodStatus.OPEN,
                notes = req.notes,
            )
            appendAudit(ctx, "FINANCE_PERIOD", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    /**
     * Menutup periode akuntansi (Period Closing):
     * 1. Mengunci baris periode (FOR UPDATE) agar tidak ada transaksi paralel yang masuk.
     * 2. Jika generateClosingJournal=true, secara otomatis membuat jurnal penutup yang
     *    menihilkan akun sementara (REVENUE, COGS, EXPENSE) ke Laba Ditahan (3-2000).
     * 3. Mengubah status menjadi CLOSED sehingga semua posting ke tanggal periode ini ditolak.
     */
    fun closePeriod(periodCode: String, req: CloseAccountingPeriodRequest, ctx: RequestContext): AccountingPeriodDto {
        val principal = requireNotNull(ctx.principal)
        val cleanCode = periodCode.trim()
        val ym = runCatching { YearMonth.parse(cleanCode) }.getOrElse {
            throw ValidationException("Format periodCode harus YYYY-MM (contoh: 2026-04).")
        }
        val reqBranchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(reqBranchId)) throw BranchAccessDeniedException()

        return tx.inTransaction {
            // Ensure period row exists then lock exclusively
            tx.dsl().execute(
                """
                INSERT INTO accounting_periods (id, period_code, fiscal_year, period_month, start_date, end_date, status, created_at, updated_at)
                VALUES (?, ?, ?, ?, ?, ?, 'OPEN', NOW(), NOW())
                ON CONFLICT (period_code) DO NOTHING
                """.trimIndent(),
                UUID.randomUUID(), cleanCode, ym.year, ym.monthValue, ym.atDay(1), ym.atEndOfMonth(),
            )
            val periodRow = tx.dsl().fetchOne(
                "SELECT id, status, start_date, end_date FROM accounting_periods WHERE period_code = ? FOR UPDATE",
                cleanCode,
            )!!
            val periodId = periodRow.get("id", UUID::class.java)
            val currentStatus = AccountingPeriodStatus.valueOf(periodRow.get("status", String::class.java))
            if (currentStatus == AccountingPeriodStatus.CLOSED) {
                throw ConflictException(message = "Periode akuntansi '$cleanCode' sudah berstatus CLOSED.")
            }

            val endDate = periodRow.get("end_date", LocalDate::class.java)
            var primaryClosingJournalId: UUID? = null

            if (req.generateClosingJournal) {
                val retainedEarningsCoa = resolveMappedCoaId("RETAINED_EARNINGS")
                val tempBalances = tx.dsl().fetch(
                    """
                    SELECT je.branch_id, jl.coa_id, coa.code, coa.name, coa.account_type,
                           COALESCE(SUM(jl.debit), 0) AS sum_debit,
                           COALESCE(SUM(jl.credit), 0) AS sum_credit
                    FROM journal_lines jl
                    JOIN journal_entries je ON je.id = jl.journal_entry_id
                    JOIN chart_of_accounts coa ON coa.id = jl.coa_id
                    WHERE je.period_id = ?
                      AND coa.account_type IN ('REVENUE', 'COGS', 'EXPENSE')
                    GROUP BY je.branch_id, jl.coa_id, coa.code, coa.name, coa.account_type
                    ORDER BY je.branch_id, coa.code
                    """.trimIndent(),
                    periodId,
                )

                val byBranch = tempBalances.groupBy { it.get("branch_id", UUID::class.java) }
                for ((branchId, rows) in byBranch) {
                    val closingLines = mutableListOf<DoubleEntryLine>()
                    var closingDebitSum = BigDecimal.ZERO
                    var closingCreditSum = BigDecimal.ZERO

                    for (r in rows) {
                        val coaId = r.get("coa_id", UUID::class.java)
                        val coaCode = r.get("code", String::class.java)
                        val netCreditMinusDebit = r.get("sum_credit", BigDecimal::class.java)
                            .subtract(r.get("sum_debit", BigDecimal::class.java))
                            .setScale(4, RoundingMode.HALF_UP)

                        if (netCreditMinusDebit.compareTo(BigDecimal.ZERO) > 0) {
                            // Account has net credit balance -> debit to zero out
                            closingLines += DoubleEntryLine(
                                coaId = coaId.toString(),
                                debit = Money.of(netCreditMinusDebit),
                                description = "Penutupan akun $coaCode periode $cleanCode",
                            )
                            closingDebitSum = closingDebitSum.add(netCreditMinusDebit)
                        } else if (netCreditMinusDebit.compareTo(BigDecimal.ZERO) < 0) {
                            // Account has net debit balance -> credit to zero out
                            val absAmt = netCreditMinusDebit.abs()
                            closingLines += DoubleEntryLine(
                                coaId = coaId.toString(),
                                credit = Money.of(absAmt),
                                description = "Penutupan akun $coaCode periode $cleanCode",
                            )
                            closingCreditSum = closingCreditSum.add(absAmt)
                        }
                    }

                    if (closingLines.isNotEmpty()) {
                        val netIncome = closingDebitSum.subtract(closingCreditSum).setScale(4, RoundingMode.HALF_UP)
                        if (netIncome.compareTo(BigDecimal.ZERO) > 0) {
                            closingLines += DoubleEntryLine(
                                coaId = retainedEarningsCoa.toString(),
                                credit = Money.of(netIncome),
                                description = "Pemindahan Laba Bersih periode $cleanCode ke Laba Ditahan",
                            )
                        } else if (netIncome.compareTo(BigDecimal.ZERO) < 0) {
                            closingLines += DoubleEntryLine(
                                coaId = retainedEarningsCoa.toString(),
                                debit = Money.of(netIncome.abs()),
                                description = "Pemindahan Rugi Bersih periode $cleanCode ke Laba Ditahan",
                            )
                        }

                        if (closingLines.size >= 2) {
                            val cj = postJournalInCurrentTx(
                                branchId = branchId,
                                entryDate = endDate,
                                sourceType = JournalSourceType.CLOSING,
                                sourceId = periodId,
                                sourceNo = "CLOSE-$cleanCode",
                                cashFlowCategory = CashFlowCategory.OPERATING,
                                description = "Jurnal Penutup Periode $cleanCode",
                                lines = closingLines,
                                ctx = ctx,
                            )
                            if (primaryClosingJournalId == null || branchId == reqBranchId) {
                                primaryClosingJournalId = UUID.fromString(cj.id)
                            }
                        }
                    }
                }
            }

            tx.dsl().execute(
                """
                UPDATE accounting_periods
                SET status = 'CLOSED', closed_at = NOW(), closed_by = ?, closing_journal_id = ?,
                    notes = COALESCE(?, notes), updated_at = NOW()
                WHERE id = ?
                """.trimIndent(),
                principal.userId, primaryClosingJournalId, req.notes, periodId,
            )

            val updated = tx.dsl().fetchOne(
                """
                SELECT id, period_code, fiscal_year, period_month, start_date, end_date,
                       status, closed_at, closing_journal_id, notes
                FROM accounting_periods WHERE id = ?
                """.trimIndent(),
                periodId,
            )!!
            val dto = AccountingPeriodDto(
                id = updated.get("id", UUID::class.java).toString(),
                periodCode = updated.get("period_code", String::class.java),
                fiscalYear = updated.get("fiscal_year", Int::class.java),
                periodMonth = updated.get("period_month", Int::class.java),
                startDate = updated.get("start_date", LocalDate::class.java).toString(),
                endDate = updated.get("end_date", LocalDate::class.java).toString(),
                status = AccountingPeriodStatus.valueOf(updated.get("status", String::class.java)),
                closedAt = updated.get("closed_at", OffsetDateTime::class.java)?.toString(),
                closingJournalId = updated.get("closing_journal_id", UUID::class.java)?.toString(),
                notes = updated.get("notes", String::class.java),
            )
            appendAudit(ctx, "FINANCE_PERIOD", "CLOSE", periodId.toString(), json.encodeToString(dto))
            dto
        }
    }

    /**
     * Memastikan periode akuntansi untuk `txDate` masih berstatus OPEN.
     * Jika periode sudah CLOSED, lempar 409 ACCOUNTING_PERIOD_CLOSED dan batalkan seluruh transaksi ACID.
     */
    internal fun ensurePeriodOpenInTx(txDate: LocalDate): Pair<UUID, String> {
        val code = "%04d-%02d".format(txDate.year, txDate.monthValue)
        val ym = YearMonth.of(txDate.year, txDate.monthValue)

        var row = tx.dsl().fetchOne(
            "SELECT id, status FROM accounting_periods WHERE period_code = ? FOR SHARE",
            code,
        )
        if (row == null) {
            tx.dsl().execute(
                """
                INSERT INTO accounting_periods (id, period_code, fiscal_year, period_month, start_date, end_date, status, created_at, updated_at)
                VALUES (?, ?, ?, ?, ?, ?, 'OPEN', NOW(), NOW())
                ON CONFLICT (period_code) DO NOTHING
                """.trimIndent(),
                UUID.randomUUID(), code, txDate.year, txDate.monthValue, ym.atDay(1), ym.atEndOfMonth(),
            )
            row = tx.dsl().fetchOne(
                "SELECT id, status FROM accounting_periods WHERE period_code = ? FOR SHARE",
                code,
            )!!
        }

        val status = AccountingPeriodStatus.valueOf(row.get("status", String::class.java))
        if (status == AccountingPeriodStatus.CLOSED) {
            throw DomainException(
                errorCode = ErrorCode.ACCOUNTING_PERIOD_CLOSED,
                httpStatus = 409,
                message = "Periode akuntansi '$code' telah ditutup (CLOSED). Tidak dapat memposting transaksi pada tanggal $txDate.",
            )
        }
        return row.get("id", UUID::class.java) to code
    }

    // =========================================================================
    // Account Mapping Configuration
    // =========================================================================

    fun listAccountMappings(): List<AccountMappingDto> = tx.dsl().fetch(
        """
        SELECT am.mapping_key, am.description, am.coa_id, coa.code, coa.name
        FROM account_mappings am
        JOIN chart_of_accounts coa ON coa.id = am.coa_id
        ORDER BY am.mapping_key ASC
        """.trimIndent(),
    ).map { r ->
        AccountMappingDto(
            mappingKey = r.get("mapping_key", String::class.java),
            description = r.get("description", String::class.java),
            coaId = r.get("coa_id", UUID::class.java).toString(),
            coaCode = r.get("code", String::class.java),
            coaName = r.get("name", String::class.java),
        )
    }

    fun updateAccountMapping(mappingKey: String, req: UpdateAccountMappingRequest, ctx: RequestContext): AccountMappingDto {
        val principal = requireNotNull(ctx.principal)
        val cleanKey = mappingKey.trim().uppercase()
        val coaId = parseUuid(req.coaId, "coaId")

        return tx.inTransaction {
            val existing = tx.dsl().fetchOne("SELECT mapping_key, description, coa_id FROM account_mappings WHERE mapping_key = ?", cleanKey)
                ?: throw NotFoundException("Konfigurasi mapping akun '$cleanKey' tidak ditemukan.")
            val coa = tx.dsl().fetchOne(
                "SELECT code, name, is_postable, is_active FROM chart_of_accounts WHERE id = ? AND deleted_at IS NULL",
                coaId,
            ) ?: throw NotFoundException("Akun CoA tidak ditemukan.")
            if (coa.get("is_postable", Boolean::class.java) != true || coa.get("is_active", Boolean::class.java) != true) {
                throw ValidationException("Akun CoA mapping harus berstatus aktif dan postable (bukan header).")
            }

            tx.dsl().execute(
                "UPDATE account_mappings SET coa_id = ?, updated_at = NOW(), updated_by = ? WHERE mapping_key = ?",
                coaId, principal.userId, cleanKey,
            )
            val dto = AccountMappingDto(
                mappingKey = cleanKey,
                description = existing.get("description", String::class.java),
                coaId = coaId.toString(),
                coaCode = coa.get("code", String::class.java),
                coaName = coa.get("name", String::class.java),
            )
            appendAudit(
                ctx = ctx,
                module = "FINANCE_MAPPING",
                action = "UPDATE",
                docId = cleanKey,
                after = json.encodeToString(dto),
                before = "{\"coaId\":\"${existing.get("coa_id", UUID::class.java)}\"}",
            )
            dto
        }
    }

    internal fun resolveMappedCoaId(mappingKey: String): UUID =
        tx.dsl().fetchOne("SELECT coa_id FROM account_mappings WHERE mapping_key = ?", mappingKey)
            ?.get("coa_id", UUID::class.java)
            ?: throw ValidationException("Konfigurasi akun otomatis '$mappingKey' belum diatur.")

    // =========================================================================
    // General Journal CRUD (Post, List, Detail, Reversal)
    // =========================================================================

    fun listJournals(
        principal: AuthPrincipal,
        branchId: String? = null,
        dateFrom: String? = null,
        dateTo: String? = null,
        sourceType: String? = null,
    ): List<JournalEntryDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            where.append("AND je.branch_id IN (${principal.branchIds.joinToString(",") { "?" }}) ")
            args.addAll(principal.branchIds)
        }
        if (!branchId.isNullOrBlank()) {
            val bid = parseUuid(branchId, "branchId")
            if (!principal.canAccessBranch(bid)) throw BranchAccessDeniedException()
            where.append("AND je.branch_id = ? ")
            args.add(bid)
        }
        if (!dateFrom.isNullOrBlank()) {
            where.append("AND je.entry_date >= ? ")
            args.add(parseDate(dateFrom, "dateFrom"))
        }
        if (!dateTo.isNullOrBlank()) {
            where.append("AND je.entry_date <= ? ")
            args.add(parseDate(dateTo, "dateTo"))
        }
        if (!sourceType.isNullOrBlank()) {
            where.append("AND je.source_type = ? ")
            args.add(sourceType.trim().uppercase())
        }

        val headers = tx.dsl().fetch(
            """
            SELECT je.id, je.journal_no, je.branch_id, ap.period_code, je.entry_date, je.source_type,
                   je.source_id, je.source_no, je.cash_flow_category, je.description, je.status,
                   je.total_debit, je.total_credit, je.reversed_journal_id, je.reversed_by_journal_id
            FROM journal_entries je
            JOIN accounting_periods ap ON ap.id = je.period_id
            $where
            ORDER BY je.entry_date DESC, je.created_at DESC
            LIMIT 200
            """.trimIndent(),
            *args.toTypedArray(),
        )
        return headers.map { r ->
            val id = r.get("id", UUID::class.java)
            mapJournalHeader(r, loadJournalLines(id))
        }
    }

    fun getJournalById(principal: AuthPrincipal, journalIdStr: String): JournalEntryDto {
        val id = parseUuid(journalIdStr, "journalId")
        val r = tx.dsl().fetchOne(
            """
            SELECT je.id, je.journal_no, je.branch_id, ap.period_code, je.entry_date, je.source_type,
                   je.source_id, je.source_no, je.cash_flow_category, je.description, je.status,
                   je.total_debit, je.total_credit, je.reversed_journal_id, je.reversed_by_journal_id
            FROM journal_entries je
            JOIN accounting_periods ap ON ap.id = je.period_id
            WHERE je.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Jurnal tidak ditemukan.")
        if (!principal.canAccessBranch(r.get("branch_id", UUID::class.java))) throw BranchAccessDeniedException()
        return mapJournalHeader(r, loadJournalLines(id))
    }

    fun createManualJournal(req: CreateJournalEntryRequest, ctx: RequestContext): JournalEntryDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.description.isBlank()) throw ValidationException("Deskripsi jurnal wajib diisi.")
        val entryDate = parseDate(req.entryDate, "entryDate")

        return tx.inTransaction {
            postJournalInCurrentTx(
                branchId = branchId,
                entryDate = entryDate,
                sourceType = JournalSourceType.MANUAL,
                sourceId = null,
                sourceNo = null,
                cashFlowCategory = req.cashFlowCategory,
                description = req.description.trim(),
                lines = req.lines.map { DoubleEntryLine(it.coaId, it.debit, it.credit, it.description) },
                ctx = ctx,
            )
        }
    }

    fun reverseJournal(journalIdStr: String, req: ReverseJournalRequest, ctx: RequestContext): JournalEntryDto {
        val principal = requireNotNull(ctx.principal)
        val origId = parseUuid(journalIdStr, "journalId")
        if (req.reason.isBlank()) throw ValidationException("Alasan jurnal pembalik wajib diisi.")
        val revDate = parseDate(req.reversalDate, "reversalDate")

        return tx.inTransaction {
            val orig = tx.dsl().fetchOne(
                """
                SELECT id, journal_no, branch_id, status, cash_flow_category, description
                FROM journal_entries
                WHERE id = ?
                FOR UPDATE
                """.trimIndent(),
                origId,
            ) ?: throw NotFoundException("Jurnal asal tidak ditemukan.")
            val branchId = orig.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val status = JournalStatus.valueOf(orig.get("status", String::class.java))
            if (status == JournalStatus.REVERSED) {
                throw DomainException(ErrorCode.JOURNAL_ALREADY_REVERSED, 409, "Jurnal sudah pernah dibalik sebelumnya.")
            }

            val origNo = orig.get("journal_no", String::class.java)
            val origLines = loadJournalLines(origId)
            val flipped = origLines.map { line ->
                DoubleEntryLine(
                    coaId = line.coaId,
                    debit = line.credit,
                    credit = line.debit,
                    description = "Pembalik $origNo: ${line.description ?: ""}".trim(),
                )
            }

            val reversalDto = postJournalInCurrentTx(
                branchId = branchId,
                entryDate = revDate,
                sourceType = JournalSourceType.REVERSAL,
                sourceId = origId,
                sourceNo = origNo,
                cashFlowCategory = CashFlowCategory.valueOf(orig.get("cash_flow_category", String::class.java)),
                description = "Jurnal Pembalik $origNo — ${req.reason.trim()}",
                lines = flipped,
                reversedJournalId = origId,
                ctx = ctx,
            )

            tx.dsl().execute(
                "UPDATE journal_entries SET status = 'REVERSED', reversed_by_journal_id = ? WHERE id = ?",
                UUID.fromString(reversalDto.id), origId,
            )
            appendAudit(ctx, "FINANCE_JOURNAL", "REVERSE", origId.toString(), json.encodeToString(reversalDto))
            reversalDto
        }
    }

    /**
     * Core Double-Entry Posting Primitive yang dijalankan DI DALAM transaksi ACID aktif.
     */
    internal fun postJournalInCurrentTx(
        branchId: UUID,
        entryDate: LocalDate,
        sourceType: JournalSourceType,
        sourceId: UUID?,
        sourceNo: String?,
        cashFlowCategory: CashFlowCategory = CashFlowCategory.OPERATING,
        description: String,
        lines: List<DoubleEntryLine>,
        reversedJournalId: UUID? = null,
        ctx: RequestContext,
    ): JournalEntryDto {
        val validation = DoubleEntryValidator.validate(lines)
        if (!validation.valid) {
            throw DomainException(
                errorCode = ErrorCode.JOURNAL_UNBALANCED,
                httpStatus = 422,
                message = validation.errors.joinToString("; "),
            )
        }

        val (periodId, periodCode) = ensurePeriodOpenInTx(entryDate)
        val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")

        val resolvedLines = lines.map { line ->
            val coaUuid = parseUuid(line.coaId, "lines.coaId")
            val coa = tx.dsl().fetchOne(
                "SELECT code, name, account_type, is_postable, is_active FROM chart_of_accounts WHERE id = ? AND deleted_at IS NULL",
                coaUuid,
            ) ?: throw NotFoundException("Akun CoA '$coaUuid' tidak ditemukan.")
            if (coa.get("is_postable", Boolean::class.java) != true || coa.get("is_active", Boolean::class.java) != true) {
                throw ValidationException("Akun '${coa.get("code", String::class.java)}' bukan akun postable yang aktif.")
            }
            Triple(coaUuid, coa, line)
        }

        val periodYm = entryDate.format(ymFmt)
        val seq = sequenceRepo.nextSequence(branchId, "JV", periodYm)
        val journalNo = "JV/${branch.code}/$periodYm/%06d".format(seq)
        val journalId = UUID.randomUUID()
        val actorId = ctx.principal?.userId

        tx.dsl().execute(
            """
            INSERT INTO journal_entries (
                id, journal_no, branch_id, period_id, entry_date, source_type, source_id, source_no,
                cash_flow_category, description, status, total_debit, total_credit, reversed_journal_id, created_at, created_by
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'POSTED', ?, ?, ?, NOW(), ?)
            """.trimIndent(),
            journalId, journalNo, branchId, periodId, entryDate, sourceType.name, sourceId, sourceNo,
            cashFlowCategory.name, description, validation.totalDebit.normalized, validation.totalCredit.normalized,
            reversedJournalId, actorId,
        )

        val lineDtos = resolvedLines.mapIndexed { idx, (coaUuid, coa, line) ->
            val lineId = UUID.randomUUID()
            val lineNo = idx + 1
            tx.dsl().execute(
                """
                INSERT INTO journal_lines (id, journal_entry_id, line_no, coa_id, description, debit, credit, is_reconciled)
                VALUES (?, ?, ?, ?, ?, ?, ?, FALSE)
                """.trimIndent(),
                lineId, journalId, lineNo, coaUuid, line.description,
                line.debit.normalized, line.credit.normalized,
            )
            JournalLineDto(
                id = lineId.toString(),
                lineNo = lineNo,
                coaId = coaUuid.toString(),
                coaCode = coa.get("code", String::class.java),
                coaName = coa.get("name", String::class.java),
                accountType = AccountType.valueOf(coa.get("account_type", String::class.java)),
                description = line.description,
                debit = line.debit,
                credit = line.credit,
                isReconciled = false,
            )
        }

        val dto = JournalEntryDto(
            id = journalId.toString(),
            journalNo = journalNo,
            branchId = branchId.toString(),
            periodCode = periodCode,
            entryDate = entryDate.toString(),
            sourceType = sourceType,
            sourceId = sourceId?.toString(),
            sourceNo = sourceNo,
            cashFlowCategory = cashFlowCategory,
            description = description,
            status = JournalStatus.POSTED,
            totalDebit = validation.totalDebit,
            totalCredit = validation.totalCredit,
            reversedJournalId = reversedJournalId?.toString(),
            lines = lineDtos,
        )
        appendAudit(ctx, "FINANCE_JOURNAL", "POST", journalId.toString(), json.encodeToString(dto))
        return dto
    }

    // =========================================================================
    // Auto-Journal Hooks (Dipanggil di dalam transaksi ACID Modul 03-07)
    // =========================================================================

    fun postGoodsReceiptJournal(
        branchId: UUID,
        receiptDate: LocalDate,
        grId: UUID,
        grNo: String,
        totalCost: Money,
        ctx: RequestContext,
    ) {
        if (!totalCost.isPositive) return
        val invCoa = resolveMappedCoaId("INVENTORY").toString()
        val grIrCoa = resolveMappedCoaId("GR_IR").toString()
        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = receiptDate,
            sourceType = JournalSourceType.GOODS_RECEIPT,
            sourceId = grId,
            sourceNo = grNo,
            description = "Penerimaan Barang $grNo (Persediaan vs GR/IR)",
            lines = listOf(
                DoubleEntryLine(invCoa, debit = totalCost, description = "Masuk Persediaan $grNo"),
                DoubleEntryLine(grIrCoa, credit = totalCost, description = "Akrual GR/IR $grNo"),
            ),
            ctx = ctx,
        )
    }

    fun postPurchaseInvoiceJournal(
        branchId: UUID,
        invoiceDate: LocalDate,
        piId: UUID,
        piNo: String,
        supplierInvoiceNo: String,
        supplierName: String,
        supplierNpwp: String?,
        subtotal: Money,
        taxTotal: Money,
        grandTotal: Money,
        ctx: RequestContext,
    ) {
        if (!grandTotal.isPositive) return
        val grIrCoa = resolveMappedCoaId("GR_IR").toString()
        val ppnInCoa = resolveMappedCoaId("PPN_INPUT").toString()
        val apCoa = resolveMappedCoaId("AP_TRADE").toString()

        val lines = mutableListOf<DoubleEntryLine>()
        if (subtotal.isPositive) {
            lines += DoubleEntryLine(grIrCoa, debit = subtotal, description = "Kliring GR/IR Faktur $piNo")
        }
        if (taxTotal.isPositive) {
            lines += DoubleEntryLine(ppnInCoa, debit = taxTotal, description = "PPN Masukan $piNo")
        }
        lines += DoubleEntryLine(apCoa, credit = grandTotal, description = "Hutang Usaha $supplierName ($piNo)")

        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = invoiceDate,
            sourceType = JournalSourceType.PURCHASE_INVOICE,
            sourceId = piId,
            sourceNo = piNo,
            description = "Faktur Pembelian $piNo ($supplierInvoiceNo)",
            lines = lines,
            ctx = ctx,
        )

        if (taxTotal.isPositive) {
            recordTaxInvoiceInTx(
                taxInvoiceNo = "FP-IN-$supplierInvoiceNo",
                taxType = TaxInvoiceType.INPUT_VAT,
                branchId = branchId,
                partnerName = supplierName,
                partnerNpwp = supplierNpwp,
                sourceType = "PURCHASE_INVOICE",
                sourceId = piId,
                sourceNo = piNo,
                taxDate = invoiceDate,
                dppAmount = subtotal,
                ppnAmount = taxTotal,
                actorId = ctx.principal?.userId,
            )
        }
    }

    fun postPurchaseReturnJournal(
        branchId: UUID,
        returnDate: LocalDate,
        retId: UUID,
        retNo: String,
        apReduction: Money,
        inventoryCost: Money,
        ctx: RequestContext,
    ) {
        if (!apReduction.isPositive && !inventoryCost.isPositive) return
        val apCoa = resolveMappedCoaId("AP_TRADE").toString()
        val invCoa = resolveMappedCoaId("INVENTORY").toString()
        val varCoa = resolveMappedCoaId("INVENTORY_VARIANCE").toString()

        val lines = mutableListOf<DoubleEntryLine>()
        if (apReduction.isPositive) {
            lines += DoubleEntryLine(apCoa, debit = apReduction, description = "Pengurangan Hutang Retur $retNo")
        }
        if (inventoryCost.isPositive) {
            lines += DoubleEntryLine(invCoa, credit = inventoryCost, description = "Pengeluaran Persediaan Retur $retNo")
        }
        val diff = apReduction.normalized.subtract(inventoryCost.normalized).setScale(4, RoundingMode.HALF_UP)
        if (diff.compareTo(BigDecimal.ZERO) > 0) {
            lines += DoubleEntryLine(varCoa, credit = Money.of(diff), description = "Selisih Harga Retur Pembelian $retNo")
        } else if (diff.compareTo(BigDecimal.ZERO) < 0) {
            lines += DoubleEntryLine(varCoa, debit = Money.of(diff.abs()), description = "Selisih Harga Retur Pembelian $retNo")
        }

        if (lines.size >= 2) {
            postJournalInCurrentTx(
                branchId = branchId,
                entryDate = returnDate,
                sourceType = JournalSourceType.PURCHASE_RETURN,
                sourceId = retId,
                sourceNo = retNo,
                description = "Retur Pembelian $retNo",
                lines = lines,
                ctx = ctx,
            )
        }
    }

    fun postDeliveryOrderJournal(
        branchId: UUID,
        deliveryDate: LocalDate,
        doId: UUID,
        doNo: String,
        totalCogs: Money,
        ctx: RequestContext,
    ) {
        if (!totalCogs.isPositive) return
        val cogsCoa = resolveMappedCoaId("COGS").toString()
        val invCoa = resolveMappedCoaId("INVENTORY").toString()
        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = deliveryDate,
            sourceType = JournalSourceType.DELIVERY_ORDER,
            sourceId = doId,
            sourceNo = doNo,
            description = "Pengiriman Barang / HPP $doNo",
            lines = listOf(
                DoubleEntryLine(cogsCoa, debit = totalCogs, description = "HPP Pengiriman $doNo"),
                DoubleEntryLine(invCoa, credit = totalCogs, description = "Keluar Persediaan $doNo"),
            ),
            ctx = ctx,
        )
    }

    fun postSalesInvoiceJournal(
        branchId: UUID,
        invoiceDate: LocalDate,
        siId: UUID,
        siNo: String,
        customerName: String,
        customerNpwp: String?,
        subtotal: Money,
        discountTotal: Money,
        taxTotal: Money,
        grandTotal: Money,
        ctx: RequestContext,
    ) {
        if (!grandTotal.isPositive) return
        val arCoa = resolveMappedCoaId("AR_TRADE").toString()
        val discCoa = resolveMappedCoaId("SALES_DISCOUNT").toString()
        val revCoa = resolveMappedCoaId("SALES_REVENUE").toString()
        val ppnOutCoa = resolveMappedCoaId("PPN_OUTPUT").toString()

        val lines = mutableListOf<DoubleEntryLine>()
        lines += DoubleEntryLine(arCoa, debit = grandTotal, description = "Piutang Usaha $customerName ($siNo)")
        if (discountTotal.isPositive) {
            lines += DoubleEntryLine(discCoa, debit = discountTotal, description = "Diskon Penjualan $siNo")
        }
        if (subtotal.isPositive) {
            lines += DoubleEntryLine(revCoa, credit = subtotal, description = "Penjualan Barang Dagang $siNo")
        }
        if (taxTotal.isPositive) {
            lines += DoubleEntryLine(ppnOutCoa, credit = taxTotal, description = "PPN Keluaran $siNo")
        }

        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = invoiceDate,
            sourceType = JournalSourceType.SALES_INVOICE,
            sourceId = siId,
            sourceNo = siNo,
            description = "Faktur Penjualan $siNo ($customerName)",
            lines = lines,
            ctx = ctx,
        )

        if (taxTotal.isPositive) {
            val dpp = subtotal - discountTotal
            recordTaxInvoiceInTx(
                taxInvoiceNo = "FP-OUT-$siNo",
                taxType = TaxInvoiceType.OUTPUT_VAT,
                branchId = branchId,
                partnerName = customerName,
                partnerNpwp = customerNpwp,
                sourceType = "SALES_INVOICE",
                sourceId = siId,
                sourceNo = siNo,
                taxDate = invoiceDate,
                dppAmount = dpp,
                ppnAmount = taxTotal,
                actorId = ctx.principal?.userId,
            )
        }
    }

    fun postSalesReturnJournal(
        branchId: UUID,
        returnDate: LocalDate,
        retId: UUID,
        retNo: String,
        returnAmount: Money,
        returnCogs: Money,
        ctx: RequestContext,
    ) {
        val retCoa = resolveMappedCoaId("SALES_RETURN").toString()
        val arCoa = resolveMappedCoaId("AR_TRADE").toString()
        val invCoa = resolveMappedCoaId("INVENTORY").toString()
        val cogsCoa = resolveMappedCoaId("COGS").toString()

        val lines = mutableListOf<DoubleEntryLine>()
        if (returnAmount.isPositive) {
            lines += DoubleEntryLine(retCoa, debit = returnAmount, description = "Retur Penjualan $retNo")
            lines += DoubleEntryLine(arCoa, credit = returnAmount, description = "Pengurangan Piutang Retur $retNo")
        }
        if (returnCogs.isPositive) {
            lines += DoubleEntryLine(invCoa, debit = returnCogs, description = "Pemulihan Persediaan Retur $retNo")
            lines += DoubleEntryLine(cogsCoa, credit = returnCogs, description = "Pemulihan HPP Retur $retNo")
        }
        if (lines.size >= 2) {
            postJournalInCurrentTx(
                branchId = branchId,
                entryDate = returnDate,
                sourceType = JournalSourceType.SALES_RETURN,
                sourceId = retId,
                sourceNo = retNo,
                description = "Retur Penjualan $retNo",
                lines = lines,
                ctx = ctx,
            )
        }
    }

    fun postStockAdjustmentJournal(
        branchId: UUID,
        adjustmentDate: LocalDate,
        adjId: UUID,
        adjNo: String,
        totalInCost: Money,
        totalOutCost: Money,
        ctx: RequestContext,
    ) {
        val invCoa = resolveMappedCoaId("INVENTORY").toString()
        val varCoa = resolveMappedCoaId("INVENTORY_VARIANCE").toString()
        val lines = mutableListOf<DoubleEntryLine>()
        if (totalInCost.isPositive) {
            lines += DoubleEntryLine(invCoa, debit = totalInCost, description = "Surplus Opname/Penyesuaian $adjNo")
            lines += DoubleEntryLine(varCoa, credit = totalInCost, description = "Selisih Lebih Persediaan $adjNo")
        }
        if (totalOutCost.isPositive) {
            lines += DoubleEntryLine(varCoa, debit = totalOutCost, description = "Selisih Kurang Persediaan $adjNo")
            lines += DoubleEntryLine(invCoa, credit = totalOutCost, description = "Defisit Opname/Penyesuaian $adjNo")
        }
        if (lines.size >= 2) {
            postJournalInCurrentTx(
                branchId = branchId,
                entryDate = adjustmentDate,
                sourceType = JournalSourceType.STOCK_ADJUSTMENT,
                sourceId = adjId,
                sourceNo = adjNo,
                description = "Penyesuaian / Stock Opname $adjNo",
                lines = lines,
                ctx = ctx,
            )
        }
    }

    fun postCustomerPaymentJournal(
        branchId: UUID,
        paymentDate: LocalDate,
        paymentId: UUID,
        paymentNo: String,
        paymentMethodCoaId: UUID?,
        requiresClearing: Boolean,
        totalAmount: Money,
        allocatedAmount: Money,
        overpayment: Money,
        ctx: RequestContext,
    ) {
        if (!totalAmount.isPositive) return
        val debitCoa = when {
            paymentMethodCoaId != null -> paymentMethodCoaId.toString()
            requiresClearing -> resolveMappedCoaId("GIRO_IN").toString()
            else -> resolveMappedCoaId("CASH_DEFAULT").toString()
        }
        val arCoa = resolveMappedCoaId("AR_TRADE").toString()
        val advCoa = resolveMappedCoaId("CUSTOMER_ADVANCE").toString()

        val lines = mutableListOf<DoubleEntryLine>()
        lines += DoubleEntryLine(debitCoa, debit = totalAmount, description = "Penerimaan Pembayaran $paymentNo")
        if (allocatedAmount.isPositive) {
            lines += DoubleEntryLine(arCoa, credit = allocatedAmount, description = "Pelunasan Piutang $paymentNo")
        }
        if (overpayment.isPositive) {
            lines += DoubleEntryLine(advCoa, credit = overpayment, description = "Lebih Bayar Pelanggan $paymentNo")
        }

        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = paymentDate,
            sourceType = JournalSourceType.AR_PAYMENT,
            sourceId = paymentId,
            sourceNo = paymentNo,
            cashFlowCategory = CashFlowCategory.OPERATING,
            description = "Penerimaan Pembayaran Piutang $paymentNo",
            lines = lines,
            ctx = ctx,
        )
    }

    fun postGiroClearedJournal(
        branchId: UUID,
        clearDate: LocalDate,
        giroId: UUID,
        giroNo: String,
        amount: Money,
        ctx: RequestContext,
    ) {
        if (!amount.isPositive) return
        val bankCoa = resolveMappedCoaId("BANK_DEFAULT").toString()
        val giroInCoa = resolveMappedCoaId("GIRO_IN").toString()
        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = clearDate,
            sourceType = JournalSourceType.AR_GIRO_CLEARED,
            sourceId = giroId,
            sourceNo = giroNo,
            cashFlowCategory = CashFlowCategory.OPERATING,
            description = "Pencairan Giro Masuk $giroNo",
            lines = listOf(
                DoubleEntryLine(bankCoa, debit = amount, description = "Kliring Giro Masuk $giroNo"),
                DoubleEntryLine(giroInCoa, credit = amount, description = "Penyelesaian Giro Mundur $giroNo"),
            ),
            ctx = ctx,
        )
    }

    fun postGiroBouncedJournal(
        branchId: UUID,
        bounceDate: LocalDate,
        giroId: UUID,
        giroNo: String,
        totalAmount: Money,
        allocatedAmount: Money,
        overpayment: Money,
        ctx: RequestContext,
    ) {
        if (!totalAmount.isPositive) return
        val arCoa = resolveMappedCoaId("AR_TRADE").toString()
        val advCoa = resolveMappedCoaId("CUSTOMER_ADVANCE").toString()
        val giroInCoa = resolveMappedCoaId("GIRO_IN").toString()

        val lines = mutableListOf<DoubleEntryLine>()
        if (allocatedAmount.isPositive) {
            lines += DoubleEntryLine(arCoa, debit = allocatedAmount, description = "Pemulihan Piutang Giro Tolak $giroNo")
        }
        if (overpayment.isPositive) {
            lines += DoubleEntryLine(advCoa, debit = overpayment, description = "Pembatalan Lebih Bayar Giro Tolak $giroNo")
        }
        lines += DoubleEntryLine(giroInCoa, credit = totalAmount, description = "Penghapusan Giro Mundur Tolak $giroNo")

        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = bounceDate,
            sourceType = JournalSourceType.AR_GIRO_BOUNCED,
            sourceId = giroId,
            sourceNo = giroNo,
            description = "Tolakan Giro Pelanggan $giroNo",
            lines = lines,
            ctx = ctx,
        )
    }

    fun postSupplierPaymentJournal(
        branchId: UUID,
        paymentDate: LocalDate,
        paymentId: UUID,
        paymentNo: String,
        paymentMethodCoaId: UUID?,
        totalAmount: Money,
        allocatedAmount: Money,
        overpayment: Money,
        ctx: RequestContext,
    ) {
        if (!totalAmount.isPositive) return
        val apCoa = resolveMappedCoaId("AP_TRADE").toString()
        val advCoa = resolveMappedCoaId("SUPPLIER_ADVANCE").toString()
        val creditCoa = (paymentMethodCoaId ?: resolveMappedCoaId("BANK_DEFAULT")).toString()

        val lines = mutableListOf<DoubleEntryLine>()
        if (allocatedAmount.isPositive) {
            lines += DoubleEntryLine(apCoa, debit = allocatedAmount, description = "Pelunasan Hutang $paymentNo")
        }
        if (overpayment.isPositive) {
            lines += DoubleEntryLine(advCoa, debit = overpayment, description = "Lebih Bayar Supplier $paymentNo")
        }
        lines += DoubleEntryLine(creditCoa, credit = totalAmount, description = "Pembayaran Supplier $paymentNo")

        postJournalInCurrentTx(
            branchId = branchId,
            entryDate = paymentDate,
            sourceType = JournalSourceType.AP_PAYMENT,
            sourceId = paymentId,
            sourceNo = paymentNo,
            cashFlowCategory = CashFlowCategory.OPERATING,
            description = "Pembayaran Hutang Supplier $paymentNo",
            lines = lines,
            ctx = ctx,
        )
    }

    /**
     * Auto-Journal Payroll HRM (Module 10):
     * Dr 6-1000 Beban Gaji & Tunjangan = netPay + taxWithholding (earned taxable wage)
     * Cr 2-1600 Hutang Pajak PPh 21    = taxWithholding (jika > 0)
     * Cr 1-1200 Bank / Kas Pembayar    = netPay
     */
    fun postPayrollJournal(
        branchId: UUID,
        paymentDate: LocalDate,
        payrollId: UUID,
        payrollNo: String,
        periodLabel: String,
        taxWithholding: Money,
        netPay: Money,
        paymentCoaId: UUID?,
        ctx: RequestContext,
    ): JournalEntryDto {
        val totalExpense = netPay + taxWithholding
        if (!totalExpense.isPositive) {
            throw ValidationException("Total beban payroll harus lebih dari nol untuk diposting ke akuntansi.")
        }
        val expenseCoa = resolveMappedCoaId("PAYROLL_EXPENSE").toString()
        val taxCoa = resolveMappedCoaId("PAYROLL_TAX_PAYABLE").toString()
        val creditCoa = (paymentCoaId ?: resolveMappedCoaId("BANK_DEFAULT")).toString()

        val lines = mutableListOf<DoubleEntryLine>()
        lines += DoubleEntryLine(expenseCoa, debit = totalExpense, description = "Beban Gaji & Tunjangan $payrollNo ($periodLabel)")
        if (taxWithholding.isPositive) {
            lines += DoubleEntryLine(taxCoa, credit = taxWithholding, description = "Potongan PPh 21 Karyawan $payrollNo")
        }
        if (netPay.isPositive) {
            lines += DoubleEntryLine(creditCoa, credit = netPay, description = "Pembayaran Gaji Bersih $payrollNo")
        }

        return postJournalInCurrentTx(
            branchId = branchId,
            entryDate = paymentDate,
            sourceType = JournalSourceType.HRM_PAYROLL,
            sourceId = payrollId,
            sourceNo = payrollNo,
            cashFlowCategory = CashFlowCategory.OPERATING,
            description = "Posting Payroll Karyawan $payrollNo — Periode $periodLabel",
            lines = lines,
            ctx = ctx,
        )
    }

    internal fun recordTaxInvoiceInTx(
        taxInvoiceNo: String,
        taxType: TaxInvoiceType,
        branchId: UUID,
        partnerName: String,
        partnerNpwp: String?,
        sourceType: String,
        sourceId: UUID?,
        sourceNo: String,
        taxDate: LocalDate,
        dppAmount: Money,
        ppnAmount: Money,
        ppnRatePercent: BigDecimal = BigDecimal("11.00"),
        actorId: UUID?,
    ): UUID {
        val taxId = UUID.randomUUID()
        tx.dsl().execute(
            """
            INSERT INTO tax_invoices (
                id, tax_invoice_no, tax_type, branch_id, partner_name, partner_npwp,
                source_type, source_id, source_no, tax_date, dpp_amount, ppn_rate_percent, ppn_amount,
                status, created_at, created_by
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
            """.trimIndent(),
            taxId, taxInvoiceNo, taxType.name, branchId, partnerName, partnerNpwp,
            sourceType, sourceId, sourceNo, taxDate, dppAmount.normalized,
            ppnRatePercent.setScale(2, RoundingMode.HALF_UP), ppnAmount.normalized,
            TaxInvoiceStatus.RECORDED.name, actorId,
        )
        return taxId
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private fun loadJournalLines(journalId: UUID): List<JournalLineDto> = tx.dsl().fetch(
        """
        SELECT jl.id, jl.line_no, jl.coa_id, coa.code, coa.name, coa.account_type,
               jl.description, jl.debit, jl.credit, jl.is_reconciled
        FROM journal_lines jl
        JOIN chart_of_accounts coa ON coa.id = jl.coa_id
        WHERE jl.journal_entry_id = ?
        ORDER BY jl.line_no ASC
        """.trimIndent(),
        journalId,
    ).map { r ->
        JournalLineDto(
            id = r.get("id", UUID::class.java).toString(),
            lineNo = r.get("line_no", Int::class.java),
            coaId = r.get("coa_id", UUID::class.java).toString(),
            coaCode = r.get("code", String::class.java),
            coaName = r.get("name", String::class.java),
            accountType = AccountType.valueOf(r.get("account_type", String::class.java)),
            description = r.get("description", String::class.java),
            debit = Money.of(r.get("debit", BigDecimal::class.java)),
            credit = Money.of(r.get("credit", BigDecimal::class.java)),
            isReconciled = r.get("is_reconciled", Boolean::class.java) ?: false,
        )
    }

    private fun mapJournalHeader(r: org.jooq.Record, lines: List<JournalLineDto>): JournalEntryDto = JournalEntryDto(
        id = r.get("id", UUID::class.java).toString(),
        journalNo = r.get("journal_no", String::class.java),
        branchId = r.get("branch_id", UUID::class.java).toString(),
        periodCode = r.get("period_code", String::class.java),
        entryDate = r.get("entry_date", LocalDate::class.java).toString(),
        sourceType = JournalSourceType.valueOf(r.get("source_type", String::class.java)),
        sourceId = r.get("source_id", UUID::class.java)?.toString(),
        sourceNo = r.get("source_no", String::class.java),
        cashFlowCategory = CashFlowCategory.valueOf(r.get("cash_flow_category", String::class.java)),
        description = r.get("description", String::class.java),
        status = JournalStatus.valueOf(r.get("status", String::class.java)),
        totalDebit = Money.of(r.get("total_debit", BigDecimal::class.java)),
        totalCredit = Money.of(r.get("total_credit", BigDecimal::class.java)),
        reversedJournalId = r.get("reversed_journal_id", UUID::class.java)?.toString(),
        reversedByJournalId = r.get("reversed_by_journal_id", UUID::class.java)?.toString(),
        lines = lines,
    )

    private fun appendAudit(
        ctx: RequestContext,
        module: String,
        action: String,
        docId: String,
        after: String,
        before: String? = null,
    ) {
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
                beforeValue = before,
                afterValue = after,
                result = "SUCCESS",
            ),
        )
    }
}
