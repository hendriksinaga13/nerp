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
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.DocumentStateMachine
import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.PricingCalculator
import id.nerp.shared.domain.UomConverter
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreatePurchaseRequisitionRequest
import id.nerp.shared.dto.CreatePurchaseReturnRequest
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.InventoryMovementType
import id.nerp.shared.dto.LedgerStatus
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemDto
import id.nerp.shared.dto.PurchaseRequisitionDto
import id.nerp.shared.dto.PurchaseReturnDto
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
 * Module 03 — Procurement & Purchasing (P2P).
 * Alur tervalidasi: PR -> Approval -> PO -> Partial/Full Goods Receipt -> Three-Way Matching PI -> AP -> Return.
 */
class PurchasingService(
    private val tx: JooqTransactionManager,
    private val catalogRepo: MasterCatalogRepository,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val systemRepo: SystemRepository,
    private val inventoryService: InventoryService,
    private val accountingService: AccountingService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    fun createRequisition(req: CreatePurchaseRequisitionRequest, ctx: RequestContext): PurchaseRequisitionDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item PR wajib diisi.")
        val reqDate = parseDate(req.reqDate, "reqDate")

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val periodYm = reqDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "PR", periodYm)
            val prNo = "PR/${branch.code}/$periodYm/%06d".format(seq)
            val prId = UUID.randomUUID()

            var estTotal = BigDecimal.ZERO
            val resolvedItems = req.items.map { item ->
                val pid = parseUuid(item.productId, "items.productId")
                val uid = parseUuid(item.uomId, "items.uomId")
                val qty = parsePositiveDecimal(item.qty, "items.qty")
                val product = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
                if (product.uoms.none { it.uomId == uid }) throw ValidationException("Satuan tidak terdaftar pada produk.")
                estTotal = estTotal.add(item.estimatedUnitPrice.multiply(qty).normalized)
                Triple(pid, uid, qty to item.estimatedUnitPrice.normalized)
            }

            tx.dsl().execute(
                """
                INSERT INTO purchase_requisitions (id, pr_no, branch_id, req_date, status, estimated_total, notes, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                prId, prNo, branchId, reqDate, DocumentStatus.PENDING_APPROVAL.name,
                estTotal.setScale(4, RoundingMode.HALF_UP), req.notes, principal.userId,
            )
            resolvedItems.forEach { (pid, uid, pair) ->
                tx.dsl().execute(
                    """
                    INSERT INTO purchase_requisition_items (id, pr_id, product_id, uom_id, qty, estimated_unit_price)
                    VALUES (?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    UUID.randomUUID(), prId, pid, uid, pair.first, pair.second,
                )
            }

            val dto = PurchaseRequisitionDto(prId.toString(), prNo, branchId.toString(), reqDate.toString(), DocumentStatus.PENDING_APPROVAL, Money.of(estTotal), req.notes)
            appendAudit(ctx, "PURCHASING_PR", "CREATE", prId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun approveRequisition(prIdStr: String, ctx: RequestContext): PurchaseRequisitionDto {
        val principal = requireNotNull(ctx.principal)
        val prId = parseUuid(prIdStr, "prId")
        return tx.inTransaction {
            val row = tx.dsl().fetchOne(
                "SELECT id, pr_no, branch_id, req_date, status, estimated_total, notes FROM purchase_requisitions WHERE id = ? FOR UPDATE",
                prId,
            ) ?: throw NotFoundException("Purchase Requisition tidak ditemukan.")
            val branchId = row.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val currentStatus = DocumentStatus.valueOf(row.get("status", String::class.java))
            if (!DocumentStateMachine.canTransition(currentStatus, DocumentStatus.APPROVED)) {
                throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "PR berstatus $currentStatus tidak dapat di-approve.")
            }

            tx.dsl().execute(
                "UPDATE purchase_requisitions SET status = ?, approved_by = ?, approved_at = NOW(), updated_at = NOW(), version = version + 1 WHERE id = ?",
                DocumentStatus.APPROVED.name, principal.userId, prId,
            )
            val dto = PurchaseRequisitionDto(
                id = prId.toString(),
                prNo = row.get("pr_no", String::class.java),
                branchId = branchId.toString(),
                reqDate = row.get("req_date", LocalDate::class.java).toString(),
                status = DocumentStatus.APPROVED,
                estimatedTotal = Money.of(row.get("estimated_total", BigDecimal::class.java)),
                notes = row.get("notes", String::class.java),
            )
            appendAudit(ctx, "PURCHASING_PR", "APPROVE", prId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun createPurchaseOrder(req: CreatePurchaseOrderRequest, ctx: RequestContext): PurchaseOrderDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        val whId = parseUuid(req.warehouseId, "warehouseId")
        val supplierId = parseUuid(req.supplierId, "supplierId")
        val prId = req.prId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "prId") }
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item PO wajib diisi.")

        val whBranch = inventoryService.ensureWarehouseAccess(principal, whId)
        if (whBranch != branchId) throw ValidationException("Gudang tidak berada pada cabang PO yang dipilih.")
        val orderDate = parseDate(req.orderDate, "orderDate")
        val expectedDate = req.expectedDate?.takeIf { it.isNotBlank() }?.let { parseDate(it, "expectedDate") }

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val supplierName = tx.dsl().fetchOne("SELECT name FROM suppliers WHERE id = ? AND deleted_at IS NULL", supplierId)
                ?.get("name", String::class.java) ?: throw NotFoundException("Supplier tidak ditemukan.")

            if (prId != null) {
                val prStatus = tx.dsl().fetchOne("SELECT status FROM purchase_requisitions WHERE id = ?", prId)
                    ?.get("status", String::class.java) ?: throw NotFoundException("PR referensi tidak ditemukan.")
                if (prStatus != DocumentStatus.APPROVED.name) {
                    throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "PO hanya dapat dibuat dari PR berstatus APPROVED (saat ini: $prStatus).")
                }
            }

            val periodYm = orderDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "PO", periodYm)
            val poNo = "PO/${branch.code}/$periodYm/%06d".format(seq)
            val poId = UUID.randomUUID()

            var subtotal = Money.ZERO
            var taxTotal = Money.ZERO
            var grandTotal = Money.ZERO

            data class PreparedItem(
                val id: UUID,
                val productId: UUID,
                val sku: String,
                val prodName: String,
                val uomId: UUID,
                val uomCode: String,
                val mult: BigDecimal,
                val qty: BigDecimal,
                val unitPrice: BigDecimal,
                val d1: BigDecimal,
                val d2: BigDecimal,
                val taxRate: BigDecimal,
                val netUnitPrice: BigDecimal,
                val taxAmount: BigDecimal,
                val lineTotal: BigDecimal,
            )

            val prepared = req.items.map { item ->
                val pid = parseUuid(item.productId, "items.productId")
                val uid = parseUuid(item.uomId, "items.uomId")
                val qty = parsePositiveDecimal(item.qty, "items.qty")
                val d1 = parseNonNegativeDecimal(item.discPercent1, "discPercent1")
                val d2 = parseNonNegativeDecimal(item.discPercent2, "discPercent2")
                val taxRate = parseNonNegativeDecimal(item.taxRatePercent, "taxRatePercent")

                val prod = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
                val uom = prod.uoms.find { it.uomId == uid } ?: throw ValidationException("Satuan tidak terdaftar pada produk '${prod.sku}'.")

                val calc = PricingCalculator.calculateLine(qty, item.unitPrice, d1, d2, Money.ZERO, taxRate)
                val netUnit = calc.netBeforeTax.divide(qty).normalized
                subtotal += calc.netBeforeTax
                taxTotal += calc.taxAmount
                grandTotal += calc.lineTotal

                PreparedItem(
                    UUID.randomUUID(), pid, prod.sku, prod.name, uid, uom.uomCode, uom.baseMultiplier,
                    qty, item.unitPrice.normalized, d1, d2, taxRate, netUnit, calc.taxAmount.normalized, calc.lineTotal.normalized,
                )
            }

            val threshold = systemRepo.getConfig("po_approval_threshold")?.let { BigDecimal(it) } ?: BigDecimal("10000000")
            val initialStatus = if (grandTotal.normalized >= threshold) DocumentStatus.PENDING_APPROVAL else DocumentStatus.APPROVED

            tx.dsl().execute(
                """
                INSERT INTO purchase_orders (
                    id, po_no, branch_id, warehouse_id, supplier_id, pr_id, order_date, expected_date,
                    status, subtotal, tax_total, grand_total, notes, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                poId, poNo, branchId, whId, supplierId, prId, orderDate, expectedDate,
                initialStatus.name, subtotal.normalized, taxTotal.normalized, grandTotal.normalized, req.notes, principal.userId,
            )

            prepared.forEach { p ->
                tx.dsl().execute(
                    """
                    INSERT INTO purchase_order_items (
                        id, po_id, product_id, uom_id, base_multiplier, ordered_qty, received_qty, invoiced_qty,
                        unit_price, disc_percent_1, disc_percent_2, tax_rate_percent, net_unit_price, tax_amount, line_total
                    ) VALUES (?, ?, ?, ?, ?, ?, 0, 0, ?, ?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    p.id, poId, p.productId, p.uomId, p.mult, p.qty, p.unitPrice,
                    p.d1, p.d2, p.taxRate, p.netUnitPrice, p.taxAmount, p.lineTotal,
                )
            }

            val dto = PurchaseOrderDto(
                id = poId.toString(),
                poNo = poNo,
                branchId = branchId.toString(),
                warehouseId = whId.toString(),
                supplierId = supplierId.toString(),
                supplierName = supplierName,
                prId = prId?.toString(),
                orderDate = orderDate.toString(),
                status = initialStatus,
                subtotal = subtotal,
                taxTotal = taxTotal,
                grandTotal = grandTotal,
                items = prepared.map { p ->
                    PurchaseOrderItemDto(
                        p.id.toString(), p.productId.toString(), p.sku, p.prodName, p.uomId.toString(), p.uomCode,
                        p.qty.stripTrailingZeros().toPlainString(), "0", "0", Money.of(p.netUnitPrice), Money.of(p.lineTotal),
                    )
                },
            )
            appendAudit(ctx, "PURCHASING_PO", "CREATE", poId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun approvePurchaseOrder(poIdStr: String, ctx: RequestContext): PurchaseOrderDto {
        val principal = requireNotNull(ctx.principal)
        val poId = parseUuid(poIdStr, "poId")
        return tx.inTransaction {
            val row = tx.dsl().fetchOne("SELECT branch_id, status FROM purchase_orders WHERE id = ? FOR UPDATE", poId)
                ?: throw NotFoundException("Purchase Order tidak ditemukan.")
            val branchId = row.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val current = DocumentStatus.valueOf(row.get("status", String::class.java))
            if (!DocumentStateMachine.canTransition(current, DocumentStatus.APPROVED)) {
                throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "PO berstatus $current tidak dapat disetujui.")
            }

            tx.dsl().execute(
                "UPDATE purchase_orders SET status = ?, approved_by = ?, approved_at = NOW(), updated_at = NOW(), version = version + 1 WHERE id = ?",
                DocumentStatus.APPROVED.name, principal.userId, poId,
            )
            val dto = getPurchaseOrderInternal(poId)
            appendAudit(ctx, "PURCHASING_PO", "APPROVE", poId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun listPurchaseOrders(principal: AuthPrincipal): List<PurchaseOrderDto> {
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")
        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            where.append("AND po.branch_id IN (${principal.branchIds.joinToString(",") { "?" }}) ")
            args.addAll(principal.branchIds)
        }
        val ids = tx.dsl().fetch(
            "SELECT po.id FROM purchase_orders po $where ORDER BY po.created_at DESC LIMIT 100",
            *args.toTypedArray(),
        ).map { it.get("id", UUID::class.java) }
        return ids.map(::getPurchaseOrderInternal)
    }

    /**
     * Goods Receiving mendukung Partial Receiving terhadap PO APPROVED/PARTIAL
     * dan memasukkan stok batch + expired date melalui immutable `inventory_ledger`.
     */
    fun createGoodsReceipt(req: CreateGoodsReceiptRequest, ctx: RequestContext): GoodsReceiptDto {
        val principal = requireNotNull(ctx.principal)
        val poId = parseUuid(req.purchaseOrderId, "purchaseOrderId")
        val receiptDate = parseDate(req.receiptDate, "receiptDate")
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item penerimaan barang wajib diisi.")

        return tx.inTransaction {
            val po = tx.dsl().fetchOne(
                "SELECT id, po_no, branch_id, warehouse_id, status FROM purchase_orders WHERE id = ? FOR UPDATE",
                poId,
            ) ?: throw NotFoundException("Purchase Order tidak ditemukan.")
            val branchId = po.get("branch_id", UUID::class.java)
            val whId = po.get("warehouse_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val poStatus = DocumentStatus.valueOf(po.get("status", String::class.java))
            if (poStatus != DocumentStatus.APPROVED && poStatus != DocumentStatus.PARTIAL) {
                throw DomainException(ErrorCode.WORKFLOW_INVALID_TRANSITION, 409, "Penerimaan hanya diizinkan pada PO APPROVED/PARTIAL (saat ini: $poStatus).")
            }

            val branch = branchRepo.findById(branchId)!!
            val periodYm = receiptDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "GR", periodYm)
            val grNo = "GR/${branch.code}/$periodYm/%06d".format(seq)
            val grId = UUID.randomUUID()
            var totalCost = BigDecimal.ZERO

            tx.dsl().execute(
                """
                INSERT INTO goods_receipts (id, gr_no, purchase_order_id, branch_id, warehouse_id, receipt_date, status, supplier_delivery_no, total_cost, notes, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, 0, ?, ?)
                """.trimIndent(),
                grId, grNo, poId, branchId, whId, receiptDate, DocumentStatus.POSTED.name, req.supplierDeliveryNo, req.notes, principal.userId,
            )

            for (item in req.items) {
                val poItemId = parseUuid(item.purchaseOrderItemId, "items.purchaseOrderItemId")
                val incomingQty = parsePositiveDecimal(item.receivedQty, "items.receivedQty")
                if (item.batchNo.isBlank()) throw ValidationException("Nomor batch wajib diisi pada penerimaan barang.")
                val expDate = item.expiredDate?.takeIf { it.isNotBlank() }?.let { parseDate(it, "expiredDate") }

                val poi = tx.dsl().fetchOne(
                    """
                    SELECT product_id, uom_id, base_multiplier, ordered_qty, received_qty, net_unit_price
                    FROM purchase_order_items
                    WHERE id = ? AND po_id = ?
                    FOR UPDATE
                    """.trimIndent(),
                    poItemId, poId,
                ) ?: throw NotFoundException("Item PO tidak ditemukan pada PO ini.")

                val ordered = poi.get("ordered_qty", BigDecimal::class.java)
                val alreadyRec = poi.get("received_qty", BigDecimal::class.java)
                if (alreadyRec.add(incomingQty) > ordered) {
                    throw ValidationException("Qty diterima (${alreadyRec.add(incomingQty)}) melebihi qty pesanan PO ($ordered).")
                }

                val prodId = poi.get("product_id", UUID::class.java)
                val uomId = poi.get("uom_id", UUID::class.java)
                val mult = poi.get("base_multiplier", BigDecimal::class.java)
                val netUnitPrice = poi.get("net_unit_price", BigDecimal::class.java)
                val qtyBase = UomConverter.toBaseQty(incomingQty, mult)
                val unitCostBase = netUnitPrice.divide(mult, 4, RoundingMode.HALF_UP)

                tx.dsl().execute(
                    """
                    INSERT INTO goods_receipt_items (
                        id, goods_receipt_id, purchase_order_item_id, product_id, uom_id,
                        received_qty, received_qty_base, invoiced_qty, batch_no, expired_date, unit_cost_base
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, 0, ?, ?, ?)
                    """.trimIndent(),
                    UUID.randomUUID(), grId, poItemId, prodId, uomId, incomingQty, qtyBase,
                    item.batchNo.trim().uppercase(), expDate, unitCostBase,
                )
                tx.dsl().execute(
                    "UPDATE purchase_order_items SET received_qty = received_qty + ? WHERE id = ?",
                    incomingQty, poItemId,
                )

                inventoryService.receiveIntoBatch(
                    warehouseId = whId,
                    productId = prodId,
                    batchNo = item.batchNo,
                    expiredDate = expDate,
                    qtyBase = qtyBase,
                    unitCostBase = unitCostBase,
                    movementType = InventoryMovementType.PURCHASE_IN,
                    referenceType = "GOODS_RECEIPT",
                    referenceId = grId,
                    referenceNo = grNo,
                    notes = "Penerimaan PO ${po.get("po_no", String::class.java)}",
                    actorId = principal.userId,
                )
                totalCost = totalCost.add(qtyBase.multiply(unitCostBase).setScale(4, RoundingMode.HALF_UP))
            }

            tx.dsl().execute("UPDATE goods_receipts SET total_cost = ? WHERE id = ?", totalCost, grId)

            // Recalculate PO status: PARTIAL if any item still has remaining qty, else POSTED
            val openCount = tx.dsl().fetchOne(
                "SELECT COUNT(*) FROM purchase_order_items WHERE po_id = ? AND received_qty < ordered_qty",
                poId,
            )!!.get(0, Long::class.java)
            val nextPoStatus = if (openCount == 0L) DocumentStatus.POSTED else DocumentStatus.PARTIAL
            tx.dsl().execute(
                "UPDATE purchase_orders SET status = ?, updated_at = NOW(), version = version + 1 WHERE id = ?",
                nextPoStatus.name, poId,
            )

            val dto = GoodsReceiptDto(
                grId.toString(), grNo, poId.toString(), branchId.toString(), whId.toString(),
                receiptDate.toString(), DocumentStatus.POSTED, req.supplierDeliveryNo, Money.of(totalCost),
            )
            accountingService.postGoodsReceiptJournal(
                branchId = branchId,
                receiptDate = receiptDate,
                grId = grId,
                grNo = grNo,
                totalCost = Money.of(totalCost),
                ctx = ctx,
            )
            appendAudit(ctx, "PURCHASING_GR", "POST", grId.toString(), json.encodeToString(dto))
            dto
        }
    }

    /**
     * Purchase Invoice dengan THREE-WAY MATCHING ketat:
     * 1. PO vs GR (GR harus milik PO yang sama).
     * 2. Qty Invoice <= Qty diterima pada GR yang belum ditagih (mencegah over-billing).
     * 3. Harga Invoice harus cocok dengan `net_unit_price` PO dalam toleransi (default 0%).
     * Secara otomatis membentuk hutang (`ap_ledgers`).
     */
    fun createPurchaseInvoice(req: CreatePurchaseInvoiceRequest, ctx: RequestContext): PurchaseInvoiceDto {
        val principal = requireNotNull(ctx.principal)
        val poId = parseUuid(req.purchaseOrderId, "purchaseOrderId")
        val grId = parseUuid(req.goodsReceiptId, "goodsReceiptId")
        val invDate = parseDate(req.invoiceDate, "invoiceDate")
        if (req.supplierInvoiceNo.isBlank()) throw ValidationException("Nomor faktur supplier wajib diisi.")
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item invoice pembelian wajib diisi.")

        return tx.inTransaction {
            val po = tx.dsl().fetchOne(
                "SELECT id, branch_id, supplier_id FROM purchase_orders WHERE id = ? FOR UPDATE",
                poId,
            ) ?: throw NotFoundException("Purchase Order tidak ditemukan.")
            val branchId = po.get("branch_id", UUID::class.java)
            val supplierId = po.get("supplier_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val gr = tx.dsl().fetchOne(
                "SELECT id, purchase_order_id FROM goods_receipts WHERE id = ? FOR UPDATE",
                grId,
            ) ?: throw NotFoundException("Goods Receipt tidak ditemukan.")
            if (gr.get("purchase_order_id", UUID::class.java) != poId) {
                throw DomainException(ErrorCode.THREE_WAY_MATCH_FAILED, 422, "Three-Way Matching gagal: Goods Receipt bukan milik PO yang dipilih.")
            }

            val dupSupInv = tx.dsl().fetchOne(
                "SELECT id FROM purchase_invoices WHERE supplier_id = ? AND supplier_invoice_no = ?",
                supplierId, req.supplierInvoiceNo.trim(),
            )
            if (dupSupInv != null) {
                throw ConflictException(message = "Nomor faktur supplier '${req.supplierInvoiceNo}' sudah pernah diposting.")
            }

            val supRow = tx.dsl().fetchOne("SELECT name, npwp, payment_term_days FROM suppliers WHERE id = ?", supplierId)
            val supName = supRow?.get("name", String::class.java) ?: "Supplier"
            val supNpwp = supRow?.get("npwp", String::class.java)
            val termDays = supRow?.get("payment_term_days", Int::class.java) ?: 30
            val dueDate = invDate.plusDays(termDays.toLong())
            val tolerancePct = systemRepo.getConfig("three_way_price_tolerance_pct")?.let { BigDecimal(it) } ?: BigDecimal.ZERO

            val branch = branchRepo.findById(branchId)!!
            val periodYm = invDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "PI", periodYm)
            val piNo = "PI/${branch.code}/$periodYm/%06d".format(seq)
            val piId = UUID.randomUUID()

            var subtotal = Money.ZERO
            var taxTotal = Money.ZERO
            var grandTotal = Money.ZERO

            data class MatchedLine(
                val poItemId: UUID,
                val grItemId: UUID,
                val productId: UUID,
                val uomId: UUID,
                val qty: BigDecimal,
                val unitPrice: BigDecimal,
                val taxAmount: BigDecimal,
                val lineTotal: BigDecimal,
            )

            val matchedLines = req.items.map { item ->
                val poItemId = parseUuid(item.purchaseOrderItemId, "items.purchaseOrderItemId")
                val invQty = parsePositiveDecimal(item.invoicedQty, "items.invoicedQty")

                val poi = tx.dsl().fetchOne(
                    "SELECT product_id, uom_id, net_unit_price, tax_rate_percent, received_qty, invoiced_qty FROM purchase_order_items WHERE id = ? AND po_id = ? FOR UPDATE",
                    poItemId, poId,
                ) ?: throw DomainException(ErrorCode.THREE_WAY_MATCH_FAILED, 422, "Three-Way Matching gagal: Item PO tidak valid.")

                val gri = tx.dsl().fetchOne(
                    "SELECT id, received_qty, invoiced_qty FROM goods_receipt_items WHERE goods_receipt_id = ? AND purchase_order_item_id = ? FOR UPDATE",
                    grId, poItemId,
                ) ?: throw DomainException(ErrorCode.THREE_WAY_MATCH_FAILED, 422, "Three-Way Matching gagal: Item tidak ditemukan pada Goods Receipt.")

                val grOpenQty = gri.get("received_qty", BigDecimal::class.java).subtract(gri.get("invoiced_qty", BigDecimal::class.java))
                if (invQty > grOpenQty) {
                    throw DomainException(
                        ErrorCode.THREE_WAY_MATCH_FAILED,
                        422,
                        "Three-Way Matching gagal: Qty invoice ($invQty) melebihi qty diterima yang belum ditagih ($grOpenQty).",
                    )
                }

                val poPrice = poi.get("net_unit_price", BigDecimal::class.java)
                val invPrice = item.unitPrice.normalized
                val allowedDiff = poPrice.multiply(tolerancePct).divide(BigDecimal("100"), 4, RoundingMode.HALF_UP)
                if (invPrice.subtract(poPrice).abs() > allowedDiff) {
                    throw DomainException(
                        ErrorCode.THREE_WAY_MATCH_FAILED,
                        422,
                        "Three-Way Matching gagal: Harga invoice ($invPrice) tidak sesuai harga PO ($poPrice).",
                    )
                }

                val taxRate = poi.get("tax_rate_percent", BigDecimal::class.java)
                val lineNet = Money.of(invPrice).multiply(invQty)
                val lineTax = lineNet.percentage(taxRate)
                val lineTotal = lineNet + lineTax
                subtotal += lineNet
                taxTotal += lineTax
                grandTotal += lineTotal

                MatchedLine(
                    poItemId, gri.get("id", UUID::class.java),
                    poi.get("product_id", UUID::class.java), poi.get("uom_id", UUID::class.java),
                    invQty, invPrice, lineTax.normalized, lineTotal.normalized,
                )
            }

            tx.dsl().execute(
                """
                INSERT INTO purchase_invoices (
                    id, pi_no, supplier_invoice_no, purchase_order_id, goods_receipt_id, branch_id, supplier_id,
                    invoice_date, due_date, status, subtotal, tax_total, grand_total, notes, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                piId, piNo, req.supplierInvoiceNo.trim(), poId, grId, branchId, supplierId,
                invDate, dueDate, DocumentStatus.POSTED.name, subtotal.normalized, taxTotal.normalized, grandTotal.normalized, req.notes, principal.userId,
            )

            matchedLines.forEach { m ->
                tx.dsl().execute(
                    """
                    INSERT INTO purchase_invoice_items (id, purchase_invoice_id, purchase_order_item_id, product_id, uom_id, invoiced_qty, unit_price, tax_amount, line_total)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    UUID.randomUUID(), piId, m.poItemId, m.productId, m.uomId, m.qty, m.unitPrice, m.taxAmount, m.lineTotal,
                )
                tx.dsl().execute("UPDATE goods_receipt_items SET invoiced_qty = invoiced_qty + ? WHERE id = ?", m.qty, m.grItemId)
                tx.dsl().execute("UPDATE purchase_order_items SET invoiced_qty = invoiced_qty + ? WHERE id = ?", m.qty, m.poItemId)
            }

            // Atomically create Account Payable ledger entry
            val apId = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO ap_ledgers (id, branch_id, supplier_id, purchase_invoice_id, invoice_no, invoice_date, due_date, original_amount, paid_amount, return_debit_amount, status)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, 0, 0, ?)
                """.trimIndent(),
                apId, branchId, supplierId, piId, piNo, invDate, dueDate, grandTotal.normalized, LedgerStatus.OPEN.name,
            )

            accountingService.postPurchaseInvoiceJournal(
                branchId = branchId,
                invoiceDate = invDate,
                piId = piId,
                piNo = piNo,
                supplierInvoiceNo = req.supplierInvoiceNo.trim(),
                supplierName = supName,
                supplierNpwp = supNpwp,
                subtotal = subtotal,
                taxTotal = taxTotal,
                grandTotal = grandTotal,
                ctx = ctx,
            )

            val dto = PurchaseInvoiceDto(
                piId.toString(), piNo, req.supplierInvoiceNo.trim(), poId.toString(), grId.toString(),
                branchId.toString(), supplierId.toString(), invDate.toString(), dueDate.toString(),
                DocumentStatus.POSTED, subtotal, taxTotal, grandTotal, apId.toString(),
            )
            appendAudit(ctx, "PURCHASING_INVOICE", "POST", piId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun createPurchaseReturn(req: CreatePurchaseReturnRequest, ctx: RequestContext): PurchaseReturnDto {
        val principal = requireNotNull(ctx.principal)
        val piId = parseUuid(req.purchaseInvoiceId, "purchaseInvoiceId")
        val whId = parseUuid(req.warehouseId, "warehouseId")
        val retDate = parseDate(req.returnDate, "returnDate")
        if (req.reason.isBlank()) throw ValidationException("Alasan retur pembelian wajib diisi.")
        if (req.items.isEmpty()) throw ValidationException("Minimal 1 item retur wajib diisi.")

        return tx.inTransaction {
            val pi = tx.dsl().fetchOne("SELECT branch_id, supplier_id, pi_no FROM purchase_invoices WHERE id = ?", piId)
                ?: throw NotFoundException("Purchase Invoice tidak ditemukan.")
            val branchId = pi.get("branch_id", UUID::class.java)
            val supplierId = pi.get("supplier_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
            inventoryService.ensureWarehouseAccess(principal, whId)

            val branch = branchRepo.findById(branchId)!!
            val periodYm = retDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "PRN", periodYm)
            val retNo = "PRN/${branch.code}/$periodYm/%06d".format(seq)
            val retId = UUID.randomUUID()
            var totalReturn = Money.ZERO
            var totalDeductedCost = BigDecimal.ZERO

            for (item in req.items) {
                val pid = parseUuid(item.productId, "items.productId")
                val uid = parseUuid(item.uomId, "items.uomId")
                val qty = parsePositiveDecimal(item.qty, "items.qty")
                val prod = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
                val uom = prod.uoms.find { it.uomId == uid } ?: throw ValidationException("Satuan tidak terdaftar pada produk.")
                val qtyBase = UomConverter.toBaseQty(qty, uom.baseMultiplier)

                val costOut = inventoryService.deductFromSpecificBatch(
                    warehouseId = whId,
                    productId = pid,
                    batchNo = item.batchNo,
                    qtyBase = qtyBase,
                    movementType = InventoryMovementType.PURCHASE_RETURN_OUT,
                    referenceType = "PURCHASE_RETURN",
                    referenceId = retId,
                    referenceNo = retNo,
                    notes = req.reason,
                    actorId = principal.userId,
                )
                totalDeductedCost = totalDeductedCost.add(costOut)
                totalReturn += item.unitPrice.multiply(qty)
            }

            tx.dsl().execute(
                """
                INSERT INTO purchase_returns (id, return_no, purchase_invoice_id, branch_id, warehouse_id, supplier_id, return_date, status, reason, total_amount, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """.trimIndent(),
                retId, retNo, piId, branchId, whId, supplierId, retDate, DocumentStatus.POSTED.name, req.reason, totalReturn.normalized, principal.userId,
            )

            // Apply return debit reduction to AP Ledger
            val ap = tx.dsl().fetchOne(
                "SELECT id, original_amount, paid_amount, return_debit_amount FROM ap_ledgers WHERE purchase_invoice_id = ? FOR UPDATE",
                piId,
            )
            if (ap != null) {
                val apId = ap.get("id", UUID::class.java)
                val newDebit = ap.get("return_debit_amount", BigDecimal::class.java).add(totalReturn.normalized)
                val orig = ap.get("original_amount", BigDecimal::class.java)
                val paid = ap.get("paid_amount", BigDecimal::class.java)
                val remaining = orig.subtract(paid).subtract(newDebit)
                val status = when {
                    remaining <= BigDecimal.ZERO -> LedgerStatus.PAID
                    paid.add(newDebit) > BigDecimal.ZERO -> LedgerStatus.PARTIAL
                    else -> LedgerStatus.OPEN
                }
                tx.dsl().execute(
                    "UPDATE ap_ledgers SET return_debit_amount = ?, status = ?, updated_at = NOW() WHERE id = ?",
                    newDebit, status.name, apId,
                )
            }

            accountingService.postPurchaseReturnJournal(
                branchId = branchId,
                returnDate = retDate,
                retId = retId,
                retNo = retNo,
                apReduction = totalReturn,
                inventoryCost = Money.of(totalDeductedCost),
                ctx = ctx,
            )

            val dto = PurchaseReturnDto(retId.toString(), retNo, piId.toString(), retDate.toString(), DocumentStatus.POSTED, totalReturn)
            appendAudit(ctx, "PURCHASING_RETURN", "POST", retId.toString(), json.encodeToString(dto))
            dto
        }
    }

    private fun getPurchaseOrderInternal(poId: UUID): PurchaseOrderDto {
        val po = tx.dsl().fetchOne(
            """
            SELECT po.id, po.po_no, po.branch_id, po.warehouse_id, po.supplier_id, s.name AS sup_name,
                   po.pr_id, po.order_date, po.status, po.subtotal, po.tax_total, po.grand_total
            FROM purchase_orders po
            JOIN suppliers s ON s.id = po.supplier_id
            WHERE po.id = ?
            """.trimIndent(),
            poId,
        ) ?: throw NotFoundException("PO tidak ditemukan.")

        val items = tx.dsl().fetch(
            """
            SELECT i.id, i.product_id, p.sku, p.name AS prod_name, i.uom_id, u.code AS uom_code,
                   i.ordered_qty, i.received_qty, i.invoiced_qty, i.net_unit_price, i.line_total
            FROM purchase_order_items i
            JOIN products p ON p.id = i.product_id
            JOIN uoms u ON u.id = i.uom_id
            WHERE i.po_id = ?
            """.trimIndent(),
            poId,
        ).map { r ->
            PurchaseOrderItemDto(
                r.get("id", UUID::class.java).toString(),
                r.get("product_id", UUID::class.java).toString(),
                r.get("sku", String::class.java),
                r.get("prod_name", String::class.java),
                r.get("uom_id", UUID::class.java).toString(),
                r.get("uom_code", String::class.java),
                r.get("ordered_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                r.get("received_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                r.get("invoiced_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                Money.of(r.get("net_unit_price", BigDecimal::class.java)),
                Money.of(r.get("line_total", BigDecimal::class.java)),
            )
        }

        return PurchaseOrderDto(
            id = po.get("id", UUID::class.java).toString(),
            poNo = po.get("po_no", String::class.java),
            branchId = po.get("branch_id", UUID::class.java).toString(),
            warehouseId = po.get("warehouse_id", UUID::class.java).toString(),
            supplierId = po.get("supplier_id", UUID::class.java).toString(),
            supplierName = po.get("sup_name", String::class.java),
            prId = po.get("pr_id", UUID::class.java)?.toString(),
            orderDate = po.get("order_date", LocalDate::class.java).toString(),
            status = DocumentStatus.valueOf(po.get("status", String::class.java)),
            subtotal = Money.of(po.get("subtotal", BigDecimal::class.java)),
            taxTotal = Money.of(po.get("tax_total", BigDecimal::class.java)),
            grandTotal = Money.of(po.get("grand_total", BigDecimal::class.java)),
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
