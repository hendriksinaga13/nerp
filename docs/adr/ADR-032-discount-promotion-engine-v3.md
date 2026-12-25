# ADR-032: Discount & Promotion Engine V3 (`NERP-DPE-V3`) — 14-Table Deterministic Campaign, Stacking, Pro-Rata Allocation & Signed Offline SFA Engine

- **Status**: Approved & Locked (Governance Lock — Wave DPE-0)
- **Date**: 2026-12-25
- **Source BRS**: `docs/specs/NERP_DISCOUNT_PROMOTION_ENGINE_PHASE_1_BRS.md` (`NERP-DPE-BRS-001` v1.0)
- **ERD**: `docs/architecture/PROMOTION_ENGINE_ERD.md`
- **Skill & Rule**: `.agents/skills/nerp-discount-promotion-engine-standards/SKILL.md`, `.agents/rules/nerp-discount-promotion-engine.md`

## Context
NERP Enterprise V3 requires a centralized, policy-driven, auditable Discount & Promotion Engine shared across Desktop WPF, Sales workflows, and Android SFA — cleanly separated from Pricing Engine (`ADR-031`), Sales document persistence, Inventory stock ledger, Tax calculation, and Finance GL posting.

## Decision
1. **Dedicated Module & 15th PostgreSQL 16 Schema (`DPE-OD-001`)**: Create strictly decoupled `NERP.Modules.Promotion` (referencing only `NERP.Domain.Shared`) backed by 14 relational tables in `promotion.*` with universal `ENABLE + FORCE ROW LEVEL SECURITY` on `app.current_tenant_id`. Preserve legacy `/api/v1/promotions` in `ComplianceAndPromotions` for backward compatibility and expose V3 under `/api/v1/campaigns` and `/api/v1/promo-engine/...`.
2. **Locked Business Rules (`DPE-OD-002`..`DPE-OD-032`)**:
   - Exclusive by default unless `is_stackable = true`; unresolved equal-priority ties fail explicitly (`409 PROMOTION_CONFLICT`).
   - Base-UOM quantity normalization; whole qualifying multiples for Buy-X-Get-Y (`floor(qty / X) * Y`); separate zero-priced bonus line instructions (Inventory owns stock fulfillment).
   - Commercial discount deducted before tax base; eligible-only deterministic pro-rata cart allocation persisted immutably for returns, tax, and finance.
   - Concurrency-safe idempotent budget/quota lifecycle (`reserve -> consume -> release / reverse`); simulation never consumes quota.
   - Immutable published versions (64-char SHA-256 `content_hash`, `409 PROMOTION_IMMUTABLE` on edit) and strict maker-checker SoD (`403 PROMO_SOD_VIOLATION`).
   - HMAC-SHA256 signed SFA offline rule packages (zero keys in DB/payload), `ONLINE_ONLY` guard (`409 PROMOTION_RULE_UNSUPPORTED`), and server revalidation without *last-write-wins* (`PROMOTION_PACKAGE_EXPIRED` / `PROMOTION_REVALIDATION_REQUIRED`).
   - Coupon marketplace and loyalty points wallet deferred beyond core Phase 1–10.

## Consequences
- Full auditability from Campaign -> Rule Version -> Evaluation Trace -> Pro-Rata Line Allocation -> Approval & Budget Ledger.
- Zero breaking changes to existing 146/146 checks or legacy `/api/v1/promotions`.
- Enforced permanently by `DPE-000` in `NERP.Foundation.Checks` and `run-nerp-audit.sh` (11 Skills / 10 Workspace Rules).
