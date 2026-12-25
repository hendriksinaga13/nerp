# ADR-033: Sales Pricing Integration V3 (`NERP-SPI-V3`) — Server-Authoritative Pricing, Promotion & Tax Orchestration with Immutable Sales Commercial Snapshots

- **Status**: Approved & Locked (Governance Lock — Wave SPI-0)
- **Date**: 2026-12-25
- **Source BRS**: `docs/specs/NERP_SALES_PRICING_INTEGRATION_PHASE_1_BRS.md` (`NERP-SPI-BRS-001` v1.0)
- **ERD**: `docs/architecture/SALES_PRICING_INTEGRATION_ERD.md`
- **Skill & Rule**: `.agents/skills/nerp-sales-pricing-integration-standards/SKILL.md`, `.agents/rules/nerp-sales-pricing-integration.md`

## Context
With Product MDM V3 (`ADR-030`), Pricing Engine V3 (`ADR-031`), and Discount & Promotion Engine V3 (`ADR-032`) complete, NERP Enterprise V3 requires a single server-authoritative orchestration layer inside `NERP.Modules.Sales` (`sales.*`) that connects Pricing, Promotion, and Tax into the Sales Cart → Order → Invoice → Cancel/Return lifecycle without duplicating any domain calculation logic.

## Decision
1. **Pure Orchestration via Ports**: `NERP.Modules.Sales` delegates base price resolution to `ISalesPricingPort`, cart promotion & pro-rata allocation to `ISalesPromotionPort`, and PPN tax calculation to `ISalesTaxPort`. Zero fallback pricing or duplicate promotion code in Sales or WPF.
2. **Locked Policies (`SPI-OD-001`..`SPI-OD-024`)**:
   - Material cart edits bump `cart_revision`; committing an outdated revision fails explicitly (`409 SALES_CALCULATION_STALE`).
   - Commit commands enforce tenant-scoped `idempotency_key` (`409 SALES_IDEMPOTENCY_CONFLICT` on payload mismatch).
   - Snapshot created on Submit and locked immutably at Approved/Confirmed/Posted (`409 SALES_SNAPSHOT_IMMUTABLE`).
   - Manual overrides require Maker-Checker SoD (`403 SALES_SOD_VIOLATION`) and mandatory recalculation of promotions & tax.
   - Returns reference original immutable snapshot lines via `sales.sales_return_commercial_links` for exact proportional discount/tax/credit reversal.
3. **Database Extension**: Add 6 relational tables in `sales.*` via migration `002_sales_commercial_carts_snapshots_overrides_rls.sql` (universal `FORCE RLS`, `NUMERIC(18,4)/(18,6)`), preserving 100% compatibility with existing `sales.*` endpoints.

## Consequences
- Single consistent commercial calculation path across Desktop WPF, REST API, and future SFA offline sync reconciliation.
- Enforced permanently by `SPI-000` in `NERP.Foundation.Checks` and `run-nerp-audit.sh` (**12 Skills / 11 Workspace Rules**).
