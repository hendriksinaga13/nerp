package id.nerp.desktop.infrastructure

import app.cash.sqldelight.driver.jdbc.sqlite.JdbcSqliteDriver
import id.nerp.desktop.local.NerpLocalDatabase
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.WarehouseDto
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.io.File
import java.util.UUID

/**
 * Penyimpanan lokal berbasis SQLDelight/SQLite untuk cache master data terkontrol,
 * antrean outbox sinkronisasi offline, log sinkronisasi, dan preferensi tema desktop.
 */
class LocalCacheStore(
    private val driver: JdbcSqliteDriver,
) : AutoCloseable {

    private val db: NerpLocalDatabase = NerpLocalDatabase(driver)
    private val queries = db.nerpLocalQueries
    private val json = Json { ignoreUnknownKeys = true; encodeDefaults = true }

    fun saveBranches(branches: List<BranchDto>) {
        val now = System.currentTimeMillis()
        queries.transaction {
            queries.clearBranches()
            branches.forEach { b ->
                queries.upsertBranch(
                    id = b.id,
                    code = b.code,
                    name = b.name,
                    address = b.address,
                    phone = b.phone,
                    is_head_office = if (b.isHeadOffice) 1L else 0L,
                    is_active = if (b.isActive) 1L else 0L,
                    version = b.version,
                    synced_at_epoch_ms = now,
                )
            }
            queries.insertSyncLog(
                id = UUID.randomUUID().toString(),
                direction = "PULL",
                entity_type = "BRANCHES",
                status = "SUCCESS",
                detail = "Tersinkron ${branches.size} cabang ke cache lokal.",
                occurred_at_epoch_ms = now,
            )
        }
    }

    fun getCachedBranches(): List<BranchDto> = queries.selectAllBranches().executeAsList().map { r ->
        BranchDto(
            id = r.id,
            code = r.code,
            name = r.name,
            address = r.address,
            phone = r.phone,
            isHeadOffice = r.is_head_office != 0L,
            isActive = r.is_active != 0L,
            version = r.version,
        )
    }

    fun saveProducts(products: List<ProductDto>) {
        val now = System.currentTimeMillis()
        queries.transaction {
            queries.clearProducts()
            products.forEach { p ->
                queries.upsertProduct(p.id, p.sku, p.name, json.encodeToString(p), now)
            }
            queries.insertSyncLog(
                UUID.randomUUID().toString(), "PULL", "PRODUCTS", "SUCCESS",
                "Tersinkron ${products.size} produk ke cache lokal.", now,
            )
        }
    }

    fun getCachedProducts(): List<ProductDto> =
        queries.selectAllProducts().executeAsList().map { json.decodeFromString(it) }

    fun saveCustomers(customers: List<CustomerDto>) {
        val now = System.currentTimeMillis()
        queries.transaction {
            queries.clearCustomers()
            customers.forEach { c ->
                queries.upsertCustomer(c.id, c.code, c.name, c.branchId, json.encodeToString(c), now)
            }
            queries.insertSyncLog(
                UUID.randomUUID().toString(), "PULL", "CUSTOMERS", "SUCCESS",
                "Tersinkron ${customers.size} pelanggan ke cache lokal.", now,
            )
        }
    }

    fun getCachedCustomers(): List<CustomerDto> =
        queries.selectAllCustomers().executeAsList().map { json.decodeFromString(it) }

    fun saveWarehouses(warehouses: List<WarehouseDto>) {
        val now = System.currentTimeMillis()
        queries.transaction {
            queries.clearWarehouses()
            warehouses.forEach { w ->
                queries.upsertWarehouse(w.id, w.branchId, w.code, w.name, json.encodeToString(w), now)
            }
        }
    }

    fun getCachedWarehouses(): List<WarehouseDto> =
        queries.selectAllWarehouses().executeAsList().map { json.decodeFromString(it) }

    fun saveChartOfAccounts(accounts: List<ChartOfAccountDto>) {
        val now = System.currentTimeMillis()
        queries.transaction {
            queries.clearCoa()
            accounts.forEach { a ->
                queries.upsertCoa(a.id, a.code, a.name, json.encodeToString(a), now)
            }
        }
    }

    fun getCachedChartOfAccounts(): List<ChartOfAccountDto> =
        queries.selectAllCoa().executeAsList().map { json.decodeFromString(it) }

    data class OutboxRecord(
        val id: String,
        val idempotencyKey: String,
        val entityType: String,
        val payloadJson: String,
        val status: String,
        val errorMessage: String?,
        val createdAtEpochMs: Long,
    )

    data class SyncLogRecord(
        val id: String,
        val direction: String,
        val entityType: String,
        val status: String,
        val detail: String,
        val occurredAtEpochMs: Long,
    )

    fun enqueueOfflineOperation(idempotencyKey: String, entityType: String, payloadJson: String): String {
        val id = UUID.randomUUID().toString()
        val now = System.currentTimeMillis()
        queries.insertOutbox(
            id = id,
            idempotency_key = idempotencyKey,
            entity_type = entityType,
            payload_json = payloadJson,
            status = "PENDING_SYNC",
            error_message = null,
            created_at_epoch_ms = now,
            updated_at_epoch_ms = now,
        )
        return id
    }

    fun getPendingOutboxItems(): List<OutboxRecord> = queries.selectPendingOutbox().executeAsList().map { r ->
        OutboxRecord(
            id = r.id,
            idempotencyKey = r.idempotency_key,
            entityType = r.entity_type,
            payloadJson = r.payload_json,
            status = r.status,
            errorMessage = r.error_message,
            createdAtEpochMs = r.created_at_epoch_ms,
        )
    }

    fun updateOutboxStatus(id: String, status: String, errorMessage: String? = null) {
        queries.updateOutboxStatus(
            status = status,
            error_message = errorMessage,
            updated_at_epoch_ms = System.currentTimeMillis(),
            id = id,
        )
    }

    fun appendSyncLog(direction: String, entityType: String, status: String, detail: String) {
        queries.insertSyncLog(
            id = UUID.randomUUID().toString(),
            direction = direction,
            entity_type = entityType,
            status = status,
            detail = detail,
            occurred_at_epoch_ms = System.currentTimeMillis(),
        )
    }

    fun getRecentSyncLogs(limit: Long = 50L): List<SyncLogRecord> =
        queries.selectRecentSyncLogs(limit).executeAsList().map { r ->
            SyncLogRecord(
                id = r.id,
                direction = r.direction,
                entityType = r.entity_type,
                status = r.status,
                detail = r.detail,
                occurredAtEpochMs = r.occurred_at_epoch_ms,
            )
        }

    fun countPendingSync(): Long = queries.countPendingOutbox().executeAsOne()

    fun getPreference(key: String): String? =
        queries.getPreference(key).executeAsOneOrNull()

    fun setPreference(key: String, value: String) {
        queries.setPreference(key, value)
    }

    fun isDarkThemePreferred(): Boolean =
        getPreference("dark_theme") == "true"

    fun setDarkThemePreferred(dark: Boolean) {
        setPreference("dark_theme", dark.toString())
    }

    override fun close() {
        driver.close()
    }

    companion object {
        fun openDefault(): LocalCacheStore {
            val dir = File(System.getProperty("user.home"), ".nerp")
            if (!dir.exists()) dir.mkdirs()
            val dbFile = File(dir, "nerp_local_cache_v2.db")
            val isNew = !dbFile.exists()
            val driver = JdbcSqliteDriver("jdbc:sqlite:${dbFile.absolutePath}")
            if (isNew) {
                NerpLocalDatabase.Schema.create(driver)
            }
            return LocalCacheStore(driver)
        }

        fun openInMemory(): LocalCacheStore {
            val driver = JdbcSqliteDriver(JdbcSqliteDriver.IN_MEMORY)
            NerpLocalDatabase.Schema.create(driver)
            return LocalCacheStore(driver)
        }
    }
}
