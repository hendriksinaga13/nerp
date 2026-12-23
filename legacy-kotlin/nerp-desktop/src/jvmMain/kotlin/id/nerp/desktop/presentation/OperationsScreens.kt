package id.nerp.desktop.presentation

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
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.SidebarModule
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AgingReportDto
import id.nerp.shared.dto.DeliveryOrderItemRequest
import id.nerp.shared.dto.GiroStatus
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.LedgerStatus
import id.nerp.shared.dto.PaymentAllocationRequest
import id.nerp.shared.dto.PrintableDocType
import id.nerp.shared.dto.PurchaseInvoiceItemRequest
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.PurchaseRequisitionItemRequest
import id.nerp.shared.dto.PurchaseReturnItemRequest
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SalesReturnItemRequest
import id.nerp.shared.dto.StockValuationStrategy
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
import id.nerp.ui.theme.NerpThemeTokens
import java.math.BigDecimal
import java.time.LocalDate

// =============================================================================
// Module 04: Inventory & Warehouse
// =============================================================================

@Composable
fun InventoryView(state: WorkspaceState, root: RootComponent) {
    val canMutate = state.hasPermission(Permission.INVENTORY_MUTATION_POST)

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Persediaan & Gudang (Inventory Ledger FEFO/FIFO)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Pantau batch stok, kartu stok (ledger), transfer antar gudang, dan stock opname / penyesuaian.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (canMutate) {
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                    NerpButton("+ Transfer Stok", onClick = { root.setActiveOperationalModal("STOCK_TRANSFER") }, kind = ButtonKind.Secondary, size = ButtonSize.Small, icon = NerpIcon.Sinkron.painter())
                    NerpButton("+ Opname / Adjustment", onClick = { root.setActiveOperationalModal("STOCK_ADJUSTMENT") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                }
            }
        }

        OperationalStatusBanner(state.operationalStatusMessage)

        state.inventorySummary?.let { s ->
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                NerpMetricCard("Total On-Hand (Base)", s.totalOnHandBaseQty, Modifier.weight(1f))
                NerpMetricCard("Stok Ter-reservasi", s.totalReservedBaseQty, Modifier.weight(1f))
                NerpMetricCard("Stok Tersedia", s.totalAvailableBaseQty, Modifier.weight(1f), subtitle = if (s.lowStockProductCount > 0) "${s.lowStockProductCount} produk stok rendah" else null)
                NerpMetricCard("Nilai Persediaan", formatRupiah(s.totalValuationAmount), Modifier.weight(1.3f))
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Inventory) })
        }

        NerpDataGrid(
            items = state.stockBatches,
            loading = state.loadingData,
            emptyTitle = "Belum ada batch stok di gudang",
            emptySubtitle = "Stok bertambah saat Goods Receipt atau Stock Opname / Adjustment diposting.",
            page = 1,
            totalPages = 1,
            totalItems = state.stockBatches.size.toLong(),
            onPageChange = {},
            header = {
                Text("Gudang / Batch", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                Text("Produk", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Expired", Modifier.width(105.dp), style = MaterialTheme.typography.labelLarge)
                Text("On-Hand / Res / Avail", Modifier.width(175.dp), style = MaterialTheme.typography.labelLarge)
                Text("Nilai Stok", Modifier.width(135.dp), style = MaterialTheme.typography.labelLarge)
                Text("Aksi", Modifier.width(115.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { b ->
                Column(Modifier.width(160.dp)) {
                    Text(b.warehouseCode, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                    Text(b.batchNo, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Column(Modifier.weight(1f)) {
                    Text(b.productName, style = MaterialTheme.typography.bodyMedium)
                    Text(b.productSku, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text(b.expiredDate ?: "-", Modifier.width(105.dp), style = NerpNumberStyle)
                Text("${b.onHandQty} / ${b.reservedQty} / ${b.availableQty}", Modifier.width(175.dp), style = NerpNumberStyle)
                Text(formatRupiah(b.valuationAmount), Modifier.width(135.dp), style = NerpNumberStyle)
                Box(Modifier.width(115.dp)) {
                    NerpButton(
                        text = "Kartu Stok",
                        onClick = { root.openStockCard(b.warehouseId, b.productId, "${b.warehouseCode} • ${b.productSku} ${b.productName}") },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                }
            },
        )
    }

    state.stockCardTitle?.let { title ->
        StockCardModal(title = title, state = state, onDismiss = { root.closeStockCard() })
    }

    when (state.activeOperationalModal) {
        "STOCK_TRANSFER" -> StockTransferModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createStockTransfer)
        "STOCK_ADJUSTMENT" -> StockAdjustmentModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createStockAdjustment)
    }
}

@Composable
private fun StockCardModal(title: String, state: WorkspaceState, onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Kartu Stok — $title", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(
                Modifier.width(640.dp).heightIn(max = 460.dp).verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(NerpSpace.xs),
            ) {
                if (state.loadingData) {
                    Text("Memuat riwayat pergerakan stok...", style = MaterialTheme.typography.bodySmall)
                } else if (state.stockCardEntries.isEmpty()) {
                    Text("Belum ada pergerakan stok untuk produk dan gudang ini.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    Row(Modifier.fillMaxWidth()) {
                        Text("Waktu / Ref", Modifier.width(155.dp), style = MaterialTheme.typography.labelMedium)
                        Text("Tipe / Batch", Modifier.weight(1f), style = MaterialTheme.typography.labelMedium)
                        Text("Delta", Modifier.width(85.dp), style = MaterialTheme.typography.labelMedium)
                        Text("Saldo", Modifier.width(85.dp), style = MaterialTheme.typography.labelMedium)
                        Text("Nilai", Modifier.width(120.dp), style = MaterialTheme.typography.labelMedium)
                    }
                    HorizontalDivider()
                    state.stockCardEntries.forEach { e ->
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.width(155.dp)) {
                                Text(e.referenceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                                Text(e.occurredAt.take(16).replace('T', ' '), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            Column(Modifier.weight(1f)) {
                                Text(e.movementType.name, style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.Medium)
                                Text("Batch: ${e.batchNo ?: "-"}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            Text(e.qtyDeltaBase, Modifier.width(85.dp), style = NerpNumberStyle)
                            Text(e.balanceAfterBase, Modifier.width(85.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                            Text(formatRupiah(e.totalCost), Modifier.width(120.dp), style = NerpNumberStyle)
                        }
                        HorizontalDivider()
                    }
                }
            }
        },
        confirmButton = { NerpButton("Tutup", onClick = onDismiss, kind = ButtonKind.Primary) },
    )
}

@Composable
private fun StockTransferModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, StockValuationStrategy, String, String, String, String) -> Unit,
) {
    var srcWhId by remember(state.warehouses) { mutableStateOf(state.warehouses.firstOrNull()?.id ?: "") }
    var dstWhId by remember(state.warehouses, srcWhId) { mutableStateOf(state.warehouses.firstOrNull { it.id != srcWhId }?.id ?: "") }
    var date by remember { mutableStateOf(LocalDate.now().toString()) }
    var strategy by remember { mutableStateOf(StockValuationStrategy.FEFO) }
    var prodId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val prod = state.products.find { it.id == prodId }
    var uomId by remember(prodId) { mutableStateOf(prod?.uoms?.firstOrNull()?.uomId ?: "") }
    var qty by remember { mutableStateOf("1") }
    var notes by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Transfer Stok Antar Gudang", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.heightIn(max = 500.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Gudang Asal", state.warehouses, state.warehouses.find { it.id == srcWhId }, { "${it.code} — ${it.name}" }, { srcWhId = it.id })
                NerpOptionRow("Gudang Tujuan", state.warehouses.filter { it.id != srcWhId }, state.warehouses.find { it.id == dstWhId && it.id != srcWhId }, { "${it.code} — ${it.name}" }, { dstWhId = it.id }, emptyText = "Buat minimal 2 gudang di Master Data -> Gudang.")
                NerpOptionRow("Produk", state.products, prod, { "${it.sku} — ${it.name}" }, { prodId = it.id })
                if (prod != null) {
                    NerpOptionRow("Satuan", prod.uoms, prod.uoms.find { it.uomId == uomId }, { "${it.uomCode} (×${it.baseMultiplier})" }, { uomId = it.uomId })
                }
                NerpOptionRow("Strategi Ambil Batch", StockValuationStrategy.entries, strategy, { it.name }, { strategy = it })
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(date, { date = it }, label = { Text("Tanggal Transfer") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(qty, { qty = it }, label = { Text("Qty") }, modifier = Modifier.weight(0.8f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                "Posting Transfer",
                onClick = { onSubmit(srcWhId, dstWhId, date, strategy, prodId, uomId, qty, notes) },
                enabled = state.blockingOverlayMessage == null && srcWhId.isNotEmpty() && dstWhId.isNotEmpty() && srcWhId != dstWhId && prodId.isNotEmpty() && uomId.isNotEmpty() && qty.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun StockAdjustmentModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, String, String, String, String, String, String, String) -> Unit,
) {
    var whId by remember(state.warehouses) { mutableStateOf(state.warehouses.firstOrNull()?.id ?: "") }
    var date by remember { mutableStateOf(LocalDate.now().toString()) }
    var kind by remember { mutableStateOf("OPNAME") }
    var prodId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val prod = state.products.find { it.id == prodId }
    var uomId by remember(prodId) { mutableStateOf(prod?.uoms?.firstOrNull()?.uomId ?: "") }
    var batchNo by remember { mutableStateOf("OPN-${LocalDate.now().toString().replace("-", "")}") }
    var expiredDate by remember { mutableStateOf(LocalDate.now().plusYears(1).toString()) }
    var qtyDelta by remember { mutableStateOf("10") }
    var unitCost by remember(prodId) { mutableStateOf(prod?.defaultBuyPrice?.toPlainDecimalString() ?: "10000") }
    var notes by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Stock Opname / Penyesuaian Stok", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.heightIn(max = 520.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Gudang", state.warehouses, state.warehouses.find { it.id == whId }, { "${it.code} — ${it.name}" }, { whId = it.id })
                NerpOptionRow("Jenis Penyesuaian", listOf("OPNAME", "ADJUSTMENT"), kind, { it }, { kind = it })
                NerpOptionRow("Produk", state.products, prod, { "${it.sku} — ${it.name}" }, { prodId = it.id })
                if (prod != null) {
                    NerpOptionRow("Satuan", prod.uoms, prod.uoms.find { it.uomId == uomId }, { "${it.uomCode} (×${it.baseMultiplier})" }, { uomId = it.uomId })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(batchNo, { batchNo = it.uppercase() }, label = { Text("No. Batch") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(expiredDate, { expiredDate = it }, label = { Text("Expired (YYYY-MM-DD)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(qtyDelta, { qtyDelta = it }, label = { Text("Selisih Qty (+/-)") }, modifier = Modifier.weight(0.9f), singleLine = true)
                    OutlinedTextField(unitCost, { unitCost = it }, label = { Text("HPP / Satuan (IDR)") }, modifier = Modifier.weight(1.1f), singleLine = true)
                }
                OutlinedTextField(date, { date = it }, label = { Text("Tanggal Penyesuaian") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(notes, { notes = it }, label = { Text("Alasan / Berita Acara Opname") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                "Posting Penyesuaian",
                onClick = { onSubmit(whId, date, kind, prodId, uomId, batchNo, expiredDate, qtyDelta, unitCost, notes) },
                enabled = state.blockingOverlayMessage == null && whId.isNotEmpty() && prodId.isNotEmpty() && uomId.isNotEmpty() && batchNo.isNotBlank() && qtyDelta.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

// =============================================================================
// Module 03: Procurement & Purchasing (PR -> PO -> GR -> PI 3-Way -> Return)
// =============================================================================

@Composable
fun PurchasingView(state: WorkspaceState, root: RootComponent) {
    val canCreate = state.hasPermission(Permission.PURCHASING_ORDER_CREATE)
    val canApprove = state.hasPermission(Permission.PURCHASING_ORDER_APPROVE)
    val canGr = state.hasPermission(Permission.INVENTORY_MUTATION_POST)
    val canInvoice = state.hasPermission(Permission.PURCHASING_INVOICE_POST)

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Pengadaan & Pembelian (P2P + Three-Way Matching)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Alur lengkap: PR -> Purchase Order (PO) -> Goods Receipt (GR) -> Purchase Invoice (3-Way) -> Retur Beli.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                if (canCreate) {
                    NerpButton("+ Buat PR", onClick = { root.setActiveOperationalModal("CREATE_PR") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    NerpButton("+ Buat PO", onClick = { root.setActiveOperationalModal("CREATE_PO") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                }
                if (canInvoice) {
                    NerpButton("+ Retur Beli", onClick = { root.setActiveOperationalModal("PURCHASE_RETURN") }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                }
            }
        }

        OperationalStatusBanner(state.operationalStatusMessage)

        if (state.recentPurchaseRequisitions.isNotEmpty()) {
            NerpCard(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(NerpSpace.sm), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text("Purchase Requisition Sesi Ini (${state.recentPurchaseRequisitions.size})", style = MaterialTheme.typography.labelLarge)
                    state.recentPurchaseRequisitions.take(3).forEach { pr ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text("${pr.prNo} • ${pr.reqDate} • Est. ${formatRupiah(pr.estimatedTotal)}", style = MaterialTheme.typography.bodySmall)
                            Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
                                NerpStatusBadge(pr.status.name, docStatusTone(pr.status))
                                if (pr.status == DocumentStatus.PENDING_APPROVAL && canApprove) {
                                    NerpButton("Setujui PR", onClick = { root.approvePurchaseRequisition(pr.id) }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                                }
                            }
                        }
                    }
                }
            }
        }

        if (state.recentGoodsReceipts.isNotEmpty()) {
            NerpCard(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(NerpSpace.sm), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text("Goods Receipt (GR) Terbaru Siap Difakturkan (${state.recentGoodsReceipts.size})", style = MaterialTheme.typography.labelLarge)
                    state.recentGoodsReceipts.take(3).forEach { gr ->
                        val matchingPo = state.purchaseOrders.find { it.id == gr.purchaseOrderId }
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text("${gr.grNo} • ${gr.receiptDate} • Total HPP ${formatRupiah(gr.totalCost)}", style = MaterialTheme.typography.bodySmall)
                            if (matchingPo != null && canInvoice) {
                                NerpButton("Buat Faktur Beli (PI)", onClick = { root.openPoForAction(matchingPo, "CREATE_PI") }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                            }
                        }
                    }
                }
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Purchasing) })
        }

        NerpDataGrid(
            items = state.purchaseOrders,
            loading = state.loadingData,
            emptyTitle = "Belum ada Purchase Order",
            emptySubtitle = "Klik '+ Buat PO' untuk memulai pengadaan barang ke supplier.",
            page = 1,
            totalPages = 1,
            totalItems = state.purchaseOrders.size.toLong(),
            onPageChange = {},
            header = {
                Text("No PO / Tanggal", Modifier.width(185.dp), style = MaterialTheme.typography.labelLarge)
                Text("Supplier", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Total", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                Text("Aksi P2P / PDF", Modifier.width(300.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { po ->
                Column(Modifier.width(185.dp)) {
                    Text(po.poNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text(po.orderDate, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text("${po.supplierName} (${po.items.size} item)", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text(formatRupiah(po.grandTotal), Modifier.width(145.dp), style = NerpNumberStyle)
                Box(Modifier.width(120.dp)) { NerpStatusBadge(po.status.name, docStatusTone(po.status)) }
                Row(Modifier.width(300.dp), horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    if (po.status == DocumentStatus.PENDING_APPROVAL && canApprove) {
                        NerpButton("Setujui", onClick = { root.approvePurchaseOrder(po.id) }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                    }
                    if ((po.status == DocumentStatus.APPROVED || po.status == DocumentStatus.PARTIAL) && canGr) {
                        NerpButton("GR", onClick = { root.openPoForAction(po, "CREATE_GR") }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                    }
                    if ((po.status == DocumentStatus.PARTIAL || po.status == DocumentStatus.POSTED) && canInvoice) {
                        NerpButton("PI", onClick = { root.openPoForAction(po, "CREATE_PI") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    }
                    NerpButton("PDF", onClick = { root.printBusinessDocument(PrintableDocType.PURCHASE_ORDER, po.id, po.poNo) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    NerpButton("Timeline", onClick = { root.openDocumentTimeline("PURCHASE_ORDER", po.id, "${po.poNo} — ${po.supplierName}") }, kind = ButtonKind.Ghost, size = ButtonSize.Small)
                }
            },
        )
    }

    when (state.activeOperationalModal) {
        "CREATE_PR" -> CreatePrModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createPurchaseRequisition)
        "CREATE_PO" -> CreatePoModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createPurchaseOrder)
        "CREATE_GR" -> state.selectedPoForAction?.let { po ->
            CreateGoodsReceiptModal(po = po, state = state, onDismiss = { root.openPoForAction(null, null) }, onSubmit = root::createGoodsReceipt)
        }
        "CREATE_PI" -> state.selectedPoForAction?.let { po ->
            CreatePurchaseInvoiceModal(po = po, state = state, onDismiss = { root.openPoForAction(null, null) }, onSubmit = root::createPurchaseInvoice)
        }
        "PURCHASE_RETURN" -> CreatePurchaseReturnModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createPurchaseReturn)
    }
}

@Composable
private fun CreatePrModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (reqDate: String, notes: String, items: List<PurchaseRequisitionItemRequest>) -> Unit,
) {
    var reqDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var notes by remember { mutableStateOf("") }
    var prodId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val prod = state.products.find { it.id == prodId }
    var uomId by remember(prodId) { mutableStateOf(prod?.uoms?.firstOrNull()?.uomId ?: "") }
    var qty by remember { mutableStateOf("10") }
    var estPrice by remember(prodId) { mutableStateOf(prod?.defaultBuyPrice?.toPlainDecimalString() ?: "10000") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Purchase Requisition (PR)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                OutlinedTextField(reqDate, { reqDate = it }, label = { Text("Tanggal PR") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                NerpOptionRow("Produk Diminta", state.products, prod, { "${it.sku} — ${it.name}" }, { prodId = it.id })
                if (prod != null) {
                    NerpOptionRow("Satuan", prod.uoms, prod.uoms.find { it.uomId == uomId }, { "${it.uomCode} (×${it.baseMultiplier})" }, { uomId = it.uomId })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(qty, { qty = it }, label = { Text("Qty") }, modifier = Modifier.weight(0.8f), singleLine = true)
                    OutlinedTextField(estPrice, { estPrice = it }, label = { Text("Estimasi Harga Satuan") }, modifier = Modifier.weight(1.2f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Kebutuhan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                "Simpan PR",
                onClick = {
                    onSubmit(
                        reqDate,
                        notes,
                        listOf(PurchaseRequisitionItemRequest(productId = prodId, uomId = uomId, qty = qty.trim(), estimatedUnitPrice = Money.of(estPrice.trim().ifBlank { "0" }))),
                    )
                },
                enabled = state.blockingOverlayMessage == null && prodId.isNotEmpty() && uomId.isNotEmpty() && qty.isNotBlank(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreatePoModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (warehouseId: String, supplierId: String, prId: String?, orderDate: String, notes: String, items: List<PurchaseOrderItemRequest>) -> Unit,
) {
    var whId by remember(state.warehouses) { mutableStateOf(state.warehouses.firstOrNull()?.id ?: "") }
    var supId by remember(state.suppliers) { mutableStateOf(state.suppliers.firstOrNull()?.id ?: "") }
    var prId by remember { mutableStateOf<String?>(null) }
    var orderDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var notes by remember { mutableStateOf("") }

    var draftProdId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val draftProd = state.products.find { it.id == draftProdId }
    var draftUomId by remember(draftProdId) { mutableStateOf(draftProd?.uoms?.firstOrNull()?.uomId ?: "") }
    var draftQty by remember { mutableStateOf("10") }
    var draftPrice by remember(draftProdId) { mutableStateOf(draftProd?.defaultBuyPrice?.toPlainDecimalString() ?: "10000") }
    var draftTax by remember { mutableStateOf("11") }
    var addedItems by remember { mutableStateOf<List<Pair<String, PurchaseOrderItemRequest>>>(emptyList()) }

    val approvedPrs = state.recentPurchaseRequisitions.filter { it.status == DocumentStatus.APPROVED }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Purchase Order (PO)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(580.dp).heightIn(max = 540.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Supplier", state.suppliers, state.suppliers.find { it.id == supId }, { "${it.code} — ${it.name}" }, { supId = it.id }, emptyText = "Buat supplier di Master Data terlebih dahulu.")
                NerpOptionRow("Gudang Penerima", state.warehouses, state.warehouses.find { it.id == whId }, { "${it.code} — ${it.name}" }, { whId = it.id }, emptyText = "Buat gudang di Master Data terlebih dahulu.")
                if (approvedPrs.isNotEmpty()) {
                    val prOpts: List<Pair<String?, String>> = listOf(null to "PO Langsung (Tanpa PR)") + approvedPrs.map { it.id to it.prNo }
                    NerpOptionRow("Referensi PR (Opsional)", prOpts, prOpts.find { it.first == prId } ?: prOpts.first(), { it.second }, { prId = it.first })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(orderDate, { orderDate = it }, label = { Text("Tanggal PO") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, modifier = Modifier.weight(1.3f), singleLine = true)
                }

                HorizontalDivider()
                Text("Item Pembelian (${addedItems.size} baris ditambahkan)", style = MaterialTheme.typography.labelLarge)
                NerpOptionRow("Produk", state.products, draftProd, { "${it.sku} — ${it.name}" }, { draftProdId = it.id })
                if (draftProd != null) {
                    NerpOptionRow("Satuan", draftProd.uoms, draftProd.uoms.find { it.uomId == draftUomId }, { "${it.uomCode} (×${it.baseMultiplier})" }, { draftUomId = it.uomId })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs), verticalAlignment = Alignment.CenterVertically) {
                    OutlinedTextField(draftQty, { draftQty = it }, label = { Text("Qty") }, modifier = Modifier.weight(0.7f), singleLine = true)
                    OutlinedTextField(draftPrice, { draftPrice = it }, label = { Text("Harga Beli") }, modifier = Modifier.weight(1.1f), singleLine = true)
                    OutlinedTextField(draftTax, { draftTax = it }, label = { Text("PPN %") }, modifier = Modifier.weight(0.6f), singleLine = true)
                    NerpButton(
                        "+ Tambah",
                        onClick = {
                            if (draftProd != null && draftUomId.isNotEmpty() && draftQty.isNotBlank() && draftPrice.isNotBlank()) {
                                val uomCode = draftProd.uoms.find { it.uomId == draftUomId }?.uomCode ?: ""
                                val req = PurchaseOrderItemRequest(
                                    productId = draftProd.id,
                                    uomId = draftUomId,
                                    qty = draftQty.trim(),
                                    unitPrice = Money.of(draftPrice.trim()),
                                    taxRatePercent = draftTax.trim().ifBlank { "11" },
                                )
                                addedItems = addedItems + ("${draftProd.sku} ${draftProd.name} • ${req.qty} $uomCode @ ${formatRupiah(req.unitPrice)}" to req)
                            }
                        },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                }
                addedItems.forEachIndexed { idx, (label, _) ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                        Text("${idx + 1}. $label", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        NerpButton("Hapus", onClick = { addedItems = addedItems.filterIndexed { i, _ -> i != idx } }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                    }
                }
            }
        },
        confirmButton = {
            val effectiveItems = addedItems.map { it.second }.ifEmpty {
                if (draftProd != null && draftUomId.isNotEmpty() && draftQty.isNotBlank() && draftPrice.isNotBlank()) {
                    listOf(PurchaseOrderItemRequest(draftProd.id, draftUomId, draftQty.trim(), Money.of(draftPrice.trim()), taxRatePercent = draftTax.trim().ifBlank { "11" }))
                } else {
                    emptyList()
                }
            }
            NerpButton(
                "Simpan Purchase Order",
                onClick = { onSubmit(whId, supId, prId, orderDate, notes, effectiveItems) },
                enabled = state.blockingOverlayMessage == null && whId.isNotEmpty() && supId.isNotEmpty() && effectiveItems.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateGoodsReceiptModal(
    po: PurchaseOrderDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (purchaseOrderId: String, receiptDate: String, supplierDeliveryNo: String, notes: String, items: List<GoodsReceiptItemRequest>) -> Unit,
) {
    var receiptDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var deliveryNo by remember { mutableStateOf("SJ-SUP-${LocalDate.now().toString().replace("-", "")}") }
    var notes by remember { mutableStateOf("") }
    val qtyMap = remember(po.id) {
        mutableStateMapOf<String, String>().apply {
            po.items.forEach { item ->
                val rem = (item.orderedQty.toBigDecimalOrNull() ?: BigDecimal.ZERO) - (item.receivedQty.toBigDecimalOrNull() ?: BigDecimal.ZERO)
                put(item.id, if (rem > BigDecimal.ZERO) rem.stripTrailingZeros().toPlainString() else "0")
            }
        }
    }
    val batchMap = remember(po.id) {
        mutableStateMapOf<String, String>().apply {
            po.items.forEachIndexed { idx, item -> put(item.id, "BATCH-${LocalDate.now().year}-${idx + 1}") }
        }
    }
    val expMap = remember(po.id) {
        mutableStateMapOf<String, String>().apply {
            po.items.forEach { item -> put(item.id, LocalDate.now().plusYears(1).toString()) }
        }
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Goods Receipt (Penerimaan Barang) — ${po.poNo}", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(580.dp).heightIn(max = 520.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(receiptDate, { receiptDate = it }, label = { Text("Tanggal Terima") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(deliveryNo, { deliveryNo = it }, label = { Text("No. Surat Jalan Supplier") }, modifier = Modifier.weight(1.3f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Gudang (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                HorizontalDivider()
                po.items.forEach { item ->
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text("${item.productSku} — ${item.productName} (Order: ${item.orderedQty} ${item.uomCode}, Sudah Diterima: ${item.receivedQty})", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                        Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                            OutlinedTextField(qtyMap[item.id] ?: "0", { qtyMap[item.id] = it }, label = { Text("Qty Terima") }, modifier = Modifier.weight(0.75f), singleLine = true)
                            OutlinedTextField(batchMap[item.id] ?: "", { batchMap[item.id] = it.uppercase() }, label = { Text("No. Batch") }, modifier = Modifier.weight(1f), singleLine = true)
                            OutlinedTextField(expMap[item.id] ?: "", { expMap[item.id] = it }, label = { Text("Expired") }, modifier = Modifier.weight(1f), singleLine = true)
                        }
                    }
                    HorizontalDivider()
                }
            }
        },
        confirmButton = {
            val reqItems = po.items.mapNotNull { item ->
                val q = qtyMap[item.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO
                if (q > BigDecimal.ZERO) {
                    GoodsReceiptItemRequest(
                        purchaseOrderItemId = item.id,
                        receivedQty = q.toPlainString(),
                        batchNo = (batchMap[item.id] ?: "BATCH-01").trim(),
                        expiredDate = expMap[item.id]?.trim()?.ifBlank { null },
                    )
                } else null
            }
            NerpButton(
                "Posting Goods Receipt",
                onClick = { onSubmit(po.id, receiptDate, deliveryNo, notes, reqItems) },
                enabled = state.blockingOverlayMessage == null && reqItems.isNotEmpty(),
                kind = ButtonKind.Primary,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreatePurchaseInvoiceModal(
    po: PurchaseOrderDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (purchaseOrderId: String, goodsReceiptId: String, supplierInvoiceNo: String, invoiceDate: String, notes: String, items: List<PurchaseInvoiceItemRequest>) -> Unit,
) {
    val poGrs = remember(state.recentGoodsReceipts, po.id) { state.recentGoodsReceipts.filter { it.purchaseOrderId == po.id } }
    var grId by remember(poGrs) { mutableStateOf(poGrs.firstOrNull()?.id ?: "") }
    var supInvNo by remember { mutableStateOf("INV-SUP-${LocalDate.now().toString().replace("-", "")}") }
    var invoiceDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var notes by remember { mutableStateOf("") }
    val qtyMap = remember(po.id) {
        mutableStateMapOf<String, String>().apply {
            po.items.forEach { item ->
                val rem = (item.receivedQty.toBigDecimalOrNull() ?: BigDecimal.ZERO) - (item.invoicedQty.toBigDecimalOrNull() ?: BigDecimal.ZERO)
                put(item.id, if (rem > BigDecimal.ZERO) rem.stripTrailingZeros().toPlainString() else "0")
            }
        }
    }
    val priceMap = remember(po.id) {
        mutableStateMapOf<String, String>().apply {
            po.items.forEach { item -> put(item.id, item.unitPrice.toPlainDecimalString()) }
        }
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Faktur Pembelian (Three-Way Matching) — ${po.poNo}", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(580.dp).heightIn(max = 520.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                if (poGrs.isNotEmpty()) {
                    NerpOptionRow("Pilih Goods Receipt (GR)", poGrs, poGrs.find { it.id == grId }, { "${it.grNo} (${it.receiptDate})" }, { grId = it.id })
                }
                OutlinedTextField(grId, { grId = it }, label = { Text("Goods Receipt ID (UUID)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(supInvNo, { supInvNo = it }, label = { Text("No. Faktur Supplier") }, modifier = Modifier.weight(1.2f), singleLine = true)
                    OutlinedTextField(invoiceDate, { invoiceDate = it }, label = { Text("Tanggal Faktur") }, modifier = Modifier.weight(0.9f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                HorizontalDivider()
                po.items.forEach { item ->
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text("${item.productSku} — ${item.productName} (Diterima: ${item.receivedQty}, Difaktur: ${item.invoicedQty})", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                        Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                            OutlinedTextField(qtyMap[item.id] ?: "0", { qtyMap[item.id] = it }, label = { Text("Qty Faktur") }, modifier = Modifier.weight(0.8f), singleLine = true)
                            OutlinedTextField(priceMap[item.id] ?: "0", { priceMap[item.id] = it }, label = { Text("Harga Faktur") }, modifier = Modifier.weight(1.2f), singleLine = true)
                        }
                    }
                    HorizontalDivider()
                }
            }
        },
        confirmButton = {
            val reqItems = po.items.mapNotNull { item ->
                val q = qtyMap[item.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO
                if (q > BigDecimal.ZERO) {
                    PurchaseInvoiceItemRequest(item.id, q.toPlainString(), Money.of((priceMap[item.id] ?: "0").trim()))
                } else null
            }
            NerpButton(
                "Posting Faktur (PI)",
                onClick = { onSubmit(po.id, grId, supInvNo, invoiceDate, notes, reqItems) },
                enabled = state.blockingOverlayMessage == null && grId.trim().isNotEmpty() && supInvNo.isNotBlank() && reqItems.isNotEmpty(),
                kind = ButtonKind.Accent,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreatePurchaseReturnModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (purchaseInvoiceId: String, warehouseId: String, returnDate: String, reason: String, items: List<PurchaseReturnItemRequest>) -> Unit,
) {
    val invoiceOptions = remember(state.apLedgers, state.recentPurchaseInvoices) {
        (state.recentPurchaseInvoices.map { it.id to "${it.piNo} (${it.supplierInvoiceNo})" } +
            state.apLedgers.map { it.purchaseInvoiceId to "${it.invoiceNo} — ${it.supplierName}" }).distinctBy { it.first }
    }
    var piId by remember(invoiceOptions) { mutableStateOf(invoiceOptions.firstOrNull()?.first ?: "") }
    var whId by remember(state.warehouses) { mutableStateOf(state.warehouses.firstOrNull()?.id ?: "") }
    var returnDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var reason by remember { mutableStateOf("Barang rusak / tidak sesuai PO") }
    var prodId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val prod = state.products.find { it.id == prodId }
    var uomId by remember(prodId) { mutableStateOf(prod?.uoms?.firstOrNull()?.uomId ?: "") }
    var batchNo by remember { mutableStateOf("BATCH-${LocalDate.now().year}-1") }
    var qty by remember { mutableStateOf("1") }
    var unitPrice by remember(prodId) { mutableStateOf(prod?.defaultBuyPrice?.toPlainDecimalString() ?: "10000") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Retur Pembelian ke Supplier", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.heightIn(max = 520.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Faktur Pembelian (PI)", invoiceOptions, invoiceOptions.find { it.first == piId }, { it.second }, { piId = it.first }, emptyText = "Belum ada faktur pembelian (PI).")
                NerpOptionRow("Gudang Asal Retur", state.warehouses, state.warehouses.find { it.id == whId }, { "${it.code} — ${it.name}" }, { whId = it.id })
                NerpOptionRow("Produk Diretur", state.products, prod, { "${it.sku} — ${it.name}" }, { prodId = it.id })
                if (prod != null) {
                    NerpOptionRow("Satuan", prod.uoms, prod.uoms.find { it.uomId == uomId }, { it.uomCode }, { uomId = it.uomId })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(batchNo, { batchNo = it.uppercase() }, label = { Text("No. Batch") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(returnDate, { returnDate = it }, label = { Text("Tgl Retur") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(qty, { qty = it }, label = { Text("Qty Retur") }, modifier = Modifier.weight(0.8f), singleLine = true)
                    OutlinedTextField(unitPrice, { unitPrice = it }, label = { Text("Harga Satuan") }, modifier = Modifier.weight(1.2f), singleLine = true)
                }
                OutlinedTextField(reason, { reason = it }, label = { Text("Alasan Retur") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                "Posting Retur Beli",
                onClick = {
                    onSubmit(piId, whId, returnDate, reason, listOf(PurchaseReturnItemRequest(prodId, uomId, batchNo.trim(), qty.trim(), Money.of(unitPrice.trim()))))
                },
                enabled = state.blockingOverlayMessage == null && piId.isNotEmpty() && whId.isNotEmpty() && prodId.isNotEmpty() && uomId.isNotEmpty() && batchNo.isNotBlank() && qty.isNotBlank() && reason.isNotBlank(),
                kind = ButtonKind.Danger,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

// =============================================================================
// Module 05: Sales Management & Delivery (SO -> DO -> SI -> Return)
// =============================================================================

@Composable
fun SalesView(state: WorkspaceState, root: RootComponent) {
    val canCreate = state.hasPermission(Permission.SALES_ORDER_CREATE)
    val canApprove = state.hasPermission(Permission.SALES_ORDER_APPROVE)
    val canDeliver = state.hasPermission(Permission.INVENTORY_MUTATION_POST)
    val canInvoice = state.hasPermission(Permission.SALES_INVOICE_POST)
    val canReturn = state.hasPermission(Permission.SALES_INVOICE_CANCEL)

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Penjualan & Distribusi (SO / Taking Order / Canvas)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Alur O2C lengkap: Sales Order (Credit Limit & FEFO) -> Surat Jalan (DO) -> Sales Invoice (AR) -> Retur Jual.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                if (canCreate) {
                    NerpButton("+ Buat SO", onClick = { root.setActiveOperationalModal("CREATE_SO") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Tambah.painter())
                }
                if (canReturn) {
                    NerpButton("+ Retur Jual", onClick = { root.setActiveOperationalModal("SALES_RETURN") }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                }
            }
        }

        OperationalStatusBanner(state.operationalStatusMessage)

        if (state.recentDeliveryOrders.isNotEmpty()) {
            NerpCard(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(NerpSpace.sm), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text("Surat Jalan (DO) Terbaru Siap Difakturkan (${state.recentDeliveryOrders.size})", style = MaterialTheme.typography.labelLarge)
                    state.recentDeliveryOrders.take(3).forEach { doDto ->
                        val matchingSo = state.salesOrders.find { it.id == doDto.salesOrderId }
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text("${doDto.doNo} • ${doDto.deliveryDate} • HPP/COGS ${formatRupiah(doDto.totalCogs)}", style = MaterialTheme.typography.bodySmall)
                            Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                NerpButton("Cetak SJ", onClick = { root.printBusinessDocument(PrintableDocType.DELIVERY_ORDER, doDto.id, doDto.doNo) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                                if (matchingSo != null && canInvoice) {
                                    NerpButton("Buat Faktur Jual (SI)", onClick = { root.openSoForAction(matchingSo, "CREATE_SI") }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                                }
                            }
                        }
                    }
                }
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Sales) })
        }

        NerpDataGrid(
            items = state.salesOrders,
            loading = state.loadingData,
            emptyTitle = "Belum ada Sales Order",
            emptySubtitle = "Klik '+ Buat SO' untuk membuat pesanan penjualan dengan pengecekan kredit & reservasi FEFO.",
            page = 1,
            totalPages = 1,
            totalItems = state.salesOrders.size.toLong(),
            onPageChange = {},
            header = {
                Text("No SO / Tipe", Modifier.width(185.dp), style = MaterialTheme.typography.labelLarge)
                Text("Pelanggan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Grand Total", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(120.dp), style = MaterialTheme.typography.labelLarge)
                Text("Aksi O2C / PDF", Modifier.width(300.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { so ->
                Column(Modifier.width(185.dp)) {
                    Text(so.soNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("${so.orderType.name} • ${so.orderDate}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Column(Modifier.weight(1f)) {
                    Text(so.customerName, style = MaterialTheme.typography.bodyMedium)
                    so.creditApprovalReason?.let {
                        Text(it, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                    }
                }
                Text(formatRupiah(so.grandTotal), Modifier.width(145.dp), style = NerpNumberStyle)
                Box(Modifier.width(120.dp)) { NerpStatusBadge(so.status.name, docStatusTone(so.status)) }
                Row(Modifier.width(300.dp), horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    if (so.status == DocumentStatus.PENDING_APPROVAL && canApprove) {
                        NerpButton("Approve", onClick = { root.approveSalesOrder(so.id) }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                    }
                    if ((so.status == DocumentStatus.APPROVED || so.status == DocumentStatus.PARTIAL) && canDeliver) {
                        NerpButton("DO", onClick = { root.openSoForAction(so, "CREATE_DO") }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                    }
                    if ((so.status == DocumentStatus.PARTIAL || so.status == DocumentStatus.POSTED) && canInvoice) {
                        NerpButton("SI", onClick = { root.openSoForAction(so, "CREATE_SI") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    }
                    NerpButton("PDF", onClick = { root.printBusinessDocument(PrintableDocType.SALES_ORDER, so.id, so.soNo) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    NerpButton("Timeline", onClick = { root.openDocumentTimeline("SALES_ORDER", so.id, "${so.soNo} — ${so.customerName}") }, kind = ButtonKind.Ghost, size = ButtonSize.Small)
                }
            },
        )
    }

    when (state.activeOperationalModal) {
        "CREATE_SO" -> CreateSoModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createSalesOrder)
        "CREATE_DO" -> state.selectedSoForAction?.let { so ->
            CreateDeliveryOrderModal(so = so, state = state, onDismiss = { root.openSoForAction(null, null) }, onSubmit = root::createDeliveryOrder)
        }
        "CREATE_SI" -> state.selectedSoForAction?.let { so ->
            CreateSalesInvoiceModal(so = so, state = state, onDismiss = { root.openSoForAction(null, null) }, onSubmit = root::createSalesInvoice)
        }
        "SALES_RETURN" -> CreateSalesReturnModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createSalesReturn)
    }
}

@Composable
private fun CreateSoModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String?, SalesOrderType, String, StockValuationStrategy, String, List<SalesOrderItemRequest>) -> Unit,
) {
    var whId by remember(state.warehouses) { mutableStateOf(state.warehouses.firstOrNull()?.id ?: "") }
    var custId by remember(state.customers) { mutableStateOf(state.customers.firstOrNull()?.id ?: "") }
    var smId by remember { mutableStateOf<String?>(null) }
    var orderType by remember { mutableStateOf(SalesOrderType.SALES_ORDER) }
    var strategy by remember { mutableStateOf(StockValuationStrategy.FEFO) }
    var orderDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var notes by remember { mutableStateOf("") }

    var draftProdId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val draftProd = state.products.find { it.id == draftProdId }
    var draftUomId by remember(draftProdId) { mutableStateOf(draftProd?.uoms?.firstOrNull()?.uomId ?: "") }
    var draftQty by remember { mutableStateOf("2") }
    var draftPriceOverride by remember { mutableStateOf("") }
    var draftDisc1 by remember { mutableStateOf("0") }
    var addedItems by remember { mutableStateOf<List<Pair<String, SalesOrderItemRequest>>>(emptyList()) }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Sales Order (SO)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(580.dp).heightIn(max = 540.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Pelanggan", state.customers, state.customers.find { it.id == custId }, { "${it.code} — ${it.name}" }, { custId = it.id }, emptyText = "Buat pelanggan di Master Data terlebih dahulu.")
                NerpOptionRow("Gudang Pengirim", state.warehouses, state.warehouses.find { it.id == whId }, { "${it.code} — ${it.name}" }, { whId = it.id })
                val smOpts: List<Pair<String?, String>> = listOf(null to "Tanpa Salesman") + state.salesmen.map { it.id to "${it.code} — ${it.name}" }
                NerpOptionRow("Salesman (Opsional)", smOpts, smOpts.find { it.first == smId } ?: smOpts.first(), { it.second }, { smId = it.first })
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    Box(Modifier.weight(1f)) { NerpOptionRow("Tipe Order", SalesOrderType.entries, orderType, { it.name }, { orderType = it }) }
                    Box(Modifier.weight(0.7f)) { NerpOptionRow("Strategi", StockValuationStrategy.entries, strategy, { it.name }, { strategy = it }) }
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(orderDate, { orderDate = it }, label = { Text("Tanggal SO") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, modifier = Modifier.weight(1.3f), singleLine = true)
                }
                HorizontalDivider()
                Text("Item Penjualan (${addedItems.size} baris ditambahkan)", style = MaterialTheme.typography.labelLarge)
                NerpOptionRow("Produk", state.products, draftProd, { "${it.sku} — ${it.name}" }, { draftProdId = it.id })
                if (draftProd != null) {
                    NerpOptionRow("Satuan", draftProd.uoms, draftProd.uoms.find { it.uomId == draftUomId }, { "${it.uomCode} (×${it.baseMultiplier})" }, { draftUomId = it.uomId })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs), verticalAlignment = Alignment.CenterVertically) {
                    OutlinedTextField(draftQty, { draftQty = it }, label = { Text("Qty") }, modifier = Modifier.weight(0.65f), singleLine = true)
                    OutlinedTextField(draftPriceOverride, { draftPriceOverride = it }, label = { Text("Harga (kosong=auto)") }, modifier = Modifier.weight(1.1f), singleLine = true)
                    OutlinedTextField(draftDisc1, { draftDisc1 = it }, label = { Text("Disc %") }, modifier = Modifier.weight(0.65f), singleLine = true)
                    NerpButton(
                        "+ Tambah",
                        onClick = {
                            if (draftProd != null && draftUomId.isNotEmpty() && draftQty.isNotBlank()) {
                                val uomCode = draftProd.uoms.find { it.uomId == draftUomId }?.uomCode ?: ""
                                val req = SalesOrderItemRequest(
                                    productId = draftProd.id,
                                    uomId = draftUomId,
                                    qty = draftQty.trim(),
                                    unitPriceOverride = draftPriceOverride.trim().takeIf { it.isNotEmpty() }?.let { Money.of(it) },
                                    discPercent1 = draftDisc1.trim().ifBlank { "0" },
                                )
                                addedItems = addedItems + ("${draftProd.sku} ${draftProd.name} • ${req.qty} $uomCode (Disc ${req.discPercent1}%)" to req)
                            }
                        },
                        kind = ButtonKind.Secondary,
                        size = ButtonSize.Small,
                    )
                }
                addedItems.forEachIndexed { idx, (label, _) ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                        Text("${idx + 1}. $label", Modifier.weight(1f), style = MaterialTheme.typography.bodySmall)
                        NerpButton("Hapus", onClick = { addedItems = addedItems.filterIndexed { i, _ -> i != idx } }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                    }
                }
            }
        },
        confirmButton = {
            val effectiveItems = addedItems.map { it.second }.ifEmpty {
                if (draftProd != null && draftUomId.isNotEmpty() && draftQty.isNotBlank()) {
                    listOf(
                        SalesOrderItemRequest(
                            productId = draftProd.id,
                            uomId = draftUomId,
                            qty = draftQty.trim(),
                            unitPriceOverride = draftPriceOverride.trim().takeIf { it.isNotEmpty() }?.let { Money.of(it) },
                            discPercent1 = draftDisc1.trim().ifBlank { "0" },
                        ),
                    )
                } else emptyList()
            }
            NerpButton(
                "Simpan Sales Order",
                onClick = { onSubmit(whId, custId, smId, orderType, orderDate, strategy, notes, effectiveItems) },
                enabled = state.blockingOverlayMessage == null && whId.isNotEmpty() && custId.isNotEmpty() && effectiveItems.isNotEmpty(),
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateDeliveryOrderModal(
    so: SalesOrderDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (salesOrderId: String, deliveryDate: String, driverName: String, vehicleNo: String, notes: String, items: List<DeliveryOrderItemRequest>) -> Unit,
) {
    var deliveryDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var driverName by remember { mutableStateOf("") }
    var vehicleNo by remember { mutableStateOf("") }
    var notes by remember { mutableStateOf("") }
    val qtyMap = remember(so.id) {
        mutableStateMapOf<String, String>().apply {
            so.items.forEach { item ->
                val rem = (item.orderedQty.toBigDecimalOrNull() ?: BigDecimal.ZERO) - (item.deliveredQty.toBigDecimalOrNull() ?: BigDecimal.ZERO)
                put(item.id, if (rem > BigDecimal.ZERO) rem.stripTrailingZeros().toPlainString() else "0")
            }
        }
    }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Surat Jalan (Delivery Order) — ${so.soNo}", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(560.dp).heightIn(max = 500.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                OutlinedTextField(deliveryDate, { deliveryDate = it }, label = { Text("Tanggal Pengiriman") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(driverName, { driverName = it }, label = { Text("Nama Sopir (Opsional)") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(vehicleNo, { vehicleNo = it.uppercase() }, label = { Text("No. Kendaraan (Opsional)") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Ekspedisi (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                HorizontalDivider()
                so.items.forEach { item ->
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm), verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text("${item.productSku} — ${item.productName}", style = MaterialTheme.typography.bodySmall, fontWeight = FontWeight.SemiBold)
                            Text("Order: ${item.orderedQty} ${item.uomCode} • Terkirim: ${item.deliveredQty}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        OutlinedTextField(qtyMap[item.id] ?: "0", { qtyMap[item.id] = it }, label = { Text("Qty Kirim") }, modifier = Modifier.width(120.dp), singleLine = true)
                    }
                    HorizontalDivider()
                }
            }
        },
        confirmButton = {
            val reqItems = so.items.mapNotNull { item ->
                val q = qtyMap[item.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO
                if (q > BigDecimal.ZERO) DeliveryOrderItemRequest(item.id, q.toPlainString()) else null
            }
            NerpButton(
                "Posting Surat Jalan (DO)",
                onClick = { onSubmit(so.id, deliveryDate, driverName, vehicleNo, notes, reqItems) },
                enabled = state.blockingOverlayMessage == null && reqItems.isNotEmpty(),
                kind = ButtonKind.Primary,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateSalesInvoiceModal(
    so: SalesOrderDto,
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (salesOrderId: String, deliveryOrderId: String, invoiceDate: String, notes: String) -> Unit,
) {
    val soDos = remember(state.recentDeliveryOrders, so.id) { state.recentDeliveryOrders.filter { it.salesOrderId == so.id } }
    var doId by remember(soDos) { mutableStateOf(soDos.firstOrNull()?.id ?: "") }
    var invoiceDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var notes by remember { mutableStateOf("") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Buat Faktur Penjualan (SI) — ${so.soNo}", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                if (soDos.isNotEmpty()) {
                    NerpOptionRow("Pilih Surat Jalan (DO)", soDos, soDos.find { it.id == doId }, { "${it.doNo} (${it.deliveryDate})" }, { doId = it.id })
                }
                OutlinedTextField(doId, { doId = it }, label = { Text("Delivery Order ID (UUID)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(invoiceDate, { invoiceDate = it }, label = { Text("Tanggal Faktur (YYYY-MM-DD)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan Faktur (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                "Posting Sales Invoice",
                onClick = { onSubmit(so.id, doId, invoiceDate, notes) },
                enabled = state.blockingOverlayMessage == null && doId.trim().isNotEmpty(),
                kind = ButtonKind.Accent,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun CreateSalesReturnModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (salesInvoiceId: String, warehouseId: String, returnDate: String, reason: String, items: List<SalesReturnItemRequest>) -> Unit,
) {
    val invOpts = remember(state.arLedgers, state.recentSalesInvoices) {
        (state.recentSalesInvoices.map { it.id to it.siNo } +
            state.arLedgers.map { it.salesInvoiceId to "${it.invoiceNo} — ${it.customerName}" }).distinctBy { it.first }
    }
    var siId by remember(invOpts) { mutableStateOf(invOpts.firstOrNull()?.first ?: "") }
    var whId by remember(state.warehouses) { mutableStateOf(state.warehouses.firstOrNull()?.id ?: "") }
    var returnDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var reason by remember { mutableStateOf("Retur barang dari outlet") }
    var prodId by remember(state.products) { mutableStateOf(state.products.firstOrNull()?.id ?: "") }
    val prod = state.products.find { it.id == prodId }
    var uomId by remember(prodId) { mutableStateOf(prod?.uoms?.firstOrNull()?.uomId ?: "") }
    var batchNo by remember { mutableStateOf("RET-${LocalDate.now().year}-1") }
    var qty by remember { mutableStateOf("1") }
    var unitPrice by remember(prodId) { mutableStateOf(prod?.defaultSellPrice?.toPlainDecimalString() ?: "12500") }
    var unitCost by remember(prodId) { mutableStateOf(prod?.defaultBuyPrice?.toPlainDecimalString() ?: "10000") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Retur Penjualan dari Pelanggan", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.heightIn(max = 520.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Faktur Penjualan (SI)", invOpts, invOpts.find { it.first == siId }, { it.second }, { siId = it.first }, emptyText = "Belum ada faktur penjualan (SI).")
                NerpOptionRow("Gudang Penerima Retur", state.warehouses, state.warehouses.find { it.id == whId }, { "${it.code} — ${it.name}" }, { whId = it.id })
                NerpOptionRow("Produk Diretur", state.products, prod, { "${it.sku} — ${it.name}" }, { prodId = it.id })
                if (prod != null) {
                    NerpOptionRow("Satuan", prod.uoms, prod.uoms.find { it.uomId == uomId }, { it.uomCode }, { uomId = it.uomId })
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(batchNo, { batchNo = it.uppercase() }, label = { Text("No. Batch") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(returnDate, { returnDate = it }, label = { Text("Tgl Retur") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                    OutlinedTextField(qty, { qty = it }, label = { Text("Qty") }, modifier = Modifier.weight(0.6f), singleLine = true)
                    OutlinedTextField(unitPrice, { unitPrice = it }, label = { Text("Harga Jual") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(unitCost, { unitCost = it }, label = { Text("HPP") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                OutlinedTextField(reason, { reason = it }, label = { Text("Alasan Retur") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            NerpButton(
                "Posting Retur Jual",
                onClick = {
                    onSubmit(
                        siId,
                        whId,
                        returnDate,
                        reason,
                        listOf(SalesReturnItemRequest(prodId, uomId, batchNo.trim(), null, qty.trim(), Money.of(unitPrice.trim()), Money.of(unitCost.trim()))),
                    )
                },
                enabled = state.blockingOverlayMessage == null && siId.isNotEmpty() && whId.isNotEmpty() && prodId.isNotEmpty() && uomId.isNotEmpty() && batchNo.isNotBlank() && qty.isNotBlank() && reason.isNotBlank(),
                kind = ButtonKind.Danger,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

// =============================================================================
// Module 06: Account Receivable (AR) & Giro Clearing/Bounce
// =============================================================================

@Composable
fun ReceivableView(state: WorkspaceState, root: RootComponent) {
    val canPay = state.hasPermission(Permission.AR_PAYMENT_POST)
    val pendingGiros = state.recentCustomerPayments.filter { it.giroId != null && it.giroStatus == GiroStatus.PENDING }

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Piutang Usaha (Account Receivable & Aging)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Pelunasan multi-faktur, penerimaan giro mundur, kliring / tolak giro, & analisis umur piutang.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (canPay) {
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                    NerpButton("Kliring / Tolak Giro", onClick = { root.setActiveOperationalModal("GIRO_ACTION") }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                    NerpButton("+ Terima Pembayaran AR", onClick = { root.setActiveOperationalModal("AR_PAYMENT") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Kas.painter())
                }
            }
        }

        OperationalStatusBanner(state.operationalStatusMessage)
        state.arAging?.let { AgingTiles(it) }

        if (pendingGiros.isNotEmpty() && canPay) {
            NerpCard(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(NerpSpace.sm), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text("Giro Mundur Menunggu Kliring (${pendingGiros.size})", style = MaterialTheme.typography.labelLarge)
                    pendingGiros.forEach { pay ->
                        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                            Text("${pay.paymentNo} • Giro ID: ${pay.giroId} • ${formatRupiah(pay.totalAmount)}", style = MaterialTheme.typography.bodySmall)
                            Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                NerpButton("Kwitansi", onClick = { root.printBusinessDocument(PrintableDocType.CUSTOMER_PAYMENT, pay.id, pay.paymentNo) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                                NerpButton("Cairkan (Clear)", onClick = { pay.giroId?.let { root.clearGiro(it) } }, kind = ButtonKind.Primary, size = ButtonSize.Small)
                                NerpButton("Tolak (Bounce)", onClick = { pay.giroId?.let { root.bounceGiro(it, "Dana tidak cukup") } }, kind = ButtonKind.Danger, size = ButtonSize.Small)
                            }
                        }
                    }
                }
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Receivable) })
        }

        NerpDataGrid(
            items = state.arLedgers,
            loading = state.loadingData,
            emptyTitle = "Belum ada catatan piutang",
            emptySubtitle = "Piutang terbentuk otomatis ketika Sales Invoice diposting.",
            page = 1,
            totalPages = 1,
            totalItems = state.arLedgers.size.toLong(),
            onPageChange = {},
            header = {
                Text("Invoice / Jatuh Tempo", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                Text("Pelanggan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Tagihan / Terbayar", Modifier.width(200.dp), style = MaterialTheme.typography.labelLarge)
                Text("Sisa Piutang", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(95.dp), style = MaterialTheme.typography.labelLarge)
                Text("Cetak", Modifier.width(80.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { ar ->
                Column(Modifier.width(190.dp)) {
                    Text(ar.invoiceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("JT: ${ar.dueDate}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text(ar.customerName, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text("${formatRupiah(ar.originalAmount)} / ${formatRupiah(ar.paidAmount)}", Modifier.width(200.dp), style = NerpNumberStyle)
                Text(formatRupiah(ar.balanceAmount), Modifier.width(145.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                Box(Modifier.width(95.dp)) { NerpStatusBadge(ar.status.name, ledgerTone(ar.status)) }
                Box(Modifier.width(80.dp)) {
                    NerpButton("PDF SI", onClick = { root.printBusinessDocument(PrintableDocType.SALES_INVOICE, ar.salesInvoiceId, ar.invoiceNo) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                }
            },
        )
    }

    when (state.activeOperationalModal) {
        "AR_PAYMENT" -> CreateArPaymentModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createCustomerPayment)
        "GIRO_ACTION" -> GiroActionModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onClear = root::clearGiro, onBounce = root::bounceGiro)
    }
}

@Composable
private fun CreateArPaymentModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String?, String, String, String, String, String, String, String, String, List<PaymentAllocationRequest>) -> Unit,
) {
    val openLedgers = remember(state.arLedgers) { state.arLedgers.filter { it.status != LedgerStatus.PAID && it.balanceAmount.isPositive } }
    val customersWithDebt = remember(openLedgers, state.customers) {
        val ids = openLedgers.map { it.customerId }.toSet()
        state.customers.filter { it.id in ids }.ifEmpty { state.customers }
    }
    var custId by remember(customersWithDebt) { mutableStateOf(customersWithDebt.firstOrNull()?.id ?: "") }
    val custLedgers = remember(openLedgers, custId) { openLedgers.filter { it.customerId == custId } }

    var methodId by remember(state.paymentMethods) { mutableStateOf(state.paymentMethods.firstOrNull()?.id ?: "") }
    val selectedMethod = state.paymentMethods.find { it.id == methodId }
    var paymentDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var refNo by remember { mutableStateOf("") }
    var giroNo by remember { mutableStateOf("") }
    var giroDue by remember { mutableStateOf(LocalDate.now().plusDays(14).toString()) }
    var bankName by remember { mutableStateOf("") }
    var notes by remember { mutableStateOf("") }

    val selectedAlloc = remember(custId) { mutableStateMapOf<String, String>() }
    val computedTotal = custLedgers.fold(BigDecimal.ZERO) { acc, l ->
        acc + (selectedAlloc[l.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO)
    }
    var customTotal by remember(custId, computedTotal) { mutableStateOf(if (computedTotal > BigDecimal.ZERO) computedTotal.stripTrailingZeros().toPlainString() else "") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Terima Pembayaran Piutang (AR)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(580.dp).heightIn(max = 540.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Pelanggan", customersWithDebt, customersWithDebt.find { it.id == custId }, { "${it.code} — ${it.name}" }, { custId = it.id }, emptyText = "Belum ada pelanggan dengan piutang aktif.")
                NerpOptionRow("Metode Pembayaran", state.paymentMethods, selectedMethod, { "${it.code} — ${it.name}" }, { methodId = it.id })
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(paymentDate, { paymentDate = it }, label = { Text("Tanggal Bayar") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(refNo, { refNo = it }, label = { Text("No. Bukti / Ref") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                if (selectedMethod?.requiresClearing == true) {
                    Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                        OutlinedTextField(giroNo, { giroNo = it }, label = { Text("No. Giro") }, modifier = Modifier.weight(1f), singleLine = true)
                        OutlinedTextField(giroDue, { giroDue = it }, label = { Text("JT Giro") }, modifier = Modifier.weight(1f), singleLine = true)
                        OutlinedTextField(bankName, { bankName = it }, label = { Text("Bank") }, modifier = Modifier.weight(0.9f), singleLine = true)
                    }
                }
                HorizontalDivider()
                Text("Alokasi Faktur Terbuka (${custLedgers.size})", style = MaterialTheme.typography.labelLarge)
                if (custLedgers.isEmpty()) {
                    Text("Tidak ada faktur piutang terbuka untuk pelanggan ini.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    custLedgers.forEach { ar ->
                        val isChecked = selectedAlloc.containsKey(ar.id)
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                            Checkbox(
                                checked = isChecked,
                                onCheckedChange = { checked ->
                                    if (checked) selectedAlloc[ar.id] = ar.balanceAmount.toPlainDecimalString()
                                    else selectedAlloc.remove(ar.id)
                                },
                            )
                            Column(Modifier.weight(1f)) {
                                Text("${ar.invoiceNo} (JT ${ar.dueDate})", style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                                Text("Sisa: ${formatRupiah(ar.balanceAmount)}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            if (isChecked) {
                                OutlinedTextField(selectedAlloc[ar.id] ?: "", { selectedAlloc[ar.id] = it }, label = { Text("Alokasi") }, modifier = Modifier.width(140.dp), singleLine = true)
                            }
                        }
                    }
                }
                OutlinedTextField(customTotal, { customTotal = it }, label = { Text("Total Nominal Diterima (IDR)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            val allocs = custLedgers.mapNotNull { l ->
                val amt = selectedAlloc[l.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO
                if (amt > BigDecimal.ZERO) PaymentAllocationRequest(l.id, Money.of(amt)) else null
            }
            val giroOk = selectedMethod?.requiresClearing != true || (giroNo.isNotBlank() && giroDue.isNotBlank())
            NerpButton(
                "Posting Pembayaran AR",
                onClick = { onSubmit(custId, null, methodId, paymentDate, customTotal, refNo, giroNo, giroDue, bankName, notes, allocs) },
                enabled = state.blockingOverlayMessage == null && custId.isNotEmpty() && methodId.isNotEmpty() && allocs.isNotEmpty() && customTotal.isNotBlank() && giroOk,
                kind = ButtonKind.Primary,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun GiroActionModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onClear: (String) -> Unit,
    onBounce: (String, String) -> Unit,
) {
    val pending = state.recentCustomerPayments.filter { it.giroId != null && it.giroStatus == GiroStatus.PENDING }
    var giroId by remember(pending) { mutableStateOf(pending.firstOrNull()?.giroId ?: "") }
    var bounceReason by remember { mutableStateOf("Saldo rekening pelanggan tidak mencukupi") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Proses Kliring / Tolak Giro Pelanggan", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                if (pending.isNotEmpty()) {
                    NerpOptionRow("Giro Pending Sesi Ini", pending, pending.find { it.giroId == giroId }, { "${it.paymentNo} (${formatRupiah(it.totalAmount)})" }, { giroId = it.giroId ?: "" })
                }
                OutlinedTextField(giroId, { giroId = it }, label = { Text("Giro ID (UUID)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(bounceReason, { bounceReason = it }, label = { Text("Alasan Tolak (hanya untuk Bounce)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                NerpButton("Tolak (Bounce)", onClick = { onBounce(giroId, bounceReason); onDismiss() }, kind = ButtonKind.Danger, enabled = giroId.trim().isNotEmpty())
                NerpButton("Cairkan (Clear)", onClick = { onClear(giroId); onDismiss() }, kind = ButtonKind.Primary, enabled = giroId.trim().isNotEmpty())
            }
        },
        dismissButton = { NerpButton("Tutup", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

// =============================================================================
// Module 07: Account Payable (AP)
// =============================================================================

@Composable
fun PayableView(state: WorkspaceState, root: RootComponent) {
    val canPay = state.hasPermission(Permission.AP_PAYMENT_POST)

    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Row(
            Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text("Hutang Usaha (Account Payable & Payment Schedule)", style = MaterialTheme.typography.titleLarge)
                Text(
                    "Pelunasan multi-faktur pembelian ke supplier otomatis membentuk jurnal pengeluaran kas/bank.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (canPay) {
                NerpButton("+ Bayar Hutang AP", onClick = { root.setActiveOperationalModal("AP_PAYMENT") }, kind = ButtonKind.Primary, size = ButtonSize.Small, icon = NerpIcon.Kas.painter())
            }
        }

        OperationalStatusBanner(state.operationalStatusMessage)
        state.apAging?.let { AgingTiles(it) }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Payable) })
        }

        NerpDataGrid(
            items = state.apLedgers,
            loading = state.loadingData,
            emptyTitle = "Belum ada catatan hutang supplier",
            emptySubtitle = "Hutang terbentuk otomatis ketika Purchase Invoice lolos Three-Way Matching.",
            page = 1,
            totalPages = 1,
            totalItems = state.apLedgers.size.toLong(),
            onPageChange = {},
            header = {
                Text("Invoice / Jatuh Tempo", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                Text("Supplier", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Tagihan / Terbayar", Modifier.width(200.dp), style = MaterialTheme.typography.labelLarge)
                Text("Sisa Hutang", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(95.dp), style = MaterialTheme.typography.labelLarge)
                Text("Cetak", Modifier.width(80.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { ap ->
                Column(Modifier.width(190.dp)) {
                    Text(ap.invoiceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("JT: ${ap.dueDate}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text(ap.supplierName, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text("${formatRupiah(ap.originalAmount)} / ${formatRupiah(ap.paidAmount)}", Modifier.width(200.dp), style = NerpNumberStyle)
                Text(formatRupiah(ap.balanceAmount), Modifier.width(145.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                Box(Modifier.width(95.dp)) { NerpStatusBadge(ap.status.name, ledgerTone(ap.status)) }
                Box(Modifier.width(80.dp)) {
                    NerpButton("PDF PI", onClick = { root.printBusinessDocument(PrintableDocType.PURCHASE_INVOICE, ap.purchaseInvoiceId, ap.invoiceNo) }, kind = ButtonKind.Secondary, size = ButtonSize.Small)
                }
            },
        )
    }

    if (state.activeOperationalModal == "AP_PAYMENT") {
        CreateApPaymentModal(state = state, onDismiss = { root.setActiveOperationalModal(null) }, onSubmit = root::createSupplierPayment)
    }
}

@Composable
private fun CreateApPaymentModal(
    state: WorkspaceState,
    onDismiss: () -> Unit,
    onSubmit: (String, String, String, String, String, String, List<PaymentAllocationRequest>) -> Unit,
) {
    val openLedgers = remember(state.apLedgers) { state.apLedgers.filter { it.status != LedgerStatus.PAID && it.balanceAmount.isPositive } }
    val suppliersWithDebt = remember(openLedgers, state.suppliers) {
        val ids = openLedgers.map { it.supplierId }.toSet()
        state.suppliers.filter { it.id in ids }.ifEmpty { state.suppliers }
    }
    var supId by remember(suppliersWithDebt) { mutableStateOf(suppliersWithDebt.firstOrNull()?.id ?: "") }
    val supLedgers = remember(openLedgers, supId) { openLedgers.filter { it.supplierId == supId } }

    var methodId by remember(state.paymentMethods) { mutableStateOf(state.paymentMethods.firstOrNull()?.id ?: "") }
    var paymentDate by remember { mutableStateOf(LocalDate.now().toString()) }
    var refNo by remember { mutableStateOf("") }
    var notes by remember { mutableStateOf("") }

    val selectedAlloc = remember(supId) { mutableStateMapOf<String, String>() }
    val computedTotal = supLedgers.fold(BigDecimal.ZERO) { acc, l ->
        acc + (selectedAlloc[l.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO)
    }
    var customTotal by remember(supId, computedTotal) { mutableStateOf(if (computedTotal > BigDecimal.ZERO) computedTotal.stripTrailingZeros().toPlainString() else "") }

    AlertDialog(
        onDismissRequest = onDismiss,
        shape = NerpShapes.dialog,
        title = { Text("Bayar Hutang Supplier (AP)", style = MaterialTheme.typography.titleMedium) },
        text = {
            Column(Modifier.width(580.dp).heightIn(max = 520.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                if (!state.errorMessage.isNullOrBlank()) Text(state.errorMessage, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                NerpOptionRow("Supplier", suppliersWithDebt, suppliersWithDebt.find { it.id == supId }, { "${it.code} — ${it.name}" }, { supId = it.id }, emptyText = "Belum ada supplier dengan hutang aktif.")
                NerpOptionRow("Metode Pembayaran", state.paymentMethods, state.paymentMethods.find { it.id == methodId }, { "${it.code} — ${it.name}" }, { methodId = it.id })
                Row(horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
                    OutlinedTextField(paymentDate, { paymentDate = it }, label = { Text("Tanggal Bayar") }, modifier = Modifier.weight(1f), singleLine = true)
                    OutlinedTextField(refNo, { refNo = it }, label = { Text("No. Bukti Transfer") }, modifier = Modifier.weight(1f), singleLine = true)
                }
                HorizontalDivider()
                Text("Alokasi Faktur Hutang Terbuka (${supLedgers.size})", style = MaterialTheme.typography.labelLarge)
                if (supLedgers.isEmpty()) {
                    Text("Tidak ada faktur hutang terbuka untuk supplier ini.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                } else {
                    supLedgers.forEach { ap ->
                        val isChecked = selectedAlloc.containsKey(ap.id)
                        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(NerpSpace.xs)) {
                            Checkbox(
                                checked = isChecked,
                                onCheckedChange = { checked ->
                                    if (checked) selectedAlloc[ap.id] = ap.balanceAmount.toPlainDecimalString()
                                    else selectedAlloc.remove(ap.id)
                                },
                            )
                            Column(Modifier.weight(1f)) {
                                Text("${ap.invoiceNo} (JT ${ap.dueDate})", style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                                Text("Sisa: ${formatRupiah(ap.balanceAmount)}", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            if (isChecked) {
                                OutlinedTextField(selectedAlloc[ap.id] ?: "", { selectedAlloc[ap.id] = it }, label = { Text("Alokasi") }, modifier = Modifier.width(140.dp), singleLine = true)
                            }
                        }
                    }
                }
                OutlinedTextField(customTotal, { customTotal = it }, label = { Text("Total Nominal Dibayar (IDR)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                OutlinedTextField(notes, { notes = it }, label = { Text("Catatan (Opsional)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            val allocs = supLedgers.mapNotNull { l ->
                val amt = selectedAlloc[l.id]?.trim()?.toBigDecimalOrNull() ?: BigDecimal.ZERO
                if (amt > BigDecimal.ZERO) PaymentAllocationRequest(l.id, Money.of(amt)) else null
            }
            NerpButton(
                "Posting Pembayaran AP",
                onClick = { onSubmit(supId, methodId, paymentDate, customTotal, refNo, notes, allocs) },
                enabled = state.blockingOverlayMessage == null && supId.isNotEmpty() && methodId.isNotEmpty() && allocs.isNotEmpty() && customTotal.isNotBlank(),
                kind = ButtonKind.Primary,
            )
        },
        dismissButton = { NerpButton("Batal", onClick = onDismiss, kind = ButtonKind.Secondary) },
    )
}

@Composable
private fun OperationalStatusBanner(message: String?) {
    if (!message.isNullOrBlank()) {
        NerpCard(Modifier.fillMaxWidth()) {
            Text(
                text = message,
                modifier = Modifier.padding(NerpSpace.sm),
                style = MaterialTheme.typography.bodySmall,
                color = NerpThemeTokens.colors.success,
                fontWeight = FontWeight.Medium,
            )
        }
    }
}

@Composable
private fun AgingTiles(aging: AgingReportDto) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
        NerpMetricCard("Belum Jatuh Tempo", formatRupiah(aging.currentAmount), Modifier.weight(1f))
        NerpMetricCard("1–30 Hari", formatRupiah(aging.days1To30), Modifier.weight(1f))
        NerpMetricCard("31–60 Hari", formatRupiah(aging.days31To60), Modifier.weight(1f))
        NerpMetricCard("> 60 Hari", formatRupiah(aging.days61To90 + aging.over90Days), Modifier.weight(1f))
        NerpMetricCard("Total Outstanding", formatRupiah(aging.totalOutstanding), Modifier.weight(1.2f))
    }
}

private fun docStatusTone(status: DocumentStatus): BadgeTone = when (status) {
    DocumentStatus.APPROVED, DocumentStatus.POSTED -> BadgeTone.Success
    DocumentStatus.PENDING_APPROVAL, DocumentStatus.PARTIAL -> BadgeTone.Warning
    DocumentStatus.REJECTED, DocumentStatus.CANCELLED, DocumentStatus.REVERSED -> BadgeTone.Danger
    DocumentStatus.DRAFT -> BadgeTone.Neutral
}

private fun ledgerTone(status: LedgerStatus): BadgeTone = when (status) {
    LedgerStatus.PAID -> BadgeTone.Success
    LedgerStatus.PARTIAL -> BadgeTone.Warning
    LedgerStatus.OPEN -> BadgeTone.Info
}

