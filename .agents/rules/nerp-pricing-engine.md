---
trigger: always_on
---

# NERP Enterprise V3 — Pricing Engine Rules (`NERP-PRICING-ENGINE-V3` / `ADR-031`)

1. **Selling Prices Only**: NEVER mix supplier purchase prices, procurement quotations, landed costs, HPP/cost valuation, or stock balances into `pricing.*`.
2. **Deterministic & Traceable Evaluation**: Same inputs + rule version + `transaction_at` MUST always return the exact same result and explanation trace. Never rely on undocumented SQL `ORDER BY`.
3. **Zero Silent Fallbacks or Random Tie-Breaking**: Return `404 NO_ELIGIBLE_PRICE` when no eligible price exists and `409 AMBIGUOUS_PRICE_CONFIGURATION` on equal-priority ties without tie-breaker.
4. **Immutable Published Versions**: Never update a `Published` `price_list_version` or `pricing_policy` in-place; always create a new draft version and publish with SHA-256 `content_hash`.
5. **Decimal-Only & Base-UOM Normalization**: Zero `float`/`double`. Prices use `NUMERIC(18,4)`, quantities use `NUMERIC(18,6)`. Quantity breaks evaluate in Base UOM and round strictly per `pricing.rounding_policies`.
6. **Signed SFA Offline Packages & Safe Reconciliation**: Sign offline rule packages with HMAC-SHA256 (never store signing keys in DB or client payloads), reject incompatible rules as `ONLINE_ONLY`, and route stale packages as `PRICE_PACKAGE_EXPIRED` (never last-write-wins).
7. **Manual Override SoD & Contract Visibility**: Enforce `403 PRICING_SOD_VIOLATION` when requester attempts self-approval on overrides, and gate contract prices with `pricing:contract:read`.
8. **Universal FORCE RLS & Composite Tenant FKs**: All 14 `pricing.*` tables MUST enforce `ENABLE` + `FORCE ROW LEVEL SECURITY` bound to `app.current_tenant_id` and composite `(tenant_id, id)` FKs.
