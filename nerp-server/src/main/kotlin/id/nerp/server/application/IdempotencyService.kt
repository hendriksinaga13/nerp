package id.nerp.server.application

import id.nerp.server.domain.ConflictException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import kotlinx.serialization.KSerializer
import kotlinx.serialization.json.Json
import org.jooq.JSONB
import java.security.MessageDigest
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

/**
 * Mesin Idempotency berbasis tabel PostgreSQL `idempotency_keys`.
 * Jika kunci sama dikirim ulang dengan payload identik -> mengembalikan hasil tersimpan tanpa eksekusi ganda.
 * Jika kunci sama dikirim dengan payload berbeda -> menolak dengan 409 IDEMPOTENCY_CONFLICT.
 */
class IdempotencyService(
    private val tx: JooqTransactionManager,
) {
    fun <T> execute(
        idempotencyKey: String?,
        userId: UUID?,
        endpoint: String,
        canonicalPayload: String,
        serializer: KSerializer<T>,
        httpStatus: Int = 201,
        action: () -> T,
    ): T {
        if (idempotencyKey.isNullOrBlank()) {
            return action()
        }
        val key = idempotencyKey.trim()
        val requestHash = NerpServiceSupport.sha256Hex(canonicalPayload)

        return tx.inTransaction {
            val existing = tx.dsl().fetchOne(
                "SELECT request_hash, response_body FROM idempotency_keys WHERE idempotency_key = ? FOR UPDATE",
                key,
            )
            if (existing != null) {
                val storedHash = existing.get("request_hash", String::class.java)
                if (storedHash != requestHash) {
                    throw ConflictException(
                        ErrorCode.IDEMPOTENCY_CONFLICT,
                        "Idempotency-Key '$key' sudah dipakai untuk payload berbeda.",
                    )
                }
                val storedBody = existing.get("response_body", JSONB::class.java).data()
                return@inTransaction NerpServiceSupport.json.decodeFromString(serializer, storedBody)
            }

            val result = action()
            val bodyJson = NerpServiceSupport.json.encodeToString(serializer, result)
            tx.dsl().execute(
                """
                INSERT INTO idempotency_keys (idempotency_key, user_id, endpoint, request_hash, response_status, response_body, created_at, expires_at)
                VALUES (?, ?, ?, ?, ?, ?::jsonb, NOW(), NOW() + INTERVAL '48 hours')
                """.trimIndent(),
                key,
                userId,
                endpoint,
                requestHash,
                httpStatus,
                bodyJson,
            )
            result
        }
    }
}
