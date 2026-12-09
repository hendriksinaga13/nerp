package id.nerp.server.infrastructure.security

import com.auth0.jwt.JWT
import com.auth0.jwt.JWTVerifier
import com.auth0.jwt.algorithms.Algorithm
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.infrastructure.config.ServerConfig
import java.security.MessageDigest
import java.security.SecureRandom
import java.time.Instant
import java.util.Base64
import java.util.Date
import java.util.UUID

class JwtService(
    private val config: ServerConfig,
) {
    private val algorithm: Algorithm = Algorithm.HMAC256(config.jwtSecret)
    private val secureRandom = SecureRandom()

    val verifier: JWTVerifier = JWT.require(algorithm)
        .withIssuer(config.jwtIssuer)
        .withAudience(config.jwtAudience)
        .build()

    fun issueAccessToken(principal: AuthPrincipal, now: Instant = Instant.now()): String {
        val expiresAt = now.plusSeconds(config.accessTokenTtlSeconds)
        return JWT.create()
            .withIssuer(config.jwtIssuer)
            .withAudience(config.jwtAudience)
            .withSubject(principal.userId.toString())
            .withIssuedAt(Date.from(now))
            .withExpiresAt(Date.from(expiresAt))
            .withClaim("username", principal.username)
            .withClaim("superAdmin", principal.isSuperAdmin)
            .withClaim("sid", principal.sessionId)
            .withArrayClaim("roles", principal.roles.toTypedArray())
            .withArrayClaim("permissions", principal.permissions.toTypedArray())
            .withArrayClaim("branchIds", principal.branchIds.map { it.toString() }.toTypedArray())
            .sign(algorithm)
    }

    fun generateOpaqueRefreshToken(): String {
        val bytes = ByteArray(32)
        secureRandom.nextBytes(bytes)
        return Base64.getUrlEncoder().withoutPadding().encodeToString(bytes)
    }

    fun hashRefreshToken(rawToken: String): String {
        val digest = MessageDigest.getInstance("SHA-256").digest(rawToken.toByteArray(Charsets.UTF_8))
        return digest.joinToString("") { "%02x".format(it) }
    }

    fun principalFromPayload(
        subject: String,
        username: String,
        isSuperAdmin: Boolean,
        sessionId: String,
        roles: List<String>,
        permissions: List<String>,
        branchIds: List<String>,
    ): AuthPrincipal = AuthPrincipal(
        userId = UUID.fromString(subject),
        username = username,
        isSuperAdmin = isSuperAdmin,
        roles = roles.toSet(),
        permissions = permissions.toSet(),
        branchIds = branchIds.map(UUID::fromString).toSet(),
        sessionId = sessionId,
    )
}
