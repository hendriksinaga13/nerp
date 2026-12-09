package id.nerp.server.presentation

import id.nerp.server.application.InventoryService
import id.nerp.server.application.PurchasingService
import id.nerp.server.application.ReceivablePayableService
import id.nerp.server.application.SalesService
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.RequestContext
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreatePurchaseRequisitionRequest
import id.nerp.shared.dto.CreatePurchaseReturnRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSalesReturnRequest
import id.nerp.shared.dto.CreateStockAdjustmentRequest
import id.nerp.shared.dto.CreateStockTransferRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.GiroStatus
import io.ktor.http.HttpStatusCode
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.request.header
import io.ktor.server.request.receive
import io.ktor.server.response.respond
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.route
import java.time.LocalDate

fun Route.operationalRoutes(
    inventoryService: InventoryService,
    purchasingService: PurchasingService,
    salesService: SalesService,
    rpService: ReceivablePayableService,
) {
    // =========================================================================
    // Module 04: Inventory & Warehouse
    // =========================================================================
    route("/inventory") {
        get("/batches") {
            val p = call.requireOpPerm(Permission.INVENTORY_STOCK_VIEW)
            val data = inventoryService.listStockBatches(
                p,
                call.request.queryParameters["warehouseId"],
                call.request.queryParameters["productId"],
            )
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        get("/stock-card") {
            val p = call.requireOpPerm(Permission.INVENTORY_STOCK_VIEW)
            val whId = call.request.queryParameters["warehouseId"] ?: ""
            val prodId = call.request.queryParameters["productId"] ?: ""
            val page = call.request.queryParameters["page"]?.toIntOrNull() ?: 1
            val size = call.request.queryParameters["size"]?.toIntOrNull() ?: 50
            val res = inventoryService.getStockCard(p, whId, prodId, page, size)
            call.respond(
                ApiResponse.ok(
                    res.items,
                    ResponseMeta(res.page, res.pageSize, res.totalItems, res.totalPages, res.sort, call.callId),
                ),
            )
        }
        get("/valuation") {
            val p = call.requireOpPerm(Permission.INVENTORY_STOCK_VIEW)
            val summary = inventoryService.getValuationSummary(p, call.request.queryParameters["warehouseId"])
            call.respond(ApiResponse.ok(summary, ResponseMeta(requestId = call.callId)))
        }
        post("/transfers") {
            val p = call.requireOpPerm(Permission.INVENTORY_MUTATION_POST)
            val created = inventoryService.createStockTransfer(call.receive<CreateStockTransferRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/adjustments") {
            val p = call.requireOpPerm(Permission.INVENTORY_MUTATION_POST)
            val created = inventoryService.createStockAdjustment(call.receive<CreateStockAdjustmentRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 03: Procurement & Purchasing
    // =========================================================================
    route("/purchasing") {
        post("/requisitions") {
            val p = call.requireOpPerm(Permission.PURCHASING_ORDER_CREATE)
            val created = purchasingService.createRequisition(call.receive<CreatePurchaseRequisitionRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/requisitions/{id}/approve") {
            val p = call.requireOpPerm(Permission.PURCHASING_ORDER_APPROVE)
            val approved = purchasingService.approveRequisition(call.parameters["id"] ?: "", call.opCtx(p))
            call.respond(ApiResponse.ok(approved, ResponseMeta(requestId = call.callId)))
        }
        get("/orders") {
            val p = call.requireOpPerm(Permission.PURCHASING_ORDER_VIEW)
            call.respond(ApiResponse.ok(purchasingService.listPurchaseOrders(p), ResponseMeta(requestId = call.callId)))
        }
        post("/orders") {
            val p = call.requireOpPerm(Permission.PURCHASING_ORDER_CREATE)
            val created = purchasingService.createPurchaseOrder(call.receive<CreatePurchaseOrderRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/orders/{id}/approve") {
            val p = call.requireOpPerm(Permission.PURCHASING_ORDER_APPROVE)
            val approved = purchasingService.approvePurchaseOrder(call.parameters["id"] ?: "", call.opCtx(p))
            call.respond(ApiResponse.ok(approved, ResponseMeta(requestId = call.callId)))
        }
        post("/goods-receipts") {
            val p = call.requireOpPerm(Permission.INVENTORY_MUTATION_POST)
            val created = purchasingService.createGoodsReceipt(call.receive<CreateGoodsReceiptRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/invoices") {
            val p = call.requireOpPerm(Permission.PURCHASING_INVOICE_POST)
            val created = purchasingService.createPurchaseInvoice(call.receive<CreatePurchaseInvoiceRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/returns") {
            val p = call.requireOpPerm(Permission.PURCHASING_INVOICE_POST)
            val created = purchasingService.createPurchaseReturn(call.receive<CreatePurchaseReturnRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 05: Sales Management & Delivery
    // =========================================================================
    route("/sales") {
        get("/orders") {
            val p = call.requireOpPerm(Permission.SALES_ORDER_VIEW)
            call.respond(ApiResponse.ok(salesService.listSalesOrders(p), ResponseMeta(requestId = call.callId)))
        }
        post("/orders") {
            val p = call.requireOpPerm(Permission.SALES_ORDER_CREATE)
            val created = salesService.createSalesOrder(call.receive<CreateSalesOrderRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/orders/{id}/approve") {
            val p = call.requireOpPerm(Permission.SALES_ORDER_APPROVE)
            val approved = salesService.approveSalesOrder(call.parameters["id"] ?: "", call.opCtx(p))
            call.respond(ApiResponse.ok(approved, ResponseMeta(requestId = call.callId)))
        }
        post("/deliveries") {
            val p = call.requireOpPerm(Permission.INVENTORY_MUTATION_POST)
            val created = salesService.createDeliveryOrder(call.receive<CreateDeliveryOrderRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/invoices") {
            val p = call.requireOpPerm(Permission.SALES_INVOICE_POST)
            val created = salesService.createSalesInvoice(call.receive<CreateSalesInvoiceRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/returns") {
            val p = call.requireOpPerm(Permission.SALES_INVOICE_CANCEL)
            val created = salesService.createSalesReturn(call.receive<CreateSalesReturnRequest>(), call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 06: Account Receivable (AR) & Giro
    // =========================================================================
    route("/ar") {
        get("/ledgers") {
            val p = call.requireOpPerm(Permission.AR_RECEIVABLE_VIEW)
            val data = rpService.listArLedgers(p, call.request.queryParameters["customerId"])
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        get("/aging") {
            val p = call.requireOpPerm(Permission.AR_RECEIVABLE_VIEW)
            val asOf = call.request.queryParameters["asOfDate"] ?: LocalDate.now().toString()
            call.respond(ApiResponse.ok(rpService.getArAging(p, asOf), ResponseMeta(requestId = call.callId)))
        }
        post("/payments") {
            val p = call.requireOpPerm(Permission.AR_PAYMENT_POST)
            val idemKey = call.request.header("Idempotency-Key")
            val created = rpService.createCustomerPayment(call.receive<CreateCustomerPaymentRequest>(), idemKey, call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/giros/{id}/clear") {
            val p = call.requireOpPerm(Permission.AR_PAYMENT_POST)
            val res = rpService.updateGiroStatus(call.parameters["id"] ?: "", GiroStatus.CLEARED, null, call.opCtx(p))
            call.respond(ApiResponse.ok(res, ResponseMeta(requestId = call.callId)))
        }
        post("/giros/{id}/bounce") {
            val p = call.requireOpPerm(Permission.AR_PAYMENT_POST)
            val reason = call.request.queryParameters["reason"]
            val res = rpService.updateGiroStatus(call.parameters["id"] ?: "", GiroStatus.BOUNCED, reason, call.opCtx(p))
            call.respond(ApiResponse.ok(res, ResponseMeta(requestId = call.callId)))
        }
    }

    // =========================================================================
    // Module 07: Account Payable (AP)
    // =========================================================================
    route("/ap") {
        get("/ledgers") {
            val p = call.requireOpPerm(Permission.AP_PAYABLE_VIEW)
            val data = rpService.listApLedgers(p, call.request.queryParameters["supplierId"])
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        get("/aging") {
            val p = call.requireOpPerm(Permission.AP_PAYABLE_VIEW)
            val asOf = call.request.queryParameters["asOfDate"] ?: LocalDate.now().toString()
            call.respond(ApiResponse.ok(rpService.getApAging(p, asOf), ResponseMeta(requestId = call.callId)))
        }
        post("/payments") {
            val p = call.requireOpPerm(Permission.AP_PAYMENT_POST)
            val idemKey = call.request.header("Idempotency-Key")
            val created = rpService.createSupplierPayment(call.receive<CreateSupplierPaymentRequest>(), idemKey, call.opCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
    }
}

private fun ApplicationCall.requireOpPerm(permission: Permission): AuthPrincipal {
    val p = principal<NerpJwtPrincipal>()?.principal
        ?: throw ForbiddenException(message = "Konteks autentikasi tidak ditemukan.")
    if (!p.hasPermission(permission.code)) {
        throw ForbiddenException(message = "Izin '${permission.code}' diperlukan untuk tindakan ini.")
    }
    return p
}

private fun ApplicationCall.opCtx(principal: AuthPrincipal): RequestContext = RequestContext(
    principal = principal,
    ipAddress = request.origin.remoteAddress,
    requestId = callId ?: "unknown",
)
