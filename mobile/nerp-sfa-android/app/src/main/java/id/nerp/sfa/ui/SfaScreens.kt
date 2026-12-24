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
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import id.nerp.sfa.domain.DraftOrderLinePayload
import id.nerp.sfa.domain.SfaDomainPolicy
import java.math.BigDecimal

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
    var customerMenuExpanded by remember { mutableStateOf(false) }

    var productSearch by remember { mutableStateOf("") }
    var productMenuExpanded by remember { mutableStateOf(false) }
    var selectedProductId by remember { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val selectedProduct = state.products.firstOrNull { it.id == selectedProductId } ?: state.products.firstOrNull()

    var qtyRaw by remember { mutableStateOf("1") }
    var unitPriceRaw by remember {
        mutableStateOf(
            selectedProduct?.standardPriceStr?.takeIf { it != "0.00" } ?: "50000"
        )
    }
    var notes by remember { mutableStateOf("") }
    val cartLines = remember { mutableStateListOf<DraftOrderLinePayload>() }
    val filteredProducts = remember(state.products, productSearch) {
        if (productSearch.isBlank()) {
            state.products
        } else {
            val q = productSearch.trim()
            state.products.filter {
                it.sku.contains(q, ignoreCase = true) || it.name.contains(q, ignoreCase = true)
            }
        }
    }

    val cartGrandTotal = remember(cartLines.toList()) {
        runCatching {
            SfaDomainPolicy.calculateOrderSubtotal(
                cartLines.map { SfaDomainPolicy.parseMoney(it.quantity) to SfaDomainPolicy.parseMoney(it.unitPrice) }
            )
        }.getOrDefault(BigDecimal.ZERO)
    }

    Column(verticalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
        Text("Taking Order — Multi-Line Cart (BigDecimal)", fontWeight = FontWeight.Bold)

        // Customer selector
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            OutlinedTextField(
                value = customerName,
                onValueChange = { customerName = it },
                label = { Text("Pelanggan") },
                modifier = Modifier.weight(1f)
            )
            if (state.customers.isNotEmpty()) {
                OutlinedButton(onClick = { customerMenuExpanded = true }) {
                    Text("Pilih")
                }
                DropdownMenu(
                    expanded = customerMenuExpanded,
                    onDismissRequest = { customerMenuExpanded = false }
                ) {
                    state.customers.forEach { c ->
                        DropdownMenuItem(
                            text = { Text("${c.code} — ${c.name}") },
                            onClick = {
                                customerName = c.name
                                customerMenuExpanded = false
                            }
                        )
                    }
                }
            }
        }

        // Product Picker (searchable dropdown from Room catalog)
        OutlinedTextField(
            value = productSearch,
            onValueChange = { productSearch = it },
            label = { Text("Cari SKU / Nama Produk (${state.products.size} katalog)") },
            modifier = Modifier.fillMaxWidth()
        )
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            Text(
                text = selectedProduct?.let { "${it.sku} — ${it.name}" } ?: "Refresh katalog terlebih dahulu",
                modifier = Modifier.weight(1f),
                fontWeight = FontWeight.Medium
            )
            OutlinedButton(
                onClick = { productMenuExpanded = true },
                enabled = filteredProducts.isNotEmpty()
            ) {
                Text("Pilih Produk")
            }
            DropdownMenu(
                expanded = productMenuExpanded,
                onDismissRequest = { productMenuExpanded = false }
            ) {
                filteredProducts.take(30).forEach { prod ->
                    val priceLabel = runCatching {
                        val p = SfaDomainPolicy.parseMoney(prod.standardPriceStr)
                        if (p > BigDecimal.ZERO) " • ${SfaDomainPolicy.formatIdr(p)}" else ""
                    }.getOrDefault("")
                    DropdownMenuItem(
                        text = { Text("${prod.sku} — ${prod.name}$priceLabel") },
                        onClick = {
                            selectedProductId = prod.id
                            if (prod.standardPriceStr != "0.00" && prod.standardPriceStr.isNotBlank()) {
                                unitPriceRaw = prod.standardPriceStr
                            }
                            productMenuExpanded = false
                        }
                    )
                }
            }
        }

        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            OutlinedTextField(qtyRaw, { qtyRaw = it }, label = { Text("Qty") }, modifier = Modifier.weight(1f))
            OutlinedTextField(unitPriceRaw, { unitPriceRaw = it }, label = { Text("Harga Satuan (Rp)") }, modifier = Modifier.weight(1.5f))
        }

        OutlinedButton(
            onClick = {
                val prod = selectedProduct ?: return@OutlinedButton
                val qty = runCatching { SfaDomainPolicy.parseMoney(qtyRaw) }.getOrDefault(BigDecimal.ZERO)
                val price = runCatching { SfaDomainPolicy.parseMoney(unitPriceRaw) }.getOrDefault(BigDecimal.ZERO)
                if (qty > BigDecimal.ZERO && price >= BigDecimal.ZERO) {
                    val lineTotal = SfaDomainPolicy.calculateOrderSubtotal(listOf(qty to price))
                    cartLines.add(
                        DraftOrderLinePayload(
                            productId = prod.id,
                            sku = prod.sku,
                            productName = prod.name,
                            quantity = qty.toPlainString(),
                            unitPrice = price.toPlainString(),
                            lineTotal = lineTotal.toPlainString()
                        )
                    )
                    qtyRaw = "1"
                }
            },
            enabled = selectedProduct != null,
            modifier = Modifier.fillMaxWidth().height(48.dp)
        ) { Text("+ Tambah Produk ke Keranjang") }

        if (cartLines.isNotEmpty()) {
            Card(modifier = Modifier.fillMaxWidth()) {
                Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text(
                        "Keranjang Order (${cartLines.size} item) • Total: ${SfaDomainPolicy.formatIdr(cartGrandTotal)}",
                        fontWeight = FontWeight.Bold
                    )
                    cartLines.forEachIndexed { idx, line ->
                        Row(horizontalArrangement = Arrangement.SpaceBetween, modifier = Modifier.fillMaxWidth()) {
                            Column(modifier = Modifier.weight(1f)) {
                                Text("${line.sku} — ${line.productName}", fontWeight = FontWeight.Medium)
                                Text(
                                    "${line.quantity} x Rp ${line.unitPrice} = Rp ${line.lineTotal}",
                                    style = MaterialTheme.typography.bodySmall
                                )
                            }
                            TextButton(onClick = { cartLines.removeAt(idx) }) {
                                Text("Hapus")
                            }
                        }
                    }
                }
            }
        }

        OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Order") }, modifier = Modifier.fillMaxWidth())

        Button(
            onClick = {
                val cid = state.customers.firstOrNull { it.name.equals(customerName, true) }?.id ?: "manual-outlet"
                val cname = customerName.ifBlank { "Outlet" }
                if (cartLines.isNotEmpty()) {
                    viewModel.submitDraftOrderCart(cid, cname, cartLines.toList(), notes)
                    cartLines.clear()
                    notes = ""
                } else if (selectedProduct != null) {
                    viewModel.submitDraftOrder(cid, cname, selectedProduct, qtyRaw, unitPriceRaw, notes)
                    notes = ""
                }
            },
            enabled = cartLines.isNotEmpty() || selectedProduct != null,
            modifier = Modifier.fillMaxWidth().height(52.dp)
        ) {
            val label = if (cartLines.isNotEmpty()) {
                "Simpan Draft Order (${cartLines.size} item • ${SfaDomainPolicy.formatIdr(cartGrandTotal)})"
            } else {
                "Simpan Draft Order ke Antrean Offline"
            }
            Text(label)
        }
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
