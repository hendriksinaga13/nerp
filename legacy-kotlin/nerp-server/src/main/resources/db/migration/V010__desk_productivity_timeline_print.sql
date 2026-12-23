-- =============================================================================
-- NERP Enterprise — V010: Frappe Desk Productivity (Activity Timeline, Comments & Print Profiles)
-- Target Database: PostgreSQL 16+
-- =============================================================================

-- 1. Komentar & Catatan Kolaborasi Dokumen (Digabungkan dengan audit_logs pada Activity Timeline)
CREATE TABLE document_comments (
    id              UUID PRIMARY KEY,
    entity_type     VARCHAR(48) NOT NULL, -- PURCHASE_ORDER, SALES_ORDER, DELIVERY_ORDER, SALES_INVOICE, PURCHASE_INVOICE, JOURNAL_ENTRY, EMPLOYEE, PRODUCT, CUSTOMER
    entity_id       VARCHAR(128) NOT NULL,
    author_user_id  UUID REFERENCES users(id) ON DELETE SET NULL,
    author_username VARCHAR(64) NOT NULL,
    author_name     VARCHAR(128) NOT NULL,
    comment_text    TEXT NOT NULL,
    is_internal     BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_document_comments_entity ON document_comments (entity_type, entity_id, created_at DESC);

-- 2. Profil Kop Surat & Footer Cetak Dokumen Bisnis PDF per Cabang
CREATE TABLE company_print_profiles (
    id             UUID PRIMARY KEY,
    branch_id      UUID UNIQUE REFERENCES branches(id) ON DELETE CASCADE,
    company_name   VARCHAR(160) NOT NULL,
    tagline        VARCHAR(160),
    address        TEXT,
    phone          VARCHAR(64),
    email          VARCHAR(120),
    tax_id_npwp    VARCHAR(64),
    bank_info      TEXT,
    footer_note    TEXT,
    updated_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by     UUID REFERENCES users(id) ON DELETE SET NULL
);

-- Seed default kop surat untuk Kantor Pusat (HO) secara idempoten
INSERT INTO company_print_profiles (
    id, branch_id, company_name, tagline, address, phone, email, tax_id_npwp, bank_info, footer_note
)
SELECT
    '00000000-0000-0000-0000-00000000c001'::uuid,
    b.id,
    'PT NAGA ENTERPRISE NUSANTARA',
    'Integrated Distribution & Enterprise Resource Planning',
    COALESCE(NULLIF(b.address, ''), 'Kantor Pusat Head Office'),
    COALESCE(b.phone, '(021) 500-8899'),
    'finance@nerp.local',
    '01.234.567.8-901.000',
    'Bank Mandiri 123-00-0987654-3 a.n. PT Naga Enterprise Nusantara',
    'Dokumen ini diterbitkan secara elektronik oleh NERP dan sah tanpa tanda tangan basah.'
FROM branches b
WHERE b.code = 'HO'
ON CONFLICT (branch_id) DO NOTHING;
