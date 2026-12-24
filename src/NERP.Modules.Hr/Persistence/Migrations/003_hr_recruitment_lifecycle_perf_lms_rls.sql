-- =============================================================================
-- NERP Enterprise V3 — Wave HR-3 (Pillars 8-11): Recruitment (ATS),
-- Onboarding & Offboarding (PP 35/2021), Performance Management & LMS
-- Schema: hr (10 Direct Relational Tables, Composite FKs, FORCE RLS)
-- =============================================================================

-- 1. hr.job_requisitions (Pillar 8: Recruitment / ATS)
CREATE TABLE IF NOT EXISTS hr.job_requisitions (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    department_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    position_id UUID NOT NULL,
    fiscal_year INTEGER NOT NULL,
    code VARCHAR(32) NOT NULL,
    title VARCHAR(160) NOT NULL,
    openings_count INTEGER NOT NULL CHECK (openings_count > 0),
    hired_count INTEGER NOT NULL DEFAULT 0 CHECK (hired_count >= 0),
    status VARCHAR(32) NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_job_requisitions_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_job_requisitions_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_job_requisitions_department
        FOREIGN KEY (tenant_id, department_id) REFERENCES hr.departments(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_job_requisitions_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_job_requisitions_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT
);

-- 2. hr.candidates
CREATE TABLE IF NOT EXISTS hr.candidates (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    full_name VARCHAR(200) NOT NULL,
    email VARCHAR(200) NOT NULL,
    phone_number VARCHAR(40) NULL,
    source_channel VARCHAR(64) NOT NULL,
    resume_summary TEXT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_candidates_tenant_id UNIQUE (tenant_id, id)
);

-- 3. hr.job_applications
CREATE TABLE IF NOT EXISTS hr.job_applications (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    requisition_id UUID NOT NULL,
    candidate_id UUID NOT NULL,
    stage VARCHAR(32) NOT NULL,
    interview_score NUMERIC(18,4) NULL,
    offered_salary_monthly NUMERIC(18,4) NULL,
    hired_employee_id UUID NULL,
    notes TEXT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_job_applications_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_job_applications_req_cand UNIQUE (tenant_id, requisition_id, candidate_id),
    CONSTRAINT fk_hr_job_applications_req
        FOREIGN KEY (tenant_id, requisition_id) REFERENCES hr.job_requisitions(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_job_applications_cand
        FOREIGN KEY (tenant_id, candidate_id) REFERENCES hr.candidates(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.lifecycle_templates (Pillar 9: Onboarding & Offboarding)
CREATE TABLE IF NOT EXISTS hr.lifecycle_templates (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    case_type VARCHAR(32) NOT NULL,
    default_tasks_json JSONB NOT NULL DEFAULT '[]'::jsonb,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_lifecycle_templates_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_lifecycle_templates_tenant_code UNIQUE (tenant_id, code)
);

-- 5. hr.lifecycle_cases
CREATE TABLE IF NOT EXISTS hr.lifecycle_cases (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    case_type VARCHAR(32) NOT NULL,
    status VARCHAR(32) NOT NULL,
    target_date DATE NOT NULL,
    years_of_service NUMERIC(18,4) NOT NULL DEFAULT 0,
    severance_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    service_pay_upmk_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_severance_amount NUMERIC(18,4) NOT NULL DEFAULT 0,
    iam_access_revoked BOOLEAN NOT NULL DEFAULT FALSE,
    reason TEXT NULL,
    created_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    completed_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT uq_hr_lifecycle_cases_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_lifecycle_cases_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 6. hr.lifecycle_tasks
CREATE TABLE IF NOT EXISTS hr.lifecycle_tasks (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    case_id UUID NOT NULL,
    title VARCHAR(200) NOT NULL,
    owner_role VARCHAR(64) NOT NULL,
    is_completed BOOLEAN NOT NULL DEFAULT FALSE,
    completed_by VARCHAR(128) NULL,
    completed_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT uq_hr_lifecycle_tasks_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_lifecycle_tasks_case
        FOREIGN KEY (tenant_id, case_id) REFERENCES hr.lifecycle_cases(tenant_id, id) ON DELETE RESTRICT
);

-- 7. hr.performance_cycles (Pillar 10: Performance Management)
CREATE TABLE IF NOT EXISTS hr.performance_cycles (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    status VARCHAR(32) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT ck_hr_perf_cycles_dates CHECK (end_date >= start_date),
    CONSTRAINT uq_hr_performance_cycles_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_performance_cycles_tenant_code UNIQUE (tenant_id, code)
);

-- 8. hr.performance_reviews
CREATE TABLE IF NOT EXISTS hr.performance_reviews (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    cycle_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    reviewer_username VARCHAR(128) NOT NULL,
    goals_json JSONB NOT NULL DEFAULT '[]'::jsonb,
    total_weight_percent NUMERIC(18,4) NOT NULL DEFAULT 100,
    self_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    manager_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    calibrated_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    final_rating INTEGER NOT NULL DEFAULT 3,
    status VARCHAR(32) NOT NULL,
    comments TEXT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_performance_reviews_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_performance_reviews_cycle_emp UNIQUE (tenant_id, cycle_id, employee_id),
    CONSTRAINT fk_hr_performance_reviews_cycle
        FOREIGN KEY (tenant_id, cycle_id) REFERENCES hr.performance_cycles(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_performance_reviews_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 9. hr.training_courses (Pillar 11: Learning & Development / LMS)
CREATE TABLE IF NOT EXISTS hr.training_courses (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    title VARCHAR(200) NOT NULL,
    category VARCHAR(64) NOT NULL,
    is_mandatory BOOLEAN NOT NULL DEFAULT FALSE,
    duration_hours NUMERIC(18,4) NOT NULL DEFAULT 1 CHECK (duration_hours > 0),
    passing_score NUMERIC(18,4) NOT NULL DEFAULT 70 CHECK (passing_score >= 0 AND passing_score <= 100),
    certificate_validity_months INTEGER NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_training_courses_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_training_courses_tenant_code UNIQUE (tenant_id, code)
);

-- 10. hr.training_enrollments
CREATE TABLE IF NOT EXISTS hr.training_enrollments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    course_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    status VARCHAR(32) NOT NULL,
    assessment_score NUMERIC(18,4) NULL,
    enrolled_at_utc TIMESTAMPTZ NOT NULL,
    completed_at_utc TIMESTAMPTZ NULL,
    certificate_expires_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT uq_hr_training_enrollments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_training_enrollments_course_emp UNIQUE (tenant_id, course_id, employee_id),
    CONSTRAINT fk_hr_training_enrollments_course
        FOREIGN KEY (tenant_id, course_id) REFERENCES hr.training_courses(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_training_enrollments_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'job_requisitions',
        'candidates',
        'job_applications',
        'lifecycle_templates',
        'lifecycle_cases',
        'lifecycle_tasks',
        'performance_cycles',
        'performance_reviews',
        'training_courses',
        'training_enrollments'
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

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
        REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app;
    END IF;
END $$;
