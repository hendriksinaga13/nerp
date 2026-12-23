-- =============================================================================
-- NERP Enterprise — Flyway Migration V006
-- Modules 01, 09, 11: Sales Targets, Visit Logs (EC/OA/Strike Rate),
-- Scheduled Reports (Quartz), Report Execution Logs, & Alert Threshold Config
-- =============================================================================

CREATE TABLE sales_targets (
    id           UUID PRIMARY KEY,
    fiscal_year  INT NOT NULL CHECK (fiscal_year BETWEEN 2000 AND 2100),
    period_month INT NOT NULL CHECK (period_month BETWEEN 1 AND 12),
    branch_id    UUID NOT NULL REFERENCES branches(id),
    salesman_id  UUID REFERENCES salesmen(id),
    division_id  UUID REFERENCES divisions(id),
    target_omzet NUMERIC(19, 4) NOT NULL DEFAULT 0 CHECK (target_omzet >= 0),
    target_ec    INT NOT NULL DEFAULT 0 CHECK (target_ec >= 0),
    target_oa    INT NOT NULL DEFAULT 0 CHECK (target_oa >= 0),
    target_visits INT NOT NULL DEFAULT 0 CHECK (target_visits >= 0),
    created_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by   UUID REFERENCES users(id)
);

CREATE INDEX idx_sales_targets_period_branch ON sales_targets (fiscal_year, period_month, branch_id);
CREATE UNIQUE INDEX uq_sales_targets_scope
    ON sales_targets (
        fiscal_year,
        period_month,
        branch_id,
        COALESCE(salesman_id, '00000000-0000-0000-0000-000000000000'::uuid),
        COALESCE(division_id, '00000000-0000-0000-0000-000000000000'::uuid)
    );

CREATE TABLE sales_visit_logs (
    id                UUID PRIMARY KEY,
    branch_id         UUID NOT NULL REFERENCES branches(id),
    salesman_id       UUID NOT NULL REFERENCES salesmen(id),
    customer_id       UUID NOT NULL REFERENCES customers(id),
    visit_date        DATE NOT NULL,
    is_effective_call BOOLEAN NOT NULL DEFAULT FALSE,
    sales_order_id    UUID REFERENCES sales_orders(id),
    notes             TEXT,
    created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        UUID REFERENCES users(id)
);

CREATE INDEX idx_sales_visit_logs_salesman_date ON sales_visit_logs (salesman_id, visit_date DESC);

CREATE TABLE scheduled_reports (
    id               UUID PRIMARY KEY,
    name             VARCHAR(160) NOT NULL,
    report_type      VARCHAR(48) NOT NULL,
    export_format    VARCHAR(16) NOT NULL CHECK (export_format IN ('EXCEL', 'PDF')),
    cron_expression  VARCHAR(64) NOT NULL,
    branch_id        UUID REFERENCES branches(id),
    recipient_emails TEXT NOT NULL,
    is_active        BOOLEAN NOT NULL DEFAULT TRUE,
    last_run_at      TIMESTAMPTZ,
    last_status      VARCHAR(32),
    created_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by       UUID REFERENCES users(id)
);

CREATE TABLE report_execution_logs (
    id                  UUID PRIMARY KEY,
    scheduled_report_id UUID REFERENCES scheduled_reports(id) ON DELETE SET NULL,
    report_type         VARCHAR(48) NOT NULL,
    export_format       VARCHAR(16) NOT NULL CHECK (export_format IN ('EXCEL', 'PDF')),
    executed_at         TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    row_count           INT NOT NULL DEFAULT 0,
    file_size_bytes     BIGINT NOT NULL DEFAULT 0,
    status              VARCHAR(32) NOT NULL CHECK (status IN ('SUCCESS', 'FAILED')),
    error_message       TEXT,
    executed_by         UUID REFERENCES users(id)
);

CREATE INDEX idx_report_exec_logs_time ON report_execution_logs (executed_at DESC);

-- Alert configuration defaults
INSERT INTO system_configs (config_key, config_value, description) VALUES
    ('alert_near_expiry_days', '30', 'Jumlah hari sebelum kedaluwarsa untuk memunculkan peringatan batch mendekati expired'),
    ('alert_credit_utilization_pct', '80', 'Persentase utilisasi limit kredit pelanggan yang memunculkan peringatan risiko kredit')
ON CONFLICT (config_key) DO NOTHING;
