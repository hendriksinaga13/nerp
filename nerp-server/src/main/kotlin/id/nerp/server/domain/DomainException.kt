package id.nerp.server.domain

import id.nerp.shared.api.ErrorCode
import id.nerp.shared.api.FieldError

open class DomainException(
    val errorCode: ErrorCode,
    val httpStatus: Int,
    override val message: String,
    val details: List<FieldError> = emptyList(),
) : RuntimeException(message)

class ValidationException(
    message: String,
    details: List<FieldError> = emptyList(),
) : DomainException(ErrorCode.VALIDATION_ERROR, 400, message, details)

class AuthenticationException(
    errorCode: ErrorCode = ErrorCode.AUTH_INVALID_CREDENTIALS,
    message: String,
) : DomainException(errorCode, 401, message)

class ForbiddenException(
    errorCode: ErrorCode = ErrorCode.AUTH_FORBIDDEN,
    message: String = "Anda tidak memiliki izin untuk melakukan tindakan ini.",
) : DomainException(errorCode, 403, message)

class BranchAccessDeniedException(
    message: String = "Anda tidak memiliki akses ke cabang yang diminta.",
) : DomainException(ErrorCode.BRANCH_ACCESS_DENIED, 403, message)

class NotFoundException(
    message: String,
) : DomainException(ErrorCode.RESOURCE_NOT_FOUND, 404, message)

class ConflictException(
    errorCode: ErrorCode = ErrorCode.RESOURCE_CONFLICT,
    message: String,
) : DomainException(errorCode, 409, message)
