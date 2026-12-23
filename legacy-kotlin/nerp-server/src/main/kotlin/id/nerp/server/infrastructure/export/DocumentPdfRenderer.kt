package id.nerp.server.infrastructure.export

import id.nerp.shared.dto.CompanyPrintProfileDto
import org.apache.pdfbox.pdmodel.PDDocument
import org.apache.pdfbox.pdmodel.PDPage
import org.apache.pdfbox.pdmodel.PDPageContentStream
import org.apache.pdfbox.pdmodel.common.PDRectangle
import org.apache.pdfbox.pdmodel.font.PDType1Font
import org.apache.pdfbox.pdmodel.font.Standard14Fonts
import java.io.ByteArrayOutputStream
import java.math.BigDecimal
import java.text.NumberFormat
import java.util.Locale

data class PrintableDocumentColumn(
    val title: String,
    val widthRatio: Float,
    val alignRight: Boolean = false,
)

data class PrintableDocumentPayload(
    val docTitle: String,
    val docNumber: String,
    val docDate: String,
    val statusLabel: String,
    val profile: CompanyPrintProfileDto,
    val partyLabel: String,
    val partyName: String,
    val partyDetails: List<String>,
    val metaPairs: List<Pair<String, String>>,
    val columns: List<PrintableDocumentColumn>,
    val rows: List<List<String>>,
    val totals: List<Pair<String, String>>,
    val notes: String? = null,
    val signatureLabels: List<String> = listOf("Disiapkan Oleh", "Disetujui Oleh", "Diterima Oleh"),
)

/**
 * Renderer PDF Dokumen Bisnis Enterprise NERP berbasis Apache PDFBox 3 (A4 Portrait).
 * Mendukung kop perusahaan per cabang, tabel item multi-halaman, ringkasan pajak/total,
 * info rekening bank, catatan, dan blok tanda tangan.
 */
object DocumentPdfRenderer {

    private val idLocale = Locale.forLanguageTag("id-ID")

    fun formatMoneyId(amount: BigDecimal?): String {
        val v = amount ?: BigDecimal.ZERO
        val nf = NumberFormat.getNumberInstance(idLocale).apply {
            minimumFractionDigits = 0
            maximumFractionDigits = 2
        }
        return "Rp ${nf.format(v)}"
    }

    fun formatQty(qty: BigDecimal?): String {
        val v = (qty ?: BigDecimal.ZERO).stripTrailingZeros()
        return if (v.scale() <= 0) v.toBigInteger().toString() else v.toPlainString()
    }

    fun render(payload: PrintableDocumentPayload): ByteArray {
        PDDocument().use { doc ->
            val fontBold = PDType1Font(Standard14Fonts.FontName.HELVETICA_BOLD)
            val fontRegular = PDType1Font(Standard14Fonts.FontName.HELVETICA)
            val fontOblique = PDType1Font(Standard14Fonts.FontName.HELVETICA_OBLIQUE)

            val pageRect = PDRectangle.A4 // 595 x 842 pt
            val margin = 36f
            val usableWidth = pageRect.width - 2 * margin

            var page = PDPage(pageRect)
            doc.addPage(page)
            var cs = PDPageContentStream(doc, page)
            var y = pageRect.height - margin

            fun drawText(
                text: String,
                x: Float,
                yPos: Float,
                font: PDType1Font = fontRegular,
                size: Float = 9f,
                r: Float = 0.08f,
                g: Float = 0.12f,
                b: Float = 0.18f,
            ) {
                val safe = sanitize(text)
                cs.beginText()
                cs.setNonStrokingColor(r, g, b)
                cs.setFont(font, size)
                cs.newLineAtOffset(x, yPos)
                cs.showText(safe)
                cs.endText()
            }

            fun drawRightText(
                text: String,
                rightX: Float,
                yPos: Float,
                font: PDType1Font = fontRegular,
                size: Float = 9f,
                r: Float = 0.08f,
                g: Float = 0.12f,
                b: Float = 0.18f,
            ) {
                val safe = sanitize(text)
                val tw = font.getStringWidth(safe) / 1000f * size
                drawText(safe, (rightX - tw).coerceAtLeast(margin), yPos, font, size, r, g, b)
            }

            fun drawHeaderBanner(continued: Boolean = false) {
                // Navy top header bar
                cs.setNonStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
                cs.addRect(margin, y - 48f, usableWidth, 48f)
                cs.fill()

                drawText(payload.profile.companyName, margin + 12f, y - 20f, fontBold, 13f, 1f, 1f, 1f)
                val subline = listOfNotNull(
                    payload.profile.tagline?.takeIf { it.isNotBlank() },
                    payload.profile.taxIdNpwp?.takeIf { it.isNotBlank() }?.let { "NPWP: $it" },
                ).joinToString(" | ")
                if (subline.isNotBlank()) {
                    drawText(truncate(subline, 72), margin + 12f, y - 36f, fontRegular, 8f, 0.82f, 0.88f, 0.96f)
                }

                val titleText = if (continued) "${payload.docTitle} (Lanjutan)" else payload.docTitle
                drawRightText(titleText, margin + usableWidth - 12f, y - 21f, fontBold, 11.5f, 1f, 1f, 1f)
                drawRightText(payload.docNumber, margin + usableWidth - 12f, y - 36f, fontRegular, 9f, 0.96f, 0.78f, 0.28f)
                y -= 58f

                if (!continued) {
                    val contact = listOfNotNull(
                        payload.profile.address?.takeIf { it.isNotBlank() },
                        payload.profile.phone?.takeIf { it.isNotBlank() }?.let { "Telp: $it" },
                        payload.profile.email?.takeIf { it.isNotBlank() },
                    ).joinToString(" • ")
                    if (contact.isNotBlank()) {
                        drawText(truncate(contact, 105), margin, y, fontRegular, 8f, 0.35f, 0.40f, 0.48f)
                        y -= 14f
                    }
                    cs.setStrokingColor(0.84f, 0.87f, 0.91f)
                    cs.setLineWidth(0.75f)
                    cs.moveTo(margin, y)
                    cs.lineTo(margin + usableWidth, y)
                    cs.stroke()
                    y -= 14f
                }
            }

            fun drawPartyAndMetaSection() {
                val leftX = margin
                val rightBoxX = margin + usableWidth * 0.56f
                val startY = y

                drawText(payload.partyLabel.uppercase(), leftX, y, fontBold, 8f, 0.36f, 0.42f, 0.50f)
                y -= 13f
                drawText(truncate(payload.partyName, 48), leftX, y, fontBold, 10.5f)
                y -= 12f
                payload.partyDetails.filter { it.isNotBlank() }.take(4).forEach { line ->
                    drawText(truncate(line, 52), leftX, y, fontRegular, 8.5f, 0.28f, 0.33f, 0.40f)
                    y -= 11f
                }

                var ry = startY
                val metaList = listOf(
                    "Tanggal" to payload.docDate,
                    "Status" to payload.statusLabel,
                ) + payload.metaPairs
                metaList.take(6).forEach { (k, v) ->
                    drawText("$k:", rightBoxX, ry, fontBold, 8.5f, 0.32f, 0.38f, 0.46f)
                    drawRightText(truncate(v, 32), margin + usableWidth, ry, fontRegular, 8.5f)
                    ry -= 12f
                }

                y = minOf(y, ry) - 10f
            }

            val totalRatio = payload.columns.sumOf { it.widthRatio.toDouble() }.toFloat().coerceAtLeast(1f)
            val colWidths = payload.columns.map { usableWidth * (it.widthRatio / totalRatio) }

            fun drawTableHeader() {
                cs.setNonStrokingColor(241 / 255f, 245 / 255f, 249 / 255f)
                cs.addRect(margin, y - 18f, usableWidth, 18f)
                cs.fill()

                cs.setStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
                cs.setLineWidth(0.8f)
                cs.moveTo(margin, y - 18f)
                cs.lineTo(margin + usableWidth, y - 18f)
                cs.stroke()

                var x = margin
                payload.columns.forEachIndexed { idx, col ->
                    val w = colWidths[idx]
                    if (col.alignRight) {
                        drawRightText(col.title, x + w - 4f, y - 12.5f, fontBold, 8f, 0.06f, 0.14f, 0.28f)
                    } else {
                        drawText(col.title, x + 4f, y - 12.5f, fontBold, 8f, 0.06f, 0.14f, 0.28f)
                    }
                    x += w
                }
                y -= 24f
            }

            fun startNewPage() {
                cs.close()
                page = PDPage(pageRect)
                doc.addPage(page)
                cs = PDPageContentStream(doc, page)
                y = pageRect.height - margin
                drawHeaderBanner(continued = true)
                drawTableHeader()
            }

            drawHeaderBanner(continued = false)
            drawPartyAndMetaSection()
            drawTableHeader()

            payload.rows.forEachIndexed { rowIdx, row ->
                if (y < 140f) {
                    startNewPage()
                }
                if (rowIdx % 2 == 1) {
                    cs.setNonStrokingColor(0.985f, 0.99f, 0.995f)
                    cs.addRect(margin, y - 4f, usableWidth, 16f)
                    cs.fill()
                }
                var x = margin
                payload.columns.forEachIndexed { colIdx, col ->
                    val w = colWidths[colIdx]
                    val maxChars = (w / 4.8f).toInt().coerceAtLeast(6)
                    val cellVal = truncate(row.getOrNull(colIdx).orEmpty(), maxChars)
                    if (col.alignRight) {
                        drawRightText(cellVal, x + w - 4f, y, fontRegular, 8.2f)
                    } else {
                        drawText(cellVal, x + 4f, y, fontRegular, 8.2f)
                    }
                    x += w
                }
                cs.setStrokingColor(0.90f, 0.92f, 0.95f)
                cs.setLineWidth(0.35f)
                cs.moveTo(margin, y - 4f)
                cs.lineTo(margin + usableWidth, y - 4f)
                cs.stroke()
                y -= 16f
            }

            // Ensure room for Totals + Notes + Signatures
            if (y < 185f) {
                cs.close()
                page = PDPage(pageRect)
                doc.addPage(page)
                cs = PDPageContentStream(doc, page)
                y = pageRect.height - margin
                drawHeaderBanner(continued = true)
            }

            y -= 8f
            val totalBoxLeft = margin + usableWidth * 0.56f
            val totalBoxWidth = usableWidth * 0.44f
            payload.totals.forEachIndexed { idx, (label, value) ->
                val isGrand = idx == payload.totals.lastIndex
                if (isGrand) {
                    cs.setNonStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
                    cs.addRect(totalBoxLeft, y - 5f, totalBoxWidth, 19f)
                    cs.fill()
                    drawText(label, totalBoxLeft + 8f, y + 1f, fontBold, 9.2f, 1f, 1f, 1f)
                    drawRightText(value, margin + usableWidth - 8f, y + 1f, fontBold, 9.5f, 1f, 1f, 1f)
                    y -= 24f
                } else {
                    drawText(label, totalBoxLeft + 8f, y, fontRegular, 8.8f, 0.30f, 0.35f, 0.42f)
                    drawRightText(value, margin + usableWidth - 8f, y, fontBold, 8.8f)
                    y -= 14f
                }
            }

            // Bank Info & Notes
            val extraLines = buildList {
                payload.notes?.takeIf { it.isNotBlank() }?.let { add("Catatan: $it") }
                payload.profile.bankInfo?.takeIf { it.isNotBlank() }?.let { add("Rekening Transfer: $it") }
            }
            if (extraLines.isNotEmpty()) {
                y -= 4f
                extraLines.forEach { line ->
                    drawText(truncate(line, 102), margin, y, fontRegular, 8.2f, 0.25f, 0.30f, 0.38f)
                    y -= 12f
                }
            }

            // Signature columns
            if (payload.signatureLabels.isNotEmpty()) {
                y -= 18f
                val sigWidth = usableWidth / payload.signatureLabels.size
                payload.signatureLabels.forEachIndexed { idx, label ->
                    val sx = margin + idx * sigWidth + 8f
                    drawText(label, sx, y, fontBold, 8.5f, 0.30f, 0.35f, 0.42f)
                    cs.setStrokingColor(0.55f, 0.60f, 0.68f)
                    cs.setLineWidth(0.6f)
                    cs.moveTo(sx, y - 42f)
                    cs.lineTo(sx + sigWidth - 36f, y - 42f)
                    cs.stroke()
                    drawText("( ............................... )", sx, y - 53f, fontRegular, 7.5f, 0.45f, 0.50f, 0.58f)
                }
            }

            // Footer note at bottom of last page
            val footer = payload.profile.footerNote?.takeIf { it.isNotBlank() }
                ?: "Dicetak oleh NERP Enterprise Resource Planning System"
            drawText(truncate(footer, 110), margin, 24f, fontOblique, 7.5f, 0.45f, 0.50f, 0.56f)

            cs.close()
            return ByteArrayOutputStream().use { bos ->
                doc.save(bos)
                bos.toByteArray()
            }
        }
    }

    private fun sanitize(input: String): String =
        input.replace('\n', ' ').replace('\r', ' ').replace('\t', ' ')
            .map { ch -> if (ch.code in 32..126 || ch.code in 160..255) ch else ' ' }
            .joinToString("")

    private fun truncate(input: String, maxLen: Int): String {
        val clean = sanitize(input)
        return if (clean.length <= maxLen) clean else clean.take((maxLen - 3).coerceAtLeast(1)) + "..."
    }
}
