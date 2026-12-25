---
name: nerp-product-mdm-standards
description: Authoritative engineering standard for NERP Enterprise V3 Product Master Data Management (NERP-MDM-PRODUCT-V3, 19-table PostgreSQL 16 relational model in masterdata.*, ADR-030). Enforce strict separation from Pricing/Costing/Stock, NUMERIC UOM conversions, normalized unique barcodes, tracking policy lock, idempotent validate/commit import, universal FORCE RLS, and SFA edge catalog subset provisioning.
---

# NERP Enterprise V3 — Product Master Data Management Standards (`NERP-MDM-PRODUCT-V3`)

> **Locked Governance Baseline**: `ADR-030` | **Schema**: `masterdata.*` (19 relational tables: 6 non-destructively upgraded + 13 new) | **Module**: `NERP.Modules.MasterData`

## 1. Strict Domain Boundary (Non-Negotiable)
- **Owned by Product Master**: product identity, product types, categories, brands, permitted product UOMs, effective-dated UOM-to-base conversions, normalized barcodes, packaging/dimensions, flexible attributes, image/document metadata (SHA-256), supplier-product mapping, warehouse operational parameters, status history, structured change logs, and idempotent batch import.
- **Strictly NOT Owned by Product Master**: selling prices (Pricing), purchase prices/POs (Procurement), stock balances/ledgers (Inventory), HPP/cost valuation (Costing), sales transactions (Sales), and promotions (Pricing). Other modules reference `product_id` via domain/API contracts.

## 2. Core Engineering Invariants
1. **Relational-First & Zero Duplicate Tables**: Reuse existing `masterdata.products`, `categories`, `brands`, `uoms`, `product_uom_conversions`, and `product_barcodes` via non-destructive `ALTER TABLE ... ADD COLUMN IF NOT EXISTS`. Never create a parallel `mdm` schema.
2. **Global Tenant SKU Uniqueness & Zero Hard Delete**: `UNIQUE (tenant_id, sku)`. Products with transactions are NEVER hard-deleted; transition status (`Draft -> Active -> Inactive -> Discontinued -> Archived`) with `product_status_history`.
3. **Explicit Numeric UOM & Cycle-Free Conversions**: Conversion factors MUST use `NUMERIC(18,6)` / C# `decimal` (zero `float`/`double`). Conversions are effective-dated and cycle-free (`409 MDM_UOM_CYCLE`). Historical transactions snapshot UOM & factor so conversion changes never retroactively alter past documents.
4. **Normalized Tenant-Unique Barcodes**: Normalize barcode before save; one active barcode MUST NOT point to two different active products (`409 MDM_BARCODE_CONFLICT`).
5. **Tracking Policy Lock**: Products with `Lot`, `Serial`, or `LotAndExpiry` tracking lock their tracking policy (`tracking_policy_locked = TRUE`) once used in a transaction (`409 MDM_TRACKING_LOCKED`).
6. **Optimistic Concurrency & Structured Audit**: All updates require `expectedVersion` (`409 MDM_CONCURRENCY_CONFLICT`) and emit structured before/after JSONB entries in `product_change_logs` + correlation ID.
7. **Idempotent Two-Phase Batch Import**: Bulk imports MUST support `POST /api/v1/products/import/validate` and `POST /api/v1/products/import/commit` guarded by `UNIQUE (tenant_id, idempotency_key)`.
8. **9 Granular RBAC Permissions**: `mdm:product:read`, `mdm:product:create`, `mdm:product:update`, `mdm:product:activate`, `mdm:product:deactivate`, `mdm:product:import`, `mdm:product:export`, `mdm:product:manage_uom`, `mdm:product:manage_tracking`.
9. **SFA Offline Edge Catalog Provisioning**: `GET /api/v1/sfa/products/provision` returns ONLY active permitted sales-UOM products, conversion snapshots, barcodes, and a 64-char SHA-256 manifest — never inactive/archived items or internal secrets.
10. **Universal Composite Tenant FKs & FORCE RLS**: Every table in `masterdata.*` MUST enable `ENABLE ROW LEVEL SECURITY` + `FORCE ROW LEVEL SECURITY` scoped to `app.current_tenant_id` and composite `(tenant_id, id)` FKs.

## 3. References
- [19-Table ERD & Data Dictionary](references/product-mdm-19-table-erd-and-dictionary.md)
- [Decision Register (PRD-DEC-01..06) & Business Rules](references/product-mdm-decision-register-and-rules.md)
