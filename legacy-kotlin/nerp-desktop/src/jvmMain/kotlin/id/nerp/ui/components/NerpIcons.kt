package id.nerp.ui.components

import androidx.compose.foundation.layout.size
import androidx.compose.material3.Icon
import androidx.compose.material3.LocalContentColor
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.painter.Painter
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import id.nerp.desktop.resources.Res
import id.nerp.desktop.resources.ic_audit
import id.nerp.desktop.resources.ic_cabang
import id.nerp.desktop.resources.ic_cari
import id.nerp.desktop.resources.ic_cetak
import id.nerp.desktop.resources.ic_coa
import id.nerp.desktop.resources.ic_dark_mode
import id.nerp.desktop.resources.ic_dashboard
import id.nerp.desktop.resources.ic_divisi
import id.nerp.desktop.resources.ic_edit
import id.nerp.desktop.resources.ic_ekspor
import id.nerp.desktop.resources.ic_filter
import id.nerp.desktop.resources.ic_gudang
import id.nerp.desktop.resources.ic_hapus
import id.nerp.desktop.resources.ic_hutang
import id.nerp.desktop.resources.ic_kas
import id.nerp.desktop.resources.ic_kategori
import id.nerp.desktop.resources.ic_keluar
import id.nerp.desktop.resources.ic_laporan
import id.nerp.desktop.resources.ic_light_mode
import id.nerp.desktop.resources.ic_lisensi
import id.nerp.desktop.resources.ic_notifikasi
import id.nerp.desktop.resources.ic_pelanggan
import id.nerp.desktop.resources.ic_pembelian
import id.nerp.desktop.resources.ic_pengaturan
import id.nerp.desktop.resources.ic_penjualan
import id.nerp.desktop.resources.ic_peringatan
import id.nerp.desktop.resources.ic_piutang
import id.nerp.desktop.resources.ic_produk
import id.nerp.desktop.resources.ic_promo
import id.nerp.desktop.resources.ic_refresh
import id.nerp.desktop.resources.ic_rute
import id.nerp.desktop.resources.ic_salesman
import id.nerp.desktop.resources.ic_satuan
import id.nerp.desktop.resources.ic_simpan
import id.nerp.desktop.resources.ic_sinkron
import id.nerp.desktop.resources.ic_stok
import id.nerp.desktop.resources.ic_sukses
import id.nerp.desktop.resources.ic_supplier
import id.nerp.desktop.resources.ic_tambah
import id.nerp.desktop.resources.ic_target
import id.nerp.desktop.resources.ic_tutup
import id.nerp.desktop.resources.ic_user
import org.jetbrains.compose.resources.DrawableResource
import org.jetbrains.compose.resources.painterResource

/**
 * Seluruh 31 ikon dari nerp-design.zip + 7 ikon Phase 2 + 4 ikon Master Data Phase 3 (total 42 ikon).
 */
enum class NerpIcon(val resource: DrawableResource) {
    // Menu utama (existing)
    Dashboard(Res.drawable.ic_dashboard),
    Produk(Res.drawable.ic_produk),
    Stok(Res.drawable.ic_stok),
    Gudang(Res.drawable.ic_gudang),
    Penjualan(Res.drawable.ic_penjualan),
    Pembelian(Res.drawable.ic_pembelian),
    Piutang(Res.drawable.ic_piutang),
    Hutang(Res.drawable.ic_hutang),
    Kas(Res.drawable.ic_kas),
    Laporan(Res.drawable.ic_laporan),
    Pelanggan(Res.drawable.ic_pelanggan),
    Supplier(Res.drawable.ic_supplier),
    Salesman(Res.drawable.ic_salesman),
    Rute(Res.drawable.ic_rute),
    Promo(Res.drawable.ic_promo),
    Target(Res.drawable.ic_target),
    Pengaturan(Res.drawable.ic_pengaturan),
    Lisensi(Res.drawable.ic_lisensi),

    // Menu & sistem tambahan (Phase 2 & Phase 3)
    Cabang(Res.drawable.ic_cabang),
    User(Res.drawable.ic_user),
    Audit(Res.drawable.ic_audit),
    Notifikasi(Res.drawable.ic_notifikasi),
    Kategori(Res.drawable.ic_kategori),
    Coa(Res.drawable.ic_coa),
    Satuan(Res.drawable.ic_satuan),
    Divisi(Res.drawable.ic_divisi),

    // Aksi
    Cari(Res.drawable.ic_cari),
    Tambah(Res.drawable.ic_tambah),
    Simpan(Res.drawable.ic_simpan),
    Cetak(Res.drawable.ic_cetak),
    Edit(Res.drawable.ic_edit),
    Hapus(Res.drawable.ic_hapus),
    Filter(Res.drawable.ic_filter),
    Ekspor(Res.drawable.ic_ekspor),
    Sinkron(Res.drawable.ic_sinkron),
    Refresh(Res.drawable.ic_refresh),
    DarkMode(Res.drawable.ic_dark_mode),
    LightMode(Res.drawable.ic_light_mode),
    Tutup(Res.drawable.ic_tutup),
    Keluar(Res.drawable.ic_keluar),

    // Status
    Sukses(Res.drawable.ic_sukses),
    Peringatan(Res.drawable.ic_peringatan),
}

@Composable
fun NerpIcon.painter(): Painter = painterResource(resource)

@Composable
fun NerpIconView(
    icon: NerpIcon,
    modifier: Modifier = Modifier,
    size: Dp = 20.dp,
    tint: Color = LocalContentColor.current,
    description: String? = null,
) {
    Icon(
        painter = icon.painter(),
        contentDescription = description,
        modifier = modifier.size(size),
        tint = tint,
    )
}
