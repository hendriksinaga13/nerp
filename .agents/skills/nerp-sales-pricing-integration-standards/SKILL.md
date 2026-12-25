---
name: nerp-sales-pricing-integration-standards
description: NERP Enterprise V3 Sales Pricing Integration (NERP-SPI-V3 / ADR-033) engineering standards — Phase 1 BRS (NERP-SPI-BRS-001), locked Phase 2 Commercial Workflow & Policy Matrix (SPI-OD-001..024), 6 commercial tables in sales.* (FORCE RLS), strict Pricing -> Promotion -> Tax orchestration without duplicating algorithms, stale revision & idempotency guards, Maker-Checker override SoD, and return lineage to original immutable snapshots.
---

# NERP Enterprise V3 — Sales Pricing Integration Standards (`NERP-SPI-V3` / `ADR-033`)

> **Source Specification**: `docs/specs/NERP_SALES_PRICING_INTEGRATION_PHASE_1_BRS.md` (`NERP-SPI-BRS-001` v1.0)
> **Architecture Decision**: `docs/adr/ADR-033-sales-pricing-integration-v3.md`
> **ERD**: `docs/architecture/SALES_PRICING_INTEGRATION_ERD.md` (6 commercial tables in `sales.*`, universal `FORCE RLS`)

## 1. Strict Orchestration Boundary (Zero Algorithm Duplication)
- **Sales orchestrates; owning domains calculate**: `NERP.Modules.Sales` MUST NEVER duplicate Pricing, Promotion, or Tax calculation algorithms and MUST NEVER directly read or write private tables in `pricing.*`, `promotion.*`, or `compliance_promo.*`.
- Bridge exclusively via read-only application ports (`ISalesPricingPort`, `ISalesPromotionPort`, `ISalesTaxPort`) implemented in `NERP.Api/Adapters/SalesCommercialPortAdapters.cs`.
- **Visible Failure Policy**: Distinguish strictly between *"no promotion eligible"* vs *"evaluation failed"*. Pricing/Promotion/Tax failure MUST NEVER silently substitute zero price or omit promotions. Commit/posting fails closed.

## 2. Locked Commercial Policy Matrix (`SPI-OD-001`..`SPI-OD-024`)
1. **`SPI-OD-001..004`, `017..018` (Commitment Point & Snapshot Lock)**:
   - Draft carts recalculate on material changes (incrementing `cart_revision`).
   - Submitting/committing creates a header+line commercial snapshot (`sales_commercial_snapshots` + `sales_commercial_snapshot_lines`).
   - Approved/Confirmed/Posted snapshots are strictly immutable (`409 SALES_SNAPSHOT_IMMUTABLE`). Invoices inherit committed order snapshots; Quote-to-Order carries snapshot only while valid.
2. **`SPI-FR-006..008`, `016` (Stale Revision & Idempotency)**:
   - Committing with `expectedRevision != currentCartRevision` MUST fail with **`409 SALES_CALCULATION_STALE`**.
   - Commit commands require an `idempotency_key` (unique per tenant): exact replay returns the existing snapshot; same key with different payload/input hash MUST fail with **`409 SALES_IDEMPOTENCY_CONFLICT`**.
3. **`SPI-OD-005..009` (Orchestration Sequence & Quota)**:
   - Authoritative sequence: **MDM Context Validation → Pricing Engine (`ISalesPricingPort`) → Promotion Engine (`ISalesPromotionPort`, pro-rata allocation) → Tax Engine (`ISalesTaxPort`, PPN on post-commercial-discount DPP)**.
   - Promotion quota is reserved at accepted commitment; simulation/draft evaluation NEVER consumes quota.
4. **`SPI-OD-010`, `022` (Governed Manual Override & SoD)**:
   - Overrides are governed commands persisted in `sales.sales_commercial_overrides`, NEVER direct mutation of calculated fields.
   - Maker-Checker SoD enforced server-side (`403 SALES_SOD_VIOLATION` on self-approval). Approved overrides trigger mandatory promotion + tax recalculation before snapshot lock.
5. **`SPI-OD-015..016`, `019` (Return & Cancellation Lineage)**:
   - Returns and credit notes MUST reference the original immutable commercial snapshot (`sales.sales_return_commercial_links`), computing proportional discount reversal, tax reversal, and net credit from original snapshot lines — NEVER recalculating using today's rules.
   - Cancellation releases/reverses reserved/consumed promotion usage through the Promotion Engine contract.

## 3. Canonical Error Codes (BRS Section 16)
`SALES_CALCULATION_STALE`, `SALES_PRICE_NOT_FOUND`, `SALES_PROMOTION_EVALUATION_FAILED`, `SALES_TAX_CALCULATION_FAILED`, `SALES_COMMERCIAL_CONTEXT_INVALID`, `SALES_OVERRIDE_APPROVAL_REQUIRED`, `SALES_SNAPSHOT_IMMUTABLE`, `SALES_IDEMPOTENCY_CONFLICT`, `SALES_DOMAIN_VERSION_UNSUPPORTED`, `SALES_SOD_VIOLATION`.

## 4. Numeric & Security Discipline
- `decimal` (`NUMERIC(18,4)` money / `NUMERIC(18,6)` qty & factors) everywhere; zero `float`/`double`.
- All 6 new `sales.*` commercial tables enforce `ENABLE + FORCE ROW LEVEL SECURITY` on `app.current_tenant_id`.
