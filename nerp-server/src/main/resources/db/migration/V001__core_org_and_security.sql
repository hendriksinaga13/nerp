-- =============================================================================
-- NERP Enterprise — V001: Core Organization, Security, RBAC, Audit & Sequencing
-- Target Database: PostgreSQL 16+
-- =============================================================================

CREATE TABLE branches (
    id              UUID PRIMARY KEY,
    code            VARCHAR(32) NOT NULL UNIQUE,
    name            VARCHAR(150) NOT NULL,
    address         TEXT,
    phone           VARCHAR(40),
    is_head_office  BOOLEAN NOT NULL DEFAULT FALSE,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID,
    updated_by      UUID,
    deleted_at      TIMESTAMPTZ
);

CREATE INDEX idx_branches_active ON branches (is_active) WHERE deleted_at IS NULL;

CREATE TABLE departments (
    id              UUID PRIMARY KEY,
    branch_id       UUID NOT NULL REFERENCES branches(id),
    code            VARCHAR(32) NOT NULL,
    name            VARCHAR(150) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    version         BIGINT NOT NULL DEFAULT 0,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by      UUID,
    updated_by      UUID,
    deleted_at      TIMESTAMPTZ,
    CONSTRAINT uq_departments_branch_code UNIQUE (branch_id, code)
);

CREATE TABLE users (
    id                    UUID PRIMARY KEY,
    username              VARCHAR(64) NOT NULL UNIQUE,
    full_name             VARCHAR(150) NOT NULL,
    email                 VARCHAR(180) NOT NULL UNIQUE,
    password_hash         TEXT NOT NULL,
    is_active             BOOLEAN NOT NULL DEFAULT TRUE,
    is_super_admin        BOOLEAN NOT NULL DEFAULT FALSE,
    failed_login_attempts INT NOT NULL DEFAULT 0 CHECK (failed_login_attempts >= 0),
    locked_until          TIMESTAMPTZ,
    last_login_at         TIMESTAMPTZ,
    version               BIGINT NOT NULL DEFAULT 0,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at            TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by            UUID,
    updated_by            UUID,
    deleted_at            TIMESTAMPTZ
);

CREATE INDEX idx_users_username_active ON users (username) WHERE deleted_at IS NULL;

CREATE TABLE roles (
    id          UUID PRIMARY KEY,
    code        VARCHAR(64) NOT NULL UNIQUE,
    name        VARCHAR(120) NOT NULL,
    description TEXT,
    is_system   BOOLEAN NOT NULL DEFAULT FALSE,
    version     BIGINT NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by  UUID,
    updated_by  UUID
);

CREATE TABLE permissions (
    id          UUID PRIMARY KEY,
    code        VARCHAR(100) NOT NULL UNIQUE,
    module      VARCHAR(40) NOT NULL,
    description TEXT NOT NULL
);

CREATE INDEX idx_permissions_module ON permissions (module);

CREATE TABLE role_permissions (
    role_id       UUID NOT NULL REFERENCES roles(id) ON DELETE CASCADE,
    permission_id UUID NOT NULL REFERENCES permissions(id) ON DELETE CASCADE,
    PRIMARY KEY (role_id, permission_id)
);

CREATE TABLE user_roles (
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    role_id UUID NOT NULL REFERENCES roles(id) ON DELETE CASCADE,
    PRIMARY KEY (user_id, role_id)
);

CREATE TABLE user_branch_access (
    user_id    UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    branch_id  UUID NOT NULL REFERENCES branches(id) ON DELETE CASCADE,
    is_default BOOLEAN NOT NULL DEFAULT FALSE,
    PRIMARY KEY (user_id, branch_id)
);

CREATE INDEX idx_user_branch_access_branch ON user_branch_access (branch_id);

CREATE TABLE refresh_tokens (
    id                 UUID PRIMARY KEY,
    user_id            UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    family_id          UUID NOT NULL,
    token_hash         CHAR(64) NOT NULL UNIQUE,
    issued_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at         TIMESTAMPTZ NOT NULL,
    revoked_at         TIMESTAMPTZ,
    replaced_by_id     UUID REFERENCES refresh_tokens(id),
    ip_address         VARCHAR(64),
    device_fingerprint VARCHAR(128)
);

CREATE INDEX idx_refresh_tokens_user_family ON refresh_tokens (user_id, family_id);
CREATE INDEX idx_refresh_tokens_expires ON refresh_tokens (expires_at);

CREATE TABLE login_histories (
    id                 UUID PRIMARY KEY,
    user_id            UUID REFERENCES users(id) ON DELETE SET NULL,
    username           VARCHAR(64) NOT NULL,
    event_type         VARCHAR(32) NOT NULL,
    success            BOOLEAN NOT NULL,
    ip_address         VARCHAR(64),
    device_fingerprint VARCHAR(128),
    device_name        VARCHAR(128),
    failure_reason     TEXT,
    occurred_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_login_histories_user_time ON login_histories (user_id, occurred_at DESC);

-- Immutable Audit Log Table (Append-Only)
CREATE TABLE audit_logs (
    id           UUID PRIMARY KEY,
    occurred_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    user_id      UUID REFERENCES users(id) ON DELETE SET NULL,
    username     VARCHAR(64),
    ip_address   VARCHAR(64),
    session_id   VARCHAR(128),
    module       VARCHAR(64) NOT NULL,
    action       VARCHAR(64) NOT NULL,
    document_id  VARCHAR(128),
    before_value JSONB,
    after_value  JSONB,
    result       VARCHAR(32) NOT NULL
);

CREATE INDEX idx_audit_logs_module_doc ON audit_logs (module, document_id);
CREATE INDEX idx_audit_logs_occurred_at ON audit_logs (occurred_at DESC);
CREATE INDEX idx_audit_logs_user ON audit_logs (user_id, occurred_at DESC);

CREATE OR REPLACE FUNCTION prevent_audit_log_mutation()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'audit_logs is append-only and cannot be modified or deleted';
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_audit_logs_immutable
BEFORE UPDATE OR DELETE ON audit_logs
FOR EACH ROW EXECUTE FUNCTION prevent_audit_log_mutation();

-- Atomic Branch-Scoped Document Numbering (never COUNT(*))
CREATE TABLE document_sequences (
    branch_id  UUID NOT NULL REFERENCES branches(id),
    doc_type   VARCHAR(24) NOT NULL,
    period_ym  CHAR(6) NOT NULL CHECK (period_ym ~ '^[0-9]{6}$'),
    last_seq   BIGINT NOT NULL DEFAULT 0 CHECK (last_seq >= 0),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (branch_id, doc_type, period_ym)
);

-- Idempotency Key Store for financial/stock mutations & offline sync retries
CREATE TABLE idempotency_keys (
    idempotency_key VARCHAR(128) PRIMARY KEY,
    user_id         UUID REFERENCES users(id),
    endpoint        VARCHAR(200) NOT NULL,
    request_hash    CHAR(64) NOT NULL,
    response_status INT NOT NULL,
    response_body   JSONB NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at      TIMESTAMPTZ NOT NULL
);

CREATE INDEX idx_idempotency_keys_expires ON idempotency_keys (expires_at);

CREATE TABLE system_configs (
    config_key   VARCHAR(100) PRIMARY KEY,
    config_value TEXT NOT NULL,
    description  TEXT NOT NULL,
    updated_at   TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE license_activations (
    id             UUID PRIMARY KEY,
    license_id     VARCHAR(100) NOT NULL UNIQUE,
    company_name   VARCHAR(200) NOT NULL,
    hardware_hash  VARCHAR(128),
    signed_token   TEXT NOT NULL,
    is_revoked     BOOLEAN NOT NULL DEFAULT FALSE,
    activated_at   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at     TIMESTAMPTZ NOT NULL
);

-- =============================================================================
-- Seed System Configurations & Standard RBAC Catalog
-- =============================================================================
INSERT INTO system_configs (config_key, config_value, description) VALUES
    ('min_supported_client_version', '0.2.0', 'Minimum compatible NERP Desktop client version'),
    ('max_failed_login_attempts', '5', 'Maximum consecutive failed logins before account lockout'),
    ('lockout_minutes', '15', 'Account lockout duration in minutes'),
    ('default_currency', 'IDR', 'Default company operating currency'),
    ('default_ppn_rate', '11.0000', 'Default Indonesia VAT/PPN percentage rate');

INSERT INTO permissions (id, code, module, description) VALUES
    ('00000000-0000-4000-8000-000000000101', 'dashboard:executive:view', 'DASHBOARD', 'Melihat dashboard eksekutif'),
    ('00000000-0000-4000-8000-000000000201', 'master:product:view', 'MASTER', 'Melihat data produk'),
    ('00000000-0000-4000-8000-000000000202', 'master:product:create', 'MASTER', 'Membuat data produk'),
    ('00000000-0000-4000-8000-000000000203', 'master:product:edit', 'MASTER', 'Mengubah data produk'),
    ('00000000-0000-4000-8000-000000000204', 'master:product:delete', 'MASTER', 'Menonaktifkan data produk'),
    ('00000000-0000-4000-8000-000000000205', 'master:customer:view', 'MASTER', 'Melihat data pelanggan'),
    ('00000000-0000-4000-8000-000000000206', 'master:customer:manage', 'MASTER', 'Mengelola data pelanggan'),
    ('00000000-0000-4000-8000-000000000207', 'master:supplier:view', 'MASTER', 'Melihat data pemasok'),
    ('00000000-0000-4000-8000-000000000208', 'master:supplier:manage', 'MASTER', 'Mengelola data pemasok'),
    ('00000000-0000-4000-8000-000000000209', 'master:coa:view', 'MASTER', 'Melihat Chart of Accounts'),
    ('00000000-0000-4000-8000-000000000210', 'master:coa:manage', 'MASTER', 'Mengelola Chart of Accounts'),
    ('00000000-0000-4000-8000-000000000301', 'purchasing:order:view', 'PURCHASING', 'Melihat pesanan pembelian'),
    ('00000000-0000-4000-8000-000000000302', 'purchasing:order:create', 'PURCHASING', 'Membuat PR/PO'),
    ('00000000-0000-4000-8000-000000000303', 'purchasing:order:approve', 'PURCHASING', 'Menyetujui PO'),
    ('00000000-0000-4000-8000-000000000304', 'purchasing:invoice:post', 'PURCHASING', 'Memposting faktur pembelian'),
    ('00000000-0000-4000-8000-000000000401', 'inventory:stock:view', 'INVENTORY', 'Melihat stok & kartu stok'),
    ('00000000-0000-4000-8000-000000000402', 'inventory:mutation:post', 'INVENTORY', 'Memposting mutasi/transfer/opname stok'),
    ('00000000-0000-4000-8000-000000000501', 'sales:order:view', 'SALES', 'Melihat pesanan & faktur penjualan'),
    ('00000000-0000-4000-8000-000000000502', 'sales:order:create', 'SALES', 'Membuat pesanan penjualan'),
    ('00000000-0000-4000-8000-000000000503', 'sales:order:approve', 'SALES', 'Menyetujui penjualan & override kredit'),
    ('00000000-0000-4000-8000-000000000504', 'sales:invoice:post', 'SALES', 'Memposting faktur penjualan'),
    ('00000000-0000-4000-8000-000000000505', 'sales:invoice:cancel', 'SALES', 'Membatalkan/retur faktur penjualan'),
    ('00000000-0000-4000-8000-000000000601', 'ar:receivable:view', 'AR', 'Melihat piutang & aging'),
    ('00000000-0000-4000-8000-000000000602', 'ar:payment:post', 'AR', 'Memposting penerimaan pembayaran pelanggan'),
    ('00000000-0000-4000-8000-000000000701', 'ap:payable:view', 'AP', 'Melihat hutang & jadwal bayar'),
    ('00000000-0000-4000-8000-000000000702', 'ap:payment:post', 'AP', 'Memposting pembayaran pemasok'),
    ('00000000-0000-4000-8000-000000000801', 'finance:journal:view', 'FINANCE', 'Melihat jurnal & buku besar'),
    ('00000000-0000-4000-8000-000000000802', 'finance:journal:post', 'FINANCE', 'Memposting jurnal umum & kas/bank'),
    ('00000000-0000-4000-8000-000000000803', 'finance:period:close', 'FINANCE', 'Melakukan closing periode akuntansi'),
    ('00000000-0000-4000-8000-000000000901', 'kpi:sales:view', 'KPI', 'Melihat KPI & performa salesman'),
    ('00000000-0000-4000-8000-000000001001', 'hrm:employee:view', 'HRM', 'Melihat data karyawan'),
    ('00000000-0000-4000-8000-000000001002', 'hrm:employee:manage', 'HRM', 'Mengelola data karyawan & payroll'),
    ('00000000-0000-4000-8000-000000001101', 'report:all:view', 'REPORT', 'Melihat laporan manajemen'),
    ('00000000-0000-4000-8000-000000001102', 'report:all:export', 'REPORT', 'Mengekspor laporan Excel/PDF'),
    ('00000000-0000-4000-8000-000000001201', 'admin:user:view', 'ADMIN', 'Melihat daftar pengguna'),
    ('00000000-0000-4000-8000-000000001202', 'admin:user:create', 'ADMIN', 'Membuat akun pengguna'),
    ('00000000-0000-4000-8000-000000001203', 'admin:user:edit', 'ADMIN', 'Mengubah akun & status pengguna'),
    ('00000000-0000-4000-8000-000000001204', 'admin:role:view', 'ADMIN', 'Melihat daftar role & hak akses'),
    ('00000000-0000-4000-8000-000000001205', 'admin:role:manage', 'ADMIN', 'Mengelola role & hak akses'),
    ('00000000-0000-4000-8000-000000001206', 'admin:branch:view', 'ADMIN', 'Melihat daftar cabang'),
    ('00000000-0000-4000-8000-000000001207', 'admin:branch:create', 'ADMIN', 'Menambah cabang baru'),
    ('00000000-0000-4000-8000-000000001208', 'admin:branch:edit', 'ADMIN', 'Mengubah data cabang'),
    ('00000000-0000-4000-8000-000000001209', 'admin:audit:view', 'ADMIN', 'Melihat audit log sistem'),
    ('00000000-0000-4000-8000-000000001210', 'admin:system:config', 'ADMIN', 'Mengelola konfigurasi, backup, & lisensi');

INSERT INTO roles (id, code, name, description, is_system) VALUES
    ('00000000-0000-4000-9000-000000000001', 'SUPER_ADMIN', 'Super Administrator', 'Akses penuh seluruh modul dan seluruh cabang', TRUE),
    ('00000000-0000-4000-9000-000000000002', 'BRANCH_MANAGER', 'Branch Manager', 'Mengelola operasional dan persetujuan cabang yang ditetapkan', TRUE),
    ('00000000-0000-4000-9000-000000000003', 'SALES_STAFF', 'Sales & Taking Order', 'Melihat produk/pelanggan dan membuat pesanan penjualan', TRUE),
    ('00000000-0000-4000-9000-000000000004', 'WAREHOUSE_STAFF', 'Warehouse Staff', 'Mengelola penerimaan, pengiriman, dan mutasi stok gudang', TRUE),
    ('00000000-0000-4000-9000-000000000005', 'FINANCE_STAFF', 'Finance & Accounting', 'Mengelola AR/AP, kas/bank, dan jurnal akuntansi', TRUE);

-- Super Admin gets all permissions
INSERT INTO role_permissions (role_id, permission_id)
SELECT '00000000-0000-4000-9000-000000000001', id FROM permissions;

-- Branch Manager permissions (operational + branch visibility, no system config/branch create)
INSERT INTO role_permissions (role_id, permission_id)
SELECT '00000000-0000-4000-9000-000000000002', id FROM permissions
WHERE code IN (
    'dashboard:executive:view',
    'master:product:view', 'master:customer:view', 'master:customer:manage', 'master:supplier:view',
    'purchasing:order:view', 'purchasing:order:create', 'purchasing:order:approve',
    'inventory:stock:view', 'inventory:mutation:post',
    'sales:order:view', 'sales:order:create', 'sales:order:approve', 'sales:invoice:post',
    'ar:receivable:view', 'ar:payment:post', 'ap:payable:view',
    'kpi:sales:view', 'report:all:view', 'report:all:export',
    'admin:branch:view', 'admin:user:view'
);

-- Sales Staff permissions (least privilege)
INSERT INTO role_permissions (role_id, permission_id)
SELECT '00000000-0000-4000-9000-000000000003', id FROM permissions
WHERE code IN (
    'master:product:view', 'master:customer:view',
    'sales:order:view', 'sales:order:create',
    'ar:receivable:view', 'admin:branch:view'
);

-- Warehouse Staff permissions
INSERT INTO role_permissions (role_id, permission_id)
SELECT '00000000-0000-4000-9000-000000000004', id FROM permissions
WHERE code IN (
    'master:product:view', 'purchasing:order:view',
    'inventory:stock:view', 'inventory:mutation:post',
    'sales:order:view', 'admin:branch:view'
);

-- Finance Staff permissions
INSERT INTO role_permissions (role_id, permission_id)
SELECT '00000000-0000-4000-9000-000000000005', id FROM permissions
WHERE code IN (
    'master:coa:view', 'master:coa:manage',
    'purchasing:order:view', 'purchasing:invoice:post',
    'sales:order:view', 'sales:invoice:post',
    'ar:receivable:view', 'ar:payment:post',
    'ap:payable:view', 'ap:payment:post',
    'finance:journal:view', 'finance:journal:post',
    'report:all:view', 'report:all:export', 'admin:branch:view'
);
