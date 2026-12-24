-- =============================================================================
-- NERP Enterprise V3 — Wave HR-1 (Pillars 1-5): Core HRIS, Multi-Territory,
-- Workforce Management, Time & Attendance, Absence & Leave Management
-- Schema: hr (14 Direct Relational Tables, Composite Tenant FKs, FORCE RLS)
-- =============================================================================

CREATE SCHEMA IF NOT EXISTS hr;

-- 1. hr.territories (Pillar 2: Multi-Territory Workforce Management)
CREATE TABLE IF NOT EXISTS hr.territories (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    country_code VARCHAR(8) NOT NULL,
    region_name VARCHAR(128) NOT NULL,
    currency_code VARCHAR(8) NOT NULL,
    time_zone_id VARCHAR(64) NOT NULL,
    minimum_wage_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (minimum_wage_monthly >= 0),
    standard_weekly_hours NUMERIC(18,4) NOT NULL DEFAULT 40 CHECK (standard_weekly_hours > 0),
    overtime_divisor NUMERIC(18,4) NOT NULL DEFAULT 173 CHECK (overtime_divisor > 0),
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_territories_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_territories_tenant_code UNIQUE (tenant_id, code)
);

-- 2. hr.territory_holidays
CREATE TABLE IF NOT EXISTS hr.territory_holidays (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    holiday_date DATE NOT NULL,
    name VARCHAR(160) NOT NULL,
    is_national BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_territory_holidays_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_territory_holidays_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_territory_holidays_tenant_territory_date
    ON hr.territory_holidays (tenant_id, territory_id, holiday_date);

-- 3. hr.departments (Pillar 1: HR Database / Core HRIS)
CREATE TABLE IF NOT EXISTS hr.departments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NULL,
    parent_department_id UUID NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    cost_center_code VARCHAR(32) NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_departments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_departments_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_departments_parent
        FOREIGN KEY (tenant_id, parent_department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.job_positions
CREATE TABLE IF NOT EXISTS hr.job_positions (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    department_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    title VARCHAR(160) NOT NULL,
    grade_level VARCHAR(32) NOT NULL,
    min_salary_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (min_salary_monthly >= 0),
    max_salary_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (max_salary_monthly >= min_salary_monthly),
    is_critical_role BOOLEAN NOT NULL DEFAULT FALSE,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_job_positions_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_job_positions_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_job_positions_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT
);

-- 5. hr.work_shifts (Pillar 3 & 4)
CREATE TABLE IF NOT EXISTS hr.work_shifts (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(128) NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NOT NULL,
    break_minutes INTEGER NOT NULL DEFAULT 60 CHECK (break_minutes >= 0),
    grace_late_minutes INTEGER NOT NULL DEFAULT 10 CHECK (grace_late_minutes >= 0),
    is_overnight BOOLEAN NOT NULL DEFAULT FALSE,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_work_shifts_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_work_shifts_tenant_code UNIQUE (tenant_id, code)
);

-- 6. hr.employees
CREATE TABLE IF NOT EXISTS hr.employees (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NULL,
    branch_id UUID NULL,
    territory_id UUID NOT NULL,
    department_id UUID NOT NULL,
    position_id UUID NOT NULL,
    manager_employee_id UUID NULL,
    default_shift_id UUID NULL,
    linked_user_id UUID NULL,
    employee_code VARCHAR(32) NOT NULL,
    full_name VARCHAR(200) NOT NULL,
    work_email VARCHAR(200) NOT NULL,
    phone_number VARCHAR(40) NULL,
    date_of_birth DATE NOT NULL,
    hire_date DATE NOT NULL,
    termination_date DATE NULL,
    employment_type VARCHAR(32) NOT NULL,
    status VARCHAR(32) NOT NULL,
    ptkp_status VARCHAR(16) NOT NULL,
    base_salary_monthly NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (base_salary_monthly >= 0),
    currency_code VARCHAR(8) NOT NULL,
    nik VARCHAR(64) NULL,
    npwp VARCHAR(64) NULL,
    bpjs_kesehatan_no VARCHAR(64) NULL,
    bpjs_ketenagakerjaan_no VARCHAR(64) NULL,
    bank_name VARCHAR(100) NULL,
    bank_account_no VARCHAR(64) NULL,
    version BIGINT NOT NULL DEFAULT 1,
    created_at_utc TIMESTAMPTZ NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    CONSTRAINT uq_hr_employees_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_employees_tenant_code UNIQUE (tenant_id, employee_code),
    CONSTRAINT fk_hr_employees_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_manager
        FOREIGN KEY (tenant_id, manager_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employees_shift
        FOREIGN KEY (tenant_id, default_shift_id) REFERENCES hr.work_shifts(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_employees_tenant_dept_status
    ON hr.employees (tenant_id, department_id, status);

-- 7. hr.employee_assignments
CREATE TABLE IF NOT EXISTS hr.employee_assignments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    effective_date DATE NOT NULL,
    territory_id UUID NOT NULL,
    department_id UUID NOT NULL,
    position_id UUID NOT NULL,
    branch_id UUID NULL,
    new_base_salary_monthly NUMERIC(18,4) NOT NULL CHECK (new_base_salary_monthly >= 0),
    change_type VARCHAR(32) NOT NULL,
    reason TEXT NOT NULL,
    recorded_by VARCHAR(128) NOT NULL,
    recorded_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_employee_assignments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_employee_assignments_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employee_assignments_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employee_assignments_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_employee_assignments_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT
);

-- 8. hr.headcount_budgets (Pillar 3: Workforce Management)
CREATE TABLE IF NOT EXISTS hr.headcount_budgets (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NULL,
    department_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    fiscal_year INTEGER NOT NULL,
    approved_headcount INTEGER NOT NULL CHECK (approved_headcount > 0),
    annual_budget_amount NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (annual_budget_amount >= 0),
    currency_code VARCHAR(8) NOT NULL,
    notes TEXT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    CONSTRAINT uq_hr_headcount_budgets_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_headcount_budgets_scope UNIQUE (tenant_id, department_id, territory_id, fiscal_year),
    CONSTRAINT fk_hr_headcount_budgets_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_headcount_budgets_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);

-- 9. hr.shift_rosters
CREATE TABLE IF NOT EXISTS hr.shift_rosters (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    shift_id UUID NOT NULL,
    roster_date DATE NOT NULL,
    swapped_with_employee_id UUID NULL,
    swap_reason TEXT NULL,
    assigned_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_shift_rosters_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_shift_rosters_emp_date UNIQUE (tenant_id, employee_id, roster_date),
    CONSTRAINT fk_hr_shift_rosters_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_shift_rosters_shift
        FOREIGN KEY (tenant_id, shift_id) REFERENCES hr.work_shifts(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_shift_rosters_swapped_emp
        FOREIGN KEY (tenant_id, swapped_with_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 10. hr.attendance_records (Pillar 4: Time & Attendance)
CREATE TABLE IF NOT EXISTS hr.attendance_records (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    shift_id UUID NULL,
    work_date DATE NOT NULL,
    check_in_at_utc TIMESTAMPTZ NULL,
    check_out_at_utc TIMESTAMPTZ NULL,
    late_minutes NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (late_minutes >= 0),
    worked_hours NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (worked_hours >= 0),
    overtime_hours NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (overtime_hours >= 0),
    status VARCHAR(32) NOT NULL,
    notes TEXT NULL,
    recorded_by VARCHAR(128) NOT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_attendance_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_attendance_emp_date UNIQUE (tenant_id, employee_id, work_date),
    CONSTRAINT fk_hr_attendance_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_attendance_shift
        FOREIGN KEY (tenant_id, shift_id) REFERENCES hr.work_shifts(tenant_id, id) ON DELETE RESTRICT
);

-- 11. hr.overtime_requests
CREATE TABLE IF NOT EXISTS hr.overtime_requests (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    work_date DATE NOT NULL,
    requested_hours NUMERIC(18,4) NOT NULL CHECK (requested_hours > 0),
    reason TEXT NOT NULL,
    status VARCHAR(32) NOT NULL,
    requested_by VARCHAR(128) NOT NULL,
    requested_at_utc TIMESTAMPTZ NOT NULL,
    decided_by VARCHAR(128) NULL,
    decided_at_utc TIMESTAMPTZ NULL,
    decision_notes TEXT NULL,
    CONSTRAINT uq_hr_overtime_requests_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_overtime_requests_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 12. hr.leave_types (Pillar 5: Absence & Leave Management)
CREATE TABLE IF NOT EXISTS hr.leave_types (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(128) NOT NULL,
    is_paid BOOLEAN NOT NULL DEFAULT TRUE,
    default_annual_days NUMERIC(18,4) NOT NULL DEFAULT 12 CHECK (default_annual_days >= 0),
    max_carry_over_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (max_carry_over_days >= 0),
    requires_attachment BOOLEAN NOT NULL DEFAULT FALSE,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_leave_types_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_leave_types_tenant_code UNIQUE (tenant_id, code)
);

-- 13. hr.leave_balances
CREATE TABLE IF NOT EXISTS hr.leave_balances (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    leave_type_id UUID NOT NULL,
    year INTEGER NOT NULL,
    entitled_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (entitled_days >= 0),
    carried_over_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (carried_over_days >= 0),
    taken_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (taken_days >= 0),
    pending_days NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (pending_days >= 0),
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_leave_balances_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_leave_balances_emp_type_year UNIQUE (tenant_id, employee_id, leave_type_id, year),
    CONSTRAINT fk_hr_leave_balances_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_leave_balances_leave_type
        FOREIGN KEY (tenant_id, leave_type_id) REFERENCES hr.leave_types(tenant_id, id) ON DELETE RESTRICT
);

-- 14. hr.leave_requests
CREATE TABLE IF NOT EXISTS hr.leave_requests (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    leave_type_id UUID NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    requested_days NUMERIC(18,4) NOT NULL CHECK (requested_days > 0),
    reason TEXT NOT NULL,
    status VARCHAR(32) NOT NULL,
    requested_by VARCHAR(128) NOT NULL,
    requested_at_utc TIMESTAMPTZ NOT NULL,
    decided_by VARCHAR(128) NULL,
    decided_at_utc TIMESTAMPTZ NULL,
    decision_notes TEXT NULL,
    CONSTRAINT ck_hr_leave_requests_dates CHECK (end_date >= start_date),
    CONSTRAINT uq_hr_leave_requests_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_leave_requests_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_leave_requests_leave_type
        FOREIGN KEY (tenant_id, leave_type_id) REFERENCES hr.leave_types(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_leave_requests_tenant_emp_dates
    ON hr.leave_requests (tenant_id, employee_id, start_date, end_date);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'territories',
        'territory_holidays',
        'departments',
        'job_positions',
        'work_shifts',
        'employees',
        'employee_assignments',
        'headcount_budgets',
        'shift_rosters',
        'attendance_records',
        'overtime_requests',
        'leave_types',
        'leave_balances',
        'leave_requests'
    ]
    LOOP
        EXECUTE format('ALTER TABLE hr.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE hr.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS p_tenant_isolation ON hr.%I;', tbl);
        EXECUTE format(
            'CREATE POLICY p_tenant_isolation ON hr.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl
        );
    END LOOP;
END $$;

-- Idempotent least-privilege grant when nerp_app role already exists
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
    END IF;
END $$;
