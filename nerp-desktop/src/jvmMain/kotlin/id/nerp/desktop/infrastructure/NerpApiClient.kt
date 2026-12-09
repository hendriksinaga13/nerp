package id.nerp.desktop.infrastructure

import id.nerp.shared.api.ApiResponse
import id.nerp.shared.dto.AuditLogDto
import id.nerp.shared.dto.BranchDto
import id.nerp.shared.dto.CompatibilityResponse
import id.nerp.shared.dto.CreateBranchRequest
import id.nerp.shared.dto.HealthResponse
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.LogoutRequest
import id.nerp.shared.dto.RefreshTokenRequest
import id.nerp.shared.dto.RoleDto
import id.nerp.shared.dto.UserDto
import id.nerp.shared.dto.UserProfileDto
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.engine.cio.CIO
import io.ktor.client.plugins.HttpTimeout
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.parameter
import io.ktor.client.request.post
import io.ktor.client.request.setBody
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.contentType
import io.ktor.serialization.kotlinx.json.json
import kotlinx.serialization.json.Json

class ApiClientException(
    val code: String,
    override val message: String,
    val statusCode: Int,
) : RuntimeException(message)

/**
 * Klien REST API NERP (Desktop -> Backend API v1).
 * Mengelola JWT access token + rotasi refresh token secara otomatis di memori sesi.
 */
class NerpApiClient(
    private val baseUrl: String = System.getenv("NERP_API_BASE_URL") ?: "http://localhost:8080",
) : AutoCloseable {

    private val jsonConfig = Json {
        ignoreUnknownKeys = true
        encodeDefaults = true
    }

    private val client = HttpClient(CIO) {
        install(ContentNegotiation) { json(jsonConfig) }
        install(HttpTimeout) {
            connectTimeoutMillis = 8_000
            requestTimeoutMillis = 20_000
        }
    }

    @Volatile
    private var accessToken: String? = null

    @Volatile
    private var refreshToken: String? = null

    fun clearSession() {
        accessToken = null
        refreshToken = null
    }

    suspend fun health(): HealthResponse =
        unwrap(client.get("$baseUrl/api/v1/system/health").body())

    suspend fun checkCompatibility(clientVersion: String): CompatibilityResponse =
        unwrap(
            client.get("$baseUrl/api/v1/system/compatibility") {
                parameter("clientVersion", clientVersion)
            }.body(),
        )

    suspend fun login(request: LoginRequest): LoginResponse {
        val resp = client.post("$baseUrl/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(request)
        }
        val envelope = resp.body<ApiResponse<LoginResponse>>()
        val data = unwrap(envelope, resp.status.value)
        accessToken = data.accessToken
        refreshToken = data.refreshToken
        return data
    }

    suspend fun logout() {
        val rt = refreshToken
        val at = accessToken
        runCatching {
            if (at != null) {
                client.post("$baseUrl/api/v1/auth/logout") {
                    header(HttpHeaders.Authorization, "Bearer $at")
                    contentType(ContentType.Application.Json)
                    setBody(LogoutRequest(refreshToken = rt))
                }
            }
        }
        clearSession()
    }

    suspend fun me(): UserProfileDto = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/auth/me") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body<ApiResponse<UserProfileDto>>()
    }

    suspend fun listBranches(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<BranchDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/admin/branches") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun createBranch(request: CreateBranchRequest): BranchDto = authenticated { token ->
        val resp = client.post("$baseUrl/api/v1/admin/branches") {
            header(HttpHeaders.Authorization, "Bearer $token")
            contentType(ContentType.Application.Json)
            setBody(request)
        }
        resp.status to resp.body<ApiResponse<BranchDto>>()
    }

    suspend fun listUsers(page: Int = 1, size: Int = 50, query: String? = null): ApiResponse<List<UserDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/admin/users") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
                if (!query.isNullOrBlank()) parameter("q", query)
            }
            resp.status to resp.body()
        }

    suspend fun listRoles(): List<RoleDto> = authenticated { token ->
        val resp = client.get("$baseUrl/api/v1/admin/roles") {
            header(HttpHeaders.Authorization, "Bearer $token")
        }
        resp.status to resp.body<ApiResponse<List<RoleDto>>>()
    }

    suspend fun listAuditLogs(page: Int = 1, size: Int = 50): ApiResponse<List<AuditLogDto>> =
        authenticatedEnvelope { token ->
            val resp = client.get("$baseUrl/api/v1/admin/audit-logs") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("page", page)
                parameter("size", size)
            }
            resp.status to resp.body()
        }

    private suspend fun <T> authenticated(call: suspend (String) -> Pair<HttpStatusCode, ApiResponse<T>>): T {
        val envelope = authenticatedEnvelope(call)
        return unwrap(envelope)
    }

    private suspend fun <T> authenticatedEnvelope(
        call: suspend (String) -> Pair<HttpStatusCode, ApiResponse<T>>,
    ): ApiResponse<T> {
        val token = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi tidak aktif.", 401)
        val (status, body) = call(token)
        if (status == HttpStatusCode.Unauthorized && refreshToken != null) {
            rotateRefreshToken()
            val refreshed = accessToken ?: throw ApiClientException("AUTH_REQUIRED", "Sesi berakhir.", 401)
            val (retryStatus, retryBody) = call(refreshed)
            if (!retryBody.success) {
                val err = retryBody.error
                throw ApiClientException(err?.code ?: "API_ERROR", err?.message ?: "Permintaan gagal.", retryStatus.value)
            }
            return retryBody
        }
        if (!body.success) {
            val err = body.error
            throw ApiClientException(err?.code ?: "API_ERROR", err?.message ?: "Permintaan gagal.", status.value)
        }
        return body
    }

    private suspend fun rotateRefreshToken() {
        val rt = refreshToken ?: return
        val resp = client.post("$baseUrl/api/v1/auth/refresh") {
            contentType(ContentType.Application.Json)
            setBody(RefreshTokenRequest(rt))
        }
        val envelope = resp.body<ApiResponse<LoginResponse>>()
        val rotated = unwrap(envelope, resp.status.value)
        accessToken = rotated.accessToken
        refreshToken = rotated.refreshToken
    }

    private fun <T> unwrap(envelope: ApiResponse<T>, statusCode: Int = 200): T {
        if (envelope.success && envelope.data != null) return envelope.data!!
        val err = envelope.error
        throw ApiClientException(
            code = err?.code ?: "API_ERROR",
            message = err?.message ?: "Gagal memproses respons server.",
            statusCode = statusCode,
        )
    }

    override fun close() {
        client.close()
    }
}
