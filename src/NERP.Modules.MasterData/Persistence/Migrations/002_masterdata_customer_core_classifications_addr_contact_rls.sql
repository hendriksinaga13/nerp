-- NERP Enterprise V3 — Wave CUST-1 (NERP-MDM-CUSTOMER-V3):
-- Non-Destructive Upgrade of masterdata.customers + 8 Relational Tables (Classifications, Multi-Address & Multi-Contact)
-- 100% Idempotent PostgreSQL 16 DDL with Composite Tenant FKs, Partial Unique Primary Index & Universal FORCE RLS

-- Ensure composite UNIQUE(tenant_id, id) on masterdata.customers for tenant-aware FKs
DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT uq_mdm_customers_tid_id UNIQUE (tenant_id, id);
EXCEPTION WHEN duplicate_table OR duplicate_object THEN NULL;
END $$;

CREATE TABLE IF NOT EXISTS masterdata.customer_types (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order      INT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_cust_types_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_types_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_groups (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order      INT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_cust_groups_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_groups_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_channels (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    sort_order      INT NOT NULL DEFAULT 0,
    created_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_mdm_cust_channels_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_channels_code UNIQUE (tenant_id, code)
);

-- Non-destructive upgrade of masterdata.customers (ZERO permanent salesman_id column per CUS-DEC-07)
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS legal_name          VARCHAR(250);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS customer_type_id    UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS customer_group_id   UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS customer_channel_id UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS parent_customer_id  UUID;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS primary_phone       VARCHAR(40);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS primary_email       VARCHAR(254);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS website             VARCHAR(255);
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS status              VARCHAR(20) NOT NULL DEFAULT 'Active';
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS notes               TEXT;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS metadata            JSONB;
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS updated_at_utc      TIMESTAMPTZ NOT NULL DEFAULT NOW();
ALTER TABLE masterdata.customers ADD COLUMN IF NOT EXISTS updated_by          VARCHAR(128);

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT ck_mdm_cust_no_self_parent CHECK (parent_customer_id IS NULL OR parent_customer_id <> id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_type FOREIGN KEY (tenant_id, customer_type_id) REFERENCES masterdata.customer_types(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_group FOREIGN KEY (tenant_id, customer_group_id) REFERENCES masterdata.customer_groups(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_channel FOREIGN KEY (tenant_id, customer_channel_id) REFERENCES masterdata.customer_channels(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$
BEGIN
    ALTER TABLE masterdata.customers ADD CONSTRAINT fk_mdm_cust_parent FOREIGN KEY (tenant_id, parent_customer_id) REFERENCES masterdata.customers(tenant_id, id);
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

CREATE TABLE IF NOT EXISTS masterdata.customer_classification_types (
    id              UUID PRIMARY KEY,
    tenant_id       UUID NOT NULL,
    code            VARCHAR(40) NOT NULL,
    name            VARCHAR(100) NOT NULL,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_mdm_cust_clstype_tid_id UNIQUE (tenant_id, id),
    CONSTRAINT uq_mdm_cust_clstype_code UNIQUE (tenant_id, code)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_classifications (
    id                      UUID PRIMARY KEY,
    tenant_id               UUID NOT NULL,
    customer_id             UUID NOT NULL,
    classification_type_id  UUID NOT NULL,
    classification_value    VARCHAR(100) NOT NULL,
    effective_from          DATE,
    effective_to            DATE,
    created_at_utc          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by              VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id),
    FOREIGN KEY (tenant_id, classification_type_id) REFERENCES masterdata.customer_classification_types(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_addresses (
    id                   UUID PRIMARY KEY,
    tenant_id            UUID NOT NULL,
    customer_id          UUID NOT NULL,
    address_code         VARCHAR(40),
    address_type         VARCHAR(30) NOT NULL,
    label                VARCHAR(100),
    recipient_name       VARCHAR(200),
    address_line1        VARCHAR(250) NOT NULL,
    address_line2        VARCHAR(250),
    village              VARCHAR(100),
    district             VARCHAR(100),
    city                 VARCHAR(100),
    province             VARCHAR(100),
    postal_code          VARCHAR(20),
    country_code         CHAR(2) NOT NULL DEFAULT 'ID',
    latitude             NUMERIC(10,7) CHECK (latitude IS NULL OR (latitude >= -90 AND latitude <= 90)),
    longitude            NUMERIC(10,7) CHECK (longitude IS NULL OR (longitude >= -180 AND longitude <= 180)),
    delivery_instruction TEXT,
    is_primary           BOOLEAN NOT NULL DEFAULT FALSE,
    is_active            BOOLEAN NOT NULL DEFAULT TRUE,
    effective_from       DATE,
    effective_to         DATE,
    created_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by           VARCHAR(128) NOT NULL,
    updated_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by           VARCHAR(128) NOT NULL,
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_mdm_cust_addr_primary
    ON masterdata.customer_addresses (tenant_id, customer_id, address_type)
    WHERE is_primary = TRUE AND is_active = TRUE;

CREATE TABLE IF NOT EXISTS masterdata.customer_contacts (
    id                UUID PRIMARY KEY,
    tenant_id         UUID NOT NULL,
    customer_id       UUID NOT NULL,
    contact_name      VARCHAR(200) NOT NULL,
    position_title    VARCHAR(100),
    department        VARCHAR(100),
    phone             VARCHAR(40),
    mobile_phone      VARCHAR(40),
    email             VARCHAR(254),
    is_primary        BOOLEAN NOT NULL DEFAULT FALSE,
    is_decision_maker BOOLEAN NOT NULL DEFAULT FALSE,
    is_active         BOOLEAN NOT NULL DEFAULT TRUE,
    notes             TEXT,
    created_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    created_by        VARCHAR(128) NOT NULL,
    updated_at_utc    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by        VARCHAR(128) NOT NULL,
    CONSTRAINT uq_mdm_cust_contacts_tid_id UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, customer_id) REFERENCES masterdata.customers(tenant_id, id)
);

CREATE TABLE IF NOT EXISTS masterdata.customer_contact_channels (
    id                  UUID PRIMARY KEY,
    tenant_id           UUID NOT NULL,
    customer_contact_id UUID NOT NULL,
    channel_type        VARCHAR(30) NOT NULL,
    channel_value       VARCHAR(255) NOT NULL,
    is_verified         BOOLEAN NOT NULL DEFAULT FALSE,
    verified_at_utc     TIMESTAMPTZ,
    is_primary          BOOLEAN NOT NULL DEFAULT FALSE,
    FOREIGN KEY (tenant_id, customer_contact_id) REFERENCES masterdata.customer_contacts(tenant_id, id)
);

CREATE INDEX IF NOT EXISTS idx_mdm_cust_status ON masterdata.customers (tenant_id, status);
CREATE INDEX IF NOT EXISTS idx_mdm_cust_name ON masterdata.customers (tenant_id, name);
CREATE INDEX IF NOT EXISTS idx_mdm_cust_addr_lookup ON masterdata.customer_addresses (tenant_id, customer_id, address_type, is_active);

DO $$
DECLARE
    tbl TEXT;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'customer_types', 'customer_groups', 'customer_channels',
        'customer_classification_types', 'customer_classifications',
        'customer_addresses', 'customer_contacts', 'customer_contact_channels'
    ]
    LOOP
        EXECUTE format('ALTER TABLE masterdata.%I ENABLE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('ALTER TABLE masterdata.%I FORCE ROW LEVEL SECURITY;', tbl);
        EXECUTE format('DROP POLICY IF EXISTS rls_masterdata_%I_tenant ON masterdata.%I;', tbl, tbl);
        EXECUTE format(
            'CREATE POLICY rls_masterdata_%I_tenant ON masterdata.%I USING (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.current_tenant_id'', true), '''')::uuid);',
            tbl, tbl
        );
    END LOOP;
END $$;
