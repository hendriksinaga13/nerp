package id.nerp.server.infrastructure.persistence

import id.nerp.server.domain.BrandEntity
import id.nerp.server.domain.CategoryEntity
import id.nerp.server.domain.MasterCatalogRepository
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.ProductEntity
import id.nerp.server.domain.ProductPriceEntity
import id.nerp.server.domain.ProductUomEntity
import id.nerp.server.domain.UomEntity
import id.nerp.server.infrastructure.persistence.MasterTables.Brands
import id.nerp.server.infrastructure.persistence.MasterTables.Categories
import id.nerp.server.infrastructure.persistence.MasterTables.ProductPrices
import id.nerp.server.infrastructure.persistence.MasterTables.ProductUoms
import id.nerp.server.infrastructure.persistence.MasterTables.Products
import id.nerp.server.infrastructure.persistence.MasterTables.Uoms
import id.nerp.shared.dto.PriceType
import org.jooq.Condition
import org.jooq.Record
import org.jooq.impl.DSL
import java.math.BigDecimal
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class JooqMasterCatalogRepository(
    private val tx: JooqTransactionManager,
) : MasterCatalogRepository {

    override fun findCategories(query: String?, page: Int, pageSize: Int): PageResult<CategoryEntity> {
        var cond: Condition = Categories.DELETED_AT.isNull
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Categories.CODE.likeIgnoreCase(pat).or(Categories.NAME.likeIgnoreCase(pat)))
        }
        val total = tx.dsl().fetchCount(Categories.TABLE, cond).toLong()
        val items = tx.dsl().selectFrom(Categories.TABLE)
            .where(cond)
            .orderBy(Categories.CODE.asc())
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapCategory)
        return PageResult(items, page, pageSize, total, "code:asc")
    }

    override fun findCategoryById(id: UUID): CategoryEntity? =
        tx.dsl().selectFrom(Categories.TABLE)
            .where(Categories.ID.eq(id).and(Categories.DELETED_AT.isNull))
            .fetchOne(::mapCategory)

    override fun findCategoryByCode(code: String): CategoryEntity? =
        tx.dsl().selectFrom(Categories.TABLE)
            .where(DSL.upper(Categories.CODE).eq(code.trim().uppercase()).and(Categories.DELETED_AT.isNull))
            .fetchOne(::mapCategory)

    override fun createCategory(entity: CategoryEntity, actorId: UUID): CategoryEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Categories.TABLE)
            .set(Categories.ID, entity.id)
            .set(Categories.CODE, entity.code)
            .set(Categories.NAME, entity.name)
            .set(Categories.PARENT_ID, entity.parentId)
            .set(Categories.IS_ACTIVE, entity.isActive)
            .set(Categories.VERSION, entity.version)
            .set(Categories.CREATED_AT, now)
            .set(Categories.UPDATED_AT, now)
            .set(Categories.CREATED_BY, actorId)
            .set(Categories.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findBrands(query: String?, page: Int, pageSize: Int): PageResult<BrandEntity> {
        var cond: Condition = Brands.DELETED_AT.isNull
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Brands.CODE.likeIgnoreCase(pat).or(Brands.NAME.likeIgnoreCase(pat)))
        }
        val total = tx.dsl().fetchCount(Brands.TABLE, cond).toLong()
        val items = tx.dsl().selectFrom(Brands.TABLE)
            .where(cond)
            .orderBy(Brands.CODE.asc())
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapBrand)
        return PageResult(items, page, pageSize, total, "code:asc")
    }

    override fun findBrandById(id: UUID): BrandEntity? =
        tx.dsl().selectFrom(Brands.TABLE)
            .where(Brands.ID.eq(id).and(Brands.DELETED_AT.isNull))
            .fetchOne(::mapBrand)

    override fun findBrandByCode(code: String): BrandEntity? =
        tx.dsl().selectFrom(Brands.TABLE)
            .where(DSL.upper(Brands.CODE).eq(code.trim().uppercase()).and(Brands.DELETED_AT.isNull))
            .fetchOne(::mapBrand)

    override fun createBrand(entity: BrandEntity, actorId: UUID): BrandEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Brands.TABLE)
            .set(Brands.ID, entity.id)
            .set(Brands.CODE, entity.code)
            .set(Brands.NAME, entity.name)
            .set(Brands.IS_ACTIVE, entity.isActive)
            .set(Brands.VERSION, entity.version)
            .set(Brands.CREATED_AT, now)
            .set(Brands.UPDATED_AT, now)
            .set(Brands.CREATED_BY, actorId)
            .set(Brands.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findUoms(query: String?, page: Int, pageSize: Int): PageResult<UomEntity> {
        var cond: Condition = Uoms.DELETED_AT.isNull
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Uoms.CODE.likeIgnoreCase(pat).or(Uoms.NAME.likeIgnoreCase(pat)))
        }
        val total = tx.dsl().fetchCount(Uoms.TABLE, cond).toLong()
        val items = tx.dsl().selectFrom(Uoms.TABLE)
            .where(cond)
            .orderBy(Uoms.CODE.asc())
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapUom)
        return PageResult(items, page, pageSize, total, "code:asc")
    }

    override fun findUomsByIds(ids: Set<UUID>): Map<UUID, UomEntity> {
        if (ids.isEmpty()) return emptyMap()
        return tx.dsl().selectFrom(Uoms.TABLE)
            .where(Uoms.ID.`in`(ids).and(Uoms.DELETED_AT.isNull))
            .fetch(::mapUom)
            .associateBy { it.id }
    }

    override fun findUomByCode(code: String): UomEntity? =
        tx.dsl().selectFrom(Uoms.TABLE)
            .where(DSL.upper(Uoms.CODE).eq(code.trim().uppercase()).and(Uoms.DELETED_AT.isNull))
            .fetchOne(::mapUom)

    override fun createUom(entity: UomEntity, actorId: UUID): UomEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Uoms.TABLE)
            .set(Uoms.ID, entity.id)
            .set(Uoms.CODE, entity.code)
            .set(Uoms.NAME, entity.name)
            .set(Uoms.IS_ACTIVE, entity.isActive)
            .set(Uoms.VERSION, entity.version)
            .set(Uoms.CREATED_AT, now)
            .set(Uoms.UPDATED_AT, now)
            .set(Uoms.CREATED_BY, actorId)
            .set(Uoms.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findProducts(
        query: String?,
        categoryId: UUID?,
        brandId: UUID?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<ProductEntity> {
        var cond: Condition = Products.DELETED_AT.isNull
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Products.SKU.likeIgnoreCase(pat).or(Products.NAME.likeIgnoreCase(pat)))
        }
        if (categoryId != null) cond = cond.and(Products.CATEGORY_ID.eq(categoryId))
        if (brandId != null) cond = cond.and(Products.BRAND_ID.eq(brandId))

        val total = tx.dsl().fetchCount(Products.TABLE, cond).toLong()
        val sortField = when (sort.lowercase()) {
            "sku:desc" -> Products.SKU.desc()
            "name:asc" -> Products.NAME.asc()
            "name:desc" -> Products.NAME.desc()
            else -> Products.SKU.asc()
        }

        val rows = tx.dsl().select(
            Products.ID,
            Products.SKU,
            Products.NAME,
            Products.DESCRIPTION,
            Products.CATEGORY_ID,
            Categories.NAME,
            Products.BRAND_ID,
            Brands.NAME,
            Products.DEFAULT_BUY_PRICE,
            Products.DEFAULT_SELL_PRICE,
            Products.TAX_RATE_PERCENT,
            Products.TRACK_BATCH,
            Products.TRACK_EXPIRED,
            Products.MIN_STOCK_QTY,
            Products.MAX_STOCK_QTY,
            Products.REORDER_POINT_QTY,
            Products.IS_ACTIVE,
            Products.VERSION,
        )
            .from(Products.TABLE)
            .join(Categories.TABLE).on(Products.CATEGORY_ID.eq(Categories.ID))
            .join(Brands.TABLE).on(Products.BRAND_ID.eq(Brands.ID))
            .where(cond)
            .orderBy(sortField)
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch()

        val productIds = rows.map { it.get(Products.ID)!! }
        val uomsByProduct = fetchProductUoms(productIds)

        val items = rows.map { r ->
            val pid = r.get(Products.ID)!!
            mapJoinedProduct(r, uomsByProduct[pid].orEmpty())
        }
        return PageResult(items, page, pageSize, total, sort)
    }

    override fun findProductById(id: UUID): ProductEntity? {
        val r = tx.dsl().select(
            Products.ID,
            Products.SKU,
            Products.NAME,
            Products.DESCRIPTION,
            Products.CATEGORY_ID,
            Categories.NAME,
            Products.BRAND_ID,
            Brands.NAME,
            Products.DEFAULT_BUY_PRICE,
            Products.DEFAULT_SELL_PRICE,
            Products.TAX_RATE_PERCENT,
            Products.TRACK_BATCH,
            Products.TRACK_EXPIRED,
            Products.MIN_STOCK_QTY,
            Products.MAX_STOCK_QTY,
            Products.REORDER_POINT_QTY,
            Products.IS_ACTIVE,
            Products.VERSION,
        )
            .from(Products.TABLE)
            .join(Categories.TABLE).on(Products.CATEGORY_ID.eq(Categories.ID))
            .join(Brands.TABLE).on(Products.BRAND_ID.eq(Brands.ID))
            .where(Products.ID.eq(id).and(Products.DELETED_AT.isNull))
            .fetchOne() ?: return null
        val uoms = fetchProductUoms(listOf(id))[id].orEmpty()
        return mapJoinedProduct(r, uoms)
    }

    override fun findProductBySku(sku: String): ProductEntity? {
        val id = tx.dsl().select(Products.ID)
            .from(Products.TABLE)
            .where(DSL.upper(Products.SKU).eq(sku.trim().uppercase()).and(Products.DELETED_AT.isNull))
            .fetchOne(Products.ID) ?: return null
        return findProductById(id)
    }

    override fun createProduct(entity: ProductEntity, actorId: UUID): ProductEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val dsl = tx.dsl()
        dsl.insertInto(Products.TABLE)
            .set(Products.ID, entity.id)
            .set(Products.SKU, entity.sku)
            .set(Products.NAME, entity.name)
            .set(Products.DESCRIPTION, entity.description)
            .set(Products.CATEGORY_ID, entity.categoryId)
            .set(Products.BRAND_ID, entity.brandId)
            .set(Products.DEFAULT_BUY_PRICE, entity.defaultBuyPrice)
            .set(Products.DEFAULT_SELL_PRICE, entity.defaultSellPrice)
            .set(Products.TAX_RATE_PERCENT, entity.taxRatePercent)
            .set(Products.TRACK_BATCH, entity.trackBatch)
            .set(Products.TRACK_EXPIRED, entity.trackExpired)
            .set(Products.MIN_STOCK_QTY, entity.minStockQty)
            .set(Products.MAX_STOCK_QTY, entity.maxStockQty)
            .set(Products.REORDER_POINT_QTY, entity.reorderPointQty)
            .set(Products.IS_ACTIVE, entity.isActive)
            .set(Products.VERSION, entity.version)
            .set(Products.CREATED_AT, now)
            .set(Products.UPDATED_AT, now)
            .set(Products.CREATED_BY, actorId)
            .set(Products.UPDATED_BY, actorId)
            .execute()

        insertProductUoms(entity.id, entity.uoms)
        return findProductById(entity.id)!!
    }

    override fun updateProduct(entity: ProductEntity, expectedVersion: Long, actorId: UUID): ProductEntity? {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val dsl = tx.dsl()
        val updatedRows = dsl.update(Products.TABLE)
            .set(Products.NAME, entity.name)
            .set(Products.DESCRIPTION, entity.description)
            .set(Products.CATEGORY_ID, entity.categoryId)
            .set(Products.BRAND_ID, entity.brandId)
            .set(Products.DEFAULT_BUY_PRICE, entity.defaultBuyPrice)
            .set(Products.DEFAULT_SELL_PRICE, entity.defaultSellPrice)
            .set(Products.TAX_RATE_PERCENT, entity.taxRatePercent)
            .set(Products.MIN_STOCK_QTY, entity.minStockQty)
            .set(Products.MAX_STOCK_QTY, entity.maxStockQty)
            .set(Products.REORDER_POINT_QTY, entity.reorderPointQty)
            .set(Products.IS_ACTIVE, entity.isActive)
            .set(Products.VERSION, expectedVersion + 1)
            .set(Products.UPDATED_AT, now)
            .set(Products.UPDATED_BY, actorId)
            .where(
                Products.ID.eq(entity.id)
                    .and(Products.VERSION.eq(expectedVersion))
                    .and(Products.DELETED_AT.isNull),
            )
            .execute()

        if (updatedRows == 0) return null

        dsl.deleteFrom(ProductUoms.TABLE).where(ProductUoms.PRODUCT_ID.eq(entity.id)).execute()
        insertProductUoms(entity.id, entity.uoms)
        return findProductById(entity.id)
    }

    override fun findPricesForProduct(productId: UUID, priceType: PriceType?): List<ProductPriceEntity> {
        var cond: Condition = ProductPrices.PRODUCT_ID.eq(productId).and(ProductPrices.IS_ACTIVE.isTrue)
        if (priceType != null) cond = cond.and(ProductPrices.PRICE_TYPE.eq(priceType.name))

        return tx.dsl().select(
            ProductPrices.ID,
            ProductPrices.PRODUCT_ID,
            ProductPrices.UOM_ID,
            Uoms.CODE,
            ProductPrices.PRICE_TYPE,
            ProductPrices.BRANCH_ID,
            ProductPrices.CUSTOMER_GROUP_ID,
            ProductPrices.MIN_QTY,
            ProductPrices.UNIT_PRICE,
            ProductPrices.EFFECTIVE_FROM,
            ProductPrices.EFFECTIVE_TO,
            ProductPrices.IS_ACTIVE,
            ProductPrices.VERSION,
        )
            .from(ProductPrices.TABLE)
            .join(Uoms.TABLE).on(ProductPrices.UOM_ID.eq(Uoms.ID))
            .where(cond)
            .orderBy(ProductPrices.EFFECTIVE_FROM.desc(), ProductPrices.MIN_QTY.asc())
            .fetch(::mapProductPrice)
    }

    override fun createPrice(entity: ProductPriceEntity, actorId: UUID): ProductPriceEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(ProductPrices.TABLE)
            .set(ProductPrices.ID, entity.id)
            .set(ProductPrices.PRODUCT_ID, entity.productId)
            .set(ProductPrices.UOM_ID, entity.uomId)
            .set(ProductPrices.PRICE_TYPE, entity.priceType.name)
            .set(ProductPrices.BRANCH_ID, entity.branchId)
            .set(ProductPrices.CUSTOMER_GROUP_ID, entity.customerGroupId)
            .set(ProductPrices.MIN_QTY, entity.minQty)
            .set(ProductPrices.UNIT_PRICE, entity.unitPrice)
            .set(ProductPrices.EFFECTIVE_FROM, entity.effectiveFrom)
            .set(ProductPrices.EFFECTIVE_TO, entity.effectiveTo)
            .set(ProductPrices.IS_ACTIVE, entity.isActive)
            .set(ProductPrices.VERSION, entity.version)
            .set(ProductPrices.CREATED_AT, now)
            .set(ProductPrices.UPDATED_AT, now)
            .set(ProductPrices.CREATED_BY, actorId)
            .set(ProductPrices.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findMatchingPrices(
        productId: UUID,
        uomId: UUID,
        priceType: PriceType,
        branchId: UUID?,
        customerGroupId: UUID?,
        qty: BigDecimal,
        date: LocalDate,
    ): List<ProductPriceEntity> {
        var cond: Condition = ProductPrices.PRODUCT_ID.eq(productId)
            .and(ProductPrices.UOM_ID.eq(uomId))
            .and(ProductPrices.PRICE_TYPE.eq(priceType.name))
            .and(ProductPrices.IS_ACTIVE.isTrue)
            .and(ProductPrices.MIN_QTY.le(qty))
            .and(ProductPrices.EFFECTIVE_FROM.le(date))
            .and(ProductPrices.EFFECTIVE_TO.isNull.or(ProductPrices.EFFECTIVE_TO.ge(date)))

        cond = if (branchId != null) {
            cond.and(ProductPrices.BRANCH_ID.isNull.or(ProductPrices.BRANCH_ID.eq(branchId)))
        } else {
            cond.and(ProductPrices.BRANCH_ID.isNull)
        }

        cond = if (customerGroupId != null) {
            cond.and(ProductPrices.CUSTOMER_GROUP_ID.isNull.or(ProductPrices.CUSTOMER_GROUP_ID.eq(customerGroupId)))
        } else {
            cond.and(ProductPrices.CUSTOMER_GROUP_ID.isNull)
        }

        return tx.dsl().select(
            ProductPrices.ID,
            ProductPrices.PRODUCT_ID,
            ProductPrices.UOM_ID,
            Uoms.CODE,
            ProductPrices.PRICE_TYPE,
            ProductPrices.BRANCH_ID,
            ProductPrices.CUSTOMER_GROUP_ID,
            ProductPrices.MIN_QTY,
            ProductPrices.UNIT_PRICE,
            ProductPrices.EFFECTIVE_FROM,
            ProductPrices.EFFECTIVE_TO,
            ProductPrices.IS_ACTIVE,
            ProductPrices.VERSION,
        )
            .from(ProductPrices.TABLE)
            .join(Uoms.TABLE).on(ProductPrices.UOM_ID.eq(Uoms.ID))
            .where(cond)
            .fetch(::mapProductPrice)
    }

    private fun insertProductUoms(productId: UUID, uoms: List<ProductUomEntity>) {
        val dsl = tx.dsl()
        uoms.forEach { u ->
            dsl.insertInto(ProductUoms.TABLE)
                .set(ProductUoms.ID, u.id)
                .set(ProductUoms.PRODUCT_ID, productId)
                .set(ProductUoms.UOM_ID, u.uomId)
                .set(ProductUoms.LEVEL, u.level)
                .set(ProductUoms.BASE_MULTIPLIER, u.baseMultiplier)
                .set(ProductUoms.IS_BASE, u.isBase)
                .set(ProductUoms.BARCODE, u.barcode)
                .execute()
        }
    }

    private fun fetchProductUoms(productIds: List<UUID>): Map<UUID, List<ProductUomEntity>> {
        if (productIds.isEmpty()) return emptyMap()
        return tx.dsl().select(
            ProductUoms.ID,
            ProductUoms.PRODUCT_ID,
            ProductUoms.UOM_ID,
            Uoms.CODE,
            Uoms.NAME,
            ProductUoms.LEVEL,
            ProductUoms.BASE_MULTIPLIER,
            ProductUoms.IS_BASE,
            ProductUoms.BARCODE,
        )
            .from(ProductUoms.TABLE)
            .join(Uoms.TABLE).on(ProductUoms.UOM_ID.eq(Uoms.ID))
            .where(ProductUoms.PRODUCT_ID.`in`(productIds))
            .orderBy(ProductUoms.LEVEL.asc())
            .fetch { r ->
                ProductUomEntity(
                    id = r.get(ProductUoms.ID)!!,
                    productId = r.get(ProductUoms.PRODUCT_ID)!!,
                    uomId = r.get(ProductUoms.UOM_ID)!!,
                    uomCode = r.get(Uoms.CODE)!!,
                    uomName = r.get(Uoms.NAME)!!,
                    level = r.get(ProductUoms.LEVEL)!!,
                    baseMultiplier = r.get(ProductUoms.BASE_MULTIPLIER)!!,
                    isBase = r.get(ProductUoms.IS_BASE) ?: false,
                    barcode = r.get(ProductUoms.BARCODE),
                )
            }
            .groupBy { it.productId }
    }

    private fun mapCategory(r: Record) = CategoryEntity(
        id = r.get(Categories.ID)!!,
        code = r.get(Categories.CODE)!!,
        name = r.get(Categories.NAME)!!,
        parentId = r.get(Categories.PARENT_ID),
        isActive = r.get(Categories.IS_ACTIVE) ?: true,
        version = r.get(Categories.VERSION) ?: 0L,
    )

    private fun mapBrand(r: Record) = BrandEntity(
        id = r.get(Brands.ID)!!,
        code = r.get(Brands.CODE)!!,
        name = r.get(Brands.NAME)!!,
        isActive = r.get(Brands.IS_ACTIVE) ?: true,
        version = r.get(Brands.VERSION) ?: 0L,
    )

    private fun mapUom(r: Record) = UomEntity(
        id = r.get(Uoms.ID)!!,
        code = r.get(Uoms.CODE)!!,
        name = r.get(Uoms.NAME)!!,
        isActive = r.get(Uoms.IS_ACTIVE) ?: true,
        version = r.get(Uoms.VERSION) ?: 0L,
    )

    private fun mapJoinedProduct(r: Record, uoms: List<ProductUomEntity>) = ProductEntity(
        id = r.get(Products.ID)!!,
        sku = r.get(Products.SKU)!!,
        name = r.get(Products.NAME)!!,
        description = r.get(Products.DESCRIPTION),
        categoryId = r.get(Products.CATEGORY_ID)!!,
        categoryName = r.get(Categories.NAME)!!,
        brandId = r.get(Products.BRAND_ID)!!,
        brandName = r.get(Brands.NAME)!!,
        defaultBuyPrice = r.get(Products.DEFAULT_BUY_PRICE)!!,
        defaultSellPrice = r.get(Products.DEFAULT_SELL_PRICE)!!,
        taxRatePercent = r.get(Products.TAX_RATE_PERCENT)!!,
        trackBatch = r.get(Products.TRACK_BATCH) ?: true,
        trackExpired = r.get(Products.TRACK_EXPIRED) ?: true,
        minStockQty = r.get(Products.MIN_STOCK_QTY)!!,
        maxStockQty = r.get(Products.MAX_STOCK_QTY)!!,
        reorderPointQty = r.get(Products.REORDER_POINT_QTY)!!,
        isActive = r.get(Products.IS_ACTIVE) ?: true,
        uoms = uoms,
        version = r.get(Products.VERSION) ?: 0L,
    )

    private fun mapProductPrice(r: Record) = ProductPriceEntity(
        id = r.get(ProductPrices.ID)!!,
        productId = r.get(ProductPrices.PRODUCT_ID)!!,
        uomId = r.get(ProductPrices.UOM_ID)!!,
        uomCode = r.get(Uoms.CODE)!!,
        priceType = PriceType.valueOf(r.get(ProductPrices.PRICE_TYPE)!!),
        branchId = r.get(ProductPrices.BRANCH_ID),
        customerGroupId = r.get(ProductPrices.CUSTOMER_GROUP_ID),
        minQty = r.get(ProductPrices.MIN_QTY)!!,
        unitPrice = r.get(ProductPrices.UNIT_PRICE)!!,
        effectiveFrom = r.get(ProductPrices.EFFECTIVE_FROM)!!,
        effectiveTo = r.get(ProductPrices.EFFECTIVE_TO),
        isActive = r.get(ProductPrices.IS_ACTIVE) ?: true,
        version = r.get(ProductPrices.VERSION) ?: 0L,
    )
}
