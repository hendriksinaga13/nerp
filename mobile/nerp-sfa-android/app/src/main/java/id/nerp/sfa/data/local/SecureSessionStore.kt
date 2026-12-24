package id.nerp.sfa.data.local

import android.content.Context
import android.content.SharedPreferences
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey
import java.util.UUID

data class SfaSessionSnapshot(
    val serverUrl: String,
    val tenantCode: String,
    val username: String,
    val deviceKey: String,
    val deviceName: String,
    val deviceId: String?,
    val accessToken: String?,
    val refreshToken: String?,
    val lastCatalogSyncUtc: String?
) {
    val isAuthenticated: Boolean
        get() = !accessToken.isNullOrBlank() && !deviceId.isNullOrBlank()
}

/**
 * OWASP MASVS-STORAGE compliant session store backed by Android Keystore (AES256_GCM).
 */
class SecureSessionStore(context: Context) {
    private val prefs: SharedPreferences

    init {
        val masterKey = MasterKey.Builder(context.applicationContext)
            .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
            .build()

        prefs = EncryptedSharedPreferences.create(
            context.applicationContext,
            "nerp_sfa_secure_session",
            masterKey,
            EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
            EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
        )
    }

    fun getOrCreateDeviceKey(): String {
        val existing = prefs.getString(KEY_DEVICE_KEY, null)
        if (!existing.isNullOrBlank()) return existing
        val generated = "android-${UUID.randomUUID()}"
        prefs.edit().putString(KEY_DEVICE_KEY, generated).apply()
        return generated
    }

    fun load(): SfaSessionSnapshot = SfaSessionSnapshot(
        serverUrl = prefs.getString(KEY_SERVER_URL, "https://api.nerp-anda.com") ?: "https://api.nerp-anda.com",
        tenantCode = prefs.getString(KEY_TENANT_CODE, "") ?: "",
        username = prefs.getString(KEY_USERNAME, "") ?: "",
        deviceKey = getOrCreateDeviceKey(),
        deviceName = prefs.getString(KEY_DEVICE_NAME, android.os.Build.MODEL ?: "Android SFA") ?: "Android SFA",
        deviceId = prefs.getString(KEY_DEVICE_ID, null),
        accessToken = prefs.getString(KEY_ACCESS_TOKEN, null),
        refreshToken = prefs.getString(KEY_REFRESH_TOKEN, null),
        lastCatalogSyncUtc = prefs.getString(KEY_LAST_CATALOG_SYNC, null)
    )

    fun saveLoginSession(
        serverUrl: String,
        tenantCode: String,
        username: String,
        deviceName: String,
        deviceId: String,
        accessToken: String,
        refreshToken: String
    ) {
        prefs.edit()
            .putString(KEY_SERVER_URL, serverUrl.trim().trimEnd('/'))
            .putString(KEY_TENANT_CODE, tenantCode.trim().uppercase())
            .putString(KEY_USERNAME, username.trim())
            .putString(KEY_DEVICE_NAME, deviceName.trim())
            .putString(KEY_DEVICE_ID, deviceId)
            .putString(KEY_ACCESS_TOKEN, accessToken)
            .putString(KEY_REFRESH_TOKEN, refreshToken)
            .apply()
    }

    fun updateTokens(accessToken: String, refreshToken: String) {
        prefs.edit()
            .putString(KEY_ACCESS_TOKEN, accessToken)
            .putString(KEY_REFRESH_TOKEN, refreshToken)
            .apply()
    }

    fun updateLastCatalogSync(utcIso: String) {
        prefs.edit().putString(KEY_LAST_CATALOG_SYNC, utcIso).apply()
    }

    /**
     * Immediately wipes JWT tokens on Logout or 401 IAM_SESSION_REVOKED (Remote Device Revocation).
     */
    fun clearAuthTokens() {
        prefs.edit()
            .remove(KEY_ACCESS_TOKEN)
            .remove(KEY_REFRESH_TOKEN)
            .remove(KEY_DEVICE_ID)
            .apply()
    }

    companion object {
        private const val KEY_SERVER_URL = "server_url"
        private const val KEY_TENANT_CODE = "tenant_code"
        private const val KEY_USERNAME = "username"
        private const val KEY_DEVICE_KEY = "device_key"
        private const val KEY_DEVICE_NAME = "device_name"
        private const val KEY_DEVICE_ID = "device_id"
        private const val KEY_ACCESS_TOKEN = "access_token"
        private const val KEY_REFRESH_TOKEN = "refresh_token"
        private const val KEY_LAST_CATALOG_SYNC = "last_catalog_sync_utc"
    }
}
