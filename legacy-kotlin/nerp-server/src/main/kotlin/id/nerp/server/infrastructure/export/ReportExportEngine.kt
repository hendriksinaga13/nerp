package id.nerp.server.infrastructure.export

import id.nerp.shared.dto.TabularReportDto
import org.apache.pdfbox.pdmodel.PDDocument
import org.apache.pdfbox.pdmodel.PDPage
import org.apache.pdfbox.pdmodel.PDPageContentStream
import org.apache.pdfbox.pdmodel.common.PDRectangle
import org.apache.pdfbox.pdmodel.font.PDType1Font
import org.apache.pdfbox.pdmodel.font.Standard14Fonts
import org.apache.poi.ss.usermodel.BorderStyle
import org.apache.poi.ss.usermodel.FillPatternType
import org.apache.poi.ss.usermodel.HorizontalAlignment
import org.apache.poi.xssf.usermodel.XSSFColor
import org.apache.poi.xssf.usermodel.XSSFWorkbook
import java.io.ByteArrayOutputStream

/**
 * Engine Ekspor Native NERP untuk Laporan Manajemen (Module 11):
 * - Excel (.xlsx) berbasis Apache POI (XSSFWorkbook) dengan styling Navy NERP.
 * - PDF (.pdf) berbasis Apache PDFBox 3 (A4 Landscape, tabel multi-halaman + ringkasan rekonsiliasi).
 */
object ReportExportEngine {

    fun exportToExcel(report: TabularReportDto): ByteArray {
        XSSFWorkbook().use { wb ->
            val sheetName = report.reportType.name.take(31)
            val sheet = wb.createSheet(sheetName)

            val navyColor = XSSFColor(byteArrayOf(0x0A.toByte(), 0x1F.toByte(), 0x44.toByte()), null)
            val lightBg = XSSFColor(byteArrayOf(0xF1.toByte(), 0xF5.toByte(), 0xF9.toByte()), null)

            val titleFont = wb.createFont().apply {
                bold = true
                fontHeightInPoints = 13
            }
            val titleStyle = wb.createCellStyle().apply { setFont(titleFont) }

            val headerFont = wb.createFont().apply {
                bold = true
                color = org.apache.poi.ss.usermodel.IndexedColors.WHITE.index
            }
            val headerStyle = wb.createCellStyle().apply {
                setFont(headerFont)
                setFillForegroundColor(navyColor)
                fillPattern = FillPatternType.SOLID_FOREGROUND
                borderBottom = BorderStyle.THIN
            }

            val cellStyle = wb.createCellStyle().apply {
                borderBottom = BorderStyle.HAIR
            }
            val numStyle = wb.createCellStyle().apply {
                borderBottom = BorderStyle.HAIR
                alignment = HorizontalAlignment.RIGHT
            }
            val summaryFont = wb.createFont().apply { bold = true }
            val summaryStyle = wb.createCellStyle().apply {
                setFont(summaryFont)
                setFillForegroundColor(lightBg)
                fillPattern = FillPatternType.SOLID_FOREGROUND
                borderTop = BorderStyle.THIN
            }

            // Title & metadata block
            var rowIdx = 0
            val rTitle = sheet.createRow(rowIdx++)
            rTitle.createCell(0).apply {
                setCellValue("NERP ENTERPRISE — ${report.title}")
                cellStyle.let { this.cellStyle = titleStyle }
            }
            val rMeta = sheet.createRow(rowIdx++)
            rMeta.createCell(0).setCellValue("Periode: ${report.dateFrom} s/d ${report.dateTo} | Dibuat: ${report.generatedAt} | Baris: ${report.rowCount}")

            val rRecon = sheet.createRow(rowIdx++)
            val reconLabel = if (report.reconciled) "TEREKONSILIASI" else "SELISIH"
            rRecon.createCell(0).setCellValue(
                "Rekonsiliasi [$reconLabel]: Total Laporan = ${report.reportTotalAmount.toPlainDecimalString()} | Sumber = ${report.reconciliationSourceTotal.toPlainDecimalString()} (${report.reconciliationNote})",
            )
            rowIdx++ // Blank spacer

            // Header row
            val headerRow = sheet.createRow(rowIdx++)
            report.columns.forEachIndexed { colIdx, col ->
                headerRow.createCell(colIdx).apply {
                    setCellValue(col.label)
                    this.cellStyle = headerStyle
                }
            }

            // Data rows
            report.rows.forEach { map ->
                val dataRow = sheet.createRow(rowIdx++)
                report.columns.forEachIndexed { colIdx, col ->
                    val rawVal = map[col.key] ?: ""
                    val cell = dataRow.createCell(colIdx)
                    val numericDouble = if (col.numeric) rawVal.replace(",", "").toDoubleOrNull() else null
                    if (numericDouble != null) {
                        cell.setCellValue(numericDouble)
                        cell.cellStyle = numStyle
                    } else {
                        cell.setCellValue(rawVal)
                        cell.cellStyle = cellStyle
                    }
                }
            }

            // Summary metrics footer
            rowIdx++
            report.summaryMetrics.forEach { m ->
                val sRow = sheet.createRow(rowIdx++)
                sRow.createCell(0).apply {
                    setCellValue(m.label)
                    this.cellStyle = summaryStyle
                }
                sRow.createCell(1).apply {
                    setCellValue(m.value)
                    this.cellStyle = summaryStyle
                }
            }

            report.columns.indices.forEach { colIdx ->
                runCatching { sheet.autoSizeColumn(colIdx) }
                    .onFailure { sheet.setColumnWidth(colIdx, 4800) }
            }

            return ByteArrayOutputStream().use { bos ->
                wb.write(bos)
                bos.toByteArray()
            }
        }
    }

    fun exportToPdf(report: TabularReportDto): ByteArray {
        PDDocument().use { doc ->
            val fontBold = PDType1Font(Standard14Fonts.FontName.HELVETICA_BOLD)
            val fontRegular = PDType1Font(Standard14Fonts.FontName.HELVETICA)
            val pageRect = PDRectangle(PDRectangle.A4.height, PDRectangle.A4.width) // Landscape A4
            val margin = 32f
            val usableWidth = pageRect.width - 2 * margin
            val colCount = report.columns.size.coerceAtLeast(1)
            val colWidth = usableWidth / colCount

            var page = PDPage(pageRect)
            doc.addPage(page)
            var cs = PDPageContentStream(doc, page)
            var y = pageRect.height - margin

            fun drawHeaderBanner() {
                // Deep Navy Header Bar (#0A1F44)
                cs.setNonStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
                cs.addRect(margin, y - 34f, usableWidth, 34f)
                cs.fill()

                cs.beginText()
                cs.setNonStrokingColor(1f, 1f, 1f)
                cs.setFont(fontBold, 12f)
                cs.newLineAtOffset(margin + 10f, y - 22f)
                cs.showText(sanitizePdfText("NERP ENTERPRISE — ${report.title}"))
                cs.endText()
                y -= 48f

                cs.beginText()
                cs.setNonStrokingColor(0.2f, 0.25f, 0.35f)
                cs.setFont(fontRegular, 8.5f)
                cs.newLineAtOffset(margin, y)
                val reconStatus = if (report.reconciled) "TEREKONSILIASI" else "SELISIH"
                cs.showText(
                    sanitizePdfText(
                        "Periode: ${report.dateFrom} s/d ${report.dateTo}  |  Total Baris: ${report.rowCount}  |  Rekonsiliasi [$reconStatus]: ${report.reportTotalAmount.toPlainDecimalString()}",
                    ),
                )
                cs.endText()
                y -= 18f
            }

            fun drawTableHeader() {
                cs.setNonStrokingColor(241 / 255f, 245 / 255f, 249 / 255f)
                cs.addRect(margin, y - 16f, usableWidth, 16f)
                cs.fill()

                cs.setNonStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
                cs.setFont(fontBold, 8f)
                report.columns.forEachIndexed { idx, col ->
                    cs.beginText()
                    cs.newLineAtOffset(margin + idx * colWidth + 3f, y - 11f)
                    cs.showText(sanitizePdfText(col.label).take((colWidth / 4.8f).toInt().coerceAtLeast(8)))
                    cs.endText()
                }
                y -= 20f
            }

            drawHeaderBanner()
            drawTableHeader()

            cs.setFont(fontRegular, 7.8f)
            val maxCharsPerCell = (colWidth / 4.4f).toInt().coerceAtLeast(8)

            for (rowMap in report.rows) {
                if (y < margin + 55f) {
                    cs.close()
                    page = PDPage(pageRect)
                    doc.addPage(page)
                    cs = PDPageContentStream(doc, page)
                    y = pageRect.height - margin
                    drawTableHeader()
                    cs.setFont(fontRegular, 7.8f)
                }

                cs.setNonStrokingColor(0.1f, 0.1f, 0.12f)
                report.columns.forEachIndexed { idx, col ->
                    val txt = sanitizePdfText(rowMap[col.key] ?: "").take(maxCharsPerCell)
                    cs.beginText()
                    cs.newLineAtOffset(margin + idx * colWidth + 3f, y - 10f)
                    cs.showText(txt)
                    cs.endText()
                }
                y -= 14f
            }

            // Summary block
            if (y < margin + 70f) {
                cs.close()
                page = PDPage(pageRect)
                doc.addPage(page)
                cs = PDPageContentStream(doc, page)
                y = pageRect.height - margin
            }
            y -= 8f
            cs.setStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
            cs.moveTo(margin, y)
            cs.lineTo(margin + usableWidth, y)
            cs.stroke()
            y -= 14f

            cs.setFont(fontBold, 8.5f)
            cs.setNonStrokingColor(10 / 255f, 31 / 255f, 68 / 255f)
            report.summaryMetrics.forEach { m ->
                cs.beginText()
                cs.newLineAtOffset(margin, y)
                cs.showText(sanitizePdfText("${m.label}: ${m.value}"))
                cs.endText()
                y -= 13f
            }

            cs.close()
            return ByteArrayOutputStream().use { bos ->
                doc.save(bos)
                bos.toByteArray()
            }
        }
    }

    private fun sanitizePdfText(input: String): String =
        input.replace("—", "-").replace("•", "|").replace("\n", " ").replace("\r", "")
            .map { ch -> if (ch.code in 32..126) ch else ' ' }
            .joinToString("")
}
