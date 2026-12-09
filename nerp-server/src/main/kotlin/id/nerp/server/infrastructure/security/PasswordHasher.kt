package id.nerp.server.infrastructure.security

import de.mkammerer.argon2.Argon2Factory

/**
 * Password hashing berbasis Argon2id (OWASP recommended parameters).
 * Password plaintext selalu dihapus dari memori array karakter setelah proses selesai.
 */
interface PasswordHasher {
    fun hash(rawPassword: String): String
    fun verify(hash: String, rawPassword: String): Boolean
}

class Argon2idPasswordHasher(
    private val iterations: Int = 3,
    private val memoryKb: Int = 65_536,
    private val parallelism: Int = 1,
) : PasswordHasher {

    private val argon2 = Argon2Factory.create(Argon2Factory.Argon2Types.ARGON2id)

    override fun hash(rawPassword: String): String {
        val chars = rawPassword.toCharArray()
        return try {
            argon2.hash(iterations, memoryKb, parallelism, chars)
        } finally {
            argon2.wipeArray(chars)
        }
    }

    override fun verify(hash: String, rawPassword: String): Boolean {
        val chars = rawPassword.toCharArray()
        return try {
            argon2.verify(hash, chars)
        } finally {
            argon2.wipeArray(chars)
        }
    }
}
