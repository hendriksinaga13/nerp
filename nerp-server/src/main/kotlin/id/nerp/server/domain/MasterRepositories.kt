package id.nerp.server.domain

import id.nerp.shared.dto.PriceType
import java.math.BigDecimal
import java.time.LocalDate
import java.util.UUID

interface MasterCatalogRepository {
    // Categories
    fun findCategories(query: String?, page: Int, pageSize: Int): PageResult<CategoryEntity>
    fun findCategoryById(id: UUID): CategoryEntity?
    fun findCategoryByCode(code: String): CategoryEntity?
    fun createCategory(entity: CategoryEntity, actorId: UUID): CategoryEntity

    // Brands
    fun findBrands(query: String?, page: Int, pageSize: Int): PageResult<BrandEntity>
    fun findBrandById(id: UUID): BrandEntity?
    fun findBrandByCode(code: String): BrandEntity?
    fun createBrand(entity: BrandEntity, actorId: UUID): BrandEntity

    // UoMs
    fun findUoms(query: String?, page: Int, pageSize: Int): PageResult<UomEntity>
    fun findUomsByIds(ids: Set<UUID>): Map<UUID, UomEntity>
    fun findUomByCode(code: String): UomEntity?
    fun createUom(entity: UomEntity, actorId: UUID): UomEntity

    // Products + Product UoMs
    fun findProducts(query: String?, categoryId: UUID?, brandId: UUID?, page: Int, pageSize: Int, sort: String): PageResult<ProductEntity>
    fun findProductById(id: UUID): ProductEntity?
    fun findProductBySku(sku: String): ProductEntity?
    fun createProduct(entity: ProductEntity, actorId: UUID): ProductEntity
    fun updateProduct(entity: ProductEntity, expectedVersion: Long, actorId: UUID): ProductEntity?

    // Tiered Product Prices
    fun findPricesForProduct(productId: UUID, priceType: PriceType?): List<ProductPriceEntity>
    fun createPrice(entity: ProductPriceEntity, actorId: UUID): ProductPriceEntity
    fun findMatchingPrices(
        productId: UUID,
        uomId: UUID,
        priceType: PriceType,
        branchId: UUID?,
        customerGroupId: UUID?,
        qty: BigDecimal,
        date: LocalDate,
    ): List<ProductPriceEntity>
}

interface MasterPartnerOrgRepository {
    // Customer Groups
    fun findCustomerGroups(): List<CustomerGroupEntity>
    fun findCustomerGroupById(id: UUID): CustomerGroupEntity?
    fun findCustomerGroupByCode(code: String): CustomerGroupEntity?
    fun createCustomerGroup(entity: CustomerGroupEntity, actorId: UUID): CustomerGroupEntity

    // Customers
    fun findCustomers(allowedBranchIds: Set<UUID>?, query: String?, page: Int, pageSize: Int, sort: String): PageResult<CustomerEntity>
    fun findCustomerById(id: UUID): CustomerEntity?
    fun findCustomerByCode(code: String): CustomerEntity?
    fun createCustomer(entity: CustomerEntity, actorId: UUID): CustomerEntity

    // Suppliers
    fun findSuppliers(query: String?, page: Int, pageSize: Int, sort: String): PageResult<SupplierEntity>
    fun findSupplierByCode(code: String): SupplierEntity?
    fun createSupplier(entity: SupplierEntity, actorId: UUID): SupplierEntity

    // Warehouses
    fun findWarehouses(allowedBranchIds: Set<UUID>?, query: String?, page: Int, pageSize: Int): PageResult<WarehouseEntity>
    fun findWarehouseByBranchAndCode(branchId: UUID, code: String): WarehouseEntity?
    fun createWarehouse(entity: WarehouseEntity, actorId: UUID): WarehouseEntity

    // Divisions & Departments
    fun findDivisions(): List<DivisionEntity>
    fun findDivisionByCode(code: String): DivisionEntity?
    fun createDivision(entity: DivisionEntity, actorId: UUID): DivisionEntity

    fun findDepartments(allowedBranchIds: Set<UUID>?): List<DepartmentEntity>
    fun findDepartmentByBranchAndCode(branchId: UUID, code: String): DepartmentEntity?
    fun createDepartment(entity: DepartmentEntity, actorId: UUID): DepartmentEntity

    // Salesmen & Distribution Routes
    fun findSalesmen(allowedBranchIds: Set<UUID>?, query: String?, page: Int, pageSize: Int): PageResult<SalesmanEntity>
    fun findSalesmanByCode(code: String): SalesmanEntity?
    fun createSalesman(entity: SalesmanEntity, actorId: UUID): SalesmanEntity

    fun findRoutes(allowedBranchIds: Set<UUID>?): List<DistributionRouteEntity>
    fun findRouteByCode(code: String): DistributionRouteEntity?
    fun createRoute(entity: DistributionRouteEntity, actorId: UUID): DistributionRouteEntity

    // Promo Groups & Payment Methods
    fun findPromoGroups(): List<PromoGroupEntity>
    fun findPromoGroupByCode(code: String): PromoGroupEntity?
    fun createPromoGroup(entity: PromoGroupEntity, actorId: UUID): PromoGroupEntity

    fun findPaymentMethods(): List<PaymentMethodEntity>
    fun findPaymentMethodByCode(code: String): PaymentMethodEntity?
    fun createPaymentMethod(entity: PaymentMethodEntity, actorId: UUID): PaymentMethodEntity

    // Chart of Accounts
    fun findChartOfAccounts(query: String?, accountType: String?): List<ChartOfAccountEntity>
    fun findCoaById(id: UUID): ChartOfAccountEntity?
    fun findCoaByCode(code: String): ChartOfAccountEntity?
    fun createCoa(entity: ChartOfAccountEntity, actorId: UUID): ChartOfAccountEntity
}
