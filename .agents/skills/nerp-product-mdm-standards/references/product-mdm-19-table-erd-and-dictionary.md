# Product Master V3 (`NERP-MDM-PRODUCT-V3`) — 19-Table ERD & Data Dictionary

All 19 tables reside in schema `masterdata` with universal `ENABLE` + `FORCE ROW LEVEL SECURITY` bound to `NULLIF(current_setting('app.current_tenant_id', true), '')::uuid`.

## A. 6 Existing Tables (Non-Destructively Upgraded)
1. `masterdata.products` — Adds `product_type_id`, `description`, `status VARCHAR(20) DEFAULT 'Active'`, `tracking_policy_locked BOOLEAN DEFAULT FALSE`, `metadata JSONB`, `CONSTRAINT uq_mdm_products_tid_id UNIQUE (tenant_id, id)`.
2. `masterdata.categories` — Hierarchical product taxonomy (`parent_id`), `uq_mdm_categories_tid_id`.
3. `masterdata.brands` — Product brand identity, `uq_mdm_brands_tid_id`.
4. `masterdata.uoms` — Global UOM master, `uq_mdm_uoms_tid_id`.
5. `masterdata.product_uom_conversions` — Adds `effective_from DATE`, `effective_to DATE`, `status VARCHAR(20) DEFAULT 'Active'`, `created_at_utc`, `created_by`.
6. `masterdata.product_barcodes` — Adds `barcode_type VARCHAR(30) DEFAULT 'EAN13'`, `packaging_id UUID`, `is_active BOOLEAN DEFAULT TRUE`, `created_at_utc`, `created_by`.

## B. 13 New Relational Tables (Migrations `005`, `006`, `007`)
7. `masterdata.product_types` (`id`, `tenant_id`, `code`, `name`, `is_stocked`, `is_bundle`, `is_returnable`, `default_allow_fraction`, `is_active`, `sort_order`, `created_at_utc`, `updated_at_utc`)
8. `masterdata.product_uoms` (`id`, `tenant_id`, `product_id`, `uom_id`, `is_base`, `allow_fraction`, `decimal_precision`, `is_purchase_uom`, `is_sales_uom`, `is_inventory_uom`, `is_active`, `created_at_utc`, `created_by`)
9. `masterdata.product_packaging` (`id`, `tenant_id`, `product_id`, `uom_id`, `packaging_level`, `length_cm NUMERIC(18,4)`, `width_cm NUMERIC(18,4)`, `height_cm NUMERIC(18,4)`, `gross_weight_kg NUMERIC(18,4)`, `net_weight_kg NUMERIC(18,4)`, `volume_cbm NUMERIC(18,6)`, `is_stackable`, `max_stack_layers`, `is_active`)
10. `masterdata.product_attributes` (`id`, `tenant_id`, `code`, `name`, `data_type`, `is_required`, `is_active`)
11. `masterdata.product_attribute_values` (`id`, `tenant_id`, `product_id`, `attribute_id`, `attribute_value`, `created_at_utc`, `created_by`)
12. `masterdata.product_images` (`id`, `tenant_id`, `product_id`, `file_object_id`, `file_name`, `content_type`, `file_size_bytes`, `checksum_sha256 CHAR(64)`, `is_primary`, `sort_order`, `uploaded_at_utc`, `uploaded_by`)
13. `masterdata.product_documents` (`id`, `tenant_id`, `product_id`, `document_type`, `file_object_id`, `file_name`, `content_type`, `file_size_bytes`, `checksum_sha256 CHAR(64)`, `issued_at DATE`, `expires_at DATE`, `uploaded_at_utc`, `uploaded_by`)
14. `masterdata.product_suppliers` (`id`, `tenant_id`, `product_id`, `supplier_id`, `supplier_product_code`, `is_preferred`, `min_order_qty NUMERIC(18,4)`, `lead_time_days INT`, `purchase_uom_id`, `status`, `created_at_utc`, `created_by`) — **ZERO purchase price column**
15. `masterdata.product_warehouse_settings` (`id`, `tenant_id`, `product_id`, `warehouse_id`, `min_stock_qty NUMERIC(18,4)`, `max_stock_qty NUMERIC(18,4)`, `reorder_point_qty NUMERIC(18,4)`, `putaway_preference`, `picking_preference`, `storage_constraints`, `status`, `updated_at_utc`, `updated_by`) — **ZERO stock balance column**
16. `masterdata.product_status_history` (`id`, `tenant_id`, `product_id`, `old_status`, `new_status`, `reason_code`, `reason`, `changed_at_utc`, `changed_by`)
17. `masterdata.product_change_logs` (`id`, `tenant_id`, `product_id`, `action`, `correlation_id`, `before_json JSONB`, `after_json JSONB`, `changed_at_utc`, `changed_by`)
18. `masterdata.product_import_jobs` (`id`, `tenant_id`, `idempotency_key VARCHAR(128)`, `file_name`, `status`, `total_rows`, `valid_rows`, `error_rows`, `created_by`, `created_at_utc`, `committed_at_utc`, `UNIQUE (tenant_id, idempotency_key)`)
19. `masterdata.product_import_rows` (`id`, `tenant_id`, `import_job_id`, `row_number`, `raw_sku`, `raw_name`, `raw_base_uom_code`, `validation_status`, `error_message`)
