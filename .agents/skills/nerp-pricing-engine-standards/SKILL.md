---
name: nerp-pricing-engine-standards
description: Authoritative engineering standard for NERP Enterprise V3 Pricing Engine (NERP-PRICING-ENGINE-V3, 14-table PostgreSQL 16 schema pricing.*, ADR-031). Enforce deterministic 10-stage selling-price evaluation, immutable published versions, semi-open [from, to) effective periods, explicit precedence & tie ambiguity errors (AMBIGUOUS_PRICE_CONFIGURATION), zero silent 0 fallback (NO_ELIGIBLE_PRICE), base-UOM quantity breaks, HMAC-SHA256 signed SFA offline packages, SoD manual overrides, and universal FORCE RLS.
---

# NERP Enterprise V3 — Pricing Engine Standards (`NERP-PRICING-ENGINE-V3`)

> **Locked Governance Baseline**: `ADR-031` | **Schema**: `pricing.*` (14th PostgreSQL 16 schema, 14 relational tables) | **Module**: `NERP.Modules.Pricing`

## 1. Strict Domain Ownership (Non-Negotiable)
- **Owned by `pricing`**: Selling price lists, immutable published versions, price list lines (with quantity breaks), scope assignments, customer contract prices, versioned precedence policies & rules, rounding policies, publication audit, evaluation/candidate traces, signed offline rule packages & assignments, and offline rule compatibility metadata.
- **Strictly NOT Owned by `pricing`**: Product/Customer identity (`masterdata`), Supplier purchase prices & POs (`procurement`), HPP/cost valuation & stock balances (`inventory`), Tax rates & PPN calculation (`compliance_promo`), and Sales orders/invoices/immutable order snapshots (`sales`).

## 2. Core Engineering Invariants
1. **Single Authoritative Deterministic Evaluator**: One evaluation definition for Desktop WPF, API, and SFA. Same inputs + rule version + `transaction_at` MUST always yield identical outputs regardless of DB row order.
2. **Immutable Published Versions**: Published `price_list_versions` and `pricing_policies` MUST NEVER be edited in-place. Changes create a new Draft -> Validate -> Publish (with SHA-256 `content_hash`) -> Retire lifecycle.
3. **Zero Hidden Precedence & Explicit Ambiguity Error**: Precedence is governed by versioned `pricing_policies` (`Contract 100 > Customer 80 > CustomerGroup 60 > Channel 40 > Branch 20 > General 10`). Equal-priority ties without an explicit tie-breaker MUST return `409 AMBIGUOUS_PRICE_CONFIGURATION` — never pick randomly.
4. **Zero Silent Zero Fallback**: Missing eligible price MUST return `404 NO_ELIGIBLE_PRICE`. Zero/negative prices are rejected (`400`) except explicit promo bonus lines.
5. **Semi-Open Effective Intervals `[from, to)`**: Prevents boundary overlaps on `price_lists`, `price_assignments`, and `customer_contract_prices`.
6. **Decimal-Only & Base-UOM Normalization**: Zero `float`/`double`. Prices use `NUMERIC(18,4)`, quantities/factors use `NUMERIC(18,6)`. Quantity breaks evaluate in **Base UOM** via Product Master conversions, and rounding follows `pricing.rounding_policies`.
7. **Immutable Sales Snapshots & SoD Manual Overrides**: Sales persists immutable pricing snapshots at order creation (no silent reprice). Manual price overrides require reason, RBAC, threshold check, and Segregation of Duties (`403 PRICING_SOD_VIOLATION`).
8. **Signed SFA Offline Rule Packages**: Packages include `schema_version`, `content_hash` (SHA-256), and `signature_ref` (HMAC-SHA256 — signing key NEVER stored in DB or client package). Unsupported rules return `ONLINE_ONLY`; expired packages trigger `PRICE_PACKAGE_EXPIRED` reconciliation (never last-write-wins).
9. **10 Granular RBAC Permissions**: `pricing:read`, `pricing:write`, `pricing:publish`, `pricing:retire`, `pricing:evaluate`, `pricing:simulate`, `pricing:contract:read`, `pricing:override:request`, `pricing:override:approve`, `pricing:offline:manage`.
10. **Universal Composite Tenant FKs & FORCE RLS**: All 14 `pricing.*` tables enforce `ENABLE` + `FORCE ROW LEVEL SECURITY` bound to `app.current_tenant_id` and composite `(tenant_id, id)` FKs.

## 3. References
- [14-Table ERD & Data Dictionary](references/pricing-engine-14-table-erd-and-dictionary.md)
- [Locked Policy Decision Register (PE-001..PE-024)](references/pricing-engine-decision-register-pe001-to-pe024.md)
