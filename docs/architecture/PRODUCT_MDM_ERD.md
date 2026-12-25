# NERP Enterprise V3 — Product Master Data Management (`NERP-MDM-PRODUCT-V3`) ERD

> **Authority**: `ADR-030` | **Schema**: `masterdata.*` (19 relational tables, universal `FORCE RLS`)

```mermaid
erDiagram
    product_types ||--o{ products : "operational type"
    categories ||--o{ products : "taxonomy"
    brands ||--o{ products : "brand"
    uoms ||--o{ products : "base UOM"

    products ||--o{ product_uoms : "permitted UOMs"
    products ||--o{ product_uom_conversions : "effective-dated to-base factor"
    products ||--o{ product_packaging : "dimensions & weight"
    products ||--o{ product_barcodes : "normalized unique barcode"
    product_packaging ||--o{ product_barcodes : "packaging barcode"

    product_attributes ||--o{ product_attribute_values : "definition"
    products ||--o{ product_attribute_values : "value"
    products ||--o{ product_images : "image SHA-256"
    products ||--o{ product_documents : "doc SHA-256"

    products ||--o{ product_suppliers : "vendor cross-ref (no price)"
    products ||--o{ product_warehouse_settings : "min/max/ROP (no stock)"
    products ||--o{ product_status_history : "lifecycle audit"
    products ||--o{ product_change_logs : "before/after JSONB audit"

    product_import_jobs ||--o{ product_import_rows : "validate -> commit (idempotent)"
```

## Module Consumption Contracts
- **Pricing**: Consumes `product_id`, `status`, permitted `sales_uom`.
- **Procurement**: Consumes `product_id`, permitted `purchase_uom`, `product_suppliers` (MOQ/lead time).
- **Inventory / WMS**: Consumes `product_id`, `base_uom_id`, `tracking_mode`, `product_packaging`, `product_warehouse_settings`.
- **Sales & SFA**: Consumes `product_id`, `sku`, `name`, `sales_uom`, conversion snapshot, normalized `barcodes` (via SHA-256 verified `/api/v1/sfa/products/provision`).
