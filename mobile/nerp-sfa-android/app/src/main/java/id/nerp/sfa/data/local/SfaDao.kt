package id.nerp.sfa.data.local

import androidx.room.Dao
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import androidx.room.Transaction
import kotlinx.coroutines.flow.Flow

@Dao
interface SfaDao {
    // --- Read-Only Master Data Cache ---
    @Query("SELECT * FROM cached_customers ORDER BY name ASC")
    fun observeCustomers(): Flow<List<CachedCustomerEntity>>

    @Query("SELECT * FROM cached_products WHERE isActive = 1 ORDER BY name ASC")
    fun observeProducts(): Flow<List<CachedProductEntity>>

    @Query("SELECT * FROM cached_price_lists ORDER BY isDefault DESC, name ASC")
    fun observePriceLists(): Flow<List<CachedPriceListEntity>>

    @Query("SELECT * FROM cached_sync_policy WHERE id = 1")
    fun observePolicy(): Flow<CachedSyncPolicyEntity?>

    @Query("SELECT * FROM cached_sync_policy WHERE id = 1")
    suspend fun getPolicy(): CachedSyncPolicyEntity?

    @Query("DELETE FROM cached_customers")
    suspend fun clearCustomers()

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun insertCustomers(items: List<CachedCustomerEntity>)

    @Transaction
    suspend fun replaceCustomers(items: List<CachedCustomerEntity>) {
        clearCustomers()
        insertCustomers(items)
    }

    @Query("DELETE FROM cached_products")
    suspend fun clearProducts()

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun insertProducts(items: List<CachedProductEntity>)

    @Transaction
    suspend fun replaceProducts(items: List<CachedProductEntity>) {
        clearProducts()
        insertProducts(items)
    }

    @Query("DELETE FROM cached_price_lists")
    suspend fun clearPriceLists()

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun insertPriceLists(items: List<CachedPriceListEntity>)

    @Transaction
    suspend fun replacePriceLists(items: List<CachedPriceListEntity>) {
        clearPriceLists()
        insertPriceLists(items)
    }

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun savePolicy(policy: CachedSyncPolicyEntity)

    // --- Durable Outbox Queue ---
    @Query("SELECT COALESCE(MAX(localSequence), 0) FROM outbox_events")
    suspend fun getMaxLocalSequence(): Long

    @Insert(onConflict = OnConflictStrategy.ABORT)
    suspend fun insertOutboxEvent(event: OutboxEventEntity)

    @Query("SELECT * FROM outbox_events ORDER BY localSequence DESC")
    fun observeAllOutboxEvents(): Flow<List<OutboxEventEntity>>

    @Query("SELECT * FROM outbox_events WHERE syncStatus = 'PENDING' ORDER BY localSequence ASC")
    suspend fun listPendingOutboxEventsAsc(): List<OutboxEventEntity>

    @Query(
        """
        UPDATE outbox_events
        SET syncStatus = :status,
            serverReason = :reason,
            conflictTicketId = :conflictTicketId
        WHERE clientEventId = :clientEventId
        """
    )
    suspend fun updateOutboxOutcome(
        clientEventId: String,
        status: String,
        reason: String?,
        conflictTicketId: String?
    )
}
