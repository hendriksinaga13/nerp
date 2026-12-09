package id.nerp.desktop.infrastructure

import app.cash.sqldelight.driver.jdbc.sqlite.JdbcSqliteDriver
import id.nerp.desktop.local.NerpLocalDatabase
import id.nerp.shared.dto.BranchDto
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

    fun countPendingSync(): Long = queries.countPendingOutbox().executeAsOne()

    fun isDarkThemePreferred(): Boolean =
        queries.getPreference("dark_theme").executeAsOneOrNull() == "true"

    fun setDarkThemePreferred(dark: Boolean) {
        queries.setPreference("dark_theme", dark.toString())
    }

    override fun close() {
        driver.close()
    }

    companion object {
        fun openDefault(): LocalCacheStore {
            val dir = File(System.getProperty("user.home"), ".nerp")
            if (!dir.exists()) dir.mkdirs()
            val dbFile = File(dir, "nerp_local_cache.db")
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
