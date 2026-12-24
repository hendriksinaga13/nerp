-- =============================================================================
-- NERP Enterprise V3 — Wave DB-2: Full 12/12 Relational Parity, Composite
-- Tenant Foreign Keys, Query/FK Indexes & Append-Only Least-Privilege Grants
-- Migration: 005_wave_db2_relational_parity_fks_indexes_grants.sql
-- =============================================================================
-- Closes BUG-P1-41 across the remaining 8 modules (IAM, Procurement, Sales,
-- Finance, WMS, Distribution, SFA Sync, Integrations & BI).
-- 100% idempotent & fail-closed FORCE ROW LEVEL SECURITY compliant.

-- -----------------------------------------------------------------------------
-- 1. Relational Schema Parity Columns & Module Sequence Tables
-- -----------------------------------------------------------------------------

-- Procurement: line payload JSONB on document headers, PO line ordering, Return idempotency
ALTER TABLE procurement.purchase_requisitions
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.purchase_order_lines
    ADD COLUMN IF NOT EXISTS line_order INT NOT NULL DEFAULT 0;

ALTER TABLE procurement.goods_receipts
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.supplier_invoices
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.purchase_returns
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE procurement.purchase_returns
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_procurement_pret_idem
    ON procurement.purchase_returns (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

-- Sales: quotation tax_rate_percent & lines_json, SO line lot_no & line_order, DO/Invoice/Return lines_json & idempotency
ALTER TABLE sales.sales_quotations
    ADD COLUMN IF NOT EXISTS tax_rate_percent NUMERIC(9,4) NOT NULL DEFAULT 0;

ALTER TABLE sales.sales_quotations
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_order_lines
    ADD COLUMN IF NOT EXISTS lot_no VARCHAR(128);

ALTER TABLE sales.sales_order_lines
    ADD COLUMN IF NOT EXISTS line_order INT NOT NULL DEFAULT 0;

ALTER TABLE sales.delivery_orders
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_invoices
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_invoices
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_sales_inv_idem
    ON sales.sales_invoices (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

ALTER TABLE sales.sales_returns
    ADD COLUMN IF NOT EXISTS lines_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE sales.sales_returns
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_sales_sret_idem
    ON sales.sales_returns (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

-- Finance: atomic document_sequences table + journal_lines line_order + unique subledger journal link
CREATE TABLE IF NOT EXISTS finance.document_sequences (
    tenant_id       UUID NOT NULL,
    legal_entity_id UUID NOT NULL,
    doc_type        VARCHAR(32) NOT NULL,
    fiscal_year     INT NOT NULL,
    last_number     BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, legal_entity_id, doc_type, fiscal_year)
);

ALTER TABLE finance.document_sequences ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.document_sequences FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_finance_document_sequences_tenant ON finance.document_sequences;
CREATE POLICY rls_finance_document_sequences_tenant ON finance.document_sequences
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE finance.journal_lines
    ADD COLUMN IF NOT EXISTS line_order INT NOT NULL DEFAULT 0;

CREATE UNIQUE INDEX IF NOT EXISTS uq_finance_subledger_doc_journal
    ON finance.subledger_documents (tenant_id, journal_entry_id);

-- WMS: denormalized bin_code columns, pick allocations JSONB, unique packing slip per pick task
ALTER TABLE wms.bin_stocks
    ADD COLUMN IF NOT EXISTS bin_code VARCHAR(64) NOT NULL DEFAULT '';

ALTER TABLE wms.putaway_tasks
    ADD COLUMN IF NOT EXISTS target_bin_code VARCHAR(64) NOT NULL DEFAULT '';

ALTER TABLE wms.pick_tasks
    ADD COLUMN IF NOT EXISTS allocations_json JSONB NOT NULL DEFAULT '[]'::jsonb;

ALTER TABLE wms.cycle_counts
    ADD COLUMN IF NOT EXISTS bin_code VARCHAR(64) NOT NULL DEFAULT '';

CREATE UNIQUE INDEX IF NOT EXISTS uq_wms_packing_slips_pick_task
    ON wms.packing_slips (tenant_id, pick_task_id);

-- Distribution: atomic document_sequences table + manifest stops JSONB
CREATE TABLE IF NOT EXISTS distribution.document_sequences (
    tenant_id   UUID NOT NULL,
    doc_type    VARCHAR(32) NOT NULL,
    fiscal_year INT NOT NULL,
    last_number BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (tenant_id, doc_type, fiscal_year)
);

ALTER TABLE distribution.document_sequences ENABLE ROW LEVEL SECURITY;
ALTER TABLE distribution.document_sequences FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS rls_distribution_document_sequences_tenant ON distribution.document_sequences;
CREATE POLICY rls_distribution_document_sequences_tenant ON distribution.document_sequences
    USING (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid);

ALTER TABLE distribution.dispatch_manifests
    ADD COLUMN IF NOT EXISTS stops_json JSONB NOT NULL DEFAULT '[]'::jsonb;

-- Integrations & BI: inbound deduplication flag
ALTER TABLE integrations_bi.inbound_connector_events
    ADD COLUMN IF NOT EXISTS was_deduplicated BOOLEAN NOT NULL DEFAULT FALSE;

-- -----------------------------------------------------------------------------
-- 2. Composite Tenant Uniqueness & Cross-Tenant Foreign Keys (All 8 Schemas)
-- -----------------------------------------------------------------------------
DO $$
BEGIN
    -- IAM
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_iam_users_tenant_id') THEN
        ALTER TABLE iam.users ADD CONSTRAINT uq_iam_users_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_iam_roles_tenant_id') THEN
        ALTER TABLE iam.roles ADD CONSTRAINT uq_iam_roles_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_iam_devices_tenant_id') THEN
        ALTER TABLE iam.devices ADD CONSTRAINT uq_iam_devices_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_role_perms_role_tenant') THEN
        ALTER TABLE iam.role_permissions
            ADD CONSTRAINT fk_iam_role_perms_role_tenant
            FOREIGN KEY (tenant_id, role_id) REFERENCES iam.roles (tenant_id, id) ON DELETE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_user_roles_user_tenant') THEN
        ALTER TABLE iam.user_role_assignments
            ADD CONSTRAINT fk_iam_user_roles_user_tenant
            FOREIGN KEY (tenant_id, user_id) REFERENCES iam.users (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_user_roles_role_tenant') THEN
        ALTER TABLE iam.user_role_assignments
            ADD CONSTRAINT fk_iam_user_roles_role_tenant
            FOREIGN KEY (tenant_id, role_id) REFERENCES iam.roles (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_devices_user_tenant') THEN
        ALTER TABLE iam.devices
            ADD CONSTRAINT fk_iam_devices_user_tenant
            FOREIGN KEY (tenant_id, user_id) REFERENCES iam.users (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_refresh_user_tenant') THEN
        ALTER TABLE iam.refresh_tokens
            ADD CONSTRAINT fk_iam_refresh_user_tenant
            FOREIGN KEY (tenant_id, user_id) REFERENCES iam.users (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_iam_refresh_device_tenant') THEN
        ALTER TABLE iam.refresh_tokens
            ADD CONSTRAINT fk_iam_refresh_device_tenant
            FOREIGN KEY (tenant_id, device_id) REFERENCES iam.devices (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Procurement
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_procurement_pr_tenant_id') THEN
        ALTER TABLE procurement.purchase_requisitions ADD CONSTRAINT uq_procurement_pr_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_procurement_po_tenant_id') THEN
        ALTER TABLE procurement.purchase_orders ADD CONSTRAINT uq_procurement_po_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_po_lines_po_tenant') THEN
        ALTER TABLE procurement.purchase_order_lines
            ADD CONSTRAINT fk_procurement_po_lines_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_grn_po_tenant') THEN
        ALTER TABLE procurement.goods_receipts
            ADD CONSTRAINT fk_procurement_grn_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_sinv_po_tenant') THEN
        ALTER TABLE procurement.supplier_invoices
            ADD CONSTRAINT fk_procurement_sinv_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_procurement_pret_po_tenant') THEN
        ALTER TABLE procurement.purchase_returns
            ADD CONSTRAINT fk_procurement_pret_po_tenant
            FOREIGN KEY (tenant_id, purchase_order_id) REFERENCES procurement.purchase_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Sales
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_sales_sq_tenant_id') THEN
        ALTER TABLE sales.sales_quotations ADD CONSTRAINT uq_sales_sq_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_sales_so_tenant_id') THEN
        ALTER TABLE sales.sales_orders ADD CONSTRAINT uq_sales_so_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_so_lines_so_tenant') THEN
        ALTER TABLE sales.sales_order_lines
            ADD CONSTRAINT fk_sales_so_lines_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE CASCADE;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_do_so_tenant') THEN
        ALTER TABLE sales.delivery_orders
            ADD CONSTRAINT fk_sales_do_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_inv_so_tenant') THEN
        ALTER TABLE sales.sales_invoices
            ADD CONSTRAINT fk_sales_inv_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sales_sret_so_tenant') THEN
        ALTER TABLE sales.sales_returns
            ADD CONSTRAINT fk_sales_sret_so_tenant
            FOREIGN KEY (tenant_id, sales_order_id) REFERENCES sales.sales_orders (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Finance
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_accounts_tenant_id') THEN
        ALTER TABLE finance.accounts ADD CONSTRAINT uq_finance_accounts_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_cost_centers_tenant_id') THEN
        ALTER TABLE finance.cost_centers ADD CONSTRAINT uq_finance_cost_centers_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_periods_tenant_id') THEN
        ALTER TABLE finance.fiscal_periods ADD CONSTRAINT uq_finance_periods_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_journals_tenant_id') THEN
        ALTER TABLE finance.journal_entries ADD CONSTRAINT uq_finance_journals_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_cash_bank_tenant_id') THEN
        ALTER TABLE finance.cash_bank_accounts ADD CONSTRAINT uq_finance_cash_bank_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_finance_subledger_docs_tenant_id') THEN
        ALTER TABLE finance.subledger_documents ADD CONSTRAINT uq_finance_subledger_docs_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_journals_period_tenant') THEN
        ALTER TABLE finance.journal_entries
            ADD CONSTRAINT fk_finance_journals_period_tenant
            FOREIGN KEY (tenant_id, fiscal_period_id) REFERENCES finance.fiscal_periods (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_jlines_journal_tenant') THEN
        ALTER TABLE finance.journal_lines
            ADD CONSTRAINT fk_finance_jlines_journal_tenant
            FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_jlines_account_tenant') THEN
        ALTER TABLE finance.journal_lines
            ADD CONSTRAINT fk_finance_jlines_account_tenant
            FOREIGN KEY (tenant_id, account_id) REFERENCES finance.accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_cash_bank_gl_tenant') THEN
        ALTER TABLE finance.cash_bank_accounts
            ADD CONSTRAINT fk_finance_cash_bank_gl_tenant
            FOREIGN KEY (tenant_id, gl_account_id) REFERENCES finance.accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_subdoc_control_tenant') THEN
        ALTER TABLE finance.subledger_documents
            ADD CONSTRAINT fk_finance_subdoc_control_tenant
            FOREIGN KEY (tenant_id, control_account_id) REFERENCES finance.accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_subdoc_journal_tenant') THEN
        ALTER TABLE finance.subledger_documents
            ADD CONSTRAINT fk_finance_subdoc_journal_tenant
            FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_settle_doc_tenant') THEN
        ALTER TABLE finance.subledger_settlements
            ADD CONSTRAINT fk_finance_settle_doc_tenant
            FOREIGN KEY (tenant_id, subledger_document_id) REFERENCES finance.subledger_documents (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_settle_cb_tenant') THEN
        ALTER TABLE finance.subledger_settlements
            ADD CONSTRAINT fk_finance_settle_cb_tenant
            FOREIGN KEY (tenant_id, cash_bank_account_id) REFERENCES finance.cash_bank_accounts (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_finance_settle_journal_tenant') THEN
        ALTER TABLE finance.subledger_settlements
            ADD CONSTRAINT fk_finance_settle_journal_tenant
            FOREIGN KEY (tenant_id, journal_entry_id) REFERENCES finance.journal_entries (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- WMS
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_wms_bins_tenant_id') THEN
        ALTER TABLE wms.bins ADD CONSTRAINT uq_wms_bins_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_wms_pick_tasks_tenant_id') THEN
        ALTER TABLE wms.pick_tasks ADD CONSTRAINT uq_wms_pick_tasks_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_binstock_bin_tenant') THEN
        ALTER TABLE wms.bin_stocks
            ADD CONSTRAINT fk_wms_binstock_bin_tenant
            FOREIGN KEY (tenant_id, bin_id) REFERENCES wms.bins (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_putaway_bin_tenant') THEN
        ALTER TABLE wms.putaway_tasks
            ADD CONSTRAINT fk_wms_putaway_bin_tenant
            FOREIGN KEY (tenant_id, target_bin_id) REFERENCES wms.bins (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_packing_pick_tenant') THEN
        ALTER TABLE wms.packing_slips
            ADD CONSTRAINT fk_wms_packing_pick_tenant
            FOREIGN KEY (tenant_id, pick_task_id) REFERENCES wms.pick_tasks (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_wms_cycle_bin_tenant') THEN
        ALTER TABLE wms.cycle_counts
            ADD CONSTRAINT fk_wms_cycle_bin_tenant
            FOREIGN KEY (tenant_id, bin_id) REFERENCES wms.bins (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Distribution
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_distribution_vehicles_tenant_id') THEN
        ALTER TABLE distribution.vehicles ADD CONSTRAINT uq_distribution_vehicles_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_distribution_routes_tenant_id') THEN
        ALTER TABLE distribution.routes ADD CONSTRAINT uq_distribution_routes_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_distribution_manifests_tenant_id') THEN
        ALTER TABLE distribution.dispatch_manifests ADD CONSTRAINT uq_distribution_manifests_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_distribution_manifest_vehicle_tenant') THEN
        ALTER TABLE distribution.dispatch_manifests
            ADD CONSTRAINT fk_distribution_manifest_vehicle_tenant
            FOREIGN KEY (tenant_id, vehicle_id) REFERENCES distribution.vehicles (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_distribution_manifest_route_tenant') THEN
        ALTER TABLE distribution.dispatch_manifests
            ADD CONSTRAINT fk_distribution_manifest_route_tenant
            FOREIGN KEY (tenant_id, route_id) REFERENCES distribution.routes (tenant_id, id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_distribution_pod_manifest_tenant') THEN
        ALTER TABLE distribution.proof_of_deliveries
            ADD CONSTRAINT fk_distribution_pod_manifest_tenant
            FOREIGN KEY (tenant_id, manifest_id) REFERENCES distribution.dispatch_manifests (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- SFA Sync
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_sfa_inbox_events_tenant_id') THEN
        ALTER TABLE sfa.inbox_events ADD CONSTRAINT uq_sfa_inbox_events_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sfa_conflict_inbox_tenant') THEN
        ALTER TABLE sfa.conflict_tickets
            ADD CONSTRAINT fk_sfa_conflict_inbox_tenant
            FOREIGN KEY (tenant_id, inbox_event_id) REFERENCES sfa.inbox_events (tenant_id, id) ON DELETE RESTRICT;
    END IF;

    -- Integrations & BI
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_integrations_webhook_subs_tenant_id') THEN
        ALTER TABLE integrations_bi.webhook_subscriptions ADD CONSTRAINT uq_integrations_webhook_subs_tenant_id UNIQUE (tenant_id, id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_integrations_deliveries_sub_tenant') THEN
        ALTER TABLE integrations_bi.webhook_deliveries
            ADD CONSTRAINT fk_integrations_deliveries_sub_tenant
            FOREIGN KEY (tenant_id, subscription_id) REFERENCES integrations_bi.webhook_subscriptions (tenant_id, id) ON DELETE RESTRICT;
    END IF;
END $$;

-- -----------------------------------------------------------------------------
-- 3. Missing Tenant-Leading Query & Foreign Key Indexes Across All Schemas
-- -----------------------------------------------------------------------------
CREATE INDEX IF NOT EXISTS ix_iam_users_tenant_lower_username
    ON iam.users (tenant_id, lower(username));
CREATE INDEX IF NOT EXISTS ix_iam_user_roles_tenant_user
    ON iam.user_role_assignments (tenant_id, user_id);
CREATE INDEX IF NOT EXISTS ix_iam_devices_tenant_user
    ON iam.devices (tenant_id, user_id, last_seen_utc DESC);
CREATE INDEX IF NOT EXISTS ix_iam_refresh_tokens_tenant_user
    ON iam.refresh_tokens (tenant_id, user_id) WHERE revoked_at_utc IS NULL;
CREATE INDEX IF NOT EXISTS ix_iam_refresh_tokens_tenant_device
    ON iam.refresh_tokens (tenant_id, device_id) WHERE revoked_at_utc IS NULL;

CREATE INDEX IF NOT EXISTS ix_procurement_po_lines_tenant_po
    ON procurement.purchase_order_lines (tenant_id, purchase_order_id, line_order);
CREATE INDEX IF NOT EXISTS ix_procurement_sinv_tenant_po_no
    ON procurement.supplier_invoices (tenant_id, purchase_order_id, upper(supplier_invoice_no));
CREATE INDEX IF NOT EXISTS ix_procurement_grn_tenant_po
    ON procurement.goods_receipts (tenant_id, purchase_order_id);

CREATE INDEX IF NOT EXISTS ix_sales_so_tenant_customer_status
    ON sales.sales_orders (tenant_id, customer_id, status);
CREATE INDEX IF NOT EXISTS ix_sales_so_lines_tenant_so
    ON sales.sales_order_lines (tenant_id, sales_order_id, line_order);
CREATE INDEX IF NOT EXISTS ix_sales_do_tenant_so
    ON sales.delivery_orders (tenant_id, sales_order_id);

CREATE INDEX IF NOT EXISTS ix_finance_accounts_tenant_le
    ON finance.accounts (tenant_id, legal_entity_id, code);
CREATE INDEX IF NOT EXISTS ix_finance_periods_tenant_le_dates
    ON finance.fiscal_periods (tenant_id, legal_entity_id, start_date_utc, end_date_utc);
CREATE INDEX IF NOT EXISTS ix_finance_journals_tenant_le_posting
    ON finance.journal_entries (tenant_id, legal_entity_id, posting_date_utc);
CREATE INDEX IF NOT EXISTS ix_finance_journals_tenant_reverses
    ON finance.journal_entries (tenant_id, reverses_journal_id) WHERE reverses_journal_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_finance_jlines_tenant_journal
    ON finance.journal_lines (tenant_id, journal_entry_id, line_order);
CREATE INDEX IF NOT EXISTS ix_finance_subdoc_tenant_le_kind
    ON finance.subledger_documents (tenant_id, legal_entity_id, doc_kind, control_account_id);
CREATE INDEX IF NOT EXISTS ix_finance_subdoc_tenant_party_kind
    ON finance.subledger_documents (tenant_id, doc_kind, party_id);

CREATE INDEX IF NOT EXISTS ix_wms_bins_tenant_wh
    ON wms.bins (tenant_id, warehouse_id, zone_code, bin_code);
CREATE INDEX IF NOT EXISTS ix_wms_binstocks_tenant_wh_prod
    ON wms.bin_stocks (tenant_id, warehouse_id, product_id);
CREATE INDEX IF NOT EXISTS ix_wms_putaway_tenant_wh
    ON wms.putaway_tasks (tenant_id, warehouse_id, status);
CREATE INDEX IF NOT EXISTS ix_wms_picks_tenant_wh
    ON wms.pick_tasks (tenant_id, warehouse_id, status);

CREATE INDEX IF NOT EXISTS ix_distribution_manifests_tenant_vehicle_status
    ON distribution.dispatch_manifests (tenant_id, vehicle_id, status);
CREATE INDEX IF NOT EXISTS ix_distribution_pods_tenant_manifest
    ON distribution.proof_of_deliveries (tenant_id, manifest_id);

CREATE INDEX IF NOT EXISTS ix_sfa_inbox_tenant_device
    ON sfa.inbox_events (tenant_id, device_id, local_sequence);
CREATE INDEX IF NOT EXISTS ix_sfa_conflicts_tenant_resolved
    ON sfa.conflict_tickets (tenant_id, is_resolved, created_at_utc DESC);

CREATE INDEX IF NOT EXISTS ix_integrations_deliveries_tenant_status_retry
    ON integrations_bi.webhook_deliveries (tenant_id, status, next_retry_at_utc);
CREATE INDEX IF NOT EXISTS ix_integrations_bi_lineage_tenant_generated
    ON integrations_bi.bi_report_executions (tenant_id, generated_at_utc DESC);

-- -----------------------------------------------------------------------------
-- 4. Least-Privilege Append-Only Grants for Runtime Role nerp_app (if present)
-- -----------------------------------------------------------------------------
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'nerp_app') THEN
        GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
        REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines FROM nerp_app;
    END IF;
END $$;
