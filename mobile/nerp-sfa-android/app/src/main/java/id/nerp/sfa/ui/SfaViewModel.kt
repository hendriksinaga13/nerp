package id.nerp.sfa.ui

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import id.nerp.sfa.data.local.CachedCustomerEntity
import id.nerp.sfa.data.local.CachedProductEntity
import id.nerp.sfa.data.local.OutboxEventEntity
import id.nerp.sfa.data.local.SecureSessionStore
import id.nerp.sfa.data.local.SfaDatabase
import id.nerp.sfa.domain.AllowedOfflineCommands
import id.nerp.sfa.domain.DraftOrderLinePayload
import id.nerp.sfa.domain.ExposureEvaluation
import id.nerp.sfa.domain.FieldCollectionPayload
import id.nerp.sfa.domain.OutboxSyncStatus
import id.nerp.sfa.domain.OutletRegistrationPayload
import id.nerp.sfa.domain.ProofOfDeliveryPayload
import id.nerp.sfa.domain.SfaDomainPolicy
import id.nerp.sfa.domain.VisitCheckInPayload
import id.nerp.sfa.sync.SfaRepository
import id.nerp.sfa.sync.SfaSyncWorker
import id.nerp.sfa.sync.SyncBatchOutcome
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.math.BigDecimal
import java.time.Instant

data class SfaUiState(
    val isAuthenticated: Boolean = false,
    val isBusy: Boolean = false,
    val serverUrl: String = "https://api.nerp-anda.com",
    val tenantCode: String = "",
    val username: String = "",
    val deviceName: String = "Android SFA",
    val lastCatalogSyncUtc: String? = null,
    val maxOfflineGraceHours: Int = 24,
    val maxOfflineOrderExposure: BigDecimal = BigDecimal("25000000.00"),
    val exposure: ExposureEvaluation = ExposureEvaluation(BigDecimal.ZERO, BigDecimal("25000000.00"), false, 0),
    val customers: List<CachedCustomerEntity> = emptyList(),
    val products: List<CachedProductEntity> = emptyList(),
    val outboxEvents: List<OutboxEventEntity> = emptyList(),
    val pendingCount: Int = 0,
    val conflictCount: Int = 0,
    val statusBanner: String? = null,
    val isErrorBanner: Boolean = false
)

class SfaViewModel(application: Application) : AndroidViewModel(application) {
    private val db = SfaDatabase.getInstance(application)
    private val sessionStore = SecureSessionStore(application)
    private val repository = SfaRepository(db.sfaDao(), sessionStore)

    private val _uiState = MutableStateFlow(SfaUiState())
    val uiState: StateFlow<SfaUiState> = _uiState.asStateFlow()

    init {
        val snap = repository.loadSession()
        _uiState.update {
            it.copy(
                isAuthenticated = snap.isAuthenticated,
                serverUrl = snap.serverUrl,
                tenantCode = snap.tenantCode,
                username = snap.username,
                deviceName = snap.deviceName,
                lastCatalogSyncUtc = snap.lastCatalogSyncUtc
            )
        }

        viewModelScope.launch {
            combine(
                repository.observeCustomers(),
                repository.observeProducts(),
                repository.observePolicy(),
                repository.observeOutbox()
            ) { customers, products, policy, outbox ->
                val maxGrace = policy?.maxOfflineGraceHours ?: 24
                val maxExposure = policy?.let { SfaDomainPolicy.parseMoney(it.maxOfflineOrderExposureStr) }
                    ?: BigDecimal("25000000.00")
                val pendingOrders = outbox
                    .filter { it.syncStatus == OutboxSyncStatus.PENDING.name && it.commandType == AllowedOfflineCommands.DRAFT_SALES_ORDER }
                    .map { SfaDomainPolicy.parseMoney(it.monetaryAmountStr) }
                val eval = SfaDomainPolicy.evaluateExposure(pendingOrders, BigDecimal.ZERO, maxExposure)
                _uiState.update { current ->
                    current.copy(
                        customers = customers,
                        products = products,
                        outboxEvents = outbox,
                        maxOfflineGraceHours = maxGrace,
                        maxOfflineOrderExposure = maxExposure,
                        exposure = eval,
                        pendingCount = outbox.count { it.syncStatus == OutboxSyncStatus.PENDING.name },
                        conflictCount = outbox.count { it.syncStatus == OutboxSyncStatus.CONFLICT_REVIEW.name }
                    )
                }
            }.collect {}
        }
    }

    fun login(serverUrl: String, tenantCode: String, username: String, password: String, deviceName: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isBusy = true, statusBanner = null) }
            val result = repository.loginAndHydrateCatalog(serverUrl, tenantCode, username, password, deviceName)
            val snap = repository.loadSession()
            _uiState.update {
                it.copy(
                    isBusy = false,
                    isAuthenticated = snap.isAuthenticated,
                    serverUrl = snap.serverUrl,
                    tenantCode = snap.tenantCode,
                    username = snap.username,
                    deviceName = snap.deviceName,
                    lastCatalogSyncUtc = snap.lastCatalogSyncUtc,
                    statusBanner = result.getOrElse { ex -> ex.message ?: "Login gagal." },
                    isErrorBanner = result.isFailure
                )
            }
            if (snap.isAuthenticated) {
                SfaSyncWorker.scheduleWhenOnline(getApplication())
            }
        }
    }

    fun logout() {
        repository.logout()
        SfaSyncWorker.cancelScheduledSync(getApplication())
        _uiState.update {
            it.copy(isAuthenticated = false, statusBanner = "Sesi logout berhasil.", isErrorBanner = false)
        }
    }

    fun refreshCatalog() {
        viewModelScope.launch {
            _uiState.update { it.copy(isBusy = true) }
            val result = repository.refreshCatalogAndPolicy()
            val snap = repository.loadSession()
            if (!snap.isAuthenticated) {
                SfaSyncWorker.cancelScheduledSync(getApplication())
            }
            _uiState.update {
                it.copy(
                    isBusy = false,
                    isAuthenticated = snap.isAuthenticated,
                    lastCatalogSyncUtc = snap.lastCatalogSyncUtc,
                    statusBanner = result.getOrElse { ex -> ex.message ?: "Gagal refresh katalog." },
                    isErrorBanner = result.isFailure
                )
            }
        }
    }

    fun syncNow() {
        viewModelScope.launch {
            _uiState.update { it.copy(isBusy = true) }
            when (val outcome = repository.syncPendingBatch()) {
                is SyncBatchOutcome.Success -> _uiState.update {
                    it.copy(isBusy = false, statusBanner = outcome.message, isErrorBanner = false)
                }
                is SyncBatchOutcome.SessionRevoked -> {
                    SfaSyncWorker.cancelScheduledSync(getApplication())
                    _uiState.update {
                        it.copy(isBusy = false, isAuthenticated = false, statusBanner = outcome.message, isErrorBanner = true)
                    }
                }
                is SyncBatchOutcome.Failure -> _uiState.update {
                    it.copy(isBusy = false, statusBanner = outcome.message, isErrorBanner = true)
                }
            }
        }
    }

    fun submitCheckIn(customerId: String, customerName: String, lat: Double?, lng: Double?, isMock: Boolean, notes: String) {
        viewModelScope.launch {
            if (isMock) {
                _uiState.update { it.copy(statusBanner = "Terdeteksi Mock/Fake GPS! Matikan aplikasi fake GPS sebelum check-in.", isErrorBanner = true) }
                return@launch
            }
            repository.enqueueVisitCheckIn(
                VisitCheckInPayload(
                    customerId = customerId,
                    customerName = customerName,
                    latitude = lat,
                    longitude = lng,
                    isMockLocationDetected = false,
                    notes = notes.trim(),
                    checkedInAtUtc = Instant.now().toString()
                )
            )
            SfaSyncWorker.scheduleWhenOnline(getApplication())
            _uiState.update { it.copy(statusBanner = "Check-In '$customerName' disimpan ke antrean offline.", isErrorBanner = false) }
        }
    }

    fun submitNewOutletRegistration(
        outletName: String,
        ownerName: String,
        phoneNumber: String,
        address: String,
        channelCategory: String,
        lat: Double?,
        lng: Double?,
        isMock: Boolean,
        notes: String
    ) {
        viewModelScope.launch {
            if (outletName.isBlank() || ownerName.isBlank() || address.isBlank()) {
                _uiState.update { it.copy(statusBanner = "Nama Outlet, Pemilik/PIC, dan Alamat wajib diisi.", isErrorBanner = true) }
                return@launch
            }
            if (isMock) {
                _uiState.update { it.copy(statusBanner = "Terdeteksi Mock/Fake GPS! Pendaftaran outlet baru ditolak.", isErrorBanner = true) }
                return@launch
            }
            repository.enqueueOutletRegistration(
                OutletRegistrationPayload(
                    outletName = outletName.trim(),
                    ownerName = ownerName.trim(),
                    phoneNumber = phoneNumber.trim(),
                    address = address.trim(),
                    channelCategory = channelCategory,
                    latitude = lat,
                    longitude = lng,
                    isMockLocationDetected = false,
                    notes = notes.trim(),
                    registeredAtUtc = Instant.now().toString()
                )
            )
            SfaSyncWorker.scheduleWhenOnline(getApplication())
            _uiState.update { it.copy(statusBanner = "Pendaftaran Outlet Baru '$outletName' (NOO) masuk antrean verifikasi.", isErrorBanner = false) }
        }
    }

    fun submitDraftOrder(
        customerId: String,
        customerName: String,
        product: CachedProductEntity,
        qtyRaw: String,
        unitPriceRaw: String,
        notes: String
    ) {
        val qty = runCatching { SfaDomainPolicy.parseMoney(qtyRaw) }.getOrDefault(BigDecimal.ZERO)
        val price = runCatching { SfaDomainPolicy.parseMoney(unitPriceRaw) }.getOrDefault(BigDecimal.ZERO)
        if (qty <= BigDecimal.ZERO || price < BigDecimal.ZERO) {
            _uiState.update { it.copy(statusBanner = "Kuantitas harus > 0 dan harga tidak boleh negatif.", isErrorBanner = true) }
            return
        }
        val lineTotal = SfaDomainPolicy.calculateOrderSubtotal(listOf(qty to price))
        val line = DraftOrderLinePayload(
            productId = product.id,
            sku = product.sku,
            productName = product.name,
            quantity = qty.toPlainString(),
            unitPrice = price.toPlainString(),
            lineTotal = lineTotal.toPlainString()
        )
        submitDraftOrderCart(customerId, customerName, listOf(line), notes)
    }

    fun submitDraftOrderCart(
        customerId: String,
        customerName: String,
        lines: List<DraftOrderLinePayload>,
        notes: String
    ) {
        viewModelScope.launch {
            if (lines.isEmpty()) {
                _uiState.update { it.copy(statusBanner = "Keranjang order masih kosong. Tambahkan minimal 1 produk.", isErrorBanner = true) }
                return@launch
            }
            val parsedPairs = lines.map {
                val q = runCatching { SfaDomainPolicy.parseMoney(it.quantity) }.getOrDefault(BigDecimal.ZERO)
                val p = runCatching { SfaDomainPolicy.parseMoney(it.unitPrice) }.getOrDefault(BigDecimal.ZERO)
                q to p
            }
            if (parsedPairs.any { (q, p) -> q <= BigDecimal.ZERO || p < BigDecimal.ZERO }) {
                _uiState.update { it.copy(statusBanner = "Semua baris keranjang wajib memiliki kuantitas > 0 dan harga >= 0.", isErrorBanner = true) }
                return@launch
            }
            val total = SfaDomainPolicy.calculateOrderSubtotal(parsedPairs)
            repository.enqueueDraftSalesOrder(customerId, customerName, lines, total, notes.trim())
            SfaSyncWorker.scheduleWhenOnline(getApplication())
            val warn = if (_uiState.value.exposure.currentPendingExposure.add(total) > _uiState.value.maxOfflineOrderExposure) {
                " (Peringatan: melebihi batas offline exposure — akan masuk review kantor pusat)"
            } else {
                ""
            }
            _uiState.update {
                it.copy(
                    statusBanner = "Draft Order (${lines.size} item • ${SfaDomainPolicy.formatIdr(total)}) disimpan offline.$warn",
                    isErrorBanner = false
                )
            }
        }
    }

    fun submitCollection(customerId: String, customerName: String, invoiceRef: String, method: String, amountRaw: String, notes: String) {
        viewModelScope.launch {
            val amount = runCatching { SfaDomainPolicy.parseMoney(amountRaw) }.getOrDefault(BigDecimal.ZERO)
            if (amount <= BigDecimal.ZERO) {
                _uiState.update { it.copy(statusBanner = "Nominal penagihan harus lebih besar dari 0.", isErrorBanner = true) }
                return@launch
            }
            repository.enqueueFieldCollection(
                FieldCollectionPayload(
                    customerId = customerId,
                    customerName = customerName,
                    invoiceRef = invoiceRef.trim(),
                    paymentMethod = method,
                    amount = amount.toPlainString(),
                    notes = notes.trim(),
                    collectedAtUtc = Instant.now().toString()
                ),
                amount
            )
            SfaSyncWorker.scheduleWhenOnline(getApplication())
            _uiState.update { it.copy(statusBanner = "Penagihan ${SfaDomainPolicy.formatIdr(amount)} tersimpan offline (pending verifikasi).", isErrorBanner = false) }
        }
    }

    fun submitPod(manifestNo: String, customerName: String, status: String, receiverName: String, notes: String) {
        viewModelScope.launch {
            if (manifestNo.isBlank() || receiverName.isBlank()) {
                _uiState.update { it.copy(statusBanner = "No. Surat Jalan/Manifest dan Nama Penerima wajib diisi.", isErrorBanner = true) }
                return@launch
            }
            repository.enqueueProofOfDelivery(
                ProofOfDeliveryPayload(
                    manifestOrDeliveryNo = manifestNo.trim(),
                    customerName = customerName.trim(),
                    deliveryStatus = status,
                    receiverName = receiverName.trim(),
                    notes = notes.trim(),
                    deliveredAtUtc = Instant.now().toString()
                )
            )
            SfaSyncWorker.scheduleWhenOnline(getApplication())
            _uiState.update { it.copy(statusBanner = "POD '$manifestNo' ($status) tersimpan offline.", isErrorBanner = false) }
        }
    }
}
