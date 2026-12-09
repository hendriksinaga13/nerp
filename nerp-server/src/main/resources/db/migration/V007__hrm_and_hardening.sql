-- =============================================================================
-- NERP Enterprise — Flyway Migration V007
-- Phase 7: Module 10 (Human Resource Management — Employees, Positions,
-- Employment Histories, Attendance, Leave, Performance Reviews, Payroll) &
-- Module 12 Enterprise Hardening (Encrypted Backups & Offline Sync Events)
-- =============================================================================

-- 1. Additional Payroll CoA Account & Auto-Journal Account Mappings
INSERT INTO chart_of_accounts (id, code, name, account_type, normal_balance, parent_id, is_postable) VALUES
    ('00000000-0000-4000-c000-000000002160', '2-1600', 'Hutang Pajak PPh 21 Karyawan', 'LIABILITY', 'CREDIT', '00000000-0000-4000-c000-000000002000', TRUE)
ON CONFLICT (code) DO NOTHING;

INSERT INTO account_mappings (mapping_key, description, coa_id) VALUES
    ('PAYROLL_EXPENSE',     'Beban Gaji, Tunjangan & Lembur Karyawan',  '00000000-0000-4000-c000-000000006100'),
    ('PAYROLL_TAX_PAYABLE', 'Hutang Pajak PPh 21 Karyawan',             '00000000-0000-4000-c000-000000002160')
ON CONFLICT (mapping_key) DO NOTHING;

-- 2. Module 10: Positions (Jabatan)
CREATE TABLE positions (
    id              UUID PRIMARY KEY,
    code            VARCHAR(32) NOT NULL UNIQUE,
    name            VARCHAR(150) NOT NULL,
    level_grade     INT NOT NULL DEFAULT 1 CHECK (level_grade BETWEEN 1 AND 20),
    base_salary_min NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (base_salary_min >= 0),
    base_salary_max NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (base_salary_max >= base_salary_min),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID,
    updated_by      UUID
);

-- Seed standard distribution company positions
INSERT INTO positions (id, code, name, level_grade, base_salary_min, base_salary_max) VALUES
    ('00000000-0000-4000-e000-000000000001', 'DIR',    'Direktur Operasional',  10, 20000000.0000, 45000000.0000),
    ('00000000-0000-4000-e000-000000000002', 'BM',     'Branch Manager',         8, 12000000.0000, 25000000.0000),
    ('00000000-0000-4000-e000-000000000003', 'SPV',    'Supervisor Penjualan',   6,  7500000.0000, 14000000.0000),
    ('00000000-0000-4000-e000-000000000004', 'FIN',    'Staf Keuangan & Pajak',  4,  5000000.0000,  9500000.0000),
    ('00000000-0000-4000-e000-000000000005', 'WH',     'Staf Gudang & Logistik', 3,  4200000.0000,  7500000.0000)
ON CONFLICT (code) DO NOTHING;

-- 3. Module 10: Employees (Karyawan)
CREATE TABLE employees (
    id                  UUID PRIMARY KEY,
    employee_no         VARCHAR(32) NOT NULL UNIQUE,
    full_name           VARCHAR(160) NOT NULL,
    email               VARCHAR(180),
    phone               VARCHAR(40),
    national_id         VARCHAR(40),
    branch_id           UUID NOT NULL REFERENCES branches(id),
    department_id       UUID REFERENCES departments(id),
    position_id         UUID NOT NULL REFERENCES positions(id),
    manager_id          UUID REFERENCES employees(id),
    user_id             UUID REFERENCES users(id),
    hire_date           DATE NOT NULL,
    employment_status   VARCHAR(24) NOT NULL DEFAULT 'ACTIVE'
        CHECK (employment_status IN ('ACTIVE', 'PROBATION', 'ON_LEAVE', 'RESIGNED', 'TERMINATED')),
    base_salary         NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (base_salary >= 0),
    default_allowance   NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (default_allowance >= 0),
    tax_rate_percent    NUMERIC(7, 4) NOT NULL DEFAULT 0 CHECK (tax_rate_percent BETWEEN 0 AND 50),
    bank_account_no     VARCHAR(64),
    annual_leave_quota  INT NOT NULL DEFAULT 12 CHECK (annual_leave_quota >= 0),
    version             BIGINT NOT NULL DEFAULT 0,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by          UUID,
    updated_by          UUID,
    deleted_at          TIMESTAMPTZ
);

CREATE INDEX idx_employees_branch_status ON employees (branch_id, employment_status) WHERE deleted_at IS NULL;
CREATE INDEX idx_employees_dept ON employees (department_id) WHERE deleted_at IS NULL;

-- 4. Module 10: Employment Histories (Riwayat Pekerjaan — Append-Only)
CREATE TABLE employment_histories (
    id                    UUID PRIMARY KEY,
    employee_id           UUID NOT NULL REFERENCES employees(id),
    event_type            VARCHAR(24) NOT NULL
        CHECK (event_type IN ('HIRED', 'PROMOTED', 'TRANSFERRED', 'SALARY_ADJUSTED', 'STATUS_CHANGED')),
    effective_date        DATE NOT NULL,
    previous_branch_id    UUID REFERENCES branches(id),
    new_branch_id         UUID REFERENCES branches(id),
    previous_position_id  UUID REFERENCES positions(id),
    new_position_id       UUID REFERENCES positions(id),
    previous_salary       NUMERIC(19, 4),
    new_salary            NUMERIC(19, 4),
    notes                 TEXT,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by            UUID REFERENCES users(id)
);

CREATE INDEX idx_emp_histories_emp_date ON employment_histories (employee_id, effective_date DESC);

-- 5. Module 10: Attendance Records (Kehadiran)
CREATE TABLE attendances (
    id              UUID PRIMARY KEY,
    employee_id     UUID NOT NULL REFERENCES employees(id),
    branch_id       UUID NOT NULL REFERENCES branches(id),
    work_date       DATE NOT NULL,
    status          VARCHAR(16) NOT NULL CHECK (status IN ('PRESENT', 'LATE', 'SICK', 'LEAVE', 'ABSENT')),
    check_in_time   VARCHAR(8),
    check_out_time  VARCHAR(8),
    overtime_hours  NUMERIC(7, 2) NOT NULL DEFAULT 0 CHECK (overtime_hours >= 0),
    notes           TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID REFERENCES users(id),
    CONSTRAINT uq_attendance_emp_date UNIQUE (employee_id, work_date)
);

CREATE INDEX idx_attendances_branch_date ON attendances (branch_id, work_date DESC);

-- 6. Module 10: Leave Requests (Cuti)
CREATE TABLE leave_requests (
    id              UUID PRIMARY KEY,
    employee_id     UUID NOT NULL REFERENCES employees(id),
    branch_id       UUID NOT NULL REFERENCES branches(id),
    leave_type      VARCHAR(16) NOT NULL CHECK (leave_type IN ('ANNUAL', 'SICK', 'MATERNITY', 'UNPAID', 'SPECIAL')),
    start_date      DATE NOT NULL,
    end_date        DATE NOT NULL,
    total_days      INT NOT NULL CHECK (total_days > 0),
    reason          TEXT NOT NULL,
    status          VARCHAR(16) NOT NULL DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'APPROVED', 'REJECTED', 'CANCELLED')),
    decided_by      UUID REFERENCES users(id),
    decided_at      TIMESTAMPTZ,
    decision_notes  TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID REFERENCES users(id),
    CONSTRAINT chk_leave_dates CHECK (end_date >= start_date)
);

CREATE INDEX idx_leave_requests_branch_status ON leave_requests (branch_id, status);

-- 7. Module 10: Performance Reviews (Penilaian Kinerja)
CREATE TABLE performance_reviews (
    id              UUID PRIMARY KEY,
    employee_id     UUID NOT NULL REFERENCES employees(id),
    branch_id       UUID NOT NULL REFERENCES branches(id),
    period_label    VARCHAR(32) NOT NULL,
    reviewer_id     UUID REFERENCES users(id),
    score           NUMERIC(5, 2) NOT NULL CHECK (score BETWEEN 0 AND 100),
    rating          VARCHAR(24) NOT NULL,
    strengths       TEXT,
    improvements    TEXT,
    goals           TEXT,
    reviewed_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID REFERENCES users(id)
);

CREATE INDEX idx_perf_reviews_emp ON performance_reviews (employee_id, reviewed_at DESC);

-- 8. Module 10: Payroll Runs & Items (Terintegrasi Auto-Journal Accounting)
CREATE TABLE payroll_runs (
    id               UUID PRIMARY KEY,
    payroll_no       VARCHAR(48) NOT NULL UNIQUE,
    branch_id        UUID NOT NULL REFERENCES branches(id),
    period_year      INT NOT NULL CHECK (period_year BETWEEN 2000 AND 2100),
    period_month     INT NOT NULL CHECK (period_month BETWEEN 1 AND 12),
    payment_date     DATE NOT NULL,
    payment_coa_id   UUID REFERENCES chart_of_accounts(id),
    status           VARCHAR(16) NOT NULL DEFAULT 'DRAFT' CHECK (status IN ('DRAFT', 'POSTED')),
    total_gross      NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_gross >= 0),
    total_deductions NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_deductions >= 0),
    total_tax        NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_tax >= 0),
    total_net        NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (total_net >= 0),
    journal_entry_id UUID REFERENCES journal_entries(id),
    notes            TEXT,
    created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       UUID REFERENCES users(id),
    posted_at        TIMESTAMPTZ,
    posted_by        UUID REFERENCES users(id),
    CONSTRAINT uq_payroll_branch_period UNIQUE (branch_id, period_year, period_month)
);

CREATE TABLE payroll_items (
    id               UUID PRIMARY KEY,
    payroll_run_id   UUID NOT NULL REFERENCES payroll_runs(id) ON DELETE CASCADE,
    employee_id      UUID NOT NULL REFERENCES employees(id),
    present_days     INT NOT NULL DEFAULT 0 CHECK (present_days >= 0),
    absent_days      INT NOT NULL DEFAULT 0 CHECK (absent_days >= 0),
    overtime_hours   NUMERIC(7, 2) NOT NULL DEFAULT 0 CHECK (overtime_hours >= 0),
    base_salary      NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (base_salary >= 0),
    allowances       NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (allowances >= 0),
    overtime_pay     NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (overtime_pay >= 0),
    gross_pay        NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (gross_pay >= 0),
    deductions       NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (deductions >= 0),
    tax_withholding  NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (tax_withholding >= 0),
    net_pay          NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (net_pay >= 0),
    notes            TEXT,
    CONSTRAINT uq_payroll_item_emp UNIQUE (payroll_run_id, employee_id)
);

CREATE INDEX idx_payroll_items_run ON payroll_items (payroll_run_id);

-- 9. Module 12: Encrypted Database Backup Records & Recovery Audit
CREATE TABLE backup_records (
    id                UUID PRIMARY KEY,
    backup_code       VARCHAR(48) NOT NULL UNIQUE,
    trigger_type      VARCHAR(16) NOT NULL DEFAULT 'MANUAL' CHECK (trigger_type IN ('MANUAL', 'SCHEDULED')),
    status            VARCHAR(16) NOT NULL DEFAULT 'CREATED' CHECK (status IN ('CREATED', 'VERIFIED', 'RESTORED', 'FAILED', 'EXPIRED')),
    file_path         TEXT NOT NULL,
    file_name         VARCHAR(255) NOT NULL,
    file_size_bytes   BIGINT NOT NULL DEFAULT 0 CHECK (file_size_bytes >= 0),
    sha256_checksum   CHAR(64) NOT NULL,
    encryption_alg    VARCHAR(32) NOT NULL DEFAULT 'AES-256-GCM',
    schema_version    VARCHAR(32) NOT NULL,
    table_counts_json JSONB NOT NULL DEFAULT '{}'::jsonb,
    retention_until   TIMESTAMPTZ,
    verified_at       TIMESTAMPTZ,
    restored_at       TIMESTAMPTZ,
    notes             TEXT,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID REFERENCES users(id)
);

CREATE INDEX idx_backup_records_created ON backup_records (created_at DESC);

-- 10. ADR-003: Controlled Offline Synchronization & Conflict Resolution Log
CREATE TABLE offline_sync_events (
    id                    UUID PRIMARY KEY,
    client_event_id       UUID NOT NULL,
    idempotency_key       VARCHAR(128) NOT NULL UNIQUE,
    device_id             VARCHAR(128) NOT NULL,
    branch_id             UUID NOT NULL REFERENCES branches(id),
    entity_type           VARCHAR(48) NOT NULL,
    payload_json          JSONB NOT NULL,
    status                VARCHAR(32) NOT NULL
        CHECK (status IN ('SYNCED', 'CONFLICT_REVIEW', 'REJECTED_FORBIDDEN', 'RESOLVED_DISCARDED')),
    conflict_reason       TEXT,
    server_snapshot_json  JSONB,
    resulting_document_id UUID,
    resulting_document_no VARCHAR(64),
    resolution_action     VARCHAR(48),
    resolved_by           UUID REFERENCES users(id),
    resolved_at           TIMESTAMPTZ,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by            UUID REFERENCES users(id)
);

CREATE INDEX idx_offline_sync_branch_status ON offline_sync_events (branch_id, status, created_at DESC);

-- 11. System Hardening Configurations
INSERT INTO system_configs (config_key, config_value, description) VALUES
    ('backup_retention_days', '30', 'Jumlah hari retensi file backup terenkripsi sebelum eligible purge'),
    ('backup_encryption_enabled', 'true', 'Wajibkan enkripsi AES-256-GCM pada seluruh backup database'),
    ('offline_price_tolerance_pct', '0.00', 'Toleransi selisih harga offline sebelum ditandai CONFLICT_REVIEW (0.00 = zero silent overwrite)')
ON CONFLICT (config_key) DO NOTHING;
