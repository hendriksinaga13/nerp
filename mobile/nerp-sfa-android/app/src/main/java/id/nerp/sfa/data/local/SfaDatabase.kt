package id.nerp.sfa.data.local

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

@Database(
    entities = [
        CachedCustomerEntity::class,
        CachedProductEntity::class,
        CachedPriceListEntity::class,
        CachedSyncPolicyEntity::class,
        OutboxEventEntity::class
    ],
    version = 2,
    exportSchema = false
)
abstract class SfaDatabase : RoomDatabase() {
    abstract fun sfaDao(): SfaDao

    companion object {
        @Volatile
        private var instance: SfaDatabase? = null

        /**
         * Preserves offline outbox_events intact when upgrading from schema v1 -> v2.
         */
        val MIGRATION_1_2: Migration = object : Migration(1, 2) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL("ALTER TABLE cached_products ADD COLUMN standardPriceStr TEXT NOT NULL DEFAULT '0.00'")
            }
        }

        fun getInstance(context: Context): SfaDatabase =
            instance ?: synchronized(this) {
                instance ?: Room.databaseBuilder(
                    context.applicationContext,
                    SfaDatabase::class.java,
                    "nerp_sfa_v3.db"
                )
                    .addMigrations(MIGRATION_1_2)
                    .build()
                    .also { instance = it }
            }
    }
}
