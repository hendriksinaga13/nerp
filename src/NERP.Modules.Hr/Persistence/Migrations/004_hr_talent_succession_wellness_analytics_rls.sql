-- =============================================================================
-- NERP Enterprise V3 — Wave HR-4 (Pillars 12-15): Talent Management (9-Box),
-- Succession Planning, Employee Wellness (Strictly Anonymous Pulse) & HR Analytics
-- Schema: hr (8 Direct Relational Tables, Composite FKs, FORCE RLS)
-- =============================================================================

-- 1. hr.employee_skills (Pillar 12: Talent Management)
CREATE TABLE IF NOT EXISTS hr.employee_skills (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    skill_name VARCHAR(128) NOT NULL,
    proficiency_level INTEGER NOT NULL CHECK (proficiency_level BETWEEN 1 AND 5),
    verified_by VARCHAR(128) NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_employee_skills_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_employee_skills_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 2. hr.talent_profiles (9-Box Grid, HiPo, Flight Risk, IDP)
CREATE TABLE IF NOT EXISTS hr.talent_profiles (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    performance_tier VARCHAR(16) NOT NULL,
    potential_tier VARCHAR(16) NOT NULL,
    nine_box_label VARCHAR(64) NOT NULL,
    is_hipo BOOLEAN NOT NULL DEFAULT FALSE,
    flight_risk VARCHAR(16) NOT NULL,
    idp_summary TEXT NULL,
    assessed_by VARCHAR(128) NOT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_talent_profiles_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_talent_profiles_emp UNIQUE (tenant_id, employee_id),
    CONSTRAINT fk_hr_talent_profiles_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 3. hr.key_position_plans (Pillar 13: Succession Planning)
CREATE TABLE IF NOT EXISTS hr.key_position_plans (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    position_id UUID NOT NULL,
    criticality VARCHAR(16) NOT NULL,
    incumbent_employee_id UUID NULL,
    bench_strength_status VARCHAR(32) NOT NULL,
    review_date DATE NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_key_position_plans_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_key_position_plans_position
        FOREIGN KEY (tenant_id, position_id) REFERENCES hr.job_positions(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_key_position_plans_incumbent
        FOREIGN KEY (tenant_id, incumbent_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.succession_candidates
CREATE TABLE IF NOT EXISTS hr.succession_candidates (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    key_position_plan_id UUID NOT NULL,
    candidate_employee_id UUID NOT NULL,
    readiness VARCHAR(32) NOT NULL,
    is_emergency_backup BOOLEAN NOT NULL DEFAULT FALSE,
    development_notes TEXT NULL,
    updated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_succession_candidates_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_succession_candidates_plan_emp UNIQUE (tenant_id, key_position_plan_id, candidate_employee_id),
    CONSTRAINT fk_hr_succession_candidates_plan
        FOREIGN KEY (tenant_id, key_position_plan_id) REFERENCES hr.key_position_plans(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_succession_candidates_emp
        FOREIGN KEY (tenant_id, candidate_employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 5. hr.wellness_programs (Pillar 14: Employee Wellness)
CREATE TABLE IF NOT EXISTS hr.wellness_programs (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    category VARCHAR(64) NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    budget_amount NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (budget_amount >= 0),
    currency_code VARCHAR(8) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT ck_hr_wellness_programs_dates CHECK (end_date >= start_date),
    CONSTRAINT uq_hr_wellness_programs_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_wellness_programs_tenant_code UNIQUE (tenant_id, code)
);

-- 6. hr.wellness_checkups (MCU Fit-to-Work)
CREATE TABLE IF NOT EXISTS hr.wellness_checkups (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    checkup_date DATE NOT NULL,
    fit_to_work_status VARCHAR(32) NOT NULL,
    provider_name VARCHAR(160) NOT NULL,
    medical_diagnosis_note TEXT NULL,
    recorded_by VARCHAR(128) NOT NULL,
    recorded_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_wellness_checkups_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_wellness_checkups_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);

-- 7. hr.wellness_pulse_responses (STRICTLY ANONYMOUS — intentionally omits employee_id / user_id)
CREATE TABLE IF NOT EXISTS hr.wellness_pulse_responses (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    survey_period VARCHAR(16) NOT NULL,
    department_code VARCHAR(32) NOT NULL,
    territory_code VARCHAR(32) NOT NULL,
    wellbeing_score INTEGER NOT NULL CHECK (wellbeing_score BETWEEN 1 AND 5),
    workload_score INTEGER NOT NULL CHECK (workload_score BETWEEN 1 AND 5),
    anonymous_comment TEXT NULL,
    submitted_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_wellness_pulse_tenant_id UNIQUE (tenant_id, id)
);

-- 8. hr.hr_analytics_snapshots (Pillar 15: Governed HR Analytics + SHA-256 Lineage)
CREATE TABLE IF NOT EXISTS hr.hr_analytics_snapshots (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    period_code VARCHAR(16) NOT NULL,
    territory_id UUID NULL,
    active_headcount INTEGER NOT NULL DEFAULT 0,
    new_hires_count INTEGER NOT NULL DEFAULT 0,
    terminations_count INTEGER NOT NULL DEFAULT 0,
    turnover_rate_percent NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_payroll_gross NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_pph21_tax NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bpjs_contribution NUMERIC(18,4) NOT NULL DEFAULT 0,
    avg_wellbeing_score NUMERIC(18,4) NOT NULL DEFAULT 0,
    overtime_fatigue_count INTEGER NOT NULL DEFAULT 0,
    content_sha256 VARCHAR(64) NOT NULL,
    generated_by VARCHAR(128) NOT NULL,
    generated_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_analytics_snapshots_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_analytics_snapshots_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'employee_skills',
        'talent_profiles',
        'key_position_plans',
        'succession_candidates',
        'wellness_programs',
        'wellness_checkups',
        'wellness_pulse_responses',
        'hr_analytics_snapshots'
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
