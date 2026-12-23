package id.nerp.server.application

import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.ValidationException
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.BulkImportEntity
import id.nerp.shared.dto.BulkImportResultDto
import id.nerp.shared.dto.BulkImportRowErrorDto
import id.nerp.shared.dto.BulkImportUploadRequest
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateChartOfAccountRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateUomRequest
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.ProductUomDto
import org.apache.poi.ss.usermodel.BorderStyle
import org.apache.poi.ss.usermodel.DataFormatter
import org.apache.poi.ss.usermodel.FillPatternType
import org.apache.poi.ss.usermodel.IndexedColors
import org.apache.poi.xssf.usermodel.XSSFColor
import org.apache.poi.xssf.usermodel.XSSFWorkbook
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.math.BigDecimal
import java.util.Base64

/**
 * Mesin Impor Data Massal NERP (CSV & Excel `.xlsx`) berbasis Apache POI.
 * Mendukung mode `dryRun = true` (validasi per baris sebelum simpan) dan eksekusi atomik
 * dalam satu transaksi PostgreSQL menggunakan layanan bisnis Master Data eksisting.
 */
class BulkImportService(
    private val tx: TransactionManager,
    private val catalogService: MasterCatalogService,
    private val partnerService: MasterPartnerOrgService,
    private val catalogRepo: MasterCatalogRepository,
    private val partnerRepo: MasterPartnerOrgRepository,
    private val branchRepo: BranchRepository,
) {

    fun generateTemplateExcel(entity: BulkImportEntity): ByteArray {
        val (headers, exampleRow) = when (entity) {
            BulkImportEntity.PRODUCTS -> listOf(
                "sku", "name", "category_code", "brand_code",
                "buy_price", "sell_price", "tax_rate_percent",
                "base_uom", "mid_uom", "mid_multiplier", "top_uom", "top_multiplier",
                "min_stock", "description",
            ) to listOf(
                "SKU-IMP-001", "Air Mineral Botol 600ml", "GEN", "GEN",
                "2500", "3500", "11",
                "PCS", "BOX", "12", "CTN", "48",
                "100", "Contoh produk impor 3-satuan",
            )

            BulkImportEntity.CUSTOMERS -> listOf(
                "code", "name", "customer_group_code", "branch_code",
                "city", "address", "phone", "email", "npwp", "is_pkp", "credit_limit", "credit_days",
            ) to listOf(
                "CUST-IMP-001", "Toko Makmur Sejahtera", "REG", "HO",
                "Jakarta", "Jl. Sudirman No. 10", "08123456789", "makmur@example.com", "", "false", "25000000", "30",
            )

            BulkImportEntity.SUPPLIERS -> listOf(
                "code", "name", "city", "address", "phone", "email", "npwp",
                "is_pkp", "payment_term_days", "bank_name", "bank_account_no",
            ) to listOf(
                "SUP-IMP-001", "PT Sumber Distribusi Utama", "Surabaya", "Jl. Industri Raya 88",
                "031-5551234", "sales@sumber.example", "01.111.222.3-444.000",
                "true", "30", "BCA", "8800123456",
            )

            BulkImportEntity.CHART_OF_ACCOUNTS -> listOf(
                "code", "name", "account_type", "normal_balance", "parent_code", "is_postable",
            ) to listOf(
                "6199", "Beban Perlengkapan Kantor", "EXPENSE", "DEBIT", "", "true",
            )
        }

        XSSFWorkbook().use { wb ->
            val sheet = wb.createSheet(entity.name.take(31))
            val navy = XSSFColor(byteArrayOf(0x0A.toByte(), 0x1F.toByte(), 0x44.toByte()), null)
            val headerFont = wb.createFont().apply {
                bold = true
                color = IndexedColors.WHITE.index
            }
            val headerStyle = wb.createCellStyle().apply {
                setFont(headerFont)
                setFillForegroundColor(navy)
                fillPattern = FillPatternType.SOLID_FOREGROUND
                borderBottom = BorderStyle.THIN
            }

            val hRow = sheet.createRow(0)
            headers.forEachIndexed { idx, h ->
                hRow.createCell(idx).apply {
                    setCellValue(h)
                    cellStyle = headerStyle
                }
            }
            val exRow = sheet.createRow(1)
            exampleRow.forEachIndexed { idx, v ->
                exRow.createCell(idx).setCellValue(v)
            }
            headers.indices.forEach { idx ->
                runCatching { sheet.autoSizeColumn(idx) }.onFailure { sheet.setColumnWidth(idx, 4200) }
            }

            return ByteArrayOutputStream().use { bos ->
                wb.write(bos)
                bos.toByteArray()
            }
        }
    }

    fun importBulk(
        entity: BulkImportEntity,
        req: BulkImportUploadRequest,
        ctx: RequestContext,
    ): BulkImportResultDto {
        val rawBytes = runCatching { Base64.getDecoder().decode(req.contentBase64.trim()) }
            .getOrElse { throw ValidationException("Payload file Base64 tidak valid.") }
        if (rawBytes.isEmpty()) throw ValidationException("File impor kosong.")
        if (rawBytes.size > 10 * 1024 * 1024) throw ValidationException("Ukuran file impor maksimal 10 MB.")

        val parsedRows = parseTabularRows(req.fileName, rawBytes)
        if (parsedRows.isEmpty()) {
            throw ValidationException("Tidak ada baris data pada file impor (pastikan baris pertama adalah header kolom).")
        }

        return when (entity) {
            BulkImportEntity.PRODUCTS -> processProductImport(parsedRows, req.dryRun, ctx)
            BulkImportEntity.CUSTOMERS -> processCustomerImport(parsedRows, req.dryRun, req.defaultBranchId, ctx)
            BulkImportEntity.SUPPLIERS -> processSupplierImport(parsedRows, req.dryRun, ctx)
            BulkImportEntity.CHART_OF_ACCOUNTS -> processCoaImport(parsedRows, req.dryRun, ctx)
        }
    }

    private fun processProductImport(
        rows: List<Pair<Int, Map<String, String>>>,
        dryRun: Boolean,
        ctx: RequestContext,
    ): BulkImportResultDto {
        val errors = mutableListOf<BulkImportRowErrorDto>()
        val seenSkus = mutableSetOf<String>()
        data class PreparedProduct(
            val rowNum: Int,
            val sku: String,
            val name: String,
            val catCode: String,
            val brandCode: String,
            val buyPrice: Money,
            val sellPrice: Money,
            val taxRate: String,
            val baseUomCode: String,
            val midUomCode: String,
            val midMult: BigDecimal,
            val topUomCode: String,
            val topMult: BigDecimal,
            val minStock: String,
            val description: String?,
        )
        val prepared = mutableListOf<PreparedProduct>()

        for ((rowNum, map) in rows) {
            val sku = map["sku"].orEmpty().trim().uppercase()
            val name = map["name"].orEmpty().trim()
            val idLabel = sku.ifEmpty { "Baris $rowNum" }
            if (sku.length < 2) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kolom 'sku' wajib minimal 2 karakter.")
                continue
            }
            if (!seenSkus.add(sku)) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Duplikat SKU '$sku' di dalam file impor.")
                continue
            }
            if (catalogRepo.findProductBySku(sku) != null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "SKU '$sku' sudah terdaftar di database.")
                continue
            }
            if (name.length < 2) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kolom 'name' wajib minimal 2 karakter.")
                continue
            }
            val buyPrice = parseMoneyOrNull(map["buy_price"].orEmpty().ifBlank { "0" })
            val sellPrice = parseMoneyOrNull(map["sell_price"].orEmpty().ifBlank { "0" })
            if (buyPrice == null || sellPrice == null || buyPrice.isNegative || sellPrice.isNegative) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "buy_price dan sell_price harus berupa angka non-negatif.")
                continue
            }
            val midMult = map["mid_multiplier"].orEmpty().ifBlank { "12" }.toBigDecimalOrNull()
            val topMult = map["top_multiplier"].orEmpty().ifBlank { "48" }.toBigDecimalOrNull()
            if (midMult == null || topMult == null || midMult <= BigDecimal.ONE || topMult <= midMult) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Konversi satuan harus konsisten: 1 < mid_multiplier < top_multiplier.")
                continue
            }
            val baseUom = map["base_uom"].orEmpty().ifBlank { "PCS" }.trim().uppercase()
            val midUom = map["mid_uom"].orEmpty().ifBlank { "BOX" }.trim().uppercase()
            val topUom = map["top_uom"].orEmpty().ifBlank { "CTN" }.trim().uppercase()
            if (setOf(baseUom, midUom, topUom).size < 3) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "base_uom, mid_uom, dan top_uom harus 3 kode satuan berbeda.")
                continue
            }
            prepared += PreparedProduct(
                rowNum = rowNum,
                sku = sku,
                name = name,
                catCode = map["category_code"].orEmpty().ifBlank { "GEN" }.trim().uppercase(),
                brandCode = map["brand_code"].orEmpty().ifBlank { "GEN" }.trim().uppercase(),
                buyPrice = buyPrice,
                sellPrice = sellPrice,
                taxRate = map["tax_rate_percent"].orEmpty().ifBlank { "11" }.trim(),
                baseUomCode = baseUom,
                midUomCode = midUom,
                midMult = midMult,
                topUomCode = topUom,
                topMult = topMult,
                minStock = map["min_stock"].orEmpty().ifBlank { "0" }.trim(),
                description = map["description"]?.trim()?.takeIf { it.isNotEmpty() },
            )
        }

        if (dryRun || errors.isNotEmpty()) {
            return BulkImportResultDto(
                entity = BulkImportEntity.PRODUCTS,
                dryRun = dryRun,
                totalRows = rows.size,
                validRows = prepared.size,
                importedRows = 0,
                failedRows = errors.size,
                errors = errors,
            )
        }

        var imported = 0
        tx.inTransaction {
            for (p in prepared) {
                val catId = catalogRepo.findCategoryByCode(p.catCode)?.id?.toString()
                    ?: catalogService.createCategory(CreateCategoryRequest(p.catCode, "Kategori ${p.catCode}"), ctx).id
                val brandId = catalogRepo.findBrandByCode(p.brandCode)?.id?.toString()
                    ?: catalogService.createBrand(CreateBrandRequest(p.brandCode, "Brand ${p.brandCode}"), ctx).id
                fun ensureUom(code: String): String =
                    catalogRepo.findUomByCode(code)?.id?.toString()
                        ?: catalogService.createUom(CreateUomRequest(code, code), ctx).id

                catalogService.createProduct(
                    CreateProductRequest(
                        sku = p.sku,
                        name = p.name,
                        description = p.description,
                        categoryId = catId,
                        brandId = brandId,
                        defaultBuyPrice = p.buyPrice,
                        defaultSellPrice = p.sellPrice,
                        taxRatePercent = p.taxRate,
                        minStockQty = p.minStock,
                        uoms = listOf(
                            ProductUomDto(uomId = ensureUom(p.baseUomCode), level = 1, baseMultiplier = "1", isBase = true),
                            ProductUomDto(uomId = ensureUom(p.midUomCode), level = 2, baseMultiplier = p.midMult.toPlainString(), isBase = false),
                            ProductUomDto(uomId = ensureUom(p.topUomCode), level = 3, baseMultiplier = p.topMult.toPlainString(), isBase = false),
                        ),
                    ),
                    ctx,
                )
                imported++
            }
        }
        return BulkImportResultDto(BulkImportEntity.PRODUCTS, false, rows.size, prepared.size, imported, 0, emptyList())
    }

    private fun processCustomerImport(
        rows: List<Pair<Int, Map<String, String>>>,
        dryRun: Boolean,
        defaultBranchId: String?,
        ctx: RequestContext,
    ): BulkImportResultDto {
        val principal = requireNotNull(ctx.principal)
        val errors = mutableListOf<BulkImportRowErrorDto>()
        val seenCodes = mutableSetOf<String>()
        val requests = mutableListOf<CreateCustomerRequest>()

        val allGroups = partnerRepo.findCustomerGroups()
        val fallbackGroupId = allGroups.firstOrNull()?.id?.toString()
        val fallbackBranchId = defaultBranchId?.takeIf { it.isNotBlank() }
            ?: principal.branchIds.firstOrNull()?.toString()
            ?: branchRepo.findByCode("HO")?.id?.toString()

        for ((rowNum, map) in rows) {
            val code = map["code"].orEmpty().trim().uppercase()
            val name = map["name"].orEmpty().trim()
            val idLabel = code.ifEmpty { "Baris $rowNum" }
            if (code.length < 2 || name.length < 2) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kolom 'code' dan 'name' minimal 2 karakter.")
                continue
            }
            if (!seenCodes.add(code)) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Duplikat kode pelanggan '$code' di file impor.")
                continue
            }
            if (partnerRepo.findCustomerByCode(code) != null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kode pelanggan '$code' sudah terdaftar.")
                continue
            }
            val branchCode = map["branch_code"].orEmpty().trim().uppercase()
            val branchId = if (branchCode.isNotEmpty()) {
                branchRepo.findByCode(branchCode)?.id?.toString()
            } else fallbackBranchId
            if (branchId == null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Cabang '$branchCode' tidak ditemukan.")
                continue
            }
            val groupCode = map["customer_group_code"].orEmpty().trim().uppercase()
            val groupId = if (groupCode.isNotEmpty()) {
                partnerRepo.findCustomerGroupByCode(groupCode)?.id?.toString() ?: fallbackGroupId
            } else fallbackGroupId
            if (groupId == null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kelompok pelanggan belum tersedia di database.")
                continue
            }
            val creditLimit = parseMoneyOrNull(map["credit_limit"].orEmpty().ifBlank { "0" })
            val creditDays = map["credit_days"].orEmpty().ifBlank { "30" }.toIntOrNull()
            if (creditLimit == null || creditLimit.isNegative || creditDays == null || creditDays < 0) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "credit_limit dan credit_days harus angka non-negatif.")
                continue
            }

            requests += CreateCustomerRequest(
                code = code,
                name = name,
                customerGroupId = groupId,
                branchId = branchId,
                address = map["address"]?.trim()?.takeIf { it.isNotEmpty() },
                city = map["city"]?.trim()?.takeIf { it.isNotEmpty() },
                phone = map["phone"]?.trim()?.takeIf { it.isNotEmpty() },
                email = map["email"]?.trim()?.takeIf { it.isNotEmpty() },
                npwp = map["npwp"]?.trim()?.takeIf { it.isNotEmpty() },
                isPkp = parseBoolean(map["is_pkp"]),
                creditLimit = creditLimit,
                creditDays = creditDays,
            )
        }

        if (dryRun || errors.isNotEmpty()) {
            return BulkImportResultDto(BulkImportEntity.CUSTOMERS, dryRun, rows.size, requests.size, 0, errors.size, errors)
        }

        var imported = 0
        tx.inTransaction {
            requests.forEach { req ->
                partnerService.createCustomer(req, ctx)
                imported++
            }
        }
        return BulkImportResultDto(BulkImportEntity.CUSTOMERS, false, rows.size, requests.size, imported, 0, emptyList())
    }

    private fun processSupplierImport(
        rows: List<Pair<Int, Map<String, String>>>,
        dryRun: Boolean,
        ctx: RequestContext,
    ): BulkImportResultDto {
        val errors = mutableListOf<BulkImportRowErrorDto>()
        val seenCodes = mutableSetOf<String>()
        val requests = mutableListOf<CreateSupplierRequest>()

        for ((rowNum, map) in rows) {
            val code = map["code"].orEmpty().trim().uppercase()
            val name = map["name"].orEmpty().trim()
            val idLabel = code.ifEmpty { "Baris $rowNum" }
            if (code.length < 2 || name.length < 2) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kolom 'code' dan 'name' minimal 2 karakter.")
                continue
            }
            if (!seenCodes.add(code)) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Duplikat kode supplier '$code' di file impor.")
                continue
            }
            if (partnerRepo.findSupplierByCode(code) != null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kode supplier '$code' sudah terdaftar.")
                continue
            }
            val termDays = map["payment_term_days"].orEmpty().ifBlank { "30" }.toIntOrNull()
            if (termDays == null || termDays < 0) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "payment_term_days harus angka non-negatif.")
                continue
            }

            requests += CreateSupplierRequest(
                code = code,
                name = name,
                address = map["address"]?.trim()?.takeIf { it.isNotEmpty() },
                city = map["city"]?.trim()?.takeIf { it.isNotEmpty() },
                phone = map["phone"]?.trim()?.takeIf { it.isNotEmpty() },
                email = map["email"]?.trim()?.takeIf { it.isNotEmpty() },
                npwp = map["npwp"]?.trim()?.takeIf { it.isNotEmpty() },
                isPkp = parseBoolean(map["is_pkp"]),
                paymentTermDays = termDays,
                bankName = map["bank_name"]?.trim()?.takeIf { it.isNotEmpty() },
                bankAccountNo = map["bank_account_no"]?.trim()?.takeIf { it.isNotEmpty() },
            )
        }

        if (dryRun || errors.isNotEmpty()) {
            return BulkImportResultDto(BulkImportEntity.SUPPLIERS, dryRun, rows.size, requests.size, 0, errors.size, errors)
        }

        var imported = 0
        tx.inTransaction {
            requests.forEach { req ->
                partnerService.createSupplier(req, ctx)
                imported++
            }
        }
        return BulkImportResultDto(BulkImportEntity.SUPPLIERS, false, rows.size, requests.size, imported, 0, emptyList())
    }

    private fun processCoaImport(
        rows: List<Pair<Int, Map<String, String>>>,
        dryRun: Boolean,
        ctx: RequestContext,
    ): BulkImportResultDto {
        val errors = mutableListOf<BulkImportRowErrorDto>()
        val seenCodes = mutableSetOf<String>()
        data class PreparedCoa(
            val code: String,
            val name: String,
            val accountType: AccountType,
            val normalBalance: NormalBalance,
            val parentCode: String?,
            val isPostable: Boolean,
        )
        val prepared = mutableListOf<PreparedCoa>()

        for ((rowNum, map) in rows) {
            val code = map["code"].orEmpty().trim().uppercase()
            val name = map["name"].orEmpty().trim()
            val idLabel = code.ifEmpty { "Baris $rowNum" }
            if (code.length < 2 || name.length < 2) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kolom 'code' dan 'name' minimal 2 karakter.")
                continue
            }
            if (!seenCodes.add(code)) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Duplikat kode CoA '$code' di file impor.")
                continue
            }
            if (partnerRepo.findCoaByCode(code) != null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Kode akun CoA '$code' sudah terdaftar.")
                continue
            }
            val accType = runCatching { AccountType.valueOf(map["account_type"].orEmpty().trim().uppercase()) }.getOrNull()
            if (accType == null) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "account_type harus ASSET, LIABILITY, EQUITY, REVENUE, COGS, atau EXPENSE.")
                continue
            }
            val normalBal = runCatching { NormalBalance.valueOf(map["normal_balance"].orEmpty().trim().uppercase()) }.getOrNull()
                ?: if (accType in setOf(AccountType.ASSET, AccountType.COGS, AccountType.EXPENSE)) NormalBalance.DEBIT else NormalBalance.CREDIT
            val parentCode = map["parent_code"]?.trim()?.uppercase()?.takeIf { it.isNotEmpty() }
            if (parentCode != null && partnerRepo.findCoaByCode(parentCode) == null && parentCode !in seenCodes) {
                errors += BulkImportRowErrorDto(rowNum, idLabel, "Akun induk parent_code '$parentCode' tidak ditemukan.")
                continue
            }
            prepared += PreparedCoa(
                code = code,
                name = name,
                accountType = accType,
                normalBalance = normalBal,
                parentCode = parentCode,
                isPostable = if (map["is_postable"].isNullOrBlank()) true else parseBoolean(map["is_postable"]),
            )
        }

        if (dryRun || errors.isNotEmpty()) {
            return BulkImportResultDto(BulkImportEntity.CHART_OF_ACCOUNTS, dryRun, rows.size, prepared.size, 0, errors.size, errors)
        }

        var imported = 0
        tx.inTransaction {
            prepared.forEach { p ->
                val parentId = p.parentCode?.let { partnerRepo.findCoaByCode(it)?.id?.toString() }
                partnerService.createChartOfAccount(
                    CreateChartOfAccountRequest(
                        code = p.code,
                        name = p.name,
                        accountType = p.accountType,
                        normalBalance = p.normalBalance,
                        parentId = parentId,
                        isPostable = p.isPostable,
                    ),
                    ctx,
                )
                imported++
            }
        }
        return BulkImportResultDto(BulkImportEntity.CHART_OF_ACCOUNTS, false, rows.size, prepared.size, imported, 0, emptyList())
    }

    private fun parseTabularRows(fileName: String, bytes: ByteArray): List<Pair<Int, Map<String, String>>> {
        val lower = fileName.lowercase()
        val isZipXlsx = bytes.size >= 4 && bytes[0] == 0x50.toByte() && bytes[1] == 0x4B.toByte()
        return if (lower.endsWith(".xlsx") || isZipXlsx) {
            parseXlsx(bytes)
        } else {
            parseCsv(bytes.toString(Charsets.UTF_8))
        }
    }

    private fun parseXlsx(bytes: ByteArray): List<Pair<Int, Map<String, String>>> {
        val formatter = DataFormatter()
        XSSFWorkbook(ByteArrayInputStream(bytes)).use { wb ->
            val sheet = wb.getSheetAt(0) ?: return emptyList()
            val headerRow = sheet.getRow(0) ?: return emptyList()
            val colCount = headerRow.lastCellNum.toInt().coerceAtLeast(0)
            val headers = (0 until colCount).map { idx ->
                formatter.formatCellValue(headerRow.getCell(idx)).trim().lowercase()
            }
            val result = mutableListOf<Pair<Int, Map<String, String>>>()
            for (r in 1..sheet.lastRowNum) {
                val row = sheet.getRow(r) ?: continue
                val map = linkedMapOf<String, String>()
                var anyNonBlank = false
                headers.forEachIndexed { idx, header ->
                    if (header.isNotEmpty()) {
                        val value = formatter.formatCellValue(row.getCell(idx)).trim()
                        if (value.isNotEmpty()) anyNonBlank = true
                        map[header] = value
                    }
                }
                if (anyNonBlank) result += (r + 1) to map
            }
            return result
        }
    }

    private fun parseCsv(text: String): List<Pair<Int, Map<String, String>>> {
        val lines = text.removePrefix("\uFEFF")
            .lineSequence()
            .filter { it.isNotBlank() }
            .toList()
        if (lines.size < 2) return emptyList()
        val delimiter = if (lines.first().count { it == ';' } > lines.first().count { it == ',' }) ';' else ','
        val headers = splitCsvLine(lines.first(), delimiter).map { it.trim().lowercase() }
        val result = mutableListOf<Pair<Int, Map<String, String>>>()
        for (idx in 1 until lines.size) {
            val cols = splitCsvLine(lines[idx], delimiter)
            val map = linkedMapOf<String, String>()
            var anyNonBlank = false
            headers.forEachIndexed { cIdx, h ->
                if (h.isNotEmpty()) {
                    val v = cols.getOrNull(cIdx)?.trim().orEmpty()
                    if (v.isNotEmpty()) anyNonBlank = true
                    map[h] = v
                }
            }
            if (anyNonBlank) result += (idx + 1) to map
        }
        return result
    }

    private fun splitCsvLine(line: String, delimiter: Char): List<String> {
        val out = mutableListOf<String>()
        val sb = StringBuilder()
        var inQuotes = false
        var i = 0
        while (i < line.length) {
            val ch = line[i]
            when {
                ch == '"' -> {
                    if (inQuotes && i + 1 < line.length && line[i + 1] == '"') {
                        sb.append('"')
                        i++
                    } else {
                        inQuotes = !inQuotes
                    }
                }
                ch == delimiter && !inQuotes -> {
                    out += sb.toString()
                    sb.clear()
                }
                else -> sb.append(ch)
            }
            i++
        }
        out += sb.toString()
        return out
    }

    private fun parseMoneyOrNull(raw: String): Money? =
        runCatching { Money.of(raw.replace(",", "").trim()) }.getOrNull()

    private fun parseBoolean(raw: String?): Boolean =
        raw?.trim()?.lowercase() in setOf("true", "1", "yes", "ya", "y")
}
