package id.nerp.sfa.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import id.nerp.sfa.domain.SfaDomainPolicy

data class GpsReading(
    val latitude: Double?,
    val longitude: Double?,
    val isMock: Boolean
)

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun NerpSfaApp(
    state: SfaUiState,
    onReadGps: () -> GpsReading,
    viewModel: SfaViewModel
) {
    if (!state.isAuthenticated) {
        LoginScreen(state = state, onLogin = viewModel::login)
        return
    }

    var selectedTab by remember { mutableIntStateOf(0) }
    val tabs = listOf("Beranda", "Outlet", "Order", "Tagih/POD", "Sync (${state.pendingCount})")

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("NERP SFA — ${state.tenantCode}") },
                actions = {
                    OutlinedButton(onClick = { viewModel.logout() }, modifier = Modifier.padding(end = 8.dp)) {
                        Text("Keluar")
                    }
                }
            )
        },
        bottomBar = {
            NavigationBar {
                tabs.forEachIndexed { idx, label ->
                    NavigationBarItem(
                        selected = selectedTab == idx,
                        onClick = { selectedTab = idx },
                        icon = {},
                        label = { Text(label) }
                    )
                }
            }
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .padding(16.dp)
        ) {
            state.statusBanner?.let { banner ->
                Card(
                    colors = CardDefaults.cardColors(
                        containerColor = if (state.isErrorBanner) MaterialTheme.colorScheme.errorContainer else MaterialTheme.colorScheme.primaryContainer
                    ),
                    modifier = Modifier.fillMaxWidth().padding(bottom = 12.dp)
                ) {
                    Text(
                        text = banner,
                        modifier = Modifier.padding(12.dp),
                        style = MaterialTheme.typography.bodyMedium
                    )
                }
            }

            when (selectedTab) {
                0 -> DashboardTab(state, viewModel)
                1 -> VisitAndNewOutletTab(state, onReadGps, viewModel)
                2 -> TakingOrderTab(state, viewModel)
                3 -> CollectionAndPodTab(state, viewModel)
                else -> SyncQueueTab(state, viewModel)
            }
        }
    }
}

@Composable
private fun LoginScreen(
    state: SfaUiState,
    onLogin: (String, String, String, String, String) -> Unit
) {
    var serverUrl by remember { mutableStateOf(state.serverUrl) }
    var tenantCode by remember { mutableStateOf(state.tenantCode) }
    var username by remember { mutableStateOf(state.username) }
    var password by remember { mutableStateOf("") }
    var deviceName by remember { mutableStateOf(state.deviceName) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(24.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Text("NERP Enterprise V3 — SFA", style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)
        Text("Aplikasi Sales Lapangan Offline-First (Kotlin Native)", style = MaterialTheme.typography.bodyMedium)

        state.statusBanner?.let {
            Text(it, color = if (state.isErrorBanner) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.primary)
        }

        OutlinedTextField(serverUrl, { serverUrl = it }, label = { Text("URL Server API (HTTPS / LAN)") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(tenantCode, { tenantCode = it }, label = { Text("Kode Perusahaan (Tenant)") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(username, { username = it }, label = { Text("Username Sales") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(password, { password = it }, label = { Text("Password") }, visualTransformation = PasswordVisualTransformation(), modifier = Modifier.fillMaxWidth())
        OutlinedTextField(deviceName, { deviceName = it }, label = { Text("Nama Perangkat HP") }, modifier = Modifier.fillMaxWidth())

        Button(
            onClick = { onLogin(serverUrl, tenantCode, username, password, deviceName) },
            enabled = !state.isBusy,
            modifier = Modifier.fillMaxWidth().height(52.dp)
        ) {
            Text(if (state.isBusy) "Menghubungkan..." else "Login & Unduh Katalog Offline")
        }
    }
}

@Composable
private fun DashboardTab(state: SfaUiState, viewModel: SfaViewModel) {
    Column(verticalArrangement = Arrangement.spacedBy(12.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
        Card(modifier = Modifier.fillMaxWidth()) {
            Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text("Halo, ${state.username}", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
                Text("Antrean Belum Sync: ${state.pendingCount} | Konflik: ${state.conflictCount}")
                Text("Katalog Lokal: ${state.customers.size} Outlet, ${state.products.size} Produk")
                Text("Batas Grace Period: ${state.maxOfflineGraceHours} jam")
                Text("Offline Order Exposure: ${SfaDomainPolicy.formatIdr(state.exposure.currentPendingExposure)} / ${SfaDomainPolicy.formatIdr(state.exposure.maxAllowedExposure)}")
                LinearProgressIndicator(
                    progress = { state.exposure.utilizationPercent / 100f },
                    modifier = Modifier.fillMaxWidth()
                )
            }
        }

        Button(
            onClick = { viewModel.syncNow() },
            enabled = !state.isBusy,
            modifier = Modifier.fillMaxWidth().height(52.dp)
        ) {
            Text(if (state.isBusy) "Menyinkronkan..." else "Sync Antrean Sekarang (${state.pendingCount})")
        }

        OutlinedButton(
            onClick = { viewModel.refreshCatalog() },
            enabled = !state.isBusy,
            modifier = Modifier.fillMaxWidth().height(48.dp)
        ) {
            Text("Refresh Katalog & Kebijakan Offline")
        }
    }
}

@Composable
private fun VisitAndNewOutletTab(state: SfaUiState, onReadGps: () -> GpsReading, viewModel: SfaViewModel) {
    var modeNoo by remember { mutableStateOf(false) }
    var gps by remember { mutableStateOf(GpsReading(null, null, false)) }

    // Check-in fields
    val firstCustomer = state.customers.firstOrNull()
    var customerName by remember { mutableStateOf(firstCustomer?.name ?: "") }
    var visitNotes by remember { mutableStateOf("") }

    // New Outlet Opening (NOO) fields
    var outletName by remember { mutableStateOf("") }
    var ownerName by remember { mutableStateOf("") }
    var phone by remember { mutableStateOf("") }
    var address by remember { mutableStateOf("") }
    var channel by remember { mutableStateOf("General Trade") }
    var nooNotes by remember { mutableStateOf("") }

    Column(verticalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            Button(onClick = { modeNoo = false }, modifier = Modifier.weight(1f)) { Text("Check-In Toko") }
            OutlinedButton(onClick = { modeNoo = true }, modifier = Modifier.weight(1f)) { Text("Daftar Outlet (NOO)") }
        }

        OutlinedButton(onClick = { gps = onReadGps() }, modifier = Modifier.fillMaxWidth().height(48.dp)) {
            val coord = if (gps.latitude != null) "${gps.latitude}, ${gps.longitude}" else "Belum diambil"
            Text("Ambil Titik GPS ($coord)")
        }

        if (!modeNoo) {
            Text("Check-In Kunjungan Toko (SALES_VISIT_CHECKIN)", fontWeight = FontWeight.Bold)
            OutlinedTextField(customerName, { customerName = it }, label = { Text("Nama Outlet / Pelanggan") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(visitNotes, { visitNotes = it }, label = { Text("Catatan Kunjungan") }, modifier = Modifier.fillMaxWidth())
            Button(
                onClick = {
                    val cid = state.customers.firstOrNull { it.name.equals(customerName, true) }?.id ?: "manual-outlet"
                    viewModel.submitCheckIn(cid, customerName.ifBlank { "Outlet Lapangan" }, gps.latitude, gps.longitude, gps.isMock, visitNotes)
                    visitNotes = ""
                },
                modifier = Modifier.fillMaxWidth().height(52.dp)
            ) { Text("Simpan Check-In Offline") }
        } else {
            Text("Pendaftaran Outlet Baru / NOO (OUTLET_REGISTRATION)", fontWeight = FontWeight.Bold)
            OutlinedTextField(outletName, { outletName = it }, label = { Text("Nama Outlet / Toko Baru *") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(ownerName, { ownerName = it }, label = { Text("Nama Pemilik / PIC *") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(phone, { phone = it }, label = { Text("Nomor HP / WhatsApp") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(address, { address = it }, label = { Text("Alamat Lengkap *") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(channel, { channel = it }, label = { Text("Channel (General Trade / Grosir / Horeca)") }, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(nooNotes, { nooNotes = it }, label = { Text("Catatan Tambahan") }, modifier = Modifier.fillMaxWidth())
            Button(
                onClick = {
                    viewModel.submitNewOutletRegistration(outletName, ownerName, phone, address, channel, gps.latitude, gps.longitude, gps.isMock, nooNotes)
                    outletName = ""; ownerName = ""; phone = ""; address = ""; nooNotes = ""
                },
                modifier = Modifier.fillMaxWidth().height(52.dp)
            ) { Text("Daftarkan Outlet Baru (Offline/Online)") }
        }
    }
}

@Composable
private fun TakingOrderTab(state: SfaUiState, viewModel: SfaViewModel) {
    var customerName by remember { mutableStateOf(state.customers.firstOrNull()?.name ?: "") }
    var qtyRaw by remember { mutableStateOf("1") }
    var unitPriceRaw by remember { mutableStateOf("50000") }
    var notes by remember { mutableStateOf("") }
    val selectedProduct = state.products.firstOrNull()

    Column(verticalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
        Text("Taking Order — Draft Sales Order (BigDecimal)", fontWeight = FontWeight.Bold)
        OutlinedTextField(customerName, { customerName = it }, label = { Text("Nama Pelanggan") }, modifier = Modifier.fillMaxWidth())
        Text("Produk Terpilih: ${selectedProduct?.let { "${it.sku} — ${it.name}" } ?: "Refresh katalog terlebih dahulu"}")
        OutlinedTextField(qtyRaw, { qtyRaw = it }, label = { Text("Kuantitas") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(unitPriceRaw, { unitPriceRaw = it }, label = { Text("Harga Satuan (Rp)") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Order") }, modifier = Modifier.fillMaxWidth())
        Button(
            onClick = {
                if (selectedProduct != null) {
                    val cid = state.customers.firstOrNull { it.name.equals(customerName, true) }?.id ?: "manual-outlet"
                    viewModel.submitDraftOrder(cid, customerName.ifBlank { "Outlet" }, selectedProduct, qtyRaw, unitPriceRaw, notes)
                    notes = ""
                }
            },
            enabled = selectedProduct != null,
            modifier = Modifier.fillMaxWidth().height(52.dp)
        ) { Text("Simpan Draft Order ke Antrean Offline") }
    }
}

@Composable
private fun CollectionAndPodTab(state: SfaUiState, viewModel: SfaViewModel) {
    var colCustomer by remember { mutableStateOf(state.customers.firstOrNull()?.name ?: "") }
    var invoiceRef by remember { mutableStateOf("") }
    var amountRaw by remember { mutableStateOf("100000") }
    var method by remember { mutableStateOf("TUNAI") }

    var manifestNo by remember { mutableStateOf("") }
    var receiverName by remember { mutableStateOf("") }
    var podStatus by remember { mutableStateOf("Delivered") }
    var podNotes by remember { mutableStateOf("") }

    Column(verticalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
        Text("Penagihan Lapangan (FIELD_COLLECTION_RECEIPT)", fontWeight = FontWeight.Bold)
        OutlinedTextField(colCustomer, { colCustomer = it }, label = { Text("Pelanggan") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(invoiceRef, { invoiceRef = it }, label = { Text("No. Faktur Referensi") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(amountRaw, { amountRaw = it }, label = { Text("Nominal Bayar (Rp)") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(method, { method = it }, label = { Text("Metode (TUNAI / TRANSFER / GIRO)") }, modifier = Modifier.fillMaxWidth())
        Button(
            onClick = {
                val cid = state.customers.firstOrNull { it.name.equals(colCustomer, true) }?.id ?: "manual-outlet"
                viewModel.submitCollection(cid, colCustomer.ifBlank { "Outlet" }, invoiceRef, method, amountRaw, "")
                invoiceRef = ""
            },
            modifier = Modifier.fillMaxWidth().height(48.dp)
        ) { Text("Simpan Penagihan Offline") }

        Spacer(Modifier.height(8.dp))
        Text("Proof of Delivery (PROOF_OF_DELIVERY)", fontWeight = FontWeight.Bold)
        OutlinedTextField(manifestNo, { manifestNo = it }, label = { Text("No. Surat Jalan / Manifest") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(receiverName, { receiverName = it }, label = { Text("Nama Penerima") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(podStatus, { podStatus = it }, label = { Text("Status (Delivered / PartialRejected)") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(podNotes, { podNotes = it }, label = { Text("Catatan Pengiriman") }, modifier = Modifier.fillMaxWidth())
        Button(
            onClick = {
                viewModel.submitPod(manifestNo, colCustomer.ifBlank { "Outlet" }, podStatus, receiverName, podNotes)
                manifestNo = ""; receiverName = ""; podNotes = ""
            },
            modifier = Modifier.fillMaxWidth().height(48.dp)
        ) { Text("Simpan POD Offline") }
    }
}

@Composable
private fun SyncQueueTab(state: SfaUiState, viewModel: SfaViewModel) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxSize()) {
        Button(onClick = { viewModel.syncNow() }, enabled = !state.isBusy, modifier = Modifier.fillMaxWidth().height(48.dp)) {
            Text("Sync Semua Antrean (${state.pendingCount})")
        }
        LazyColumn(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            items(state.outboxEvents, key = { it.clientEventId }) { ev ->
                Card(modifier = Modifier.fillMaxWidth()) {
                    Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text("#${ev.localSequence} • ${ev.syncStatus}", fontWeight = FontWeight.Bold)
                        Text(ev.summaryLabel)
                        Text("${ev.commandType} • ${ev.clientCreatedAtUtc}", style = MaterialTheme.typography.bodySmall)
                        ev.serverReason?.let { Text("Server: $it", color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall) }
                    }
                }
            }
        }
    }
}
