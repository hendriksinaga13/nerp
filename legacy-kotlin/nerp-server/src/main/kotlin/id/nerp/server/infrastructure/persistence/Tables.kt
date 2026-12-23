package id.nerp.server.infrastructure.persistence

import org.jooq.Field
import org.jooq.JSONB
import org.jooq.Record
import org.jooq.Table
import org.jooq.impl.DSL.field
import org.jooq.impl.DSL.name
import org.jooq.impl.DSL.table
import java.time.OffsetDateTime
import java.util.UUID

/**
 * Definisi tabel & kolom jOOQ tersinkronisasi 1:1 dengan migrasi Flyway V001.
 */
object NerpTables {

    object Branches {
        val TABLE: Table<Record> = table(name("branches"))
        val ID: Field<UUID> = field(name("branches", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("branches", "code"), String::class.java)
        val NAME: Field<String> = field(name("branches", "name"), String::class.java)
        val ADDRESS: Field<String> = field(name("branches", "address"), String::class.java)
        val PHONE: Field<String> = field(name("branches", "phone"), String::class.java)
        val IS_HEAD_OFFICE: Field<Boolean> = field(name("branches", "is_head_office"), Boolean::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("branches", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("branches", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("branches", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("branches", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("branches", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("branches", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("branches", "deleted_at"), OffsetDateTime::class.java)
    }

    object Users {
        val TABLE: Table<Record> = table(name("users"))
        val ID: Field<UUID> = field(name("users", "id"), UUID::class.java)
        val USERNAME: Field<String> = field(name("users", "username"), String::class.java)
        val FULL_NAME: Field<String> = field(name("users", "full_name"), String::class.java)
        val EMAIL: Field<String> = field(name("users", "email"), String::class.java)
        val PASSWORD_HASH: Field<String> = field(name("users", "password_hash"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("users", "is_active"), Boolean::class.java)
        val IS_SUPER_ADMIN: Field<Boolean> = field(name("users", "is_super_admin"), Boolean::class.java)
        val FAILED_LOGIN_ATTEMPTS: Field<Int> = field(name("users", "failed_login_attempts"), Int::class.java)
        val LOCKED_UNTIL: Field<OffsetDateTime> = field(name("users", "locked_until"), OffsetDateTime::class.java)
        val LAST_LOGIN_AT: Field<OffsetDateTime> = field(name("users", "last_login_at"), OffsetDateTime::class.java)
        val VERSION: Field<Long> = field(name("users", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("users", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("users", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("users", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("users", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("users", "deleted_at"), OffsetDateTime::class.java)
    }

    object Roles {
        val TABLE: Table<Record> = table(name("roles"))
        val ID: Field<UUID> = field(name("roles", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("roles", "code"), String::class.java)
        val NAME: Field<String> = field(name("roles", "name"), String::class.java)
        val DESCRIPTION: Field<String> = field(name("roles", "description"), String::class.java)
    }

    object Permissions {
        val TABLE: Table<Record> = table(name("permissions"))
        val ID: Field<UUID> = field(name("permissions", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("permissions", "code"), String::class.java)
    }

    object RolePermissions {
        val TABLE: Table<Record> = table(name("role_permissions"))
        val ROLE_ID: Field<UUID> = field(name("role_permissions", "role_id"), UUID::class.java)
        val PERMISSION_ID: Field<UUID> = field(name("role_permissions", "permission_id"), UUID::class.java)
    }

    object UserRoles {
        val TABLE: Table<Record> = table(name("user_roles"))
        val USER_ID: Field<UUID> = field(name("user_roles", "user_id"), UUID::class.java)
        val ROLE_ID: Field<UUID> = field(name("user_roles", "role_id"), UUID::class.java)
    }

    object UserBranchAccess {
        val TABLE: Table<Record> = table(name("user_branch_access"))
        val USER_ID: Field<UUID> = field(name("user_branch_access", "user_id"), UUID::class.java)
        val BRANCH_ID: Field<UUID> = field(name("user_branch_access", "branch_id"), UUID::class.java)
        val IS_DEFAULT: Field<Boolean> = field(name("user_branch_access", "is_default"), Boolean::class.java)
    }

    object RefreshTokens {
        val TABLE: Table<Record> = table(name("refresh_tokens"))
        val ID: Field<UUID> = field(name("refresh_tokens", "id"), UUID::class.java)
        val USER_ID: Field<UUID> = field(name("refresh_tokens", "user_id"), UUID::class.java)
        val FAMILY_ID: Field<UUID> = field(name("refresh_tokens", "family_id"), UUID::class.java)
        val TOKEN_HASH: Field<String> = field(name("refresh_tokens", "token_hash"), String::class.java)
        val ISSUED_AT: Field<OffsetDateTime> = field(name("refresh_tokens", "issued_at"), OffsetDateTime::class.java)
        val EXPIRES_AT: Field<OffsetDateTime> = field(name("refresh_tokens", "expires_at"), OffsetDateTime::class.java)
        val REVOKED_AT: Field<OffsetDateTime> = field(name("refresh_tokens", "revoked_at"), OffsetDateTime::class.java)
        val REPLACED_BY_ID: Field<UUID> = field(name("refresh_tokens", "replaced_by_id"), UUID::class.java)
        val IP_ADDRESS: Field<String> = field(name("refresh_tokens", "ip_address"), String::class.java)
        val DEVICE_FINGERPRINT: Field<String> = field(name("refresh_tokens", "device_fingerprint"), String::class.java)
    }

    object LoginHistories {
        val TABLE: Table<Record> = table(name("login_histories"))
        val ID: Field<UUID> = field(name("login_histories", "id"), UUID::class.java)
        val USER_ID: Field<UUID> = field(name("login_histories", "user_id"), UUID::class.java)
        val USERNAME: Field<String> = field(name("login_histories", "username"), String::class.java)
        val EVENT_TYPE: Field<String> = field(name("login_histories", "event_type"), String::class.java)
        val SUCCESS: Field<Boolean> = field(name("login_histories", "success"), Boolean::class.java)
        val IP_ADDRESS: Field<String> = field(name("login_histories", "ip_address"), String::class.java)
        val DEVICE_FINGERPRINT: Field<String> = field(name("login_histories", "device_fingerprint"), String::class.java)
        val DEVICE_NAME: Field<String> = field(name("login_histories", "device_name"), String::class.java)
        val FAILURE_REASON: Field<String> = field(name("login_histories", "failure_reason"), String::class.java)
        val OCCURRED_AT: Field<OffsetDateTime> = field(name("login_histories", "occurred_at"), OffsetDateTime::class.java)
    }

    object AuditLogs {
        val TABLE: Table<Record> = table(name("audit_logs"))
        val ID: Field<UUID> = field(name("audit_logs", "id"), UUID::class.java)
        val OCCURRED_AT: Field<OffsetDateTime> = field(name("audit_logs", "occurred_at"), OffsetDateTime::class.java)
        val USER_ID: Field<UUID> = field(name("audit_logs", "user_id"), UUID::class.java)
        val USERNAME: Field<String> = field(name("audit_logs", "username"), String::class.java)
        val IP_ADDRESS: Field<String> = field(name("audit_logs", "ip_address"), String::class.java)
        val SESSION_ID: Field<String> = field(name("audit_logs", "session_id"), String::class.java)
        val MODULE: Field<String> = field(name("audit_logs", "module"), String::class.java)
        val ACTION: Field<String> = field(name("audit_logs", "action"), String::class.java)
        val DOCUMENT_ID: Field<String> = field(name("audit_logs", "document_id"), String::class.java)
        val BEFORE_VALUE: Field<JSONB> = field(name("audit_logs", "before_value"), JSONB::class.java)
        val AFTER_VALUE: Field<JSONB> = field(name("audit_logs", "after_value"), JSONB::class.java)
        val RESULT: Field<String> = field(name("audit_logs", "result"), String::class.java)
    }

    object SystemConfigs {
        val TABLE: Table<Record> = table(name("system_configs"))
        val CONFIG_KEY: Field<String> = field(name("system_configs", "config_key"), String::class.java)
        val CONFIG_VALUE: Field<String> = field(name("system_configs", "config_value"), String::class.java)
    }

    object LicenseActivations {
        val TABLE: Table<Record> = table(name("license_activations"))
        val LICENSE_ID: Field<String> = field(name("license_activations", "license_id"), String::class.java)
        val IS_REVOKED: Field<Boolean> = field(name("license_activations", "is_revoked"), Boolean::class.java)
    }
}
