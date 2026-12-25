# Pricing Engine V3 (`NERP-PRICING-ENGINE-V3`) — Locked Policy Decision Register (`PE-001`..`PE-024`)

| ID | Policy Area | Locked Decision (`ADR-031`) |
|---|---|---|
| **PE-001** | Price List Model | Hybrid: central baseline + controlled branch overrides via `price_assignments`. |
| **PE-002** | Precedence Ranking | Explicit versioned ranking: `Contract (100) > Customer (80) > CustomerGroup (60) > Channel (40) > Branch (20) > General (10)`. |
| **PE-003** | Equal-Priority Conflict | Strict priority; equal tie without tie-breaker returns `409 AMBIGUOUS_PRICE_CONFIGURATION`. |
| **PE-004** | Customer vs Contract | Active approved Contract price beats Customer-specific price list. |
| **PE-005** | Branch vs Central | Branch overrides Central only when explicit active branch assignment exists. |
| **PE-006** | Quantity Break Basis | Evaluated in **Base UOM** via Product Master conversion; displayed back in requested UOM. |
| **PE-007** | Discount Stacking | Default exclusive (best single discount) unless rule explicitly sets `stackable = true`. |
| **PE-008** | Sequential Discounts | Explicit per rule (`Additive` or `Compounding`), default `Compounding`. |
| **PE-009** | Cart-Level Promos | Proportional allocation across eligible lines via Discount & Promotion contract. |
| **PE-010** | Bonus Items | Separate zero-priced promo line with explicit trace; never mutates main line unit price. |
| **PE-011** | Price Lock | Immutable pricing snapshot persisted on Sales Order creation. |
| **PE-012** | Post-Order Reprice | Zero silent reprice; explicit user action with reason & audit required. |
| **PE-013** | Stale Offline Package | Flagged `PRICE_PACKAGE_EXPIRED` -> routed to reconciliation queue (no last-write-wins). |
| **PE-014** | Manual Price Override | RBAC + threshold + SoD (`requester != approver`, `403 PRICING_SOD_VIOLATION`) + full audit. |
| **PE-015** | Multi-Currency | Follows Legal Entity & Price List currency; mismatch returns `400 CURRENCY_NOT_SUPPORTED`. |
| **PE-016** | Rounding Policy | Explicit `pricing.rounding_policies` per `(tenant_id, currency_code)` (e.g. IDR scale 0 `AwayFromZero`). |
| **PE-017** | Discount vs Tax Order | Commercial discount applied before tax (DPP = Net Amount) delegated to Tax Engine. |
| **PE-018** | Zero / Negative Prices | Rejected (`400`); zero price allowed only on explicit promo bonus lines. |
| **PE-019** | Retroactive Pricing | Forbidden on posted documents; adjustments via credit/debit notes. |
| **PE-020** | Walk-in Customer | Allowed via controlled generic walk-in customer per tenant/branch. |
| **PE-021** | Warehouse-Specific Price | Disabled by default unless explicit `WAREHOUSE` scope is enabled. |
| **PE-022** | Contract Price Visibility | Protected by dedicated `pricing:contract:read` permission. |
| **PE-023** | Tax-Inclusive Price | Configured explicitly via `price_lists.is_tax_inclusive`. |
| **PE-024** | Evaluation Retention | Persist online transactions, errors/ambiguities, overrides & offline syncs; simulations bounded. |
