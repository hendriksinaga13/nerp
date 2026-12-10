package id.nerp.desktop.presentation

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.HorizontalDivider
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
import id.nerp.shared.dto.BulkImportEntity
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.PaymentMethodType
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.PromoType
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
import java.time.LocalDate

@Composable
fun MasterDataView(state: WorkspaceState, root: RootComponent) {
    val visibleTabs = MasterTab.entries.filter { tab ->
        tab.requiredPermission == null || state.hasPermission(tab.requiredPermission)
    }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Master Data Perusahaan", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Produk (min. 3 satuan), harga bertingkat, pelanggan & limit kredit, supplier, gudang, organisasi, rute distribusi, promo, dan Chart of Accounts.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            when (state.activeMasterTab) {
                MasterTab.Products -> if (state.hasPermission(Permission.MASTER_PRODUCT_CREATE)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton("Impor Excel/CSV", onClick = { root.openBulkImportWizard(BulkImportEntity.PRODUCTS) }, kind = ButtonKind.Ghost, size = ButtonSize.Small)
                        NerpButton("Tambah Kategori", onClick = { root.setActiveMasterModal("CATEGORY") }, kind = ButtonKind.Secondary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        NerpButton("Tambah Brand", onClick = { root.setActiveMasterModal("BRAND") }, kind = ButtonKind.Secondary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        NerpButton("Tambah Produk", onClick = { root.setActiveMasterModal("PRODUCT") }, icon = NerpIcon.Tambah.painter())
                    }
                }
                MasterTab.Customers -> if (state.hasPermission(Permission.MASTER_CUSTOMER_MANAGE)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton("Impor Excel/CSV", onClick = { root.openBulkImportWizard(BulkImportEntity.CUSTOMERS) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("Tambah Pelanggan", onClick = { root.setActiveMasterModal("CUSTOMER") }, icon = NerpIcon.Tambah.painter())
                    }
                }
                MasterTab.Suppliers -> if (state.hasPermission(Permission.MASTER_SUPPLIER_MANAGE)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton("Impor Excel/CSV", onClick = { root.openBulkImportWizard(BulkImportEntity.SUPPLIERS) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("Tambah Supplier", onClick = { root.setActiveMasterModal("SUPPLIER") }, icon = NerpIcon.Tambah.painter())
                    }
                }
                MasterTab.Warehouses -> if (state.hasPermission(Permission.ADMIN_BRANCH_EDIT)) {
                    NerpButton("Tambah Gudang", onClick = { root.setActiveMasterModal("WAREHOUSE") }, icon = NerpIcon.Tambah.painter())
                }
                MasterTab.OrgAndRoutes -> {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        if (state.hasPermission(Permission.ADMIN_BRANCH_EDIT)) {
                            NerpButton("+ Divisi", onClick = { root.setActiveMasterModal("DIVISION") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                            NerpButton("+ Departemen", onClick = { root.setActiveMasterModal("DEPARTMENT") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        }
                        if (state.hasPermission(Permission.MASTER_CUSTOMER_MANAGE)) {
                            NerpButton("+ Salesman", onClick = { root.setActiveMasterModal("SALESMAN") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                            NerpButton("+ Rute", onClick = { root.setActiveMasterModal("ROUTE") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        }
                    }
                }
                MasterTab.PromoAndPayment -> {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        if (state.hasAnyPermission(Permission.MASTER_PRODUCT_CREATE, Permission.MASTER_PRODUCT_EDIT)) {
                            NerpButton("Tambah Promo", onClick = { root.setActiveMasterModal("PROMO") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        }
                        if (state.hasPermission(Permission.MASTER_COA_MANAGE)) {
                            NerpButton("Tambah Metode Bayar", onClick = { root.setActiveMasterModal("PAYMENT_METHOD") }, kind = ButtonKind.Secondary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                        }
                    }
                }
                MasterTab.ChartOfAccounts -> if (state.hasPermission(Permission.MASTER_COA_MANAGE)) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        NerpButton("Impor Excel/CSV", onClick = { root.openBulkImportWizard(BulkImportEntity.CHART_OF_ACCOUNTS) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                        NerpButton("Tambah Akun CoA", onClick = { root.setActiveMasterModal("COA") }, icon = NerpIcon.Tambah.painter())
                    }
                }
            }
        }

        ScrollableSubTabBar(
            tabs = visibleTabs,
            selectedTab = state.activeMasterTab,
            labelOf = { it.label },
            iconOf = { it.icon },
            onSelect = { root.selectMasterTab(it) },
        )

        if (state.errorMessage != null) {
            NerpErrorBanner(message = state.errorMessage, onRetry = { root.refreshActiveMasterTab() })
        }

        when (state.activeMasterTab) {
            MasterTab.Products -> {
                val canEdit = state.hasPermission(Permission.MASTER_PRODUCT_EDIT)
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
                        Text("SKU", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Nama Produk", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                        Text("3+ Satuan & Konversi", Modifier.weight(0.85f), style = MaterialTheme.typography.labelLarge)
                        Text("Harga Jual (Base)", Modifier.width(135.dp), style = MaterialTheme.typography.labelLarge)
                        Text("Aksi", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                    },
                    rowContent = { p ->
                        Text(p.sku, Modifier.width(115.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        Column(Modifier.weight(1f)) {
                            Text(p.name, style = MaterialTheme.typography.bodyMedium)
                            Text(
                                "${p.categoryName} • ${p.brandName} • MinStok ${p.minStockQty}${if (!p.isActive) " • NONAKTIF" else ""}",
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                            )
                        }
                        Text(
                            text = p.uoms.joinToString(" | ") { "${it.uomCode}(×${it.baseMultiplier})" },
                            Modifier.weight(0.85f),
                            style = MaterialTheme.typography.bodySmall,
                        )
                        Text(formatRupiah(p.defaultSellPrice), Modifier.width(135.dp), style = NerpNumberStyle)
                        Row(Modifier.width(150.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                            if (canEdit) {
                                NerpButton("Edit", onClick = { root.openEditProduct(p) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                            }
                            NerpButton("Harga", onClick = { root.openProductPrices(p) }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                        }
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
                            Text(
                                "${c.city ?: "-"} • ${c.phone ?: "-"} • Tempo ${c.creditDays} hari",
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                            )
                        }
                        Text(formatRupiah(c.creditLimit), Modifier.width(160.dp), style = NerpNumberStyle)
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
                    page = state.suppliersPage,
                    totalPages = state.suppliersTotalPages,
                    totalItems = state.suppliersTotal,
                    onPageChange = { root.refreshActiveMasterTab(it) },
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
                    page = state.warehousesPage,
                    totalPages = state.warehousesTotalPages,
                    totalItems = state.warehousesTotal,
                    onPageChange = { root.refreshActiveMasterTab(it) },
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
                Column(
                    Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
                    verticalArrangement = Arrangement.spacedBy(NerpSpace.md),
                ) {
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                        NerpCard(Modifier.weight(1f)) {
                            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                                Text("Divisi Perusahaan (${state.divisions.size})", style = MaterialTheme.typography.titleMedium)
                                HorizontalDivider()
                                state.divisions.forEach { d ->
                                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                        Text("${d.code} — ${d.name}", style = MaterialTheme.typography.bodySmall)
                                        NerpStatusBadge(if (d.isActive) "Aktif" else "Nonaktif", if (d.isActive) BadgeTone.Success else BadgeTone.Neutral)
                                    }
                                }
                                if (state.divisions.isEmpty()) Text("Belum ada divisi terdaftar.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                        NerpCard(Modifier.weight(1f)) {
                            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                                Text("Departemen Cabang (${state.departments.size})", style = MaterialTheme.typography.titleMedium)
                                HorizontalDivider()
                                state.departments.forEach { dept ->
                                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                        Text("${dept.code} — ${dept.name}", style = MaterialTheme.typography.bodySmall)
                                        NerpStatusBadge(if (dept.isActive) "Aktif" else "Nonaktif", if (dept.isActive) BadgeTone.Success else BadgeTone.Neutral)
                                    }
                                }
                                if (state.departments.isEmpty()) Text("Belum ada departemen terdaftar.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                    }

                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                        NerpCard(Modifier.weight(1f)) {
                            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                                Text("Salesman (${state.salesmen.size})", style = MaterialTheme.typography.titleMedium)
                                HorizontalDivider()
                                state.salesmen.forEach { s ->
                                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                        Column(Modifier.weight(1f)) {
                                            Text("${s.code} — ${s.name}", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                                            if (!s.phone.isNullOrBlank()) {
                                                Text(s.phone!!, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                            }
                                        }
                                        NerpStatusBadge(s.salesType, BadgeTone.Info)
                                    }
                                }
                                if (state.salesmen.isEmpty()) Text("Belum ada salesman terdaftar.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                        NerpCard(Modifier.weight(1f)) {
                            Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                                Text("Rute Distribusi (${state.routes.size})", style = MaterialTheme.typography.titleMedium)
                                HorizontalDivider()
                                state.routes.forEach { r ->
                                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                        Text("${r.code} — ${r.name} (${r.customerIds.size} outlet)", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                                        NerpStatusBadge(r.visitDay, BadgeTone.Neutral)
                                    }
                                }
                                if (state.routes.isEmpty()) Text("Belum ada rute distribusi.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                    }
                }
            }

            MasterTab.PromoAndPayment -> {
                Row(
                    Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
                    horizontalArrangement = Arrangement.spacedBy(NerpSpace.md),
                ) {
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Text("Kelompok Promo (${state.promoGroups.size})", style = MaterialTheme.typography.titleMedium)
                            HorizontalDivider()
                            state.promoGroups.forEach { p ->
                                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                    Column(Modifier.weight(1f)) {
                                        Text("${p.code} — ${p.name}", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                                        Text("${p.promoType}: ${p.discountValue} • Berlaku ${p.effectiveFrom}${p.effectiveTo?.let { " s/d $it" } ?: ""}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                    }
                                    NerpStatusBadge(if (p.isActive) "Aktif" else "Nonaktif", if (p.isActive) BadgeTone.Success else BadgeTone.Neutral)
                                }
                            }
                            if (state.promoGroups.isEmpty()) Text("Belum ada kelompok promo aktif.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                    }
                    NerpCard(Modifier.weight(1f)) {
                        Column(Modifier.padding(NerpSpace.lg), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                            Text("Metode Pembayaran (${state.paymentMethods.size})", style = MaterialTheme.typography.titleMedium)
                            HorizontalDivider()
                            state.paymentMethods.forEach { pm ->
                                Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                                    Text("${pm.code} — ${pm.name}", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.Medium)
                                    NerpStatusBadge("${pm.methodType}${if (pm.requiresClearing) " • Clearing" else ""}", BadgeTone.Info)
                                }
                            }
                            if (state.paymentMethods.isEmpty()) Text("Belum ada metode pembayaran.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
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
        "CATEGORY" -> CodeNameCreateDialog(
            title = "Tambah Kategori Produk",
            codeLabel = "Kode Kategori (mis. FNB, ATK, UMUM)",
            nameLabel = "Nama Kategori (mis. Makanan & Minuman)",
            confirmText = "Simpan Kategori",
            errorMessage = state.errorMessage,
            submitting = state.blockingOverlayMessage != null,
            onDismiss = { root.setActiveMasterModal(null) },
            onSubmit = { code, name -> root.createCategory(code, name) },
        )
        "BRAND" -> CodeNameCreateDialog(
            title = "Tambah Brand / Merek Produk",
            codeLabel = "Kode Brand (mis. NAGA, INDF, UMUM)",
            nameLabel = "Nama Brand / Merek",
            confirmText = "Simpan Brand",
            errorMessage = state.errorMessage,
            submitting = state.blockingOverlayMessage != null,
            onDismiss = { root.setActiveMasterModal(null) },
            onSubmit = { code, name -> root.createBrand(code, name) },
        )
        "PRODUCT" -> CreateProductModal(
            state = state,
            onDismiss = { root.setActiveMasterModal(null) },
            onQuickCreateCategory = { root.createCategory("UMUM", "Umum", closeModal = false) },
            onQuickCreateBrand = { root.createBrand("UMUM", "Umum / Non-Merek", closeModal = false) },
            onSubmit = { sku, name, catId, brandId, buyPrice, sellPrice, u1, u2, m2, u3, m3, minQty ->
                root.createProduct(sku, name, catId, brandId, buyPrice, sellPrice, u1, u2, m2, u3, m3, minQty)
            },
        )
        "CUSTOMER" -> CreateCustomerModal(
            state = state,
            onDismiss = { root.setActiveMasterModal(null) },
            onSubmit = { code, name, groupId, branchId, limit, days, city, phone ->
                root.createCustomer(code, name, groupId, branchId, limit, days, city, phone)
            },
        )
        "SUPPLIER" -> CreateSupplierModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createSupplier)
        "WAREHOUSE" -> CreateWarehouseModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createWarehouse)
        "COA" -> CreateCoaModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createCoa)
        "DIVISION" -> CodeNameCreateDialog(
            title = "Tambah Divisi Perusahaan",
            codeLabel = "Kode Divisi (mis. FMCG, DIST)",
            nameLabel = "Nama Divisi",
            confirmText = "Simpan Divisi",
            errorMessage = state.errorMessage,
            submitting = state.blockingOverlayMessage != null,
            onDismiss = { root.setActiveMasterModal(null) },
            onSubmit = root::createDivision,
        )
        "DEPARTMENT" -> CreateDepartmentModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createDepartment)
        "SALESMAN" -> CreateSalesmanModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createSalesman)
        "ROUTE" -> CreateRouteModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createDistributionRoute)
        "PROMO" -> CreatePromoGroupModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createPromoGroup)
        "PAYMENT_METHOD" -> CreatePaymentMethodModal(state = state, onDismiss = { root.setActiveMasterModal(null) }, onSubmit = root::createPaymentMethod)
    }

    state.editingProduct?.let { prod ->
        EditProductModal(
            product = prod,
            state = state,
            onDismiss = { root.openEditProduct(null) },
            onSubmit = { name, catId, brandId, buyPrice, sellPrice, minStock, active ->
                root.updateProduct(prod, name, catId, brandId, buyPrice, sellPrice, minStock, active)
            },
        )
    }

    state.pricingProduct?.let { prod ->
        ProductPricesModal(
            product = prod,
            state = state,
            onDismiss = { root.openProductPrices(null) },
            onCreatePrice = { uomId, priceType, groupId, minQty, unitPrice, effFrom ->
                root.createProductPrice(prod.id, uomId, priceType, groupId, minQty, unitPrice, effFrom)
            },
        )
    }
}

@Composable
private fun CreateProductModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onQuickCreateCategory: () -> Unit,
    onQuickCreateBrand: () -> Unit,
    onSubmit: (String, String, String, String, String, String, String, String, String, String, String, String) -> Unit,
) {
    var sku by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var buyPrice by remember { mutableStateOf("10000") }
    var sellPrice by remember { mutableStateOf("12500") }
    var minStockQty by remember { mutableStateOf("10") }
    var mult2 by remember { mutableStateOf("12") }
    var mult3 by remember { mutableStateOf("144") }

    var selectedCatId by remember(state.categories) { mutableStateOf(state.categories.firstOrNull()?.id ?: "") }
    var selectedBrandId by remember(state.brands) { mutableStateOf(state.brands.firstOrNull()?.id ?: "") }
    val catId = selectedCatId.ifEmpty { state.categories.firstOrNull()?.id ?: "" }
    val brandId = selectedBrandId.ifEmpty { state.brands.firstOrNull()?.id ?: "" }

    var uom1Id by remember(state.uoms) { mutableStateOf(state.uoms.find { it.code == "PCS" }?.id ?: state.uoms.getOrNull(0)?.id ?: "") }
    var uom2Id by remember(state.uoms) { mutableStateOf(state.uoms.find { it.code == "BOX" }?.id ?: state.uoms.getOrNull(1)?.id ?: "") }
    var uom3Id by remember(state.uoms) { mutableStateOf(state.uoms.find { it.code == "CTN" }?.id ?: state.uoms.getOrNull(2)?.id ?: "") }
    val distinctUoms = setOf(uom1Id, uom2Id, uom3Id).filter { it.isNotEmpty() }.size == 3

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Produk (Minimal 3 Satuan)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 520.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = sku, onValueChange = { sku = it.uppercase() }, label = { Text("SKU Produk") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Produk") }, singleLine = true, modifier = Modifier.fillMaxWidth())

                if (state.categories.isEmpty()) {
                    NerpButton("+ Buat Kategori Default (Umum)", onClick = onQuickCreateCategory, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                } else {
                    NerpOptionRow(
                        label = "Kategori Produk",
                        options = state.categories,
                        selected = state.categories.find { it.id == catId },
                        labelOf = { it.name },
                        onSelect = { selectedCatId = it.id },
                    )
                }

                if (state.brands.isEmpty()) {
                    NerpButton("+ Buat Brand Default (Umum)", onClick = onQuickCreateBrand, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                } else {
                    NerpOptionRow(
                        label = "Brand / Merek",
                        options = state.brands,
                        selected = state.brands.find { it.id == brandId },
                        labelOf = { it.name },
                        onSelect = { selectedBrandId = it.id },
                    )
                }

                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = buyPrice, onValueChange = { buyPrice = it }, label = { Text("Harga Beli (Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = sellPrice, onValueChange = { sellPrice = it }, label = { Text("Harga Jual (Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(value = minStockQty, onValueChange = { minStockQty = it }, label = { Text("Batas Stok Minimum (Base UoM)") }, singleLine = true, modifier = Modifier.fillMaxWidth())

                NerpOptionRow(
                    label = "Satuan Level 1 (Base / ×1)",
                    options = state.uoms,
                    selected = state.uoms.find { it.id == uom1Id },
                    labelOf = { "${it.code} (${it.name})" },
                    onSelect = { uom1Id = it.id },
                )
                NerpOptionRow(
                    label = "Satuan Level 2",
                    options = state.uoms,
                    selected = state.uoms.find { it.id == uom2Id },
                    labelOf = { "${it.code} (${it.name})" },
                    onSelect = { uom2Id = it.id },
                )
                NerpOptionRow(
                    label = "Satuan Level 3",
                    options = state.uoms,
                    selected = state.uoms.find { it.id == uom3Id },
                    labelOf = { "${it.code} (${it.name})" },
                    onSelect = { uom3Id = it.id },
                )
                if (!distinctUoms && state.uoms.size >= 3) {
                    Text("Pilih 3 satuan yang berbeda untuk Level 1, 2, dan 3.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = mult2, onValueChange = { mult2 = it }, label = { Text("Konversi Lv 2 (×Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = mult3, onValueChange = { mult3 = it }, label = { Text("Konversi Lv 3 (×Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Produk",
                onClick = { onSubmit(sku, name, catId, brandId, buyPrice, sellPrice, uom1Id, uom2Id, mult2, uom3Id, mult3, minStockQty) },
                enabled = state.blockingOverlayMessage == null && sku.length >= 2 && name.length >= 2 && catId.isNotEmpty() && brandId.isNotEmpty() && distinctUoms,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun EditProductModal(
    product: ProductDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (name: String, catId: String, brandId: String, buyPrice: String, sellPrice: String, minStockQty: String, isActive: Boolean) -> Unit,
) {
    var name by remember(product.id) { mutableStateOf(product.name) }
    var selectedCatId by remember(product.id) { mutableStateOf(product.categoryId) }
    var selectedBrandId by remember(product.id) { mutableStateOf(product.brandId) }
    var buyPrice by remember(product.id) { mutableStateOf(product.defaultBuyPrice.toPlainDecimalString()) }
    var sellPrice by remember(product.id) { mutableStateOf(product.defaultSellPrice.toPlainDecimalString()) }
    var minStockQty by remember(product.id) { mutableStateOf(product.minStockQty) }
    var isActive by remember(product.id) { mutableStateOf(product.isActive) }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Ubah Produk ${product.sku}", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Produk") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Kategori",
                    options = state.categories,
                    selected = state.categories.find { it.id == selectedCatId },
                    labelOf = { it.name },
                    onSelect = { selectedCatId = it.id },
                )
                NerpOptionRow(
                    label = "Brand / Merek",
                    options = state.brands,
                    selected = state.brands.find { it.id == selectedBrandId },
                    labelOf = { it.name },
                    onSelect = { selectedBrandId = it.id },
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = buyPrice, onValueChange = { buyPrice = it }, label = { Text("Harga Beli (Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = sellPrice, onValueChange = { sellPrice = it }, label = { Text("Harga Jual (Base)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(value = minStockQty, onValueChange = { minStockQty = it }, label = { Text("Batas Stok Minimum") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = isActive, onCheckedChange = { isActive = it })
                    Text("Produk Aktif untuk Transaksi", style = MaterialTheme.typography.bodySmall)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Perubahan",
                onClick = { onSubmit(name, selectedCatId, selectedBrandId, buyPrice, sellPrice, minStockQty, isActive) },
                enabled = state.blockingOverlayMessage == null && name.trim().length >= 2 && selectedCatId.isNotEmpty() && selectedBrandId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun ProductPricesModal(
    product: ProductDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onCreatePrice: (uomId: String, priceType: PriceType, customerGroupId: String?, minQty: String, unitPrice: String, effectiveFrom: String) -> Unit,
) {
    val canEdit = state.hasPermission(Permission.MASTER_PRODUCT_EDIT)
    var selectedUomId by remember(product.id) { mutableStateOf(product.uoms.firstOrNull()?.uomId ?: "") }
    var priceType by remember(product.id) { mutableStateOf(PriceType.SELL) }
    var selectedGroupId by remember(product.id) { mutableStateOf<String?>(null) }
    var minQty by remember(product.id) { mutableStateOf("1") }
    var unitPrice by remember(product.id) { mutableStateOf(product.defaultSellPrice.toPlainDecimalString()) }
    var effectiveFrom by remember(product.id) { mutableStateOf(LocalDate.now().toString()) }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Harga Bertingkat — ${product.sku} (${product.name})", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.width(560.dp).heightIn(max = 520.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                Text("Daftar Aturan Harga Aktif (${state.selectedProductPrices.size})", style = MaterialTheme.typography.labelLarge)
                if (state.selectedProductPrices.isEmpty()) {
                    Text("Belum ada aturan harga bertingkat khusus; sistem memakai harga default produk.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    state.selectedProductPrices.forEach { pr ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text(
                                "${pr.priceType.name} • ${pr.uomCode.ifBlank { pr.uomId.take(6) }} • MinQty ${pr.minQty} • Eff ${pr.effectiveFrom}",
                                Modifier.weight(1f),
                                style = MaterialTheme.typography.bodySmall,
                            )
                            Text(formatRupiah(pr.unitPrice), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                        }
                        HorizontalDivider()
                    }
                }

                if (canEdit) {
                    HorizontalDivider()
                    Text("Tambah Aturan Harga Baru", style = MaterialTheme.typography.labelLarge)
                    NerpOptionRow(
                        label = "Satuan Produk",
                        options = product.uoms,
                        selected = product.uoms.find { it.uomId == selectedUomId },
                        labelOf = { "${it.uomCode} (×${it.baseMultiplier})" },
                        onSelect = { selectedUomId = it.uomId },
                    )
                    NerpOptionRow(
                        label = "Tipe Harga",
                        options = PriceType.entries,
                        selected = priceType,
                        labelOf = { it.name },
                        onSelect = { priceType = it },
                    )
                    val groupChoices: List<Pair<String?, String>> = listOf(null to "Semua Grup") + state.customerGroups.map { it.id to it.name }
                    NerpOptionRow(
                        label = "Grup Pelanggan (Opsional)",
                        options = groupChoices,
                        selected = groupChoices.find { it.first == selectedGroupId } ?: groupChoices.first(),
                        labelOf = { it.second },
                        onSelect = { selectedGroupId = it.first },
                    )
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                        OutlinedTextField(value = minQty, onValueChange = { minQty = it }, label = { Text("Min Qty") }, modifier = Modifier.weight(0.7f), singleLine = true)
                        OutlinedTextField(value = unitPrice, onValueChange = { unitPrice = it }, label = { Text("Harga Satuan (IDR)") }, modifier = Modifier.weight(1.3f), singleLine = true)
                    }
                    OutlinedTextField(value = effectiveFrom, onValueChange = { effectiveFrom = it }, label = { Text("Berlaku Mulai (YYYY-MM-DD)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                    NerpButton(
                        text = "+ Simpan Aturan Harga",
                        onClick = { onCreatePrice(selectedUomId, priceType, selectedGroupId, minQty, unitPrice, effectiveFrom) },
                        enabled = state.blockingOverlayMessage == null && selectedUomId.isNotEmpty() && unitPrice.isNotBlank(),
                        kind = ButtonKind.Primary,
                        size = ButtonSize.Small,
                    )
                }
            }
        },
        confirmButton = { NerpButton("Tutup", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateCustomerModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, String, String, Int, String, String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var city by remember { mutableStateOf("") }
    var phone by remember { mutableStateOf("") }
    var creditLimit by remember { mutableStateOf("25000000") }
    var creditDays by remember { mutableStateOf("30") }
    var selectedGroupId by remember(state.customerGroups) { mutableStateOf(state.customerGroups.firstOrNull()?.id ?: "") }
    var selectedBranchId by remember(state.activeBranchId, state.user.branches) {
        mutableStateOf(state.activeBranchId ?: state.user.branches.firstOrNull()?.id ?: "")
    }
    val groupId = selectedGroupId.ifEmpty { state.customerGroups.firstOrNull()?.id ?: "" }
    val branchId = selectedBranchId.ifEmpty { state.effectiveBranchId() }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Pelanggan Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Pelanggan") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Outlet / Perusahaan") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Kelompok Pelanggan",
                    options = state.customerGroups,
                    selected = state.customerGroups.find { it.id == groupId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedGroupId = it.id },
                )
                NerpOptionRow(
                    label = "Cabang",
                    options = state.user.branches,
                    selected = state.user.branches.find { it.id == branchId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedBranchId = it.id },
                )
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = city, onValueChange = { city = it }, label = { Text("Kota") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = phone, onValueChange = { phone = it }, label = { Text("Telepon") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = creditLimit, onValueChange = { creditLimit = it }, label = { Text("Limit Kredit (IDR)") }, modifier = Modifier.weight(1.2f), singleLine = true)
                    OutlinedTextField(value = creditDays, onValueChange = { creditDays = it }, label = { Text("Tempo (Hari)") }, modifier = Modifier.weight(0.8f), singleLine = true)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Pelanggan",
                onClick = { onSubmit(code, name, groupId, branchId, creditLimit, creditDays.toIntOrNull() ?: 30, city, phone) },
                enabled = state.blockingOverlayMessage == null && code.length >= 2 && name.length >= 2 && groupId.isNotEmpty() && branchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateSupplierModal(
    state: WorkspaceState,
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
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Supplier") }, singleLine = true)
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Supplier") }, singleLine = true)
                OutlinedTextField(value = city, onValueChange = { city = it }, label = { Text("Kota") }, singleLine = true)
                OutlinedTextField(value = termDays, onValueChange = { termDays = it }, label = { Text("Termin Pembayaran (Hari)") }, singleLine = true)
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Supplier",
                onClick = { onSubmit(code, name, city, termDays.toIntOrNull() ?: 30) },
                enabled = state.blockingOverlayMessage == null && code.length >= 2 && name.length >= 2,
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
    var selectedType by remember { mutableStateOf(WarehouseType.MAIN) }
    var selectedBranchId by remember(state.activeBranchId, state.user.branches) {
        mutableStateOf(state.activeBranchId ?: state.user.branches.firstOrNull()?.id ?: "")
    }
    val branchId = selectedBranchId.ifEmpty { state.effectiveBranchId() }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Gudang Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Gudang (mis. GDG-01)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Gudang") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Tipe Gudang",
                    options = WarehouseType.entries,
                    selected = selectedType,
                    labelOf = { it.name },
                    onSelect = { selectedType = it },
                )
                NerpOptionRow(
                    label = "Cabang",
                    options = state.user.branches,
                    selected = state.user.branches.find { it.id == branchId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedBranchId = it.id },
                )
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Gudang",
                onClick = { onSubmit(branchId, code, name, selectedType) },
                enabled = state.blockingOverlayMessage == null && code.length >= 2 && name.length >= 2 && branchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateCoaModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, AccountType, NormalBalance, Boolean) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var accountType by remember { mutableStateOf(AccountType.EXPENSE) }
    var normalBalance by remember { mutableStateOf(NormalBalance.DEBIT) }
    var isPostable by remember { mutableStateOf(true) }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Akun Chart of Accounts", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it }, label = { Text("Kode Akun (mis. 6-3000)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Akun") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Tipe Akun",
                    options = AccountType.entries,
                    selected = accountType,
                    labelOf = { it.name },
                    onSelect = {
                        accountType = it
                        normalBalance = when (it) {
                            AccountType.ASSET, AccountType.COGS, AccountType.EXPENSE -> NormalBalance.DEBIT
                            AccountType.LIABILITY, AccountType.EQUITY, AccountType.REVENUE -> NormalBalance.CREDIT
                        }
                    },
                )
                NerpOptionRow(
                    label = "Saldo Normal",
                    options = NormalBalance.entries,
                    selected = normalBalance,
                    labelOf = { it.name },
                    onSelect = { normalBalance = it },
                )
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = isPostable, onCheckedChange = { isPostable = it })
                    Text("Akun Postable (dapat menerima jurnal langsung)", style = MaterialTheme.typography.bodySmall)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Akun",
                onClick = { onSubmit(code, name, accountType, normalBalance, isPostable) },
                enabled = state.blockingOverlayMessage == null && code.length >= 2 && name.length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateDepartmentModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (branchId: String, divisionId: String?, code: String, name: String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var selectedBranchId by remember(state.activeBranchId, state.user.branches) { mutableStateOf(state.effectiveBranchId()) }
    var selectedDivId by remember { mutableStateOf<String?>(null) }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Departemen Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Departemen (mis. OPS, SLS)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Departemen") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Cabang",
                    options = state.user.branches,
                    selected = state.user.branches.find { it.id == selectedBranchId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedBranchId = it.id },
                )
                val divOpts: List<Pair<String?, String>> = listOf(null to "Tanpa Divisi") + state.divisions.map { it.id to "${it.code} — ${it.name}" }
                NerpOptionRow(
                    label = "Divisi (Opsional)",
                    options = divOpts,
                    selected = divOpts.find { it.first == selectedDivId } ?: divOpts.first(),
                    labelOf = { it.second },
                    onSelect = { selectedDivId = it.first },
                )
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Departemen",
                onClick = { onSubmit(selectedBranchId, selectedDivId, code, name) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2 && selectedBranchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateSalesmanModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, branchId: String, divisionId: String?, phone: String, salesType: String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var phone by remember { mutableStateOf("") }
    var selectedBranchId by remember(state.activeBranchId, state.user.branches) { mutableStateOf(state.effectiveBranchId()) }
    var selectedDivId by remember { mutableStateOf<String?>(null) }
    var salesType by remember { mutableStateOf("TAKING_ORDER") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Salesman Baru", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Salesman (mis. SLS-01)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Salesman") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = phone, onValueChange = { phone = it }, label = { Text("No. Telepon (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Tipe Salesman",
                    options = listOf("TAKING_ORDER", "CANVAS", "HYBRID"),
                    selected = salesType,
                    labelOf = { it },
                    onSelect = { salesType = it },
                )
                NerpOptionRow(
                    label = "Cabang",
                    options = state.user.branches,
                    selected = state.user.branches.find { it.id == selectedBranchId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedBranchId = it.id },
                )
                val divOpts: List<Pair<String?, String>> = listOf(null to "Tanpa Divisi") + state.divisions.map { it.id to it.name }
                NerpOptionRow(
                    label = "Divisi (Opsional)",
                    options = divOpts,
                    selected = divOpts.find { it.first == selectedDivId } ?: divOpts.first(),
                    labelOf = { it.second },
                    onSelect = { selectedDivId = it.first },
                )
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Salesman",
                onClick = { onSubmit(code, name, selectedBranchId, selectedDivId, phone, salesType) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2 && selectedBranchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateRouteModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, branchId: String, salesmanId: String?, visitDay: String, customerIds: List<String>) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var selectedBranchId by remember(state.activeBranchId, state.user.branches) { mutableStateOf(state.effectiveBranchId()) }
    var selectedSalesmanId by remember { mutableStateOf<String?>(null) }
    var visitDay by remember { mutableStateOf("MONDAY") }
    var selectedCustomers by remember { mutableStateOf<Set<String>>(emptySet()) }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Rute Distribusi", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.sm),
            ) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Rute (mis. RT-SENIN)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Rute") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Hari Kunjungan",
                    options = listOf("MONDAY", "TUESDAY", "WEDNESDAY", "THURSDAY", "FRIDAY", "SATURDAY", "SUNDAY"),
                    selected = visitDay,
                    labelOf = { it },
                    onSelect = { visitDay = it },
                )
                NerpOptionRow(
                    label = "Cabang",
                    options = state.user.branches,
                    selected = state.user.branches.find { it.id == selectedBranchId },
                    labelOf = { "${it.code} — ${it.name}" },
                    onSelect = { selectedBranchId = it.id },
                )
                val smOpts: List<Pair<String?, String>> = listOf(null to "Belum Ditugaskan") + state.salesmen.map { it.id to "${it.code} — ${it.name}" }
                NerpOptionRow(
                    label = "Salesman Penanggung Jawab",
                    options = smOpts,
                    selected = smOpts.find { it.first == selectedSalesmanId } ?: smOpts.first(),
                    labelOf = { it.second },
                    onSelect = { selectedSalesmanId = it.first },
                )
                if (state.customers.isNotEmpty()) {
                    Text("Pilih Outlet Pelanggan (${selectedCustomers.size} dipilih)", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    state.customers.take(20).forEach { c ->
                        val checked = c.id in selectedCustomers
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Checkbox(
                                checked = checked,
                                onCheckedChange = { selectedCustomers = if (it) selectedCustomers + c.id else selectedCustomers - c.id },
                            )
                            Text("${c.code} — ${c.name}", style = MaterialTheme.typography.bodySmall)
                        }
                    }
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Rute",
                onClick = { onSubmit(code, name, selectedBranchId, selectedSalesmanId, visitDay, selectedCustomers.toList()) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2 && selectedBranchId.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreatePromoGroupModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, promoType: PromoType, discountValue: String, effectiveFrom: String, effectiveTo: String) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var promoType by remember { mutableStateOf(PromoType.DISCOUNT_PERCENT) }
    var discountValue by remember { mutableStateOf("5") }
    var effectiveFrom by remember { mutableStateOf(LocalDate.now().toString()) }
    var effectiveTo by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Kelompok Promo", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode Promo (mis. PRM-Q4)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Promo") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Jenis Promo",
                    options = PromoType.entries,
                    selected = promoType,
                    labelOf = { it.name },
                    onSelect = { promoType = it },
                )
                OutlinedTextField(value = discountValue, onValueChange = { discountValue = it }, label = { Text("Nilai Diskon / Bonus") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(value = effectiveFrom, onValueChange = { effectiveFrom = it }, label = { Text("Mulai (YYYY-MM-DD)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(value = effectiveTo, onValueChange = { effectiveTo = it }, label = { Text("Sampai (Opsional)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Promo",
                onClick = { onSubmit(code, name, promoType, discountValue, effectiveFrom, effectiveTo) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2 && discountValue.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreatePaymentMethodModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (code: String, name: String, methodType: PaymentMethodType, coaId: String?, requiresClearing: Boolean) -> Unit,
) {
    var code by remember { mutableStateOf("") }
    var name by remember { mutableStateOf("") }
    var methodType by remember { mutableStateOf(PaymentMethodType.BANK_TRANSFER) }
    var selectedCoaId by remember { mutableStateOf<String?>(null) }
    var requiresClearing by remember { mutableStateOf(false) }
    val postableCoas = remember(state.chartOfAccounts) { state.chartOfAccounts.filter { it.isPostable && it.isActive } }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Tambah Metode Pembayaran", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (state.errorMessage != null) {
                    Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                }
                OutlinedTextField(value = code, onValueChange = { code = it.uppercase() }, label = { Text("Kode (mis. TRF-BCA, GIRO-30)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(value = name, onValueChange = { name = it }, label = { Text("Nama Metode Pembayaran") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow(
                    label = "Tipe Pembayaran",
                    options = PaymentMethodType.entries,
                    selected = methodType,
                    labelOf = { it.name },
                    onSelect = {
                        methodType = it
                        requiresClearing = it == PaymentMethodType.GIRO
                    },
                )
                val coaOpts: List<Pair<String?, String>> = listOf(null to "Otomatis / Tanpa Link") + postableCoas.map { it.id to "${it.code} ${it.name}" }
                NerpOptionRow(
                    label = "Akun CoA Terkait (Opsional)",
                    options = coaOpts,
                    selected = coaOpts.find { it.first == selectedCoaId } ?: coaOpts.first(),
                    labelOf = { it.second },
                    onSelect = { selectedCoaId = it.first },
                )
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Checkbox(checked = requiresClearing, onCheckedChange = { requiresClearing = it })
                    Text("Memerlukan Proses Kliring (Giro / Cek Mundur)", style = MaterialTheme.typography.bodySmall)
                }
            }
        },
        confirmButton = {
            NerpButton(
                text = "Simpan Metode Bayar",
                onClick = { onSubmit(code, name, methodType, selectedCoaId, requiresClearing) },
                enabled = state.blockingOverlayMessage == null && code.trim().length >= 2 && name.trim().length >= 2,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

