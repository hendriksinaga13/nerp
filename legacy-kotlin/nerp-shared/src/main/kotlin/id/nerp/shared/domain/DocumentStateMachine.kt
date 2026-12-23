package id.nerp.shared.domain

import kotlinx.serialization.Serializable

/**
 * Status siklus hidup dokumen transaksi NERP.
 * Seluruh transisi status wajib melalui [DocumentStateMachine] agar tidak ada lompatan ilegal.
 */
@Serializable
enum class DocumentStatus {
    DRAFT,
    PENDING_APPROVAL,
    APPROVED,
    REJECTED,
    PARTIAL,
    POSTED,
    REVERSED,
    CANCELLED,
}

object DocumentStateMachine {
    private val allowedTransitions: Map<DocumentStatus, Set<DocumentStatus>> = mapOf(
        DocumentStatus.DRAFT to setOf(
            DocumentStatus.PENDING_APPROVAL,
            DocumentStatus.APPROVED,
            DocumentStatus.CANCELLED,
        ),
        DocumentStatus.PENDING_APPROVAL to setOf(
            DocumentStatus.APPROVED,
            DocumentStatus.REJECTED,
            DocumentStatus.CANCELLED,
        ),
        DocumentStatus.REJECTED to setOf(
            DocumentStatus.DRAFT,
            DocumentStatus.CANCELLED,
        ),
        DocumentStatus.APPROVED to setOf(
            DocumentStatus.PARTIAL,
            DocumentStatus.POSTED,
            DocumentStatus.CANCELLED,
        ),
        DocumentStatus.PARTIAL to setOf(
            DocumentStatus.POSTED,
        ),
        DocumentStatus.POSTED to setOf(
            DocumentStatus.REVERSED,
        ),
        DocumentStatus.REVERSED to emptySet(),
        DocumentStatus.CANCELLED to emptySet(),
    )

    fun canTransition(from: DocumentStatus, to: DocumentStatus): Boolean =
        allowedTransitions[from]?.contains(to) == true

    fun requireTransition(from: DocumentStatus, to: DocumentStatus) {
        require(canTransition(from, to)) {
            "Transisi status dokumen ilegal: $from -> $to"
        }
    }

    fun isImmutable(status: DocumentStatus): Boolean =
        status == DocumentStatus.POSTED || status == DocumentStatus.REVERSED || status == DocumentStatus.CANCELLED
}
