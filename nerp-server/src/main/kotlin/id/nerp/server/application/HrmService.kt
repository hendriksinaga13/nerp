package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.BranchRepository
import id.nerp.server.domain.ConflictException
import id.nerp.server.domain.DocumentSequenceRepository
import id.nerp.server.domain.DomainException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.api.ErrorCode
import id.nerp.shared.domain.Money
import id.nerp.shared.domain.PayrollCalculator
import id.nerp.shared.domain.PayrollLineInput
import id.nerp.shared.dto.AttendanceDto
import id.nerp.shared.dto.AttendanceStatus
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateLeaveRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreatePerformanceReviewRequest
import id.nerp.shared.dto.CreatePositionRequest
import id.nerp.shared.dto.DecideLeaveRequest
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.EmploymentEventType
import id.nerp.shared.dto.EmploymentHistoryDto
import id.nerp.shared.dto.EmploymentStatus
import id.nerp.shared.dto.LeaveRequestDto
import id.nerp.shared.dto.LeaveStatus
import id.nerp.shared.dto.LeaveType
import id.nerp.shared.dto.OrgBranchNodeDto
import id.nerp.shared.dto.OrgDepartmentNodeDto
import id.nerp.shared.dto.PayrollItemDto
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PayrollStatus
import id.nerp.shared.dto.PerformanceReviewDto
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.RecordAttendanceRequest
import id.nerp.shared.dto.UpdateEmployeeRequest
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import java.math.BigDecimal
import java.math.RoundingMode
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.YearMonth
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter
import java.time.temporal.ChronoUnit
import java.util.UUID

/**
 * Module 10 — Human Resource Management (HRM).
 * Mengelola Jabatan, Karyawan (Optimistic Locking + Riwayat Pekerjaan append-only),
 * Struktur Organisasi, Kehadiran, Cuti, Penilaian Kinerja, dan Payroll terintegrasi
 * Auto-Journal Accounting (`Dr 6-1000 Beban Gaji / Cr 2-1600 PPh 21 & 1-1200 Bank`).
 */
class HrmService(
    private val tx: JooqTransactionManager,
    private val branchRepo: BranchRepository,
    private val sequenceRepo: DocumentSequenceRepository,
    private val accountingService: AccountingService,
    private val idempotencyService: IdempotencyService,
    private val auditRepo: AuditLogRepository,
) {
    private val json = Json { encodeDefaults = true }
    private val ymFmt = DateTimeFormatter.ofPattern("yyyyMM")

    // =========================================================================
    // 1. Positions (Jabatan)
    // =========================================================================

    fun listPositions(): List<PositionDto> = tx.dsl().fetch(
        """
        SELECT id, code, name, level_grade, base_salary_min, base_salary_max, is_active
        FROM positions
        ORDER BY level_grade DESC, code ASC
        """.trimIndent(),
    ).map { r ->
        PositionDto(
            id = r.get("id", UUID::class.java).toString(),
            code = r.get("code", String::class.java),
            name = r.get("name", String::class.java),
            levelGrade = r.get("level_grade", Int::class.java),
            baseSalaryMin = Money.of(r.get("base_salary_min", BigDecimal::class.java)),
            baseSalaryMax = Money.of(r.get("base_salary_max", BigDecimal::class.java)),
            isActive = r.get("is_active", Boolean::class.java) ?: true,
        )
    }

    fun createPosition(req: CreatePositionRequest, ctx: RequestContext): PositionDto {
        val code = req.code.trim().uppercase()
        val name = req.name.trim()
        if (code.length < 2) throw ValidationException("Kode jabatan minimal 2 karakter.")
        if (name.length < 3) throw ValidationException("Nama jabatan minimal 3 karakter.")
        if (req.levelGrade !in 1..20) throw ValidationException("Level grade jabatan harus 1..20.")
        if (req.baseSalaryMin.isNegative || req.baseSalaryMax.normalized < req.baseSalaryMin.normalized) {
            throw ValidationException("Rentang gaji pokok jabatan tidak valid.")
        }

        return tx.inTransaction {
            val dup = tx.dsl().fetchOne("SELECT id FROM positions WHERE code = ?", code)
            if (dup != null) throw ConflictException(message = "Kode jabatan '$code' sudah terdaftar.")
            val id = UUID.randomUUID()
            val actorId = ctx.principal?.userId
            tx.dsl().execute(
                """
                INSERT INTO positions (id, code, name, level_grade, base_salary_min, base_salary_max, is_active, created_at, updated_at, created_by, updated_by)
                VALUES (?, ?, ?, ?, ?, ?, TRUE, NOW(), NOW(), ?, ?)
                """.trimIndent(),
                id, code, name, req.levelGrade, req.baseSalaryMin.normalized, req.baseSalaryMax.normalized, actorId, actorId,
            )
            val dto = PositionDto(id.toString(), code, name, req.levelGrade, req.baseSalaryMin, req.baseSalaryMax, true)
            appendAudit(ctx, "HRM_POSITION", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 2. Employees & Employment History (Optimistic Locking + Branch Isolation)
    // =========================================================================

    fun listEmployees(principal: AuthPrincipal, branchIdStr: String?, search: String? = null): List<EmployeeDto> {
        val branchFilter = resolveBranchFilter(principal, branchIdStr)
        val conditions = mutableListOf("e.deleted_at IS NULL")
        val params = mutableListOf<Any>()

        if (branchFilter != null) {
            conditions += "e.branch_id = ?"
            params += branchFilter
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val placeholders = principal.branchIds.joinToString(",") { "?" }
            conditions += "e.branch_id IN ($placeholders)"
            params.addAll(principal.branchIds)
        }

        val q = search?.trim()?.takeIf { it.isNotEmpty() }
        if (q != null) {
            conditions += "(LOWER(e.employee_no) LIKE ? OR LOWER(e.full_name) LIKE ? OR LOWER(p.name) LIKE ?)"
            val like = "%${q.lowercase()}%"
            params += like; params += like; params += like
        }

        val currentYear = LocalDate.now().year
        val sql = """
            SELECT e.id, e.employee_no, e.full_name, e.email, e.phone, e.national_id,
                   e.branch_id, b.code AS branch_code,
                   e.department_id, d.name AS department_name,
                   e.position_id, p.name AS position_name,
                   e.manager_id, e.user_id, e.hire_date, e.employment_status,
                   e.base_salary, e.default_allowance, e.tax_rate_percent,
                   e.bank_account_no, e.annual_leave_quota, e.version,
                   COALESCE((
                       SELECT SUM(lr.total_days)
                       FROM leave_requests lr
                       WHERE lr.employee_id = e.id
                         AND lr.leave_type = 'ANNUAL'
                         AND lr.status = 'APPROVED'
                         AND EXTRACT(YEAR FROM lr.start_date) = ?
                   ), 0) AS used_leave_days
            FROM employees e
            JOIN branches b ON b.id = e.branch_id
            JOIN positions p ON p.id = e.position_id
            LEFT JOIN departments d ON d.id = e.department_id
            WHERE ${conditions.joinToString(" AND ")}
            ORDER BY e.employee_no ASC
        """.trimIndent()

        val allParams = listOf<Any>(currentYear) + params
        return tx.dsl().fetch(sql, *allParams.toTypedArray()).map { mapEmployee(it) }
    }

    fun getEmployeeById(principal: AuthPrincipal, employeeIdStr: String): EmployeeDto {
        val empId = parseUuid(employeeIdStr, "employeeId")
        val row = fetchEmployeeRow(empId) ?: throw NotFoundException("Karyawan tidak ditemukan.")
        val branchId = row.get("branch_id", UUID::class.java)
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        return mapEmployee(row)
    }

    fun createEmployee(req: CreateEmployeeRequest, ctx: RequestContext): EmployeeDto {
        val principal = requireNotNull(ctx.principal)
        val empNo = req.employeeNo.trim().uppercase()
        val fullName = req.fullName.trim()
        if (empNo.length < 3) throw ValidationException("Nomor induk karyawan minimal 3 karakter.")
        if (fullName.length < 3) throw ValidationException("Nama lengkap karyawan minimal 3 karakter.")
        if (req.baseSalary.isNegative || req.defaultAllowance.isNegative) {
            throw ValidationException("Gaji pokok dan tunjangan tidak boleh negatif.")
        }
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        val deptId = req.departmentId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "departmentId") }
        val posId = parseUuid(req.positionId, "positionId")
        val managerId = req.managerId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "managerId") }
        val userId = req.userId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "userId") }
        val hireDate = parseDate(req.hireDate, "hireDate")
        val taxRate = parseDecimal(req.taxRatePercent, "taxRatePercent")
        if (taxRate < BigDecimal.ZERO || taxRate > BigDecimal("50")) {
            throw ValidationException("Tarif PPh 21 harus antara 0% sampai 50%.")
        }

        return tx.inTransaction {
            branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            tx.dsl().fetchOne("SELECT id FROM positions WHERE id = ?", posId)
                ?: throw NotFoundException("Jabatan tidak ditemukan.")
            if (deptId != null) {
                val dept = tx.dsl().fetchOne("SELECT branch_id FROM departments WHERE id = ? AND deleted_at IS NULL", deptId)
                    ?: throw NotFoundException("Departemen tidak ditemukan.")
                if (dept.get("branch_id", UUID::class.java) != branchId) {
                    throw ValidationException("Departemen tidak berada pada cabang karyawan.")
                }
            }
            val dup = tx.dsl().fetchOne("SELECT id FROM employees WHERE employee_no = ?", empNo)
            if (dup != null) throw ConflictException(message = "Nomor karyawan '$empNo' sudah terdaftar.")

            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO employees (
                    id, employee_no, full_name, email, phone, national_id,
                    branch_id, department_id, position_id, manager_id, user_id,
                    hire_date, employment_status, base_salary, default_allowance, tax_rate_percent,
                    bank_account_no, annual_leave_quota, version, created_at, updated_at, created_by, updated_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 0, NOW(), NOW(), ?, ?)
                """.trimIndent(),
                id, empNo, fullName, req.email?.trim(), req.phone?.trim(), req.nationalId?.trim(),
                branchId, deptId, posId, managerId, userId,
                hireDate, req.employmentStatus.name, req.baseSalary.normalized, req.defaultAllowance.normalized,
                taxRate.setScale(4, RoundingMode.HALF_UP), req.bankAccountNo?.trim(), req.annualLeaveQuota,
                principal.userId, principal.userId,
            )

            // Append initial HIRED employment history
            tx.dsl().execute(
                """
                INSERT INTO employment_histories (
                    id, employee_id, event_type, effective_date, new_branch_id, new_position_id, new_salary, notes, created_at, created_by
                ) VALUES (?, ?, 'HIRED', ?, ?, ?, ?, 'Penerimaan karyawan baru', NOW(), ?)
                """.trimIndent(),
                UUID.randomUUID(), id, hireDate, branchId, posId, req.baseSalary.normalized, principal.userId,
            )

            val dto = mapEmployee(fetchEmployeeRow(id)!!)
            appendAudit(ctx, "HRM_EMPLOYEE", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun updateEmployee(employeeIdStr: String, req: UpdateEmployeeRequest, ctx: RequestContext): EmployeeDto {
        val principal = requireNotNull(ctx.principal)
        val empId = parseUuid(employeeIdStr, "employeeId")
        val newBranchId = req.branchId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "branchId") }
        val newDeptId = req.departmentId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "departmentId") }
        val newPosId = req.positionId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "positionId") }
        val newManagerId = req.managerId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "managerId") }
        val newTaxRate = req.taxRatePercent?.let { parseDecimal(it, "taxRatePercent") }
        val effectiveDate = req.effectiveDate?.let { parseDate(it, "effectiveDate") } ?: LocalDate.now()

        return tx.inTransaction {
            val currentRow = fetchEmployeeRow(empId) ?: throw NotFoundException("Karyawan tidak ditemukan.")
            val oldBranchId = currentRow.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(oldBranchId)) throw BranchAccessDeniedException()
            val targetBranchId = newBranchId ?: oldBranchId
            if (!principal.canAccessBranch(targetBranchId)) throw BranchAccessDeniedException()

            val beforeDto = mapEmployee(currentRow)
            val oldPosId = currentRow.get("position_id", UUID::class.java)
            val oldSalary = Money.of(currentRow.get("base_salary", BigDecimal::class.java))
            val oldStatus = EmploymentStatus.valueOf(currentRow.get("employment_status", String::class.java))

            val finalName = req.fullName?.trim()?.takeIf { it.isNotEmpty() } ?: beforeDto.fullName
            val finalPhone = req.phone?.trim() ?: beforeDto.phone
            val finalDeptId = newDeptId ?: currentRow.get("department_id", UUID::class.java)
            val finalPosId = newPosId ?: oldPosId
            val finalManagerId = newManagerId ?: currentRow.get("manager_id", UUID::class.java)
            val finalStatus = req.employmentStatus ?: oldStatus
            val finalSalary = req.baseSalary ?: oldSalary
            val finalAllowance = req.defaultAllowance ?: beforeDto.defaultAllowance
            val finalTaxRate = newTaxRate ?: BigDecimal(beforeDto.taxRatePercent)
            val finalBankAcc = req.bankAccountNo?.trim() ?: beforeDto.bankAccountNo

            val updated = tx.dsl().execute(
                """
                UPDATE employees
                SET full_name = ?, phone = ?, branch_id = ?, department_id = ?, position_id = ?,
                    manager_id = ?, employment_status = ?, base_salary = ?, default_allowance = ?,
                    tax_rate_percent = ?, bank_account_no = ?, version = version + 1,
                    updated_at = NOW(), updated_by = ?
                WHERE id = ? AND version = ? AND deleted_at IS NULL
                """.trimIndent(),
                finalName, finalPhone, targetBranchId, finalDeptId, finalPosId,
                finalManagerId, finalStatus.name, finalSalary.normalized, finalAllowance.normalized,
                finalTaxRate.setScale(4, RoundingMode.HALF_UP), finalBankAcc,
                principal.userId, empId, req.version,
            )
            if (updated == 0) {
                throw ConflictException(
                    ErrorCode.CONCURRENCY_VERSION_MISMATCH,
                    "Data karyawan telah diubah oleh pengguna lain. Muat ulang versi terbaru sebelum menyimpan.",
                )
            }

            // Record immutable employment_histories event whenever branch, position, salary, or status changes
            val eventType: EmploymentEventType? = when {
                finalPosId != oldPosId -> EmploymentEventType.PROMOTED
                targetBranchId != oldBranchId -> EmploymentEventType.TRANSFERRED
                finalSalary != oldSalary -> EmploymentEventType.SALARY_ADJUSTED
                finalStatus != oldStatus -> EmploymentEventType.STATUS_CHANGED
                else -> null
            }
            if (eventType != null) {
                tx.dsl().execute(
                    """
                    INSERT INTO employment_histories (
                        id, employee_id, event_type, effective_date,
                        previous_branch_id, new_branch_id,
                        previous_position_id, new_position_id,
                        previous_salary, new_salary, notes, created_at, created_by
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                    """.trimIndent(),
                    UUID.randomUUID(), empId, eventType.name, effectiveDate,
                    oldBranchId, targetBranchId,
                    oldPosId, finalPosId,
                    oldSalary.normalized, finalSalary.normalized,
                    req.changeNotes ?: "Perubahan data kepegawaian (${eventType.name})",
                    principal.userId,
                )
            }

            val afterDto = mapEmployee(fetchEmployeeRow(empId)!!)
            appendAudit(
                ctx, "HRM_EMPLOYEE", "UPDATE", empId.toString(),
                after = json.encodeToString(afterDto),
                before = json.encodeToString(beforeDto),
            )
            afterDto
        }
    }

    fun listEmploymentHistories(principal: AuthPrincipal, employeeIdStr: String): List<EmploymentHistoryDto> {
        val emp = getEmployeeById(principal, employeeIdStr)
        val empId = UUID.fromString(emp.id)
        return tx.dsl().fetch(
            """
            SELECT h.id, h.employee_id, h.event_type, h.effective_date,
                   h.previous_branch_id, h.new_branch_id,
                   p1.name AS prev_pos_name, p2.name AS new_pos_name,
                   h.previous_salary, h.new_salary, h.notes, h.created_at
            FROM employment_histories h
            LEFT JOIN positions p1 ON p1.id = h.previous_position_id
            LEFT JOIN positions p2 ON p2.id = h.new_position_id
            WHERE h.employee_id = ?
            ORDER BY h.effective_date DESC, h.created_at DESC
            """.trimIndent(),
            empId,
        ).map { r ->
            EmploymentHistoryDto(
                id = r.get("id", UUID::class.java).toString(),
                employeeId = r.get("employee_id", UUID::class.java).toString(),
                eventType = EmploymentEventType.valueOf(r.get("event_type", String::class.java)),
                effectiveDate = r.get("effective_date", LocalDate::class.java).toString(),
                previousBranchId = r.get("previous_branch_id", UUID::class.java)?.toString(),
                newBranchId = r.get("new_branch_id", UUID::class.java)?.toString(),
                previousPositionName = r.get("prev_pos_name", String::class.java),
                newPositionName = r.get("new_pos_name", String::class.java),
                previousSalary = r.get("previous_salary", BigDecimal::class.java)?.let { Money.of(it) },
                newSalary = r.get("new_salary", BigDecimal::class.java)?.let { Money.of(it) },
                notes = r.get("notes", String::class.java),
                createdAt = r.get("created_at", OffsetDateTime::class.java).toString(),
            )
        }
    }

    fun getOrgStructure(principal: AuthPrincipal, branchIdStr: String?): List<OrgBranchNodeDto> {
        val employees = listEmployees(principal, branchIdStr)
            .filter { it.employmentStatus != EmploymentStatus.RESIGNED && it.employmentStatus != EmploymentStatus.TERMINATED }
        val branchMap = tx.dsl().fetch("SELECT id, code, name FROM branches WHERE deleted_at IS NULL")
            .associate { it.get("id", UUID::class.java).toString() to (it.get("code", String::class.java) to it.get("name", String::class.java)) }
        return employees.groupBy { it.branchId }.map { (bId, bEmps) ->
            val br = branchMap[bId]
            val depts = bEmps.groupBy { it.departmentId to (it.departmentName ?: "Umum / Tanpa Departemen") }
                .map { (pair, dEmps) ->
                    OrgDepartmentNodeDto(
                        departmentId = pair.first,
                        departmentName = pair.second,
                        headcount = dEmps.size,
                        employees = dEmps.sortedBy { it.employeeNo },
                    )
                }.sortedBy { it.departmentName }
            OrgBranchNodeDto(
                branchId = bId,
                branchCode = br?.first ?: bEmps.first().branchCode,
                branchName = br?.second ?: bEmps.first().branchCode,
                headcount = bEmps.size,
                departments = depts,
            )
        }.sortedBy { it.branchCode }
    }

    // =========================================================================
    // 3. Attendance (Kehadiran)
    // =========================================================================

    fun listAttendances(
        principal: AuthPrincipal,
        branchIdStr: String?,
        dateFromStr: String?,
        dateToStr: String?,
    ): List<AttendanceDto> {
        val branchFilter = resolveBranchFilter(principal, branchIdStr)
        val conditions = mutableListOf("1=1")
        val params = mutableListOf<Any>()

        if (branchFilter != null) {
            conditions += "a.branch_id = ?"
            params += branchFilter
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val ph = principal.branchIds.joinToString(",") { "?" }
            conditions += "a.branch_id IN ($ph)"
            params.addAll(principal.branchIds)
        }
        dateFromStr?.takeIf { it.isNotBlank() }?.let {
            conditions += "a.work_date >= ?"
            params += parseDate(it, "dateFrom")
        }
        dateToStr?.takeIf { it.isNotBlank() }?.let {
            conditions += "a.work_date <= ?"
            params += parseDate(it, "dateTo")
        }

        val sql = """
            SELECT a.id, a.employee_id, e.employee_no, e.full_name, a.branch_id,
                   a.work_date, a.status, a.check_in_time, a.check_out_time, a.overtime_hours, a.notes
            FROM attendances a
            JOIN employees e ON e.id = a.employee_id
            WHERE ${conditions.joinToString(" AND ")}
            ORDER BY a.work_date DESC, e.employee_no ASC
            LIMIT 500
        """.trimIndent()

        return tx.dsl().fetch(sql, *params.toTypedArray()).map { r ->
            AttendanceDto(
                id = r.get("id", UUID::class.java).toString(),
                employeeId = r.get("employee_id", UUID::class.java).toString(),
                employeeNo = r.get("employee_no", String::class.java),
                employeeName = r.get("full_name", String::class.java),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                workDate = r.get("work_date", LocalDate::class.java).toString(),
                status = AttendanceStatus.valueOf(r.get("status", String::class.java)),
                checkInTime = r.get("check_in_time", String::class.java),
                checkOutTime = r.get("check_out_time", String::class.java),
                overtimeHours = r.get("overtime_hours", BigDecimal::class.java).setScale(2, RoundingMode.HALF_UP).toPlainString(),
                notes = r.get("notes", String::class.java),
            )
        }
    }

    fun recordAttendance(req: RecordAttendanceRequest, ctx: RequestContext): AttendanceDto {
        val principal = requireNotNull(ctx.principal)
        val empId = parseUuid(req.employeeId, "employeeId")
        val workDate = parseDate(req.workDate, "workDate")
        val otHours = parseDecimal(req.overtimeHours, "overtimeHours")
        if (otHours < BigDecimal.ZERO) throw ValidationException("Jam lembur tidak boleh negatif.")

        return tx.inTransaction {
            val emp = fetchEmployeeRow(empId) ?: throw NotFoundException("Karyawan tidak ditemukan.")
            val branchId = emp.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO attendances (id, employee_id, branch_id, work_date, status, check_in_time, check_out_time, overtime_hours, notes, created_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                ON CONFLICT (employee_id, work_date)
                DO UPDATE SET status = EXCLUDED.status,
                              check_in_time = EXCLUDED.check_in_time,
                              check_out_time = EXCLUDED.check_out_time,
                              overtime_hours = EXCLUDED.overtime_hours,
                              notes = EXCLUDED.notes
                """.trimIndent(),
                id, empId, branchId, workDate, req.status.name,
                req.checkInTime?.trim(), req.checkOutTime?.trim(),
                otHours.setScale(2, RoundingMode.HALF_UP), req.notes?.trim(), principal.userId,
            )

            val saved = tx.dsl().fetchOne(
                """
                SELECT a.id, a.employee_id, e.employee_no, e.full_name, a.branch_id,
                       a.work_date, a.status, a.check_in_time, a.check_out_time, a.overtime_hours, a.notes
                FROM attendances a
                JOIN employees e ON e.id = a.employee_id
                WHERE a.employee_id = ? AND a.work_date = ?
                """.trimIndent(),
                empId, workDate,
            )!!
            val dto = AttendanceDto(
                id = saved.get("id", UUID::class.java).toString(),
                employeeId = empId.toString(),
                employeeNo = saved.get("employee_no", String::class.java),
                employeeName = saved.get("full_name", String::class.java),
                branchId = branchId.toString(),
                workDate = workDate.toString(),
                status = AttendanceStatus.valueOf(saved.get("status", String::class.java)),
                checkInTime = saved.get("check_in_time", String::class.java),
                checkOutTime = saved.get("check_out_time", String::class.java),
                overtimeHours = saved.get("overtime_hours", BigDecimal::class.java).setScale(2, RoundingMode.HALF_UP).toPlainString(),
                notes = saved.get("notes", String::class.java),
            )
            appendAudit(ctx, "HRM_ATTENDANCE", "RECORD", dto.id, json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 4. Leave Requests (Cuti)
    // =========================================================================

    fun listLeaveRequests(principal: AuthPrincipal, branchIdStr: String?, statusStr: String? = null): List<LeaveRequestDto> {
        val branchFilter = resolveBranchFilter(principal, branchIdStr)
        val conditions = mutableListOf("1=1")
        val params = mutableListOf<Any>()

        if (branchFilter != null) {
            conditions += "l.branch_id = ?"
            params += branchFilter
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val ph = principal.branchIds.joinToString(",") { "?" }
            conditions += "l.branch_id IN ($ph)"
            params.addAll(principal.branchIds)
        }
        statusStr?.takeIf { it.isNotBlank() }?.let {
            conditions += "l.status = ?"
            params += it.uppercase()
        }

        return tx.dsl().fetch(
            """
            SELECT l.id, l.employee_id, e.employee_no, e.full_name, l.branch_id,
                   l.leave_type, l.start_date, l.end_date, l.total_days, l.reason,
                   l.status, l.decision_notes, l.decided_at
            FROM leave_requests l
            JOIN employees e ON e.id = l.employee_id
            WHERE ${conditions.joinToString(" AND ")}
            ORDER BY l.created_at DESC
            """.trimIndent(),
            *params.toTypedArray(),
        ).map { mapLeave(it) }
    }

    fun createLeaveRequest(req: CreateLeaveRequest, ctx: RequestContext): LeaveRequestDto {
        val principal = requireNotNull(ctx.principal)
        val empId = parseUuid(req.employeeId, "employeeId")
        val startDate = parseDate(req.startDate, "startDate")
        val endDate = parseDate(req.endDate, "endDate")
        if (endDate.isBefore(startDate)) throw ValidationException("Tanggal selesai cuti tidak boleh sebelum tanggal mulai.")
        val totalDays = ChronoUnit.DAYS.between(startDate, endDate).toInt() + 1
        if (req.reason.trim().length < 3) throw ValidationException("Alasan cuti wajib diisi.")

        return tx.inTransaction {
            val emp = fetchEmployeeRow(empId) ?: throw NotFoundException("Karyawan tidak ditemukan.")
            val branchId = emp.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            if (req.leaveType == LeaveType.ANNUAL) {
                val quota = emp.get("annual_leave_quota", Int::class.java)
                val used = tx.dsl().fetchOne(
                    """
                    SELECT COALESCE(SUM(total_days), 0) AS used
                    FROM leave_requests
                    WHERE employee_id = ? AND leave_type = 'ANNUAL' AND status = 'APPROVED'
                      AND EXTRACT(YEAR FROM start_date) = ?
                    """.trimIndent(),
                    empId, startDate.year,
                )?.get("used", Int::class.java) ?: 0
                if (used + totalDays > quota) {
                    throw ValidationException("Kuota cuti tahunan tidak mencukupi (terpakai $used + ajuan $totalDays > kuota $quota hari).")
                }
            }

            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO leave_requests (id, employee_id, branch_id, leave_type, start_date, end_date, total_days, reason, status, created_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, 'PENDING', NOW(), ?)
                """.trimIndent(),
                id, empId, branchId, req.leaveType.name, startDate, endDate, totalDays, req.reason.trim(), principal.userId,
            )
            val dto = LeaveRequestDto(
                id = id.toString(),
                employeeId = empId.toString(),
                employeeNo = emp.get("employee_no", String::class.java),
                employeeName = emp.get("full_name", String::class.java),
                branchId = branchId.toString(),
                leaveType = req.leaveType,
                startDate = startDate.toString(),
                endDate = endDate.toString(),
                totalDays = totalDays,
                reason = req.reason.trim(),
                status = LeaveStatus.PENDING,
            )
            appendAudit(ctx, "HRM_LEAVE", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun decideLeaveRequest(leaveIdStr: String, req: DecideLeaveRequest, ctx: RequestContext): LeaveRequestDto {
        val principal = requireNotNull(ctx.principal)
        val leaveId = parseUuid(leaveIdStr, "leaveId")

        return tx.inTransaction {
            val row = tx.dsl().fetchOne(
                """
                SELECT l.id, l.employee_id, e.employee_no, e.full_name, l.branch_id,
                       l.leave_type, l.start_date, l.end_date, l.total_days, l.reason,
                       l.status, l.decision_notes, l.decided_at
                FROM leave_requests l
                JOIN employees e ON e.id = l.employee_id
                WHERE l.id = ?
                """.trimIndent(),
                leaveId,
            ) ?: throw NotFoundException("Pengajuan cuti tidak ditemukan.")

            val branchId = row.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
            val curStatus = LeaveStatus.valueOf(row.get("status", String::class.java))
            if (curStatus != LeaveStatus.PENDING) {
                throw ConflictException(
                    ErrorCode.WORKFLOW_INVALID_TRANSITION,
                    "Pengajuan cuti sudah berstatus $curStatus dan tidak dapat diputuskan ulang.",
                )
            }

            val nextStatus = if (req.approve) LeaveStatus.APPROVED else LeaveStatus.REJECTED
            tx.dsl().execute(
                """
                UPDATE leave_requests
                SET status = ?, decided_by = ?, decided_at = NOW(), decision_notes = ?
                WHERE id = ?
                """.trimIndent(),
                nextStatus.name, principal.userId, req.notes?.trim(), leaveId,
            )

            // If approved, record LEAVE attendance entries for each day
            if (req.approve) {
                val empId = row.get("employee_id", UUID::class.java)
                var d = row.get("start_date", LocalDate::class.java)
                val end = row.get("end_date", LocalDate::class.java)
                while (!d.isAfter(end)) {
                    tx.dsl().execute(
                        """
                        INSERT INTO attendances (id, employee_id, branch_id, work_date, status, overtime_hours, notes, created_at, created_by)
                        VALUES (?, ?, ?, ?, 'LEAVE', 0, ?, NOW(), ?)
                        ON CONFLICT (employee_id, work_date) DO UPDATE SET status = 'LEAVE', notes = EXCLUDED.notes
                        """.trimIndent(),
                        UUID.randomUUID(), empId, branchId, d, "Cuti disetujui (${row.get("leave_type", String::class.java)})", principal.userId,
                    )
                    d = d.plusDays(1)
                }
            }

            val updatedRow = tx.dsl().fetchOne(
                """
                SELECT l.id, l.employee_id, e.employee_no, e.full_name, l.branch_id,
                       l.leave_type, l.start_date, l.end_date, l.total_days, l.reason,
                       l.status, l.decision_notes, l.decided_at
                FROM leave_requests l
                JOIN employees e ON e.id = l.employee_id
                WHERE l.id = ?
                """.trimIndent(),
                leaveId,
            )!!
            val dto = mapLeave(updatedRow)
            appendAudit(ctx, "HRM_LEAVE", nextStatus.name, leaveId.toString(), json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 5. Performance Reviews (Penilaian Kinerja)
    // =========================================================================

    fun listPerformanceReviews(principal: AuthPrincipal, branchIdStr: String?, employeeIdStr: String? = null): List<PerformanceReviewDto> {
        val branchFilter = resolveBranchFilter(principal, branchIdStr)
        val conditions = mutableListOf("1=1")
        val params = mutableListOf<Any>()

        if (branchFilter != null) {
            conditions += "pr.branch_id = ?"
            params += branchFilter
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val ph = principal.branchIds.joinToString(",") { "?" }
            conditions += "pr.branch_id IN ($ph)"
            params.addAll(principal.branchIds)
        }
        employeeIdStr?.takeIf { it.isNotBlank() }?.let {
            conditions += "pr.employee_id = ?"
            params += parseUuid(it, "employeeId")
        }

        return tx.dsl().fetch(
            """
            SELECT pr.id, pr.employee_id, e.employee_no, e.full_name, pr.branch_id,
                   pr.period_label, pr.score, pr.rating, pr.strengths, pr.improvements, pr.goals, pr.reviewed_at
            FROM performance_reviews pr
            JOIN employees e ON e.id = pr.employee_id
            WHERE ${conditions.joinToString(" AND ")}
            ORDER BY pr.reviewed_at DESC
            """.trimIndent(),
            *params.toTypedArray(),
        ).map { r ->
            PerformanceReviewDto(
                id = r.get("id", UUID::class.java).toString(),
                employeeId = r.get("employee_id", UUID::class.java).toString(),
                employeeNo = r.get("employee_no", String::class.java),
                employeeName = r.get("full_name", String::class.java),
                branchId = r.get("branch_id", UUID::class.java).toString(),
                periodLabel = r.get("period_label", String::class.java),
                score = r.get("score", BigDecimal::class.java).setScale(2, RoundingMode.HALF_UP).toPlainString(),
                rating = r.get("rating", String::class.java),
                strengths = r.get("strengths", String::class.java),
                improvements = r.get("improvements", String::class.java),
                goals = r.get("goals", String::class.java),
                reviewedAt = r.get("reviewed_at", OffsetDateTime::class.java).toString(),
            )
        }
    }

    fun createPerformanceReview(req: CreatePerformanceReviewRequest, ctx: RequestContext): PerformanceReviewDto {
        val principal = requireNotNull(ctx.principal)
        val empId = parseUuid(req.employeeId, "employeeId")
        val score = parseDecimal(req.score, "score")
        if (score < BigDecimal.ZERO || score > BigDecimal("100")) {
            throw ValidationException("Skor kinerja harus berada di antara 0 sampai 100.")
        }
        val rating = when {
            score >= BigDecimal("90") -> "OUTSTANDING"
            score >= BigDecimal("75") -> "EXCEEDS_EXPECTATIONS"
            score >= BigDecimal("60") -> "MEETS_EXPECTATIONS"
            else -> "NEEDS_IMPROVEMENT"
        }

        return tx.inTransaction {
            val emp = fetchEmployeeRow(empId) ?: throw NotFoundException("Karyawan tidak ditemukan.")
            val branchId = emp.get("branch_id", UUID::class.java)
            if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

            val id = UUID.randomUUID()
            tx.dsl().execute(
                """
                INSERT INTO performance_reviews (id, employee_id, branch_id, period_label, reviewer_id, score, rating, strengths, improvements, goals, reviewed_at, created_at, created_by)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), NOW(), ?)
                """.trimIndent(),
                id, empId, branchId, req.periodLabel.trim(), principal.userId,
                score.setScale(2, RoundingMode.HALF_UP), rating,
                req.strengths?.trim(), req.improvements?.trim(), req.goals?.trim(), principal.userId,
            )
            val dto = PerformanceReviewDto(
                id = id.toString(),
                employeeId = empId.toString(),
                employeeNo = emp.get("employee_no", String::class.java),
                employeeName = emp.get("full_name", String::class.java),
                branchId = branchId.toString(),
                periodLabel = req.periodLabel.trim(),
                score = score.setScale(2, RoundingMode.HALF_UP).toPlainString(),
                rating = rating,
                strengths = req.strengths?.trim(),
                improvements = req.improvements?.trim(),
                goals = req.goals?.trim(),
                reviewedAt = OffsetDateTime.now(ZoneOffset.UTC).toString(),
            )
            appendAudit(ctx, "HRM_REVIEW", "CREATE", id.toString(), json.encodeToString(dto))
            dto
        }
    }

    // =========================================================================
    // 6. Payroll Runs & ACID Auto-Journal Posting
    // =========================================================================

    fun listPayrollRuns(principal: AuthPrincipal, branchIdStr: String?): List<PayrollRunDto> {
        val branchFilter = resolveBranchFilter(principal, branchIdStr)
        val conditions = mutableListOf("1=1")
        val params = mutableListOf<Any>()

        if (branchFilter != null) {
            conditions += "pr.branch_id = ?"
            params += branchFilter
        } else if (!principal.isSuperAdmin) {
            if (principal.branchIds.isEmpty()) return emptyList()
            val ph = principal.branchIds.joinToString(",") { "?" }
            conditions += "pr.branch_id IN ($ph)"
            params.addAll(principal.branchIds)
        }

        return tx.dsl().fetch(
            """
            SELECT pr.id, pr.payroll_no, pr.branch_id, b.code AS branch_code,
                   pr.period_year, pr.period_month, pr.payment_date, pr.status,
                   pr.total_gross, pr.total_deductions, pr.total_tax, pr.total_net,
                   pr.journal_entry_id, pr.notes, pr.posted_at
            FROM payroll_runs pr
            JOIN branches b ON b.id = pr.branch_id
            WHERE ${conditions.joinToString(" AND ")}
            ORDER BY pr.period_year DESC, pr.period_month DESC, pr.created_at DESC
            """.trimIndent(),
            *params.toTypedArray(),
        ).map { r ->
            val runId = r.get("id", UUID::class.java)
            mapPayrollRun(r, loadPayrollItems(runId))
        }
    }

    fun createPayrollRun(req: CreatePayrollRunRequest, ctx: RequestContext): PayrollRunDto {
        val principal = requireNotNull(ctx.principal)
        val branchId = parseUuid(req.branchId, "branchId")
        if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()
        if (req.periodYear !in 2000..2100 || req.periodMonth !in 1..12) {
            throw ValidationException("Periode tahun/bulan payroll tidak valid.")
        }
        val paymentDate = parseDate(req.paymentDate, "paymentDate")
        val paymentCoaId = req.paymentCoaId?.takeIf { it.isNotBlank() }?.let { parseUuid(it, "paymentCoaId") }
        val ym = YearMonth.of(req.periodYear, req.periodMonth)
        val periodStart = ym.atDay(1)
        val periodEnd = ym.atEndOfMonth()
        val overridesByEmp = req.overrides.associateBy { it.employeeId }

        return tx.inTransaction {
            val branch = branchRepo.findById(branchId) ?: throw NotFoundException("Cabang tidak ditemukan.")
            val dup = tx.dsl().fetchOne(
                "SELECT id FROM payroll_runs WHERE branch_id = ? AND period_year = ? AND period_month = ?",
                branchId, req.periodYear, req.periodMonth,
            )
            if (dup != null) {
                throw ConflictException(message = "Payroll cabang ${branch.code} periode ${req.periodYear}-${"%02d".format(req.periodMonth)} sudah dibuat.")
            }

            val employees = tx.dsl().fetch(
                """
                SELECT e.id, e.employee_no, e.full_name, p.name AS position_name,
                       e.base_salary, e.default_allowance, e.tax_rate_percent
                FROM employees e
                JOIN positions p ON p.id = e.position_id
                WHERE e.branch_id = ? AND e.deleted_at IS NULL
                  AND e.employment_status IN ('ACTIVE', 'PROBATION', 'ON_LEAVE')
                ORDER BY e.employee_no ASC
                """.trimIndent(),
                branchId,
            )
            if (employees.isEmpty()) {
                throw ValidationException("Tidak ada karyawan aktif pada cabang '${branch.code}' untuk diproses payroll.")
            }

            val periodYm = paymentDate.format(ymFmt)
            val seq = sequenceRepo.nextSequence(branchId, "PAY", periodYm)
            val payrollNo = "PAY/${branch.code}/$periodYm/%06d".format(seq)
            val runId = UUID.randomUUID()

            var totalGross = Money.ZERO
            var totalDeductions = Money.ZERO
            var totalTax = Money.ZERO
            var totalNet = Money.ZERO

            data class ComputedItem(
                val id: UUID,
                val empId: UUID,
                val empNo: String,
                val empName: String,
                val posName: String,
                val presentDays: Int,
                val absentDays: Int,
                val otHours: BigDecimal,
                val baseSalary: Money,
                val allowances: Money,
                val overtimePay: Money,
                val grossPay: Money,
                val deductions: Money,
                val taxWithholding: Money,
                val netPay: Money,
                val notes: String?,
            )

            val computedItems = employees.map { e ->
                val empId = e.get("id", UUID::class.java)
                val attRow = tx.dsl().fetchOne(
                    """
                    SELECT COUNT(*) FILTER (WHERE status IN ('PRESENT', 'LATE')) AS present_days,
                           COUNT(*) FILTER (WHERE status = 'ABSENT') AS absent_days,
                           COALESCE(SUM(overtime_hours), 0) AS ot_hours
                    FROM attendances
                    WHERE employee_id = ? AND work_date BETWEEN ? AND ?
                    """.trimIndent(),
                    empId, periodStart, periodEnd,
                )
                val presentDays = attRow?.get("present_days", Int::class.java) ?: 0
                val absentDays = attRow?.get("absent_days", Int::class.java) ?: 0
                val otHours = attRow?.get("ot_hours", BigDecimal::class.java) ?: BigDecimal.ZERO

                val ov = overridesByEmp[empId.toString()]
                val base = Money.of(e.get("base_salary", BigDecimal::class.java))
                val allowance = Money.of(e.get("default_allowance", BigDecimal::class.java)) + (ov?.additionalAllowance ?: Money.ZERO)
                val taxRate = e.get("tax_rate_percent", BigDecimal::class.java)

                val calc = PayrollCalculator.calculate(
                    PayrollLineInput(
                        baseSalary = base,
                        allowances = allowance,
                        overtimeHours = otHours,
                        absentDays = absentDays,
                        additionalDeductions = ov?.additionalDeduction ?: Money.ZERO,
                        taxRatePercent = taxRate,
                    ),
                )

                totalGross += calc.grossPay
                totalDeductions += calc.deductions
                totalTax += calc.taxWithholding
                totalNet += calc.netPay

                ComputedItem(
                    id = UUID.randomUUID(),
                    empId = empId,
                    empNo = e.get("employee_no", String::class.java),
                    empName = e.get("full_name", String::class.java),
                    posName = e.get("position_name", String::class.java),
                    presentDays = presentDays,
                    absentDays = absentDays,
                    otHours = otHours,
                    baseSalary = calc.baseSalary,
                    allowances = calc.allowances,
                    overtimePay = calc.overtimePay,
                    grossPay = calc.grossPay,
                    deductions = calc.deductions,
                    taxWithholding = calc.taxWithholding,
                    netPay = calc.netPay,
                    notes = ov?.notes,
                )
            }

            tx.dsl().execute(
                """
                INSERT INTO payroll_runs (
                    id, payroll_no, branch_id, period_year, period_month, payment_date, payment_coa_id,
                    status, total_gross, total_deductions, total_tax, total_net, notes, created_at, created_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, 'DRAFT', ?, ?, ?, ?, ?, NOW(), ?)
                """.trimIndent(),
                runId, payrollNo, branchId, req.periodYear, req.periodMonth, paymentDate, paymentCoaId,
                totalGross.normalized, totalDeductions.normalized, totalTax.normalized, totalNet.normalized,
                req.notes?.trim(), principal.userId,
            )

            computedItems.forEach { item ->
                tx.dsl().execute(
                    """
                    INSERT INTO payroll_items (
                        id, payroll_run_id, employee_id, present_days, absent_days, overtime_hours,
                        base_salary, allowances, overtime_pay, gross_pay, deductions, tax_withholding, net_pay, notes
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """.trimIndent(),
                    item.id, runId, item.empId, item.presentDays, item.absentDays,
                    item.otHours.setScale(2, RoundingMode.HALF_UP),
                    item.baseSalary.normalized, item.allowances.normalized, item.overtimePay.normalized,
                    item.grossPay.normalized, item.deductions.normalized, item.taxWithholding.normalized,
                    item.netPay.normalized, item.notes,
                )
            }

            val dto = PayrollRunDto(
                id = runId.toString(),
                payrollNo = payrollNo,
                branchId = branchId.toString(),
                branchCode = branch.code,
                periodYear = req.periodYear,
                periodMonth = req.periodMonth,
                paymentDate = paymentDate.toString(),
                status = PayrollStatus.DRAFT,
                totalGross = totalGross,
                totalDeductions = totalDeductions,
                totalTax = totalTax,
                totalNet = totalNet,
                notes = req.notes?.trim(),
                items = computedItems.map { item ->
                    PayrollItemDto(
                        id = item.id.toString(),
                        employeeId = item.empId.toString(),
                        employeeNo = item.empNo,
                        employeeName = item.empName,
                        positionName = item.posName,
                        presentDays = item.presentDays,
                        absentDays = item.absentDays,
                        overtimeHours = item.otHours.setScale(2, RoundingMode.HALF_UP).toPlainString(),
                        baseSalary = item.baseSalary,
                        allowances = item.allowances,
                        overtimePay = item.overtimePay,
                        grossPay = item.grossPay,
                        deductions = item.deductions,
                        taxWithholding = item.taxWithholding,
                        netPay = item.netPay,
                        notes = item.notes,
                    )
                },
            )
            appendAudit(ctx, "HRM_PAYROLL", "CREATE", runId.toString(), json.encodeToString(dto))
            dto
        }
    }

    fun postPayrollRun(payrollIdStr: String, idempotencyKey: String?, ctx: RequestContext): PayrollRunDto {
        val principal = requireNotNull(ctx.principal)
        val runId = parseUuid(payrollIdStr, "payrollId")

        return idempotencyService.execute(
            idempotencyKey = idempotencyKey,
            userId = principal.userId,
            endpoint = "POST /api/v1/hrm/payrolls/$runId/post",
            canonicalPayload = "POST_PAYROLL:$runId",
            serializer = PayrollRunDto.serializer(),
            httpStatus = 200,
        ) {
            tx.inTransaction {
                val r = tx.dsl().fetchOne(
                    """
                    SELECT pr.id, pr.payroll_no, pr.branch_id, b.code AS branch_code,
                           pr.period_year, pr.period_month, pr.payment_date, pr.payment_coa_id,
                           pr.status, pr.total_gross, pr.total_deductions, pr.total_tax, pr.total_net,
                           pr.journal_entry_id, pr.notes, pr.posted_at
                    FROM payroll_runs pr
                    JOIN branches b ON b.id = pr.branch_id
                    WHERE pr.id = ?
                    FOR UPDATE
                    """.trimIndent(),
                    runId,
                ) ?: throw NotFoundException("Payroll run tidak ditemukan.")

                val branchId = r.get("branch_id", UUID::class.java)
                if (!principal.canAccessBranch(branchId)) throw BranchAccessDeniedException()

                val status = PayrollStatus.valueOf(r.get("status", String::class.java))
                if (status == PayrollStatus.POSTED) {
                    throw DomainException(
                        errorCode = ErrorCode.PAYROLL_ALREADY_POSTED,
                        httpStatus = 409,
                        message = "Payroll '${r.get("payroll_no", String::class.java)}' sudah diposting ke akuntansi.",
                    )
                }

                val payrollNo = r.get("payroll_no", String::class.java)
                val year = r.get("period_year", Int::class.java)
                val month = r.get("period_month", Int::class.java)
                val paymentDate = r.get("payment_date", LocalDate::class.java)
                val paymentCoaId = r.get("payment_coa_id", UUID::class.java)
                val totalTax = Money.of(r.get("total_tax", BigDecimal::class.java))
                val totalNet = Money.of(r.get("total_net", BigDecimal::class.java))
                val periodLabel = "%04d-%02d".format(year, month)

                // Post Balanced Auto-Journal inside the SAME ACID Transaction (respects CLOSED accounting period lock!)
                val journal = accountingService.postPayrollJournal(
                    branchId = branchId,
                    paymentDate = paymentDate,
                    payrollId = runId,
                    payrollNo = payrollNo,
                    periodLabel = periodLabel,
                    taxWithholding = totalTax,
                    netPay = totalNet,
                    paymentCoaId = paymentCoaId,
                    ctx = ctx,
                )

                tx.dsl().execute(
                    """
                    UPDATE payroll_runs
                    SET status = 'POSTED', journal_entry_id = ?, posted_at = NOW(), posted_by = ?
                    WHERE id = ?
                    """.trimIndent(),
                    UUID.fromString(journal.id), principal.userId, runId,
                )

                val updatedRow = tx.dsl().fetchOne(
                    """
                    SELECT pr.id, pr.payroll_no, pr.branch_id, b.code AS branch_code,
                           pr.period_year, pr.period_month, pr.payment_date, pr.status,
                           pr.total_gross, pr.total_deductions, pr.total_tax, pr.total_net,
                           pr.journal_entry_id, pr.notes, pr.posted_at
                    FROM payroll_runs pr
                    JOIN branches b ON b.id = pr.branch_id
                    WHERE pr.id = ?
                    """.trimIndent(),
                    runId,
                )!!
                val dto = mapPayrollRun(updatedRow, loadPayrollItems(runId))
                appendAudit(ctx, "HRM_PAYROLL", "POST", runId.toString(), json.encodeToString(dto))
                dto
            }
        }
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private fun fetchEmployeeRow(empId: UUID): org.jooq.Record? = tx.dsl().fetchOne(
        """
        SELECT e.id, e.employee_no, e.full_name, e.email, e.phone, e.national_id,
               e.branch_id, b.code AS branch_code,
               e.department_id, d.name AS department_name,
               e.position_id, p.name AS position_name,
               e.manager_id, e.user_id, e.hire_date, e.employment_status,
               e.base_salary, e.default_allowance, e.tax_rate_percent,
               e.bank_account_no, e.annual_leave_quota, e.version,
               COALESCE((
                   SELECT SUM(lr.total_days)
                   FROM leave_requests lr
                   WHERE lr.employee_id = e.id AND lr.leave_type = 'ANNUAL' AND lr.status = 'APPROVED'
                     AND EXTRACT(YEAR FROM lr.start_date) = ?
               ), 0) AS used_leave_days
        FROM employees e
        JOIN branches b ON b.id = e.branch_id
        JOIN positions p ON p.id = e.position_id
        LEFT JOIN departments d ON d.id = e.department_id
        WHERE e.id = ? AND e.deleted_at IS NULL
        """.trimIndent(),
        LocalDate.now().year, empId,
    )

    private fun mapEmployee(r: org.jooq.Record): EmployeeDto = EmployeeDto(
        id = r.get("id", UUID::class.java).toString(),
        employeeNo = r.get("employee_no", String::class.java),
        fullName = r.get("full_name", String::class.java),
        email = r.get("email", String::class.java),
        phone = r.get("phone", String::class.java),
        nationalId = r.get("national_id", String::class.java),
        branchId = r.get("branch_id", UUID::class.java).toString(),
        branchCode = r.get("branch_code", String::class.java),
        departmentId = r.get("department_id", UUID::class.java)?.toString(),
        departmentName = r.get("department_name", String::class.java),
        positionId = r.get("position_id", UUID::class.java).toString(),
        positionName = r.get("position_name", String::class.java),
        managerId = r.get("manager_id", UUID::class.java)?.toString(),
        userId = r.get("user_id", UUID::class.java)?.toString(),
        hireDate = r.get("hire_date", LocalDate::class.java).toString(),
        employmentStatus = EmploymentStatus.valueOf(r.get("employment_status", String::class.java)),
        baseSalary = Money.of(r.get("base_salary", BigDecimal::class.java)),
        defaultAllowance = Money.of(r.get("default_allowance", BigDecimal::class.java)),
        taxRatePercent = r.get("tax_rate_percent", BigDecimal::class.java).setScale(4, RoundingMode.HALF_UP).toPlainString(),
        bankAccountNo = r.get("bank_account_no", String::class.java),
        annualLeaveQuota = r.get("annual_leave_quota", Int::class.java),
        usedAnnualLeaveDays = (r.get("used_leave_days") as? Number)?.toInt() ?: 0,
        version = r.get("version", Long::class.java),
    )

    private fun mapLeave(r: org.jooq.Record): LeaveRequestDto = LeaveRequestDto(
        id = r.get("id", UUID::class.java).toString(),
        employeeId = r.get("employee_id", UUID::class.java).toString(),
        employeeNo = r.get("employee_no", String::class.java),
        employeeName = r.get("full_name", String::class.java),
        branchId = r.get("branch_id", UUID::class.java).toString(),
        leaveType = LeaveType.valueOf(r.get("leave_type", String::class.java)),
        startDate = r.get("start_date", LocalDate::class.java).toString(),
        endDate = r.get("end_date", LocalDate::class.java).toString(),
        totalDays = r.get("total_days", Int::class.java),
        reason = r.get("reason", String::class.java),
        status = LeaveStatus.valueOf(r.get("status", String::class.java)),
        decisionNotes = r.get("decision_notes", String::class.java),
        decidedAt = r.get("decided_at", OffsetDateTime::class.java)?.toString(),
    )

    private fun loadPayrollItems(runId: UUID): List<PayrollItemDto> = tx.dsl().fetch(
        """
        SELECT pi.id, pi.employee_id, e.employee_no, e.full_name, p.name AS position_name,
               pi.present_days, pi.absent_days, pi.overtime_hours,
               pi.base_salary, pi.allowances, pi.overtime_pay, pi.gross_pay,
               pi.deductions, pi.tax_withholding, pi.net_pay, pi.notes
        FROM payroll_items pi
        JOIN employees e ON e.id = pi.employee_id
        JOIN positions p ON p.id = e.position_id
        WHERE pi.payroll_run_id = ?
        ORDER BY e.employee_no ASC
        """.trimIndent(),
        runId,
    ).map { r ->
        PayrollItemDto(
            id = r.get("id", UUID::class.java).toString(),
            employeeId = r.get("employee_id", UUID::class.java).toString(),
            employeeNo = r.get("employee_no", String::class.java),
            employeeName = r.get("full_name", String::class.java),
            positionName = r.get("position_name", String::class.java),
            presentDays = r.get("present_days", Int::class.java),
            absentDays = r.get("absent_days", Int::class.java),
            overtimeHours = r.get("overtime_hours", BigDecimal::class.java).setScale(2, RoundingMode.HALF_UP).toPlainString(),
            baseSalary = Money.of(r.get("base_salary", BigDecimal::class.java)),
            allowances = Money.of(r.get("allowances", BigDecimal::class.java)),
            overtimePay = Money.of(r.get("overtime_pay", BigDecimal::class.java)),
            grossPay = Money.of(r.get("gross_pay", BigDecimal::class.java)),
            deductions = Money.of(r.get("deductions", BigDecimal::class.java)),
            taxWithholding = Money.of(r.get("tax_withholding", BigDecimal::class.java)),
            netPay = Money.of(r.get("net_pay", BigDecimal::class.java)),
            notes = r.get("notes", String::class.java),
        )
    }

    private fun mapPayrollRun(r: org.jooq.Record, items: List<PayrollItemDto>): PayrollRunDto = PayrollRunDto(
        id = r.get("id", UUID::class.java).toString(),
        payrollNo = r.get("payroll_no", String::class.java),
        branchId = r.get("branch_id", UUID::class.java).toString(),
        branchCode = r.get("branch_code", String::class.java),
        periodYear = r.get("period_year", Int::class.java),
        periodMonth = r.get("period_month", Int::class.java),
        paymentDate = r.get("payment_date", LocalDate::class.java).toString(),
        status = PayrollStatus.valueOf(r.get("status", String::class.java)),
        totalGross = Money.of(r.get("total_gross", BigDecimal::class.java)),
        totalDeductions = Money.of(r.get("total_deductions", BigDecimal::class.java)),
        totalTax = Money.of(r.get("total_tax", BigDecimal::class.java)),
        totalNet = Money.of(r.get("total_net", BigDecimal::class.java)),
        journalEntryId = r.get("journal_entry_id", UUID::class.java)?.toString(),
        notes = r.get("notes", String::class.java),
        postedAt = r.get("posted_at", OffsetDateTime::class.java)?.toString(),
        items = items,
    )

    private fun resolveBranchFilter(principal: AuthPrincipal, branchIdStr: String?): UUID? {
        if (branchIdStr.isNullOrBlank()) return null
        val id = parseUuid(branchIdStr, "branchId")
        if (!principal.canAccessBranch(id)) throw BranchAccessDeniedException()
        return id
    }

    private fun parseUuid(v: String, field: String): UUID =
        runCatching { UUID.fromString(v.trim()) }.getOrElse { throw ValidationException("$field tidak valid.") }

    private fun parseDate(v: String, field: String): LocalDate =
        runCatching { LocalDate.parse(v.trim()) }.getOrElse { throw ValidationException("$field harus format YYYY-MM-DD.") }

    private fun parseDecimal(v: String, field: String): BigDecimal =
        runCatching { BigDecimal(v.trim()) }.getOrElse { throw ValidationException("$field harus angka valid.") }

    private fun appendAudit(
        ctx: RequestContext,
        module: String,
        action: String,
        docId: String,
        after: String,
        before: String? = null,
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
}
