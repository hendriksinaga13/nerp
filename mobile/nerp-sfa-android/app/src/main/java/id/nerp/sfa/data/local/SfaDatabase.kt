package id.nerp.sfa.data.local

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase

@Database(
    entities = [
        CachedCustomerEntity::class,
        CachedProductEntity::class,
        CachedPriceListEntity::class,
        CachedSyncPolicyEntity::class,
        OutboxEventEntity::class
    ],
    version = 1,
    exportSchema = false
)
abstract class SfaDatabase : RoomDatabase() {
    abstract fun sfaDao(): SfaDao

    companion object {
        @Volatile
        private var instance: SfaDatabase? = null

        fun getInstance(context: Context): SfaDatabase =
            instance ?: synchronized(this) {
                instance ?: Room.databaseBuilder(
                    context.applicationContext,
                    SfaDatabase::class.java,
                    "nerp_sfa_v3.db"
                ).build().also { instance = it }
            }
    }
}
