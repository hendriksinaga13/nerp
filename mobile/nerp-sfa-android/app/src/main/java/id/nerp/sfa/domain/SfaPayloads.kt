package id.nerp.sfa.domain

import kotlinx.serialization.Serializable

@Serializable
data class VisitCheckInPayload(
    val customerId: String,
    val customerName: String,
    val latitude: Double?,
    val longitude: Double?,
    val isMockLocationDetected: Boolean,
    val notes: String,
    val checkedInAtUtc: String
)

/**
 * New Outlet Opening (NOO) — registered in the field (offline/online) and queued for
 * office verification before credit limit activation.
 */
@Serializable
data class OutletRegistrationPayload(
    val outletName: String,
    val ownerName: String,
    val phoneNumber: String,
    val address: String,
    val channelCategory: String,
    val latitude: Double?,
    val longitude: Double?,
    val isMockLocationDetected: Boolean,
    val notes: String,
    val registeredAtUtc: String
)

@Serializable
data class DraftOrderLinePayload(
    val productId: String,
    val sku: String,
    val productName: String,
    val quantity: String,
    val unitPrice: String,
    val lineTotal: String
)

@Serializable
data class DraftSalesOrderPayload(
    val customerId: String,
    val customerName: String,
    val currencyCode: String = "IDR",
    val lines: List<DraftOrderLinePayload>,
    val totalAmount: String,
    val notes: String
)

@Serializable
data class FieldCollectionPayload(
    val customerId: String,
    val customerName: String,
    val invoiceRef: String,
    val paymentMethod: String,
    val amount: String,
    val notes: String,
    val collectedAtUtc: String
)

@Serializable
data class ProofOfDeliveryPayload(
    val manifestOrDeliveryNo: String,
    val customerName: String,
    val deliveryStatus: String,
    val receiverName: String,
    val notes: String,
    val deliveredAtUtc: String
)
