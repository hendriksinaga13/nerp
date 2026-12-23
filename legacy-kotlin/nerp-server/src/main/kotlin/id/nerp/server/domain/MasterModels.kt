package id.nerp.server.domain

import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.PaymentMethodType
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.PromoType
import id.nerp.shared.dto.WarehouseType
import java.math.BigDecimal
import java.time.LocalDate
import java.util.UUID

data class CategoryEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val parentId: UUID?,
    val isActive: Boolean,
    val version: Long,
)

data class BrandEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val isActive: Boolean,
    val version: Long,
)

data class UomEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val isActive: Boolean,
    val version: Long,
)

data class ProductUomEntity(
    val id: UUID,
    val productId: UUID,
    val uomId: UUID,
    val uomCode: String,
    val uomName: String,
    val level: Int,
    val baseMultiplier: BigDecimal,
    val isBase: Boolean,
    val barcode: String?,
)

data class ProductEntity(
    val id: UUID,
    val sku: String,
    val name: String,
    val description: String?,
    val categoryId: UUID,
    val categoryName: String,
    val brandId: UUID,
    val brandName: String,
    val defaultBuyPrice: BigDecimal,
    val defaultSellPrice: BigDecimal,
    val taxRatePercent: BigDecimal,
    val trackBatch: Boolean,
    val trackExpired: Boolean,
    val minStockQty: BigDecimal,
    val maxStockQty: BigDecimal,
    val reorderPointQty: BigDecimal,
    val isActive: Boolean,
    val uoms: List<ProductUomEntity>,
    val version: Long,
)

data class ProductPriceEntity(
    val id: UUID,
    val productId: UUID,
    val uomId: UUID,
    val uomCode: String,
    val priceType: PriceType,
    val branchId: UUID?,
    val customerGroupId: UUID?,
    val minQty: BigDecimal,
    val unitPrice: BigDecimal,
    val effectiveFrom: LocalDate,
    val effectiveTo: LocalDate?,
    val isActive: Boolean,
    val version: Long,
)

data class CustomerGroupEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val defaultDiscountPercent: BigDecimal,
    val isActive: Boolean,
    val version: Long,
)

data class CustomerEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val customerGroupId: UUID,
    val branchId: UUID,
    val salesmanId: UUID?,
    val address: String?,
    val city: String?,
    val phone: String?,
    val email: String?,
    val npwp: String?,
    val isPkp: Boolean,
    val creditLimit: BigDecimal,
    val creditDays: Int,
    val isCreditBlocked: Boolean,
    val isActive: Boolean,
    val version: Long,
)

data class SupplierEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val address: String?,
    val city: String?,
    val phone: String?,
    val email: String?,
    val npwp: String?,
    val isPkp: Boolean,
    val paymentTermDays: Int,
    val bankName: String?,
    val bankAccountNo: String?,
    val isActive: Boolean,
    val version: Long,
)

data class WarehouseEntity(
    val id: UUID,
    val branchId: UUID,
    val code: String,
    val name: String,
    val warehouseType: WarehouseType,
    val address: String?,
    val isActive: Boolean,
    val version: Long,
)

data class DivisionEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val isActive: Boolean,
    val version: Long,
)

data class DepartmentEntity(
    val id: UUID,
    val branchId: UUID,
    val divisionId: UUID?,
    val code: String,
    val name: String,
    val isActive: Boolean,
    val version: Long,
)

data class SalesmanEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val branchId: UUID,
    val divisionId: UUID?,
    val userId: UUID?,
    val phone: String?,
    val salesType: String,
    val isActive: Boolean,
    val version: Long,
)

data class DistributionRouteEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val branchId: UUID,
    val salesmanId: UUID?,
    val visitDay: String,
    val customerIds: List<UUID>,
    val isActive: Boolean,
    val version: Long,
)

data class PromoGroupEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val promoType: PromoType,
    val discountValue: BigDecimal,
    val effectiveFrom: LocalDate,
    val effectiveTo: LocalDate?,
    val isActive: Boolean,
    val version: Long,
)

data class PaymentMethodEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val methodType: PaymentMethodType,
    val coaId: UUID?,
    val requiresClearing: Boolean,
    val isActive: Boolean,
    val version: Long,
)

data class ChartOfAccountEntity(
    val id: UUID,
    val code: String,
    val name: String,
    val accountType: AccountType,
    val normalBalance: NormalBalance,
    val parentId: UUID?,
    val isPostable: Boolean,
    val isActive: Boolean,
    val version: Long,
)
