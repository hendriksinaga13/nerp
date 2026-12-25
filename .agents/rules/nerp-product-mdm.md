---
trigger: always_on
---

# NERP Enterprise V3 — Product Master Data Management Rules (`NERP-MDM-PRODUCT-V3` / `ADR-030`)

1. **Strict Separation from Pricing, Costing & Stock**: NEVER store selling prices, purchase prices, HPP/cost valuation, or stock balances inside `masterdata.products`, `masterdata.product_suppliers`, or `masterdata.product_warehouse_settings`.
2. **Zero Duplicate Tables / Schemas**: Always extend `masterdata.*` non-destructively (`ALTER TABLE ... ADD COLUMN IF NOT EXISTS`). Never create a parallel `mdm` schema.
3. **Zero Operational Hard Delete**: Products with history MUST transition via `Draft -> Active -> Inactive -> Discontinued -> Archived` and record `masterdata.product_status_history`.
4. **Decimal-Only Conversions & Dimensions**: Conversion factors (`NUMERIC(18,6)`), dimensions (`NUMERIC(18,4)`), and MOQ/min/max quantities MUST use `decimal` — zero `float`/`double`. Enforce cycle-free UOM conversion (`409 MDM_UOM_CYCLE`).
5. **Normalized Unique Active Barcodes**: Normalize barcode strings before persistence; reject duplicate active barcodes across products (`409 MDM_BARCODE_CONFLICT`).
6. **Tracking Policy Lock & Optimistic Concurrency**: Reject tracking mode mutation when `tracking_policy_locked = TRUE` (`409 MDM_TRACKING_LOCKED`). Reject stale `expectedVersion` (`409 MDM_CONCURRENCY_CONFLICT`).
7. **Idempotent Two-Phase Import**: Batch imports MUST support `validate` -> `commit` with `UNIQUE (tenant_id, idempotency_key)` so retries never duplicate SKUs.
8. **Universal FORCE RLS & Composite Tenant FKs**: All 19 Product MDM tables MUST enforce `ENABLE` + `FORCE ROW LEVEL SECURITY` bound to `app.current_tenant_id` and composite `(tenant_id, id)` FKs.
9. **SFA Edge Catalog Provisioning**: `GET /api/v1/sfa/products/provision` MUST return only active permitted sales-UOM SKUs with conversion snapshots, barcodes, and a 64-char SHA-256 manifest.
