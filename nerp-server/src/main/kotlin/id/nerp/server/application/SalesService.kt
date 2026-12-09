package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.DocumentStateMachine
import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.PricingCalculator
import id.nerp.shared.domain.UomConverter
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSalesReturnRequest
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.InventoryMovementType
import id.nerp.shared.dto.LedgerStatus
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ResolvePriceRequest
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemDto
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SalesReturnDto
import id.nerp.shared.dto.StockValuationStrategy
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
 * Module 05 — Sales Management (O2C).
 * Alur tervalidasi: SO/Taking Order/Canvas -> Validasi Harga/Credit Limit -> Approval -> Stock Reservation (FEFO/FIFO)
 * -> Delivery Order (Surat Jalan + COGS) -> Sales Invoice (+ AR Ledger) -> Sales Return.
 */
class SalesService(
    private val tx: JooqTransactionManager,
    private val catalogRepo: MasterCatalogRepository,
    private val partnerRepo: MasterPartnerOrgRepository,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val catalogService: MasterCatalogService,
    private val inventoryService: InventoryService,
    private val accountingService: AccountingService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    fun createSalesOrder(req: CreateSalesOrderRequest, ctx: RequestContext): SalesOrderDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val whId = parseUuid(req.warehouseId, "warehouseId")
        val customerId = parseUuid(req.customerId, "customerId")
        val salesmanId = req.salesmanId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "salesmanId") }
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item pesanan penjualan wajib diisi.")
        val whBranch = inventoryService.ensureWarehouseAccess(principal, whId)
        if (whBranch != branchId) throw ValidationException("Gudang tidak berada pada cabang Sales Order.")
        val orderDate = parseDate(req.orderDate, "orderDate")

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val customer = partnerRepo.findCustomerById(customerId) ?: throw NotFoundException("Pelanggan tidak ditemukan.")
            if (!customer.isActive) throw ValidationException("Pelanggan '${customer.code}' tidak aktif.")
            if (customer.isCreditBlocked) {
                throw DomainException(ErrorCode.CUSTOMER_CREDIT_BLOCKED, 403, "Pelanggan '${customer.name}' sedang dalam status blokir kredit.")
            }

            val periodYm = orderDate.format(ymFmt)
            val docPrefix = when (req.orderType) {
                SalesOrderType.SALES_ORDER -> "SO"
                SalesOrderType.TAKING_ORDER -> "TO"
                SalesOrderType.CANVAS -> "CV"
            }
            val seq = sequenceRepo.nextSequence(branchId, docPrefix, periodYm)
            val soNo = "$docPrefix/${branch.code}/$periodYm/%06d".format(seq)
            val soId = UUID.randomUUID()

            var subtotal = Money.ZERO
            var discountTotal = Money.ZERO
            var taxTotal = Money.ZERO
            var grandTotal = Money.ZERO

            data class PreparedSoLine(
                val id: UUID,
                val productId: UUID,
                val sku: String,
                val prodName: String,
                val uomId: UUID,
                val uomCode: String,
                val mult: BigDecimal,
                val qty: BigDecimal,
                val unitPrice: Money,
                val d1: BigDecimal,
                val d2: BigDecimal,
                val dFlat: Money,
                val discountAmt: Money,
                val taxRate: BigDecimal,
                val taxAmt: Money,
                val lineTotal: Money,
                val isBonus: Boolean,
            )

            val prepared = req.items.map { item ->
                val pid = parseUuid(item.productId, "items.productId")
                val uid = parseUuid(item.uomId, "items.uomId")
                val qty = parsePositiveDecimal(item.qty, "items.qty")
                val d1 = parseNonNegativeDecimal(item.discPercent1, "discPercent1")
                val d2 = parseNonNegativeDecimal(item.discPercent2, "discPercent2")

                val prod = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
                val uom = prod.uoms.find { it.uomId == uid } ?: throw ValidationException("Satuan tidak terdaftar pada produk '${prod.sku}'.")

                val resolvedPrice = item.unitPriceOverride ?: catalogService.resolvePrice(
                    ResolvePriceRequest(
                        productId = pid.toString(),
                        uomId = uid.toString(),
                        priceType = PriceType.SELL,
                        branchId = branchId.toString(),
                        customerGroupId = customer.customerGroupId.toString(),
                        qty = qty.toPlainString(),
                        date = orderDate.toString(),
                    ),
                ).resolvedPrice

                val calc = PricingCalculator.calculateLine(
                    qty = qty,
                    unitPrice = resolvedPrice,
                    discPercent1 = d1,
                    discPercent2 = d2,
                    discFlatAmount = item.discFlatAmount,
                    taxRatePercent = prod.taxRatePercent,
                    isBonus = item.isBonus,
                )

                subtotal += calc.grossAmount
                discountTotal += calc.discountAmount
                taxTotal += calc.taxAmount
                grandTotal += calc.lineTotal

                PreparedSoLine(
                    UUID.randomUUID(), pid, prod.sku, prod.name, uid, uom.uomCode, uom.baseMultiplier,
                    qty, resolvedPrice, d1, d2, item.discFlatAmount, calc.discountAmount,
                    prod.taxRatePercent, calc.taxAmount, calc.lineTotal, item.isBonus,
                )
            }

            // Live Credit Limit Evaluation (AR Balance + Open Approved SOs + New SO)
            val arExposure = tx.dsl().fetchOne(
                "SELECT COALESCE(SUM(balance_amount), 0) FROM ar_ledgers WHERE customer_id = ? AND status <> 'PAID'",
                customerId,
            )!!.get(0, BigDecimal::class.java)
            val openSoExposure = tx.dsl().fetchOne(
                "SELECT COALESCE(SUM(grand_total), 0) FROM sales_orders WHERE customer_id = ? AND status IN ('APPROVED', 'PARTIAL')",
                customerId,
            )!!.get(0, BigDecimal::class.java)
            val totalExposure = arExposure.add(openSoExposure).add(grandTotal.normalized)

            val creditLimitExceeded = customer.creditLimit > BigDecimal.ZERO && totalExposure > customer.creditLimit
            val initialStatus = if (creditLimitExceeded) DocumentStatus.PENDING_APPROVAL else DocumentStatus.APPROVED
            val approvalReason = if (creditLimitExceeded) {
                "Melebihi limit kredit pelanggan (Eksposur Rp ${totalExposure.setScale(0, RoundingMode.HALF_UP)} > Limit Rp ${customer.creditLimit.setScale(0, RoundingMode.HALF_UP)}). Memerlukan approval manajer."
            } else {
                null
            }

            tx.dsl().execute(
                """
                INSERT INTO sales_orders (
                    id, so_no, branch_id, warehouse_id, customer_id, salesman_id, order_type, order_date,
                    valuation_strategy, status, credit_approval_reason, subtotal, discount_total, tax_total,
                    grand_total, notes, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                soId, soNo, branchId, whId, customerId, salesmanId ?: customer.salesmanId, req.orderType.name,
                orderDate, req.strategy.name, initialStatus.name, approvalReason,
                subtotal.normalized, discountTotal.normalized, taxTotal.normalized, grandTotal.normalized, req.notes, principal.userId,
            )

            prepared.forEach { p ->
                tx.dsl().execute(
                    """
                    INSERT INTO sales_order_items (
                        id, so_id, product_id, uom_id, base_multiplier, ordered_qty, delivered_qty,
                        unit_price, disc_percent_1, disc_percent_2, disc_flat_amount, discount_amount,
                        tax_rate_percent, tax_amount, line_total, is_bonus
                    ) VALUES (?, ?, ?, ?, ?, ?, 0, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    p.id, soId, p.productId, p.uomId, p.mult, p.qty,
                    p.unitPrice.normalized, p.d1, p.d2, p.dFlat.normalized, p.discountAmt.normalized,
                    p.taxRate, p.taxAmt.normalized, p.lineTotal.normalized, p.isBonus,
                )
            }

            // If auto-approved, immediately reserve stock atomically (SELECT ... FOR UPDATE)
            if (initialStatus == DocumentStatus.APPROVED) {
                prepared.forEach { p ->
                    val qtyBase = UomConverter.toBaseQty(p.qty, p.mult)
                    inventoryService.reserveStock(
                        warehouseId = whId,
                        productId = p.productId,
                        qtyBase = qtyBase,
                        strategy = req.strategy,
                        referenceType = "SALES_ORDER",
                        referenceId = soId,
                        referenceItemId = p.id,
                        referenceNo = soNo,
                        actorId = principal.userId,
                    )
                }
            }

            val dto = getSalesOrderInternal(soId)
            appendAudit(ctx, "SALES_ORDER", "CREATE", soId.toString(), json.encodeToString(dto))
            dto
        }
    }

    /** Menyetujui Sales Order (mis. override credit limit) dan langsung mereservasi stok secara atomik. */
    fun approveSalesOrder(soIdStr: String, ctx: RequestContext): SalesOrderDto {
        val principal = requireNotNull(ctx.principal)
        val soId = parseUuid(soIdStr, "soId")
        return tx.inTransaction {
            val so = tx.dsl().fetchOne(
                "SELECT so_no, branch_id, warehouse_id, valuation_strategy, status FROM sales_orders WHERE id = ? FOR UPDATE",
                soId,
            ) ?: throw NotFoundException("Sales Order tidak ditemukan.")
            val branchId = so.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val current = DocumentStatus.valueOf(so.get("status", String::class.java))
            if (!DocumentStateMachine.canTransition(current, DocumentStatus.APPROVED)) {
                throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "SO berstatus $current tidak dapat disetujui.")
            }

            val whId = so.get("warehouse_id", UUID::class.java)
            val soNo = so.get("so_no", String::class.java)
            val strategy = StockValuationStrategy.valueOf(so.get("valuation_strategy", String::class.java))

            val items = tx.dsl().fetch(
                "SELECT id, product_id, ordered_qty, base_multiplier FROM sales_order_items WHERE so_id = ?",
                soId,
            )
            for (r in items) {
                val qtyBase = UomConverter.toBaseQty(
                    r.get("ordered_qty", BigDecimal::class.java),
                    r.get("base_multiplier", BigDecimal::class.java),
                )
                inventoryService.reserveStock(
                    warehouseId = whId,
                    productId = r.get("product_id", UUID::class.java),
                    qtyBase = qtyBase,
                    strategy = strategy,
                    referenceType = "SALES_ORDER",
                    referenceId = soId,
                    referenceItemId = r.get("id", UUID::class.java),
                    referenceNo = soNo,
                    actorId = principal.userId,
                )
            }

            tx.dsl().execute(
                "UPDATE sales_orders SET status = ?, approved_by = ?, approved_at = NOW(), updated_at = NOW(), version = version + 1 WHERE id = ?",
                DocumentStatus.APPROVED.name, principal.userId, soId,
            )
            val dto = getSalesOrderInternal(soId)
            appendAudit(ctx, "SALES_ORDER", "APPROVE", soId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun listSalesOrders(principal: AuthPrincipal): List<SalesOrderDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            where.append("AND so.branch_id IN (${principal.branchIds.joinToString(",") { "?" }}) ")
            args.addAll(principal.branchIds)
        }
        val ids = tx.dsl().fetch(
            "SELECT so.id FROM sales_orders so $where ORDER BY so.created_at DESC LIMIT 100",
            *args.toTypedArray(),
        ).map { it.get("id", UUID::class.java) }
        return ids.map(::getSalesOrderInternal)
    }

    /**
     * Delivery Order / Surat Jalan: memotong stok ter-reservasi berdasarkan layer FEFO/FIFO
     * dan menghitung HPP/COGS aktual secara akurat.
     */
    fun createDeliveryOrder(req: CreateDeliveryOrderRequest, ctx: RequestContext): DeliveryOrderDto {
        val principal = requireNotNull(ctx.principal)
        val soId = parseUuid(req.salesOrderId, "salesOrderId")
        val deliveryDate = parseDate(req.deliveryDate, "deliveryDate")
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item pengiriman wajib diisi.")

        return tx.inTransaction {
            val so = tx.dsl().fetchOne(
                "SELECT id, branch_id, warehouse_id, status FROM sales_orders WHERE id = ? FOR UPDATE",
                soId,
            ) ?: throw NotFoundException("Sales Order tidak ditemukan.")
            val branchId = so.get("branch_id", UUID::class.java)
            val whId = so.get("warehouse_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val soStatus = DocumentStatus.valueOf(so.get("status", String::class.java))
            if (soStatus != DocumentStatus.APPROVED && soStatus != DocumentStatus.PARTIAL) {
                throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "Delivery Order hanya untuk SO APPROVED/PARTIAL (saat ini: $soStatus).")
            }

            val branch = branchRepo.findById(branchId)!!
            val periodYm = deliveryDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "SJ", periodYm)
            val doNo = "SJ/${branch.code}/$periodYm/%06d".format(seq)
            val doId = UUID.randomUUID()
            var totalCogs = BigDecimal.ZERO

            tx.dsl().execute(
                """
                INSERT INTO delivery_orders (id, do_no, sales_order_id, branch_id, warehouse_id, delivery_date, status, total_cogs, driver_name, vehicle_no, notes, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, 0, ?, ?, ?, ?)
                """.trimIndent(),
                doId, doNo, soId, branchId, whId, deliveryDate, DocumentStatus.POSTED.name, req.driverName, req.vehicleNo, req.notes, principal.userId,
            )

            for (item in req.items) {
                val soiId = parseUuid(item.salesOrderItemId, "items.salesOrderItemId")
                val qty = parsePositiveDecimal(item.deliveredQty, "items.deliveredQty")
                val soi = tx.dsl().fetchOne(
                    "SELECT product_id, uom_id, base_multiplier, ordered_qty, delivered_qty FROM sales_order_items WHERE id = ? AND so_id = ? FOR UPDATE",
                    soiId, soId,
                ) ?: throw NotFoundException("Item Sales Order tidak ditemukan.")

                val ordered = soi.get("ordered_qty", BigDecimal::class.java)
                val delivered = soi.get("delivered_qty", BigDecimal::class.java)
                if (delivered.add(qty) > ordered) {
                    throw ValidationException("Qty dikirim (${delivered.add(qty)}) melebihi qty pesanan ($ordered).")
                }

                val mult = soi.get("base_multiplier", BigDecimal::class.java)
                val qtyBase = UomConverter.toBaseQty(qty, mult)
                val itemCogs = inventoryService.consumeReservedStock(
                    referenceType = "SALES_ORDER",
                    referenceId = soId,
                    referenceItemId = soiId,
                    qtyBase = qtyBase,
                    outReferenceType = "DELIVERY_ORDER",
                    outReferenceId = doId,
                    outReferenceNo = doNo,
                    actorId = principal.userId,
                )

                tx.dsl().execute(
                    """
                    INSERT INTO delivery_order_items (id, delivery_order_id, sales_order_item_id, product_id, uom_id, delivered_qty, delivered_qty_base, cogs_amount)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    UUID.randomUUID(), doId, soiId, soi.get("product_id", UUID::class.java), soi.get("uom_id", UUID::class.java),
                    qty, qtyBase, itemCogs,
                )
                tx.dsl().execute("UPDATE sales_order_items SET delivered_qty = delivered_qty + ? WHERE id = ?", qty, soiId)
                totalCogs = totalCogs.add(itemCogs)
            }

            tx.dsl().execute("UPDATE delivery_orders SET total_cogs = ? WHERE id = ?", totalCogs, doId)

            val remainingItems = tx.dsl().fetchOne(
                "SELECT COUNT(*) FROM sales_order_items WHERE so_id = ? AND delivered_qty < ordered_qty",
                soId,
            )!!.get(0, Long::class.java)
            val nextSoStatus = if (remainingItems == 0L) DocumentStatus.POSTED else DocumentStatus.PARTIAL
            tx.dsl().execute(
                "UPDATE sales_orders SET status = ?, updated_at = NOW(), version = version + 1 WHERE id = ?",
                nextSoStatus.name, soId,
            )

            val dto = DeliveryOrderDto(
                doId.toString(), doNo, soId.toString(), branchId.toString(), whId.toString(),
                deliveryDate.toString(), DocumentStatus.POSTED, Money.of(totalCogs), req.driverName, req.vehicleNo,
            )
            accountingService.postDeliveryOrderJournal(
                branchId = branchId,
                deliveryDate = deliveryDate,
                doId = doId,
                doNo = doNo,
                totalCogs = Money.of(totalCogs),
                ctx = ctx,
            )
            appendAudit(ctx, "SALES_DELIVERY", "POST", doId.toString(), json.encodeToString(dto))
            dto
        }
    }

    /** Memposting Sales Invoice dari Delivery Order dan otomatis menerbitkan Piutang (`ar_ledgers`). */
    fun createSalesInvoice(req: CreateSalesInvoiceRequest, ctx: RequestContext): SalesInvoiceDto {
        val principal = requireNotNull(ctx.principal)
        val soId = parseUuid(req.salesOrderId, "salesOrderId")
        val doId = parseUuid(req.deliveryOrderId, "deliveryOrderId")
        val invDate = parseDate(req.invoiceDate, "invoiceDate")

        return tx.inTransaction {
            val dOrder = tx.dsl().fetchOne(
                "SELECT sales_order_id, branch_id, total_cogs, invoiced FROM delivery_orders WHERE id = ? FOR UPDATE",
                doId,
            ) ?: throw NotFoundException("Delivery Order tidak ditemukan.")
            if (dOrder.get("sales_order_id", UUID::class.java) != soId) {
                throw ValidationException("Delivery Order bukan milik Sales Order yang dipilih.")
            }
            if (dOrder.get("invoiced", Boolean::class.java) == true) {
                throw ConflictException(message = "Delivery Order sudah pernah dibuatkan Sales Invoice.")
            }

            val so = tx.dsl().fetchOne(
                "SELECT branch_id, customer_id, salesman_id FROM sales_orders WHERE id = ?",
                soId,
            ) ?: throw NotFoundException("Sales Order tidak ditemukan.")
            val branchId = so.get("branch_id", UUID::class.java)
            val customerId = so.get("customer_id", UUID::class.java)
            val salesmanId = so.get("salesman_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val customer = partnerRepo.findCustomerById(customerId)!!
            val dueDate = invDate.plusDays(customer.creditDays.toLong())
            val totalCogs = dOrder.get("total_cogs", BigDecimal::class.java)

            // Calculate proportional amounts from delivered quantities
            val doLines = tx.dsl().fetch(
                """
                SELECT doi.delivered_qty, soi.ordered_qty, soi.unit_price, soi.disc_percent_1, soi.disc_percent_2,
                       soi.disc_flat_amount, soi.tax_rate_percent, soi.is_bonus
                FROM delivery_order_items doi
                JOIN sales_order_items soi ON soi.id = doi.sales_order_item_id
                WHERE doi.delivery_order_id = ?
                """.trimIndent(),
                doId,
            )

            var subtotal = Money.ZERO
            var discountTotal = Money.ZERO
            var taxTotal = Money.ZERO
            var grandTotal = Money.ZERO

            for (r in doLines) {
                val delQty = r.get("delivered_qty", BigDecimal::class.java)
                val ordQty = r.get("ordered_qty", BigDecimal::class.java)
                val ratio = delQty.divide(ordQty, 6, RoundingMode.HALF_UP)
                val propFlat = Money.of(r.get("disc_flat_amount", BigDecimal::class.java).multiply(ratio))
                val calc = PricingCalculator.calculateLine(
                    qty = delQty,
                    unitPrice = Money.of(r.get("unit_price", BigDecimal::class.java)),
                    discPercent1 = r.get("disc_percent_1", BigDecimal::class.java),
                    discPercent2 = r.get("disc_percent_2", BigDecimal::class.java),
                    discFlatAmount = propFlat,
                    taxRatePercent = r.get("tax_rate_percent", BigDecimal::class.java),
                    isBonus = r.get("is_bonus", Boolean::class.java) ?: false,
                )
                subtotal += calc.grossAmount
                discountTotal += calc.discountAmount
                taxTotal += calc.taxAmount
                grandTotal += calc.lineTotal
            }

            val branch = branchRepo.findById(branchId)!!
            val periodYm = invDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "SI", periodYm)
            val siNo = "SI/${branch.code}/$periodYm/%06d".format(seq)
            val siId = UUID.randomUUID()

            tx.dsl().execute(
                """
                INSERT INTO sales_invoices (
                    id, si_no, sales_order_id, delivery_order_id, branch_id, customer_id, salesman_id,
                    invoice_date, due_date, status, subtotal, discount_total, tax_total, grand_total, total_cogs, notes, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                siId, siNo, soId, doId, branchId, customerId, salesmanId, invDate, dueDate,
                DocumentStatus.POSTED.name, subtotal.normalized, discountTotal.normalized, taxTotal.normalized,
                grandTotal.normalized, totalCogs, req.notes, principal.userId,
            )
            tx.dsl().execute("UPDATE delivery_orders SET invoiced = TRUE WHERE id = ?", doId)

            val arId = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO ar_ledgers (id, branch_id, customer_id, sales_invoice_id, invoice_no, invoice_date, due_date, original_amount, paid_amount, return_credit_amount, status)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, 0, 0, ?)
                """.trimIndent(),
                arId, branchId, customerId, siId, siNo, invDate, dueDate, grandTotal.normalized, LedgerStatus.OPEN.name,
            )

            accountingService.postSalesInvoiceJournal(
                branchId = branchId,
                invoiceDate = invDate,
                siId = siId,
                siNo = siNo,
                customerName = customer.name,
                customerNpwp = customer.npwp,
                subtotal = subtotal,
                discountTotal = discountTotal,
                taxTotal = taxTotal,
                grandTotal = grandTotal,
                ctx = ctx,
            )

            val dto = SalesInvoiceDto(
                siId.toString(), siNo, soId.toString(), doId.toString(), branchId.toString(),
                customerId.toString(), salesmanId?.toString(), invDate.toString(), dueDate.toString(),
                DocumentStatus.POSTED, subtotal, discountTotal, taxTotal, grandTotal, Money.of(totalCogs), arId.toString(),
            )
            appendAudit(ctx, "SALES_INVOICE", "POST", siId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun createSalesReturn(req: CreateSalesReturnRequest, ctx: RequestContext): SalesReturnDto {
        val principal = requireNotNull(ctx.principal)
        val siId = parseUuid(req.salesInvoiceId, "salesInvoiceId")
        val whId = parseUuid(req.warehouseId, "warehouseId")
        val retDate = parseDate(req.returnDate, "returnDate")
        if (req.reason.isBlank()) throw ValidationException("Alasan retur penjualan wajib diisi.")
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item retur wajib diisi.")

        return tx.inTransaction {
            val si = tx.dsl().fetchOne("SELECT branch_id, customer_id FROM sales_invoices WHERE id = ?", siId)
                ?: throw NotFoundException("Sales Invoice tidak ditemukan.")
            val branchId = si.get("branch_id", UUID::class.java)
            val customerId = si.get("customer_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
            inventoryService.ensureWarehouseAccess(principal, whId)

            val branch = branchRepo.findById(branchId)!!
            val periodYm = retDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "SRN", periodYm)
            val retNo = "SRN/${branch.code}/$periodYm/%06d".format(seq)
            val retId = UUID.randomUUID()
            var totalAmount = Money.ZERO
            var totalCogs = Money.ZERO

            for (item in req.items) {
                val pid = parseUuid(item.productId, "items.productId")
                val uid = parseUuid(item.uomId, "items.uomId")
                val qty = parsePositiveDecimal(item.qty, "items.qty")
                val prod = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
                val uom = prod.uoms.find { it.uomId == uid } ?: throw ValidationException("Satuan tidak terdaftar pada produk.")
                val qtyBase = UomConverter.toBaseQty(qty, uom.baseMultiplier)
                val unitCostBase = item.unitCost.normalized.divide(uom.baseMultiplier, 4, RoundingMode.HALF_UP)

                inventoryService.receiveIntoBatch(
                    warehouseId = whId,
                    productId = pid,
                    batchNo = item.batchNo,
                    expiredDate = item.expiredDate?.takeIf { it.isNotBlank() }?.let { parseDate(it, "expiredDate") },
                    qtyBase = qtyBase,
                    unitCostBase = unitCostBase,
                    movementType = InventoryMovementType.SALE_RETURN_IN,
                    referenceType = "SALES_RETURN",
                    referenceId = retId,
                    referenceNo = retNo,
                    notes = req.reason,
                    actorId = principal.userId,
                )
                totalAmount += item.unitPrice.multiply(qty)
                totalCogs += Money.of(qtyBase.multiply(unitCostBase))
            }

            tx.dsl().execute(
                """
                INSERT INTO sales_returns (id, return_no, sales_invoice_id, branch_id, warehouse_id, customer_id, return_date, status, reason, total_amount, total_cogs, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                retId, retNo, siId, branchId, whId, customerId, retDate, DocumentStatus.POSTED.name,
                req.reason, totalAmount.normalized, totalCogs.normalized, principal.userId,
            )

            // Apply return credit to AR Ledger
            val ar = tx.dsl().fetchOne(
                "SELECT id, original_amount, paid_amount, return_credit_amount FROM ar_ledgers WHERE sales_invoice_id = ? FOR UPDATE",
                siId,
            )
            if (ar != null) {
                val arId = ar.get("id", UUID::class.java)
                val newCredit = ar.get("return_credit_amount", BigDecimal::class.java).add(totalAmount.normalized)
                val orig = ar.get("original_amount", BigDecimal::class.java)
                val paid = ar.get("paid_amount", BigDecimal::class.java)
                val remaining = orig.subtract(paid).subtract(newCredit)
                val status = when {
                    remaining <= BigDecimal.ZERO -> LedgerStatus.PAID
                    paid.add(newCredit) > BigDecimal.ZERO -> LedgerStatus.PARTIAL
                    else -> LedgerStatus.OPEN
                }
                tx.dsl().execute(
                    "UPDATE ar_ledgers SET return_credit_amount = ?, status = ?, updated_at = NOW() WHERE id = ?",
                    newCredit, status.name, arId,
                )
            }

            accountingService.postSalesReturnJournal(
                branchId = branchId,
                returnDate = retDate,
                retId = retId,
                retNo = retNo,
                returnAmount = totalAmount,
                returnCogs = totalCogs,
                ctx = ctx,
            )

            val dto = SalesReturnDto(retId.toString(), retNo, siId.toString(), retDate.toString(), DocumentStatus.POSTED, totalAmount)
            appendAudit(ctx, "SALES_RETURN", "POST", retId.toString(), json.encodeToString(dto))
            dto
        }
    }

    private fun getSalesOrderInternal(soId: UUID): SalesOrderDto {
        val so = tx.dsl().fetchOne(
            """
            SELECT so.id, so.so_no, so.branch_id, so.warehouse_id, so.customer_id, c.name AS cust_name,
                   so.salesman_id, so.order_type, so.order_date, so.status, so.credit_approval_reason,
                   so.subtotal, so.discount_total, so.tax_total, so.grand_total
            FROM sales_orders so
            JOIN customers c ON c.id = so.customer_id
            WHERE so.id = ?
            """.trimIndent(),
            soId,
        ) ?: throw NotFoundException("Sales Order tidak ditemukan.")

        val items = tx.dsl().fetch(
            """
            SELECT i.id, i.product_id, p.sku, p.name AS prod_name, i.uom_id, u.code AS uom_code,
                   i.ordered_qty, i.delivered_qty, i.unit_price, i.discount_amount, i.tax_amount, i.line_total, i.is_bonus
            FROM sales_order_items i
            JOIN products p ON p.id = i.product_id
            JOIN uoms u ON u.id = i.uom_id
            WHERE i.so_id = ?
            """.trimIndent(),
            soId,
        ).map { r ->
            SalesOrderItemDto(
                r.get("id", UUID::class.java).toString(),
                r.get("product_id", UUID::class.java).toString(),
                r.get("sku", String::class.java),
                r.get("prod_name", String::class.java),
                r.get("uom_id", UUID::class.java).toString(),
                r.get("uom_code", String::class.java),
                r.get("ordered_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                r.get("delivered_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                Money.of(r.get("unit_price", BigDecimal::class.java)),
                Money.of(r.get("discount_amount", BigDecimal::class.java)),
                Money.of(r.get("tax_amount", BigDecimal::class.java)),
                Money.of(r.get("line_total", BigDecimal::class.java)),
                r.get("is_bonus", Boolean::class.java) ?: false,
            )
        }

        return SalesOrderDto(
            id = so.get("id", UUID::class.java).toString(),
            soNo = so.get("so_no", String::class.java),
            branchId = so.get("branch_id", UUID::class.java).toString(),
            warehouseId = so.get("warehouse_id", UUID::class.java).toString(),
            customerId = so.get("customer_id", UUID::class.java).toString(),
            customerName = so.get("cust_name", String::class.java),
            salesmanId = so.get("salesman_id", UUID::class.java)?.toString(),
            orderType = SalesOrderType.valueOf(so.get("order_type", String::class.java)),
            orderDate = so.get("order_date", LocalDate::class.java).toString(),
            status = DocumentStatus.valueOf(so.get("status", String::class.java)),
            creditApprovalReason = so.get("credit_approval_reason", String::class.java),
            subtotal = Money.of(so.get("subtotal", BigDecimal::class.java)),
            discountTotal = Money.of(so.get("discount_total", BigDecimal::class.java)),
            taxTotal = Money.of(so.get("tax_total", BigDecimal::class.java)),
            grandTotal = Money.of(so.get("grand_total", BigDecimal::class.java)),
            items = items,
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
