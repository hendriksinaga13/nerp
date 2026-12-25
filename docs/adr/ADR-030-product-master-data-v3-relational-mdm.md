# ADR-030: Product Master Data V3 (`NERP-MDM-PRODUCT-V3`) — 19-Table Relational MDM

- **Status**: Accepted & Locked
- **Date**: 2026-12-25
- **Module**: `NERP.Modules.MasterData` (`masterdata.*`)

## Context
Phase 3 introduced 6 baseline tables (`uoms`, `categories`, `brands`, `products`, `product_uom_conversions`, `product_barcodes`). Enterprise distribution, warehousing, procurement, and SFA operations require configurable product types, permitted per-product UOM policies, effective-dated non-retroactive UOM conversions, normalized multi-packaging barcodes, flexible attributes, media/document SHA-256 metadata, supplier cross-references (without purchase prices), per-warehouse planning parameters (without stock balances), tracking policy lock, structured before/after change logs, idempotent two-phase batch imports, and SHA-256 verified SFA edge catalog provisioning.

## Decision
1. **Extend `masterdata.*` non-destructively** (6 upgraded tables + 13 new tables = **19 relational tables** across migrations `005`, `006`, `007`). Zero duplicate `mdm` schema.
2. **Strict Domain Ownership**: Product Master NEVER stores selling prices, purchase prices, HPP/costing, or stock balances.
3. **Lock `PRD-DEC-01` through `PRD-DEC-06`**:
   - Global unique SKU per tenant (`UNIQUE (tenant_id, sku)`).
   - Native configurable `product_types` (`STOCKED`, `NON_STOCK`, `SERVICE`, `BUNDLE_KIT`, `RETURNABLE_PACKAGING`).
   - Fractional UOM policy per product-UOM (`allow_fraction`, `decimal_precision`).
   - Per-product tracking mode locked after first transaction (`409 MDM_TRACKING_LOCKED`).
   - Effective-dated, cycle-free (`409 MDM_UOM_CYCLE`), non-retroactive `NUMERIC(18,6)` UOM conversions.
   - Universal tenant isolation via `FORCE ROW LEVEL SECURITY` + composite `(tenant_id, id)` FKs.
4. **9 Granular RBAC Permissions**: `mdm:product:{read,create,update,activate,deactivate,import,export,manage_uom,manage_tracking}`.

## Consequences
- 100% backward compatible with all existing Phase 3–10 Sales, Procurement, Inventory, WMS, Finance, and SFA endpoints.
- Preserves the exact 13 `Postgres*Repository.cs` count (`IProductMdmRepository` implemented directly on `PostgresMasterDataRepository`).
- Enforced permanently by `.agents/skills/nerp-product-mdm-standards/SKILL.md`, `.agents/rules/nerp-product-mdm.md`, `run-nerp-audit.sh`, and `PROD-000`..`PROD-004` / `SQL-013` / `DESK-022`.
