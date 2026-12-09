package id.nerp.desktop.presentation

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.application.SidebarModule
import id.nerp.desktop.application.WorkspaceState
import id.nerp.shared.domain.DocumentStatus
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.AgingReportDto
import id.nerp.shared.dto.LedgerStatus
import id.nerp.ui.components.BadgeTone
import id.nerp.ui.components.ButtonKind
import id.nerp.ui.components.ButtonSize
import id.nerp.ui.components.NerpButton
import id.nerp.ui.components.NerpCard
import id.nerp.ui.components.NerpDataGrid
import id.nerp.ui.components.NerpErrorBanner
import id.nerp.ui.components.NerpStatusBadge
import id.nerp.ui.theme.NerpNumberStyle
import id.nerp.ui.theme.NerpSpace

@Composable
fun InventoryView(state: WorkspaceState, root: RootComponent) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Text("Persediaan & Gudang (Inventory Ledger FEFO/FIFO)", style = MaterialTheme.typography.titleLarge)

        state.inventorySummary?.let { s ->
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
                MetricTile("Total On-Hand (Base)", s.totalOnHandBaseQty, Modifier.weight(1f))
                MetricTile("Stok Ter-reservasi", s.totalReservedBaseQty, Modifier.weight(1f))
                MetricTile("Stok Tersedia", s.totalAvailableBaseQty, Modifier.weight(1f))
                MetricTile("Nilai Persediaan", "Rp ${s.totalValuationAmount.toPlainDecimalString()}", Modifier.weight(1.3f))
            }
        }

        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Inventory) })
        }

        NerpDataGrid(
            items = state.stockBatches,
            loading = state.loadingData,
            emptyTitle = "Belum ada batch stok di gudang",
            emptySubtitle = "Stok akan otomatis bertambah saat Goods Receiving atau Stock Adjustment diposting melalui Inventory Ledger.",
            page = 1,
            totalPages = 1,
            totalItems = state.stockBatches.size.toLong(),
            onPageChange = {},
            header = {
                Text("Gudang / Batch", Modifier.width(170.dp), style = MaterialTheme.typography.labelLarge)
                Text("Produk", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Expired", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
                Text("On-Hand / Res / Avail", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                Text("Nilai Stok", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { b ->
                Column(Modifier.width(170.dp)) {
                    Text(b.warehouseCode, style = MaterialTheme.typography.bodyMedium, fontWeight = FontWeight.SemiBold)
                    Text(b.batchNo, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Column(Modifier.weight(1f)) {
                    Text(b.productName, style = MaterialTheme.typography.bodyMedium)
                    Text(b.productSku, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text(b.expiredDate ?: "-", Modifier.width(110.dp), style = NerpNumberStyle)
                Text("${b.onHandQty} / ${b.reservedQty} / ${b.availableQty}", Modifier.width(190.dp), style = NerpNumberStyle)
                Text("Rp ${b.valuationAmount.toPlainDecimalString()}", Modifier.width(150.dp), style = NerpNumberStyle)
            },
        )
    }
}

@Composable
fun PurchasingView(state: WorkspaceState, root: RootComponent) {
    val canApprove = state.user.isSuperAdmin || Permission.PURCHASING_ORDER_APPROVE.code in state.user.permissions
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Text("Pengadaan & Pembelian (P2P + Three-Way Matching)", style = MaterialTheme.typography.titleLarge)
        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Purchasing) })
        }

        NerpDataGrid(
            items = state.purchaseOrders,
            loading = state.loadingData,
            emptyTitle = "Belum ada Purchase Order",
            emptySubtitle = "Pesanan pembelian dan status penerimaan parsial/penuh tampil di sini.",
            page = 1,
            totalPages = 1,
            totalItems = state.purchaseOrders.size.toLong(),
            onPageChange = {},
            header = {
                Text("No PO / Tanggal", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                Text("Supplier", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Total", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(140.dp), style = MaterialTheme.typography.labelLarge)
                Text("Aksi", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { po ->
                Column(Modifier.width(190.dp)) {
                    Text(po.poNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text(po.orderDate, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text("${po.supplierName} (${po.items.size} item)", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text("Rp ${po.grandTotal.toPlainDecimalString()}", Modifier.width(160.dp), style = NerpNumberStyle)
                Box(Modifier.width(140.dp)) { NerpStatusBadge(po.status.name, docStatusTone(po.status)) }
                Box(Modifier.width(110.dp)) {
                    if (po.status == DocumentStatus.PENDING_APPROVAL && canApprove) {
                        NerpButton("Setujui", onClick = { root.approvePurchaseOrder(po.id) }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                    }
                }
            },
        )
    }
}

@Composable
fun SalesView(state: WorkspaceState, root: RootComponent) {
    val canApprove = state.user.isSuperAdmin || Permission.SALES_ORDER_APPROVE.code in state.user.permissions
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Text("Penjualan & Distribusi (SO / Taking Order / Canvas)", style = MaterialTheme.typography.titleLarge)
        if (state.errorMessage != null) {
            NerpErrorBanner(state.errorMessage, onRetry = { root.refreshOperationalModule(SidebarModule.Sales) })
        }

        NerpDataGrid(
            items = state.salesOrders,
            loading = state.loadingData,
            emptyTitle = "Belum ada Sales Order",
            emptySubtitle = "Pesanan penjualan beserta status kredit dan reservasi stok FEFO tampil di sini.",
            page = 1,
            totalPages = 1,
            totalItems = state.salesOrders.size.toLong(),
            onPageChange = {},
            header = {
                Text("No SO / Tipe", Modifier.width(195.dp), style = MaterialTheme.typography.labelLarge)
                Text("Pelanggan", Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
                Text("Grand Total", Modifier.width(160.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(145.dp), style = MaterialTheme.typography.labelLarge)
                Text("Aksi", Modifier.width(110.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { so ->
                Column(Modifier.width(195.dp)) {
                    Text(so.soNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("${so.orderType.name} • ${so.orderDate}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Column(Modifier.weight(1f)) {
                    Text(so.customerName, style = MaterialTheme.typography.bodyMedium)
                    so.creditApprovalReason?.let {
                        Text(it, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                    }
                }
                Text("Rp ${so.grandTotal.toPlainDecimalString()}", Modifier.width(160.dp), style = NerpNumberStyle)
                Box(Modifier.width(145.dp)) { NerpStatusBadge(so.status.name, docStatusTone(so.status)) }
                Box(Modifier.width(110.dp)) {
                    if (so.status == DocumentStatus.PENDING_APPROVAL && canApprove) {
                        NerpButton("Approve", onClick = { root.approveSalesOrder(so.id) }, kind = ButtonKind.Accent, size = ButtonSize.Small)
                    }
                }
            },
        )
    }
}

@Composable
fun ReceivableView(state: WorkspaceState, root: RootComponent) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Text("Piutang Usaha (Account Receivable & Aging)", style = MaterialTheme.typography.titleLarge)
        state.arAging?.let { AgingTiles(it) }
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
                Text("Tagihan / Terbayar", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                Text("Sisa Piutang", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { ar ->
                Column(Modifier.width(190.dp)) {
                    Text(ar.invoiceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("JT: ${ar.dueDate}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text(ar.customerName, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text("Rp ${ar.originalAmount.toPlainDecimalString()} / ${ar.paidAmount.toPlainDecimalString()}", Modifier.width(190.dp), style = NerpNumberStyle)
                Text("Rp ${ar.balanceAmount.toPlainDecimalString()}", Modifier.width(150.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                Box(Modifier.width(100.dp)) { NerpStatusBadge(ar.status.name, ledgerTone(ar.status)) }
            },
        )
    }
}

@Composable
fun PayableView(state: WorkspaceState, root: RootComponent) {
    Column(Modifier.fillMaxSize(), verticalArrangement = Arrangement.spacedBy(NerpSpace.md)) {
        Text("Hutang Usaha (Account Payable & Payment Schedule)", style = MaterialTheme.typography.titleLarge)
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
                Text("Tagihan / Terbayar", Modifier.width(190.dp), style = MaterialTheme.typography.labelLarge)
                Text("Sisa Hutang", Modifier.width(150.dp), style = MaterialTheme.typography.labelLarge)
                Text("Status", Modifier.width(100.dp), style = MaterialTheme.typography.labelLarge)
            },
            rowContent = { ap ->
                Column(Modifier.width(190.dp)) {
                    Text(ap.invoiceNo, style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                    Text("JT: ${ap.dueDate}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Text(ap.supplierName, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
                Text("Rp ${ap.originalAmount.toPlainDecimalString()} / ${ap.paidAmount.toPlainDecimalString()}", Modifier.width(190.dp), style = NerpNumberStyle)
                Text("Rp ${ap.balanceAmount.toPlainDecimalString()}", Modifier.width(150.dp), style = NerpNumberStyle, fontWeight = FontWeight.SemiBold)
                Box(Modifier.width(100.dp)) { NerpStatusBadge(ap.status.name, ledgerTone(ap.status)) }
            },
        )
    }
}

@Composable
private fun AgingTiles(aging: AgingReportDto) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(NerpSpace.sm)) {
        MetricTile("Belum Jatuh Tempo", "Rp ${aging.currentAmount.toPlainDecimalString()}", Modifier.weight(1f))
        MetricTile("1–30 Hari", "Rp ${aging.days1To30.toPlainDecimalString()}", Modifier.weight(1f))
        MetricTile("31–60 Hari", "Rp ${aging.days31To60.toPlainDecimalString()}", Modifier.weight(1f))
        MetricTile("> 60 Hari", "Rp ${(aging.days61To90 + aging.over90Days).toPlainDecimalString()}", Modifier.weight(1f))
        MetricTile("Total Outstanding", "Rp ${aging.totalOutstanding.toPlainDecimalString()}", Modifier.weight(1.2f))
    }
}

@Composable
private fun MetricTile(label: String, value: String, modifier: Modifier = Modifier) {
    NerpCard(modifier = modifier) {
        Column(Modifier.padding(NerpSpace.md), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(label, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text(value, style = NerpNumberStyle, fontWeight = FontWeight.Bold)
        }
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
