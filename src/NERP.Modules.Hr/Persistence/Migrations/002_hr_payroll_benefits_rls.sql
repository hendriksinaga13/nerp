-- =============================================================================
-- NERP Enterprise V3 — Wave HR-2 (Pillars 6-7): Benefits Administration &
-- Multi-Territory Payroll (BPJS Kesehatan/TK, PPh 21 TER A/B/C, Auto-GL)
-- Schema: hr (6 Direct Relational Tables, Composite FKs, FORCE RLS, Append-Only payroll_items)
-- =============================================================================

-- 1. hr.benefit_plans (Pillar 6: Benefits Administration)
CREATE TABLE IF NOT EXISTS hr.benefit_plans (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    plan_type VARCHAR(32) NOT NULL,
    employer_monthly_contribution NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (employer_monthly_contribution >= 0),
    employee_monthly_contribution NUMERIC(18,4) NOT NULL DEFAULT 0 CHECK (employee_monthly_contribution >= 0),
    is_taxable BOOLEAN NOT NULL DEFAULT TRUE,
    currency_code VARCHAR(8) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_benefit_plans_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_benefit_plans_tenant_code UNIQUE (tenant_id, code)
);

-- 2. hr.employee_benefit_enrollments
CREATE TABLE IF NOT EXISTS hr.employee_benefit_enrollments (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    benefit_plan_id UUID NOT NULL,
    effective_from DATE NOT NULL,
    effective_to DATE NULL,
    dependent_count INTEGER NOT NULL DEFAULT 0 CHECK (dependent_count >= 0),
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    created_by VARCHAR(128) NOT NULL,
    CONSTRAINT uq_hr_emp_benefit_enrollments_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_hr_emp_benefit_enrollments_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_emp_benefit_enrollments_plan
        FOREIGN KEY (tenant_id, benefit_plan_id) REFERENCES hr.benefit_plans(tenant_id, id) ON DELETE RESTRICT
);

-- 3. hr.payroll_policies (Pillar 7: Multi-Territory Payroll)
CREATE TABLE IF NOT EXISTS hr.payroll_policies (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    code VARCHAR(32) NOT NULL,
    name VARCHAR(160) NOT NULL,
    bpjs_kes_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.04,
    bpjs_kes_employee_rate NUMERIC(18,4) NOT NULL DEFAULT 0.01,
    bpjs_kes_salary_cap NUMERIC(18,4) NOT NULL DEFAULT 12000000,
    bpjs_jht_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.037,
    bpjs_jht_employee_rate NUMERIC(18,4) NOT NULL DEFAULT 0.02,
    bpjs_jp_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.02,
    bpjs_jp_employee_rate NUMERIC(18,4) NOT NULL DEFAULT 0.01,
    bpjs_jp_salary_cap NUMERIC(18,4) NOT NULL DEFAULT 10547400,
    bpjs_jkk_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.0024,
    bpjs_jkm_employer_rate NUMERIC(18,4) NOT NULL DEFAULT 0.0030,
    overtime_first_hour_multiplier NUMERIC(18,4) NOT NULL DEFAULT 1.5,
    overtime_subsequent_multiplier NUMERIC(18,4) NOT NULL DEFAULT 2.0,
    enable_pph21_ter BOOLEAN NOT NULL DEFAULT TRUE,
    salary_expense_account_code VARCHAR(32) NOT NULL,
    bpjs_company_expense_account_code VARCHAR(32) NOT NULL,
    pph21_payable_account_code VARCHAR(32) NOT NULL,
    bpjs_payable_account_code VARCHAR(32) NOT NULL,
    net_salary_payable_account_code VARCHAR(32) NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_payroll_policies_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_payroll_policies_tenant_code UNIQUE (tenant_id, code),
    CONSTRAINT fk_hr_payroll_policies_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT
);

-- 4. hr.pph21_ter_brackets (Optional Tenant Override Brackets for PP 58/2023 TER A/B/C)
CREATE TABLE IF NOT EXISTS hr.pph21_ter_brackets (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    ter_category VARCHAR(8) NOT NULL,
    min_gross_monthly NUMERIC(18,4) NOT NULL CHECK (min_gross_monthly >= 0),
    max_gross_monthly NUMERIC(18,4) NULL,
    tax_rate_percent NUMERIC(18,4) NOT NULL CHECK (tax_rate_percent >= 0 AND tax_rate_percent <= 100),
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_pph21_ter_brackets_tenant_id UNIQUE (tenant_id, id)
);

-- 5. hr.payroll_runs
CREATE TABLE IF NOT EXISTS hr.payroll_runs (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    territory_id UUID NOT NULL,
    policy_id UUID NOT NULL,
    period_code VARCHAR(16) NOT NULL,
    period_start DATE NOT NULL,
    period_end DATE NOT NULL,
    currency_code VARCHAR(8) NOT NULL,
    status VARCHAR(32) NOT NULL,
    employee_count INTEGER NOT NULL DEFAULT 0,
    total_gross_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_overtime_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_benefit_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_benefit_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bpjs_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_bpjs_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_pph21_tax NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_net_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    finance_journal_entry_id UUID NULL,
    calculated_by VARCHAR(128) NOT NULL,
    calculated_at_utc TIMESTAMPTZ NOT NULL,
    approved_by VARCHAR(128) NULL,
    approved_at_utc TIMESTAMPTZ NULL,
    CONSTRAINT ck_hr_payroll_runs_dates CHECK (period_end >= period_start),
    CONSTRAINT uq_hr_payroll_runs_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_payroll_runs_scope UNIQUE (tenant_id, legal_entity_id, territory_id, period_code),
    CONSTRAINT fk_hr_payroll_runs_territory
        FOREIGN KEY (tenant_id, territory_id) REFERENCES hr.territories(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_payroll_runs_policy
        FOREIGN KEY (tenant_id, policy_id) REFERENCES hr.payroll_policies(tenant_id, id) ON DELETE RESTRICT
);

-- 6. hr.payroll_items (Immutable / Append-Only — REVOKE UPDATE, DELETE FROM nerp_app)
CREATE TABLE IF NOT EXISTS hr.payroll_items (
    id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    payroll_run_id UUID NOT NULL,
    employee_id UUID NOT NULL,
    employee_code VARCHAR(32) NOT NULL,
    employee_name VARCHAR(200) NOT NULL,
    ptkp_status VARCHAR(16) NOT NULL,
    base_salary NUMERIC(18,4) NOT NULL DEFAULT 0,
    overtime_hours NUMERIC(18,4) NOT NULL DEFAULT 0,
    overtime_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    unpaid_leave_days NUMERIC(18,4) NOT NULL DEFAULT 0,
    unpaid_leave_deduction NUMERIC(18,4) NOT NULL DEFAULT 0,
    taxable_benefits NUMERIC(18,4) NOT NULL DEFAULT 0,
    non_taxable_benefits NUMERIC(18,4) NOT NULL DEFAULT 0,
    gross_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_kes_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_kes_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_tk_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    bpjs_tk_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    benefit_employer NUMERIC(18,4) NOT NULL DEFAULT 0,
    benefit_employee NUMERIC(18,4) NOT NULL DEFAULT 0,
    pph21_ter_category VARCHAR(8) NOT NULL,
    pph21_ter_rate_percent NUMERIC(18,4) NOT NULL DEFAULT 0,
    pph21_tax NUMERIC(18,4) NOT NULL DEFAULT 0,
    total_deductions NUMERIC(18,4) NOT NULL DEFAULT 0,
    net_take_home_pay NUMERIC(18,4) NOT NULL DEFAULT 0,
    created_at_utc TIMESTAMPTZ NOT NULL,
    CONSTRAINT uq_hr_payroll_items_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_hr_payroll_items_run_emp UNIQUE (tenant_id, payroll_run_id, employee_id),
    CONSTRAINT fk_hr_payroll_items_run
        FOREIGN KEY (tenant_id, payroll_run_id) REFERENCES hr.payroll_runs(tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_hr_payroll_items_employee
        FOREIGN KEY (tenant_id, employee_id) REFERENCES hr.employees(tenant_id, id) ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS ix_hr_payroll_items_tenant_run
    ON hr.payroll_items (tenant_id, payroll_run_id);

-- =============================================================================
-- Universal Fail-Closed Row-Level Security (FORCE ROW LEVEL SECURITY)
-- =============================================================================
DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'benefit_plans',
        'employee_benefit_enrollments',
        'payroll_policies',
        'pph21_ter_brackets',
        'payroll_runs',
        'payroll_items'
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

-- Idempotent least-privilege grants + immutable payroll_items enforcement
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA hr TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA hr TO nerp_app;
        REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app;
    END IF;
END $$;
