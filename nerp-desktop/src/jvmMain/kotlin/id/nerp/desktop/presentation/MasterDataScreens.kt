package id.nerp.desktop.presentation

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.MasterTab
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.WarehouseType
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpDataGrid
import id.nerp.ui.components.NerpErrorBanner
import id.nerp.ui.components.NerpIcon
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.components.painter
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpShapes
import id.nerp.ui.theme.NerpSpace

@Composable
fun MasterDataView(state: WorkspaceState, root: RootComponent) {
    val visibleTabs = MasterTab.entries.filter { tab ->
        tab.requiredPermission == null || state.user.isSuperAdmin || tab.requiredPermission.code in state.user.permissions
    }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column {
                Text("Master Data Perusahaan", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Produk (min. 3 satuan), harga bertingkat, pelanggan & limit kredit, supplier, gudang, rute distribusi, promo, dan Chart of Accounts.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            when (state.activeMasterTab) {
                MasterTab.Products -> if (canPerm(state, Permission.MASTER_PRODUCT_CREATE)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton("Tambah Kategori", onClick = { root.setActiveMasterModal("CATEGORY") }, kind = ButtonKind.Secondary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        NerpButton("Tambah Brand", onClick = { root.setActiveMasterModal("BRAND") }, kind = ButtonKind.Secondary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        NerpButton("Tambah Produk", onClick = { root.setActiveMasterModal("PRODUCT") }, icon = NerpIcon.Tambah.painter())
                    }
                }
                MasterTab.Customers -> if (canPerm(state, Permission.MASTER_CUSTOMER_MANAGE)) {
                    NerpButton("Tambah Pelanggan", onClick = { root.setActiveMasterModal("CUSTOMER") }, icon = NerpIcon.Tambah.painter())
                }
                MasterTab.Suppliers -> if (canPerm(state, Permission.MASTER_SUPPLIER_MANAGE)) {
                    NerpButton("Tambah Supplier", onClick = { root.setActiveMasterModal("SUPPLIER") }, icon = NerpIcon.Tambah.painter())
                }
                MasterTab.Warehouses -> if (canPerm(state, Permission.ADMIN_BRANCH_EDIT)) {
                    NerpButton("Tambah Gudang", onClick = { root.setActiveMasterModal("WAREHOUSE") }, icon = NerpIcon.Tambah.painter())
                }
                MasterTab.ChartOfAccounts -> if (canPerm(state, Permission.MASTER_COA_MANAGE)) {
                    NerpButton("Tambah Akun CoA", onClick = { root.setActiveMasterModal("COA") }, icon = NerpIcon.Tambah.painter())
                }
                else -> Unit
            }
        }

        // Sub-tab bar
        Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
            visibleTabs.forEach { tab ->
                val selected = state.activeMasterTab == tab
                NerpButton(
                    text = tab.label,
                    onClick = { root.selectMasterTab(tab) },
                    kind = if (selected) ButtonKind.Primary else ButtonKind.Secondary,
                    size = ButtonSize.Small,
                    icon = tab.icon.painter(),
                )
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(message = state.errorMessage, onRetry = { root.refreshActiveMasterTab() })
        }

        when (state.activeMasterTab) {
            MasterTab.Products -> {
                NerpDataGrid(
                    items = state.products,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada data produk",
                    emptySubtitle = "Tambahkan produk dengan minimal 3 satuan konversi konsisten (mis. PCS -> BOX -> CTN).",
                    page = state.productsPage,
                    totalPages = state.productsTotalPages,
                    totalItems = state.productsTotal,
                    onPageChange = { root.refreshActiveMasterTab(it) },
                    header = {
                        Text("SKU", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Produk", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("3+ Satuan & Konversi", Modifier.weight(0.9f), style = MaterialTheme.typography.labelLarge)
                        Text("Harga Jual (Base)", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { p ->
                        Text(p.sku, Modifier.width(120.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Column(Modifier.weight(1f)) {
                            Text(p.name, style = MaterialTheme.typography.bodyMedium)
                            Text("${p.categoryName} • ${p.brandName}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Text(
                            text = p.uoms.joinToString(" | ") { "${it.uomCode}(×${it.baseMultiplier})" },
                            Modifier.weight(0.9f),
                            style = MaterialTheme.typography.bodySmall,
                        )
                        Text("Rp ${p.defaultSellPrice.toPlainDecimalString()}", Modifier.width(150.dp), style = NerpNumberStyle)
                    },
                )
            }

            MasterTab.Customers -> {
                NerpDataGrid(
                    items = state.customers,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada data pelanggan",
                    emptySubtitle = "Kelola pelanggan per cabang beserta kelompok harga dan batas limit kredit.",
                    page = state.customersPage,
                    totalPages = state.customersTotalPages,
                    totalItems = state.customersTotal,
                    onPageChange = { root.refreshActiveMasterTab(it) },
                    header = {
                        Text("Kode", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Pelanggan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Limit Kredit", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Status", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { c ->
                        Text(c.code, Modifier.width(120.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Column(Modifier.weight(1f)) {
                            Text(c.name, style = MaterialTheme.typography.bodyMedium)
                            Text("${c.city ?: "-"} • Tempo ${c.creditDays} hari", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Text("Rp ${c.creditLimit.toPlainDecimalString()}", Modifier.width(160.dp), style = NerpNumberStyle)
                        Box(Modifier.width(120.dp)) {
                            NerpStatusBadge(
                                label = if (c.isCreditBlocked) "Blokir Kredit" else "Aktif",
                                tone = if (c.isCreditBlocked) BadgeTone.Danger else BadgeTone.Success,
                            )
                        }
                    },
                )
            }

            MasterTab.Suppliers -> {
                NerpDataGrid(
                    items = state.suppliers,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada supplier",
                    emptySubtitle = "Tambahkan pemasok beserta termin pembayaran dan rekening bank.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.suppliersTotal,
                    onPageChange = {},
                    header = {
                        Text("Kode", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Supplier", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Kota", Modifier.width(140.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Termin", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { s ->
                        Text(s.code, Modifier.width(120.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text(s.name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                        Text(s.city ?: "-", Modifier.width(140.dp), style = MaterialTheme.typography.bodySmall)
                        Text("${s.paymentTermDays} hari", Modifier.width(100.dp), style = NerpNumberStyle)
                    },
                )
            }

            MasterTab.Warehouses -> {
                NerpDataGrid(
                    items = state.warehouses,
                    loading = state.loadingData,
                    emptyTitle = "Belum ada gudang",
                    emptySubtitle = "Tambahkan gudang per cabang (MAIN, TRANSIT, CANVAS, RETURN).",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.warehousesTotal,
                    onPageChange = {},
                    header = {
                        Text("Kode", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Gudang", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Tipe", Modifier.width(130.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { w ->
                        Text(w.code, Modifier.width(120.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Text(w.name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                        Box(Modifier.width(130.dp)) {
                            NerpStatusBadge(w.warehouseType.name, BadgeTone.Info)
                        }
                    },
                )
            }

            MasterTab.OrgAndRoutes -> {
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Text("Salesman (${state.salesmen.size})", style = MaterialTheme.typography.titleMedium)
                            state.salesmen.forEach { s ->
                                Text("${s.code} — ${s.name} (${s.salesType})", style = MaterialTheme.typography.bodySmall)
                            }
                            if (state.salesmen.isEmpty()) Text("Belum ada salesman terdaftar.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                    }
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Text("Rute Distribusi (${state.routes.size})", style = MaterialTheme.typography.titleMedium)
                            state.routes.forEach { r ->
                                Text("${r.code} — ${r.name} (${r.visitDay}, ${r.customerIds.size} outlet)", style = MaterialTheme.typography.bodySmall)
                            }
                            if (state.routes.isEmpty()) Text("Belum ada rute distribusi.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                    }
                }
            }

            MasterTab.PromoAndPayment -> {
                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Text("Kelompok Promo (${state.promoGroups.size})", style = MaterialTheme.typography.titleMedium)
                            state.promoGroups.forEach { p ->
                                Text("${p.code} — ${p.name} (${p.promoType}: ${p.discountValue})", style = MaterialTheme.typography.bodySmall)
                            }
                            if (state.promoGroups.isEmpty()) Text("Belum ada kelompok promo aktif.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                    }
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Text("Metode Pembayaran (${state.paymentMethods.size})", style = MaterialTheme.typography.titleMedium)
                            state.paymentMethods.forEach { pm ->
                                Text("${pm.code} — ${pm.name} (${pm.methodType}${if (pm.requiresClearing) " • Clearing" else ""})", style = MaterialTheme.typography.bodySmall)
                            }
                        }
                    }
                }
            }

            MasterTab.ChartOfAccounts -> {
                NerpDataGrid(
                    items = state.chartOfAccounts,
                    loading = state.loadingData,
                    emptyTitle = "Tidak ada akun CoA",
                    emptySubtitle = "Chart of Accounts standar akuntansi double-entry tampil di sini.",
                    page = 1,
                    totalPages = 1,
                    totalItems = state.chartOfAccounts.size.toLong(),
                    onPageChange = {},
                    header = {
                        Text("Kode Akun", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Akun", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("Tipe / Saldo Normal", Modifier.width(180.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Posting", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { a ->
                        Text(a.code, Modifier.width(120.dp), style = NerpNumberStyle, fontWeight = if (a.isPostable) FontWeight.Medium else FontWeight.Bold)
                        Text(if (a.parentId != null) "  ${a.name}" else a.name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium, fontWeight = if (a.isPostable) FontWeight.Normal else FontWeight.SemiBold)
                        Text("${a.accountType} (${a.normalBalance})", Modifier.width(180.dp), style = MaterialTheme.typography.bodySmall)
                        Box(Modifier.width(110.dp)) {
                            NerpStatusBadge(
                                label = if (a.isPostable) "Postable" else "Header",
                                tone = if (a.isPostable) BadgeTone.Success else BadgeTone.Neutral,
                            )
                        }
                    },
                )
            }
        }
    }

    // Active Create Modals
    when (state.activeMasterModal) {
        "CATEGORY" -> CreateCategoryModal(
            onDismiss = { root.setActiveMasterModal(null) },
            onSubmit = { code, name -> root.createCategory(code, name) },
        )
        "BRAND" -> CreateBrandModal(
            onDismiss = { root.setActiveMasterModal(null) },
            onSubmit = { code, name -> root.createBrand(code, name) },
        )
        "PRODUCT" -> CreateProductModal(
            state = state,
            onDismiss = { root.setActiveMasterModal(null) },
            onQuickCreateCategory = { root.createCategory("UMUM", "Umum", closeModal = false) },
            onQuickCreateBrand = { root.createBrand("UMUM", "Umum / Non-Merek", closeModal = false) },
            onSubmit = root::createProduct,
        )
        "CUSTOMER" -> CreateCustomerModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createCustomer)
        "SUPPLIER" -> CreateSupplierModal(onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createSupplier)
        "WAREHOUSE" -> CreateWarehouseModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createWarehouse)
        "COA" -> CreateCoaModal(onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createCoa)
    }
}

@Composable
private fun CreateCategoryModal(
    onDismiss: () -> Unit,
    onSubmit: (String, String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Kategori Produk", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Kategori (mis. FNB, ATK, UMUM)") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Kategori (mis. Makanan & Minuman)") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Kategori",
                onClick = { onSubmit(code, name) },
                enabled = code.trim().length >= 2 && name.trim().length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateBrandModal(
    onDismiss: () -> Unit,
    onSubmit: (String, String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Brand / Merek Produk", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Brand (mis. NAGA, INDF, UMUM)") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Brand / Merek") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Brand",
                onClick = { onSubmit(code, name) },
                enabled = code.trim().length >= 2 && name.trim().length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateProductModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onQuickCreateCategory: () -> Unit,
    onQuickCreateBrand: () -> Unit,
    onSubmit: (String, String, String, String, String, String, String, String, String, String, String) -> Unit,
) {
    var sku by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var buyPrice by remember { mutableStateOf("10000") }
    var sellPrice by remember { mutableStateOf("12500") }
    var mult2 by remember { mutableStateOf("12") }
    var mult3 by remember { mutableStateOf("144") }

    var selectedCatId by remember(state.categories) { mutableStateOf(state.categories.firstOrNull()?.id ?: "") }
    var selectedBrandId by remember(state.brands) { mutableStateOf(state.brands.firstOrNull()?.id ?: "") }
    val catId = selectedCatId.ifEmpty { state.categories.firstOrNull()?.id ?: "" }
    val brandId = selectedBrandId.ifEmpty { state.brands.firstOrNull()?.id ?: "" }
    val pcsId = state.uoms.find { it.code == "PCS" }?.id ?: state.uoms.getOrNull(0)?.id ?: ""
    val boxId = state.uoms.find { it.code == "BOX" }?.id ?: state.uoms.getOrNull(1)?.id ?: ""
    val ctnId = state.uoms.find { it.code == "CTN" }?.id ?: state.uoms.getOrNull(2)?.id ?: ""

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Produk (Minimal 3 Satuan)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = sku, onValueChange = { sku = it }, label = { Text("SKU Produk") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Produk") }, singleLine = true)

                // Pilih Kategori
                Text("Kategori Produk", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                if (state.categories.isEmpty()) {
                    NerpButton(
                        text = "+ Buat Kategori Default (Umum)",
                        onClick = onQuickCreateCategory,
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                } else {
                    Row(
                        modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                        horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                    ) {
                        state.categories.forEach { c ->
                            NerpButton(
                                text = c.name,
                                onClick = { selectedCatId = c.id },
                                kind = if (catId == c.id) ButtonKind.Primary else ButtonKind.Secondary,
                                size = ButtonSize.Small,
                            )
                        }
                    }
                }

                // Pilih Brand
                Text("Brand / Merek", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                if (state.brands.isEmpty()) {
                    NerpButton(
                        text = "+ Buat Brand Default (Umum)",
                        onClick = onQuickCreateBrand,
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                } else {
                    Row(
                        modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                        horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs),
                    ) {
                        state.brands.forEach { b ->
                            NerpButton(
                                text = b.name,
                                onClick = { selectedBrandId = b.id },
                                kind = if (brandId == b.id) ButtonKind.Primary else ButtonKind.Secondary,
                                size = ButtonSize.Small,
                            )
                        }
                    }
                }

                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = buyPrice, onValueChange = { buyPrice = it }, label = { Text("Harga Beli (Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = sellPrice, onValueChange = { sellPrice = it }, label = { Text("Harga Jual (Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = mult2, onValueChange = { mult2 = it }, label = { Text("Isi BOX (×PCS)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = mult3, onValueChange = { mult3 = it }, label = { Text("Isi CTN (×PCS)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Produk",
                onClick = { onSubmit(sku, name, catId, brandId, buyPrice, sellPrice, pcsId, boxId, mult2, ctnId, mult3) },
                enabled = sku.length >= 2 && name.length >= 2 && catId.isNotEmpty() && brandId.isNotEmpty() && pcsId.isNotEmpty() && boxId.isNotEmpty() && ctnId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateCustomerModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, String, String, Int) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var creditLimit by remember { mutableStateOf("25000000") }
    var creditDays by remember { mutableStateOf("30") }
    val groupId = state.customerGroups.firstOrNull()?.id ?: ""
    val branchId = state.activeBranchId ?: state.user.branches.firstOrNull()?.id ?: ""

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Pelanggan Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Kode Pelanggan") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Outlet / Perusahaan") }, singleLine = true)
                OutlinedTextField(value = creditLimit, onValueChange = { creditLimit = it }, label = { Text("Limit Kredit (IDR)") }, singleLine = true)
                OutlinedTextField(value = creditDays, onValueChange = { creditDays = it }, label = { Text("Tempo Kredit (Hari)") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Pelanggan",
                onClick = { onSubmit(code, name, groupId, branchId, creditLimit, creditDays.toIntOrNull() ?: 30) },
                enabled = code.length >= 2 && name.length >= 2 && groupId.isNotEmpty() && branchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateSupplierModal(
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, Int) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var city by remember { mutableStateOf("") }
    var termDays by remember { mutableStateOf("30") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Supplier Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Kode Supplier") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Supplier") }, singleLine = true)
                OutlinedTextField(value = city, onValueChange = { city = it }, label = { Text("Kota") }, singleLine = true)
                OutlinedTextField(value = termDays, onValueChange = { termDays = it }, label = { Text("Termin Pembayaran (Hari)") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Supplier",
                onClick = { onSubmit(code, name, city, termDays.toIntOrNull() ?: 30) },
                enabled = code.length >= 2 && name.length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateWarehouseModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, WarehouseType) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    val branchId = state.activeBranchId ?: state.user.branches.firstOrNull()?.id ?: ""

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Gudang Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Kode Gudang (mis. GDG-01)") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Gudang") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Gudang",
                onClick = { onSubmit(branchId, code, name, WarehouseType.MAIN) },
                enabled = code.length >= 2 && name.length >= 2 && branchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateCoaModal(
    onDismiss: () -> Unit,
    onSubmit: (String, String, AccountType, NormalBalance, Boolean) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Akun Chart of Accounts", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Kode Akun (mis. 6-3000)") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Akun") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Akun",
                onClick = { onSubmit(code, name, AccountType.EXPENSE, NormalBalance.DEBIT, true) },
                enabled = code.length >= 2 && name.length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

private fun canPerm(state: WorkspaceState, permission: Permission): Boolean =
    state.user.isSuperAdmin || permission.code in state.user.permissions
