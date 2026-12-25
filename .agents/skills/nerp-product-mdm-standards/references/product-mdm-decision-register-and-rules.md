# Product Master V3 (`NERP-MDM-PRODUCT-V3`) — Locked Decision Register (`PRD-DEC-01`..`PRD-DEC-06`)

| ID | Decision Topic | Locked Enterprise Policy (`ADR-030`) |
|---|---|---|
| **PRD-DEC-01** | Product Code (SKU) Scope | Global unique per tenant (`UNIQUE (tenant_id, sku)`); never reused after transactions. Branch/warehouse variations live in `product_warehouse_settings`. |
| **PRD-DEC-02** | Bundle / Kit Product Type | Native configurable product type in `masterdata.product_types` (`STOCKED`, `NON_STOCK`, `SERVICE`, `BUNDLE_KIT`, `RETURNABLE_PACKAGING`) with `is_stocked`, `is_bundle`, `is_returnable` flags. |
| **PRD-DEC-03** | Fractional UOM Policy | Configured per product-UOM in `masterdata.product_uoms` (`allow_fraction BOOLEAN`, `decimal_precision INT CHECK (0..6)`). Default `FALSE` / `0` for discrete units (`PCS`), `TRUE` / `3` for bulk (`KG`/`LTR`). |
| **PRD-DEC-04** | Lot / Expiry / Serial Tracking Scope | Defined per product (`products.tracking_mode`), optionally inherited from category defaults on creation, and locked (`tracking_policy_locked = TRUE`) once any transaction occurs (`409 MDM_TRACKING_LOCKED`). |
| **PRD-DEC-05** | Post-Transaction UOM Conversion Changes | Effective-dated (`effective_from`/`effective_to`) & non-retroactive; transactions snapshot UOM + conversion factor so historical ledgers never mutate. Cycle-free guard (`409 MDM_UOM_CYCLE`). |
| **PRD-DEC-06** | Multi-Tenant Ownership & Shared Catalog | Tenant-scoped (`tenant_id`) with universal `FORCE ROW LEVEL SECURITY` (`app.current_tenant_id`); shared across branches within a tenant, strictly isolated across tenants. |

## Granular RBAC Permissions (9 Mandatory)
- `mdm:product:read`
- `mdm:product:create`
- `mdm:product:update`
- `mdm:product:activate`
- `mdm:product:deactivate`
- `mdm:product:import`
- `mdm:product:export`
- `mdm:product:manage_uom`
- `mdm:product:manage_tracking`
