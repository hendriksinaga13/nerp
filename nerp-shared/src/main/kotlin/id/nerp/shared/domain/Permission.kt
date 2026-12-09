package id.nerp.shared.domain

import kotlinx.serialization.Serializable

/**
 * Daftar izin granular NERP mengikuti pola `<module>:<resource>:<action>`.
 * Ditegakkan secara wajib di sisi backend server dan digunakan untuk kontrol visibilitas UI desktop.
 */
@Serializable
enum class Permission(val code: String, val module: String, val description: String) {
    // Module 01: Executive Dashboard
    DASHBOARD_EXECUTIVE_VIEW("dashboard:executive:view", "DASHBOARD", "Melihat dashboard eksekutif"),

    // Module 02: Master Data
    MASTER_PRODUCT_VIEW("master:product:view", "MASTER", "Melihat data produk"),
    MASTER_PRODUCT_CREATE("master:product:create", "MASTER", "Membuat data produk"),
    MASTER_PRODUCT_EDIT("master:product:edit", "MASTER", "Mengubah data produk"),
    MASTER_PRODUCT_DELETE("master:product:delete", "MASTER", "Menonaktifkan data produk"),
    MASTER_CUSTOMER_VIEW("master:customer:view", "MASTER", "Melihat data pelanggan"),
    MASTER_CUSTOMER_MANAGE("master:customer:manage", "MASTER", "Mengelola data pelanggan"),
    MASTER_SUPPLIER_VIEW("master:supplier:view", "MASTER", "Melihat data pemasok"),
    MASTER_SUPPLIER_MANAGE("master:supplier:manage", "MASTER", "Mengelola data pemasok"),
    MASTER_COA_VIEW("master:coa:view", "MASTER", "Melihat Chart of Accounts"),
    MASTER_COA_MANAGE("master:coa:manage", "MASTER", "Mengelola Chart of Accounts"),

    // Module 03: Procurement & Purchasing
    PURCHASING_ORDER_VIEW("purchasing:order:view", "PURCHASING", "Melihat pesanan pembelian"),
    PURCHASING_ORDER_CREATE("purchasing:order:create", "PURCHASING", "Membuat PR/PO"),
    PURCHASING_ORDER_APPROVE("purchasing:order:approve", "PURCHASING", "Menyetujui PO"),
    PURCHASING_INVOICE_POST("purchasing:invoice:post", "PURCHASING", "Memposting faktur pembelian"),

    // Module 04: Inventory & Warehouse
    INVENTORY_STOCK_VIEW("inventory:stock:view", "INVENTORY", "Melihat stok & kartu stok"),
    INVENTORY_MUTATION_POST("inventory:mutation:post", "INVENTORY", "Memposting mutasi/transfer/opname stok"),

    // Module 05: Sales Management
    SALES_ORDER_VIEW("sales:order:view", "SALES", "Melihat pesanan & faktur penjualan"),
    SALES_ORDER_CREATE("sales:order:create", "SALES", "Membuat pesanan penjualan"),
    SALES_ORDER_APPROVE("sales:order:approve", "SALES", "Menyetujui penjualan & override kredit"),
    SALES_INVOICE_POST("sales:invoice:post", "SALES", "Memposting faktur penjualan"),
    SALES_INVOICE_CANCEL("sales:invoice:cancel", "SALES", "Membatalkan/retur faktur penjualan"),

    // Module 06 & 07: AR & AP
    AR_RECEIVABLE_VIEW("ar:receivable:view", "AR", "Melihat piutang & aging"),
    AR_PAYMENT_POST("ar:payment:post", "AR", "Memposting penerimaan pembayaran pelanggan"),
    AP_PAYABLE_VIEW("ap:payable:view", "AP", "Melihat hutang & jadwal bayar"),
    AP_PAYMENT_POST("ap:payment:post", "AP", "Memposting pembayaran pemasok"),

    // Module 08: Finance & Accounting
    FINANCE_JOURNAL_VIEW("finance:journal:view", "FINANCE", "Melihat jurnal & buku besar"),
    FINANCE_JOURNAL_POST("finance:journal:post", "FINANCE", "Memposting jurnal umum & kas/bank"),
    FINANCE_PERIOD_CLOSE("finance:period:close", "FINANCE", "Melakukan closing periode akuntansi"),

    // Module 09, 10, 11: KPI, HRM, Reporting
    KPI_SALES_VIEW("kpi:sales:view", "KPI", "Melihat KPI & performa salesman"),
    HRM_EMPLOYEE_VIEW("hrm:employee:view", "HRM", "Melihat data karyawan"),
    HRM_EMPLOYEE_MANAGE("hrm:employee:manage", "HRM", "Mengelola data karyawan & payroll"),
    REPORT_VIEW("report:all:view", "REPORT", "Melihat laporan manajemen"),
    REPORT_EXPORT("report:all:export", "REPORT", "Mengekspor laporan Excel/PDF"),

    // Module 12: System Administration
    ADMIN_USER_VIEW("admin:user:view", "ADMIN", "Melihat daftar pengguna"),
    ADMIN_USER_CREATE("admin:user:create", "ADMIN", "Membuat akun pengguna"),
    ADMIN_USER_EDIT("admin:user:edit", "ADMIN", "Mengubah akun & status pengguna"),
    ADMIN_ROLE_VIEW("admin:role:view", "ADMIN", "Melihat daftar role & hak akses"),
    ADMIN_ROLE_MANAGE("admin:role:manage", "ADMIN", "Mengelola role & hak akses"),
    ADMIN_BRANCH_VIEW("admin:branch:view", "ADMIN", "Melihat daftar cabang"),
    ADMIN_BRANCH_CREATE("admin:branch:create", "ADMIN", "Menambah cabang baru"),
    ADMIN_BRANCH_EDIT("admin:branch:edit", "ADMIN", "Mengubah data cabang"),
    ADMIN_AUDIT_VIEW("admin:audit:view", "ADMIN", "Melihat audit log sistem"),
    ADMIN_SYSTEM_CONFIG("admin:system:config", "ADMIN", "Mengelola konfigurasi, backup, & lisensi"),
    ;

    companion object {
        private val byCode = entries.associateBy { it.code }
        fun fromCode(code: String): Permission? = byCode[code]
    }
}
