package id.nerp.shared.dto

import id.nerp.shared.domain.Money
import kotlinx.serialization.Serializable

// =============================================================================
// Catalog: Category, Brand, UoM, Product (min. 3 UoMs), Tiered Prices
// =============================================================================

@Serializable
data class CategoryDto(
    val id: String,
    val code: String,
    val name: String,
    val parentId: String? = null,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateCategoryRequest(
    val code: String,
    val name: String,
    val parentId: String? = null,
)

@Serializable
data class BrandDto(
    val id: String,
    val code: String,
    val name: String,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateBrandRequest(
    val code: String,
    val name: String,
)

@Serializable
data class UomDto(
    val id: String,
    val code: String,
    val name: String,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateUomRequest(
    val code: String,
    val name: String,
)

@Serializable
data class ProductUomDto(
    val id: String? = null,
    val uomId: String,
    val uomCode: String = "",
    val uomName: String = "",
    val level: Int,
    val baseMultiplier: String,
    val isBase: Boolean,
    val barcode: String? = null,
)

@Serializable
data class ProductDto(
    val id: String,
    val sku: String,
    val name: String,
    val description: String?,
    val categoryId: String,
    val categoryName: String = "",
    val brandId: String,
    val brandName: String = "",
    val defaultBuyPrice: Money,
    val defaultSellPrice: Money,
    val taxRatePercent: String,
    val trackBatch: Boolean,
    val trackExpired: Boolean,
    val minStockQty: String,
    val maxStockQty: String,
    val reorderPointQty: String,
    val isActive: Boolean,
    val uoms: List<ProductUomDto>,
    val version: Long,
)

@Serializable
data class CreateProductRequest(
    val sku: String,
    val name: String,
    val description: String? = null,
    val categoryId: String,
    val brandId: String,
    val defaultBuyPrice: Money,
    val defaultSellPrice: Money,
    val taxRatePercent: String = "11.0000",
    val trackBatch: Boolean = true,
    val trackExpired: Boolean = true,
    val minStockQty: String = "0",
    val maxStockQty: String = "0",
    val reorderPointQty: String = "0",
    val uoms: List<ProductUomDto>,
)

@Serializable
data class UpdateProductRequest(
    val name: String,
    val description: String? = null,
    val categoryId: String,
    val brandId: String,
    val defaultBuyPrice: Money,
    val defaultSellPrice: Money,
    val taxRatePercent: String,
    val minStockQty: String,
    val maxStockQty: String,
    val reorderPointQty: String,
    val isActive: Boolean = true,
    val uoms: List<ProductUomDto>,
    val version: Long,
)

@Serializable
enum class PriceType { SELL, BUY }

@Serializable
data class ProductPriceDto(
    val id: String,
    val productId: String,
    val uomId: String,
    val uomCode: String = "",
    val priceType: PriceType,
    val branchId: String? = null,
    val customerGroupId: String? = null,
    val minQty: String,
    val unitPrice: Money,
    val effectiveFrom: String, // ISO-8601 YYYY-MM-DD
    val effectiveTo: String? = null,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateProductPriceRequest(
    val productId: String,
    val uomId: String,
    val priceType: PriceType = PriceType.SELL,
    val branchId: String? = null,
    val customerGroupId: String? = null,
    val minQty: String = "1",
    val unitPrice: Money,
    val effectiveFrom: String,
    val effectiveTo: String? = null,
)

@Serializable
data class ResolvePriceRequest(
    val productId: String,
    val uomId: String,
    val priceType: PriceType = PriceType.SELL,
    val branchId: String? = null,
    val customerGroupId: String? = null,
    val qty: String = "1",
    val date: String, // YYYY-MM-DD
)

@Serializable
data class ResolvedPriceResponse(
    val productId: String,
    val uomId: String,
    val priceType: PriceType,
    val resolvedPrice: Money,
    val matchedRuleId: String?,
    val matchedScope: String, // e.g., BRANCH_GROUP_TIER, GROUP_TIER, BRANCH_TIER, GLOBAL_TIER, DEFAULT_PRODUCT
    val appliedMinQty: String,
)

// =============================================================================
// Partners & Organization: CustomerGroup, Customer, Supplier, Warehouse,
// Division, Department, Salesman, Route, PromoGroup, PaymentMethod, CoA
// =============================================================================

@Serializable
data class CustomerGroupDto(
    val id: String,
    val code: String,
    val name: String,
    val defaultDiscountPercent: String = "0.0000",
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateCustomerGroupRequest(
    val code: String,
    val name: String,
    val defaultDiscountPercent: String = "0",
)

@Serializable
data class CustomerDto(
    val id: String,
    val code: String,
    val name: String,
    val customerGroupId: String,
    val branchId: String,
    val salesmanId: String? = null,
    val address: String? = null,
    val city: String? = null,
    val phone: String? = null,
    val email: String? = null,
    val npwp: String? = null,
    val isPkp: Boolean = false,
    val creditLimit: Money,
    val creditDays: Int,
    val isCreditBlocked: Boolean,
    val isActive: Boolean,
    val version: Long,
)

@Serializable
data class CreateCustomerRequest(
    val code: String,
    val name: String,
    val customerGroupId: String,
    val branchId: String,
    val salesmanId: String? = null,
    val address: String? = null,
    val city: String? = null,
    val phone: String? = null,
    val email: String? = null,
    val npwp: String? = null,
    val isPkp: Boolean = false,
    val creditLimit: Money = Money.ZERO,
    val creditDays: Int = 30,
)

@Serializable
data class SupplierDto(
    val id: String,
    val code: String,
    val name: String,
    val address: String? = null,
    val city: String? = null,
    val phone: String? = null,
    val email: String? = null,
    val npwp: String? = null,
    val isPkp: Boolean = false,
    val paymentTermDays: Int = 30,
    val bankName: String? = null,
    val bankAccountNo: String? = null,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateSupplierRequest(
    val code: String,
    val name: String,
    val address: String? = null,
    val city: String? = null,
    val phone: String? = null,
    val email: String? = null,
    val npwp: String? = null,
    val isPkp: Boolean = false,
    val paymentTermDays: Int = 30,
    val bankName: String? = null,
    val bankAccountNo: String? = null,
)

@Serializable
enum class WarehouseType { MAIN, TRANSIT, CANVAS, RETURN }

@Serializable
data class WarehouseDto(
    val id: String,
    val branchId: String,
    val code: String,
    val name: String,
    val warehouseType: WarehouseType,
    val address: String? = null,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateWarehouseRequest(
    val branchId: String,
    val code: String,
    val name: String,
    val warehouseType: WarehouseType = WarehouseType.MAIN,
    val address: String? = null,
)

@Serializable
data class DivisionDto(
    val id: String,
    val code: String,
    val name: String,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateDivisionRequest(
    val code: String,
    val name: String,
)

@Serializable
data class DepartmentDto(
    val id: String,
    val branchId: String,
    val divisionId: String? = null,
    val code: String,
    val name: String,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateDepartmentRequest(
    val branchId: String,
    val divisionId: String? = null,
    val code: String,
    val name: String,
)

@Serializable
data class SalesmanDto(
    val id: String,
    val code: String,
    val name: String,
    val branchId: String,
    val divisionId: String? = null,
    val userId: String? = null,
    val phone: String? = null,
    val salesType: String = "TAKING_ORDER", // TAKING_ORDER / CANVAS / HYBRID
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateSalesmanRequest(
    val code: String,
    val name: String,
    val branchId: String,
    val divisionId: String? = null,
    val userId: String? = null,
    val phone: String? = null,
    val salesType: String = "TAKING_ORDER",
)

@Serializable
data class DistributionRouteDto(
    val id: String,
    val code: String,
    val name: String,
    val branchId: String,
    val salesmanId: String? = null,
    val visitDay: String, // MONDAY..SUNDAY
    val customerIds: List<String> = emptyList(),
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateDistributionRouteRequest(
    val code: String,
    val name: String,
    val branchId: String,
    val salesmanId: String? = null,
    val visitDay: String,
    val customerIds: List<String> = emptyList(),
)

@Serializable
enum class PromoType { DISCOUNT_PERCENT, DISCOUNT_AMOUNT, BONUS_PRODUCT, BUNDLE }

@Serializable
data class PromoGroupDto(
    val id: String,
    val code: String,
    val name: String,
    val promoType: PromoType,
    val discountValue: String,
    val effectiveFrom: String,
    val effectiveTo: String? = null,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreatePromoGroupRequest(
    val code: String,
    val name: String,
    val promoType: PromoType,
    val discountValue: String,
    val effectiveFrom: String,
    val effectiveTo: String? = null,
)

@Serializable
enum class PaymentMethodType { CASH, BANK_TRANSFER, GIRO, CREDIT }

@Serializable
data class PaymentMethodDto(
    val id: String,
    val code: String,
    val name: String,
    val methodType: PaymentMethodType,
    val coaId: String? = null,
    val requiresClearing: Boolean = false,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreatePaymentMethodRequest(
    val code: String,
    val name: String,
    val methodType: PaymentMethodType,
    val coaId: String? = null,
    val requiresClearing: Boolean = false,
)

@Serializable
enum class AccountType { ASSET, LIABILITY, EQUITY, REVENUE, COGS, EXPENSE }

@Serializable
enum class NormalBalance { DEBIT, CREDIT }

@Serializable
data class ChartOfAccountDto(
    val id: String,
    val code: String,
    val name: String,
    val accountType: AccountType,
    val normalBalance: NormalBalance,
    val parentId: String? = null,
    val isPostable: Boolean = true,
    val isActive: Boolean = true,
    val version: Long = 0L,
)

@Serializable
data class CreateChartOfAccountRequest(
    val code: String,
    val name: String,
    val accountType: AccountType,
    val normalBalance: NormalBalance,
    val parentId: String? = null,
    val isPostable: Boolean = true,
)
