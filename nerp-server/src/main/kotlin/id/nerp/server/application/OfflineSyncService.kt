package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.ConflictResolutionAction
import id.nerp.shared.dto.CreateSalesVisitLogRequest
import id.nerp.shared.dto.OfflineSalesOrderPayload
import id.nerp.shared.dto.OfflineSyncEventDto
import id.nerp.shared.dto.OfflineSyncPushBatchRequest
import id.nerp.shared.dto.OfflineSyncPushItemRequest
import id.nerp.shared.dto.OfflineSyncPushResultDto
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ResolveSyncConflictRequest
import id.nerp.shared.dto.ResolvePriceRequest
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SyncEntityType
import id.nerp.shared.dto.SyncEventStatus
import kotlinx.serialization.Serializable
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.math.RoundingMode
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

/**
 * ADR-003 — Controlled Offline Synchronization & Conflict Resolution Engine (Mandatory Test #15).
 *
 * Kebijakan konflik berbasis jenis entitas (bukan naive last-write-wins):
 * 1. Posting faktur/stok/jurnal/pembayaran DILARANG offline -> langsung `REJECTED_FORBIDDEN`.
 * 2. Idempotency-Key mencegah transaksi ganda akibat retry jaringan -> `DUPLICATE_IDEMPOTENT`.
 * 3. Draft Sales Order / Taking Order offline divalidasi ulang terhadap:
 *    - Harga otoritatif server terbaru (bila harga berubah -> `CONFLICT_REVIEW`, tidak pernah ditimpa diam-diam)
 *    - Ketersediaan stok gudang (`available_qty`) (bila stok kurang -> `CONFLICT_REVIEW`, nol stok negatif)
 *    - Status blokir kredit pelanggan (bila terblokir -> `CONFLICT_REVIEW`)
 * 4. Konflik hanya diselesaikan melalui keputusan pengguna eksplisit (`ACCEPT_SERVER_PRICE`, `ACCEPT_AVAILABLE_QTY`, `DISCARD_LOCAL`).
 */
class OfflineSyncService(
    private val tx: JooqTransactionManager,
    private val catalogRepo: MasterCatalogRepository,
    private val partnerRepo: MasterPartnerOrgRepository,
    private val catalogService: MasterCatalogService,
    private val salesService: SalesService,
    private val dashboardKpiService: DashboardKpiService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true; ignoreUnknownKeys = true }

    @Serializable
    private data class ServerConflictSnapshot(
        val detectedAtUtc: String,
        val priceMismatches: Map<String, String> = emptyMap(),
        val availableStockByProduct: Map<String, String> = emptyMap(),
        val customerCreditBlocked: Boolean = false,
    )

    companion object {
        private val FORBIDDEN_OFFLINE_ENTITIES = setOf(
            SyncEntityType.SALES_INVOICE,
            SyncEntityType.STOCK_ADJUSTMENT,
            SyncEntityType.JOURNAL_ENTRY,
            SyncEntityType.PAYMENT,
        )
    }

    fun listSyncEvents(
        principal: AuthPrincipal,
        branchIdStr: String?,
        statusStr: String? = null,
    ): List<OfflineSyncEventDto> {
        val conditions = mutableListOf("1=1")
        val params = mutableListOf<Any>()

        if (!branchIdStr.isNullOrBlank()) {
            val bid = parseUuid(branchIdStr, "branchId")
            if (!principal.canAccessBranch(bid)) throw BranchAccessDeniedException()
            conditions += "branch_id = ?"
            params += bid
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val ph = principal.branchIds.joinToString(",") { "?" }
            conditions += "branch_id IN ($ph)"
            params.addAll(principal.branchIds)
        }

        statusStr?.takeIf { it.isNotBlank() }?.let {
            conditions += "status = ?"
            params += it.uppercase()
        }

        return tx.dsl().fetch(
            """
            SELECT id, client_event_id, idempotency_key, device_id, branch_id, entity_type,
                   payload_json::text AS payload_text, status, conflict_reason,
                   server_snapshot_json::text AS snapshot_text,
                   resulting_document_id, resulting_document_no,
                   resolution_action, resolved_at, created_at
            FROM offline_sync_events
            WHERE ${conditions.joinToString(" AND ")}
            ORDER BY created_at DESC
            LIMIT 200
            """.trimIndent(),
            *params.toTypedArray(),
        ).map { mapSyncEvent(it) }
    }

    fun pushBatch(req: OfflineSyncPushBatchRequest, ctx: RequestContext): OfflineSyncPushResultDto {
        val principal = requireNotNull(ctx.principal)
        val deviceId = req.deviceId.trim()
        if (deviceId.length < 3) throw ValidationException("deviceId wajib diisi (minimal 3 karakter).")
        if (req.items.isEmpty()) throw ValidationException("Batch sinkronisasi tidak boleh kosong.")

        val results = mutableListOf<OfflineSyncEventDto>()
        var syncedCount = 0
        var conflictCount = 0
        var rejectedCount = 0
        var duplicateCount = 0

        for (item in req.items) {
            val branchId = parseUuid(item.branchId, "branchId")
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            // 1. Strict Idempotency Check (replay returns existing without duplicate creation!)
            val existing = findByIdempotencyKey(item.idempotencyKey.trim())
            if (existing != null) {
                duplicateCount++
                results += existing.copy(status = SyncEventStatus.DUPLICATE_IDEMPOTENT)
                continue
            }

            // 2. Policy Check: Forbidden Posting Types (ADR-003)
            if (item.entityType in FORBIDDEN_OFFLINE_ENTITIES) {
                val ev = persistSyncEvent(
                    clientEventId = parseUuid(item.clientEventId, "clientEventId"),
                    idempotencyKey = item.idempotencyKey.trim(),
                    deviceId = deviceId,
                    branchId = branchId,
                    entityType = item.entityType,
                    payloadJson = item.payloadJson,
                    status = SyncEventStatus.REJECTED_FORBIDDEN,
                    conflictReason = "ADR-003: Transaksi '${item.entityType}' wajib validasi ACID real-time server dan dilarang diproses offline.",
                    serverSnapshotJson = null,
                    docId = null,
                    docNo = null,
                    ctx = ctx,
                )
                rejectedCount++
                results += ev
                continue
            }

            // 3. Process allowed offline entity types
            when (item.entityType) {
                SyncEntityType.OFFLINE_SALES_ORDER,
                SyncEntityType.OFFLINE_TAKING_ORDER,
                -> {
                    val ev = processOfflineSalesOrder(deviceId, branchId, item, ctx)
                    when (ev.status) {
                        SyncEventStatus.SYNCED -> syncedCount++
                        SyncEventStatus.CONFLICT_REVIEW -> conflictCount++
                        else -> rejectedCount++
                    }
                    results += ev
                }

                SyncEntityType.OFFLINE_SALES_VISIT -> {
                    val visitReq = runCatching {
                        json.decodeFromString<CreateSalesVisitLogRequest>(item.payloadJson)
                    }.getOrElse { throw ValidationException("Payload OFFLINE_SALES_VISIT tidak valid: ${it.message}") }
                    val visitDto = dashboardKpiService.createSalesVisitLog(visitReq, ctx)
                    val ev = persistSyncEvent(
                        clientEventId = parseUuid(item.clientEventId, "clientEventId"),
                        idempotencyKey = item.idempotencyKey.trim(),
                        deviceId = deviceId,
                        branchId = branchId,
                        entityType = item.entityType,
                        payloadJson = item.payloadJson,
                        status = SyncEventStatus.SYNCED,
                        conflictReason = null,
                        serverSnapshotJson = null,
                        docId = UUID.fromString(visitDto.id),
                        docNo = "VISIT-${visitDto.visitDate}",
                        ctx = ctx,
                    )
                    syncedCount++
                    results += ev
                }

                else -> {
                    rejectedCount++
                }
            }
        }

        return OfflineSyncPushResultDto(
            deviceId = deviceId,
            processedCount = req.items.size,
            syncedCount = syncedCount,
            conflictCount = conflictCount,
            rejectedCount = rejectedCount,
            duplicateCount = duplicateCount,
            events = results,
        )
    }

    fun resolveConflict(
        eventIdStr: String,
        req: ResolveSyncConflictRequest,
        ctx: RequestContext,
    ): OfflineSyncEventDto {
        val principal = requireNotNull(ctx.principal)
        val eventId = parseUuid(eventIdStr, "eventId")
        val row = tx.dsl().fetchOne(
            """
            SELECT id, client_event_id, idempotency_key, device_id, branch_id, entity_type,
                   payload_json::text AS payload_text, status, conflict_reason,
                   server_snapshot_json::text AS snapshot_text,
                   resulting_document_id, resulting_document_no,
                   resolution_action, resolved_at, created_at
            FROM offline_sync_events WHERE id = ?
            """.trimIndent(),
            eventId,
        ) ?: throw NotFoundException("Event sinkronisasi tidak ditemukan.")

        val branchId = row.get("branch_id", UUID::class.java)
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        val curStatus = SyncEventStatus.valueOf(row.get("status", String::class.java))
        if (curStatus != SyncEventStatus.CONFLICT_REVIEW) {
            throw ConflictException(
                ErrorCode.WORKFLOW_INVALID_TRANSITION,
                "Event sinkronisasi berstatus $curStatus bukan CONFLICT_REVIEW.",
            )
        }

        val payloadText = row.get("payload_text", String::class.java)

        if (req.action == ConflictResolutionAction.DISCARD_LOCAL) {
            return tx.inTransaction {
                tx.dsl().execute(
                    """
                    UPDATE offline_sync_events
                    SET status = 'RESOLVED_DISCARDED', resolution_action = ?, resolved_by = ?, resolved_at = NOW()
                    WHERE id = ?
                    """.trimIndent(),
                    req.action.name, principal.userId, eventId,
                )
                val updated = loadEventById(eventId)
                appendAudit(ctx, "OFFLINE_SYNC", "DISCARD_LOCAL", eventId.toString(), json.encodeToString(updated))
                updated
            }
        }

        val offlinePayload = json.decodeFromString<OfflineSalesOrderPayload>(payloadText)
        val baseOrderReq = offlinePayload.orderRequest

        val resolvedReq = when (req.action) {
            ConflictResolutionAction.ACCEPT_SERVER_PRICE -> {
                // Drop stale offline unit price overrides so SalesService resolves current authoritative server prices
                baseOrderReq.copy(
                    items = baseOrderReq.items.map { it.copy(unitPriceOverride = null) },
                    notes = listOfNotNull(baseOrderReq.notes, "[Resolved Offline Conflict: ACCEPT_SERVER_PRICE] ${req.notes ?: ""}")
                        .joinToString(" | "),
                )
            }

            ConflictResolutionAction.ACCEPT_AVAILABLE_QTY -> {
                val whId = parseUuid(baseOrderReq.warehouseId, "warehouseId")
                val adjustedItems = baseOrderReq.items.mapNotNull { line ->
                    val prodId = parseUuid(line.productId, "productId")
                    val uomId = parseUuid(line.uomId, "uomId")
                    val availBase = getAvailableStockBase(whId, prodId)
                    val mult = getUomMultiplier(prodId, uomId)
                    val availInUom = availBase.divide(mult, 4, RoundingMode.DOWN)
                    val requested = BigDecimal(line.qty)
                    val finalQty = requested.min(availInUom)
                    if (finalQty > BigDecimal.ZERO) {
                        line.copy(qty = finalQty.stripTrailingZeros().toPlainString(), unitPriceOverride = null)
                    } else {
                        null
                    }
                }
                if (adjustedItems.isEmpty()) {
                    throw ConflictException(
                        ErrorCode.INSUFFICIENT_STOCK,
                        "Stok tersedia saat ini 0; gunakan DISCARD_LOCAL untuk membatalkan draft offline.",
                    )
                }
                baseOrderReq.copy(
                    items = adjustedItems,
                    notes = listOfNotNull(baseOrderReq.notes, "[Resolved Offline Conflict: ACCEPT_AVAILABLE_QTY] ${req.notes ?: ""}")
                        .joinToString(" | "),
                )
            }

            ConflictResolutionAction.DISCARD_LOCAL -> error("Unreachable")
        }

        val createdOrder = salesService.createSalesOrder(resolvedReq, ctx)
        return tx.inTransaction {
            tx.dsl().execute(
                """
                UPDATE offline_sync_events
                SET status = 'SYNCED',
                    resulting_document_id = ?,
                    resulting_document_no = ?,
                    resolution_action = ?,
                    resolved_by = ?,
                    resolved_at = NOW()
                WHERE id = ?
                """.trimIndent(),
                UUID.fromString(createdOrder.id),
                createdOrder.soNo,
                req.action.name,
                principal.userId,
                eventId,
            )
            val updated = loadEventById(eventId)
            appendAudit(ctx, "OFFLINE_SYNC", "RESOLVE_${req.action.name}", eventId.toString(), json.encodeToString(updated))
            updated
        }
    }

    // =========================================================================
    // Conflict Detection Logic for Offline Sales / Taking Orders
    // =========================================================================

    private fun processOfflineSalesOrder(
        deviceId: String,
        branchId: UUID,
        item: OfflineSyncPushItemRequest,
        ctx: RequestContext,
    ): OfflineSyncEventDto {
        val clientEventId = parseUuid(item.clientEventId, "clientEventId")
        val payload = runCatching {
            json.decodeFromString<OfflineSalesOrderPayload>(item.payloadJson)
        }.getOrElse { throw ValidationException("Payload OFFLINE_SALES_ORDER tidak valid: ${it.message}") }

        val orderReq = payload.orderRequest
        val whId = parseUuid(orderReq.warehouseId, "warehouseId")
        val customerId = parseUuid(orderReq.customerId, "customerId")

        val customer = partnerRepo.findCustomerById(customerId)
            ?: throw NotFoundException("Pelanggan pada draft offline tidak ditemukan.")

        val conflicts = mutableListOf<String>()
        val priceMismatches = mutableMapOf<String, String>()
        val availableStockMap = mutableMapOf<String, String>()

        // Check 1: Customer Credit Blocked
        if (customer.isCreditBlocked) {
            conflicts += "CUSTOMER_CREDIT_BLOCKED: Pelanggan '${customer.name}' saat ini berstatus blokir kredit."
        }

        // Check 2: Authoritative Server Price vs Client Captured Price (zero silent overwrite!)
        for (line in orderReq.items) {
            val prodId = parseUuid(line.productId, "productId")
            val uomId = parseUuid(line.uomId, "uomId")
            val reqQty = BigDecimal(line.qty)

            val resolvedPrice = catalogService.resolvePrice(
                ResolvePriceRequest(
                    productId = line.productId,
                    uomId = line.uomId,
                    branchId = orderReq.branchId,
                    customerGroupId = customer.customerGroupId.toString(),
                    priceType = PriceType.SELL,
                    qty = line.qty,
                    date = orderReq.orderDate,
                ),
            )
            val capturedPrice = payload.clientCapturedUnitPrices[line.productId] ?: line.unitPriceOverride
            if (capturedPrice != null && capturedPrice.normalized.compareTo(resolvedPrice.resolvedPrice.normalized) != 0) {
                conflicts += "PRICE_CHANGED: Produk ${line.productId} harga offline=${capturedPrice.normalized.toPlainString()} berbeda dengan harga server=${resolvedPrice.resolvedPrice.normalized.toPlainString()}."
                priceMismatches[line.productId] = resolvedPrice.resolvedPrice.normalized.toPlainString()
            }

            // Check 3: Real-time Warehouse Stock Availability (never silently allow negative stock!)
            val mult = getUomMultiplier(prodId, uomId)
            val neededBase = reqQty.multiply(mult)
            val availBase = getAvailableStockBase(whId, prodId)
            availableStockMap[line.productId] = availBase.stripTrailingZeros().toPlainString()
            if (availBase < neededBase) {
                conflicts += "INSUFFICIENT_STOCK: Produk ${line.productId} butuh ${neededBase.stripTrailingZeros().toPlainString()} base unit, tersedia ${availBase.stripTrailingZeros().toPlainString()}."
            }
        }

        // If ANY conflict detected -> record as CONFLICT_REVIEW (NEVER silently overwrite!)
        if (conflicts.isNotEmpty()) {
            val snapshot = ServerConflictSnapshot(
                detectedAtUtc = OffsetDateTime.now(ZoneOffset.UTC).toString(),
                priceMismatches = priceMismatches,
                availableStockByProduct = availableStockMap,
                customerCreditBlocked = customer.isCreditBlocked,
            )
            return persistSyncEvent(
                clientEventId = clientEventId,
                idempotencyKey = item.idempotencyKey.trim(),
                deviceId = deviceId,
                branchId = branchId,
                entityType = item.entityType,
                payloadJson = item.payloadJson,
                status = SyncEventStatus.CONFLICT_REVIEW,
                conflictReason = conflicts.joinToString(" ; "),
                serverSnapshotJson = json.encodeToString(snapshot),
                docId = null,
                docNo = null,
                ctx = ctx,
            )
        }

        // All checks passed -> create real SalesOrder through authoritative SalesService
        val cleanOrderReq = orderReq.copy(
            items = orderReq.items.map { it.copy(unitPriceOverride = null) },
        )
        val createdOrder = salesService.createSalesOrder(cleanOrderReq, ctx)

        return persistSyncEvent(
            clientEventId = clientEventId,
            idempotencyKey = item.idempotencyKey.trim(),
            deviceId = deviceId,
            branchId = branchId,
            entityType = item.entityType,
            payloadJson = item.payloadJson,
            status = SyncEventStatus.SYNCED,
            conflictReason = null,
            serverSnapshotJson = null,
            docId = UUID.fromString(createdOrder.id),
            docNo = createdOrder.soNo,
            ctx = ctx,
        )
    }

    private fun getAvailableStockBase(warehouseId: UUID, productId: UUID): BigDecimal =
        tx.dsl().fetchOne(
            """
            SELECT COALESCE(SUM(available_qty), 0) AS avail
            FROM stock_batches
            WHERE warehouse_id = ? AND product_id = ?
            """.trimIndent(),
            warehouseId, productId,
        )?.get("avail", BigDecimal::class.java) ?: BigDecimal.ZERO

    private fun getUomMultiplier(productId: UUID, uomId: UUID): BigDecimal =
        tx.dsl().fetchOne(
            "SELECT base_multiplier FROM product_uoms WHERE product_id = ? AND uom_id = ?",
            productId, uomId,
        )?.get("base_multiplier", BigDecimal::class.java) ?: BigDecimal.ONE

    private fun findByIdempotencyKey(key: String): OfflineSyncEventDto? = tx.dsl().fetchOne(
        """
        SELECT id, client_event_id, idempotency_key, device_id, branch_id, entity_type,
               payload_json::text AS payload_text, status, conflict_reason,
               server_snapshot_json::text AS snapshot_text,
               resulting_document_id, resulting_document_no,
               resolution_action, resolved_at, created_at
        FROM offline_sync_events WHERE idempotency_key = ?
        """.trimIndent(),
        key,
    )?.let { mapSyncEvent(it) }

    private fun loadEventById(id: UUID): OfflineSyncEventDto = tx.dsl().fetchOne(
        """
        SELECT id, client_event_id, idempotency_key, device_id, branch_id, entity_type,
               payload_json::text AS payload_text, status, conflict_reason,
               server_snapshot_json::text AS snapshot_text,
               resulting_document_id, resulting_document_no,
               resolution_action, resolved_at, created_at
        FROM offline_sync_events WHERE id = ?
        """.trimIndent(),
        id,
    )!!.let { mapSyncEvent(it) }

    private fun persistSyncEvent(
        clientEventId: UUID,
        idempotencyKey: String,
        deviceId: String,
        branchId: UUID,
        entityType: SyncEntityType,
        payloadJson: String,
        status: SyncEventStatus,
        conflictReason: String?,
        serverSnapshotJson: String?,
        docId: UUID?,
        docNo: String?,
        ctx: RequestContext,
    ): OfflineSyncEventDto = tx.inTransaction {
        val id = UUID.randomUUID()
        val safePayload = if (payloadJson.trim().startsWith("{") || payloadJson.trim().startsWith("[")) payloadJson else "{}"
        tx.dsl().execute(
            """
            INSERT INTO offline_sync_events (
                id, client_event_id, idempotency_key, device_id, branch_id, entity_type,
                payload_json, status, conflict_reason, server_snapshot_json,
                resulting_document_id, resulting_document_no, created_at, created_by
            ) VALUES (?, ?, ?, ?, ?, ?, ?::jsonb, ?, ?, ?::jsonb, ?, ?, NOW(), ?)
            """.trimIndent(),
            id, clientEventId, idempotencyKey, deviceId, branchId, entityType.name,
            safePayload, status.name, conflictReason, serverSnapshotJson,
            docId, docNo, ctx.principal?.userId,
        )
        val dto = loadEventById(id)
        appendAudit(ctx, "OFFLINE_SYNC", status.name, id.toString(), json.encodeToString(dto))
        dto
    }

    private fun mapSyncEvent(r: org.jooq.Record): OfflineSyncEventDto = OfflineSyncEventDto(
        id = r.get("id", UUID::class.java).toString(),
        clientEventId = r.get("client_event_id", UUID::class.java).toString(),
        idempotencyKey = r.get("idempotency_key", String::class.java),
        deviceId = r.get("device_id", String::class.java),
        branchId = r.get("branch_id", UUID::class.java).toString(),
        entityType = SyncEntityType.valueOf(r.get("entity_type", String::class.java)),
        status = SyncEventStatus.valueOf(r.get("status", String::class.java)),
        conflictReason = r.get("conflict_reason", String::class.java),
        serverSnapshotJson = r.get("snapshot_text", String::class.java),
        payloadJson = r.get("payload_text", String::class.java) ?: "{}",
        resultingDocumentId = r.get("resulting_document_id", UUID::class.java)?.toString(),
        resultingDocumentNo = r.get("resulting_document_no", String::class.java),
        resolutionAction = r.get("resolution_action", String::class.java),
        resolvedAt = r.get("resolved_at", OffsetDateTime::class.java)?.toString(),
        createdAt = r.get("created_at", OffsetDateTime::class.java).toString(),
    )

    private fun parseUuid(v: String, field: String): UUID =
        runCatching { UUID.fromString(v.trim()) }.getOrElse { throw ValidationException("$field tidak valid.") }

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
