package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AgingReportDto
import id.nerp.shared.dto.ApLedgerDto
import id.nerp.shared.dto.ArLedgerDto
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.CustomerPaymentDto
import id.nerp.shared.dto.GiroStatus
import id.nerp.shared.dto.LedgerStatus
import id.nerp.shared.dto.SupplierPaymentDto
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.time.temporal.ChronoUnit
import java.util.UUID

/**
 * Module 06 (Account Receivable) & Module 07 (Account Payable).
 * Mendukung alokasi multi-invoice, partial payment, overpayment, Giro clearing/bouncing,
 * Aging Report, dan proteksi Idempotency-Key.
 */
class ReceivablePayableService(
    private val tx: JooqTransactionManager,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val idempotencyService: IdempotencyService,
    private val accountingService: AccountingService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    // =========================================================================
    // Module 06: Account Receivable (AR)
    // =========================================================================

    fun listArLedgers(principal: AuthPrincipal, customerId: String? = null): List<ArLedgerDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            where.append("AND ar.branch_id IN (${principal.branchIds.joinToString(",") { "?" }}) ")
            args.addAll(principal.branchIds)
        }
        if (!customerId.isNullOrBlank()) {
            where.append("AND ar.customer_id = ? ")
            args.add(parseUuid(customerId, "customerId"))
        }

        return tx.dsl().fetch(
            """
            SELECT ar.id, ar.branch_id, ar.customer_id, c.name AS cust_name, ar.sales_invoice_id,
                   ar.invoice_no, ar.invoice_date, ar.due_date, ar.original_amount, ar.paid_amount,
                   ar.return_credit_amount, ar.balance_amount, ar.status
            FROM ar_ledgers ar
            JOIN customers c ON c.id = ar.customer_id
            $where
            ORDER BY ar.due_date ASC, ar.invoice_no ASC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            ArLedgerDto(
                id = r.get("id", UUID::class.java).toString(),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                customerId = r.get("customer_id", UUID::class.java).toString(),
                customerName = r.get("cust_name", String::class.java),
                salesInvoiceId = r.get("sales_invoice_id", UUID::class.java).toString(),
                invoiceNo = r.get("invoice_no", String::class.java),
                invoiceDate = r.get("invoice_date", LocalDate::class.java).toString(),
                dueDate = r.get("due_date", LocalDate::class.java).toString(),
                originalAmount = Money.of(r.get("original_amount", BigDecimal::class.java)),
                paidAmount = Money.of(r.get("paid_amount", BigDecimal::class.java)),
                returnCreditAmount = Money.of(r.get("return_credit_amount", BigDecimal::class.java)),
                balanceAmount = Money.of(r.get("balance_amount", BigDecimal::class.java)),
                status = LedgerStatus.valueOf(r.get("status", String::class.java)),
            )
        }
    }

    fun getArAging(principal: AuthPrincipal, asOfDateStr: String): AgingReportDto {
        val asOf = parseDate(asOfDateStr, "asOfDate")
        val openLedgers = listArLedgers(principal).filter { it.balanceAmount.isPositive }
        return computeAging(asOf, openLedgers.map { LocalDate.parse(it.dueDate) to it.balanceAmount })
    }

    fun createCustomerPayment(
        req: CreateCustomerPaymentRequest,
        idempotencyKey: String?,
        ctx: RequestContext,
    ): CustomerPaymentDto {
        val principal = requireNotNull(ctx.principal)
        return idempotencyService.execute(
            idempotencyKey = idempotencyKey,
            userId = principal.userId,
            endpoint = "POST:/api/v1/ar/payments",
            canonicalPayload = json.encodeToString(req),
            serializer = CustomerPaymentDto.serializer(),
        ) {
            executeCustomerPayment(req, ctx)
        }
    }

    private fun executeCustomerPayment(req: CreateCustomerPaymentRequest, ctx: RequestContext): CustomerPaymentDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val customerId = parseUuid(req.customerId, "customerId")
        val salesmanId = req.salesmanId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "salesmanId") }
        val methodId = parseUuid(req.paymentMethodId, "paymentMethodId")
        val payDate = parseDate(req.paymentDate, "paymentDate")

        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (!req.totalAmount.isPositive) throw ValidationException("Nominal pembayaran harus lebih besar dari nol.")
        if (req.allocations.isEmpty()) throw ValidationException("Minimal 1 alokasi invoice wajib diisi.")

        val totalAlloc = req.allocations.fold(Money.ZERO) { acc, a ->
            if (!a.allocatedAmount.isPositive) throw ValidationException("Nominal alokasi harus > 0.")
            acc + a.allocatedAmount
        }
        if (totalAlloc > req.totalAmount) {
            throw ValidationException("Total alokasi (${totalAlloc.toPlainDecimalString()}) melebihi total pembayaran (${req.totalAmount.toPlainDecimalString()}).")
        }

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val method = tx.dsl().fetchOne("SELECT requires_clearing, coa_id FROM payment_methods WHERE id = ?", methodId)
                ?: throw NotFoundException("Metode pembayaran tidak ditemukan.")
            val requiresClearing = method.get("requires_clearing", Boolean::class.java) ?: false
            val methodCoaId = method.get("coa_id", UUID::class.java)
            if (requiresClearing && (req.giroNo.isNullOrBlank() || req.giroDueDate.isNullOrBlank())) {
                throw ValidationException("Pembayaran giro wajib menyertakan giroNo dan giroDueDate.")
            }

            val periodYm = payDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "ARPAY", periodYm)
            val payNo = "ARPAY/${branch.code}/$periodYm/%06d".format(seq)
            val payId = UUID.randomUUID()

            tx.dsl().execute(
                """
                INSERT INTO customer_payments (
                    id, payment_no, branch_id, customer_id, salesman_id, payment_method_id, payment_date,
                    total_amount, allocated_amount, reference_no, notes, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                payId, payNo, branchId, customerId, salesmanId, methodId, payDate,
                req.totalAmount.normalized, totalAlloc.normalized, req.referenceNo, req.notes, principal.userId,
            )

            // Lock AR rows in deterministic order to avoid deadlock
            val sortedAllocs = req.allocations.map { parseUuid(it.ledgerId, "allocations.ledgerId") to it.allocatedAmount }
                .sortedBy { it.first }

            for ((ledgerId, allocAmt) in sortedAllocs) {
                val ar = tx.dsl().fetchOne(
                    "SELECT customer_id, original_amount, paid_amount, return_credit_amount, balance_amount FROM ar_ledgers WHERE id = ? FOR UPDATE",
                    ledgerId,
                ) ?: throw NotFoundException("AR Ledger tidak ditemukan.")
                if (ar.get("customer_id", UUID::class.java) != customerId) {
                    throw ValidationException("Invoice piutang bukan milik pelanggan yang dipilih.")
                }
                val balance = ar.get("balance_amount", BigDecimal::class.java)
                if (allocAmt.normalized > balance) {
                    throw ValidationException("Alokasi (${allocAmt.normalized}) melebihi sisa piutang invoice ($balance).")
                }

                tx.dsl().execute(
                    "INSERT INTO ar_payment_allocations (id, customer_payment_id, ar_ledger_id, allocated_amount) VALUES (?, ?, ?, ?)",
                    UUID.randomUUID(), payId, ledgerId, allocAmt.normalized,
                )
                val newPaid = ar.get("paid_amount", BigDecimal::class.java).add(allocAmt.normalized)
                val orig = ar.get("original_amount", BigDecimal::class.java)
                val retCredit = ar.get("return_credit_amount", BigDecimal::class.java)
                val newBalance = orig.subtract(newPaid).subtract(retCredit)
                val newStatus = if (newBalance <= BigDecimal.ZERO) LedgerStatus.PAID else LedgerStatus.PARTIAL

                tx.dsl().execute(
                    "UPDATE ar_ledgers SET paid_amount = ?, status = ?, updated_at = NOW() WHERE id = ?",
                    newPaid, newStatus.name, ledgerId,
                )
            }

            var giroId: UUID? = null
            var giroStatus: GiroStatus? = null
            if (requiresClearing) {
                giroId = UUID.randomUUID()
                giroStatus = GiroStatus.PENDING
                tx.dsl().execute(
                    """
                    INSERT INTO giro_instruments (id, customer_payment_id, giro_no, bank_name, due_date, amount, status)
                    VALUES (?, ?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    giroId, payId, req.giroNo!!.trim(), req.bankName, parseDate(req.giroDueDate!!, "giroDueDate"),
                    req.totalAmount.normalized, GiroStatus.PENDING.name,
                )
            }

            val overpayment = req.totalAmount - totalAlloc
            accountingService.postCustomerPaymentJournal(
                branchId = branchId,
                paymentDate = payDate,
                paymentId = payId,
                paymentNo = payNo,
                paymentMethodCoaId = methodCoaId,
                requiresClearing = requiresClearing,
                totalAmount = req.totalAmount,
                allocatedAmount = totalAlloc,
                overpayment = overpayment,
                ctx = ctx,
            )

            val dto = CustomerPaymentDto(
                payId.toString(), payNo, branchId.toString(), customerId.toString(), payDate.toString(),
                req.totalAmount, totalAlloc, overpayment, giroId?.toString(), giroStatus,
            )
            appendAudit(ctx, "AR_PAYMENT", "POST", payId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun updateGiroStatus(giroIdStr: String, targetStatus: GiroStatus, reason: String?, ctx: RequestContext): Map<String, String> {
        val principal = requireNotNull(ctx.principal)
        val giroId = parseUuid(giroIdStr, "giroId")
        if (targetStatus == GiroStatus.PENDING) throw ValidationException("Status target giro harus CLEARED atau BOUNCED.")

        return tx.inTransaction {
            val giro = tx.dsl().fetchOne(
                """
                SELECT g.customer_payment_id, g.status, g.giro_no, g.amount,
                       cp.branch_id, cp.total_amount, cp.allocated_amount, cp.payment_date
                FROM giro_instruments g
                JOIN customer_payments cp ON cp.id = g.customer_payment_id
                WHERE g.id = ?
                FOR UPDATE OF g
                """.trimIndent(),
                giroId,
            ) ?: throw NotFoundException("Instrumen giro tidak ditemukan.")
            val branchId = giro.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val current = GiroStatus.valueOf(giro.get("status", String::class.java))
            if (current != GiroStatus.PENDING) {
                throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "Giro sudah berstatus $current dan tidak dapat diubah.")
            }

            val paymentId = giro.get("customer_payment_id", UUID::class.java)
            val giroNo = giro.get("giro_no", String::class.java)
            val giroAmount = Money.of(giro.get("amount", BigDecimal::class.java))
            val totalAmt = Money.of(giro.get("total_amount", BigDecimal::class.java))
            val allocAmt = Money.of(giro.get("allocated_amount", BigDecimal::class.java))
            val eventDate = giro.get("payment_date", LocalDate::class.java)

            if (targetStatus == GiroStatus.CLEARED) {
                tx.dsl().execute(
                    "UPDATE giro_instruments SET status = 'CLEARED', cleared_at = NOW(), updated_at = NOW() WHERE id = ?",
                    giroId,
                )
                accountingService.postGiroClearedJournal(
                    branchId = branchId,
                    clearDate = eventDate,
                    giroId = giroId,
                    giroNo = giroNo,
                    amount = giroAmount,
                    ctx = ctx,
                )
            } else {
                // Bounced giro: reverse all allocations and restore customer AR balances atomically
                val allocs = tx.dsl().fetch(
                    "SELECT id, ar_ledger_id, allocated_amount FROM ar_payment_allocations WHERE customer_payment_id = ? AND is_reversed = FALSE FOR UPDATE",
                    paymentId,
                )
                for (a in allocs) {
                    val allocId = a.get("id", UUID::class.java)
                    val arId = a.get("ar_ledger_id", UUID::class.java)
                    val amt = a.get("allocated_amount", BigDecimal::class.java)
                    val ar = tx.dsl().fetchOne("SELECT original_amount, paid_amount, return_credit_amount FROM ar_ledgers WHERE id = ? FOR UPDATE", arId)!!
                    val newPaid = ar.get("paid_amount", BigDecimal::class.java).subtract(amt).max(BigDecimal.ZERO)
                    val retCredit = ar.get("return_credit_amount", BigDecimal::class.java)
                    val status = if (newPaid.add(retCredit) <= BigDecimal.ZERO) LedgerStatus.OPEN else LedgerStatus.PARTIAL
                    tx.dsl().execute("UPDATE ar_ledgers SET paid_amount = ?, status = ?, updated_at = NOW() WHERE id = ?", newPaid, status.name, arId)
                    tx.dsl().execute("UPDATE ar_payment_allocations SET is_reversed = TRUE WHERE id = ?", allocId)
                }
                tx.dsl().execute(
                    "UPDATE giro_instruments SET status = 'BOUNCED', bounced_reason = ?, updated_at = NOW() WHERE id = ?",
                    reason ?: "Giro ditolak bank", giroId,
                )
                accountingService.postGiroBouncedJournal(
                    branchId = branchId,
                    bounceDate = eventDate,
                    giroId = giroId,
                    giroNo = giroNo,
                    totalAmount = totalAmt,
                    allocatedAmount = allocAmt,
                    overpayment = totalAmt - allocAmt,
                    ctx = ctx,
                )
            }

            val res = mapOf("giroId" to giroId.toString(), "status" to targetStatus.name)
            appendAudit(ctx, "AR_GIRO", targetStatus.name, giroId.toString(), json.encodeToString(res))
            res
        }
    }

    // =========================================================================
    // Module 07: Account Payable (AP)
    // =========================================================================

    fun listApLedgers(principal: AuthPrincipal, supplierId: String? = null): List<ApLedgerDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            where.append("AND ap.branch_id IN (${principal.branchIds.joinToString(",") { "?" }}) ")
            args.addAll(principal.branchIds)
        }
        if (!supplierId.isNullOrBlank()) {
            where.append("AND ap.supplier_id = ? ")
            args.add(parseUuid(supplierId, "supplierId"))
        }

        return tx.dsl().fetch(
            """
            SELECT ap.id, ap.branch_id, ap.supplier_id, s.name AS sup_name, ap.purchase_invoice_id,
                   ap.invoice_no, ap.invoice_date, ap.due_date, ap.original_amount, ap.paid_amount,
                   ap.return_debit_amount, ap.balance_amount, ap.status
            FROM ap_ledgers ap
            JOIN suppliers s ON s.id = ap.supplier_id
            $where
            ORDER BY ap.due_date ASC, ap.invoice_no ASC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            ApLedgerDto(
                id = r.get("id", UUID::class.java).toString(),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                supplierId = r.get("supplier_id", UUID::class.java).toString(),
                supplierName = r.get("sup_name", String::class.java),
                purchaseInvoiceId = r.get("purchase_invoice_id", UUID::class.java).toString(),
                invoiceNo = r.get("invoice_no", String::class.java),
                invoiceDate = r.get("invoice_date", LocalDate::class.java).toString(),
                dueDate = r.get("due_date", LocalDate::class.java).toString(),
                originalAmount = Money.of(r.get("original_amount", BigDecimal::class.java)),
                paidAmount = Money.of(r.get("paid_amount", BigDecimal::class.java)),
                returnDebitAmount = Money.of(r.get("return_debit_amount", BigDecimal::class.java)),
                balanceAmount = Money.of(r.get("balance_amount", BigDecimal::class.java)),
                status = LedgerStatus.valueOf(r.get("status", String::class.java)),
            )
        }
    }

    fun getApAging(principal: AuthPrincipal, asOfDateStr: String): AgingReportDto {
        val asOf = parseDate(asOfDateStr, "asOfDate")
        val openLedgers = listApLedgers(principal).filter { it.balanceAmount.isPositive }
        return computeAging(asOf, openLedgers.map { LocalDate.parse(it.dueDate) to it.balanceAmount })
    }

    fun createSupplierPayment(
        req: CreateSupplierPaymentRequest,
        idempotencyKey: String?,
        ctx: RequestContext,
    ): SupplierPaymentDto {
        val principal = requireNotNull(ctx.principal)
        return idempotencyService.execute(
            idempotencyKey = idempotencyKey,
            userId = principal.userId,
            endpoint = "POST:/api/v1/ap/payments",
            canonicalPayload = json.encodeToString(req),
            serializer = SupplierPaymentDto.serializer(),
        ) {
            executeSupplierPayment(req, ctx)
        }
    }

    private fun executeSupplierPayment(req: CreateSupplierPaymentRequest, ctx: RequestContext): SupplierPaymentDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val supplierId = parseUuid(req.supplierId, "supplierId")
        val methodId = parseUuid(req.paymentMethodId, "paymentMethodId")
        val payDate = parseDate(req.paymentDate, "paymentDate")

        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (!req.totalAmount.isPositive) throw ValidationException("Nominal pembayaran supplier harus > 0.")
        if (req.allocations.isEmpty()) throw ValidationException("Minimal 1 alokasi hutang wajib diisi.")

        val totalAlloc = req.allocations.fold(Money.ZERO) { acc, a ->
            if (!a.allocatedAmount.isPositive) throw ValidationException("Nominal alokasi harus > 0.")
            acc + a.allocatedAmount
        }
        if (totalAlloc > req.totalAmount) throw ValidationException("Total alokasi melebihi total pembayaran supplier.")

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val methodCoaId = tx.dsl().fetchOne("SELECT coa_id FROM payment_methods WHERE id = ?", methodId)
                ?.get("coa_id", UUID::class.java)
            val periodYm = payDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "APPAY", periodYm)
            val payNo = "APPAY/${branch.code}/$periodYm/%06d".format(seq)
            val payId = UUID.randomUUID()

            tx.dsl().execute(
                """
                INSERT INTO supplier_payments (id, payment_no, branch_id, supplier_id, payment_method_id, payment_date, total_amount, allocated_amount, reference_no, notes, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                payId, payNo, branchId, supplierId, methodId, payDate, req.totalAmount.normalized, totalAlloc.normalized, req.referenceNo, req.notes, principal.userId,
            )

            val sortedAllocs = req.allocations.map { parseUuid(it.ledgerId, "allocations.ledgerId") to it.allocatedAmount }
                .sortedBy { it.first }

            for ((ledgerId, allocAmt) in sortedAllocs) {
                val ap = tx.dsl().fetchOne(
                    "SELECT supplier_id, original_amount, paid_amount, return_debit_amount, balance_amount FROM ap_ledgers WHERE id = ? FOR UPDATE",
                    ledgerId,
                ) ?: throw NotFoundException("AP Ledger tidak ditemukan.")
                if (ap.get("supplier_id", UUID::class.java) != supplierId) {
                    throw ValidationException("Invoice hutang bukan milik supplier yang dipilih.")
                }
                val balance = ap.get("balance_amount", BigDecimal::class.java)
                if (allocAmt.normalized > balance) {
                    throw ValidationException("Alokasi (${allocAmt.normalized}) melebihi sisa hutang ($balance).")
                }

                tx.dsl().execute(
                    "INSERT INTO ap_payment_allocations (id, supplier_payment_id, ap_ledger_id, allocated_amount) VALUES (?, ?, ?, ?)",
                    UUID.randomUUID(), payId, ledgerId, allocAmt.normalized,
                )
                val newPaid = ap.get("paid_amount", BigDecimal::class.java).add(allocAmt.normalized)
                val orig = ap.get("original_amount", BigDecimal::class.java)
                val retDebit = ap.get("return_debit_amount", BigDecimal::class.java)
                val newBalance = orig.subtract(newPaid).subtract(retDebit)
                val newStatus = if (newBalance <= BigDecimal.ZERO) LedgerStatus.PAID else LedgerStatus.PARTIAL
                tx.dsl().execute(
                    "UPDATE ap_ledgers SET paid_amount = ?, status = ?, updated_at = NOW() WHERE id = ?",
                    newPaid, newStatus.name, ledgerId,
                )
            }

            val overpayment = req.totalAmount - totalAlloc
            accountingService.postSupplierPaymentJournal(
                branchId = branchId,
                paymentDate = payDate,
                paymentId = payId,
                paymentNo = payNo,
                paymentMethodCoaId = methodCoaId,
                totalAmount = req.totalAmount,
                allocatedAmount = totalAlloc,
                overpayment = overpayment,
                ctx = ctx,
            )

            val dto = SupplierPaymentDto(
                payId.toString(), payNo, branchId.toString(), supplierId.toString(), payDate.toString(),
                req.totalAmount, totalAlloc, overpayment,
            )
            appendAudit(ctx, "AP_PAYMENT", "POST", payId.toString(), json.encodeToString(dto))
            dto
        }
    }

    private fun computeAging(asOf: LocalDate, rows: List<Pair<LocalDate, Money>>): AgingReportDto {
        var current = Money.ZERO
        var b1 = Money.ZERO
        var b2 = Money.ZERO
        var b3 = Money.ZERO
        var over90 = Money.ZERO

        for ((dueDate, amt) in rows) {
            val overdueDays = ChronoUnit.DAYS.between(dueDate, asOf)
            when {
                overdueDays <= 0L -> current += amt
                overdueDays <= 30L -> b1 += amt
                overdueDays <= 60L -> b2 += amt
                overdueDays <= 90L -> b3 += amt
                else -> over90 += amt
            }
        }
        return AgingReportDto(
            asOfDate = asOf.toString(),
            currentAmount = current,
            days1To30 = b1,
            days31To60 = b2,
            days61To90 = b3,
            over90Days = over90,
            totalOutstanding = current + b1 + b2 + b3 + over90,
        )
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
