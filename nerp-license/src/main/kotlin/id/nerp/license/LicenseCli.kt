package id.nerp.license

import kotlinx.datetime.Clock
import kotlinx.datetime.Instant
import java.io.File
import java.nio.file.Files
import java.nio.file.attribute.PosixFilePermission
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.UUID

data class LicenseCliResult(
    val exitCode: Int,
    val output: String,
    val generatedToken: String? = null,
    val publicKeyBase64: String? = null,
    val privateKeyBase64: String? = null,
)

/**
 * Developer License Management CLI (Ed25519) untuk NERP Enterprise.
 *
 * Penggunaan:
 * - `./gradlew :nerp-license:run --args="keygen --out-dir ./vendor-keys"`
 * - `./gradlew :nerp-license:run --args="issue --company 'PT Maju' --branches 10 --users 50 --days 365 --key-file ./vendor-keys/vendor_private.key"`
 * - `./gradlew :nerp-license:run --args="verify --token <TOKEN> --pub-file ./vendor-keys/vendor_public.key"`
 * - `./gradlew :nerp-license:run --args="fingerprint"`
 */
object LicenseCli {

    private val dateFmt = DateTimeFormatter.ofPattern("yyyyMMdd")

    fun execute(args: Array<String>, clock: Clock = Clock.System): LicenseCliResult {
        if (args.isEmpty()) {
            return LicenseCliResult(0, usageText())
        }
        if (args[0] in setOf("-h", "--help", "help")) {
            return LicenseCliResult(0, usageText())
        }
        val cmd = args[0].lowercase()
        val opts = parseFlags(args.drop(1))

        return when (cmd) {
            "init" -> handleInit(opts)
            "keygen" -> handleKeygen(opts)
            "issue" -> handleIssue(opts, clock)
            "verify" -> handleVerify(opts, clock)
            "fingerprint" -> handleFingerprint()
            else -> LicenseCliResult(1, "Perintah tidak dikenal: '$cmd'\n\n${usageText()}")
        }
    }

    private fun handleInit(opts: Map<String, String>): LicenseCliResult {
        val dir = opts["dir"]?.trim()?.takeIf { it.isNotEmpty() }?.let { File(it) } ?: VendorWorkspace.defaultDir()
        val res = VendorWorkspace.ensureInitialized(dir)
        val status = if (res.createdNew) "BARU DIINISIALISASI" else "SUDAH ADA (AMAN, TIDAK DITIMPA)"
        val text = buildString {
            appendLine("=== Inisialisasi Kunci Developer NERP ($status) ===")
            appendLine("Folder Kunci         : ${res.workspaceDir.absolutePath}")
            appendLine("Private Key (RAHASIA): ${res.privateKeyFile.absolutePath}")
            appendLine("Public Key           : ${res.publicKeyFile.absolutePath}")
            appendLine("File .env Klien      : ${res.clientEnvFile.absolutePath}")
            appendLine()
            appendLine("Tempel baris ini ke file .env nerp-server klien Anda:")
            appendLine("NERP_LICENSE_PUBLIC_KEY=${res.publicKeyBase64}")
        }
        return LicenseCliResult(
            exitCode = 0,
            output = text,
            publicKeyBase64 = res.publicKeyBase64,
        )
    }

    private fun handleKeygen(opts: Map<String, String>): LicenseCliResult {
        val kp = LicenseCrypto.generateKeyPair()
        val outDirPath = opts["out-dir"]
        val savedNote = StringBuilder()

        if (!outDirPath.isNullOrBlank()) {
            val dir = File(outDirPath).apply { mkdirs() }
            val privFile = File(dir, "vendor_private.key")
            val pubFile = File(dir, "vendor_public.key")
            privFile.writeText(kp.privateKeyBase64 + "\n")
            pubFile.writeText(kp.publicKeyBase64 + "\n")
            // Restrict private key permissions on POSIX systems (chmod 600)
            runCatching {
                Files.setPosixFilePermissions(
                    privFile.toPath(),
                    setOf(PosixFilePermission.OWNER_READ, PosixFilePermission.OWNER_WRITE),
                )
            }
            savedNote.appendLine("File tersimpan:")
            savedNote.appendLine("  Private Key (RAHASIA): ${privFile.absolutePath}")
            savedNote.appendLine("  Public Key  (CLIENT) : ${pubFile.absolutePath}")
        }

        val text = buildString {
            appendLine("=== NERP Enterprise Ed25519 Vendor KeyPair ===")
            appendLine("NERP_LICENSE_PUBLIC_KEY=${kp.publicKeyBase64}")
            appendLine("VENDOR_PRIVATE_KEY=${kp.privateKeyBase64}")
            if (savedNote.isNotEmpty()) {
                appendLine()
                append(savedNote.toString())
            }
            appendLine()
            appendLine("PENTING:")
            appendLine("1. Simpan VENDOR_PRIVATE_KEY secara aman di mesin/vault developer (JANGAN dibagikan atau di-commit ke Git).")
            appendLine("2. Pasang NERP_LICENSE_PUBLIC_KEY pada file .env milik nerp-server klien.")
        }
        return LicenseCliResult(
            exitCode = 0,
            output = text,
            publicKeyBase64 = kp.publicKeyBase64,
            privateKeyBase64 = kp.privateKeyBase64,
        )
    }

    private fun handleIssue(opts: Map<String, String>, clock: Clock): LicenseCliResult {
        val company = opts["company"]?.trim()?.takeIf { it.isNotEmpty() }
            ?: return LicenseCliResult(1, "Error: --company wajib diisi.")
        val branches = opts["branches"]?.toIntOrNull()?.takeIf { it > 0 }
            ?: return LicenseCliResult(1, "Error: --branches harus angka > 0.")
        val users = opts["users"]?.toIntOrNull()?.takeIf { it > 0 }
            ?: return LicenseCliResult(1, "Error: --users harus angka > 0.")
        val days = opts["days"]?.toLongOrNull()?.takeIf { it > 0L }
            ?: return LicenseCliResult(1, "Error: --days harus angka > 0.")

        val privateKey = opts["key"]?.trim()?.takeIf { it.isNotEmpty() }
            ?: opts["key-file"]?.let { path ->
                val f = File(path)
                if (!f.exists()) return LicenseCliResult(1, "Error: File private key tidak ditemukan: $path")
                f.readText().trim()
            }
            ?: System.getenv("NERP_VENDOR_PRIVATE_KEY")?.trim()?.takeIf { it.isNotEmpty() }
            ?: return LicenseCliResult(1, "Error: Berikan --key <base64>, --key-file <path>, atau env NERP_VENDOR_PRIVATE_KEY.")

        val now = clock.now()
        val issuedEpoch = now.epochSeconds
        val expiresEpoch = issuedEpoch + (days * 86_400L)
        val dateTag = java.time.Instant.ofEpochSecond(issuedEpoch).atOffset(ZoneOffset.UTC).format(dateFmt)
        val licenseId = opts["id"]?.trim()?.takeIf { it.isNotEmpty() }
            ?: "LIC-$dateTag-${UUID.randomUUID().toString().substring(0, 6).uppercase()}"
        val hw = opts["hw"]?.trim()?.takeIf { it.isNotEmpty() }

        val payload = LicensePayload(
            licenseId = licenseId,
            companyName = company,
            maxBranches = branches,
            maxUsers = users,
            issuedAtEpochSec = issuedEpoch,
            expiresAtEpochSec = expiresEpoch,
            hardwareFingerprint = hw,
        )

        val token = runCatching { LicenseCrypto.sign(payload, privateKey) }
            .getOrElse { return LicenseCliResult(1, "Error saat menandatangani Ed25519: ${it.message}") }

        val outFile = opts["out"]?.trim()?.takeIf { it.isNotEmpty() }
        if (outFile != null) {
            File(outFile).apply { parentFile?.mkdirs(); writeText(token + "\n") }
        }

        val text = buildString {
            appendLine("=== NERP Enterprise License Issued ===")
            appendLine("License ID          : $licenseId")
            appendLine("Perusahaan          : $company")
            appendLine("Kuota Cabang        : $branches")
            appendLine("Kuota Pengguna      : $users")
            appendLine("Berlaku Sampai (UTC): ${Instant.fromEpochSeconds(expiresEpoch)}")
            appendLine("Hardware Lock       : ${hw ?: "Tidak dikunci (floating)"}")
            if (outFile != null) appendLine("Disimpan ke file    : $outFile")
            appendLine()
            appendLine("SIGNED_LICENSE_TOKEN:")
            appendLine(token)
        }
        return LicenseCliResult(exitCode = 0, output = text, generatedToken = token)
    }

    private fun handleVerify(opts: Map<String, String>, clock: Clock): LicenseCliResult {
        val token = opts["token"]?.trim()?.takeIf { it.isNotEmpty() }
            ?: opts["token-file"]?.let { path ->
                val f = File(path)
                if (!f.exists()) return LicenseCliResult(1, "Error: File token tidak ditemukan: $path")
                f.readText().trim()
            }
            ?: return LicenseCliResult(1, "Error: --token atau --token-file wajib diisi.")

        val publicKey = opts["pub"]?.trim()?.takeIf { it.isNotEmpty() }
            ?: opts["pub-file"]?.let { path ->
                val f = File(path)
                if (!f.exists()) return LicenseCliResult(1, "Error: File public key tidak ditemukan: $path")
                f.readText().trim()
            }
            ?: System.getenv("NERP_LICENSE_PUBLIC_KEY")?.trim()?.takeIf { it.isNotEmpty() }
            ?: return LicenseCliResult(1, "Error: Berikan --pub <base64>, --pub-file <path>, atau env NERP_LICENSE_PUBLIC_KEY.")

        val hw = opts["hw"]?.trim()?.takeIf { it.isNotEmpty() }

        return when (val res = LicenseCrypto.verify(token, publicKey, hw, clock = clock)) {
            is LicenseVerificationResult.Valid -> {
                val p = res.payload
                val text = buildString {
                    appendLine("STATUS: VALID")
                    appendLine("License ID          : ${p.licenseId}")
                    appendLine("Perusahaan          : ${p.companyName}")
                    appendLine("Kuota Cabang        : ${p.maxBranches}")
                    appendLine("Kuota Pengguna      : ${p.maxUsers}")
                    appendLine("Berlaku Sampai (UTC): ${Instant.fromEpochSeconds(p.expiresAtEpochSec)}")
                    appendLine("Hardware Lock       : ${p.hardwareFingerprint ?: "Tidak dikunci"}")
                }
                LicenseCliResult(0, text)
            }

            is LicenseVerificationResult.Invalid -> {
                LicenseCliResult(2, "STATUS: INVALID — ${res.reason}")
            }
        }
    }

    private fun handleFingerprint(): LicenseCliResult {
        val fp = HardwareFingerprintProvider.currentFingerprint()
        return LicenseCliResult(
            exitCode = 0,
            output = "HARDWARE_FINGERPRINT_SHA256=$fp\n",
        )
    }

    private fun parseFlags(raw: List<String>): Map<String, String> {
        val map = mutableMapOf<String, String>()
        var i = 0
        while (i < raw.size) {
            val arg = raw[i]
            if (arg.startsWith("--")) {
                val clean = arg.removePrefix("--")
                val eqIdx = clean.indexOf('=')
                if (eqIdx > 0) {
                    map[clean.substring(0, eqIdx)] = clean.substring(eqIdx + 1)
                } else if (i + 1 < raw.size && !raw[i + 1].startsWith("--")) {
                    map[clean] = raw[i + 1]
                    i++
                } else {
                    map[clean] = "true"
                }
            }
            i++
        }
        return map
    }

    private fun usageText(): String = """
        NERP Enterprise Developer License Studio & CLI (Ed25519)
        
        Cara Paling Simpel (Tanpa Hafal Flag):
          (tanpa argumen)       Buka jendela GUI Vendor License Studio (atau Wizard tanya-jawab di terminal).
          init [--dir <dir>]    Inisialisasi otomatis kunci master developer di ./vendor-keys (aman, tidak menimpa).
          wizard [--dir <dir>]  Tanya-jawab interaktif di terminal untuk menerbitkan lisensi klien.
          gui [--dir <dir>]     Buka aplikasi jendela grafis Vendor License Studio.
        
        Perintah Lanjutan (Otomatisasi/Skrip):
          keygen [--out-dir <dir>]
          issue --company "<Nama PT>" --branches <N> --users <N> --days <Hari> [--id <LIC-ID>] [--hw <SHA256>] (--key <BASE64> | --key-file <PATH>) [--out <FILE>]
          verify (--token <TOKEN> | --token-file <PATH>) (--pub <BASE64> | --pub-file <PATH>) [--hw <SHA256>]
          fingerprint
    """.trimIndent()
}

fun main(args: Array<String>) {
    if (args.isEmpty()) {
        LicenseStudio.launchAuto()
        return
    }
    when (args[0].lowercase()) {
        "gui" -> {
            val dirArg = args.drop(1).windowed(2).firstOrNull { it[0] == "--dir" }?.get(1)
            LicenseStudio.launchSwingGui(dirArg?.let { File(it) } ?: VendorWorkspace.defaultDir())
            return
        }
        "wizard" -> {
            val dirArg = args.drop(1).windowed(2).firstOrNull { it[0] == "--dir" }?.get(1)
            LicenseStudio.runInteractiveWizard(dirArg?.let { File(it) } ?: VendorWorkspace.defaultDir())
            return
        }
    }
    val result = LicenseCli.execute(args)
    println(result.output)
    if (result.exitCode != 0) {
        kotlin.system.exitProcess(result.exitCode)
    }
}
