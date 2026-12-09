package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.UomConverter
import id.nerp.shared.dto.CreateStockAdjustmentRequest
import id.nerp.shared.dto.CreateStockTransferRequest
import id.nerp.shared.dto.InventoryLedgerDto
import id.nerp.shared.dto.InventoryMovementType
import id.nerp.shared.dto.InventoryValuationSummaryDto
import id.nerp.shared.dto.StockAdjustmentDto
import id.nerp.shared.dto.StockBatchDto
import id.nerp.shared.dto.StockTransferDto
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

data class ConsumedBatchSlice(
    val batchId: UUID,
    val batchNo: String,
    val expiredDate: LocalDate?,
    val qtyBase: BigDecimal,
    val unitCostBase: BigDecimal,
) {
    val totalCost: BigDecimal get() = qtyBase.multiply(unitCostBase).setScale(4, RoundingMode.HALF_UP)
}

/**
 * Single Source of Truth seluruh mutasi persediaan NERP.
 * Menegakkan aturan wajib:
 * 1. Tidak ada perubahan stok tanpa baris baru pada `inventory_ledger` (immutable append-only).
 * 2. Seluruh reservasi dan pengurangan stok memakai `SELECT ... FOR UPDATE` terurut FEFO/FIFO.
 */
class InventoryService(
    private val tx: JooqTransactionManager,
    private val catalogRepo: MasterCatalogRepository,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val accountingService: AccountingService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    // =========================================================================
    // Core Transactional Primitives (dipanggil dalam tx.inTransaction)
    // =========================================================================

    fun receiveIntoBatch(
        warehouseId: UUID,
        productId: UUID,
        batchNo: String,
        expiredDate: LocalDate?,
        qtyBase: BigDecimal,
        unitCostBase: BigDecimal,
        movementType: InventoryMovementType,
        referenceType: String,
        referenceId: UUID,
        referenceNo: String,
        notes: String?,
        actorId: UUID,
    ): UUID {
        require(qtyBase > BigDecimal.ZERO) { "Kuantitas masuk harus > 0." }
        require(unitCostBase >= BigDecimal.ZERO) { "Harga pokok tidak boleh negatif." }
        val cleanBatch = batchNo.trim().uppercase()
        val dsl = tx.dsl()

        val existing = dsl.fetchOne(
            """
            SELECT id, on_hand_qty, unit_cost
            FROM stock_batches
            WHERE warehouse_id = ? AND product_id = ? AND batch_no = ?
            FOR UPDATE
            """.trimIndent(),
            warehouseId,
            productId,
            cleanBatch,
        )

        val batchId: UUID
        val newBalance: BigDecimal
        if (existing == null) {
            batchId = UUID.randomUUID()
            newBalance = qtyBase.setScale(6, RoundingMode.HALF_UP)
            dsl.execute(
                """
                INSERT INTO stock_batches (id, warehouse_id, product_id, batch_no, expired_date, received_at, unit_cost, on_hand_qty, reserved_qty, updated_at)
                VALUES (?, ?, ?, ?, ?, NOW(), ?, ?, 0, NOW())
                """.trimIndent(),
                batchId, warehouseId, productId, cleanBatch, expiredDate,
                unitCostBase.setScale(4, RoundingMode.HALF_UP), newBalance,
            )
        } else {
            batchId = existing.get("id", UUID::class.java)
            val oldQty = existing.get("on_hand_qty", BigDecimal::class.java)
            val oldCost = existing.get("unit_cost", BigDecimal::class.java)
            newBalance = oldQty.add(qtyBase).setScale(6, RoundingMode.HALF_UP)
            val weightedCost = if (newBalance > BigDecimal.ZERO) {
                oldQty.multiply(oldCost).add(qtyBase.multiply(unitCostBase))
                    .divide(newBalance, 4, RoundingMode.HALF_UP)
            } else {
                unitCostBase.setScale(4, RoundingMode.HALF_UP)
            }
            dsl.execute(
                """
                UPDATE stock_batches
                SET on_hand_qty = ?, unit_cost = ?, expired_date = COALESCE(?, expired_date), version = version + 1, updated_at = NOW()
                WHERE id = ?
                """.trimIndent(),
                newBalance, weightedCost, expiredDate, batchId,
            )
        }

        val totalCost = qtyBase.multiply(unitCostBase).setScale(4, RoundingMode.HALF_UP)
        appendLedger(
            warehouseId = warehouseId,
            productId = productId,
            batchId = batchId,
            batchNo = cleanBatch,
            movementType = movementType,
            qtyDeltaBase = qtyBase,
            reservedDeltaBase = BigDecimal.ZERO,
            unitCost = unitCostBase,
            totalCost = totalCost,
            balanceAfterBase = newBalance,
            referenceType = referenceType,
            referenceId = referenceId,
            referenceNo = referenceNo,
            notes = notes,
            actorId = actorId,
        )
        return batchId
    }

    /**
     * Mengunci batch dengan `SELECT ... FOR UPDATE` sesuai urutan FEFO/FIFO dan mereservasi stok.
     * Mencegah race condition overselling secara deterministik.
     */
    fun reserveStock(
        warehouseId: UUID,
        productId: UUID,
        qtyBase: BigDecimal,
        strategy: StockValuationStrategy,
        referenceType: String,
        referenceId: UUID,
        referenceItemId: UUID,
        referenceNo: String,
        actorId: UUID,
    ) {
        require(qtyBase > BigDecimal.ZERO) { "Kuantitas reservasi harus > 0." }
        val dsl = tx.dsl()
        val orderClause = when (strategy) {
            StockValuationStrategy.FEFO -> "expired_date ASC NULLS LAST, received_at ASC, id ASC"
            StockValuationStrategy.FIFO -> "received_at ASC, id ASC"
        }

        val batches = dsl.fetch(
            """
            SELECT id, batch_no, on_hand_qty, reserved_qty, available_qty, unit_cost
            FROM stock_batches
            WHERE warehouse_id = ? AND product_id = ? AND on_hand_qty > reserved_qty
            ORDER BY $orderClause
            FOR UPDATE
            """.trimIndent(),
            warehouseId,
            productId,
        )

        val totalAvailable = batches.fold(BigDecimal.ZERO) { acc, r ->
            acc.add(r.get("available_qty", BigDecimal::class.java))
        }
        if (totalAvailable < qtyBase) {
            throw DomainException(
                errorCode = ErrorCode.INSUFFICIENT_STOCK,
                httpStatus = 409,
                message = "Stok tersedia tidak mencukupi (dibutuhkan $qtyBase, tersedia $totalAvailable).",
            )
        }

        var remaining = qtyBase
        for (b in batches) {
            if (remaining <= BigDecimal.ZERO) break
            val avail = b.get("available_qty", BigDecimal::class.java)
            if (avail <= BigDecimal.ZERO) continue

            val take = if (avail >= remaining) remaining else avail
            val batchId = b.get("id", UUID::class.java)
            val batchNo = b.get("batch_no", String::class.java)
            val onHand = b.get("on_hand_qty", BigDecimal::class.java)
            val newReserved = b.get("reserved_qty", BigDecimal::class.java).add(take)
            val unitCost = b.get("unit_cost", BigDecimal::class.java)

            dsl.execute(
                "UPDATE stock_batches SET reserved_qty = ?, version = version + 1, updated_at = NOW() WHERE id = ?",
                newReserved, batchId,
            )
            dsl.execute(
                """
                INSERT INTO stock_reservations (id, warehouse_id, product_id, batch_id, reference_type, reference_id, reference_item_id, qty_base, consumed_qty_base, status, created_at, updated_at)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, 0, 'ACTIVE', NOW(), NOW())
                """.trimIndent(),
                UUID.randomUUID(), warehouseId, productId, batchId, referenceType, referenceId, referenceItemId, take,
            )
            appendLedger(
                warehouseId = warehouseId,
                productId = productId,
                batchId = batchId,
                batchNo = batchNo,
                movementType = InventoryMovementType.SALE_RESERVE,
                qtyDeltaBase = BigDecimal.ZERO,
                reservedDeltaBase = take,
                unitCost = unitCost,
                totalCost = BigDecimal.ZERO,
                balanceAfterBase = onHand,
                referenceType = referenceType,
                referenceId = referenceId,
                referenceNo = referenceNo,
                notes = "Reservasi stok ($strategy)",
                actorId = actorId,
            )
            remaining = remaining.subtract(take)
        }
    }

    /**
     * Mengonsumsi reservasi stok saat Delivery Order (Surat Jalan) diposting.
     * Mengembalikan total HPP/COGS aktual berdasarkan layer batch FEFO/FIFO yang terpotong.
     */
    fun consumeReservedStock(
        referenceType: String,
        referenceId: UUID,
        referenceItemId: UUID,
        qtyBase: BigDecimal,
        outReferenceType: String,
        outReferenceId: UUID,
        outReferenceNo: String,
        actorId: UUID,
    ): BigDecimal {
        require(qtyBase > BigDecimal.ZERO) { "Kuantitas pengiriman harus > 0." }
        val dsl = tx.dsl()

        val reservations = dsl.fetch(
            """
            SELECT r.id AS res_id, r.batch_id, r.warehouse_id, r.product_id, r.qty_base, r.consumed_qty_base,
                   b.batch_no, b.on_hand_qty, b.reserved_qty, b.unit_cost
            FROM stock_reservations r
            JOIN stock_batches b ON b.id = r.batch_id
            WHERE r.reference_type = ? AND r.reference_id = ? AND r.reference_item_id = ? AND r.status = 'ACTIVE'
            ORDER BY b.expired_date ASC NULLS LAST, b.received_at ASC, r.id ASC
            FOR UPDATE OF b, r
            """.trimIndent(),
            referenceType,
            referenceId,
            referenceItemId,
        )

        val totalUnconsumed = reservations.fold(BigDecimal.ZERO) { acc, r ->
            acc.add(r.get("qty_base", BigDecimal::class.java).subtract(r.get("consumed_qty_base", BigDecimal::class.java)))
        }
        if (totalUnconsumed < qtyBase) {
            throw DomainException(
                errorCode = ErrorCode.INSUFFICIENT_STOCK,
                httpStatus = 409,
                message = "Reservasi stok tidak mencukupi untuk dikirim (diminta $qtyBase, tersisa reservasi $totalUnconsumed).",
            )
        }

        var remaining = qtyBase
        var totalCogs = BigDecimal.ZERO
        for (row in reservations) {
            if (remaining <= BigDecimal.ZERO) break
            val resId = row.get("res_id", UUID::class.java)
            val batchId = row.get("batch_id", UUID::class.java)
            val warehouseId = row.get("warehouse_id", UUID::class.java)
            val productId = row.get("product_id", UUID::class.java)
            val batchNo = row.get("batch_no", String::class.java)
            val resQty = row.get("qty_base", BigDecimal::class.java)
            val consumed = row.get("consumed_qty_base", BigDecimal::class.java)
            val openRes = resQty.subtract(consumed)
            if (openRes <= BigDecimal.ZERO) continue

            val take = if (openRes >= remaining) remaining else openRes
            val newConsumed = consumed.add(take)
            val newStatus = if (newConsumed.compareTo(resQty) >= 0) "CONSUMED" else "ACTIVE"
            val newOnHand = row.get("on_hand_qty", BigDecimal::class.java).subtract(take)
            val newReserved = row.get("reserved_qty", BigDecimal::class.java).subtract(take)
            val unitCost = row.get("unit_cost", BigDecimal::class.java)
            val sliceCost = take.multiply(unitCost).setScale(4, RoundingMode.HALF_UP)

            dsl.execute(
                "UPDATE stock_batches SET on_hand_qty = ?, reserved_qty = ?, version = version + 1, updated_at = NOW() WHERE id = ?",
                newOnHand, newReserved, batchId,
            )
            dsl.execute(
                "UPDATE stock_reservations SET consumed_qty_base = ?, status = ?, updated_at = NOW() WHERE id = ?",
                newConsumed, newStatus, resId,
            )
            appendLedger(
                warehouseId = warehouseId,
                productId = productId,
                batchId = batchId,
                batchNo = batchNo,
                movementType = InventoryMovementType.SALE_OUT,
                qtyDeltaBase = take.negate(),
                reservedDeltaBase = take.negate(),
                unitCost = unitCost,
                totalCost = sliceCost,
                balanceAfterBase = newOnHand,
                referenceType = outReferenceType,
                referenceId = outReferenceId,
                referenceNo = outReferenceNo,
                notes = "Pengeluaran pengiriman barang",
                actorId = actorId,
            )

            totalCogs = totalCogs.add(sliceCost)
            remaining = remaining.subtract(take)
        }
        return totalCogs.setScale(4, RoundingMode.HALF_UP)
    }

    /** Memotong stok tersedia dengan urutan FEFO/FIFO (untuk Transfer Gudang/Cabang). */
    fun deductAvailable(
        warehouseId: UUID,
        productId: UUID,
        qtyBase: BigDecimal,
        strategy: StockValuationStrategy,
        movementType: InventoryMovementType,
        referenceType: String,
        referenceId: UUID,
        referenceNo: String,
        notes: String?,
        actorId: UUID,
    ): List<ConsumedBatchSlice> {
        require(qtyBase > BigDecimal.ZERO) { "Kuantitas keluar harus > 0." }
        val dsl = tx.dsl()
        val orderClause = when (strategy) {
            StockValuationStrategy.FEFO -> "expired_date ASC NULLS LAST, received_at ASC, id ASC"
            StockValuationStrategy.FIFO -> "received_at ASC, id ASC"
        }

        val batches = dsl.fetch(
            """
            SELECT id, batch_no, expired_date, on_hand_qty, available_qty, unit_cost
            FROM stock_batches
            WHERE warehouse_id = ? AND product_id = ? AND on_hand_qty > reserved_qty
            ORDER BY $orderClause
            FOR UPDATE
            """.trimIndent(),
            warehouseId,
            productId,
        )

        val totalAvail = batches.fold(BigDecimal.ZERO) { acc, r -> acc.add(r.get("available_qty", BigDecimal::class.java)) }
        if (totalAvail < qtyBase) {
            throw DomainException(
                ErrorCode.INSUFFICIENT_STOCK,
                409,
                "Stok tersedia tidak mencukupi (dibutuhkan $qtyBase, tersedia $totalAvail).",
            )
        }

        val slices = mutableListOf<ConsumedBatchSlice>()
        var remaining = qtyBase
        for (b in batches) {
            if (remaining <= BigDecimal.ZERO) break
            val avail = b.get("available_qty", BigDecimal::class.java)
            if (avail <= BigDecimal.ZERO) continue

            val take = if (avail >= remaining) remaining else avail
            val batchId = b.get("id", UUID::class.java)
            val batchNo = b.get("batch_no", String::class.java)
            val exp = b.get("expired_date", LocalDate::class.java)
            val newOnHand = b.get("on_hand_qty", BigDecimal::class.java).subtract(take)
            val unitCost = b.get("unit_cost", BigDecimal::class.java)
            val sliceCost = take.multiply(unitCost).setScale(4, RoundingMode.HALF_UP)

            dsl.execute(
                "UPDATE stock_batches SET on_hand_qty = ?, version = version + 1, updated_at = NOW() WHERE id = ?",
                newOnHand, batchId,
            )
            appendLedger(
                warehouseId = warehouseId,
                productId = productId,
                batchId = batchId,
                batchNo = batchNo,
                movementType = movementType,
                qtyDeltaBase = take.negate(),
                reservedDeltaBase = BigDecimal.ZERO,
                unitCost = unitCost,
                totalCost = sliceCost,
                balanceAfterBase = newOnHand,
                referenceType = referenceType,
                referenceId = referenceId,
                referenceNo = referenceNo,
                notes = notes,
                actorId = actorId,
            )
            slices += ConsumedBatchSlice(batchId, batchNo, exp, take, unitCost)
            remaining = remaining.subtract(take)
        }
        return slices
    }

    /** Memotong stok dari batch tertentu (untuk Retur Pembelian & Stock Opname Shortage). */
    fun deductFromSpecificBatch(
        warehouseId: UUID,
        productId: UUID,
        batchNo: String,
        qtyBase: BigDecimal,
        movementType: InventoryMovementType,
        referenceType: String,
        referenceId: UUID,
        referenceNo: String,
        notes: String?,
        actorId: UUID,
    ): BigDecimal {
        require(qtyBase > BigDecimal.ZERO) { "Kuantitas keluar harus > 0." }
        val cleanBatch = batchNo.trim().uppercase()
        val dsl = tx.dsl()

        val row = dsl.fetchOne(
            """
            SELECT id, on_hand_qty, available_qty, unit_cost
            FROM stock_batches
            WHERE warehouse_id = ? AND product_id = ? AND batch_no = ?
            FOR UPDATE
            """.trimIndent(),
            warehouseId, productId, cleanBatch,
        ) ?: throw DomainException(ErrorCode.INSUFFICIENT_STOCK, 409, "Batch '$cleanBatch' tidak ditemukan di gudang.")

        val avail = row.get("available_qty", BigDecimal::class.java)
        if (avail < qtyBase) {
            throw DomainException(ErrorCode.INSUFFICIENT_STOCK, 409, "Stok batch '$cleanBatch' tidak cukup (tersedia $avail, diminta $qtyBase).")
        }
        val batchId = row.get("id", UUID::class.java)
        val newOnHand = row.get("on_hand_qty", BigDecimal::class.java).subtract(qtyBase)
        val unitCost = row.get("unit_cost", BigDecimal::class.java)
        val totalCost = qtyBase.multiply(unitCost).setScale(4, RoundingMode.HALF_UP)

        dsl.execute(
            "UPDATE stock_batches SET on_hand_qty = ?, version = version + 1, updated_at = NOW() WHERE id = ?",
            newOnHand, batchId,
        )
        appendLedger(
            warehouseId = warehouseId,
            productId = productId,
            batchId = batchId,
            batchNo = cleanBatch,
            movementType = movementType,
            qtyDeltaBase = qtyBase.negate(),
            reservedDeltaBase = BigDecimal.ZERO,
            unitCost = unitCost,
            totalCost = totalCost,
            balanceAfterBase = newOnHand,
            referenceType = referenceType,
            referenceId = referenceId,
            referenceNo = referenceNo,
            notes = notes,
            actorId = actorId,
        )
        return totalCost
    }

    // =========================================================================
    // Public API Operations (Stock List, Card, Valuation, Transfer, Opname)
    // =========================================================================

    fun listStockBatches(
        principal: AuthPrincipal,
        warehouseId: String?,
        productId: String?,
    ): List<StockBatchDto> {
        val whUuid = warehouseId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "warehouseId") }
        val prodUuid = productId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "productId") }
        val args = mutableListOf<Any>()
        val where = StringBuilder("WHERE 1=1 ")

        if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val placeholders = principal.branchIds.joinToString(",") { "?" }
            where.append("AND w.branch_id IN ($placeholders) ")
            args.addAll(principal.branchIds)
        }
        if (whUuid != null) {
            where.append("AND b.warehouse_id = ? ")
            args.add(whUuid)
        }
        if (prodUuid != null) {
            where.append("AND b.product_id = ? ")
            args.add(prodUuid)
        }

        return tx.dsl().fetch(
            """
            SELECT b.id, b.warehouse_id, w.code AS wh_code, b.product_id, p.sku, p.name AS prod_name,
                   b.batch_no, b.expired_date, b.unit_cost, b.on_hand_qty, b.reserved_qty, b.available_qty
            FROM stock_batches b
            JOIN warehouses w ON w.id = b.warehouse_id
            JOIN products p ON p.id = b.product_id
            $where
            ORDER BY p.sku ASC, b.expired_date ASC NULLS LAST, b.batch_no ASC
            """.trimIndent(),
            *args.toTypedArray(),
        ).map { r ->
            val onHand = r.get("on_hand_qty", BigDecimal::class.java)
            val cost = r.get("unit_cost", BigDecimal::class.java)
            StockBatchDto(
                id = r.get("id", UUID::class.java).toString(),
                warehouseId = r.get("warehouse_id", UUID::class.java).toString(),
                warehouseCode = r.get("wh_code", String::class.java),
                productId = r.get("product_id", UUID::class.java).toString(),
                productSku = r.get("sku", String::class.java),
                productName = r.get("prod_name", String::class.java),
                batchNo = r.get("batch_no", String::class.java),
                expiredDate = r.get("expired_date", LocalDate::class.java)?.toString(),
                unitCost = Money.of(cost),
                onHandQty = onHand.stripTrailingZeros().toPlainString(),
                reservedQty = r.get("reserved_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                availableQty = r.get("available_qty", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                valuationAmount = Money.of(onHand.multiply(cost)),
            )
        }
    }

    fun getStockCard(
        principal: AuthPrincipal,
        warehouseId: String,
        productId: String,
        page: Int,
        size: Int,
    ): PageResult<InventoryLedgerDto> {
        val whId = parseUuid(warehouseId, "warehouseId")
        val prodId = parseUuid(productId, "productId")
        ensureWarehouseAccess(principal, whId)

        val safePage = page.coerceAtLeast(1)
        val safeSize = size.coerceIn(1, 200)
        val total = tx.dsl().fetchOne(
            "SELECT COUNT(*) FROM inventory_ledger WHERE warehouse_id = ? AND product_id = ?",
            whId, prodId,
        )!!.get(0, Long::class.java)

        val items = tx.dsl().fetch(
            """
            SELECT id, occurred_at, warehouse_id, product_id, batch_id, batch_no, movement_type,
                   qty_delta_base, reserved_delta_base, unit_cost, total_cost, balance_after_base,
                   reference_type, reference_no, notes
            FROM inventory_ledger
            WHERE warehouse_id = ? AND product_id = ?
            ORDER BY occurred_at DESC
            LIMIT ? OFFSET ?
            """.trimIndent(),
            whId, prodId, safeSize, (safePage - 1) * safeSize,
        ).map { r ->
            InventoryLedgerDto(
                id = r.get("id", UUID::class.java).toString(),
                occurredAt = r.get("occurred_at", OffsetDateTime::class.java).toString(),
                warehouseId = r.get("warehouse_id", UUID::class.java).toString(),
                productId = r.get("product_id", UUID::class.java).toString(),
                batchId = r.get("batch_id", UUID::class.java)?.toString(),
                batchNo = r.get("batch_no", String::class.java),
                movementType = InventoryMovementType.valueOf(r.get("movement_type", String::class.java)),
                qtyDeltaBase = r.get("qty_delta_base", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                reservedDeltaBase = r.get("reserved_delta_base", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                unitCost = Money.of(r.get("unit_cost", BigDecimal::class.java)),
                totalCost = Money.of(r.get("total_cost", BigDecimal::class.java)),
                balanceAfterBase = r.get("balance_after_base", BigDecimal::class.java).stripTrailingZeros().toPlainString(),
                referenceType = r.get("reference_type", String::class.java),
                referenceNo = r.get("reference_no", String::class.java),
                notes = r.get("notes", String::class.java),
            )
        }
        return PageResult(items, safePage, safeSize, total, "occurredAt:desc")
    }

    fun getValuationSummary(principal: AuthPrincipal, warehouseId: String?): InventoryValuationSummaryDto {
        val batches = listStockBatches(principal, warehouseId, null)
        var onHand = BigDecimal.ZERO
        var reserved = BigDecimal.ZERO
        var avail = BigDecimal.ZERO
        var valuation = Money.ZERO
        val nearExpiryDays = tx.dsl().fetchOne(
            "SELECT config_value FROM system_configs WHERE config_key = 'alert_near_expiry_days'",
        )?.get("config_value", String::class.java)?.toLongOrNull()?.coerceAtLeast(1L) ?: 30L
        val nearCutoff = LocalDate.now().plusDays(nearExpiryDays)
        var nearExp = 0

        val availByProduct = mutableMapOf<String, BigDecimal>()
        for (b in batches) {
            val bOnHand = BigDecimal(b.onHandQty)
            val bAvail = BigDecimal(b.availableQty)
            onHand = onHand.add(bOnHand)
            reserved = reserved.add(BigDecimal(b.reservedQty))
            avail = avail.add(bAvail)
            valuation += b.valuationAmount
            availByProduct[b.productId] = (availByProduct[b.productId] ?: BigDecimal.ZERO).add(bAvail)
            if (b.expiredDate != null && bOnHand > BigDecimal.ZERO && !LocalDate.parse(b.expiredDate).isAfter(nearCutoff)) {
                nearExp++
            }
        }

        val lowStockCount = tx.dsl().fetch(
            "SELECT id, min_stock_qty FROM products WHERE deleted_at IS NULL AND is_active = TRUE AND min_stock_qty > 0",
        ).count { r ->
            val pid = r.get("id", UUID::class.java).toString()
            val minQty = r.get("min_stock_qty", BigDecimal::class.java)
            (availByProduct[pid] ?: BigDecimal.ZERO) < minQty
        }

        return InventoryValuationSummaryDto(
            totalOnHandBaseQty = onHand.stripTrailingZeros().toPlainString(),
            totalReservedBaseQty = reserved.stripTrailingZeros().toPlainString(),
            totalAvailableBaseQty = avail.stripTrailingZeros().toPlainString(),
            totalValuationAmount = valuation,
            nearExpiryBatchCount = nearExp,
            lowStockProductCount = lowStockCount,
        )
    }

    fun createStockTransfer(req: CreateStockTransferRequest, ctx: RequestContext): StockTransferDto {
        val principal = requireNotNull(ctx.principal)
        val srcWh = parseUuid(req.sourceWarehouseId, "sourceWarehouseId")
        val dstWh = parseUuid(req.destinationWarehouseId, "destinationWarehouseId")
        if (srcWh == dstWh) throw ValidationException("Gudang asal dan gudang tujuan harus berbeda.")
        if (req.items.isEmpty()) throw ValidationException("Minimal satu item transfer wajib diisi.")

        val srcBranchId = ensureWarehouseAccess(principal, srcWh)
        ensureWarehouseExists(dstWh)
        val transferDate = parseDate(req.transferDate, "transferDate")

        return tx.inTransaction {
            val branch = branchRepo.findById(srcBranchId)!!
            val periodYm = transferDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(srcBranchId, "TRF", periodYm)
            val trfNo = "TRF/${branch.code}/$periodYm/%06d".format(seq)
            val trfId = UUID.randomUUID()
            var totalCost = BigDecimal.ZERO

            for (item in req.items) {
                val prodId = parseUuid(item.productId, "items.productId")
                val uomId = parseUuid(item.uomId, "items.uomId")
                val qty = parsePositiveDecimal(item.qty, "items.qty")
                val product = catalogRepo.findProductById(prodId) ?: throw NotFoundException("Produk tidak ditemukan.")
                val uom = product.uoms.find { it.uomId == uomId } ?: throw ValidationException("Satuan tidak terdaftar pada produk.")
                val qtyBase = UomConverter.toBaseQty(qty, uom.baseMultiplier)

                val slices = deductAvailable(
                    warehouseId = srcWh,
                    productId = prodId,
                    qtyBase = qtyBase,
                    strategy = req.strategy,
                    movementType = InventoryMovementType.TRANSFER_OUT,
                    referenceType = "STOCK_TRANSFER",
                    referenceId = trfId,
                    referenceNo = trfNo,
                    notes = req.notes,
                    actorId = principal.userId,
                )
                for (s in slices) {
                    totalCost = totalCost.add(s.totalCost)
                    receiveIntoBatch(
                        warehouseId = dstWh,
                        productId = prodId,
                        batchNo = s.batchNo,
                        expiredDate = s.expiredDate,
                        qtyBase = s.qtyBase,
                        unitCostBase = s.unitCostBase,
                        movementType = InventoryMovementType.TRANSFER_IN,
                        referenceType = "STOCK_TRANSFER",
                        referenceId = trfId,
                        referenceNo = trfNo,
                        notes = req.notes,
                        actorId = principal.userId,
                    )
                }
            }

            tx.dsl().execute(
                """
                INSERT INTO stock_transfers (id, transfer_no, source_warehouse_id, destination_warehouse_id, transfer_date, status, total_cost, notes, created_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                """.trimIndent(),
                trfId, trfNo, srcWh, dstWh, transferDate, DocumentStatus.POSTED.name,
                totalCost.setScale(4, RoundingMode.HALF_UP), req.notes, principal.userId,
            )

            val dto = StockTransferDto(
                id = trfId.toString(),
                transferNo = trfNo,
                sourceWarehouseId = srcWh.toString(),
                destinationWarehouseId = dstWh.toString(),
                transferDate = transferDate.toString(),
                status = DocumentStatus.POSTED,
                totalCost = Money.of(totalCost),
                notes = req.notes,
            )
            appendAudit(ctx, "INVENTORY_TRANSFER", "POST", trfId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun createStockAdjustment(req: CreateStockAdjustmentRequest, ctx: RequestContext): StockAdjustmentDto {
        val principal = requireNotNull(ctx.principal)
        val whId = parseUuid(req.warehouseId, "warehouseId")
        val branchId = ensureWarehouseAccess(principal, whId)
        val adjDate = parseDate(req.adjustmentDate, "adjustmentDate")
        val kind = req.adjustmentKind.trim().uppercase()
        if (kind !in setOf("OPNAME", "ADJUSTMENT")) throw ValidationException("adjustmentKind harus OPNAME atau ADJUSTMENT.")
        if (req.items.isEmpty()) throw ValidationException("Minimal satu item penyesuaian wajib diisi.")

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId)!!
            val periodYm = adjDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "ADJ", periodYm)
            val adjNo = "ADJ/${branch.code}/$periodYm/%06d".format(seq)
            val adjId = UUID.randomUUID()
            var totalInCost = BigDecimal.ZERO
            var totalOutCost = BigDecimal.ZERO

            for (item in req.items) {
                val prodId = parseUuid(item.productId, "items.productId")
                val uomId = parseUuid(item.uomId, "items.uomId")
                val delta = runCatching { BigDecimal(item.qtyDelta.trim()) }.getOrElse {
                    throw ValidationException("qtyDelta tidak valid.")
                }
                if (delta.compareTo(BigDecimal.ZERO) == 0) continue

                val product = catalogRepo.findProductById(prodId) ?: throw NotFoundException("Produk tidak ditemukan.")
                val uom = product.uoms.find { it.uomId == uomId } ?: throw ValidationException("Satuan tidak terdaftar pada produk.")
                val absBase = UomConverter.toBaseQty(delta.abs(), uom.baseMultiplier)

                if (delta > BigDecimal.ZERO) {
                    val costBase = if (item.unitCost.isPositive) {
                        item.unitCost.normalized.divide(uom.baseMultiplier, 4, RoundingMode.HALF_UP)
                    } else {
                        product.defaultBuyPrice
                    }
                    receiveIntoBatch(
                        warehouseId = whId,
                        productId = prodId,
                        batchNo = item.batchNo,
                        expiredDate = item.expiredDate?.takeIf { it.isNotBlank() }?.let { parseDate(it, "expiredDate") },
                        qtyBase = absBase,
                        unitCostBase = costBase,
                        movementType = InventoryMovementType.ADJUSTMENT_IN,
                        referenceType = "STOCK_ADJUSTMENT",
                        referenceId = adjId,
                        referenceNo = adjNo,
                        notes = req.notes ?: kind,
                        actorId = principal.userId,
                    )
                    totalInCost = totalInCost.add(absBase.multiply(costBase).setScale(4, RoundingMode.HALF_UP))
                } else {
                    val outCost = deductFromSpecificBatch(
                        warehouseId = whId,
                        productId = prodId,
                        batchNo = item.batchNo,
                        qtyBase = absBase,
                        movementType = InventoryMovementType.ADJUSTMENT_OUT,
                        referenceType = "STOCK_ADJUSTMENT",
                        referenceId = adjId,
                        referenceNo = adjNo,
                        notes = req.notes ?: kind,
                        actorId = principal.userId,
                    )
                    totalOutCost = totalOutCost.add(outCost)
                }
            }

            tx.dsl().execute(
                """
                INSERT INTO stock_adjustments (id, adjustment_no, warehouse_id, adjustment_date, adjustment_kind, status, notes, created_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                """.trimIndent(),
                adjId, adjNo, whId, adjDate, kind, DocumentStatus.POSTED.name, req.notes, principal.userId,
            )

            accountingService.postStockAdjustmentJournal(
                branchId = branchId,
                adjustmentDate = adjDate,
                adjId = adjId,
                adjNo = adjNo,
                totalInCost = Money.of(totalInCost),
                totalOutCost = Money.of(totalOutCost),
                ctx = ctx,
            )

            val dto = StockAdjustmentDto(
                id = adjId.toString(),
                adjustmentNo = adjNo,
                warehouseId = whId.toString(),
                adjustmentDate = adjDate.toString(),
                adjustmentKind = kind,
                status = DocumentStatus.POSTED,
                notes = req.notes,
            )
            appendAudit(ctx, "INVENTORY_ADJUSTMENT", "POST", adjId.toString(), json.encodeToString(dto))
            dto
        }
    }

    internal fun ensureWarehouseAccess(principal: AuthPrincipal, warehouseId: UUID): UUID {
        val branchId = ensureWarehouseExists(warehouseId)
        if (!principal.canAccessBranch(branchId)) {
            throw BranchAccessDeniedException("Tidak memiliki akses ke gudang pada cabang tersebut.")
        }
        return branchId
    }

    private fun ensureWarehouseExists(warehouseId: UUID): UUID =
        tx.dsl().fetchOne("SELECT branch_id FROM warehouses WHERE id = ? AND deleted_at IS NULL", warehouseId)
            ?.get("branch_id", UUID::class.java)
            ?: throw NotFoundException("Gudang tidak ditemukan.")

    private fun appendLedger(
        warehouseId: UUID,
        productId: UUID,
        batchId: UUID?,
        batchNo: String?,
        movementType: InventoryMovementType,
        qtyDeltaBase: BigDecimal,
        reservedDeltaBase: BigDecimal,
        unitCost: BigDecimal,
        totalCost: BigDecimal,
        balanceAfterBase: BigDecimal,
        referenceType: String,
        referenceId: UUID,
        referenceNo: String,
        notes: String?,
        actorId: UUID,
    ) {
        tx.dsl().execute(
            """
            INSERT INTO inventory_ledger (
                id, occurred_at, warehouse_id, product_id, batch_id, batch_no, movement_type,
                qty_delta_base, reserved_delta_base, unit_cost, total_cost, balance_after_base,
                reference_type, reference_id, reference_no, notes, created_by
            ) VALUES (?, NOW(), ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            """.trimIndent(),
            UUID.randomUUID(),
            warehouseId,
            productId,
            batchId,
            batchNo,
            movementType.name,
            qtyDeltaBase.setScale(6, RoundingMode.HALF_UP),
            reservedDeltaBase.setScale(6, RoundingMode.HALF_UP),
            unitCost.setScale(4, RoundingMode.HALF_UP),
            totalCost.setScale(4, RoundingMode.HALF_UP),
            balanceAfterBase.setScale(6, RoundingMode.HALF_UP),
            referenceType,
            referenceId,
            referenceNo,
            notes,
            actorId,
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
