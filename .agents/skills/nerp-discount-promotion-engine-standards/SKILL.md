---
name: nerp-discount-promotion-engine-standards
description: NERP Enterprise V3 Discount & Promotion Engine (NERP-DPE-V3 / ADR-032) engineering standards — Phase 1 BRS (NERP-DPE-BRS-001), locked Phase 2 Business Rules Matrix (DPE-OD-001..032), 14-table promotion.* PostgreSQL 16 schema, deterministic cart/line evaluation, eligible-only pro-rata allocation, concurrency-safe idempotent budget/quota reservations, SoD maker-checker, and HMAC-SHA256 signed SFA offline rule packages.
---

# NERP Enterprise V3 — Discount & Promotion Engine Standards (`NERP-DPE-V3` / `ADR-032`)

> **Source Specification**: `docs/specs/NERP_DISCOUNT_PROMOTION_ENGINE_PHASE_1_BRS.md` (`NERP-DPE-BRS-001` v1.0)
> **Architecture Decision**: `docs/adr/ADR-032-discount-promotion-engine-v3.md`
> **ERD**: `docs/architecture/PROMOTION_ENGINE_ERD.md` (14 relational tables in `promotion.*`, 15th PostgreSQL 16 schema)

## 1. Domain Boundaries & Strict Ownership
- **`NERP.Modules.Promotion`** owns ONLY: Campaigns, Promotions, Immutable Published Versions, Rules, Targets/Exclusions, Benefits, Approvals (SoD), Budgets/Quotas, Idempotent Usage Reservations, Evaluation Traces, Pro-Rata Allocations, and Signed SFA Offline Rule Packages.
- **Strictly Decoupled**: `NERP.Modules.Promotion.csproj` MUST reference ONLY `NERP.Domain.Shared` (zero EF Core, AspNetCore, Pricing, Sales, Inventory, Finance, or WPF references). Bridge to MasterData and Pricing exclusively via read-only application ports (`IPromotionMasterDataPort`, `IPromotionPricingPort`).
- **Zero Cross-Domain Direct Table Writes**: Promotion Engine NEVER writes stock ledger, Sales posted documents, tax ledger, or GL journals. Bonus goods are returned as structured bonus-line instructions for Sales/Inventory fulfillment.

## 2. Locked Phase 2 Business Rules Matrix (`DPE-OD-001`..`DPE-OD-032`)
1. **`DPE-OD-001` (Dedicated Schema)**: Separate domain `NERP.Modules.Promotion` and 15th PostgreSQL 16 schema `promotion.*` (universal `ENABLE + FORCE ROW LEVEL SECURITY` on `app.current_tenant_id`).
2. **`DPE-OD-002..005` (Stacking, Priority & Tie Conflict)**: Exclusive by default unless `is_stackable = true` inside an explicit rule group. Configured priority determines winner; unresolved equal-priority conflicts MUST fail explicitly with `409 PROMOTION_CONFLICT` (never silent pick). Best-benefit auto-selection applies ONLY when explicitly enabled by campaign policy.
3. **`DPE-OD-006..008` (Quantity Basis, Buy-X-Get-Y & Tax Order)**: Quantities are normalized to **Base UOM**. Buy-X-Get-Y awards whole qualifying multiples (`floor(qty / X) * Y`). Commercial discounts are deducted BEFORE tax basis (Tax domain owns PPN calculation).
4. **`DPE-OD-009..011` (Bonus & Bundle)**: Supports same-product and different-product bonus rewards as separate zero-priced bonus line instructions (no silent substitution on shortage). Bundle and Mix-and-Match are distinct benefit types.
5. **`DPE-OD-012` (Cart Allocation)**: Cart-level discounts allocate deterministically via **eligible-only pro-rata** with deterministic residual rounding onto the highest-value eligible line so `sum(allocated_discount) == total_cart_discount` exactly.
6. **`DPE-OD-013..017` (Budget, Quota & Usage Lifecycle)**: Optional monetary budget and redemption/quantity caps plus per-customer/period limits. Concurrency-safe, idempotent lifecycle: `reserve` at accepted order -> `consume` at commitment -> `release` on cancellation -> proportional `reverse` on return referencing original immutable allocation (never recalculate with today's rules). Simulation NEVER consumes quota (`DPE-FR-050`).
7. **`DPE-OD-018..020`, `026..028` (Governance, SoD & Immutability)**:
   - Lifecycle: `Draft -> PendingApproval -> Approved -> Published -> Suspended | Expired | Retired` (plus `Rejected` / `Cancelled`).
   - Published versions are strictly immutable (`409 PROMOTION_IMMUTABLE` on in-place edit) and carry a 64-char SHA-256 `content_hash`.
   - Segregation of Duties (SoD): Requester/creator CANNOT approve their own promotion (`403 PROMO_SOD_VIOLATION`).
   - Emergency publication requires separate permission `promo:emergency_publish` + audit trail.
   - Zero retroactive changes to posted Sales documents.
8. **`DPE-OD-021..022` (Phase Boundary)**: Consumer coupon marketplace and loyalty points wallet remain out of scope for core Phase 1-10.
9. **`DPE-OD-023..025`, `029..032` (Offline SFA & Safety)**:
   - Offline SFA packages are signed with **HMAC-SHA256** (`content_hash` + `signature_ref`) and NEVER embed signing keys or PII in DB or client payloads.
   - Rules marked `offline_supported = false` (`ONLINE_ONLY`) MUST be rejected during offline package compilation with `409 PROMOTION_RULE_UNSUPPORTED`.
   - Expired offline packages return `PROMOTION_PACKAGE_EXPIRED` (`requires-approval`); drifted/tampered offline transactions return `PROMOTION_REVALIDATION_REQUIRED` / `PROMOTION_PACKAGE_SIGNATURE_INVALID` (`manual-review`) — NEVER *last-write-wins*.
   - Store all timestamps in UTC (`TIMESTAMPTZ`) and evaluate using configured campaign business timezone.

## 3. Canonical Error Codes (BRS Section 14)
`PROMOTION_CONTEXT_INVALID`, `PROMOTION_NOT_ACTIVE`, `PROMOTION_NOT_ELIGIBLE`, `PROMOTION_RULE_UNSUPPORTED`, `PROMOTION_CONFIGURATION_INVALID`, `PROMOTION_CONFLICT`, `PROMOTION_QUOTA_EXCEEDED`, `PROMOTION_BUDGET_EXCEEDED`, `PROMOTION_PACKAGE_EXPIRED`, `PROMOTION_PACKAGE_SIGNATURE_INVALID`, `PROMOTION_REVALIDATION_REQUIRED`, `PROMOTION_ALLOCATION_FAILED`, `PROMOTION_USAGE_RESERVATION_CONFLICT`, `PROMO_SOD_VIOLATION`, `PROMOTION_IMMUTABLE`.

## 4. Numeric & Financial Discipline
- Use `decimal` (`NUMERIC(18,4)` for money/amounts, `NUMERIC(18,6)` for quantities/factors) everywhere. Zero `float`/`double`.
- All 14 relational tables live in `promotion.*` with `tenant_id UUID NOT NULL` and universal `FORCE ROW LEVEL SECURITY`.
