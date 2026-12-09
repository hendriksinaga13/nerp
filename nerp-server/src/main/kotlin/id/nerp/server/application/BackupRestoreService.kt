package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.dto.BackupRecordDto
import id.nerp.shared.dto.BackupStatus
import id.nerp.shared.dto.BackupVerificationResultDto
import id.nerp.shared.dto.CreateBackupRequest
import id.nerp.shared.dto.RestoreBackupRequest
import id.nerp.shared.dto.RestoreBackupResultDto
import kotlinx.serialization.Serializable
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.File
import java.security.MessageDigest
import java.security.SecureRandom
import java.sql.Connection
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.UUID
import java.util.zip.GZIPInputStream
import java.util.zip.GZIPOutputStream
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec
import javax.sql.DataSource

/**
 * Module 12 — Encrypted Database Backup, SHA-256 Integrity Verification,
 * Retention Policy, and Verified ACID Restore Engine (Mandatory Test #16).
 *
 * Format biner file `.nerpbak.enc`:
 * - 8 byte Magic Header ("NERPBAK1")
 * - 12 byte Random GCM IV
 * - Ciphertext + 16 byte GCM Auth Tag (AES-256-GCM atas payload JSON terkompresi GZIP)
 *
 * Kunci master AES-256 hanya berasal dari `ServerConfig.backupMasterKey` (env server)
 * dan tidak pernah terekspos ke aplikasi desktop.
 */
class BackupRestoreService(
    private val config: ServerConfig,
    private val dataSource: DataSource,
    private val tx: JooqTransactionManager,
    private val systemRepo: SystemRepository,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true; ignoreUnknownKeys = true }
    private val secureRandom = SecureRandom()
    private val codeFmt = DateTimeFormatter.ofPattern("yyyyMMdd-HHmmss")

    @Serializable
    private data class ColumnMeta(
        val name: String,
        val udtName: String,
    )

    @Serializable
    private data class TableSnapshot(
        val tableName: String,
        val columns: List<ColumnMeta>,
        val rows: List<List<String?>>,
    )

    @Serializable
    private data class DatabaseSnapshotPayload(
        val formatVersion: Int = 1,
        val schemaVersion: String,
        val exportedAtUtc: String,
        val tables: List<TableSnapshot>,
    )

    companion object {
        private val MAGIC_HEADER = "NERPBAK1".toByteArray(Charsets.UTF_8)
        private const val GCM_IV_LEN = 12
        private const val GCM_TAG_BITS = 128

        /**
         * Seluruh tabel bisnis dalam urutan topologi Foreign Key (Parent -> Child).
         * Urutan balik dipakai untuk DELETE; urutan maju dipakai untuk INSERT.
         * Tabel `flyway_schema_history`, `backup_records`, `audit_logs`, `users`, `roles`,
         * `permissions`, `refresh_tokens`, `login_histories` dipertahankan agar jejak audit,
         * histori backup, dan sesi autentikasi admin tetap utuh saat pemulihan.
         */
        private val ORDERED_TABLES = listOf(
            "branches",
            "user_branch_access",
            "divisions",
            "departments",
            "system_configs",
            "license_activations",
            "document_sequences",
            "idempotency_keys",
            "categories",
            "brands",
            "uoms",
            "products",
            "product_uoms",
            "customer_groups",
            "warehouses",
            "salesmen",
            "customers",
            "suppliers",
            "product_prices",
            "distribution_routes",
            "route_customers",
            "promo_groups",
            "chart_of_accounts",
            "payment_methods",
            "accounting_periods",
            "account_mappings",
            "journal_entries",
            "journal_lines",
            "cash_bank_accounts",
            "cash_bank_transactions",
            "bank_reconciliations",
            "bank_reconciliation_items",
            "tax_invoices",
            "stock_batches",
            "stock_reservations",
            "inventory_ledger",
            "stock_transfers",
            "stock_adjustments",
            "purchase_requisitions",
            "purchase_requisition_items",
            "purchase_orders",
            "purchase_order_items",
            "goods_receipts",
            "goods_receipt_items",
            "purchase_invoices",
            "purchase_invoice_items",
            "purchase_returns",
            "sales_orders",
            "sales_order_items",
            "delivery_orders",
            "delivery_order_items",
            "sales_invoices",
            "sales_returns",
            "ar_ledgers",
            "customer_payments",
            "ar_payment_allocations",
            "giro_instruments",
            "ap_ledgers",
            "supplier_payments",
            "ap_payment_allocations",
            "sales_targets",
            "sales_visit_logs",
            "scheduled_reports",
            "report_execution_logs",
            "positions",
            "employees",
            "employment_histories",
            "attendances",
            "leave_requests",
            "performance_reviews",
            "payroll_runs",
            "payroll_items",
            "offline_sync_events",
        )

        private val SELF_REF_COLUMNS: Map<String, List<String>> = mapOf(
            "categories" to listOf("parent_id"),
            "chart_of_accounts" to listOf("parent_id"),
            "journal_entries" to listOf("reversed_journal_id", "reversed_by_journal_id"),
            "employees" to listOf("manager_id"),
        )

        /**
         * Kolom FK lintas-tabel yang membentuk siklus (mis. accounting_periods.closing_journal_id -> journal_entries.id
         * sementara journal_entries.period_id -> accounting_periods.id). Dinull-kan sebelum DELETE & saat INSERT,
         * lalu dipulihkan setelah seluruh tabel selesai di-insert.
         */
        private val CROSS_TABLE_DEFERRED_COLUMNS: Map<String, List<String>> = mapOf(
            "accounting_periods" to listOf("closing_journal_id"),
        )

        private val IMMUTABLE_TRIGGERS: List<Pair<String, String>> = listOf(
            "inventory_ledger" to "trg_inventory_ledger_immutable",
            "journal_entries" to "trg_journal_entries_immutable",
            "journal_lines" to "trg_journal_lines_immutable",
        )
    }

    fun listBackups(): List<BackupRecordDto> = tx.dsl().fetch(
        """
        SELECT id, backup_code, trigger_type, status, file_name, file_size_bytes,
               sha256_checksum, encryption_alg, schema_version, table_counts_json::text AS table_counts_text,
               retention_until, verified_at, restored_at, notes, created_at
        FROM backup_records
        ORDER BY created_at DESC
        LIMIT 100
        """.trimIndent(),
    ).map { mapBackupRecord(it) }

    fun createBackup(req: CreateBackupRequest, ctx: RequestContext): BackupRecordDto {
        val triggerType = req.triggerType.trim().uppercase().let {
            if (it in setOf("MANUAL", "SCHEDULED")) it else throw ValidationException("triggerType harus MANUAL atau SCHEDULED.")
        }
        val defaultRetention = systemRepo.getConfig("backup_retention_days")?.toIntOrNull() ?: 30
        val retentionDays = (req.retentionDays ?: defaultRetention).coerceIn(1, 3650)
        val (_, schemaVersion) = systemRepo.checkDatabaseAndSchemaVersion()

        // 1. Consistent REPEATABLE READ snapshot of all business tables
        val snapshot = captureDatabaseSnapshot(schemaVersion)
        val tableCounts = snapshot.tables.associate { it.tableName to it.rows.size }

        // 2. Serialize -> GZIP -> Encrypt AES-256-GCM
        val payloadBytes = json.encodeToString(snapshot).toByteArray(Charsets.UTF_8)
        val gzipped = gzip(payloadBytes)
        val encrypted = encryptAes256Gcm(gzipped)
        val sha256 = sha256Hex(encrypted)

        // 3. Persist encrypted file on server disk
        val dir = File(config.backupStorageDir).apply { mkdirs() }
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val backupId = UUID.randomUUID()
        val shortId = backupId.toString().substring(0, 6).uppercase()
        val backupCode = "BAK-${now.format(codeFmt)}-$shortId"
        val fileName = "$backupCode.nerpbak.enc"
        val file = File(dir, fileName)
        file.writeBytes(encrypted)

        val retentionUntil = now.plusDays(retentionDays.toLong())
        val countsJson = json.encodeToString(tableCounts)

        return tx.inTransaction {
            tx.dsl().execute(
                """
                INSERT INTO backup_records (
                    id, backup_code, trigger_type, status, file_path, file_name,
                    file_size_bytes, sha256_checksum, encryption_alg, schema_version,
                    table_counts_json, retention_until, notes, created_at, created_by
                ) VALUES (?, ?, ?, 'CREATED', ?, ?, ?, ?, 'AES-256-GCM', ?, ?::jsonb, NOW() + (? || ' days')::interval, ?, NOW(), ?)
                """.trimIndent(),
                backupId, backupCode, triggerType, file.absolutePath, fileName,
                encrypted.size.toLong(), sha256, schemaVersion,
                countsJson, retentionDays.toString(), req.notes?.trim(), ctx.principal?.userId,
            )
            val dto = BackupRecordDto(
                id = backupId.toString(),
                backupCode = backupCode,
                triggerType = triggerType,
                status = BackupStatus.CREATED,
                fileName = fileName,
                fileSizeBytes = encrypted.size.toLong(),
                sha256Checksum = sha256,
                encryptionAlg = "AES-256-GCM",
                schemaVersion = schemaVersion,
                tableCounts = tableCounts,
                retentionUntil = retentionUntil.toString(),
                notes = req.notes?.trim(),
                createdAt = now.toString(),
            )
            appendAudit(ctx, "SYSTEM_BACKUP", "CREATE", backupId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun getBackupFilePath(backupIdStr: String): String {
        val id = parseUuid(backupIdStr)
        val row = tx.dsl().fetchOne("SELECT file_path FROM backup_records WHERE id = ?", id)
            ?: throw NotFoundException("Catatan backup tidak ditemukan.")
        return row.get("file_path", String::class.java)
    }

    fun verifyBackup(backupIdStr: String, ctx: RequestContext): BackupVerificationResultDto {
        val id = parseUuid(backupIdStr)
        val rec = tx.dsl().fetchOne(
            """
            SELECT id, backup_code, file_path, sha256_checksum, schema_version
            FROM backup_records WHERE id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Catatan backup tidak ditemukan.")

        val backupCode = rec.get("backup_code", String::class.java)
        val filePath = rec.get("file_path", String::class.java)
        val expectedHash = rec.get("sha256_checksum", String::class.java)
        val (_, currentSchema) = systemRepo.checkDatabaseAndSchemaVersion()

        val file = File(filePath)
        if (!file.exists()) {
            throw DomainException(ErrorCode.BACKUP_INTEGRITY_FAILED, 422, "File backup '$backupCode' tidak ditemukan pada storage server.")
        }

        val encryptedBytes = file.readBytes()
        val actualHash = sha256Hex(encryptedBytes)
        if (!actualHash.equals(expectedHash, ignoreCase = true)) {
            markBackupFailed(id)
            appendAudit(ctx, "SYSTEM_BACKUP", "VERIFY_FAILED", id.toString(), """{"reason":"SHA256_MISMATCH"}""")
            throw DomainException(
                ErrorCode.BACKUP_INTEGRITY_FAILED,
                422,
                "Integritas backup '$backupCode' gagal: checksum SHA-256 tidak cocok (file korup atau dimodifikasi).",
            )
        }

        val snapshot = runCatching {
            val decrypted = decryptAes256Gcm(encryptedBytes)
            val plainJson = gunzip(decrypted).toString(Charsets.UTF_8)
            json.decodeFromString<DatabaseSnapshotPayload>(plainJson)
        }.getOrElse { ex ->
            markBackupFailed(id)
            appendAudit(ctx, "SYSTEM_BACKUP", "VERIFY_FAILED", id.toString(), """{"reason":"DECRYPT_OR_PARSE_ERROR"}""")
            throw DomainException(
                ErrorCode.BACKUP_INTEGRITY_FAILED,
                422,
                "Dekripsi AES-256-GCM atau parsing payload backup '$backupCode' gagal: ${ex.message}",
            )
        }

        val schemaCompatible = snapshot.schemaVersion == currentSchema
        val counts = snapshot.tables.associate { it.tableName to it.rows.size }
        val verifiedAt = OffsetDateTime.now(ZoneOffset.UTC)

        tx.inTransaction {
            tx.dsl().execute(
                "UPDATE backup_records SET status = CASE WHEN status = 'RESTORED' THEN 'RESTORED' ELSE 'VERIFIED' END, verified_at = NOW() WHERE id = ?",
                id,
            )
            appendAudit(ctx, "SYSTEM_BACKUP", "VERIFY", id.toString(), """{"backupCode":"$backupCode","tables":${counts.size}}""")
        }

        return BackupVerificationResultDto(
            backupId = id.toString(),
            backupCode = backupCode,
            verified = schemaCompatible,
            checksumValid = true,
            decryptionValid = true,
            schemaCompatible = schemaCompatible,
            tableCounts = counts,
            message = if (schemaCompatible) {
                "Verifikasi SHA-256, dekripsi AES-256-GCM, dan kompatibilitas skema V$currentSchema lulus 100%."
            } else {
                "Checksum & dekripsi valid, tetapi versi skema backup (V${snapshot.schemaVersion}) berbeda dengan server (V$currentSchema)."
            },
            verifiedAtUtc = verifiedAt.toString(),
        )
    }

    fun restoreBackup(backupIdStr: String, req: RestoreBackupRequest, ctx: RequestContext): RestoreBackupResultDto {
        if (!req.dryRunOnly && !req.confirmRestore) {
            throw ValidationException("Restore penuh memerlukan konfirmasi eksplisit confirmRestore=true.")
        }

        // Always verify integrity & decrypt first — NEVER restore an unverified or tampered backup!
        val verification = verifyBackup(backupIdStr, ctx)
        if (!verification.verified) {
            throw DomainException(ErrorCode.BACKUP_INTEGRITY_FAILED, 422, verification.message)
        }

        val id = parseUuid(backupIdStr)
        val filePath = getBackupFilePath(backupIdStr)
        val snapshot = json.decodeFromString<DatabaseSnapshotPayload>(
            gunzip(decryptAes256Gcm(File(filePath).readBytes())).toString(Charsets.UTF_8),
        )
        val totalRows = snapshot.tables.sumOf { it.rows.size }
        val now = OffsetDateTime.now(ZoneOffset.UTC)

        if (req.dryRunOnly) {
            return RestoreBackupResultDto(
                backupId = id.toString(),
                backupCode = verification.backupCode,
                dryRun = true,
                verified = true,
                tablesRestored = snapshot.tables.size,
                totalRowsRestored = totalRows,
                message = "Dry-run restore berhasil: ${snapshot.tables.size} tabel ($totalRows baris) siap dipulihkan.",
                restoredAtUtc = now.toString(),
            )
        }

        // Execute full ACID restore over JDBC transaction
        executeAcidRestore(snapshot)

        tx.inTransaction {
            tx.dsl().execute(
                "UPDATE backup_records SET status = 'RESTORED', restored_at = NOW() WHERE id = ?",
                id,
            )
            appendAudit(
                ctx,
                "SYSTEM_BACKUP",
                "RESTORE",
                id.toString(),
                """{"backupCode":"${verification.backupCode}","tablesRestored":${snapshot.tables.size},"totalRowsRestored":$totalRows}""",
            )
        }

        return RestoreBackupResultDto(
            backupId = id.toString(),
            backupCode = verification.backupCode,
            dryRun = false,
            verified = true,
            tablesRestored = snapshot.tables.size,
            totalRowsRestored = totalRows,
            message = "Pemulihan database ACID selesai: ${snapshot.tables.size} tabel ($totalRows baris) dipulihkan dan terverifikasi.",
            restoredAtUtc = now.toString(),
        )
    }

    fun purgeExpiredBackups(ctx: RequestContext): Int {
        val expired = tx.dsl().fetch(
            "SELECT id, file_path FROM backup_records WHERE retention_until IS NOT NULL AND retention_until < NOW() AND status <> 'EXPIRED'",
        )
        var count = 0
        tx.inTransaction {
            expired.forEach { r ->
                val id = r.get("id", UUID::class.java)
                val path = r.get("file_path", String::class.java)
                runCatching { File(path).delete() }
                tx.dsl().execute("UPDATE backup_records SET status = 'EXPIRED' WHERE id = ?", id)
                count++
            }
            if (count > 0) {
                appendAudit(ctx, "SYSTEM_BACKUP", "RETENTION_PURGE", "BATCH", """{"purgedCount":$count}""")
            }
        }
        return count
    }

    // =========================================================================
    // Transactional Snapshot & Restore Internals
    // =========================================================================

    private fun captureDatabaseSnapshot(schemaVersion: String): DatabaseSnapshotPayload {
        val tableSnapshots = mutableListOf<TableSnapshot>()
        dataSource.connection.use { conn ->
            val prevAutoCommit = conn.autoCommit
            val prevIsolation = conn.transactionIsolation
            try {
                conn.autoCommit = false
                conn.transactionIsolation = Connection.TRANSACTION_REPEATABLE_READ
                conn.isReadOnly = true

                for (table in ORDERED_TABLES) {
                    val cols = loadNonGeneratedColumns(conn, table)
                    if (cols.isEmpty()) continue
                    val colSelect = cols.joinToString(", ") { "\"${it.name}\"" }
                    val rows = mutableListOf<List<String?>>()
                    conn.prepareStatement("SELECT $colSelect FROM \"$table\"").use { ps ->
                        ps.executeQuery().use { rs ->
                            while (rs.next()) {
                                val row = ArrayList<String?>(cols.size)
                                for (i in 1..cols.size) {
                                    row += rs.getString(i)
                                }
                                rows += row
                            }
                        }
                    }
                    tableSnapshots += TableSnapshot(table, cols, rows)
                }
                conn.commit()
            } finally {
                runCatching { conn.isReadOnly = false }
                runCatching { conn.transactionIsolation = prevIsolation }
                runCatching { conn.autoCommit = prevAutoCommit }
            }
        }

        return DatabaseSnapshotPayload(
            schemaVersion = schemaVersion,
            exportedAtUtc = OffsetDateTime.now(ZoneOffset.UTC).toString(),
            tables = tableSnapshots,
        )
    }

    private fun executeAcidRestore(snapshot: DatabaseSnapshotPayload) {
        val snapshotByTable = snapshot.tables.associateBy { it.tableName }

        dataSource.connection.use { conn ->
            val prevAutoCommit = conn.autoCommit
            try {
                conn.autoCommit = false

                // 1. Temporarily disable user append-only triggers inside this authorized disaster-recovery transaction
                conn.createStatement().use { st ->
                    for ((tbl, trg) in IMMUTABLE_TRIGGERS) {
                        st.execute("ALTER TABLE \"$tbl\" DISABLE TRIGGER \"$trg\"")
                    }
                }

                // 2. Break cross-table FK cycles before deleting in reverse topological order
                conn.createStatement().use { st ->
                    CROSS_TABLE_DEFERRED_COLUMNS.forEach { (tbl, cols) ->
                        if (snapshotByTable.containsKey(tbl)) {
                            val sets = cols.joinToString(", ") { "\"$it\" = NULL" }
                            st.execute("UPDATE \"$tbl\" SET $sets")
                        }
                    }
                    for (table in ORDERED_TABLES.asReversed()) {
                        if (snapshotByTable.containsKey(table)) {
                            st.execute("DELETE FROM \"$table\"")
                        }
                    }
                }

                // 3. Re-insert rows in forward FK topological order (2-pass for self-ref & cross-table cyclic columns)
                val deferredCrossTableRefs = mutableListOf<List<String>>() // [table, rowId, colName, refVal]
                for (table in ORDERED_TABLES) {
                    val ts = snapshotByTable[table] ?: continue
                    if (ts.rows.isEmpty()) continue

                    val selfRefCols = SELF_REF_COLUMNS[table].orEmpty().toSet()
                    val crossRefCols = CROSS_TABLE_DEFERRED_COLUMNS[table].orEmpty().toSet()
                    val colNames = ts.columns.joinToString(", ") { "\"${it.name}\"" }
                    val placeholders = ts.columns.joinToString(", ") { castPlaceholder(it.udtName) }
                    val insertSql = "INSERT INTO \"$table\" ($colNames) VALUES ($placeholders)"

                    val idIdx = ts.columns.indexOfFirst { it.name == "id" }
                    val deferredSelfRefs = mutableListOf<Triple<String, String, String>>() // (rowId, colName, refVal)

                    conn.prepareStatement(insertSql).use { ps ->
                        for (row in ts.rows) {
                            val rowId = if (idIdx >= 0) row[idIdx] else null
                            ts.columns.forEachIndexed { idx, col ->
                                val rawVal = row[idx]
                                when {
                                    col.name in selfRefCols && rawVal != null && rowId != null -> {
                                        ps.setObject(idx + 1, null)
                                        deferredSelfRefs += Triple(rowId, col.name, rawVal)
                                    }
                                    col.name in crossRefCols && rawVal != null && rowId != null -> {
                                        ps.setObject(idx + 1, null)
                                        deferredCrossTableRefs += listOf(table, rowId, col.name, rawVal)
                                    }
                                    else -> ps.setObject(idx + 1, rawVal)
                                }
                            }
                            ps.addBatch()
                        }
                        ps.executeBatch()
                    }

                    // Pass 2a: restore self-referencing parent/manager/reversal links
                    if (deferredSelfRefs.isNotEmpty()) {
                        val byCol = deferredSelfRefs.groupBy { it.second }
                        byCol.forEach { (colName, updates) ->
                            conn.prepareStatement("UPDATE \"$table\" SET \"$colName\" = ?::uuid WHERE id = ?::uuid").use { ps ->
                                updates.forEach { (rowId, _, refVal) ->
                                    ps.setString(1, refVal)
                                    ps.setString(2, rowId)
                                    ps.addBatch()
                                }
                                ps.executeBatch()
                            }
                        }
                    }
                }

                // Pass 2b: restore deferred cross-table cyclic links (e.g. accounting_periods.closing_journal_id)
                if (deferredCrossTableRefs.isNotEmpty()) {
                    deferredCrossTableRefs.groupBy { it[0] to it[2] }.forEach { (tblCol, updates) ->
                        val (tbl, colName) = tblCol
                        conn.prepareStatement("UPDATE \"$tbl\" SET \"$colName\" = ?::uuid WHERE id = ?::uuid").use { ps ->
                            updates.forEach { row ->
                                ps.setString(1, row[3])
                                ps.setString(2, row[1])
                                ps.addBatch()
                            }
                            ps.executeBatch()
                        }
                    }
                }

                // 4. Re-enable all append-only triggers BEFORE commit
                conn.createStatement().use { st ->
                    for ((tbl, trg) in IMMUTABLE_TRIGGERS) {
                        st.execute("ALTER TABLE \"$tbl\" ENABLE TRIGGER \"$trg\"")
                    }
                }

                conn.commit()
            } catch (ex: Throwable) {
                runCatching { conn.rollback() }
                throw DomainException(ErrorCode.INTERNAL_SERVER_ERROR, 500, "Gagal melakukan restore ACID: ${ex.message}")
            } finally {
                runCatching { conn.autoCommit = prevAutoCommit }
            }
        }
    }

    private fun loadNonGeneratedColumns(conn: Connection, tableName: String): List<ColumnMeta> {
        val cols = mutableListOf<ColumnMeta>()
        conn.prepareStatement(
            """
            SELECT column_name, udt_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = ? AND is_generated = 'NEVER'
            ORDER BY ordinal_position ASC
            """.trimIndent(),
        ).use { ps ->
            ps.setString(1, tableName)
            ps.executeQuery().use { rs ->
                while (rs.next()) {
                    cols += ColumnMeta(rs.getString(1), rs.getString(2))
                }
            }
        }
        return cols
    }

    private fun castPlaceholder(udtName: String): String = when (udtName) {
        "uuid" -> "?::uuid"
        "numeric" -> "?::numeric"
        "int4" -> "?::int4"
        "int8" -> "?::int8"
        "int2" -> "?::int2"
        "bool" -> "?::boolean"
        "date" -> "?::date"
        "timestamptz" -> "?::timestamptz"
        "timestamp" -> "?::timestamp"
        "jsonb" -> "?::jsonb"
        "json" -> "?::json"
        else -> "?"
    }

    // =========================================================================
    // AES-256-GCM Cryptography & Compression Helpers
    // =========================================================================

    private fun deriveAes256Key(): SecretKeySpec {
        val digest = MessageDigest.getInstance("SHA-256")
            .digest(config.backupMasterKey.toByteArray(Charsets.UTF_8))
        return SecretKeySpec(digest, "AES")
    }

    private fun encryptAes256Gcm(plaintext: ByteArray): ByteArray {
        val iv = ByteArray(GCM_IV_LEN).also { secureRandom.nextBytes(it) }
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, deriveAes256Key(), GCMParameterSpec(GCM_TAG_BITS, iv))
        val ciphertext = cipher.doFinal(plaintext)
        return ByteArrayOutputStream(MAGIC_HEADER.size + iv.size + ciphertext.size).apply {
            write(MAGIC_HEADER)
            write(iv)
            write(ciphertext)
        }.toByteArray()
    }

    private fun decryptAes256Gcm(envelope: ByteArray): ByteArray {
        if (envelope.size < MAGIC_HEADER.size + GCM_IV_LEN + 16) {
            throw IllegalArgumentException("Header file backup terlalu pendek / korup.")
        }
        val header = envelope.copyOfRange(0, MAGIC_HEADER.size)
        if (!header.contentEquals(MAGIC_HEADER)) {
            throw IllegalArgumentException("Magic header file backup NERP tidak valid.")
        }
        val iv = envelope.copyOfRange(MAGIC_HEADER.size, MAGIC_HEADER.size + GCM_IV_LEN)
        val ciphertext = envelope.copyOfRange(MAGIC_HEADER.size + GCM_IV_LEN, envelope.size)
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE, deriveAes256Key(), GCMParameterSpec(GCM_TAG_BITS, iv))
        return cipher.doFinal(ciphertext)
    }

    private fun gzip(raw: ByteArray): ByteArray = ByteArrayOutputStream().use { bos ->
        GZIPOutputStream(bos).use { it.write(raw) }
        bos.toByteArray()
    }

    private fun gunzip(compressed: ByteArray): ByteArray = GZIPInputStream(ByteArrayInputStream(compressed)).use { it.readBytes() }

    private fun sha256Hex(bytes: ByteArray): String =
        MessageDigest.getInstance("SHA-256").digest(bytes).joinToString("") { "%02x".format(it) }

    private fun markBackupFailed(id: UUID) {
        runCatching {
            tx.inTransaction {
                tx.dsl().execute("UPDATE backup_records SET status = 'FAILED' WHERE id = ?", id)
            }
        }
    }

    private fun mapBackupRecord(r: org.jooq.Record): BackupRecordDto {
        val countsText = r.get("table_counts_text", String::class.java) ?: "{}"
        val counts = runCatching { json.decodeFromString<Map<String, Int>>(countsText) }.getOrDefault(emptyMap())
        return BackupRecordDto(
            id = r.get("id", UUID::class.java).toString(),
            backupCode = r.get("backup_code", String::class.java),
            triggerType = r.get("trigger_type", String::class.java),
            status = BackupStatus.valueOf(r.get("status", String::class.java)),
            fileName = r.get("file_name", String::class.java),
            fileSizeBytes = r.get("file_size_bytes", Long::class.java),
            sha256Checksum = r.get("sha256_checksum", String::class.java),
            encryptionAlg = r.get("encryption_alg", String::class.java),
            schemaVersion = r.get("schema_version", String::class.java),
            tableCounts = counts,
            retentionUntil = r.get("retention_until", OffsetDateTime::class.java)?.toString(),
            verifiedAt = r.get("verified_at", OffsetDateTime::class.java)?.toString(),
            restoredAt = r.get("restored_at", OffsetDateTime::class.java)?.toString(),
            notes = r.get("notes", String::class.java),
            createdAt = r.get("created_at", OffsetDateTime::class.java).toString(),
        )
    }

    private fun parseUuid(v: String): UUID =
        runCatching { UUID.fromString(v.trim()) }.getOrElse { throw ValidationException("backupId tidak valid.") }

    private fun appendAudit(ctx: RequestContext, module: String, action: String, docId: String, after: String) {
        val p = ctx.principal
        auditRepo.append(
            AuditLogRecord(
                id = UUID.randomUUID(),
                occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                userId = p?.userId,
                username = p?.username,
                ipAddress = ctx.ipAddress,
                sessionId = p?.sessionId,
                module = module,
                action = action,
                documentId = docId,
                beforeValue = null,
                afterValue = after,
                result = "SUCCESS",
            ),
        )
    }
}
