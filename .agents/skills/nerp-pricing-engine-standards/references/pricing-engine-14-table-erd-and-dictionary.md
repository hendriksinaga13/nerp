# Pricing Engine V3 (`NERP-PRICING-ENGINE-V3`) — 14-Table ERD & Data Dictionary

All 14 tables reside in schema `pricing` (14th PostgreSQL 16 schema in NERP V3) with universal `ENABLE` + `FORCE ROW LEVEL SECURITY` bound to `NULLIF(current_setting('app.current_tenant_id', true), '')::uuid` and composite `(tenant_id, id)` foreign keys.

## A. Price Management & Versioning (9 Tables)
1. `pricing.price_lists` (`id`, `tenant_id`, `legal_entity_id`, `code`, `name`, `currency_code CHAR(3)`, `is_tax_inclusive`, `status`, `effective_from TIMESTAMPTZ`, `effective_to TIMESTAMPTZ`, `version BIGINT`, `created_at_utc`, `created_by`, `updated_at_utc`, `updated_by`)
2. `pricing.price_list_versions` (`id`, `tenant_id`, `price_list_id`, `version_no INT`, `status`, `published_at_utc`, `published_by`, `content_hash CHAR(64)`, `created_at_utc`, `created_by`) — immutable once `Published`
3. `pricing.price_list_lines` (`id`, `tenant_id`, `version_id`, `product_id`, `uom_id`, `unit_price NUMERIC(18,4) CHECK (> 0)`, `min_qty NUMERIC(18,6) CHECK (>= 0)`, `max_qty NUMERIC(18,6)`, `line_status`)
4. `pricing.price_assignments` (`id`, `tenant_id`, `price_list_id`, `scope_type`, `scope_id`, `priority INT`, `effective_from TIMESTAMPTZ`, `effective_to TIMESTAMPTZ`, `status`)
5. `pricing.customer_contract_prices` (`id`, `tenant_id`, `contract_id`, `customer_id`, `product_id`, `uom_id`, `currency_code CHAR(3)`, `unit_price NUMERIC(18,4) CHECK (> 0)`, `effective_from TIMESTAMPTZ`, `effective_to TIMESTAMPTZ`, `status`, `created_at_utc`, `created_by`)
6. `pricing.pricing_policies` (`id`, `tenant_id`, `code`, `name`, `version_no INT`, `status`, `effective_from TIMESTAMPTZ`, `effective_to TIMESTAMPTZ`, `published_at_utc`, `published_by`)
7. `pricing.pricing_policy_rules` (`id`, `tenant_id`, `policy_id`, `rule_code`, `priority INT`, `condition_type`, `action_type`, `config_json JSONB`)
8. `pricing.rounding_policies` (`id`, `tenant_id`, `currency_code CHAR(3)`, `scale INT CHECK (0..6)`, `rounding_mode`, `scope`, `is_active`)
9. `pricing.pricing_publications` (`id`, `tenant_id`, `aggregate_type`, `aggregate_id`, `version_id`, `content_hash CHAR(64)`, `published_at_utc`, `actor_id`)

## B. Evaluation Trace & Signed Offline Rule Packages (5 Tables)
10. `pricing.pricing_evaluations` (`id`, `tenant_id`, `context_hash CHAR(64)`, `policy_version_id`, `result_status`, `error_code`, `currency_code`, `unit_price NUMERIC(18,4)`, `net_amount NUMERIC(18,4)`, `correlation_id`, `evaluated_at_utc`, `evaluated_by`)
11. `pricing.pricing_evaluation_candidates` (`id`, `tenant_id`, `evaluation_id`, `source_type`, `source_id`, `candidate_price NUMERIC(18,4)`, `priority INT`, `decision`, `reason_code`)
12. `pricing.offline_rule_packages` (`id`, `tenant_id`, `version`, `schema_version`, `valid_from_utc TIMESTAMPTZ`, `valid_to_utc TIMESTAMPTZ`, `content_hash CHAR(64)`, `signature_ref VARCHAR(128)`, `payload_json JSONB`, `created_at_utc`, `created_by`)
13. `pricing.offline_package_assignments` (`id`, `tenant_id`, `package_id`, `scope_type`, `scope_id`, `assigned_at_utc`, `assigned_by`)
14. `pricing.pricing_rule_compatibility` (`id`, `tenant_id`, `rule_type`, `rule_version`, `offline_supported BOOLEAN`, `limitation_code`)
