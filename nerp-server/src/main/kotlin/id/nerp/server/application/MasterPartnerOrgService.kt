package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.ChartOfAccountEntity
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.CustomerEntity
import id.nerp.server.domain.CustomerGroupEntity
import id.nerp.server.domain.DepartmentEntity
import id.nerp.server.domain.DistributionRouteEntity
import id.nerp.server.domain.DivisionEntity
import id.nerp.server.domain.MasterPartnerOrgRepository
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.PaymentMethodEntity
import id.nerp.server.domain.PromoGroupEntity
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.SalesmanEntity
import id.nerp.server.domain.SupplierEntity
import id.nerp.server.domain.TransactionManager
import id.nerp.server.domain.ValidationException
import id.nerp.server.domain.WarehouseEntity
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.ChartOfAccountDto
import id.nerp.shared.dto.CreateChartOfAccountRequest
import id.nerp.shared.dto.CreateCustomerGroupRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDepartmentRequest
import id.nerp.shared.dto.CreateDistributionRouteRequest
import id.nerp.shared.dto.CreateDivisionRequest
import id.nerp.shared.dto.CreatePaymentMethodRequest
import id.nerp.shared.dto.CreatePromoGroupRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerGroupDto
import id.nerp.shared.dto.DepartmentDto
import id.nerp.shared.dto.DistributionRouteDto
import id.nerp.shared.dto.DivisionDto
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.PromoGroupDto
import id.nerp.shared.dto.SalesmanDto
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.WarehouseDto
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

class MasterPartnerOrgService(
    private val tx: TransactionManager,
    private val repo: MasterPartnerOrgRepository,
    private val branchRepo: BranchRepository,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }

    // --- Customer Groups ---
    fun listCustomerGroups(): List<CustomerGroupDto> = repo.findCustomerGroups().map(::toCustomerGroupDto)

    fun createCustomerGroup(req: CreateCustomerGroupRequest, ctx: RequestContext): CustomerGroupDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama kelompok pelanggan minimal 2 karakter.")
        val disc = parseNonNegativeDecimal(req.defaultDiscountPercent, "defaultDiscountPercent")
        if (disc > BigDecimal("100")) throw ValidationException("Diskon default tidak boleh melebihi 100%.")
        if (repo.findCustomerGroupByCode(code) != null) throw ConflictException(message = "Kode kelompok pelanggan '$code' sudah ada.")

        return tx.inTransaction {
            val saved = repo.createCustomerGroup(
                CustomerGroupEntity(UUID.randomUUID(), code, name, disc, true, 0L),
                principal.userId,
            )
            val dto = toCustomerGroupDto(saved)
            appendAudit(ctx, "MASTER_CUSTOMER_GROUP", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Customers (Branch-Scoped) ---
    fun listCustomers(principal: AuthPrincipal, q: String?, page: Int, size: Int, sort: String): PageResult<CustomerDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        val res = repo.findCustomers(allowed, q, page.coerceAtLeast(1), size.coerceIn(1, 200), sort)
        return PageResult(res.items.map(::toCustomerDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createCustomer(req: CreateCustomerRequest, ctx: RequestContext): CustomerDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama pelanggan minimal 2 karakter.")
        if (req.creditLimit.isNegative || req.creditDays < 0) {
            throw ValidationException("Limit kredit dan tempo hari kredit tidak boleh negatif.")
        }

        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException("Tidak berhak membuat pelanggan di cabang tersebut.")
        if (branchRepo.findById(branchId) == null) throw NotFoundException("Cabang tidak ditemukan.")

        val groupId = parseUuid(req.customerGroupId, "customerGroupId")
        if (repo.findCustomerGroupById(groupId) == null) throw NotFoundException("Kelompok pelanggan tidak ditemukan.")
        val salesmanId = req.salesmanId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "salesmanId") }

        if (repo.findCustomerByCode(code) != null) throw ConflictException(message = "Kode pelanggan '$code' sudah terdaftar.")

        return tx.inTransaction {
            val saved = repo.createCustomer(
                CustomerEntity(
                    id = UUID.randomUUID(),
                    code = code,
                    name = name,
                    customerGroupId = groupId,
                    branchId = branchId,
                    salesmanId = salesmanId,
                    address = req.address?.trim(),
                    city = req.city?.trim(),
                    phone = req.phone?.trim(),
                    email = req.email?.trim(),
                    npwp = req.npwp?.trim(),
                    isPkp = req.isPkp,
                    creditLimit = req.creditLimit.normalized,
                    creditDays = req.creditDays,
                    isCreditBlocked = false,
                    isActive = true,
                    version = 0L,
                ),
                principal.userId,
            )
            val dto = toCustomerDto(saved)
            appendAudit(ctx, "MASTER_CUSTOMER", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Suppliers ---
    fun listSuppliers(q: String?, page: Int, size: Int, sort: String): PageResult<SupplierDto> {
        val res = repo.findSuppliers(q, page.coerceAtLeast(1), size.coerceIn(1, 200), sort)
        return PageResult(res.items.map(::toSupplierDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createSupplier(req: CreateSupplierRequest, ctx: RequestContext): SupplierDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama supplier minimal 2 karakter.")
        if (req.paymentTermDays < 0) throw ValidationException("Termin pembayaran tidak boleh negatif.")
        if (repo.findSupplierByCode(code) != null) throw ConflictException(message = "Kode supplier '$code' sudah terdaftar.")

        return tx.inTransaction {
            val saved = repo.createSupplier(
                SupplierEntity(
                    id = UUID.randomUUID(),
                    code = code,
                    name = name,
                    address = req.address?.trim(),
                    city = req.city?.trim(),
                    phone = req.phone?.trim(),
                    email = req.email?.trim(),
                    npwp = req.npwp?.trim(),
                    isPkp = req.isPkp,
                    paymentTermDays = req.paymentTermDays,
                    bankName = req.bankName?.trim(),
                    bankAccountNo = req.bankAccountNo?.trim(),
                    isActive = true,
                    version = 0L,
                ),
                principal.userId,
            )
            val dto = toSupplierDto(saved)
            appendAudit(ctx, "MASTER_SUPPLIER", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Warehouses (Branch-Scoped) ---
    fun listWarehouses(principal: AuthPrincipal, q: String?, page: Int, size: Int): PageResult<WarehouseDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        val res = repo.findWarehouses(allowed, q, page.coerceAtLeast(1), size.coerceIn(1, 200))
        return PageResult(res.items.map(::toWarehouseDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createWarehouse(req: CreateWarehouseRequest, ctx: RequestContext): WarehouseDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException("Tidak berhak membuat gudang di cabang tersebut.")
        if (branchRepo.findById(branchId) == null) throw NotFoundException("Cabang tidak ditemukan.")

        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama gudang minimal 2 karakter.")
        if (repo.findWarehouseByBranchAndCode(branchId, code) != null) {
            throw ConflictException(message = "Kode gudang '$code' sudah ada pada cabang ini.")
        }

        return tx.inTransaction {
            val saved = repo.createWarehouse(
                WarehouseEntity(UUID.randomUUID(), branchId, code, name, req.warehouseType, req.address?.trim(), true, 0L),
                principal.userId,
            )
            val dto = toWarehouseDto(saved)
            appendAudit(ctx, "MASTER_WAREHOUSE", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Divisions & Departments ---
    fun listDivisions(): List<DivisionDto> = repo.findDivisions().map(::toDivisionDto)

    fun createDivision(req: CreateDivisionRequest, ctx: RequestContext): DivisionDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama divisi minimal 2 karakter.")
        if (repo.findDivisionByCode(code) != null) throw ConflictException(message = "Kode divisi '$code' sudah terdaftar.")

        return tx.inTransaction {
            val saved = repo.createDivision(DivisionEntity(UUID.randomUUID(), code, name, true, 0L), principal.userId)
            val dto = toDivisionDto(saved)
            appendAudit(ctx, "MASTER_DIVISION", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    fun listDepartments(principal: AuthPrincipal): List<DepartmentDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        return repo.findDepartments(allowed).map(::toDepartmentDto)
    }

    fun createDepartment(req: CreateDepartmentRequest, ctx: RequestContext): DepartmentDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (branchRepo.findById(branchId) == null) throw NotFoundException("Cabang tidak ditemukan.")

        val divisionId = req.divisionId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "divisionId") }
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama departemen minimal 2 karakter.")
        if (repo.findDepartmentByBranchAndCode(branchId, code) != null) {
            throw ConflictException(message = "Kode departemen '$code' sudah terdaftar pada cabang ini.")
        }

        return tx.inTransaction {
            val saved = repo.createDepartment(
                DepartmentEntity(UUID.randomUUID(), branchId, divisionId, code, name, true, 0L),
                principal.userId,
            )
            val dto = toDepartmentDto(saved)
            appendAudit(ctx, "MASTER_DEPARTMENT", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Salesmen & Distribution Routes ---
    fun listSalesmen(principal: AuthPrincipal, q: String?, page: Int, size: Int): PageResult<SalesmanDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        val res = repo.findSalesmen(allowed, q, page.coerceAtLeast(1), size.coerceIn(1, 200))
        return PageResult(res.items.map(::toSalesmanDto), res.page, res.pageSize, res.totalItems, res.sort)
    }

    fun createSalesman(req: CreateSalesmanRequest, ctx: RequestContext): SalesmanDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (branchRepo.findById(branchId) == null) throw NotFoundException("Cabang tidak ditemukan.")

        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        val salesType = req.salesType.trim().uppercase()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama salesman minimal 2 karakter.")
        if (salesType !in setOf("TAKING_ORDER", "CANVAS", "HYBRID")) {
            throw ValidationException("Tipe salesman harus TAKING_ORDER, CANVAS, atau HYBRID.")
        }
        if (repo.findSalesmanByCode(code) != null) throw ConflictException(message = "Kode salesman '$code' sudah ada.")

        return tx.inTransaction {
            val saved = repo.createSalesman(
                SalesmanEntity(
                    id = UUID.randomUUID(),
                    code = code,
                    name = name,
                    branchId = branchId,
                    divisionId = req.divisionId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "divisionId") },
                    userId = req.userId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "userId") },
                    phone = req.phone?.trim(),
                    salesType = salesType,
                    isActive = true,
                    version = 0L,
                ),
                principal.userId,
            )
            val dto = toSalesmanDto(saved)
            appendAudit(ctx, "MASTER_SALESMAN", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    fun listRoutes(principal: AuthPrincipal): List<DistributionRouteDto> {
        val allowed = if (principal.isSuperAdmin) null else principal.branchIds
        return repo.findRoutes(allowed).map(::toRouteDto)
    }

    fun createRoute(req: CreateDistributionRouteRequest, ctx: RequestContext): DistributionRouteDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        val visitDay = req.visitDay.trim().uppercase()
        if (visitDay !in setOf("MONDAY", "TUESDAY", "WEDNESDAY", "THURSDAY", "FRIDAY", "SATURDAY", "SUNDAY")) {
            throw ValidationException("Hari kunjungan rute tidak valid ($visitDay).")
        }
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama rute minimal 2 karakter.")
        if (repo.findRouteByCode(code) != null) throw ConflictException(message = "Kode rute '$code' sudah terdaftar.")

        val custIds = req.customerIds.map { parseUuid(it, "customerIds") }
        return tx.inTransaction {
            val saved = repo.createRoute(
                DistributionRouteEntity(
                    id = UUID.randomUUID(),
                    code = code,
                    name = name,
                    branchId = branchId,
                    salesmanId = req.salesmanId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "salesmanId") },
                    visitDay = visitDay,
                    customerIds = custIds,
                    isActive = true,
                    version = 0L,
                ),
                principal.userId,
            )
            val dto = toRouteDto(saved)
            appendAudit(ctx, "MASTER_ROUTE", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Promo Groups & Payment Methods ---
    fun listPromoGroups(): List<PromoGroupDto> = repo.findPromoGroups().map(::toPromoGroupDto)

    fun createPromoGroup(req: CreatePromoGroupRequest, ctx: RequestContext): PromoGroupDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama promo minimal 2 karakter.")
        val disc = parseNonNegativeDecimal(req.discountValue, "discountValue")
        val from = parseDate(req.effectiveFrom, "effectiveFrom")
        val to = req.effectiveTo?.takeIf { it.isNotBlank() }?.let { parseDate(it, "effectiveTo") }
        if (to != null && to.isBefore(from)) throw ValidationException("Tanggal akhir promo tidak boleh sebelum tanggal mulai.")
        if (repo.findPromoGroupByCode(code) != null) throw ConflictException(message = "Kode promo '$code' sudah ada.")

        return tx.inTransaction {
            val saved = repo.createPromoGroup(
                PromoGroupEntity(UUID.randomUUID(), code, name, req.promoType, disc, from, to, true, 0L),
                principal.userId,
            )
            val dto = toPromoGroupDto(saved)
            appendAudit(ctx, "MASTER_PROMO", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    fun listPaymentMethods(): List<PaymentMethodDto> = repo.findPaymentMethods().map(::toPaymentMethodDto)

    fun createPaymentMethod(req: CreatePaymentMethodRequest, ctx: RequestContext): PaymentMethodDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama metode pembayaran minimal 2 karakter.")
        val coaId = req.coaId?.takeIf { it.isNotBlank() }?.let {
            val cid = parseUuid(it, "coaId")
            val coa = repo.findCoaById(cid) ?: throw NotFoundException("Akun CoA tidak ditemukan.")
            if (!coa.isPostable) throw ValidationException("Akun CoA untuk metode pembayaran harus akun postable (bukan header).")
            cid
        }
        if (repo.findPaymentMethodByCode(code) != null) throw ConflictException(message = "Kode metode bayar '$code' sudah ada.")

        return tx.inTransaction {
            val saved = repo.createPaymentMethod(
                PaymentMethodEntity(UUID.randomUUID(), code, name, req.methodType, coaId, req.requiresClearing, true, 0L),
                principal.userId,
            )
            val dto = toPaymentMethodDto(saved)
            appendAudit(ctx, "MASTER_PAYMENT_METHOD", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
        }
    }

    // --- Chart of Accounts (Hierarchical validation) ---
    fun listChartOfAccounts(q: String?, accountType: String?): List<ChartOfAccountDto> =
        repo.findChartOfAccounts(q, accountType).map(::toCoaDto)

    fun createChartOfAccount(req: CreateChartOfAccountRequest, ctx: RequestContext): ChartOfAccountDto {
        val principal = requireNotNull(ctx.principal)
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2 || name.length < 2) throw ValidationException("Kode dan nama akun CoA minimal 2 karakter.")
        if (repo.findCoaByCode(code) != null) throw ConflictException(message = "Kode akun CoA '$code' sudah terdaftar.")

        val parentId = req.parentId?.takeIf { it.isNotBlank() }?.let {
            val pid = parseUuid(it, "parentId")
            val parent = repo.findCoaById(pid) ?: throw NotFoundException("Akun induk (parent CoA) tidak ditemukan.")
            if (parent.isPostable) {
                throw ValidationException("Akun induk '${parent.code}' adalah akun postable, bukan akun header/grup.")
            }
            if (parent.accountType != req.accountType) {
                throw ValidationException("Tipe akun (${req.accountType}) harus selaras dengan akun induknya (${parent.accountType}).")
            }
            pid
        }

        return tx.inTransaction {
            val saved = repo.createCoa(
                ChartOfAccountEntity(
                    id = UUID.randomUUID(),
                    code = code,
                    name = name,
                    accountType = req.accountType,
                    normalBalance = req.normalBalance,
                    parentId = parentId,
                    isPostable = req.isPostable,
                    isActive = true,
                    version = 0L,
                ),
                principal.userId,
            )
            val dto = toCoaDto(saved)
            appendAudit(ctx, "MASTER_COA", "CREATE", saved.id.toString(), null, json.encodeToString(dto))
            dto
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

    private fun toCustomerGroupDto(e: CustomerGroupEntity) = CustomerGroupDto(
        e.id.toString(), e.code, e.name, e.defaultDiscountPercent.toPlainString(), e.isActive, e.version,
    )

    private fun toCustomerDto(e: CustomerEntity) = CustomerDto(
        id = e.id.toString(),
        code = e.code,
        name = e.name,
        customerGroupId = e.customerGroupId.toString(),
        branchId = e.branchId.toString(),
        salesmanId = e.salesmanId?.toString(),
        address = e.address,
        city = e.city,
        phone = e.phone,
        email = e.email,
        npwp = e.npwp,
        isPkp = e.isPkp,
        creditLimit = Money.of(e.creditLimit),
        creditDays = e.creditDays,
        isCreditBlocked = e.isCreditBlocked,
        isActive = e.isActive,
        version = e.version,
    )

    private fun toSupplierDto(e: SupplierEntity) = SupplierDto(
        e.id.toString(), e.code, e.name, e.address, e.city, e.phone, e.email, e.npwp,
        e.isPkp, e.paymentTermDays, e.bankName, e.bankAccountNo, e.isActive, e.version,
    )

    private fun toWarehouseDto(e: WarehouseEntity) = WarehouseDto(
        e.id.toString(), e.branchId.toString(), e.code, e.name, e.warehouseType, e.address, e.isActive, e.version,
    )

    private fun toDivisionDto(e: DivisionEntity) = DivisionDto(e.id.toString(), e.code, e.name, e.isActive, e.version)
    private fun toDepartmentDto(e: DepartmentEntity) = DepartmentDto(
        e.id.toString(), e.branchId.toString(), e.divisionId?.toString(), e.code, e.name, e.isActive, e.version,
    )

    private fun toSalesmanDto(e: SalesmanEntity) = SalesmanDto(
        e.id.toString(), e.code, e.name, e.branchId.toString(), e.divisionId?.toString(), e.userId?.toString(),
        e.phone, e.salesType, e.isActive, e.version,
    )

    private fun toRouteDto(e: DistributionRouteEntity) = DistributionRouteDto(
        e.id.toString(), e.code, e.name, e.branchId.toString(), e.salesmanId?.toString(),
        e.visitDay, e.customerIds.map(UUID::toString), e.isActive, e.version,
    )

    private fun toPromoGroupDto(e: PromoGroupEntity) = PromoGroupDto(
        e.id.toString(), e.code, e.name, e.promoType, e.discountValue.toPlainString(),
        e.effectiveFrom.toString(), e.effectiveTo?.toString(), e.isActive, e.version,
    )

    private fun toPaymentMethodDto(e: PaymentMethodEntity) = PaymentMethodDto(
        e.id.toString(), e.code, e.name, e.methodType, e.coaId?.toString(), e.requiresClearing, e.isActive, e.version,
    )

    private fun toCoaDto(e: ChartOfAccountEntity) = ChartOfAccountDto(
        e.id.toString(), e.code, e.name, e.accountType, e.normalBalance, e.parentId?.toString(),
        e.isPostable, e.isActive, e.version,
    )
}
