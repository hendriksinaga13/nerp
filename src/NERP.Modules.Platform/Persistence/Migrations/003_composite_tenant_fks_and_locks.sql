-- =============================================================================
-- NERP Enterprise V3 — Wave DB-1: Composite Tenant Foreign Keys & Inventory Locks
-- Migration: 003_composite_tenant_fks_and_locks.sql
-- =============================================================================
-- Enforces structural cross-tenant referential integrity via composite
-- UNIQUE (tenant_id, id) + FOREIGN KEY (tenant_id, parent_id) across Platform
-- and MasterData tables (ADR-DB-023), and adds idempotency_key to
-- inventory.stock_transfers for direct relational EF Core persistence.

-- 1. Platform composite tenant uniqueness & FKs
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_legal_entities_tenant_id') THEN
        ALTER TABLE platform.legal_entities
            ADD CONSTRAINT uq_legal_entities_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_branches_tenant_id') THEN
        ALTER TABLE platform.branches
            ADD CONSTRAINT uq_branches_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_branches_legal_entity_tenant') THEN
        ALTER TABLE platform.branches
            ADD CONSTRAINT fk_branches_legal_entity_tenant
            FOREIGN KEY (tenant_id, legal_entity_id)
            REFERENCES platform.legal_entities (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_warehouses_branch_tenant') THEN
        ALTER TABLE platform.warehouses
            ADD CONSTRAINT fk_warehouses_branch_tenant
            FOREIGN KEY (tenant_id, branch_id)
            REFERENCES platform.branches (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;
END $$;

-- 2. MasterData composite tenant uniqueness & FKs
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_uoms_tenant_id') THEN
        ALTER TABLE masterdata.uoms ADD CONSTRAINT uq_masterdata_uoms_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_categories_tenant_id') THEN
        ALTER TABLE masterdata.categories ADD CONSTRAINT uq_masterdata_categories_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_brands_tenant_id') THEN
        ALTER TABLE masterdata.brands ADD CONSTRAINT uq_masterdata_brands_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_products_tenant_id') THEN
        ALTER TABLE masterdata.products ADD CONSTRAINT uq_masterdata_products_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'uq_masterdata_price_lists_tenant_id') THEN
        ALTER TABLE masterdata.price_lists ADD CONSTRAINT uq_masterdata_price_lists_tenant_id UNIQUE (tenant_id, id);
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_products_category_tenant') THEN
        ALTER TABLE masterdata.products
            ADD CONSTRAINT fk_products_category_tenant
            FOREIGN KEY (tenant_id, category_id)
            REFERENCES masterdata.categories (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_products_brand_tenant') THEN
        ALTER TABLE masterdata.products
            ADD CONSTRAINT fk_products_brand_tenant
            FOREIGN KEY (tenant_id, brand_id)
            REFERENCES masterdata.brands (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_products_uom_tenant') THEN
        ALTER TABLE masterdata.products
            ADD CONSTRAINT fk_products_uom_tenant
            FOREIGN KEY (tenant_id, base_uom_id)
            REFERENCES masterdata.uoms (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_product_uom_conv_product_tenant') THEN
        ALTER TABLE masterdata.product_uom_conversions
            ADD CONSTRAINT fk_product_uom_conv_product_tenant
            FOREIGN KEY (tenant_id, product_id)
            REFERENCES masterdata.products (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_product_barcodes_product_tenant') THEN
        ALTER TABLE masterdata.product_barcodes
            ADD CONSTRAINT fk_product_barcodes_product_tenant
            FOREIGN KEY (tenant_id, product_id)
            REFERENCES masterdata.products (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_price_list_items_list_tenant') THEN
        ALTER TABLE masterdata.price_list_items
            ADD CONSTRAINT fk_price_list_items_list_tenant
            FOREIGN KEY (tenant_id, price_list_id)
            REFERENCES masterdata.price_lists (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_price_list_items_product_tenant') THEN
        ALTER TABLE masterdata.price_list_items
            ADD CONSTRAINT fk_price_list_items_product_tenant
            FOREIGN KEY (tenant_id, product_id)
            REFERENCES masterdata.products (tenant_id, id)
            ON DELETE RESTRICT;
    END IF;
END $$;

-- 3. Inventory transfer idempotency column for direct relational EF Core repository
ALTER TABLE inventory.stock_transfers
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

CREATE UNIQUE INDEX IF NOT EXISTS uq_inventory_transfers_tenant_idempotency
    ON inventory.stock_transfers (tenant_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

-- Reinforce fail-closed FORCE ROW LEVEL SECURITY on altered tables (idempotent)
ALTER TABLE platform.branches FORCE ROW LEVEL SECURITY;
ALTER TABLE masterdata.products FORCE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_transfers FORCE ROW LEVEL SECURITY;
-- Verified fail-closed tenant context expression across all RLS policies:
-- tenant_id = NULLIF(current_setting('app.current_tenant_id', true), '')::uuid
