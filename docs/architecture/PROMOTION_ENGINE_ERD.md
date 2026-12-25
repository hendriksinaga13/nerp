# NERP Enterprise V3 — Discount & Promotion Engine ERD (`promotion.*`)

> **Authority**: `ADR-032` (`NERP-DPE-V3`) | **BRS**: `NERP-DPE-BRS-001` | **Schema**: `promotion.*` (15th PostgreSQL 16 schema, **14 relational tables**, universal `FORCE ROW LEVEL SECURITY`)

```mermaid
erDiagram
    CAMPAIGNS ||--o{ PROMOTIONS : contains
    PROMOTIONS ||--o{ PROMOTION_VERSIONS : versions
    PROMOTION_VERSIONS ||--o{ PROMOTION_RULES : defines
    PROMOTION_VERSIONS ||--o{ PROMOTION_TARGETS : scopes
    PROMOTION_VERSIONS ||--o{ PROMOTION_BENEFITS : awards
    PROMOTION_VERSIONS ||--o{ PROMOTION_APPROVALS : audited_by
    PROMOTIONS ||--o{ PROMOTION_BUDGETS : caps
    PROMOTION_BUDGETS ||--o{ PROMOTION_USAGE_RESERVATIONS : tracks
    PROMOTION_EVALUATIONS ||--o{ PROMOTION_ALLOCATIONS : distributes
    PROMOTION_OFFLINE_PACKAGES ||--o{ PROMOTION_OFFLINE_ASSIGNMENTS : assigned_to
    PROMOTION_RULE_COMPATIBILITY {
        uuid id PK
        uuid tenant_id
        text rule_type
        text rule_version
        boolean offline_supported
        text limitation_code
    }
```

## 14 Relational Tables (`promotion.*`)

| # | Migration | Table | Purpose & Key Constraints |
| :-: | :--- | :--- | :--- |
| 1 | `001_promotion_core.sql` | `promotion.campaigns` | Campaign container (`code`, `name`, `owner_name`, `objective`, `cost_center_ref`, `business_timezone`, `status`, semi-open `[effective_from, effective_to)`), `UNIQUE (tenant_id, code)`. |
| 2 | `001_promotion_core.sql` | `promotion.promotions` | Promotion header (`campaign_id`, `code`, `name`, `promotion_type`, `priority`, `exclusivity_group`, `is_stackable`, `status`, `version`), `UNIQUE (tenant_id, code)`. |
| 3 | `001_promotion_core.sql` | `promotion.promotion_versions` | Immutable versions (`promotion_id`, `version_no`, `status`, `published_at_utc`, `published_by`, 64-char SHA-256 `content_hash`), `UNIQUE (tenant_id, promotion_id, version_no)`. |
| 4 | `001_promotion_core.sql` | `promotion.promotion_rules` | Versioned rule definitions (`version_id`, `rule_code`, `rule_type`, `schema_version`, `priority`, `condition_json` JSONB). |
| 5 | `001_promotion_core.sql` | `promotion.promotion_targets` | Target & exclusion scopes (`version_id`, `target_type`, `target_id`, `target_code`, `is_exclusion`). |
| 6 | `001_promotion_core.sql` | `promotion.promotion_benefits` | Benefit actions (`version_id`, `benefit_type`, `discount_percent` `NUMERIC(9,4)`, `discount_amount` `NUMERIC(18,4)`, `min_qty` `NUMERIC(18,6)`, `min_amount` `NUMERIC(18,4)`, `buy_qty`, `free_qty`, `reward_product_id`, `reward_uom_id`, `max_discount_cap`, `bundle_price`). |
| 7 | `001_promotion_core.sql` | `promotion.promotion_approvals` | Maker-checker SoD audit trail (`version_id`, `action`, `requested_by`, `reviewed_by`, `decision`, `reason`, `is_emergency`, `decided_at_utc`). |
| 8 | `002_promotion_budgets_evals.sql` | `promotion.promotion_budgets` | Monetary & redemption caps (`promotion_id`, `max_budget_amount`, `reserved_budget_amount`, `consumed_budget_amount`, `max_redemptions`, `reserved_redemptions`, `consumed_redemptions`, `per_customer_limit`). |
| 9 | `002_promotion_budgets_evals.sql` | `promotion.promotion_usage_reservations` | Concurrency-safe idempotent usage ledger (`budget_id`, `idempotency_key`, `document_id`, `customer_id`, `status`, `reserved_amount`, `reserved_qty`), `UNIQUE (tenant_id, idempotency_key)`. |
| 10 | `002_promotion_budgets_evals.sql` | `promotion.promotion_evaluations` | Evaluation trace header (`context_hash`, `result_status`, `error_code`, `currency_code`, `total_discount`, `total_bonus_qty`, `correlation_id`, `evaluated_at_utc`, `evaluated_by`). |
| 11 | `002_promotion_budgets_evals.sql` | `promotion.promotion_allocations` | Immutable per-line pro-rata allocation snapshot (`evaluation_id`, `document_type`, `document_id`, `line_no`, `product_id`, `promotion_version_id`, `allocated_discount`, `bonus_qty`, `reward_product_id`, `trace_hash`). |
| 12 | `003_promotion_offline_rls.sql` | `promotion.promotion_offline_packages` | HMAC-SHA256 signed SFA rule bundle (`version`, `schema_version`, `valid_from_utc`, `valid_to_utc`, `content_hash`, `signature_ref`, `payload_json` — zero secrets). |
| 13 | `003_promotion_offline_rls.sql` | `promotion.promotion_offline_assignments` | Package assignments (`package_id`, `scope_type`, `scope_id`, `assigned_at_utc`, `assigned_by`). |
| 14 | `003_promotion_offline_rls.sql` | `promotion.promotion_rule_compatibility` | Offline compatibility matrix (`rule_type`, `rule_version`, `offline_supported`, `limitation_code`), `UNIQUE (tenant_id, rule_type, rule_version)`. |
