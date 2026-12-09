package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.BrandEntity
import id.nerp.server.domain.CategoryEntity
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.ProductEntity
import id.nerp.server.domain.ProductPriceEntity
import id.nerp.server.domain.ProductUomEntity
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.UomEntity
import id.nerp.server.domain.ValidationException
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.api.FieldError
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.ProductUomSpec
import id.nerp.shared.domain.UomConverter
import id.nerp.shared.dto.BrandDto
import id.nerp.shared.dto.CategoryDto
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateProductPriceRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreateUomRequest
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.ProductPriceDto
import id.nerp.shared.dto.ProductUomDto
import id.nerp.shared.dto.ResolvePriceRequest
import id.nerp.shared.dto.ResolvedPriceResponse
import id.nerp.shared.dto.UomDto
import id.nerp.shared.dto.UpdateProductRequest
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class MasterCatalogService(
    private val tx: TransactionManager,
    private val catalogRepo: MasterCatalogRepository,
    private val partnerRepo: MasterPartnerOrgRepository,
    private val branchRepo: BranchRepository,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }

    // --- Categories ---
    fun listCategories(q: String?, page: Int, size: Int): PageResult<CategoryDto> {
        val res = catalogRepo.findCategories(q, page.coerceAtLeast(1), size.coerceIn(1, 200))
        return PageResult(res.items.map(::toCategoryDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createCategory(req: CreateCategoryRequest, ctx: RequestContext): CategoryDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) {
            throw ValidationException("Kode dan nama kategori minimal 2 karakter.")
        }
        if (catalogRepo.findCategoryByCode(code) != null) {
            throw ConflictException(message = "Kode kategori '$code' sudah terdaftar.")
        }
        val parentUuid = req.parentId?.let { parseUuid(it, "parentId") }
        if (parentUuid != null && catalogRepo.findCategoryById(parentUuid) == null) {
            throw NotFoundException("Kategori induk tidak ditemukan.")
        }
        return tx.inTransaction {
            val saved = catalogRepo.createCategory(
                CategoryEntity(UUID.randomUUID(), code, name, parentUuid, true, 0L),
                principal.userId,
            )
            val dto = toCategoryDto(saved)
            appendAudit(ctx, "MASTER_CATEGORY", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Brands ---
    fun listBrands(q: String?, page: Int, size: Int): PageResult<BrandDto> {
        val res = catalogRepo.findBrands(q, page.coerceAtLeast(1), size.coerceIn(1, 200))
        return PageResult(res.items.map(::toBrandDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createBrand(req: CreateBrandRequest, ctx: RequestContext): BrandDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) {
            throw ValidationException("Kode dan nama brand minimal 2 karakter.")
        }
        if (catalogRepo.findBrandByCode(code) != null) {
            throw ConflictException(message = "Kode brand '$code' sudah terdaftar.")
        }
        return tx.inTransaction {
            val saved = catalogRepo.createBrand(BrandEntity(UUID.randomUUID(), code, name, true, 0L), principal.userId)
            val dto = toBrandDto(saved)
            appendAudit(ctx, "MASTER_BRAND", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- UoMs ---
    fun listUoms(q: String?, page: Int, size: Int): PageResult<UomDto> {
        val res = catalogRepo.findUoms(q, page.coerceAtLeast(1), size.coerceIn(1, 200))
        return PageResult(res.items.map(::toUomDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createUom(req: CreateUomRequest, ctx: RequestContext): UomDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) {
            throw ValidationException("Kode dan nama satuan minimal 2 karakter.")
        }
        if (catalogRepo.findUomByCode(code) != null) {
            throw ConflictException(message = "Kode satuan '$code' sudah terdaftar.")
        }
        return tx.inTransaction {
            val saved = catalogRepo.createUom(UomEntity(UUID.randomUUID(), code, name, true, 0L), principal.userId)
            val dto = toUomDto(saved)
            appendAudit(ctx, "MASTER_UOM", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Products (mandatory >= 3 consistent UoMs + Optimistic Locking) ---
    fun listProducts(
        q: String?,
        categoryId: String?,
        brandId: String?,
        page: Int,
        size: Int,
        sort: String,
    ): PageResult<ProductDto> {
        val catUuid = categoryId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "categoryId") }
        val brUuid = brandId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "brandId") }
        val res = catalogRepo.findProducts(q, catUuid, brUuid, page.coerceAtLeast(1), size.coerceIn(1, 200), sort)
        return PageResult(res.items.map(::toProductDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun getProduct(id: String): ProductDto {
        val uuid = parseUuid(id, "id")
        val entity = catalogRepo.findProductById(uuid) ?: throw NotFoundException("Produk tidak ditemukan.")
        return toProductDto(entity)
    }

    fun createProduct(req: CreateProductRequest, ctx: RequestContext): ProductDto {
        val principal = requireNotNull(ctx.principal)
        val sku = req.sku.trim().uppercase()
        val name = req.name.trim()
        if (sku.length < 2 || name.length < 2) {
            throw ValidationException("SKU dan nama produk minimal 2 karakter.")
        }
        if (req.defaultBuyPrice.isNegative || req.defaultSellPrice.isNegative) {
            throw ValidationException("Harga beli dan harga jual tidak boleh negatif.")
        }
        if (catalogRepo.findProductBySku(sku) != null) {
            throw ConflictException(message = "SKU produk '$sku' sudah terdaftar.")
        }

        val catId = parseUuid(req.categoryId, "categoryId")
        val brandId = parseUuid(req.brandId, "brandId")
        val cat = catalogRepo.findCategoryById(catId) ?: throw NotFoundException("Kategori tidak ditemukan.")
        val brand = catalogRepo.findBrandById(brandId) ?: throw NotFoundException("Brand tidak ditemukan.")

        val productId = UUID.randomUUID()
        val uomEntities = validateAndBuildProductUoms(productId, req.uoms)
        val taxRate = parseNonNegativeDecimal(req.taxRatePercent, "taxRatePercent")
        val minStock = parseNonNegativeDecimal(req.minStockQty, "minStockQty")
        val maxStock = parseNonNegativeDecimal(req.maxStockQty, "maxStockQty")
        val rop = parseNonNegativeDecimal(req.reorderPointQty, "reorderPointQty")

        return tx.inTransaction {
            val saved = catalogRepo.createProduct(
                ProductEntity(
                    id = productId,
                    sku = sku,
                    name = name,
                    description = req.description?.trim(),
                    categoryId = cat.id,
                    categoryName = cat.name,
                    brandId = brand.id,
                    brandName = brand.name,
                    defaultBuyPrice = req.defaultBuyPrice.normalized,
                    defaultSellPrice = req.defaultSellPrice.normalized,
                    taxRatePercent = taxRate,
                    trackBatch = req.trackBatch,
                    trackExpired = req.trackExpired,
                    minStockQty = minStock,
                    maxStockQty = maxStock,
                    reorderPointQty = rop,
                    isActive = true,
                    uoms = uomEntities,
                    version = 0L,
                ),
                principal.userId,
            )
            val dto = toProductDto(saved)
            appendAudit(ctx, "MASTER_PRODUCT", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    fun updateProduct(id: String, req: UpdateProductRequest, ctx: RequestContext): ProductDto {
        val principal = requireNotNull(ctx.principal)
        val productId = parseUuid(id, "id")
        val existing = catalogRepo.findProductById(productId) ?: throw NotFoundException("Produk tidak ditemukan.")
        val beforeJson = json.encodeToString(toProductDto(existing))

        if (req.name.trim().length < 2) throw ValidationException("Nama produk minimal 2 karakter.")
        if (req.defaultBuyPrice.isNegative || req.defaultSellPrice.isNegative) {
            throw ValidationException("Harga tidak boleh negatif.")
        }

        val catId = parseUuid(req.categoryId, "categoryId")
        val brandId = parseUuid(req.brandId, "brandId")
        val cat = catalogRepo.findCategoryById(catId) ?: throw NotFoundException("Kategori tidak ditemukan.")
        val brand = catalogRepo.findBrandById(brandId) ?: throw NotFoundException("Brand tidak ditemukan.")
        val uomEntities = validateAndBuildProductUoms(productId, req.uoms)

        return tx.inTransaction {
            val updated = catalogRepo.updateProduct(
                existing.copy(
                    name = req.name.trim(),
                    description = req.description?.trim(),
                    categoryId = cat.id,
                    categoryName = cat.name,
                    brandId = brand.id,
                    brandName = brand.name,
                    defaultBuyPrice = req.defaultBuyPrice.normalized,
                    defaultSellPrice = req.defaultSellPrice.normalized,
                    taxRatePercent = parseNonNegativeDecimal(req.taxRatePercent, "taxRatePercent"),
                    minStockQty = parseNonNegativeDecimal(req.minStockQty, "minStockQty"),
                    maxStockQty = parseNonNegativeDecimal(req.maxStockQty, "maxStockQty"),
                    reorderPointQty = parseNonNegativeDecimal(req.reorderPointQty, "reorderPointQty"),
                    isActive = req.isActive,
                    uoms = uomEntities,
                ),
                expectedVersion = req.version,
                actorId = principal.userId,
            ) ?: throw ConflictException(
                ErrorCode.CONCURRENCY_VERSION_MISMATCH,
                "Produk telah diubah oleh pengguna lain (expected version=${req.version}). Muat ulang data sebelum menyimpan.",
            )

            val dto = toProductDto(updated)
            appendAudit(ctx, "MASTER_PRODUCT", "UPDATE", updated.id.toString(), beforeJson, json.encodeToString(dto))
            dto
        }
    }

    // --- Tiered Prices & Price Resolution Engine ---
    fun listProductPrices(productId: String, priceType: PriceType?): List<ProductPriceDto> {
        val pid = parseUuid(productId, "productId")
        if (catalogRepo.findProductById(pid) == null) throw NotFoundException("Produk tidak ditemukan.")
        return catalogRepo.findPricesForProduct(pid, priceType).map(::toPriceDto)
    }

    fun createProductPrice(req: CreateProductPriceRequest, ctx: RequestContext): ProductPriceDto {
        val principal = requireNotNull(ctx.principal)
        val pid = parseUuid(req.productId, "productId")
        val uid = parseUuid(req.uomId, "uomId")
        val product = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
        val productUom = product.uoms.find { it.uomId == uid }
            ?: throw ValidationException("Satuan tidak terdaftar pada produk '${product.sku}'.")

        val branchId = req.branchId?.takeIf { it.isNotBlank() }?.let {
            val bid = parseUuid(it, "branchId")
            if (!principal.canAccessBranch(bid)) throw BranchAccessDeniedException()
            if (branchRepo.findById(bid) == null) throw NotFoundException("Cabang tidak ditemukan.")
            bid
        }
        val groupId = req.customerGroupId?.takeIf { it.isNotBlank() }?.let {
            val gid = parseUuid(it, "customerGroupId")
            if (partnerRepo.findCustomerGroupById(gid) == null) throw NotFoundException("Kelompok pelanggan tidak ditemukan.")
            gid
        }
        val minQty = parsePositiveDecimal(req.minQty, "minQty")
        if (minQty < BigDecimal.ONE) throw ValidationException("Minimum kuantitas harga bertingkat minimal 1.")
        if (req.unitPrice.isNegative) throw ValidationException("Harga satuan tidak boleh negatif.")

        val fromDate = parseDate(req.effectiveFrom, "effectiveFrom")
        val toDate = req.effectiveTo?.takeIf { it.isNotBlank() }?.let { parseDate(it, "effectiveTo") }
        if (toDate != null && toDate.isBefore(fromDate)) {
            throw ValidationException("Tanggal akhir berlaku tidak boleh sebelum tanggal mulai.")
        }

        return tx.inTransaction {
            val entity = ProductPriceEntity(
                id = UUID.randomUUID(),
                productId = pid,
                uomId = uid,
                uomCode = productUom.uomCode,
                priceType = req.priceType,
                branchId = branchId,
                customerGroupId = groupId,
                minQty = minQty,
                unitPrice = req.unitPrice.normalized,
                effectiveFrom = fromDate,
                effectiveTo = toDate,
                isActive = true,
                version = 0L,
            )
            val saved = catalogRepo.createPrice(entity, principal.userId)
            val dto = toPriceDto(saved)
            appendAudit(ctx, "MASTER_PRICE", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    /**
     * Mesin Resolusi Harga Multi-Dimensi:
     * Prioritas spesifisitas:
     * 1. Cabang + Kelompok Pelanggan (`BRANCH_GROUP_TIER`)
     * 2. Kelompok Pelanggan lintas cabang (`GROUP_TIER`)
     * 3. Cabang untuk semua kelompok (`BRANCH_TIER`)
     * 4. Global (`GLOBAL_TIER`)
     * Di dalam tingkat spesifisitas yang sama, dipilih `min_qty` tertinggi yang terpenuhi lalu `effective_from` terbaru.
     */
    fun resolvePrice(req: ResolvePriceRequest): ResolvedPriceResponse {
        val pid = parseUuid(req.productId, "productId")
        val uid = parseUuid(req.uomId, "uomId")
        val product = catalogRepo.findProductById(pid) ?: throw NotFoundException("Produk tidak ditemukan.")
        val productUom = product.uoms.find { it.uomId == uid }
            ?: throw ValidationException("Satuan tidak terdaftar pada produk '${product.sku}'.")

        val branchId = req.branchId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "branchId") }
        val groupId = req.customerGroupId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "customerGroupId") }
        val qty = parsePositiveDecimal(req.qty, "qty")
        val date = parseDate(req.date, "date")

        val candidates = catalogRepo.findMatchingPrices(pid, uid, req.priceType, branchId, groupId, qty, date)

        fun specificity(p: ProductPriceEntity): Int = when {
            p.branchId != null && p.customerGroupId != null -> 4
            p.customerGroupId != null -> 3
            p.branchId != null -> 2
            else -> 1
        }

        val winner = candidates.sortedWith(
            compareByDescending<ProductPriceEntity> { specificity(it) }
                .thenByDescending { it.minQty }
                .thenByDescending { it.effectiveFrom },
        ).firstOrNull()

        if (winner != null) {
            val scope = when (specificity(winner)) {
                4 -> "BRANCH_GROUP_TIER"
                3 -> "GROUP_TIER"
                2 -> "BRANCH_TIER"
                else -> "GLOBAL_TIER"
            }
            return ResolvedPriceResponse(
                productId = pid.toString(),
                uomId = uid.toString(),
                priceType = req.priceType,
                resolvedPrice = Money.of(winner.unitPrice),
                matchedRuleId = winner.id.toString(),
                matchedScope = scope,
                appliedMinQty = winner.minQty.stripTrailingZeros().toPlainString(),
            )
        }

        // Fallback ke harga default produk dikalikan konversi satuan dasar
        val baseDefault = if (req.priceType == PriceType.SELL) product.defaultSellPrice else product.defaultBuyPrice
        val scaled = Money.of(baseDefault).multiply(productUom.baseMultiplier)
        return ResolvedPriceResponse(
            productId = pid.toString(),
            uomId = uid.toString(),
            priceType = req.priceType,
            resolvedPrice = scaled,
            matchedRuleId = null,
            matchedScope = "DEFAULT_PRODUCT_SCALED",
            appliedMinQty = "1",
        )
    }

    private fun validateAndBuildProductUoms(productId: UUID, requested: List<ProductUomDto>): List<ProductUomEntity> {
        val uomIds = requested.map { parseUuid(it.uomId, "uoms.uomId") }.toSet()
        val uomMap = catalogRepo.findUomsByIds(uomIds)
        if (uomMap.size != uomIds.size) {
            throw ValidationException("Terdapat ID satuan (UoM) yang tidak ditemukan di master satuan.")
        }

        val specs = requested.map { u ->
            val uom = uomMap[UUID.fromString(u.uomId)]!!
            ProductUomSpec(
                uomId = u.uomId,
                uomCode = uom.code,
                level = u.level,
                baseMultiplier = u.baseMultiplier,
                isBase = u.isBase,
                barcode = u.barcode?.trim()?.takeIf { it.isNotEmpty() },
            )
        }
        val errors = UomConverter.validateProductUoms(specs)
        if (errors.isNotEmpty()) {
            throw ValidationException(
                "Konversi satuan produk tidak valid.",
                errors.map { FieldError("uoms", it) },
            )
        }

        return specs.sortedBy { it.level }.map { s ->
            val uom = uomMap[UUID.fromString(s.uomId)]!!
            ProductUomEntity(
                id = UUID.randomUUID(),
                productId = productId,
                uomId = uom.id,
                uomCode = uom.code,
                uomName = uom.name,
                level = s.level,
                baseMultiplier = s.multiplierDecimal(),
                isBase = s.isBase,
                barcode = s.barcode,
            )
        }
    }

    private fun appendAudit(
        ctx: RequestContext,
        module: String,
        action: String,
        docId: String,
        before: String?,
        after: String?,
    ) {
        val p = ctx.principal
        auditRepo.append(
            AuditLogRecord(
                id = UUID.randomUUID(),
                occurredAt = OffsetDateTime.now(ZoneOffset.UTC),
                userId = p?.userId,
                username = p?.username,
                ipAddress = ctx.ipAddress,
                sessionId = p?.sessionId,
                module = module,
                action = action,
                documentId = docId,
                beforeValue = before,
                afterValue = after,
                result = "SUCCESS",
            ),
        )
    }

    private fun toCategoryDto(e: CategoryEntity) = CategoryDto(e.id.toString(), e.code, e.name, e.parentId?.toString(), e.isActive, e.version)
    private fun toBrandDto(e: BrandEntity) = BrandDto(e.id.toString(), e.code, e.name, e.isActive, e.version)
    private fun toUomDto(e: UomEntity) = UomDto(e.id.toString(), e.code, e.name, e.isActive, e.version)
    private fun toProductDto(e: ProductEntity) = ProductDto(
        id = e.id.toString(),
        sku = e.sku,
        name = e.name,
        description = e.description,
        categoryId = e.categoryId.toString(),
        categoryName = e.categoryName,
        brandId = e.brandId.toString(),
        brandName = e.brandName,
        defaultBuyPrice = Money.of(e.defaultBuyPrice),
        defaultSellPrice = Money.of(e.defaultSellPrice),
        taxRatePercent = e.taxRatePercent.toPlainString(),
        trackBatch = e.trackBatch,
        trackExpired = e.trackExpired,
        minStockQty = e.minStockQty.stripTrailingZeros().toPlainString(),
        maxStockQty = e.maxStockQty.stripTrailingZeros().toPlainString(),
        reorderPointQty = e.reorderPointQty.stripTrailingZeros().toPlainString(),
        isActive = e.isActive,
        uoms = e.uoms.map { u ->
            ProductUomDto(
                id = u.id.toString(),
                uomId = u.uomId.toString(),
                uomCode = u.uomCode,
                uomName = u.uomName,
                level = u.level,
                baseMultiplier = u.baseMultiplier.stripTrailingZeros().toPlainString(),
                isBase = u.isBase,
                barcode = u.barcode,
            )
        },
        version = e.version,
    )

    private fun toPriceDto(e: ProductPriceEntity) = ProductPriceDto(
        id = e.id.toString(),
        productId = e.productId.toString(),
        uomId = e.uomId.toString(),
        uomCode = e.uomCode,
        priceType = e.priceType,
        branchId = e.branchId?.toString(),
        customerGroupId = e.customerGroupId?.toString(),
        minQty = e.minQty.stripTrailingZeros().toPlainString(),
        unitPrice = Money.of(e.unitPrice),
        effectiveFrom = e.effectiveFrom.toString(),
        effectiveTo = e.effectiveTo?.toString(),
        isActive = e.isActive,
        version = e.version,
    )
}

internal fun parseUuid(raw: String, field: String): UUID =
    runCatching { UUID.fromString(raw.trim()) }.getOrElse {
        throw ValidationException("Format UUID tidak valid.", listOf(FieldError(field, raw)))
    }

internal fun parseDate(raw: String, field: String): LocalDate =
    runCatching { LocalDate.parse(raw.trim()) }.getOrElse {
        throw ValidationException("Format tanggal harus YYYY-MM-DD.", listOf(FieldError(field, raw)))
    }

internal fun parseNonNegativeDecimal(raw: String, field: String): BigDecimal {
    val dec = runCatching { BigDecimal(raw.trim()) }.getOrElse {
        throw ValidationException("Nilai angka tidak valid.", listOf(FieldError(field, raw)))
    }
    if (dec < BigDecimal.ZERO) throw ValidationException("Nilai tidak boleh negatif.", listOf(FieldError(field, raw)))
    return dec
}

internal fun parsePositiveDecimal(raw: String, field: String): BigDecimal {
    val dec = runCatching { BigDecimal(raw.trim()) }.getOrElse {
        throw ValidationException("Nilai angka tidak valid.", listOf(FieldError(field, raw)))
    }
    if (dec <= BigDecimal.ZERO) throw ValidationException("Nilai harus lebih besar dari nol.", listOf(FieldError(field, raw)))
    return dec
}
