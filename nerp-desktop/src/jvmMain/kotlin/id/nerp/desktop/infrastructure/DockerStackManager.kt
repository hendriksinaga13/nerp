package id.nerp.desktop.infrastructure

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonPrimitive
import java.io.File
import java.util.concurrent.TimeUnit

data class DockerContainerStatus(
    val name: String,
    val service: String,
    val state: String,
    val statusText: String,
    val health: String,
) {
    val isHealthyOrRunning: Boolean
        get() = state.equals("running", ignoreCase = true) &&
            (health.isBlank() || health.equals("healthy", ignoreCase = true))
}

data class DockerStackStatus(
    val dockerInstalled: Boolean = false,
    val daemonRunning: Boolean = false,
    val composeFilePath: String? = null,
    val containers: List<DockerContainerStatus> = emptyList(),
    val summaryMessage: String = "Belum diperiksa",
) {
    val allServicesRunning: Boolean
        get() = containers.isNotEmpty() && containers.all { it.state.equals("running", ignoreCase = true) }
}

data class DockerCommandResult(
    val success: Boolean,
    val output: String,
    val exitCode: Int,
)

/**
 * Pengelola stack Docker lokal 1-klik (`pwd.yml`) langsung dari aplikasi NERP Desktop.
 * Menggunakan ProcessBuilder lintas-OS (Windows, Linux, macOS) pada Dispatchers.IO.
 */
class DockerStackManager {

    private val json = Json { ignoreUnknownKeys = true }

    fun resolveComposeFile(customDir: String? = null): File? {
        val candidates = mutableListOf<File>()
        val trimmed = customDir?.trim().orEmpty()
        if (trimmed.isNotEmpty()) {
            val f = File(trimmed)
            if (f.isFile) {
                candidates += f
            } else {
                candidates += File(f, "pwd.yml")
                candidates += File(f, "compose.yaml")
                candidates += File(f, "docker-compose.yml")
            }
        }
        val cwd = File(System.getProperty("user.dir") ?: ".").canonicalFile
        listOfNotNull(
            cwd,
            cwd.parentFile,
            cwd.parentFile?.parentFile,
            File(System.getProperty("user.home"), "nerp"),
        ).distinctBy { it.absolutePath }.forEach { dir ->
            candidates += File(dir, "pwd.yml")
        }
        return candidates.firstOrNull { it.isFile }
    }

    suspend fun inspectStatus(customDir: String? = null): DockerStackStatus = withContext(Dispatchers.IO) {
        val composeFile = resolveComposeFile(customDir)
        val versionCheck = exec(listOf("docker", "--version"), timeoutSec = 10)
        if (!versionCheck.success) {
            return@withContext DockerStackStatus(
                dockerInstalled = false,
                daemonRunning = false,
                composeFilePath = composeFile?.absolutePath,
                summaryMessage = "Docker belum terpasang di PC ini. Pasang Docker Desktop terlebih dahulu atau gunakan Mode Server LAN/VPS.",
            )
        }

        val infoCheck = exec(listOf("docker", "info", "--format", "{{.ServerVersion}}"), timeoutSec = 12)
        if (!infoCheck.success) {
            return@withContext DockerStackStatus(
                dockerInstalled = true,
                daemonRunning = false,
                composeFilePath = composeFile?.absolutePath,
                summaryMessage = "Docker terpasang, namun Docker Engine/Desktop belum aktif. Jalankan Docker Desktop lalu coba lagi.",
            )
        }

        if (composeFile == null) {
            return@withContext DockerStackStatus(
                dockerInstalled = true,
                daemonRunning = true,
                composeFilePath = null,
                summaryMessage = "Docker aktif (v${infoCheck.output.trim()}), tetapi file pwd.yml tidak ditemukan. Atur folder proyek NERP di bawah.",
            )
        }

        val psRes = exec(
            listOf("docker", "compose", "-f", composeFile.absolutePath, "ps", "--all", "--format", "json"),
            workDir = composeFile.parentFile,
            timeoutSec = 15,
        )
        val containers = if (psRes.success) parseComposePsJson(psRes.output) else emptyList()
        val summary = when {
            containers.isEmpty() -> "Docker aktif • Stack lokal NERP belum dinyalakan (siap 1-Klik Start)."
            containers.all { it.isHealthyOrRunning } -> "Docker aktif • Seluruh layanan NERP berjalan sehat (${containers.size} container)."
            containers.any { it.state.equals("running", ignoreCase = true) } ->
                "Docker aktif • Layanan sedang memulai atau berjalan sebagian (${containers.count { it.state.equals("running", true) }}/${containers.size})."
            else -> "Docker aktif • Container NERP dalam keadaan berhenti."
        }

        DockerStackStatus(
            dockerInstalled = true,
            daemonRunning = true,
            composeFilePath = composeFile.absolutePath,
            containers = containers,
            summaryMessage = summary,
        )
    }

    suspend fun startLocalStack(customDir: String? = null, build: Boolean = false): DockerCommandResult = withContext(Dispatchers.IO) {
        val composeFile = resolveComposeFile(customDir)
            ?: return@withContext DockerCommandResult(false, "File pwd.yml tidak ditemukan. Tentukan folder proyek NERP terlebih dahulu.", -1)
        val cmd = mutableListOf("docker", "compose", "-f", composeFile.absolutePath, "up", "-d")
        if (build) cmd += "--build"
        exec(cmd, workDir = composeFile.parentFile, timeoutSec = 600)
    }

    suspend fun stopLocalStack(customDir: String? = null): DockerCommandResult = withContext(Dispatchers.IO) {
        val composeFile = resolveComposeFile(customDir)
            ?: return@withContext DockerCommandResult(false, "File pwd.yml tidak ditemukan.", -1)
        exec(
            listOf("docker", "compose", "-f", composeFile.absolutePath, "stop"),
            workDir = composeFile.parentFile,
            timeoutSec = 60,
        )
    }

    suspend fun restartLocalStack(customDir: String? = null): DockerCommandResult = withContext(Dispatchers.IO) {
        val composeFile = resolveComposeFile(customDir)
            ?: return@withContext DockerCommandResult(false, "File pwd.yml tidak ditemukan.", -1)
        exec(
            listOf("docker", "compose", "-f", composeFile.absolutePath, "restart"),
            workDir = composeFile.parentFile,
            timeoutSec = 90,
        )
    }

    suspend fun fetchLogs(customDir: String? = null, tailLines: Int = 80): DockerCommandResult = withContext(Dispatchers.IO) {
        val composeFile = resolveComposeFile(customDir)
            ?: return@withContext DockerCommandResult(false, "File pwd.yml tidak ditemukan.", -1)
        exec(
            listOf("docker", "compose", "-f", composeFile.absolutePath, "logs", "--tail=$tailLines", "--no-color"),
            workDir = composeFile.parentFile,
            timeoutSec = 20,
        )
    }

    internal fun parseComposePsJson(raw: String): List<DockerContainerStatus> {
        val trimmed = raw.trim()
        if (trimmed.isEmpty()) return emptyList()
        val objects = mutableListOf<JsonObject>()
        if (trimmed.startsWith("[")) {
            runCatching {
                val arr = json.parseToJsonElement(trimmed) as? JsonArray
                arr?.forEach { elem -> if (elem is JsonObject) objects += elem }
            }
        } else {
            trimmed.lineSequence()
                .map { it.trim() }
                .filter { it.startsWith("{") }
                .forEach { line ->
                    runCatching {
                        val obj = json.parseToJsonElement(line) as? JsonObject
                        if (obj != null) objects += obj
                    }
                }
        }
        return objects.map { obj ->
            DockerContainerStatus(
                name = obj["Name"]?.jsonPrimitive?.content.orEmpty(),
                service = obj["Service"]?.jsonPrimitive?.content.orEmpty(),
                state = obj["State"]?.jsonPrimitive?.content.orEmpty(),
                statusText = obj["Status"]?.jsonPrimitive?.content.orEmpty(),
                health = obj["Health"]?.jsonPrimitive?.content.orEmpty(),
            )
        }
    }

    private fun exec(
        command: List<String>,
        workDir: File? = null,
        timeoutSec: Long = 30,
    ): DockerCommandResult {
        return runCatching {
            val pb = ProcessBuilder(command).redirectErrorStream(true)
            if (workDir != null && workDir.isDirectory) pb.directory(workDir)
            val proc = pb.start()
            val out = proc.inputStream.bufferedReader(Charsets.UTF_8).readText()
            val finished = proc.waitFor(timeoutSec, TimeUnit.SECONDS)
            if (!finished) {
                proc.destroyForcibly()
                DockerCommandResult(false, "Perintah melebihi batas waktu ($timeoutSec detik).\n$out", -1)
            } else {
                val code = proc.exitValue()
                DockerCommandResult(code == 0, out.trim(), code)
            }
        }.getOrElse { err ->
            DockerCommandResult(false, err.message ?: "Gagal menjalankan perintah Docker.", -1)
        }
    }
}
