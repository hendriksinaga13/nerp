# ADR-029: Customer Master Data V3 (`NERP-MDM-CUSTOMER-V3`) — Hybrid Ownership, 21-Table Relational MDM & SFA Provisioning

- **Status**: Accepted
- **Date**: 2026-12-25
- **Specification Baseline**: `NERP-MDM-CUSTOMER-V3` (`NERP_CUSTOMER_MASTER_V3.md`)
- **Owners**: NERP Enterprise V3 Core Architecture & MDM Domain

## Context
`NERP.Modules.MasterData` currently persists customers in a single flat table (`masterdata.customers`). Enterprise multi-branch distribution requires strict separation of central customer identity from effective-dated branch/salesman/territory assignments, multi-address & GPS coordinates, multi-contact channels, encrypted/masked sensitive identifiers, approval-governed change requests (SoD), duplicate detection & transaction-safe merge, controlled batch import, and scoped offline provisioning to NERP SFA Android.

## Decision
1. **Adopt `NERP-MDM-CUSTOMER-V3` inside `NERP.Modules.MasterData` (`masterdata.*` schema)** (`CUS-DEC-11`) for 100% non-destructive upgrade compatibility across all 13 NERP V3 schemas.
2. **Lock All 11 Business Governance Decisions (`CUS-DEC-01..11`)** in `.agents/skills/nerp-customer-mdm-standards/references/customer-mdm-decision-register-and-rules.md`:
   - **Hybrid ownership**: central identity in `masterdata.customers`, branch scope via `customer_branch_assignments`, effective-dated salesman responsibility via `customer_sales_assignments` (zero permanent `salesman_id` on `customers`).
   - **Zero operational hard delete**: lifecycle states `Draft -> Active -> Inactive / Blocked -> Archived`.
   - **PII protection**: encrypted `customer_identifiers` + SHA-256 `identifier_search_hash` + default API masking + `mdm:customer:view_sensitive` RBAC.
   - **SoD & Safe Merge**: `customer_change_requests` (`reviewed_by != requested_by`, `403 MDM_SOD_VIOLATION`), duplicate candidate scoring, and transaction-safe merge restricted to `mdm:customer:merge`.
   - **SFA Android**: assigned-only subset with SHA-256 manifest; offline edits submitted strictly as proposals.
3. **Deliver Incrementally in Waves `CUST-0` → `CUST-5`** with universal fail-closed `FORCE ROW LEVEL SECURITY`, composite `(tenant_id, id)` foreign keys, direct relational EF Core 8 configurations (`PostgresMasterDataRepository`), and automated audit gate enforcement (`CUST-000` + `run-nerp-audit.sh`).

## Consequences
- Eliminates duplicate customers across branches while strictly enforcing branch/salesman data scope and zero-leakage SFA offline provisioning.
- Preserves 100% backward compatibility for existing `Sales`, `Finance`, `Distribution`, and `SfaSync` integrations.
