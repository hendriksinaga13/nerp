package id.nerp.license

import kotlinx.datetime.Clock
import kotlinx.datetime.Instant
import java.awt.BorderLayout
import java.awt.Color
import java.awt.Dimension
import java.awt.FlowLayout
import java.awt.Font
import java.awt.GraphicsEnvironment
import java.awt.GridBagConstraints
import java.awt.GridBagLayout
import java.awt.Insets
import java.awt.Toolkit
import java.awt.datatransfer.StringSelection
import java.io.BufferedReader
import java.io.File
import java.io.InputStreamReader
import java.nio.file.Files
import java.nio.file.attribute.PosixFilePermission
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.util.UUID
import javax.swing.BorderFactory
import javax.swing.Box
import javax.swing.BoxLayout
import javax.swing.JButton
import javax.swing.JComboBox
import javax.swing.JFrame
import javax.swing.JLabel
import javax.swing.JOptionPane
import javax.swing.JPanel
import javax.swing.JScrollPane
import javax.swing.JTextArea
import javax.swing.JTextField
import javax.swing.SwingUtilities
import javax.swing.UIManager

enum class LicensePreset(
    val label: String,
    val maxBranches: Int,
    val maxUsers: Int,
    val defaultDays: Long,
) {
    TRIAL("Trial / Evaluasi (1 Cabang, 5 User, 30 Hari)", 1, 5, 30),
    STARTER("Starter (2 Cabang, 15 User, 1 Tahun)", 2, 15, 365),
    BUSINESS("Business (10 Cabang, 50 User, 1 Tahun)", 10, 50, 365),
    ENTERPRISE("Enterprise (50 Cabang, 250 User, 1 Tahun)", 50, 250, 365),
    UNLIMITED("Unlimited Korporat (999 Cabang, 9999 User, 3 Tahun)", 999, 9999, 1095),
}

data class VendorInitResult(
    val workspaceDir: File,
    val createdNew: Boolean,
    val publicKeyBase64: String,
    val privateKeyFile: File,
    val publicKeyFile: File,
    val clientEnvFile: File,
)

data class IssuedLicenseRecord(
    val licenseId: String,
    val companyName: String,
    val maxBranches: Int,
    val maxUsers: Int,
    val expiresAtUtc: String,
    val hardwareFingerprint: String?,
    val token: String,
    val savedFile: File,
)

/**
 * Manajemen workspace lokal developer (`./vendor-keys`) dengan auto-inisialisasi kunci Ed25519
 * yang aman (tidak pernah menimpa kunci lama) serta pencatatan riwayat lisensi terbit.
 */
object VendorWorkspace {
    private val dateFmt = DateTimeFormatter.ofPattern("yyyyMMdd")

    fun defaultDir(): File = File("vendor-keys")

    fun ensureInitialized(dir: File = defaultDir()): VendorInitResult {
        dir.mkdirs()
        val privFile = File(dir, "vendor_private.key")
        val pubFile = File(dir, "vendor_public.key")
        val envFile = File(dir, "client-server.env")

        if (privFile.exists() && pubFile.exists()) {
            val pub = pubFile.readText().trim()
            if (!envFile.exists()) {
                writeClientEnvHint(envFile, pub)
            }
            return VendorInitResult(dir, createdNew = false, pub, privFile, pubFile, envFile)
        }

        val kp = LicenseCrypto.generateKeyPair()
        writeKeyPairFiles(dir, kp, writeClientEnv = true)
        return VendorInitResult(dir, createdNew = true, kp.publicKeyBase64, privFile, pubFile, envFile)
    }

    /** Menulis pasangan file kunci vendor Ed25519 dengan izin POSIX 600 pada private key. */
    fun writeKeyPairFiles(dir: File, kp: LicenseKeyPair, writeClientEnv: Boolean = true): Pair<File, File> {
        dir.mkdirs()
        val privFile = File(dir, "vendor_private.key")
        val pubFile = File(dir, "vendor_public.key")
        privFile.writeText(kp.privateKeyBase64 + "\n")
        pubFile.writeText(kp.publicKeyBase64 + "\n")
        if (writeClientEnv) {
            writeClientEnvHint(File(dir, "client-server.env"), kp.publicKeyBase64)
        }
        runCatching {
            Files.setPosixFilePermissions(
                privFile.toPath(),
                setOf(PosixFilePermission.OWNER_READ, PosixFilePermission.OWNER_WRITE),
            )
        }
        return privFile to pubFile
    }

    /** Membentuk LicensePayload tervalidasi dengan format ID konsisten antara CLI & Studio. */
    fun buildPayload(
        companyName: String,
        maxBranches: Int,
        maxUsers: Int,
        days: Long,
        hardwareFingerprint: String? = null,
        customLicenseId: String? = null,
        clock: Clock = Clock.System,
    ): LicensePayload {
        val cleanCompany = companyName.trim()
        require(cleanCompany.isNotEmpty()) { "Nama perusahaan tidak boleh kosong." }
        require(maxBranches > 0) { "Kuota cabang harus > 0." }
        require(maxUsers > 0) { "Kuota pengguna harus > 0." }
        require(days > 0) { "Masa berlaku hari harus > 0." }

        val nowSec = clock.now().epochSeconds
        val expSec = nowSec + (days * 86_400L)
        val dateTag = java.time.Instant.ofEpochSecond(nowSec).atOffset(ZoneOffset.UTC).format(dateFmt)
        val licenseId = customLicenseId?.trim()?.takeIf { it.isNotEmpty() }
            ?: "LIC-$dateTag-${UUID.randomUUID().toString().substring(0, 6).uppercase()}"
        val hw = hardwareFingerprint?.trim()?.takeIf { it.isNotEmpty() }

        return LicensePayload(
            licenseId = licenseId,
            companyName = cleanCompany,
            maxBranches = maxBranches,
            maxUsers = maxUsers,
            issuedAtEpochSec = nowSec,
            expiresAtEpochSec = expSec,
            hardwareFingerprint = hw,
        )
    }

    fun issueAndRecord(
        dir: File = defaultDir(),
        companyName: String,
        maxBranches: Int,
        maxUsers: Int,
        days: Long,
        hardwareFingerprint: String? = null,
        customLicenseId: String? = null,
        clock: Clock = Clock.System,
    ): IssuedLicenseRecord {
        val init = ensureInitialized(dir)
        val payload = buildPayload(
            companyName = companyName,
            maxBranches = maxBranches,
            maxUsers = maxUsers,
            days = days,
            hardwareFingerprint = hardwareFingerprint,
            customLicenseId = customLicenseId,
            clock = clock,
        )
        val cleanCompany = payload.companyName
        val licenseId = payload.licenseId
        val hw = payload.hardwareFingerprint
        val nowSec = payload.issuedAtEpochSec
        val expSec = payload.expiresAtEpochSec
        val privKey = init.privateKeyFile.readText().trim()
        val token = LicenseCrypto.sign(payload, privKey)
        val expiresIso = Instant.fromEpochSeconds(expSec).toString()

        val licensesDir = File(dir, "licenses").apply { mkdirs() }
        val safeSlug = cleanCompany.lowercase().replace(Regex("[^a-z0-9]+"), "-").trim('-').take(32).ifEmpty { "klien" }
        val licFile = File(licensesDir, "${safeSlug}_$licenseId.lic")
        licFile.writeText(
            buildString {
                appendLine("# NERP Enterprise License File")
                appendLine("# Perusahaan    : $cleanCompany")
                appendLine("# License ID    : $licenseId")
                appendLine("# Kuota         : $maxBranches cabang, $maxUsers pengguna")
                appendLine("# Berlaku s/d   : $expiresIso")
                appendLine("# Hardware Lock : ${hw ?: "Bebas perangkat"}")
                appendLine("# Cara pakai    : Salin baris token di bawah ini lalu tempel di menu Administrasi Sistem -> Konfigurasi & Sesi -> Aktivasi Lisensi")
                appendLine()
                appendLine(token)
            },
        )

        val csvFile = File(dir, "issued_licenses.csv")
        if (!csvFile.exists()) {
            csvFile.writeText("issued_at_utc,license_id,company_name,max_branches,max_users,expires_at_utc,hardware_lock,file_name\n")
        }
        val escapedCompany = cleanCompany.replace("\"", "\"\"")
        csvFile.appendText(
            "${Instant.fromEpochSeconds(nowSec)},$licenseId,\"$escapedCompany\",$maxBranches,$maxUsers,$expiresIso,${hw ?: ""},${licFile.name}\n",
        )

        return IssuedLicenseRecord(
            licenseId = licenseId,
            companyName = cleanCompany,
            maxBranches = maxBranches,
            maxUsers = maxUsers,
            expiresAtUtc = expiresIso,
            hardwareFingerprint = hw,
            token = token,
            savedFile = licFile,
        )
    }

    private fun writeClientEnvHint(envFile: File, pubKey: String) {
        envFile.writeText(
            """
            # Tempel baris ini ke file `.env` milik nerp-server klien Anda:
            NERP_LICENSE_PUBLIC_KEY=$pubKey
            """.trimIndent() + "\n",
        )
    }
}

/**
 * Antarmuka ramah pengguna untuk developer:
 * - Mode GUI visual (Windows/macOS/Linux Desktop)
 * - Mode Tanya-Jawab Interaktif di terminal (fallback otomatis untuk headless/SSH)
 */
object LicenseStudio {

    fun launchAuto(dir: File = VendorWorkspace.defaultDir()) {
        if (GraphicsEnvironment.isHeadless()) {
            runInteractiveWizard(dir)
        } else {
            launchSwingGui(dir)
        }
    }

    fun runInteractiveWizard(dir: File = VendorWorkspace.defaultDir()) {
        val reader = BufferedReader(InputStreamReader(System.`in`))
        val init = VendorWorkspace.ensureInitialized(dir)

        println("============================================================")
        println("   NERP Enterprise — Asisten Penerbitan Lisensi Developer")
        println("============================================================")
        if (init.createdNew) {
            println("✔ Kunci Master Developer baru berhasil diinisialisasi di: ${init.workspaceDir.absolutePath}")
        } else {
            println("✔ Menggunakan Kunci Master Developer yang sudah ada di: ${init.workspaceDir.absolutePath}")
        }
        println()
        println("LANGKAH 1 (Cukup 1x per server klien — pasang di .env server klien):")
        println("  NERP_LICENSE_PUBLIC_KEY=${init.publicKeyBase64}")
        println("  (Tersimpan juga di: ${init.clientEnvFile.absolutePath})")
        println()
        println("LANGKAH 2 — Isi data klien untuk menerbitkan token lisensi:")

        fun ask(label: String): String? {
            print(label)
            System.out.flush()
            return reader.readLine()?.trim()
        }

        val company = ask("1. Nama Perusahaan Klien [PT Distribusi Nusantara]: ")
            .orEmpty()
            .ifEmpty { "PT Distribusi Nusantara" }

        println("2. Pilih Paket Kuota:")
        LicensePreset.entries.forEachIndexed { idx, p ->
            println("   ${idx + 1}) ${p.label}")
        }
        println("   6) Custom (isi manual cabang & user)")
        val choice = ask("   Pilihan Anda [3 = Business]: ")?.toIntOrNull() ?: 3

        val (branches, users, defaultDays) = if (choice in 1..LicensePreset.entries.size) {
            val preset = LicensePreset.entries[choice - 1]
            Triple(preset.maxBranches, preset.maxUsers, preset.defaultDays)
        } else {
            val b = ask("   Jumlah Maksimum Cabang [5]: ")?.toIntOrNull()?.coerceAtLeast(1) ?: 5
            val u = ask("   Jumlah Maksimum Pengguna [25]: ")?.toIntOrNull()?.coerceAtLeast(1) ?: 25
            Triple(b, u, 365L)
        }

        val days = ask("3. Masa Berlaku dalam hari [$defaultDays]: ")?.toLongOrNull()?.coerceAtLeast(1L) ?: defaultDays

        val hw = ask("4. Hardware Fingerprint Klien (tekan Enter untuk bebas perangkat): ")?.takeIf { it.isNotEmpty() }

        val issued = VendorWorkspace.issueAndRecord(
            dir = dir,
            companyName = company,
            maxBranches = branches,
            maxUsers = users,
            days = days,
            hardwareFingerprint = hw,
        )

        println()
        println("============================================================")
        println("✔ LISENSI BERHASIL DITERBITKAN!")
        println("============================================================")
        println("License ID    : ${issued.licenseId}")
        println("Perusahaan    : ${issued.companyName}")
        println("Kuota         : ${issued.maxBranches} Cabang / ${issued.maxUsers} Pengguna")
        println("Berlaku s/d   : ${issued.expiresAtUtc.take(10)}")
        println("File Tersimpan: ${issued.savedFile.absolutePath}")
        println()
        println("KIRIM TOKEN INI KE KLIEN (klien tempel di menu Administrasi Sistem -> Konfigurasi & Sesi):")
        println(issued.token)
        println("============================================================")
    }

    fun launchSwingGui(dir: File = VendorWorkspace.defaultDir()) {
        val init = VendorWorkspace.ensureInitialized(dir)

        SwingUtilities.invokeLater {
            runCatching { UIManager.setLookAndFeel(UIManager.getSystemLookAndFeelClassName()) }

            val frame = JFrame("NERP Vendor License Studio — Penerbit Lisensi Developer").apply {
                defaultCloseOperation = JFrame.EXIT_ON_CLOSE
                minimumSize = Dimension(760, 620)
                setSize(800, 660)
                setLocationRelativeTo(null)
            }

            val navy = Color(10, 31, 68)
            val accent = Color(245, 138, 31)

            val root = JPanel(BorderLayout(12, 12)).apply {
                border = BorderFactory.createEmptyBorder(14, 16, 14, 16)
            }

            // Header Banner
            val header = JPanel(BorderLayout()).apply {
                background = navy
                border = BorderFactory.createEmptyBorder(12, 16, 12, 16)
                add(
                    JLabel("NERP Enterprise — Vendor License Studio (Ed25519)").apply {
                        foreground = Color.WHITE
                        font = Font("SansSerif", Font.BOLD, 16)
                    },
                    BorderLayout.NORTH,
                )
                add(
                    JLabel("Folder Kunci: ${init.workspaceDir.absolutePath} (${if (init.createdNew) "Baru Diinisialisasi" else "Siap Pakai"})").apply {
                        foreground = Color(200, 215, 240)
                        font = Font("SansSerif", Font.PLAIN, 12)
                    },
                    BorderLayout.SOUTH,
                )
            }
            root.add(header, BorderLayout.NORTH)

            val center = JPanel().apply {
                layout = BoxLayout(this, BoxLayout.Y_AXIS)
            }

            // Step 1: Public Key Card
            val pubPanel = JPanel(BorderLayout(8, 6)).apply {
                border = BorderFactory.createTitledBorder("Langkah 1 (1x per server klien) — Pasang di file .env nerp-server")
            }
            val pubField = JTextField("NERP_LICENSE_PUBLIC_KEY=${init.publicKeyBase64}").apply {
                isEditable = false
                font = Font("Monospaced", Font.PLAIN, 12)
            }
            val copyPubBtn = JButton("Salin .env").apply {
                addActionListener {
                    copyToClipboard(pubField.text)
                    JOptionPane.showMessageDialog(frame, "Baris NERP_LICENSE_PUBLIC_KEY berhasil disalin!\nTempelkan ke file .env milik nerp-server klien.")
                }
            }
            pubPanel.add(pubField, BorderLayout.CENTER)
            pubPanel.add(copyPubBtn, BorderLayout.EAST)
            center.add(pubPanel)
            center.add(Box.createVerticalStrut(10))

            // Step 2: Client Form
            val formPanel = JPanel(GridBagLayout()).apply {
                border = BorderFactory.createTitledBorder("Langkah 2 — Buat Token Lisensi untuk Klien Baru")
            }
            val gbc = GridBagConstraints().apply {
                insets = Insets(5, 6, 5, 6)
                fill = GridBagConstraints.HORIZONTAL
                anchor = GridBagConstraints.WEST
            }

            val companyField = JTextField("PT Distribusi Nusantara", 28)
            val presetBox = JComboBox(LicensePreset.entries.map { it.label }.toTypedArray()).apply {
                selectedIndex = 2 // Business default
            }
            val branchesField = JTextField("10", 8)
            val usersField = JTextField("50", 8)
            val daysField = JTextField("365", 8)
            val hwField = JTextField("", 28)

            presetBox.addActionListener {
                val p = LicensePreset.entries[presetBox.selectedIndex]
                branchesField.text = p.maxBranches.toString()
                usersField.text = p.maxUsers.toString()
                daysField.text = p.defaultDays.toString()
            }

            fun addRow(row: Int, label: String, comp: java.awt.Component) {
                gbc.gridx = 0; gbc.gridy = row; gbc.weightx = 0.0
                formPanel.add(JLabel(label), gbc)
                gbc.gridx = 1; gbc.gridy = row; gbc.weightx = 1.0
                formPanel.add(comp, gbc)
            }

            addRow(0, "Nama Perusahaan Klien:", companyField)
            addRow(1, "Pilih Paket Cepat:", presetBox)

            val quotaRow = JPanel(FlowLayout(FlowLayout.LEFT, 8, 0)).apply {
                add(JLabel("Max Cabang:")); add(branchesField)
                add(JLabel("Max User:")); add(usersField)
                add(JLabel("Masa Aktif (Hari):")); add(daysField)
            }
            addRow(2, "Detail Kuota:", quotaRow)
            addRow(3, "Hardware Fingerprint (opsional):", hwField)

            center.add(formPanel)
            center.add(Box.createVerticalStrut(10))

            // Step 3: Output Token Area
            val outPanel = JPanel(BorderLayout(8, 8)).apply {
                border = BorderFactory.createTitledBorder("Langkah 3 — Token Lisensi Siap Kirim ke Klien")
            }
            val tokenArea = JTextArea(5, 60).apply {
                lineWrap = true
                wrapStyleWord = false
                isEditable = false
                font = Font("Monospaced", Font.PLAIN, 12)
                text = "Klik 'Buat Token Lisensi' di bawah untuk menerbitkan token baru..."
            }
            val statusLabel = JLabel("Siap menerbitkan lisensi.").apply {
                font = Font("SansSerif", Font.PLAIN, 12)
            }

            val copyTokenBtn = JButton("Salin Token").apply {
                isEnabled = false
                addActionListener {
                    copyToClipboard(tokenArea.text.trim())
                    JOptionPane.showMessageDialog(frame, "Token lisensi disalin! Kirim token ini ke admin klien untuk ditempel di menu Aktivasi Lisensi.")
                }
            }

            val issueBtn = JButton("Buat Token Lisensi").apply {
                background = accent
                foreground = Color.WHITE
                font = Font("SansSerif", Font.BOLD, 13)
                addActionListener {
                    runCatching {
                        val issued = VendorWorkspace.issueAndRecord(
                            dir = dir,
                            companyName = companyField.text,
                            maxBranches = branchesField.text.trim().toInt(),
                            maxUsers = usersField.text.trim().toInt(),
                            days = daysField.text.trim().toLong(),
                            hardwareFingerprint = hwField.text,
                        )
                        tokenArea.text = issued.token
                        copyTokenBtn.isEnabled = true
                        statusLabel.text = "✔ Terbit: ${issued.licenseId} (${issued.companyName}) s/d ${issued.expiresAtUtc.take(10)} • File: ${issued.savedFile.name}"
                    }.onFailure { err ->
                        JOptionPane.showMessageDialog(frame, "Gagal menerbitkan lisensi: ${err.message}", "Error", JOptionPane.ERROR_MESSAGE)
                    }
                }
            }

            val btnBar = JPanel(FlowLayout(FlowLayout.RIGHT, 8, 0)).apply {
                add(copyTokenBtn)
                add(issueBtn)
            }

            outPanel.add(JScrollPane(tokenArea), BorderLayout.CENTER)
            outPanel.add(
                JPanel(BorderLayout()).apply {
                    add(statusLabel, BorderLayout.CENTER)
                    add(btnBar, BorderLayout.EAST)
                },
                BorderLayout.SOUTH,
            )
            center.add(outPanel)

            root.add(center, BorderLayout.CENTER)
            frame.contentPane = root
            frame.isVisible = true
        }
    }

    private fun copyToClipboard(text: String) {
        runCatching {
            Toolkit.getDefaultToolkit().systemClipboard.setContents(StringSelection(text), null)
        }
    }
}
