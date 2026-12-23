package id.nerp.desktop.infrastructure

import java.net.URI

enum class ServerProfileMode(
    val label: String,
    val defaultUrl: String,
    val description: String,
) {
    LOCAL_DOCKER(
        label = "Lokal (Docker 1-Klik)",
        defaultUrl = "http://localhost:8080",
        description = "Server & PostgreSQL 16 berjalan di PC ini melalui pwd.yml",
    ),
    LAN_SERVER(
        label = "Server LAN Kantor",
        defaultUrl = "http://192.168.1.10:8080",
        description = "Terhubung ke server NERP bersama di jaringan lokal kantor",
    ),
    VPS_HTTPS(
        label = "VPS / Cloud HTTPS",
        defaultUrl = "https://erp.perusahaan.co.id",
        description = "Terhubung ke server produksi ber-SSL Traefik (Let's Encrypt)",
    ),
}

data class SavedServerProfile(
    val mode: ServerProfileMode = ServerProfileMode.LOCAL_DOCKER,
    val baseUrl: String = ServerProfileMode.LOCAL_DOCKER.defaultUrl,
    val recentUrls: List<String> = emptyList(),
    val composeProjectDir: String = "",
)

object ServerUrlValidator {
    fun normalizeAndValidate(raw: String): Result<String> {
        val trimmed = raw.trim().trimEnd('/')
        if (trimmed.isEmpty()) {
            return Result.failure(IllegalArgumentException("Alamat server tidak boleh kosong."))
        }
        val withScheme = if (!trimmed.startsWith("http://", ignoreCase = true) &&
            !trimmed.startsWith("https://", ignoreCase = true)
        ) {
            "http://$trimmed"
        } else {
            trimmed
        }
        val uri = runCatching { URI(withScheme) }.getOrElse {
            return Result.failure(IllegalArgumentException("Format URL server tidak valid: ${it.message}"))
        }
        val scheme = uri.scheme?.lowercase()
        if (scheme != "http" && scheme != "https") {
            return Result.failure(IllegalArgumentException("Skema URL harus http:// atau https://"))
        }
        if (uri.host.isNullOrBlank()) {
            return Result.failure(IllegalArgumentException("Host/IP server tidak ditemukan pada URL '$withScheme'."))
        }
        return Result.success(withScheme)
    }

    fun inferMode(url: String): ServerProfileMode = when {
        url.startsWith("https://", ignoreCase = true) -> ServerProfileMode.VPS_HTTPS
        url.contains("localhost", ignoreCase = true) || url.contains("127.0.0.1") -> ServerProfileMode.LOCAL_DOCKER
        else -> ServerProfileMode.LAN_SERVER
    }
}

/**
 * Menyimpan konfigurasi alamat server API NERP (Lokal / LAN / VPS HTTPS) secara persisten
 * pada tabel SQLite `local_preference` di [LocalCacheStore].
 */
class ServerConnectionStore(
    private val cacheStore: LocalCacheStore,
) {
    companion object {
        private const val KEY_BASE_URL = "server_base_url"
        private const val KEY_PROFILE_MODE = "server_profile_mode"
        private const val KEY_RECENT_URLS = "server_recent_urls"
        private const val KEY_COMPOSE_DIR = "docker_compose_project_dir"
        private const val MAX_RECENT_URLS = 6
    }

    fun load(envOverride: String? = System.getenv("NERP_API_BASE_URL")): SavedServerProfile {
        val savedUrl = cacheStore.getPreference(KEY_BASE_URL)?.trim()?.takeIf { it.isNotEmpty() }
        val effectiveRaw = envOverride?.trim()?.takeIf { it.isNotEmpty() } ?: savedUrl ?: ServerProfileMode.LOCAL_DOCKER.defaultUrl
        val effectiveUrl = ServerUrlValidator.normalizeAndValidate(effectiveRaw)
            .getOrDefault(ServerProfileMode.LOCAL_DOCKER.defaultUrl)
        val savedMode = cacheStore.getPreference(KEY_PROFILE_MODE)
            ?.let { raw -> ServerProfileMode.entries.firstOrNull { it.name == raw } }
            ?: ServerUrlValidator.inferMode(effectiveUrl)
        val recent = cacheStore.getPreference(KEY_RECENT_URLS)
            ?.split('\n')
            ?.map { it.trim() }
            ?.filter { it.isNotEmpty() }
            ?.distinct()
            ?: listOf(ServerProfileMode.LOCAL_DOCKER.defaultUrl)
        val composeDir = cacheStore.getPreference(KEY_COMPOSE_DIR).orEmpty()

        return SavedServerProfile(
            mode = savedMode,
            baseUrl = effectiveUrl,
            recentUrls = recent,
            composeProjectDir = composeDir,
        )
    }

    fun save(mode: ServerProfileMode, rawUrl: String, composeProjectDir: String = ""): Result<SavedServerProfile> {
        val normalized = ServerUrlValidator.normalizeAndValidate(rawUrl).getOrElse { return Result.failure(it) }
        val current = load(envOverride = null)
        val updatedRecent = (listOf(normalized) + current.recentUrls)
            .distinct()
            .take(MAX_RECENT_URLS)

        cacheStore.setPreference(KEY_BASE_URL, normalized)
        cacheStore.setPreference(KEY_PROFILE_MODE, mode.name)
        cacheStore.setPreference(KEY_RECENT_URLS, updatedRecent.joinToString("\n"))
        cacheStore.setPreference(KEY_COMPOSE_DIR, composeProjectDir.trim())

        return Result.success(
            SavedServerProfile(
                mode = mode,
                baseUrl = normalized,
                recentUrls = updatedRecent,
                composeProjectDir = composeProjectDir.trim(),
            ),
        )
    }
}
