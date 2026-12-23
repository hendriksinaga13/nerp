package id.nerp.sfa.sync

import id.nerp.sfa.data.local.CachedCustomerEntity
import id.nerp.sfa.data.local.CachedPriceListEntity
import id.nerp.sfa.data.local.CachedProductEntity
import id.nerp.sfa.data.local.CachedSyncPolicyEntity
import id.nerp.sfa.data.local.OutboxEventEntity
import id.nerp.sfa.data.local.SecureSessionStore
import id.nerp.sfa.data.local.SfaDao
import id.nerp.sfa.data.local.SfaSessionSnapshot
import id.nerp.sfa.data.remote.IncomingSyncEventInputDto
import id.nerp.sfa.data.remote.LoginRequest
import id.nerp.sfa.data.remote.NerpApiClientFactory
import id.nerp.sfa.data.remote.SubmitSyncBatchRequest
import id.nerp.sfa.domain.AllowedOfflineCommands
import id.nerp.sfa.domain.DraftOrderLinePayload
import id.nerp.sfa.domain.DraftSalesOrderPayload
import id.nerp.sfa.domain.FieldCollectionPayload
import id.nerp.sfa.domain.OutboxSyncStatus
import id.nerp.sfa.domain.OutletRegistrationPayload
import id.nerp.sfa.domain.ProofOfDeliveryPayload
import id.nerp.sfa.domain.SfaDomainPolicy
import id.nerp.sfa.domain.VisitCheckInPayload
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.withContext
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.JsonUnquotedLiteral
import kotlinx.serialization.json.jsonPrimitive
import java.math.BigDecimal
import java.time.Instant
import java.util.UUID

sealed class SyncBatchOutcome {
    data class Success(
        val applied: Int,
        val duplicates: Int,
        val conflicts: Int,
        val rejected: Int,
        val message: String
    ) : SyncBatchOutcome()

    data class SessionRevoked(val message: String) : SyncBatchOutcome()
    data class Failure(val message: String) : SyncBatchOutcome()
}

class SfaRepository(
    private val dao: SfaDao,
    private val sessionStore: SecureSessionStore
) {
    private val json = NerpApiClientFactory.json

    fun observeCustomers(): Flow<List<CachedCustomerEntity>> = dao.observeCustomers()
    fun observeProducts(): Flow<List<CachedProductEntity>> = dao.observeProducts()
    fun observePriceLists(): Flow<List<CachedPriceListEntity>> = dao.observePriceLists()
    fun observePolicy(): Flow<CachedSyncPolicyEntity?> = dao.observePolicy()
    fun observeOutbox(): Flow<List<OutboxEventEntity>> = dao.observeAllOutboxEvents()
    fun loadSession(): SfaSessionSnapshot = sessionStore.load()

    fun logout() {
        sessionStore.clearAuthTokens()
    }

    suspend fun loginAndHydrateCatalog(
        serverUrl: String,
        tenantCode: String,
        username: String,
        password: String,
        deviceName: String
    ): Result<String> = withContext(Dispatchers.IO) {
        try {
            val deviceKey = sessionStore.getOrCreateDeviceKey()
            val api = NerpApiClientFactory.create(serverUrl) { null }
            val resp = api.login(
                LoginRequest(
                    tenantCode = tenantCode.trim().uppercase(),
                    username = username.trim(),
                    password = password,
                    deviceKey = deviceKey,
                    deviceName = deviceName.trim().ifBlank { "Android SFA" }
                )
            )

            if (!resp.isSuccessful || resp.body() == null) {
                return@withContext Result.failure(IllegalStateException("Login gagal (HTTP ${resp.code()}). Periksa Server URL, Tenant, atau kredensial."))
            }

            val auth = resp.body()!!
            sessionStore.saveLoginSession(
                serverUrl = serverUrl,
                tenantCode = tenantCode,
                username = username,
                deviceName = deviceName,
                deviceId = auth.deviceId,
                accessToken = auth.accessToken,
                refreshToken = auth.refreshToken
            )

            val catalogRes = refreshCatalogAndPolicy()
            if (catalogRes.isFailure) {
                Result.success("Login berhasil, namun unduh katalog tertunda: ${catalogRes.exceptionOrNull()?.message}")
            } else {
                Result.success("Login berhasil & katalog offline siap digunakan.")
            }
        } catch (ex: Exception) {
            Result.failure(IllegalStateException("Tidak dapat terhubung ke server: ${ex.message}", ex))
        }
    }

    suspend fun refreshCatalogAndPolicy(): Result<String> = withContext(Dispatchers.IO) {
        val session = sessionStore.load()
        if (!session.isAuthenticated) {
            return@withContext Result.failure(IllegalStateException("Sesi belum login."))
        }

        try {
            val api = NerpApiClientFactory.create(session.serverUrl) { session.accessToken }
            val nowIso = Instant.now().toString()

            val policyResp = api.getSyncPolicy()
            if (policyResp.code() == 401) {
                sessionStore.clearAuthTokens()
                return@withContext Result.failure(IllegalStateException("Sesi perangkat dicabut oleh admin (401). Silakan login ulang."))
            }
            if (policyResp.isSuccessful && policyResp.body() != null) {
                val p = policyResp.body()!!
                dao.savePolicy(
                    CachedSyncPolicyEntity(
                        id = 1,
                        maxOfflineGraceHours = p.maxOfflineGraceHours,
                        maxOfflineOrderExposureStr = p.maxOfflineOrderExposure.jsonPrimitive.content,
                        updatedAtUtc = p.updatedAtUtc
                    )
                )
            }

            val custResp = api.listCustomers()
            if (custResp.isSuccessful && custResp.body() != null) {
                dao.replaceCustomers(
                    custResp.body()!!.map {
                        CachedCustomerEntity(
                            id = it.id,
                            code = it.code,
                            name = it.name,
                            creditLimitStr = it.creditLimit?.jsonPrimitive?.content ?: "0.00",
                            paymentTermsDays = it.paymentTermsDays,
                            syncedAtUtc = nowIso
                        )
                    }
                )
            }

            val prodResp = api.listProducts()
            if (prodResp.isSuccessful && prodResp.body() != null) {
                dao.replaceProducts(
                    prodResp.body()!!.map {
                        CachedProductEntity(
                            id = it.id,
                            sku = it.sku,
                            name = it.name,
                            baseUomId = it.baseUomId,
                            isActive = it.isActive,
                            syncedAtUtc = nowIso
                        )
                    }
                )
            }

            val plResp = api.listPriceLists()
            if (plResp.isSuccessful && plResp.body() != null) {
                dao.replacePriceLists(
                    plResp.body()!!.map {
                        CachedPriceListEntity(
                            id = it.id,
                            code = it.code,
                            name = it.name,
                            currencyCode = it.currencyCode,
                            isDefault = it.isDefault,
                            syncedAtUtc = nowIso
                        )
                    }
                )
            }

            sessionStore.updateLastCatalogSync(nowIso)
            Result.success("Katalog & kebijakan offline berhasil diperbarui.")
        } catch (ex: Exception) {
            Result.failure(IllegalStateException("Gagal memperbarui katalog: ${ex.message}", ex))
        }
    }

    // --- 5 Approved Offline Commands (ADR-012) ---

    suspend fun enqueueVisitCheckIn(payload: VisitCheckInPayload): OutboxEventEntity =
        enqueueCommand(
            commandType = AllowedOfflineCommands.SALES_VISIT_CHECKIN,
            summaryLabel = "Check-In: ${payload.customerName}",
            payloadJson = json.encodeToString(payload),
            monetaryAmount = BigDecimal.ZERO
        )

    suspend fun enqueueOutletRegistration(payload: OutletRegistrationPayload): OutboxEventEntity =
        enqueueCommand(
            commandType = AllowedOfflineCommands.OUTLET_REGISTRATION,
            summaryLabel = "Daftar Outlet (NOO): ${payload.outletName} (${payload.channelCategory})",
            payloadJson = json.encodeToString(payload),
            monetaryAmount = BigDecimal.ZERO
        )

    suspend fun enqueueDraftSalesOrder(
        customerId: String,
        customerName: String,
        lines: List<DraftOrderLinePayload>,
        totalAmount: BigDecimal,
        notes: String
    ): OutboxEventEntity {
        val payload = DraftSalesOrderPayload(
            customerId = customerId,
            customerName = customerName,
            lines = lines,
            totalAmount = totalAmount.toPlainString(),
            notes = notes
        )
        return enqueueCommand(
            commandType = AllowedOfflineCommands.DRAFT_SALES_ORDER,
            summaryLabel = "Draft Order: $customerName (${SfaDomainPolicy.formatIdr(totalAmount)})",
            payloadJson = json.encodeToString(payload),
            monetaryAmount = totalAmount
        )
    }

    suspend fun enqueueFieldCollection(payload: FieldCollectionPayload, amount: BigDecimal): OutboxEventEntity =
        enqueueCommand(
            commandType = AllowedOfflineCommands.FIELD_COLLECTION_RECEIPT,
            summaryLabel = "Tagihan: ${payload.customerName} (${SfaDomainPolicy.formatIdr(amount)})",
            payloadJson = json.encodeToString(payload),
            monetaryAmount = amount
        )

    suspend fun enqueueProofOfDelivery(payload: ProofOfDeliveryPayload): OutboxEventEntity =
        enqueueCommand(
            commandType = AllowedOfflineCommands.PROOF_OF_DELIVERY,
            summaryLabel = "POD ${payload.manifestOrDeliveryNo}: ${payload.deliveryStatus}",
            payloadJson = json.encodeToString(payload),
            monetaryAmount = BigDecimal.ZERO
        )

    private suspend fun enqueueCommand(
        commandType: String,
        summaryLabel: String,
        payloadJson: String,
        monetaryAmount: BigDecimal
    ): OutboxEventEntity = withContext(Dispatchers.IO) {
        require(AllowedOfflineCommands.isAllowed(commandType)) {
            "Perintah '$commandType' dilarang untuk antrean offline (ADR-012)."
        }

        val nextSeq = dao.getMaxLocalSequence() + 1L
        val event = OutboxEventEntity(
            clientEventId = UUID.randomUUID().toString(),
            localSequence = nextSeq,
            commandType = commandType,
            summaryLabel = summaryLabel,
            payloadJson = payloadJson,
            monetaryAmountStr = monetaryAmount.toPlainString(),
            clientCreatedAtUtc = Instant.now().toString(),
            syncStatus = OutboxSyncStatus.PENDING.name
        )
        dao.insertOutboxEvent(event)
        event
    }

    suspend fun syncPendingBatch(): SyncBatchOutcome = withContext(Dispatchers.IO) {
        val session = sessionStore.load()
        if (!session.isAuthenticated) {
            return@withContext SyncBatchOutcome.Failure("Belum login. Silakan login terlebih dahulu.")
        }

        val pending = dao.listPendingOutboxEventsAsc()
        if (pending.isEmpty()) {
            return@withContext SyncBatchOutcome.Success(0, 0, 0, 0, "Tidak ada antrean offline yang menunggu sync.")
        }

        try {
            val api = NerpApiClientFactory.create(session.serverUrl) { session.accessToken }
            val request = SubmitSyncBatchRequest(
                events = pending.map { item ->
                    IncomingSyncEventInputDto(
                        clientEventId = item.clientEventId,
                        localSequence = item.localSequence,
                        commandType = item.commandType,
                        payloadJson = item.payloadJson,
                        monetaryAmount = JsonUnquotedLiteral(item.monetaryAmountStr),
                        clientCreatedAtUtc = item.clientCreatedAtUtc,
                        hasVersionConflict = false
                    )
                }
            )

            val resp = api.submitSyncBatch(request)
            if (resp.code() == 401) {
                sessionStore.clearAuthTokens()
                return@withContext SyncBatchOutcome.SessionRevoked(
                    "Akses perangkat dicabut atau sesi kedaluwarsa (401). Token lokal telah dibersihkan."
                )
            }

            if (!resp.isSuccessful || resp.body() == null) {
                return@withContext SyncBatchOutcome.Failure("Sync gagal (HTTP ${resp.code()}). Antrean tetap aman di perangkat.")
            }

            val body = resp.body()!!
            for (outcome in body.outcomes) {
                val mappedStatus = when (outcome.status.uppercase()) {
                    "APPLIED" -> OutboxSyncStatus.APPLIED.name
                    "DUPLICATEIGNORED", "DUPLICATE_IGNORED" -> OutboxSyncStatus.DUPLICATE_IGNORED.name
                    "CONFLICTREVIEW", "CONFLICT_REVIEW" -> OutboxSyncStatus.CONFLICT_REVIEW.name
                    "REJECTEDPOLICY", "REJECTED_POLICY" -> OutboxSyncStatus.REJECTED_POLICY.name
                    else -> OutboxSyncStatus.APPLIED.name
                }
                dao.updateOutboxOutcome(
                    clientEventId = outcome.clientEventId,
                    status = mappedStatus,
                    reason = outcome.reason,
                    conflictTicketId = outcome.conflictTicketId
                )
            }

            SyncBatchOutcome.Success(
                applied = body.appliedCount,
                duplicates = body.duplicateCount,
                conflicts = body.conflictCount,
                rejected = body.rejectedCount,
                message = "Sync selesai: ${body.appliedCount} diterima, ${body.conflictCount} konflik, ${body.rejectedCount} ditolak."
            )
        } catch (ex: Exception) {
            SyncBatchOutcome.Failure("Offline / gangguan jaringan: ${ex.message}. Data tetap aman di antrean lokal.")
        }
    }
}
