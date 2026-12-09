package id.nerp.server.infrastructure.persistence

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.server.domain.TransactionManager
import id.nerp.server.infrastructure.config.ServerConfig
import io.github.oshai.kotlinlogging.KotlinLogging
import org.flywaydb.core.Flyway
import org.jooq.DSLContext
import org.jooq.SQLDialect
import org.jooq.impl.DSL
import javax.sql.DataSource

private val logger = KotlinLogging.logger {}

object DatabaseFactory {
    fun createDataSource(config: ServerConfig): HikariDataSource {
        val hikari = HikariConfig().apply {
            jdbcUrl = config.dbUrl
            username = config.dbUser
            password = config.dbPassword
            driverClassName = "org.postgresql.Driver"
            maximumPoolSize = config.dbPoolSize
            minimumIdle = (config.dbPoolSize / 4).coerceAtLeast(2)
            connectionTimeout = 10_000
            idleTimeout = 300_000
            maxLifetime = 1_800_000
            isAutoCommit = true
            poolName = "nerp-hikari-pool"
        }
        return HikariDataSource(hikari)
    }

    fun migrate(dataSource: DataSource) {
        logger.info { "Menjalankan migrasi Flyway pada PostgreSQL..." }
        val result = Flyway.configure()
            .dataSource(dataSource)
            .locations("classpath:db/migration")
            .baselineOnMigrate(false)
            .validateOnMigrate(true)
            .load()
            .migrate()
        logger.info { "Migrasi Flyway selesai. Executed=${result.migrationsExecuted}, targetSchema=${result.targetSchemaVersion}" }
    }
}

/**
 * Menyediakan akses [DSLContext] yang otomatis terikat pada transaksi JDBC aktif
 * saat dipanggil di dalam [inTransaction], sehingga seluruh repository berbagi
 * transaksi ACID PostgreSQL yang sama.
 */
class JooqTransactionManager(
    dataSource: DataSource,
) : TransactionManager {

    private val rootDsl: DSLContext = DSL.using(dataSource, SQLDialect.POSTGRES)
    private val currentTx = ThreadLocal<DSLContext?>()

    fun dsl(): DSLContext = currentTx.get() ?: rootDsl

    override fun <T> inTransaction(block: () -> T): T {
        if (currentTx.get() != null) {
            return block()
        }
        return rootDsl.transactionResult { cfg ->
            val txDsl = DSL.using(cfg)
            currentTx.set(txDsl)
            try {
                block()
            } finally {
                currentTx.remove()
            }
        }
    }
}
