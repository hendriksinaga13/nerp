package id.nerp.server.infrastructure.persistence

import id.nerp.server.domain.ChartOfAccountEntity
import id.nerp.server.domain.CustomerEntity
import id.nerp.server.domain.CustomerGroupEntity
import id.nerp.server.domain.DepartmentEntity
import id.nerp.server.domain.DistributionRouteEntity
import id.nerp.server.domain.DivisionEntity
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.PaymentMethodEntity
import id.nerp.server.domain.PromoGroupEntity
import id.nerp.server.domain.SalesmanEntity
import id.nerp.server.domain.SupplierEntity
import id.nerp.server.domain.WarehouseEntity
import id.nerp.server.infrastructure.persistence.MasterTables.ChartOfAccounts
import id.nerp.server.infrastructure.persistence.MasterTables.CustomerGroups
import id.nerp.server.infrastructure.persistence.MasterTables.Customers
import id.nerp.server.infrastructure.persistence.MasterTables.Departments
import id.nerp.server.infrastructure.persistence.MasterTables.DistributionRoutes
import id.nerp.server.infrastructure.persistence.MasterTables.Divisions
import id.nerp.server.infrastructure.persistence.MasterTables.PaymentMethods
import id.nerp.server.infrastructure.persistence.MasterTables.PromoGroups
import id.nerp.server.infrastructure.persistence.MasterTables.RouteCustomers
import id.nerp.server.infrastructure.persistence.MasterTables.Salesmen
import id.nerp.server.infrastructure.persistence.MasterTables.Suppliers
import id.nerp.server.infrastructure.persistence.MasterTables.Warehouses
import id.nerp.shared.dto.AccountType
import id.nerp.shared.dto.NormalBalance
import id.nerp.shared.dto.PaymentMethodType
import id.nerp.shared.dto.PromoType
import id.nerp.shared.dto.WarehouseType
import org.jooq.Condition
import org.jooq.Record
import org.jooq.impl.DSL
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class JooqMasterPartnerOrgRepository(
    private val tx: JooqTransactionManager,
) : MasterPartnerOrgRepository {

    override fun findCustomerGroups(): List<CustomerGroupEntity> =
        tx.dsl().selectFrom(CustomerGroups.TABLE)
            .where(CustomerGroups.DELETED_AT.isNull)
            .orderBy(CustomerGroups.CODE.asc())
            .fetch(::mapCustomerGroup)

    override fun findCustomerGroupById(id: UUID): CustomerGroupEntity? =
        tx.dsl().selectFrom(CustomerGroups.TABLE)
            .where(CustomerGroups.ID.eq(id).and(CustomerGroups.DELETED_AT.isNull))
            .fetchOne(::mapCustomerGroup)

    override fun findCustomerGroupByCode(code: String): CustomerGroupEntity? =
        tx.dsl().selectFrom(CustomerGroups.TABLE)
            .where(DSL.upper(CustomerGroups.CODE).eq(code.trim().uppercase()).and(CustomerGroups.DELETED_AT.isNull))
            .fetchOne(::mapCustomerGroup)

    override fun createCustomerGroup(entity: CustomerGroupEntity, actorId: UUID): CustomerGroupEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(CustomerGroups.TABLE)
            .set(CustomerGroups.ID, entity.id)
            .set(CustomerGroups.CODE, entity.code)
            .set(CustomerGroups.NAME, entity.name)
            .set(CustomerGroups.DEFAULT_DISCOUNT_PERCENT, entity.defaultDiscountPercent)
            .set(CustomerGroups.IS_ACTIVE, entity.isActive)
            .set(CustomerGroups.VERSION, entity.version)
            .set(CustomerGroups.CREATED_AT, now)
            .set(CustomerGroups.UPDATED_AT, now)
            .set(CustomerGroups.CREATED_BY, actorId)
            .set(CustomerGroups.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findCustomers(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
        sort: String,
    ): PageResult<CustomerEntity> {
        var cond: Condition = Customers.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) return PageResult(emptyList(), page, pageSize, 0L, sort)
            cond = cond.and(Customers.BRANCH_ID.`in`(allowedBranchIds))
        }
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(
                Customers.CODE.likeIgnoreCase(pat)
                    .or(Customers.NAME.likeIgnoreCase(pat))
                    .or(Customers.CITY.likeIgnoreCase(pat)),
            )
        }
        val total = tx.dsl().fetchCount(Customers.TABLE, cond).toLong()
        val sortField = when (sort.lowercase()) {
            "name:asc" -> Customers.NAME.asc()
            "name:desc" -> Customers.NAME.desc()
            "code:desc" -> Customers.CODE.desc()
            else -> Customers.CODE.asc()
        }
        val items = tx.dsl().selectFrom(Customers.TABLE)
            .where(cond)
            .orderBy(sortField)
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapCustomer)
        return PageResult(items, page, pageSize, total, sort)
    }

    override fun findCustomerById(id: UUID): CustomerEntity? =
        tx.dsl().selectFrom(Customers.TABLE)
            .where(Customers.ID.eq(id).and(Customers.DELETED_AT.isNull))
            .fetchOne(::mapCustomer)

    override fun findCustomerByCode(code: String): CustomerEntity? =
        tx.dsl().selectFrom(Customers.TABLE)
            .where(DSL.upper(Customers.CODE).eq(code.trim().uppercase()).and(Customers.DELETED_AT.isNull))
            .fetchOne(::mapCustomer)

    override fun createCustomer(entity: CustomerEntity, actorId: UUID): CustomerEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Customers.TABLE)
            .set(Customers.ID, entity.id)
            .set(Customers.CODE, entity.code)
            .set(Customers.NAME, entity.name)
            .set(Customers.CUSTOMER_GROUP_ID, entity.customerGroupId)
            .set(Customers.BRANCH_ID, entity.branchId)
            .set(Customers.SALESMAN_ID, entity.salesmanId)
            .set(Customers.ADDRESS, entity.address)
            .set(Customers.CITY, entity.city)
            .set(Customers.PHONE, entity.phone)
            .set(Customers.EMAIL, entity.email)
            .set(Customers.NPWP, entity.npwp)
            .set(Customers.IS_PKP, entity.isPkp)
            .set(Customers.CREDIT_LIMIT, entity.creditLimit)
            .set(Customers.CREDIT_DAYS, entity.creditDays)
            .set(Customers.IS_CREDIT_BLOCKED, entity.isCreditBlocked)
            .set(Customers.IS_ACTIVE, entity.isActive)
            .set(Customers.VERSION, entity.version)
            .set(Customers.CREATED_AT, now)
            .set(Customers.UPDATED_AT, now)
            .set(Customers.CREATED_BY, actorId)
            .set(Customers.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findSuppliers(query: String?, page: Int, pageSize: Int, sort: String): PageResult<SupplierEntity> {
        var cond: Condition = Suppliers.DELETED_AT.isNull
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Suppliers.CODE.likeIgnoreCase(pat).or(Suppliers.NAME.likeIgnoreCase(pat)))
        }
        val total = tx.dsl().fetchCount(Suppliers.TABLE, cond).toLong()
        val sortField = when (sort.lowercase()) {
            "name:asc" -> Suppliers.NAME.asc()
            "name:desc" -> Suppliers.NAME.desc()
            else -> Suppliers.CODE.asc()
        }
        val items = tx.dsl().selectFrom(Suppliers.TABLE)
            .where(cond)
            .orderBy(sortField)
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapSupplier)
        return PageResult(items, page, pageSize, total, sort)
    }

    override fun findSupplierByCode(code: String): SupplierEntity? =
        tx.dsl().selectFrom(Suppliers.TABLE)
            .where(DSL.upper(Suppliers.CODE).eq(code.trim().uppercase()).and(Suppliers.DELETED_AT.isNull))
            .fetchOne(::mapSupplier)

    override fun createSupplier(entity: SupplierEntity, actorId: UUID): SupplierEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Suppliers.TABLE)
            .set(Suppliers.ID, entity.id)
            .set(Suppliers.CODE, entity.code)
            .set(Suppliers.NAME, entity.name)
            .set(Suppliers.ADDRESS, entity.address)
            .set(Suppliers.CITY, entity.city)
            .set(Suppliers.PHONE, entity.phone)
            .set(Suppliers.EMAIL, entity.email)
            .set(Suppliers.NPWP, entity.npwp)
            .set(Suppliers.IS_PKP, entity.isPkp)
            .set(Suppliers.PAYMENT_TERM_DAYS, entity.paymentTermDays)
            .set(Suppliers.BANK_NAME, entity.bankName)
            .set(Suppliers.BANK_ACCOUNT_NO, entity.bankAccountNo)
            .set(Suppliers.IS_ACTIVE, entity.isActive)
            .set(Suppliers.VERSION, entity.version)
            .set(Suppliers.CREATED_AT, now)
            .set(Suppliers.UPDATED_AT, now)
            .set(Suppliers.CREATED_BY, actorId)
            .set(Suppliers.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findWarehouses(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
    ): PageResult<WarehouseEntity> {
        var cond: Condition = Warehouses.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) return PageResult(emptyList(), page, pageSize, 0L, "code:asc")
            cond = cond.and(Warehouses.BRANCH_ID.`in`(allowedBranchIds))
        }
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Warehouses.CODE.likeIgnoreCase(pat).or(Warehouses.NAME.likeIgnoreCase(pat)))
        }
        val total = tx.dsl().fetchCount(Warehouses.TABLE, cond).toLong()
        val items = tx.dsl().selectFrom(Warehouses.TABLE)
            .where(cond)
            .orderBy(Warehouses.CODE.asc())
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapWarehouse)
        return PageResult(items, page, pageSize, total, "code:asc")
    }

    override fun findWarehouseByBranchAndCode(branchId: UUID, code: String): WarehouseEntity? =
        tx.dsl().selectFrom(Warehouses.TABLE)
            .where(
                Warehouses.BRANCH_ID.eq(branchId)
                    .and(DSL.upper(Warehouses.CODE).eq(code.trim().uppercase()))
                    .and(Warehouses.DELETED_AT.isNull),
            )
            .fetchOne(::mapWarehouse)

    override fun createWarehouse(entity: WarehouseEntity, actorId: UUID): WarehouseEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Warehouses.TABLE)
            .set(Warehouses.ID, entity.id)
            .set(Warehouses.BRANCH_ID, entity.branchId)
            .set(Warehouses.CODE, entity.code)
            .set(Warehouses.NAME, entity.name)
            .set(Warehouses.WAREHOUSE_TYPE, entity.warehouseType.name)
            .set(Warehouses.ADDRESS, entity.address)
            .set(Warehouses.IS_ACTIVE, entity.isActive)
            .set(Warehouses.VERSION, entity.version)
            .set(Warehouses.CREATED_AT, now)
            .set(Warehouses.UPDATED_AT, now)
            .set(Warehouses.CREATED_BY, actorId)
            .set(Warehouses.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findDivisions(): List<DivisionEntity> =
        tx.dsl().selectFrom(Divisions.TABLE)
            .where(Divisions.DELETED_AT.isNull)
            .orderBy(Divisions.CODE.asc())
            .fetch(::mapDivision)

    override fun findDivisionByCode(code: String): DivisionEntity? =
        tx.dsl().selectFrom(Divisions.TABLE)
            .where(DSL.upper(Divisions.CODE).eq(code.trim().uppercase()).and(Divisions.DELETED_AT.isNull))
            .fetchOne(::mapDivision)

    override fun createDivision(entity: DivisionEntity, actorId: UUID): DivisionEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Divisions.TABLE)
            .set(Divisions.ID, entity.id)
            .set(Divisions.CODE, entity.code)
            .set(Divisions.NAME, entity.name)
            .set(Divisions.IS_ACTIVE, entity.isActive)
            .set(Divisions.VERSION, entity.version)
            .set(Divisions.CREATED_AT, now)
            .set(Divisions.UPDATED_AT, now)
            .set(Divisions.CREATED_BY, actorId)
            .set(Divisions.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findDepartments(allowedBranchIds: Set<UUID>?): List<DepartmentEntity> {
        var cond: Condition = Departments.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) return emptyList()
            cond = cond.and(Departments.BRANCH_ID.`in`(allowedBranchIds))
        }
        return tx.dsl().selectFrom(Departments.TABLE)
            .where(cond)
            .orderBy(Departments.CODE.asc())
            .fetch(::mapDepartment)
    }

    override fun findDepartmentByBranchAndCode(branchId: UUID, code: String): DepartmentEntity? =
        tx.dsl().selectFrom(Departments.TABLE)
            .where(
                Departments.BRANCH_ID.eq(branchId)
                    .and(DSL.upper(Departments.CODE).eq(code.trim().uppercase()))
                    .and(Departments.DELETED_AT.isNull),
            )
            .fetchOne(::mapDepartment)

    override fun createDepartment(entity: DepartmentEntity, actorId: UUID): DepartmentEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Departments.TABLE)
            .set(Departments.ID, entity.id)
            .set(Departments.BRANCH_ID, entity.branchId)
            .set(Departments.DIVISION_ID, entity.divisionId)
            .set(Departments.CODE, entity.code)
            .set(Departments.NAME, entity.name)
            .set(Departments.IS_ACTIVE, entity.isActive)
            .set(Departments.VERSION, entity.version)
            .set(Departments.CREATED_AT, now)
            .set(Departments.UPDATED_AT, now)
            .set(Departments.CREATED_BY, actorId)
            .set(Departments.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findSalesmen(
        allowedBranchIds: Set<UUID>?,
        query: String?,
        page: Int,
        pageSize: Int,
    ): PageResult<SalesmanEntity> {
        var cond: Condition = Salesmen.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) return PageResult(emptyList(), page, pageSize, 0L, "code:asc")
            cond = cond.and(Salesmen.BRANCH_ID.`in`(allowedBranchIds))
        }
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(Salesmen.CODE.likeIgnoreCase(pat).or(Salesmen.NAME.likeIgnoreCase(pat)))
        }
        val total = tx.dsl().fetchCount(Salesmen.TABLE, cond).toLong()
        val items = tx.dsl().selectFrom(Salesmen.TABLE)
            .where(cond)
            .orderBy(Salesmen.CODE.asc())
            .limit(pageSize)
            .offset((page - 1) * pageSize)
            .fetch(::mapSalesman)
        return PageResult(items, page, pageSize, total, "code:asc")
    }

    override fun findSalesmanByCode(code: String): SalesmanEntity? =
        tx.dsl().selectFrom(Salesmen.TABLE)
            .where(DSL.upper(Salesmen.CODE).eq(code.trim().uppercase()).and(Salesmen.DELETED_AT.isNull))
            .fetchOne(::mapSalesman)

    override fun createSalesman(entity: SalesmanEntity, actorId: UUID): SalesmanEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(Salesmen.TABLE)
            .set(Salesmen.ID, entity.id)
            .set(Salesmen.CODE, entity.code)
            .set(Salesmen.NAME, entity.name)
            .set(Salesmen.BRANCH_ID, entity.branchId)
            .set(Salesmen.DIVISION_ID, entity.divisionId)
            .set(Salesmen.USER_ID, entity.userId)
            .set(Salesmen.PHONE, entity.phone)
            .set(Salesmen.SALES_TYPE, entity.salesType)
            .set(Salesmen.IS_ACTIVE, entity.isActive)
            .set(Salesmen.VERSION, entity.version)
            .set(Salesmen.CREATED_AT, now)
            .set(Salesmen.UPDATED_AT, now)
            .set(Salesmen.CREATED_BY, actorId)
            .set(Salesmen.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findRoutes(allowedBranchIds: Set<UUID>?): List<DistributionRouteEntity> {
        var cond: Condition = DistributionRoutes.DELETED_AT.isNull
        if (allowedBranchIds != null) {
            if (allowedBranchIds.isEmpty()) return emptyList()
            cond = cond.and(DistributionRoutes.BRANCH_ID.`in`(allowedBranchIds))
        }
        val routes = tx.dsl().selectFrom(DistributionRoutes.TABLE)
            .where(cond)
            .orderBy(DistributionRoutes.CODE.asc())
            .fetch()
        val ids = routes.map { it.get(DistributionRoutes.ID)!! }
        val custsByRoute = if (ids.isEmpty()) emptyMap() else {
            tx.dsl().selectFrom(RouteCustomers.TABLE)
                .where(RouteCustomers.ROUTE_ID.`in`(ids))
                .orderBy(RouteCustomers.STOP_ORDER.asc())
                .fetch()
                .groupBy({ it.get(RouteCustomers.ROUTE_ID)!! }, { it.get(RouteCustomers.CUSTOMER_ID)!! })
        }
        return routes.map { r ->
            val id = r.get(DistributionRoutes.ID)!!
            DistributionRouteEntity(
                id = id,
                code = r.get(DistributionRoutes.CODE)!!,
                name = r.get(DistributionRoutes.NAME)!!,
                branchId = r.get(DistributionRoutes.BRANCH_ID)!!,
                salesmanId = r.get(DistributionRoutes.SALESMAN_ID),
                visitDay = r.get(DistributionRoutes.VISIT_DAY)!!,
                customerIds = custsByRoute[id].orEmpty(),
                isActive = r.get(DistributionRoutes.IS_ACTIVE) ?: true,
                version = r.get(DistributionRoutes.VERSION) ?: 0L,
            )
        }
    }

    override fun findRouteByCode(code: String): DistributionRouteEntity? =
        tx.dsl().selectFrom(DistributionRoutes.TABLE)
            .where(DSL.upper(DistributionRoutes.CODE).eq(code.trim().uppercase()).and(DistributionRoutes.DELETED_AT.isNull))
            .fetchOne { r ->
                val id = r.get(DistributionRoutes.ID)!!
                val custs = tx.dsl().select(RouteCustomers.CUSTOMER_ID)
                    .from(RouteCustomers.TABLE)
                    .where(RouteCustomers.ROUTE_ID.eq(id))
                    .orderBy(RouteCustomers.STOP_ORDER.asc())
                    .fetch(RouteCustomers.CUSTOMER_ID)
                DistributionRouteEntity(
                    id = id,
                    code = r.get(DistributionRoutes.CODE)!!,
                    name = r.get(DistributionRoutes.NAME)!!,
                    branchId = r.get(DistributionRoutes.BRANCH_ID)!!,
                    salesmanId = r.get(DistributionRoutes.SALESMAN_ID),
                    visitDay = r.get(DistributionRoutes.VISIT_DAY)!!,
                    customerIds = custs,
                    isActive = r.get(DistributionRoutes.IS_ACTIVE) ?: true,
                    version = r.get(DistributionRoutes.VERSION) ?: 0L,
                )
            }

    override fun createRoute(entity: DistributionRouteEntity, actorId: UUID): DistributionRouteEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        val dsl = tx.dsl()
        dsl.insertInto(DistributionRoutes.TABLE)
            .set(DistributionRoutes.ID, entity.id)
            .set(DistributionRoutes.CODE, entity.code)
            .set(DistributionRoutes.NAME, entity.name)
            .set(DistributionRoutes.BRANCH_ID, entity.branchId)
            .set(DistributionRoutes.SALESMAN_ID, entity.salesmanId)
            .set(DistributionRoutes.VISIT_DAY, entity.visitDay)
            .set(DistributionRoutes.IS_ACTIVE, entity.isActive)
            .set(DistributionRoutes.VERSION, entity.version)
            .set(DistributionRoutes.CREATED_AT, now)
            .set(DistributionRoutes.UPDATED_AT, now)
            .set(DistributionRoutes.CREATED_BY, actorId)
            .set(DistributionRoutes.UPDATED_BY, actorId)
            .execute()
        entity.customerIds.distinct().forEachIndexed { idx, custId ->
            dsl.insertInto(RouteCustomers.TABLE)
                .set(RouteCustomers.ROUTE_ID, entity.id)
                .set(RouteCustomers.CUSTOMER_ID, custId)
                .set(RouteCustomers.STOP_ORDER, idx + 1)
                .execute()
        }
        return entity
    }

    override fun findPromoGroups(): List<PromoGroupEntity> =
        tx.dsl().selectFrom(PromoGroups.TABLE)
            .where(PromoGroups.DELETED_AT.isNull)
            .orderBy(PromoGroups.EFFECTIVE_FROM.desc(), PromoGroups.CODE.asc())
            .fetch(::mapPromoGroup)

    override fun findPromoGroupByCode(code: String): PromoGroupEntity? =
        tx.dsl().selectFrom(PromoGroups.TABLE)
            .where(DSL.upper(PromoGroups.CODE).eq(code.trim().uppercase()).and(PromoGroups.DELETED_AT.isNull))
            .fetchOne(::mapPromoGroup)

    override fun createPromoGroup(entity: PromoGroupEntity, actorId: UUID): PromoGroupEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(PromoGroups.TABLE)
            .set(PromoGroups.ID, entity.id)
            .set(PromoGroups.CODE, entity.code)
            .set(PromoGroups.NAME, entity.name)
            .set(PromoGroups.PROMO_TYPE, entity.promoType.name)
            .set(PromoGroups.DISCOUNT_VALUE, entity.discountValue)
            .set(PromoGroups.EFFECTIVE_FROM, entity.effectiveFrom)
            .set(PromoGroups.EFFECTIVE_TO, entity.effectiveTo)
            .set(PromoGroups.IS_ACTIVE, entity.isActive)
            .set(PromoGroups.VERSION, entity.version)
            .set(PromoGroups.CREATED_AT, now)
            .set(PromoGroups.UPDATED_AT, now)
            .set(PromoGroups.CREATED_BY, actorId)
            .set(PromoGroups.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findPaymentMethods(): List<PaymentMethodEntity> =
        tx.dsl().selectFrom(PaymentMethods.TABLE)
            .where(PaymentMethods.DELETED_AT.isNull)
            .orderBy(PaymentMethods.CODE.asc())
            .fetch(::mapPaymentMethod)

    override fun findPaymentMethodByCode(code: String): PaymentMethodEntity? =
        tx.dsl().selectFrom(PaymentMethods.TABLE)
            .where(DSL.upper(PaymentMethods.CODE).eq(code.trim().uppercase()).and(PaymentMethods.DELETED_AT.isNull))
            .fetchOne(::mapPaymentMethod)

    override fun createPaymentMethod(entity: PaymentMethodEntity, actorId: UUID): PaymentMethodEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(PaymentMethods.TABLE)
            .set(PaymentMethods.ID, entity.id)
            .set(PaymentMethods.CODE, entity.code)
            .set(PaymentMethods.NAME, entity.name)
            .set(PaymentMethods.METHOD_TYPE, entity.methodType.name)
            .set(PaymentMethods.COA_ID, entity.coaId)
            .set(PaymentMethods.REQUIRES_CLEARING, entity.requiresClearing)
            .set(PaymentMethods.IS_ACTIVE, entity.isActive)
            .set(PaymentMethods.VERSION, entity.version)
            .set(PaymentMethods.CREATED_AT, now)
            .set(PaymentMethods.UPDATED_AT, now)
            .set(PaymentMethods.CREATED_BY, actorId)
            .set(PaymentMethods.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    override fun findChartOfAccounts(query: String?, accountType: String?): List<ChartOfAccountEntity> {
        var cond: Condition = ChartOfAccounts.DELETED_AT.isNull
        if (!accountType.isNullOrBlank()) {
            cond = cond.and(ChartOfAccounts.ACCOUNT_TYPE.eq(accountType.trim().uppercase()))
        }
        if (!query.isNullOrBlank()) {
            val pat = "%${query.trim()}%"
            cond = cond.and(ChartOfAccounts.CODE.likeIgnoreCase(pat).or(ChartOfAccounts.NAME.likeIgnoreCase(pat)))
        }
        return tx.dsl().selectFrom(ChartOfAccounts.TABLE)
            .where(cond)
            .orderBy(ChartOfAccounts.CODE.asc())
            .fetch(::mapCoa)
    }

    override fun findCoaById(id: UUID): ChartOfAccountEntity? =
        tx.dsl().selectFrom(ChartOfAccounts.TABLE)
            .where(ChartOfAccounts.ID.eq(id).and(ChartOfAccounts.DELETED_AT.isNull))
            .fetchOne(::mapCoa)

    override fun findCoaByCode(code: String): ChartOfAccountEntity? =
        tx.dsl().selectFrom(ChartOfAccounts.TABLE)
            .where(DSL.upper(ChartOfAccounts.CODE).eq(code.trim().uppercase()).and(ChartOfAccounts.DELETED_AT.isNull))
            .fetchOne(::mapCoa)

    override fun createCoa(entity: ChartOfAccountEntity, actorId: UUID): ChartOfAccountEntity {
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        tx.dsl().insertInto(ChartOfAccounts.TABLE)
            .set(ChartOfAccounts.ID, entity.id)
            .set(ChartOfAccounts.CODE, entity.code)
            .set(ChartOfAccounts.NAME, entity.name)
            .set(ChartOfAccounts.ACCOUNT_TYPE, entity.accountType.name)
            .set(ChartOfAccounts.NORMAL_BALANCE, entity.normalBalance.name)
            .set(ChartOfAccounts.PARENT_ID, entity.parentId)
            .set(ChartOfAccounts.IS_POSTABLE, entity.isPostable)
            .set(ChartOfAccounts.IS_ACTIVE, entity.isActive)
            .set(ChartOfAccounts.VERSION, entity.version)
            .set(ChartOfAccounts.CREATED_AT, now)
            .set(ChartOfAccounts.UPDATED_AT, now)
            .set(ChartOfAccounts.CREATED_BY, actorId)
            .set(ChartOfAccounts.UPDATED_BY, actorId)
            .execute()
        return entity
    }

    private fun mapCustomerGroup(r: Record) = CustomerGroupEntity(
        id = r.get(CustomerGroups.ID)!!,
        code = r.get(CustomerGroups.CODE)!!,
        name = r.get(CustomerGroups.NAME)!!,
        defaultDiscountPercent = r.get(CustomerGroups.DEFAULT_DISCOUNT_PERCENT)!!,
        isActive = r.get(CustomerGroups.IS_ACTIVE) ?: true,
        version = r.get(CustomerGroups.VERSION) ?: 0L,
    )

    private fun mapCustomer(r: Record) = CustomerEntity(
        id = r.get(Customers.ID)!!,
        code = r.get(Customers.CODE)!!,
        name = r.get(Customers.NAME)!!,
        customerGroupId = r.get(Customers.CUSTOMER_GROUP_ID)!!,
        branchId = r.get(Customers.BRANCH_ID)!!,
        salesmanId = r.get(Customers.SALESMAN_ID),
        address = r.get(Customers.ADDRESS),
        city = r.get(Customers.CITY),
        phone = r.get(Customers.PHONE),
        email = r.get(Customers.EMAIL),
        npwp = r.get(Customers.NPWP),
        isPkp = r.get(Customers.IS_PKP) ?: false,
        creditLimit = r.get(Customers.CREDIT_LIMIT)!!,
        creditDays = r.get(Customers.CREDIT_DAYS) ?: 0,
        isCreditBlocked = r.get(Customers.IS_CREDIT_BLOCKED) ?: false,
        isActive = r.get(Customers.IS_ACTIVE) ?: true,
        version = r.get(Customers.VERSION) ?: 0L,
    )

    private fun mapSupplier(r: Record) = SupplierEntity(
        id = r.get(Suppliers.ID)!!,
        code = r.get(Suppliers.CODE)!!,
        name = r.get(Suppliers.NAME)!!,
        address = r.get(Suppliers.ADDRESS),
        city = r.get(Suppliers.CITY),
        phone = r.get(Suppliers.PHONE),
        email = r.get(Suppliers.EMAIL),
        npwp = r.get(Suppliers.NPWP),
        isPkp = r.get(Suppliers.IS_PKP) ?: false,
        paymentTermDays = r.get(Suppliers.PAYMENT_TERM_DAYS) ?: 30,
        bankName = r.get(Suppliers.BANK_NAME),
        bankAccountNo = r.get(Suppliers.BANK_ACCOUNT_NO),
        isActive = r.get(Suppliers.IS_ACTIVE) ?: true,
        version = r.get(Suppliers.VERSION) ?: 0L,
    )

    private fun mapWarehouse(r: Record) = WarehouseEntity(
        id = r.get(Warehouses.ID)!!,
        branchId = r.get(Warehouses.BRANCH_ID)!!,
        code = r.get(Warehouses.CODE)!!,
        name = r.get(Warehouses.NAME)!!,
        warehouseType = WarehouseType.valueOf(r.get(Warehouses.WAREHOUSE_TYPE)!!),
        address = r.get(Warehouses.ADDRESS),
        isActive = r.get(Warehouses.IS_ACTIVE) ?: true,
        version = r.get(Warehouses.VERSION) ?: 0L,
    )

    private fun mapDivision(r: Record) = DivisionEntity(
        id = r.get(Divisions.ID)!!,
        code = r.get(Divisions.CODE)!!,
        name = r.get(Divisions.NAME)!!,
        isActive = r.get(Divisions.IS_ACTIVE) ?: true,
        version = r.get(Divisions.VERSION) ?: 0L,
    )

    private fun mapDepartment(r: Record) = DepartmentEntity(
        id = r.get(Departments.ID)!!,
        branchId = r.get(Departments.BRANCH_ID)!!,
        divisionId = r.get(Departments.DIVISION_ID),
        code = r.get(Departments.CODE)!!,
        name = r.get(Departments.NAME)!!,
        isActive = r.get(Departments.IS_ACTIVE) ?: true,
        version = r.get(Departments.VERSION) ?: 0L,
    )

    private fun mapSalesman(r: Record) = SalesmanEntity(
        id = r.get(Salesmen.ID)!!,
        code = r.get(Salesmen.CODE)!!,
        name = r.get(Salesmen.NAME)!!,
        branchId = r.get(Salesmen.BRANCH_ID)!!,
        divisionId = r.get(Salesmen.DIVISION_ID),
        userId = r.get(Salesmen.USER_ID),
        phone = r.get(Salesmen.PHONE),
        salesType = r.get(Salesmen.SALES_TYPE)!!,
        isActive = r.get(Salesmen.IS_ACTIVE) ?: true,
        version = r.get(Salesmen.VERSION) ?: 0L,
    )

    private fun mapPromoGroup(r: Record) = PromoGroupEntity(
        id = r.get(PromoGroups.ID)!!,
        code = r.get(PromoGroups.CODE)!!,
        name = r.get(PromoGroups.NAME)!!,
        promoType = PromoType.valueOf(r.get(PromoGroups.PROMO_TYPE)!!),
        discountValue = r.get(PromoGroups.DISCOUNT_VALUE)!!,
        effectiveFrom = r.get(PromoGroups.EFFECTIVE_FROM)!!,
        effectiveTo = r.get(PromoGroups.EFFECTIVE_TO),
        isActive = r.get(PromoGroups.IS_ACTIVE) ?: true,
        version = r.get(PromoGroups.VERSION) ?: 0L,
    )

    private fun mapPaymentMethod(r: Record) = PaymentMethodEntity(
        id = r.get(PaymentMethods.ID)!!,
        code = r.get(PaymentMethods.CODE)!!,
        name = r.get(PaymentMethods.NAME)!!,
        methodType = PaymentMethodType.valueOf(r.get(PaymentMethods.METHOD_TYPE)!!),
        coaId = r.get(PaymentMethods.COA_ID),
        requiresClearing = r.get(PaymentMethods.REQUIRES_CLEARING) ?: false,
        isActive = r.get(PaymentMethods.IS_ACTIVE) ?: true,
        version = r.get(PaymentMethods.VERSION) ?: 0L,
    )

    private fun mapCoa(r: Record) = ChartOfAccountEntity(
        id = r.get(ChartOfAccounts.ID)!!,
        code = r.get(ChartOfAccounts.CODE)!!,
        name = r.get(ChartOfAccounts.NAME)!!,
        accountType = AccountType.valueOf(r.get(ChartOfAccounts.ACCOUNT_TYPE)!!),
        normalBalance = NormalBalance.valueOf(r.get(ChartOfAccounts.NORMAL_BALANCE)!!),
        parentId = r.get(ChartOfAccounts.PARENT_ID),
        isPostable = r.get(ChartOfAccounts.IS_POSTABLE) ?: true,
        isActive = r.get(ChartOfAccounts.IS_ACTIVE) ?: true,
        version = r.get(ChartOfAccounts.VERSION) ?: 0L,
    )
}
