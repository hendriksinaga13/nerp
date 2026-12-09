package id.nerp.server.presentation

import id.nerp.server.application.MasterCatalogService
import id.nerp.server.application.MasterPartnerOrgService
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.PageResult
import id.nerp.server.domain.RequestContext
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.CreateBrandRequest
import id.nerp.shared.dto.CreateCategoryRequest
import id.nerp.shared.dto.CreateChartOfAccountRequest
import id.nerp.shared.dto.CreateCustomerGroupRequest
import id.nerp.shared.dto.CreateCustomerRequest
import id.nerp.shared.dto.CreateDepartmentRequest
import id.nerp.shared.dto.CreateDistributionRouteRequest
import id.nerp.shared.dto.CreateDivisionRequest
import id.nerp.shared.dto.CreatePaymentMethodRequest
import id.nerp.shared.dto.CreateProductPriceRequest
import id.nerp.shared.dto.CreateProductRequest
import id.nerp.shared.dto.CreatePromoGroupRequest
import id.nerp.shared.dto.CreateSalesmanRequest
import id.nerp.shared.dto.CreateSupplierRequest
import id.nerp.shared.dto.CreateUomRequest
import id.nerp.shared.dto.CreateWarehouseRequest
import id.nerp.shared.dto.PriceType
import id.nerp.shared.dto.ResolvePriceRequest
import id.nerp.shared.dto.UpdateProductRequest
import io.ktor.http.HttpStatusCode
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.request.receive
import io.ktor.server.response.respond
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.put
import io.ktor.server.routing.route

fun Route.masterDataRoutes(
    catalogService: MasterCatalogService,
    partnerOrgService: MasterPartnerOrgService,
) {
    route("/master") {
        // --- Categories ---
        get("/categories") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val res = catalogService.listCategories(call.q(), call.page(), call.size())
            call.respondPaged(res)
        }
        post("/categories") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_CREATE)
            val created = catalogService.createCategory(call.receive<CreateCategoryRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Brands ---
        get("/brands") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val res = catalogService.listBrands(call.q(), call.page(), call.size())
            call.respondPaged(res)
        }
        post("/brands") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_CREATE)
            val created = catalogService.createBrand(call.receive<CreateBrandRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- UoMs ---
        get("/uoms") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val res = catalogService.listUoms(call.q(), call.page(), call.size())
            call.respondPaged(res)
        }
        post("/uoms") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_CREATE)
            val created = catalogService.createUom(call.receive<CreateUomRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Products (min. 3 UoMs + Optimistic Locking) ---
        get("/products") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val res = catalogService.listProducts(
                q = call.q(),
                categoryId = call.request.queryParameters["categoryId"],
                brandId = call.request.queryParameters["brandId"],
                page = call.page(),
                size = call.size(),
                sort = call.request.queryParameters["sort"] ?: "sku:asc",
            )
            call.respondPaged(res)
        }
        get("/products/{id}") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val id = call.parameters["id"] ?: ""
            call.respond(ApiResponse.ok(catalogService.getProduct(id), ResponseMeta(requestId = call.callId)))
        }
        post("/products") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_CREATE)
            val created = catalogService.createProduct(call.receive<CreateProductRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        put("/products/{id}") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_EDIT)
            val id = call.parameters["id"] ?: ""
            val updated = catalogService.updateProduct(id, call.receive<UpdateProductRequest>(), call.masterCtx(p))
            call.respond(ApiResponse.ok(updated, ResponseMeta(requestId = call.callId)))
        }

        // --- Tiered Prices & Price Resolution ---
        get("/products/{id}/prices") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val id = call.parameters["id"] ?: ""
            val pt = call.request.queryParameters["priceType"]?.let { PriceType.valueOf(it.uppercase()) }
            call.respond(ApiResponse.ok(catalogService.listProductPrices(id, pt), ResponseMeta(requestId = call.callId)))
        }
        post("/prices") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_EDIT)
            val created = catalogService.createProductPrice(call.receive<CreateProductPriceRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/prices/resolve") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            val resolved = catalogService.resolvePrice(call.receive<ResolvePriceRequest>())
            call.respond(ApiResponse.ok(resolved, ResponseMeta(requestId = call.callId)))
        }

        // --- Customer Groups & Customers ---
        get("/customer-groups") {
            call.requireMasterPerm(Permission.MASTER_CUSTOMER_VIEW)
            call.respond(ApiResponse.ok(partnerOrgService.listCustomerGroups(), ResponseMeta(requestId = call.callId)))
        }
        post("/customer-groups") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_MANAGE)
            val created = partnerOrgService.createCustomerGroup(call.receive<CreateCustomerGroupRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/customers") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_VIEW)
            val res = partnerOrgService.listCustomers(
                principal = p,
                q = call.q(),
                page = call.page(),
                size = call.size(),
                sort = call.request.queryParameters["sort"] ?: "code:asc",
            )
            call.respondPaged(res)
        }
        post("/customers") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_MANAGE)
            val created = partnerOrgService.createCustomer(call.receive<CreateCustomerRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Suppliers ---
        get("/suppliers") {
            call.requireMasterPerm(Permission.MASTER_SUPPLIER_VIEW)
            val res = partnerOrgService.listSuppliers(
                q = call.q(),
                page = call.page(),
                size = call.size(),
                sort = call.request.queryParameters["sort"] ?: "code:asc",
            )
            call.respondPaged(res)
        }
        post("/suppliers") {
            val p = call.requireMasterPerm(Permission.MASTER_SUPPLIER_MANAGE)
            val created = partnerOrgService.createSupplier(call.receive<CreateSupplierRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Warehouses ---
        get("/warehouses") {
            val p = call.requireMasterPerm(Permission.ADMIN_BRANCH_VIEW)
            val res = partnerOrgService.listWarehouses(p, call.q(), call.page(), call.size())
            call.respondPaged(res)
        }
        post("/warehouses") {
            val p = call.requireMasterPerm(Permission.ADMIN_BRANCH_EDIT)
            val created = partnerOrgService.createWarehouse(call.receive<CreateWarehouseRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Divisions & Departments ---
        get("/divisions") {
            call.requireMasterPerm(Permission.ADMIN_BRANCH_VIEW)
            call.respond(ApiResponse.ok(partnerOrgService.listDivisions(), ResponseMeta(requestId = call.callId)))
        }
        post("/divisions") {
            val p = call.requireMasterPerm(Permission.ADMIN_BRANCH_EDIT)
            val created = partnerOrgService.createDivision(call.receive<CreateDivisionRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/departments") {
            val p = call.requireMasterPerm(Permission.ADMIN_BRANCH_VIEW)
            call.respond(ApiResponse.ok(partnerOrgService.listDepartments(p), ResponseMeta(requestId = call.callId)))
        }
        post("/departments") {
            val p = call.requireMasterPerm(Permission.ADMIN_BRANCH_EDIT)
            val created = partnerOrgService.createDepartment(call.receive<CreateDepartmentRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Salesmen & Distribution Routes ---
        get("/salesmen") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_VIEW)
            val res = partnerOrgService.listSalesmen(p, call.q(), call.page(), call.size())
            call.respondPaged(res)
        }
        post("/salesmen") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_MANAGE)
            val created = partnerOrgService.createSalesman(call.receive<CreateSalesmanRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/routes") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_VIEW)
            call.respond(ApiResponse.ok(partnerOrgService.listRoutes(p), ResponseMeta(requestId = call.callId)))
        }
        post("/routes") {
            val p = call.requireMasterPerm(Permission.MASTER_CUSTOMER_MANAGE)
            val created = partnerOrgService.createRoute(call.receive<CreateDistributionRouteRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Promo Groups & Payment Methods ---
        get("/promo-groups") {
            call.requireMasterPerm(Permission.MASTER_PRODUCT_VIEW)
            call.respond(ApiResponse.ok(partnerOrgService.listPromoGroups(), ResponseMeta(requestId = call.callId)))
        }
        post("/promo-groups") {
            val p = call.requireMasterPerm(Permission.MASTER_PRODUCT_EDIT)
            val created = partnerOrgService.createPromoGroup(call.receive<CreatePromoGroupRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/payment-methods") {
            call.requireMasterPerm(Permission.MASTER_COA_VIEW)
            call.respond(ApiResponse.ok(partnerOrgService.listPaymentMethods(), ResponseMeta(requestId = call.callId)))
        }
        post("/payment-methods") {
            val p = call.requireMasterPerm(Permission.MASTER_COA_MANAGE)
            val created = partnerOrgService.createPaymentMethod(call.receive<CreatePaymentMethodRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // --- Chart of Accounts ---
        get("/coa") {
            call.requireMasterPerm(Permission.MASTER_COA_VIEW)
            val type = call.request.queryParameters["accountType"]
            call.respond(ApiResponse.ok(partnerOrgService.listChartOfAccounts(call.q(), type), ResponseMeta(requestId = call.callId)))
        }
        post("/coa") {
            val p = call.requireMasterPerm(Permission.MASTER_COA_MANAGE)
            val created = partnerOrgService.createChartOfAccount(call.receive<CreateChartOfAccountRequest>(), call.masterCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
    }
}

private fun ApplicationCall.requireMasterPerm(permission: Permission): AuthPrincipal {
    val p = principal<NerpJwtPrincipal>()?.principal
        ?: throw ForbiddenException(message = "Konteks autentikasi tidak ditemukan.")
    if (!p.hasPermission(permission.code)) {
        throw ForbiddenException(message = "Izin '${permission.code}' diperlukan untuk tindakan ini.")
    }
    return p
}

private fun ApplicationCall.masterCtx(principal: AuthPrincipal): RequestContext = RequestContext(
    principal = principal,
    ipAddress = request.origin.remoteAddress,
    requestId = callId ?: "unknown",
)

private fun ApplicationCall.q(): String? = request.queryParameters["q"]
private fun ApplicationCall.page(): Int = request.queryParameters["page"]?.toIntOrNull() ?: 1
private fun ApplicationCall.size(): Int = request.queryParameters["size"]?.toIntOrNull() ?: 50

private suspend inline fun <reified T> ApplicationCall.respondPaged(res: PageResult<T>) {
    respond(
        ApiResponse.ok(
            res.items,
            ResponseMeta(
                page = res.page,
                pageSize = res.pageSize,
                totalItems = res.totalItems,
                totalPages = res.totalPages,
                sort = res.sort,
                requestId = callId,
            ),
        ),
    )
}
