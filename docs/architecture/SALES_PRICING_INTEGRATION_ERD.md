# NERP Enterprise V3 — Sales Pricing Integration ERD (`sales.*` Commercial Extension)

> **Authority**: `ADR-033` (`NERP-SPI-V3`) | **BRS**: `NERP-SPI-BRS-001` | **Schema**: `sales.*` (Migration `002_sales_commercial_carts_snapshots_overrides_rls.sql`, **6 new relational tables**, universal `FORCE ROW LEVEL SECURITY`)

```mermaid
erDiagram
    SALES_CARTS ||--o{ SALES_CART_LINES : contains
    SALES_CARTS ||--o{ SALES_COMMERCIAL_SNAPSHOTS : commits_to
    SALES_COMMERCIAL_SNAPSHOTS ||--o{ SALES_COMMERCIAL_SNAPSHOT_LINES : allocates
    SALES_COMMERCIAL_SNAPSHOTS ||--o{ SALES_COMMERCIAL_OVERRIDES : governed_by
    SALES_COMMERCIAL_SNAPSHOTS ||--o{ SALES_RETURN_COMMERCIAL_LINKS : reversed_by
```

## 6 Commercial Relational Tables in `sales.*`

| # | Table | Purpose & Key Constraints |
| :-: | :--- | :--- |
| 1 | `sales.sales_carts` | Persisted Sales cart with `cart_revision`, `last_evaluated_revision`, `last_input_hash` (`CHAR(64)`), `last_result_hash` (`CHAR(64)`), `legal_entity_id`, `branch_id`, `customer_id`, `sales_channel`, `currency_code`, `contract_id`, `transaction_at`, `status`, `version`. |
| 2 | `sales.sales_cart_lines` | Cart line items (`cart_id`, `line_no`, `product_id`, `uom_id`, `quantity` `NUMERIC(18,6)`, `override_unit_price` `NUMERIC(18,4)`, `notes`), `UNIQUE (tenant_id, cart_id, line_no)`. |
| 3 | `sales.sales_commercial_snapshots` | Immutable Sales-owned commercial snapshot header (`cart_id`, `document_type`, `document_id`, `document_status`, `cart_revision`, `idempotency_key`, `input_hash`, `result_hash`, `gross_subtotal`, `total_discount`, `taxable_base`, `total_tax`, `net_payable`, `total_bonus_qty`, `is_locked`, `locked_at_utc`, `trace_json` JSONB), `UNIQUE (tenant_id, idempotency_key)`. |
| 4 | `sales.sales_commercial_snapshot_lines` | Per-line commercial breakdown (`snapshot_id`, `line_no`, `product_id`, `uom_id`, `quantity`, `conversion_factor`, `base_unit_price`, `price_source_type`, `price_list_id`, `price_list_version_no`, `gross_amount`, `allocated_discount`, `net_before_tax`, `tax_rate_percent`, `tax_amount`, `line_net_payable`, `bonus_qty`, `reward_product_id`, `applied_promo_codes`). |
| 5 | `sales.sales_commercial_overrides` | Governed manual override audit & Maker-Checker SoD (`snapshot_id`, `line_no`, `override_type`, `original_amount`, `requested_amount`, `reason_code`, `comment`, `status`, `requested_by`, `reviewed_by`, `decided_at_utc`). |
| 6 | `sales.sales_return_commercial_links` | Immutable return/credit note lineage (`return_document_id`, `original_snapshot_id`, `original_line_no`, `returned_qty`, `proportional_discount_reversal`, `proportional_tax_reversal`, `proportional_net_credit`, `created_at_utc`, `created_by`). |
