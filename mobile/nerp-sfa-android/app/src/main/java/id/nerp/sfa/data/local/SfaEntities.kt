package id.nerp.sfa.data.local

import androidx.room.Entity
import androidx.room.Index
import androidx.room.PrimaryKey

@Entity(tableName = "cached_customers")
data class CachedCustomerEntity(
    @PrimaryKey val id: String,
    val code: String,
    val name: String,
    val creditLimitStr: String,
    val paymentTermsDays: Int,
    val syncedAtUtc: String
)

@Entity(tableName = "cached_products")
data class CachedProductEntity(
    @PrimaryKey val id: String,
    val sku: String,
    val name: String,
    val baseUomId: String,
    val standardPriceStr: String = "0.00",
    val isActive: Boolean,
    val syncedAtUtc: String
)

@Entity(tableName = "cached_price_lists")
data class CachedPriceListEntity(
    @PrimaryKey val id: String,
    val code: String,
    val name: String,
    val currencyCode: String,
    val isDefault: Boolean,
    val syncedAtUtc: String
)

@Entity(tableName = "cached_sync_policy")
data class CachedSyncPolicyEntity(
    @PrimaryKey val id: Int = 1,
    val maxOfflineGraceHours: Int,
    val maxOfflineOrderExposureStr: String,
    val updatedAtUtc: String
)

@Entity(
    tableName = "outbox_events",
    indices = [
        Index(value = ["localSequence"], unique = true),
        Index(value = ["syncStatus"])
    ]
)
data class OutboxEventEntity(
    @PrimaryKey val clientEventId: String,
    val localSequence: Long,
    val commandType: String,
    val summaryLabel: String,
    val payloadJson: String,
    val monetaryAmountStr: String,
    val clientCreatedAtUtc: String,
    val syncStatus: String,
    val serverReason: String? = null,
    val conflictTicketId: String? = null
)
