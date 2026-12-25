# NERP Enterprise V3 — Sales Pricing Integration Workspace Rule (`ADR-033`)

All changes touching `src/NERP.Modules.Sales/**/SalesCommercial*`, `src/NERP.Modules.Sales/Persistence/Migrations/002_*`, `src/NERP.Api/Endpoints/SalesCommercialEndpoints.cs`, `src/NERP.Api/Adapters/SalesCommercialPortAdapters.cs`, or Desktop WPF Sales Commercial Cart UI MUST obey:

1. **Zero Algorithm Duplication**: `NERP.Modules.Sales` NEVER duplicates Pricing, Promotion, or Tax calculation logic and NEVER accesses other domains' tables directly. Always call `ISalesPricingPort`, `ISalesPromotionPort`, and `ISalesTaxPort`.
2. **Stale Revision & Idempotency Guards**: Material cart edits MUST increment `cart_revision`. Committing a stale revision MUST return `409 SALES_CALCULATION_STALE`. Same `idempotency_key` with different payload MUST return `409 SALES_IDEMPOTENCY_CONFLICT`.
3. **Immutable Commercial Snapshots**: Once locked (`Approved` / `Confirmed` / `Posted`), `sales_commercial_snapshots` and `sales_commercial_snapshot_lines` are immutable (`409 SALES_SNAPSHOT_IMMUTABLE`). Publishing new price lists or promotions NEVER alters historical snapshots.
4. **Governed Override SoD**: Manual price/discount overrides MUST enforce Maker-Checker SoD (`403 SALES_SOD_VIOLATION`) and trigger mandatory recalculation upon approval.
5. **Return Lineage**: Sales returns MUST reference original `sales_commercial_snapshots` via `sales_return_commercial_links` with proportional discount/tax/credit reversal — NEVER recalculating using today's prices or promotions.
6. **PostgreSQL 16 Universal FORCE RLS & Zero Regression**: All 6 new `sales.*` commercial tables MUST enforce `ENABLE + FORCE ROW LEVEL SECURITY` on `app.current_tenant_id`, use `NUMERIC(18,4)/(18,6)`, and preserve 100% backward compatibility with existing Sales endpoints.
