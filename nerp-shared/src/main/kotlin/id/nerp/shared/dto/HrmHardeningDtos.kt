package id.nerp.shared.dto

import id.nerp.shared.domain.Money
import kotlinx.serialization.Serializable

// =============================================================================
// Module 10 — Human Resource Management (HRM) DTOs
// =============================================================================

@Serializable
enum class EmploymentStatus {
    ACTIVE,
    PROBATION,
    ON_LEAVE,
    RESIGNED,
    TERMINATED,
}

@Serializable
enum class AttendanceStatus {
    PRESENT,
    LATE,
    SICK,
    LEAVE,
    ABSENT,
}

@Serializable
enum class LeaveType {
    ANNUAL,
    SICK,
    MATERNITY,
    UNPAID,
    SPECIAL,
}

@Serializable
enum class LeaveStatus {
    PENDING,
    APPROVED,
    REJECTED,
    CANCELLED,
}

@Serializable
enum class PayrollStatus {
    DRAFT,
    POSTED,
}

@Serializable
enum class EmploymentEventType {
    HIRED,
    PROMOTED,
    TRANSFERRED,
    SALARY_ADJUSTED,
    STATUS_CHANGED,
}

@Serializable
data class PositionDto(
    val id: String,
    val code: String,
    val name: String,
    val levelGrade: Int,
    val baseSalaryMin: Money,
    val baseSalaryMax: Money,
    val isActive: Boolean = true,
)

@Serializable
data class CreatePositionRequest(
    val code: String,
    val name: String,
    val levelGrade: Int = 1,
    val baseSalaryMin: Money = Money.ZERO,
    val baseSalaryMax: Money = Money.ZERO,
)

@Serializable
data class EmployeeDto(
    val id: String,
    val employeeNo: String,
    val fullName: String,
    val email: String? = null,
    val phone: String? = null,
    val nationalId: String? = null,
    val branchId: String,
    val branchCode: String = "",
    val departmentId: String? = null,
    val departmentName: String? = null,
    val positionId: String,
    val positionName: String = "",
    val managerId: String? = null,
    val userId: String? = null,
    val hireDate: String,
    val employmentStatus: EmploymentStatus,
    val baseSalary: Money,
    val defaultAllowance: Money,
    val taxRatePercent: String = "0.0000",
    val bankAccountNo: String? = null,
    val annualLeaveQuota: Int = 12,
    val usedAnnualLeaveDays: Int = 0,
    val version: Long = 0,
)

@Serializable
data class CreateEmployeeRequest(
    val employeeNo: String,
    val fullName: String,
    val email: String? = null,
    val phone: String? = null,
    val nationalId: String? = null,
    val branchId: String,
    val departmentId: String? = null,
    val positionId: String,
    val managerId: String? = null,
    val userId: String? = null,
    val hireDate: String,
    val employmentStatus: EmploymentStatus = EmploymentStatus.ACTIVE,
    val baseSalary: Money,
    val defaultAllowance: Money = Money.ZERO,
    val taxRatePercent: String = "5.0000",
    val bankAccountNo: String? = null,
    val annualLeaveQuota: Int = 12,
)

@Serializable
data class UpdateEmployeeRequest(
    val version: Long,
    val fullName: String? = null,
    val phone: String? = null,
    val branchId: String? = null,
    val departmentId: String? = null,
    val positionId: String? = null,
    val managerId: String? = null,
    val employmentStatus: EmploymentStatus? = null,
    val baseSalary: Money? = null,
    val defaultAllowance: Money? = null,
    val taxRatePercent: String? = null,
    val bankAccountNo: String? = null,
    val changeNotes: String? = null,
    val effectiveDate: String? = null,
)

@Serializable
data class EmploymentHistoryDto(
    val id: String,
    val employeeId: String,
    val eventType: EmploymentEventType,
    val effectiveDate: String,
    val previousBranchId: String? = null,
    val newBranchId: String? = null,
    val previousPositionName: String? = null,
    val newPositionName: String? = null,
    val previousSalary: Money? = null,
    val newSalary: Money? = null,
    val notes: String? = null,
    val createdAt: String,
)

@Serializable
data class OrgDepartmentNodeDto(
    val departmentId: String?,
    val departmentName: String,
    val headcount: Int,
    val employees: List<EmployeeDto>,
)

@Serializable
data class OrgBranchNodeDto(
    val branchId: String,
    val branchCode: String,
    val branchName: String,
    val headcount: Int,
    val departments: List<OrgDepartmentNodeDto>,
)

@Serializable
data class AttendanceDto(
    val id: String,
    val employeeId: String,
    val employeeNo: String = "",
    val employeeName: String = "",
    val branchId: String,
    val workDate: String,
    val status: AttendanceStatus,
    val checkInTime: String? = null,
    val checkOutTime: String? = null,
    val overtimeHours: String = "0.00",
    val notes: String? = null,
)

@Serializable
data class RecordAttendanceRequest(
    val employeeId: String,
    val workDate: String,
    val status: AttendanceStatus,
    val checkInTime: String? = null,
    val checkOutTime: String? = null,
    val overtimeHours: String = "0.00",
    val notes: String? = null,
)

@Serializable
data class LeaveRequestDto(
    val id: String,
    val employeeId: String,
    val employeeNo: String = "",
    val employeeName: String = "",
    val branchId: String,
    val leaveType: LeaveType,
    val startDate: String,
    val endDate: String,
    val totalDays: Int,
    val reason: String,
    val status: LeaveStatus,
    val decisionNotes: String? = null,
    val decidedAt: String? = null,
)

@Serializable
data class CreateLeaveRequest(
    val employeeId: String,
    val leaveType: LeaveType,
    val startDate: String,
    val endDate: String,
    val reason: String,
)

@Serializable
data class DecideLeaveRequest(
    val approve: Boolean,
    val notes: String? = null,
)

@Serializable
data class PerformanceReviewDto(
    val id: String,
    val employeeId: String,
    val employeeNo: String = "",
    val employeeName: String = "",
    val branchId: String,
    val periodLabel: String,
    val score: String,
    val rating: String,
    val strengths: String? = null,
    val improvements: String? = null,
    val goals: String? = null,
    val reviewedAt: String,
)

@Serializable
data class CreatePerformanceReviewRequest(
    val employeeId: String,
    val periodLabel: String,
    val score: String,
    val strengths: String? = null,
    val improvements: String? = null,
    val goals: String? = null,
)

@Serializable
data class PayrollItemOverrideInput(
    val employeeId: String,
    val additionalAllowance: Money = Money.ZERO,
    val additionalDeduction: Money = Money.ZERO,
    val notes: String? = null,
)

@Serializable
data class CreatePayrollRunRequest(
    val branchId: String,
    val periodYear: Int,
    val periodMonth: Int,
    val paymentDate: String,
    val paymentCoaId: String? = null,
    val notes: String? = null,
    val overrides: List<PayrollItemOverrideInput> = emptyList(),
)

@Serializable
data class PayrollItemDto(
    val id: String,
    val employeeId: String,
    val employeeNo: String,
    val employeeName: String,
    val positionName: String,
    val presentDays: Int,
    val absentDays: Int,
    val overtimeHours: String,
    val baseSalary: Money,
    val allowances: Money,
    val overtimePay: Money,
    val grossPay: Money,
    val deductions: Money,
    val taxWithholding: Money,
    val netPay: Money,
    val notes: String? = null,
)

@Serializable
data class PayrollRunDto(
    val id: String,
    val payrollNo: String,
    val branchId: String,
    val branchCode: String = "",
    val periodYear: Int,
    val periodMonth: Int,
    val paymentDate: String,
    val status: PayrollStatus,
    val totalGross: Money,
    val totalDeductions: Money,
    val totalTax: Money,
    val totalNet: Money,
    val journalEntryId: String? = null,
    val notes: String? = null,
    val postedAt: String? = null,
    val items: List<PayrollItemDto> = emptyList(),
)

// =============================================================================
// Module 12 — Encrypted Backup & Verified Restore DTOs
// =============================================================================

@Serializable
enum class BackupStatus {
    CREATED,
    VERIFIED,
    RESTORED,
    FAILED,
    EXPIRED,
}

@Serializable
data class BackupRecordDto(
    val id: String,
    val backupCode: String,
    val triggerType: String,
    val status: BackupStatus,
    val fileName: String,
    val fileSizeBytes: Long,
    val sha256Checksum: String,
    val encryptionAlg: String,
    val schemaVersion: String,
    val tableCounts: Map<String, Int> = emptyMap(),
    val retentionUntil: String? = null,
    val verifiedAt: String? = null,
    val restoredAt: String? = null,
    val notes: String? = null,
    val createdAt: String,
)

@Serializable
data class CreateBackupRequest(
    val triggerType: String = "MANUAL",
    val retentionDays: Int? = null,
    val notes: String? = null,
)

@Serializable
data class BackupVerificationResultDto(
    val backupId: String,
    val backupCode: String,
    val verified: Boolean,
    val checksumValid: Boolean,
    val decryptionValid: Boolean,
    val schemaCompatible: Boolean,
    val tableCounts: Map<String, Int>,
    val message: String,
    val verifiedAtUtc: String,
)

@Serializable
data class RestoreBackupRequest(
    val confirmRestore: Boolean,
    val dryRunOnly: Boolean = false,
)

@Serializable
data class RestoreBackupResultDto(
    val backupId: String,
    val backupCode: String,
    val dryRun: Boolean,
    val verified: Boolean,
    val tablesRestored: Int,
    val totalRowsRestored: Int,
    val message: String,
    val restoredAtUtc: String,
)

// =============================================================================
// Offline Mode & Synchronization Conflict Resolution DTOs (ADR-003)
// =============================================================================

@Serializable
enum class SyncEntityType {
    OFFLINE_SALES_ORDER,
    OFFLINE_TAKING_ORDER,
    OFFLINE_SALES_VISIT,
    SALES_INVOICE,
    STOCK_ADJUSTMENT,
    JOURNAL_ENTRY,
    PAYMENT,
}

@Serializable
enum class SyncEventStatus {
    SYNCED,
    CONFLICT_REVIEW,
    REJECTED_FORBIDDEN,
    RESOLVED_DISCARDED,
    DUPLICATE_IDEMPOTENT,
}

@Serializable
enum class ConflictResolutionAction {
    ACCEPT_SERVER_PRICE,
    ACCEPT_AVAILABLE_QTY,
    DISCARD_LOCAL,
}

@Serializable
data class OfflineSalesOrderPayload(
    val orderRequest: CreateSalesOrderRequest,
    val clientCapturedUnitPrices: Map<String, Money> = emptyMap(),
)

@Serializable
data class OfflineSyncPushItemRequest(
    val clientEventId: String,
    val idempotencyKey: String,
    val entityType: SyncEntityType,
    val branchId: String,
    val payloadJson: String,
    val occurredAtClient: String? = null,
)

@Serializable
data class OfflineSyncPushBatchRequest(
    val deviceId: String,
    val items: List<OfflineSyncPushItemRequest>,
)

@Serializable
data class OfflineSyncEventDto(
    val id: String,
    val clientEventId: String,
    val idempotencyKey: String,
    val deviceId: String,
    val branchId: String,
    val entityType: SyncEntityType,
    val status: SyncEventStatus,
    val conflictReason: String? = null,
    val serverSnapshotJson: String? = null,
    val payloadJson: String = "{}",
    val resultingDocumentId: String? = null,
    val resultingDocumentNo: String? = null,
    val resolutionAction: String? = null,
    val resolvedAt: String? = null,
    val createdAt: String,
)

@Serializable
data class OfflineSyncPushResultDto(
    val deviceId: String,
    val processedCount: Int,
    val syncedCount: Int,
    val conflictCount: Int,
    val rejectedCount: Int,
    val duplicateCount: Int,
    val events: List<OfflineSyncEventDto>,
)

@Serializable
data class ResolveSyncConflictRequest(
    val action: ConflictResolutionAction,
    val notes: String? = null,
)

// =============================================================================
// Module 12 — System Administration Extensions (Config, Sessions, Login History, Notifications)
// =============================================================================

@Serializable
data class SystemConfigDto(
    val configKey: String,
    val configValue: String,
    val description: String? = null,
    val updatedAt: String,
)

@Serializable
data class UpdateSystemConfigRequest(
    val configValue: String,
    val description: String? = null,
)

@Serializable
data class ActiveSessionDto(
    val id: String,
    val userId: String,
    val username: String,
    val fullName: String,
    val familyId: String,
    val ipAddress: String? = null,
    val deviceFingerprint: String? = null,
    val issuedAt: String,
    val expiresAt: String,
    val isRevoked: Boolean,
)

@Serializable
data class LoginHistoryDto(
    val id: String,
    val username: String,
    val success: Boolean,
    val failureReason: String? = null,
    val ipAddress: String? = null,
    val deviceFingerprint: String? = null,
    val occurredAt: String,
)

@Serializable
data class NotificationItemDto(
    val id: String,
    val severity: String,
    val category: String,
    val title: String,
    val message: String,
    val referenceType: String? = null,
    val referenceId: String? = null,
    val createdAt: String,
)

@Serializable
data class ActivateLicenseRequest(
    val signedLicenseToken: String,
    val hardwareFingerprint: String? = null,
)

@Serializable
data class ActiveLicenseSummaryDto(
    val status: String, // ACTIVE, EXPIRED, REVOKED, UNLICENSED
    val licenseId: String? = null,
    val companyName: String? = null,
    val maxBranches: Int? = null,
    val currentBranches: Int = 0,
    val maxUsers: Int? = null,
    val currentUsers: Int = 0,
    val hardwareFingerprint: String? = null,
    val expiresAtUtc: String? = null,
    val message: String,
)

@Serializable
data class RevokeLicenseResponse(
    val revoked: Boolean,
    val licenseId: String,
)

