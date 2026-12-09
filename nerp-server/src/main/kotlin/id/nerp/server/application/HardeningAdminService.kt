package id.nerp.server.application

import id.nerp.license.HardwareFingerprintProvider
import id.nerp.license.LicenseCrypto
import id.nerp.license.LicenseVerificationResult
import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.SystemRepository
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.dto.ActivateLicenseRequest
import id.nerp.shared.dto.ActiveLicenseSummaryDto
import id.nerp.shared.dto.ActiveSessionDto
import id.nerp.shared.dto.LicenseStatusDto
import id.nerp.shared.dto.LoginHistoryDto
import id.nerp.shared.dto.NotificationItemDto
import id.nerp.shared.dto.SystemConfigDto
import id.nerp.shared.dto.UpdateSystemConfigRequest
import kotlinx.datetime.Instant
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

/**
 * Module 12 — System Administration & Enterprise Hardening Service:
 * - System Configuration CRUD (beraudit before/after JSONB)
 * - Active Session Monitoring & Remote Revocation
 * - Login History Audit Viewer
 * - Enterprise Notification Center (agregasi Intelligent Alerts, Sync Conflicts, Pending Leave, Backup Health)
 * - License Activation & Revocation Lifecycle
 */
class HardeningAdminService(
    private val config: ServerConfig,
    private val tx: JooqTransactionManager,
    private val systemRepo: SystemRepository,
    private val dashboardKpiService: DashboardKpiService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }

    // =========================================================================
    // 1. System Configuration Management
    // =========================================================================

    fun listSystemConfigs(): List<SystemConfigDto> = tx.dsl().fetch(
        """
        SELECT config_key, config_value, description, updated_at
        FROM system_configs
        ORDER BY config_key ASC
        """.trimIndent(),
    ).map { r ->
        SystemConfigDto(
            configKey = r.get("config_key", String::class.java),
            configValue = r.get("config_value", String::class.java),
            description = r.get("description", String::class.java),
            updatedAt = r.get("updated_at", OffsetDateTime::class.java).toString(),
        )
    }

    fun updateSystemConfig(key: String, req: UpdateSystemConfigRequest, ctx: RequestContext): SystemConfigDto {
        val cleanKey = key.trim()
        if (!cleanKey.matches(Regex("^[a-z0-9_]{3,80}$"))) {
            throw ValidationException("Format configKey tidak valid (huruf kecil, angka, underscore 3..80 karakter).")
        }
        val newVal = req.configValue.trim()
        if (newVal.isEmpty()) throw ValidationException("Nilai konfigurasi tidak boleh kosong.")

        return tx.inTransaction {
            val prev = tx.dsl().fetchOne(
                "SELECT config_key, config_value, description, updated_at FROM system_configs WHERE config_key = ?",
                cleanKey,
            )
            val beforeJson = prev?.let {
                json.encodeToString(
                    SystemConfigDto(
                        it.get("config_key", String::class.java),
                        it.get("config_value", String::class.java),
                        it.get("description", String::class.java),
                        it.get("updated_at", OffsetDateTime::class.java).toString(),
                    ),
                )
            }
            val finalDesc = req.description?.trim() ?: prev?.get("description", String::class.java) ?: cleanKey

            tx.dsl().execute(
                """
                INSERT INTO system_configs (config_key, config_value, description, updated_at)
                VALUES (?, ?, ?, NOW())
                ON CONFLICT (config_key)
                DO UPDATE SET config_value = EXCLUDED.config_value,
                              description = COALESCE(EXCLUDED.description, system_configs.description),
                              updated_at = NOW()
                """.trimIndent(),
                cleanKey, newVal, finalDesc,
            )

            val saved = tx.dsl().fetchOne(
                "SELECT config_key, config_value, description, updated_at FROM system_configs WHERE config_key = ?",
                cleanKey,
            )!!
            val dto = SystemConfigDto(
                configKey = saved.get("config_key", String::class.java),
                configValue = saved.get("config_value", String::class.java),
                description = saved.get("description", String::class.java),
                updatedAt = saved.get("updated_at", OffsetDateTime::class.java).toString(),
            )
            appendAudit(ctx, "SYSTEM_CONFIG", "UPDATE", cleanKey, json.encodeToString(dto), beforeJson)
            dto
        }
    }

    // =========================================================================
    // 2. Session Management & Login History
    // =========================================================================

    fun listActiveSessions(): List<ActiveSessionDto> = tx.dsl().fetch(
        """
        SELECT rt.id, rt.user_id, u.username, u.full_name, rt.family_id,
               rt.ip_address, rt.device_fingerprint, rt.issued_at, rt.expires_at,
               (rt.revoked_at IS NOT NULL) AS is_revoked
        FROM refresh_tokens rt
        JOIN users u ON u.id = rt.user_id
        WHERE rt.expires_at > NOW() AND rt.revoked_at IS NULL
        ORDER BY rt.issued_at DESC
        LIMIT 200
        """.trimIndent(),
    ).map { r ->
        ActiveSessionDto(
            id = r.get("id", UUID::class.java).toString(),
            userId = r.get("user_id", UUID::class.java).toString(),
            username = r.get("username", String::class.java),
            fullName = r.get("full_name", String::class.java),
            familyId = r.get("family_id", UUID::class.java).toString(),
            ipAddress = r.get("ip_address", String::class.java),
            deviceFingerprint = r.get("device_fingerprint", String::class.java),
            issuedAt = r.get("issued_at", OffsetDateTime::class.java).toString(),
            expiresAt = r.get("expires_at", OffsetDateTime::class.java).toString(),
            isRevoked = r.get("is_revoked", Boolean::class.java) ?: false,
        )
    }

    fun revokeSessionFamily(familyIdStr: String, ctx: RequestContext): Int {
        val familyId = runCatching { UUID.fromString(familyIdStr.trim()) }
            .getOrElse { throw ValidationException("familyId tidak valid.") }
        return tx.inTransaction {
            val affected = tx.dsl().execute(
                "UPDATE refresh_tokens SET revoked_at = NOW() WHERE family_id = ? AND revoked_at IS NULL",
                familyId,
            )
            if (affected == 0) throw NotFoundException("Sesi aktif dengan familyId tersebut tidak ditemukan.")
            appendAudit(ctx, "AUTH_SESSION", "REVOKE", familyId.toString(), """{"revokedTokens":$affected}""")
            affected
        }
    }

    fun listLoginHistories(limit: Int = 100): List<LoginHistoryDto> {
        val safeLimit = limit.coerceIn(1, 500)
        return tx.dsl().fetch(
            """
            SELECT id, username, success, failure_reason, ip_address, device_fingerprint, occurred_at
            FROM login_histories
            ORDER BY occurred_at DESC
            LIMIT ?
            """.trimIndent(),
            safeLimit,
        ).map { r ->
            LoginHistoryDto(
                id = r.get("id", UUID::class.java).toString(),
                username = r.get("username", String::class.java),
                success = r.get("success", Boolean::class.java) ?: false,
                failureReason = r.get("failure_reason", String::class.java),
                ipAddress = r.get("ip_address", String::class.java),
                deviceFingerprint = r.get("device_fingerprint", String::class.java),
                occurredAt = r.get("occurred_at", OffsetDateTime::class.java).toString(),
            )
        }
    }

    // =========================================================================
    // 3. Enterprise Notification Center
    // =========================================================================

    fun listNotifications(principal: AuthPrincipal, branchIdStr: String? = null): List<NotificationItemDto> {
        val items = mutableListOf<NotificationItemDto>()
        val nowIso = OffsetDateTime.now(ZoneOffset.UTC).toString()

        // 1. Operational Intelligent Alerts (LOW_STOCK, NEAR_EXPIRY, OVERDUE_AR, CREDIT_RISK, PENDING_APPROVAL)
        val alerts = dashboardKpiService.evaluateIntelligentAlerts(principal, LocalDate.now(), branchIdStr, null)
        alerts.forEach { a ->
            items += NotificationItemDto(
                id = "ALERT-${a.code}-${a.title.hashCode()}",
                severity = a.severity.name,
                category = "OPERATIONAL_ALERT",
                title = a.title,
                message = "${a.detail} (${a.metricValue})",
                referenceType = a.code,
                referenceId = a.module,
                createdAt = nowIso,
            )
        }

        val requestedBranch = branchIdStr?.takeIf { it.isNotBlank() }?.let { raw ->
            val bid = runCatching { UUID.fromString(raw) }.getOrElse { throw ValidationException("Format branchId tidak valid.") }
            if (!principal.canAccessBranch(bid)) throw BranchAccessDeniedException("Tidak berhak mengakses cabang $raw.")
            bid
        }

        // 2. Unresolved Offline Sync Conflicts (branch-scoped)
        val syncSql = StringBuilder(
            """
            SELECT id, device_id, entity_type, conflict_reason, created_at
            FROM offline_sync_events
            WHERE status = 'CONFLICT_REVIEW'
            """.trimIndent(),
        )
        val syncParams = mutableListOf<Any>()
        if (requestedBranch != null) {
            syncSql.append(" AND branch_id = ?")
            syncParams += requestedBranch
        } else if (!principal.isSuperAdmin && principal.branchIds.isNotEmpty()) {
            syncSql.append(" AND branch_id IN (${principal.branchIds.joinToString(",") { "?" }})")
            syncParams.addAll(principal.branchIds)
        }
        syncSql.append(" ORDER BY created_at DESC LIMIT 25")
        val syncConflicts = tx.dsl().fetch(syncSql.toString(), *syncParams.toTypedArray())
        syncConflicts.forEach { r ->
            val id = r.get("id", UUID::class.java).toString()
            items += NotificationItemDto(
                id = "SYNC-$id",
                severity = "CRITICAL",
                category = "OFFLINE_SYNC_CONFLICT",
                title = "Konflik Sinkronisasi Offline (${r.get("entity_type", String::class.java)})",
                message = "Perangkat ${r.get("device_id", String::class.java)}: ${r.get("conflict_reason", String::class.java) ?: "Perlu tinjauan manual"}",
                referenceType = "OFFLINE_SYNC_EVENT",
                referenceId = id,
                createdAt = r.get("created_at", OffsetDateTime::class.java).toString(),
            )
        }

        // 3. Pending HRM Leave Approvals (branch-scoped)
        val leaveSql = StringBuilder(
            """
            SELECT l.id, e.full_name, l.leave_type, l.start_date, l.end_date, l.created_at
            FROM leave_requests l
            JOIN employees e ON e.id = l.employee_id
            WHERE l.status = 'PENDING'
            """.trimIndent(),
        )
        val leaveParams = mutableListOf<Any>()
        if (requestedBranch != null) {
            leaveSql.append(" AND e.branch_id = ?")
            leaveParams += requestedBranch
        } else if (!principal.isSuperAdmin && principal.branchIds.isNotEmpty()) {
            leaveSql.append(" AND e.branch_id IN (${principal.branchIds.joinToString(",") { "?" }})")
            leaveParams.addAll(principal.branchIds)
        }
        leaveSql.append(" ORDER BY l.created_at DESC LIMIT 20")
        val pendingLeaves = tx.dsl().fetch(leaveSql.toString(), *leaveParams.toTypedArray())
        pendingLeaves.forEach { r ->
            val id = r.get("id", UUID::class.java).toString()
            items += NotificationItemDto(
                id = "LEAVE-$id",
                severity = "INFO",
                category = "HRM_APPROVAL",
                title = "Pengajuan Cuti Menunggu Persetujuan",
                message = "${r.get("full_name", String::class.java)} mengajukan cuti ${r.get("leave_type", String::class.java)} (${r.get("start_date", LocalDate::class.java)} s/d ${r.get("end_date", LocalDate::class.java)}).",
                referenceType = "LEAVE_REQUEST",
                referenceId = id,
                createdAt = r.get("created_at", OffsetDateTime::class.java).toString(),
            )
        }

        return items
    }

    // =========================================================================
    // 4. License Activation & Revocation Lifecycle
    // =========================================================================

    fun activateLicense(req: ActivateLicenseRequest, ctx: RequestContext): LicenseStatusDto {
        val revoked = systemRepo.findRevokedLicenseIds()
        val effectiveHw = req.hardwareFingerprint?.trim()?.takeIf { it.isNotEmpty() }
            ?: HardwareFingerprintProvider.currentFingerprint()
        val result = LicenseCrypto.verify(
            signedToken = req.signedLicenseToken,
            publicKeyBase64 = config.licensePublicKeyBase64,
            currentHardwareFingerprint = effectiveHw,
            revokedLicenseIds = revoked,
        )
        if (result is LicenseVerificationResult.Invalid) {
            throw DomainException(ErrorCode.LICENSE_INVALID, 422, result.reason)
        }
        val valid = result as LicenseVerificationResult.Valid
        val expiresAtIso = Instant.fromEpochSeconds(valid.payload.expiresAtEpochSec).toString()

        tx.inTransaction {
            tx.dsl().execute(
                """
                INSERT INTO license_activations (id, license_id, company_name, hardware_hash, signed_token, is_revoked, activated_at, expires_at)
                VALUES (?, ?, ?, ?, ?, FALSE, NOW(), ?::timestamptz)
                ON CONFLICT (license_id)
                DO UPDATE SET hardware_hash = EXCLUDED.hardware_hash,
                              signed_token = EXCLUDED.signed_token,
                              is_revoked = FALSE,
                              expires_at = EXCLUDED.expires_at
                """.trimIndent(),
                UUID.randomUUID(),
                valid.payload.licenseId,
                valid.payload.companyName,
                req.hardwareFingerprint?.trim()?.takeIf { it.isNotEmpty() } ?: valid.payload.hardwareFingerprint,
                req.signedLicenseToken,
                expiresAtIso,
            )
            appendAudit(
                ctx,
                "SYSTEM_LICENSE",
                "ACTIVATE",
                valid.payload.licenseId,
                json.encodeToString(mapOf("company" to valid.payload.companyName)),
            )
        }

        return LicenseStatusDto(
            valid = true,
            licenseId = valid.payload.licenseId,
            companyName = valid.payload.companyName,
            maxBranches = valid.payload.maxBranches,
            maxUsers = valid.payload.maxUsers,
            expiresAtUtc = expiresAtIso,
            reason = "Lisensi aktif dan tercatat di server.",
        )
    }

    fun revokeLicense(licenseId: String, ctx: RequestContext): Boolean = tx.inTransaction {
        val updated = tx.dsl().execute(
            "UPDATE license_activations SET is_revoked = TRUE WHERE license_id = ?",
            licenseId.trim(),
        )
        if (updated == 0) throw NotFoundException("Lisensi '$licenseId' tidak ditemukan.")
        appendAudit(ctx, "SYSTEM_LICENSE", "REVOKE", licenseId.trim(), """{"revoked":true}""")
        true
    }

    fun getActiveLicenseSummary(): ActiveLicenseSummaryDto {
        val currentBranches = tx.dsl().fetchOne("SELECT COUNT(*) AS c FROM branches WHERE deleted_at IS NULL")
            ?.get("c", Int::class.java) ?: 0
        val currentUsers = tx.dsl().fetchOne("SELECT COUNT(*) AS c FROM users WHERE deleted_at IS NULL AND is_active = TRUE")
            ?.get("c", Int::class.java) ?: 0

        val latest = tx.dsl().fetchOne(
            """
            SELECT license_id, company_name, hardware_hash, signed_token, is_revoked, expires_at
            FROM license_activations
            ORDER BY activated_at DESC
            LIMIT 1
            """.trimIndent(),
        ) ?: return ActiveLicenseSummaryDto(
            status = "UNLICENSED",
            currentBranches = currentBranches,
            currentUsers = currentUsers,
            message = "Belum ada lisensi aktif terpasang. Masukkan token lisensi Ed25519 dari developer.",
        )

        val licenseId = latest.get("license_id", String::class.java)
        val companyName = latest.get("company_name", String::class.java)
        val hwHash = latest.get("hardware_hash", String::class.java)
        val signedToken = latest.get("signed_token", String::class.java)
        val isRevoked = latest.get("is_revoked", Boolean::class.java) ?: false
        val expiresAt = latest.get("expires_at", OffsetDateTime::class.java).toString()

        if (isRevoked) {
            return ActiveLicenseSummaryDto(
                status = "REVOKED",
                licenseId = licenseId,
                companyName = companyName,
                currentBranches = currentBranches,
                currentUsers = currentUsers,
                hardwareFingerprint = hwHash,
                expiresAtUtc = expiresAt,
                message = "Lisensi '$licenseId' telah dicabut.",
            )
        }

        val revoked = systemRepo.findRevokedLicenseIds()
        return when (
            val verified = LicenseCrypto.verify(
                signedToken = signedToken,
                publicKeyBase64 = config.licensePublicKeyBase64,
                currentHardwareFingerprint = hwHash ?: HardwareFingerprintProvider.currentFingerprint(),
                revokedLicenseIds = revoked,
            )
        ) {
            is LicenseVerificationResult.Valid -> ActiveLicenseSummaryDto(
                status = "ACTIVE",
                licenseId = verified.payload.licenseId,
                companyName = verified.payload.companyName,
                maxBranches = verified.payload.maxBranches,
                currentBranches = currentBranches,
                maxUsers = verified.payload.maxUsers,
                currentUsers = currentUsers,
                hardwareFingerprint = verified.payload.hardwareFingerprint ?: hwHash,
                expiresAtUtc = Instant.fromEpochSeconds(verified.payload.expiresAtEpochSec).toString(),
                message = "Lisensi aktif & terverifikasi Ed25519.",
            )

            is LicenseVerificationResult.Invalid -> ActiveLicenseSummaryDto(
                status = if (verified.reason.contains("berakhir", ignoreCase = true)) "EXPIRED" else "REVOKED",
                licenseId = licenseId,
                companyName = companyName,
                currentBranches = currentBranches,
                currentUsers = currentUsers,
                hardwareFingerprint = hwHash,
                expiresAtUtc = expiresAt,
                message = verified.reason,
            )
        }
    }

    fun enforceBranchQuota() {
        val summary = getActiveLicenseSummary()
        val strictMode = systemRepo.getConfig("require_active_license")?.equals("true", ignoreCase = true) == true
        if (summary.status == "UNLICENSED") {
            if (strictMode) {
                throw DomainException(ErrorCode.LICENSE_INVALID, 403, "Lisensi NERP Enterprise wajib diaktifkan sebelum menambah cabang.")
            }
            return
        }
        if (summary.status != "ACTIVE") {
            throw DomainException(ErrorCode.LICENSE_INVALID, 403, "Operasi ditolak karena status lisensi ${summary.status}: ${summary.message}")
        }
        val maxBranches = summary.maxBranches ?: return
        if (summary.currentBranches >= maxBranches) {
            throw DomainException(
                ErrorCode.LICENSE_INVALID,
                403,
                "Kuota cabang lisensi tercapai (${summary.currentBranches}/$maxBranches). Hubungi developer untuk upgrade lisensi.",
            )
        }
    }

    fun enforceUserQuota() {
        val summary = getActiveLicenseSummary()
        val strictMode = systemRepo.getConfig("require_active_license")?.equals("true", ignoreCase = true) == true
        if (summary.status == "UNLICENSED") {
            if (strictMode) {
                throw DomainException(ErrorCode.LICENSE_INVALID, 403, "Lisensi NERP Enterprise wajib diaktifkan sebelum menambah pengguna.")
            }
            return
        }
        if (summary.status != "ACTIVE") {
            throw DomainException(ErrorCode.LICENSE_INVALID, 403, "Operasi ditolak karena status lisensi ${summary.status}: ${summary.message}")
        }
        val maxUsers = summary.maxUsers ?: return
        if (summary.currentUsers >= maxUsers) {
            throw DomainException(
                ErrorCode.LICENSE_INVALID,
                403,
                "Kuota pengguna lisensi tercapai (${summary.currentUsers}/$maxUsers). Hubungi developer untuk upgrade lisensi.",
            )
        }
    }

    private fun appendAudit(
        ctx: RequestContext,
        module: String,
        action: String,
        docId: String,
        after: String,
        before: String? = null,
    ) {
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
                beforeValue = before,
                afterValue = after,
                result = "SUCCESS",
            ),
        )
    }
}
