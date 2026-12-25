# NERP Enterprise V3 — Pricing Engine (`NERP-PRICING-ENGINE-V3`) ERD & Pipeline

> **Authority**: `ADR-031` | **Schema**: `pricing.*` (14th PostgreSQL 16 schema, 14 relational tables, universal `FORCE RLS`)

```mermaid
erDiagram
    price_lists ||--o{ price_list_versions : "immutable versions"
    price_list_versions ||--o{ price_list_lines : "product/UOM/qty-break"
    price_lists ||--o{ price_assignments : "scope & priority"
    pricing_policies ||--o{ pricing_policy_rules : "precedence rules"
    pricing_policies ||--o{ pricing_evaluations : "governs"
    pricing_evaluations ||--o{ pricing_evaluation_candidates : "audit trace"
    offline_rule_packages ||--o{ offline_package_assignments : "branch/salesman/device"
    price_list_versions ||--o{ offline_rule_packages : "compiled & signed"
```

## 10-Stage Deterministic Evaluation Pipeline
1. Validate Tenant, Legal Entity, Branch, Product, UOM, Quantity (`> 0`), Currency & `transaction_at`.
2. Resolve Eligible Published Price Lists & Active Contracts (semi-open `[effective_from, effective_to)`).
3. Collect Candidate Base Prices with full source reference (`price_list_id`, `version_no`, `line_id`).
4. Apply Versioned Precedence Policy (`Contract 100 > Customer 80 > CustomerGroup 60 > Channel 40 > Branch 20 > General 10`; tie -> `409 AMBIGUOUS_PRICE_CONFIGURATION`; none -> `404 NO_ELIGIBLE_PRICE`).
5. Normalize Price to Requested UOM using Product Master V3 effective-dated `NUMERIC(18,6)` conversion.
6. Apply Base-UOM Quantity Break (`min_qty <= base_qty <= max_qty`).
7. Evaluate Discount & Promotion Engine contract (default exclusive unless `stackable = true`; separate bonus lines).
8. Apply `pricing.rounding_policies` (`scale`, `rounding_mode`).
9. Delegate Taxable Basis (DPP = Net Amount) to Tax Engine contract.
10. Emit Structured Explanation Trace & persist immutable Sales Order pricing snapshot.
