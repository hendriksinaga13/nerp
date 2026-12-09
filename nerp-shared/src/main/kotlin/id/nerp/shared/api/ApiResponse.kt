package id.nerp.shared.api

import kotlinx.serialization.Serializable

@Serializable
data class ApiResponse<T>(
    val success: Boolean,
    val data: T? = null,
    val meta: ResponseMeta? = null,
    val error: ApiError? = null,
) {
    companion object {
        fun <T> ok(data: T, meta: ResponseMeta? = null): ApiResponse<T> =
            ApiResponse(success = true, data = data, meta = meta, error = null)

        fun fail(
            code: ErrorCode,
            message: String,
            details: List<FieldError> = emptyList(),
            requestId: String? = null,
        ): ApiResponse<Unit> = ApiResponse(
            success = false,
            data = null,
            meta = requestId?.let { ResponseMeta(requestId = it) },
            error = ApiError(code = code.name, message = message, details = details),
        )
    }
}

@Serializable
data class ResponseMeta(
    val page: Int? = null,
    val pageSize: Int? = null,
    val totalItems: Long? = null,
    val totalPages: Int? = null,
    val sort: String? = null,
    val requestId: String? = null,
)

@Serializable
data class ApiError(
    val code: String,
    val message: String,
    val details: List<FieldError> = emptyList(),
)

@Serializable
data class FieldError(
    val field: String,
    val reason: String,
)

@Serializable
enum class ErrorCode {
    VALIDATION_ERROR,
    AUTH_INVALID_CREDENTIALS,
    AUTH_ACCOUNT_LOCKED,
    AUTH_ACCOUNT_INACTIVE,
    AUTH_TOKEN_EXPIRED,
    AUTH_TOKEN_INVALID,
    AUTH_TOKEN_REUSE_DETECTED,
    AUTH_FORBIDDEN,
    BRANCH_ACCESS_DENIED,
    RESOURCE_NOT_FOUND,
    RESOURCE_CONFLICT,
    CONCURRENCY_VERSION_MISMATCH,
    IDEMPOTENCY_CONFLICT,
    WORKFLOW_INVALID_TRANSITION,
    INSUFFICIENT_STOCK,
    THREE_WAY_MATCH_FAILED,
    CREDIT_LIMIT_EXCEEDED,
    CUSTOMER_CREDIT_BLOCKED,
    APPROVAL_REQUIRED,
    JOURNAL_UNBALANCED,
    ACCOUNTING_PERIOD_CLOSED,
    JOURNAL_ALREADY_REVERSED,
    RECONCILIATION_UNBALANCED,
    PAYROLL_ALREADY_POSTED,
    BACKUP_INTEGRITY_FAILED,
    SYNC_CONFLICT_DETECTED,
    SYNC_OPERATION_FORBIDDEN_OFFLINE,
    RATE_LIMIT_EXCEEDED,
    LICENSE_INVALID,
    CLIENT_VERSION_INCOMPATIBLE,
    INTERNAL_SERVER_ERROR,
}
