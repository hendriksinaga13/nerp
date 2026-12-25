# ADR-031: Pricing Engine V3 (`NERP-PRICING-ENGINE-V3`) — 14-Table Deterministic Selling-Price Evaluator

- **Status**: Accepted & Locked
- **Date**: 2026-12-25
- **Module**: `NERP.Modules.Pricing` (`pricing.*`)

## Context
Product Master V3 (`ADR-030`) strictly separated product identity from commercial pricing. Enterprise distribution across Desktop WPF, API, and Offline Android SFA requires a single authoritative deterministic selling-price evaluator with immutable published price list versions, explicit versioned precedence policies, base-UOM quantity breaks, unambiguous error codes (`NO_ELIGIBLE_PRICE`, `AMBIGUOUS_PRICE_CONFIGURATION`), immutable Sales Order pricing snapshots, SoD-governed manual price overrides, and HMAC-SHA256 signed offline rule packages.

## Decision
1. **Dedicated PostgreSQL 16 Schema `pricing.*` (14th schema, 14 relational tables)** with composite `(tenant_id, id)` FKs and universal `FORCE ROW LEVEL SECURITY`.
2. **Strict Selling-Price Boundary**: Zero supplier purchase prices, landed costs, HPP/costing, or stock balances inside `pricing.*`.
3. **Lock `PE-001` through `PE-024`** in `.agents/skills/nerp-pricing-engine-standards/references/pricing-engine-decision-register-pe001-to-pe024.md`.
4. **10 Granular RBAC Permissions**: `pricing:{read,write,publish,retire,evaluate,simulate,contract:read,override:request,override:approve,offline:manage}`.
5. **Staged Delivery**: Wave PE-0 (Governance) -> Waves PE-1..PE-5 (Schema, Versioning, Core Evaluator, UOM/Qty Breaks, Golden Tests) -> Waves PE-6..PE-10 (Promo/Tax/Sales Snapshot, SoD Override, Signed SFA Offline Packages & Desktop WPF Simulator).

## Consequences
- Legacy `masterdata.price_lists` remains 100% intact for backward compatibility while new commercial workflows adopt `pricing.*`.
- Permanently enforced by `.agents/skills/nerp-pricing-engine-standards/SKILL.md`, `.agents/rules/nerp-pricing-engine.md`, `run-nerp-audit.sh`, and `PE-000`..`PE-006` / `SQL-014` / `DESK-023`.
