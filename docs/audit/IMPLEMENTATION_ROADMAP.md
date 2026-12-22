# NERP Enterprise V3 — Implementation Roadmap (`IMPLEMENTATION_ROADMAP.md`)

- **Audit Date**: 2026-12-22
- **Reference**: `docs/11-roadmap-acceptance.md` and `docs/audit/ARCHITECTURE_GAP_ANALYSIS.md`
- **Status**: Proposed — **Awaiting Product Owner Gate Approval (Phase 0 Gate)**

---

## Phase 0: Repository Discovery & Owner Decision Gate (Current Stage)

- **Deliverables (Completed in this audit)**:
  - `docs/audit/PROJECT_AUDIT.md`
  - `docs/audit/ARCHITECTURE_GAP_ANALYSIS.md`
  - `docs/audit/IMPLEMENTATION_ROADMAP.md`
  - `docs/audit/TECHNICAL_RISK_REGISTER.md`
- **Exit Gate (Required before Phase 1)**:
  1. Product Owner resolves the **Stack Decision** (Option A: C# WPF + ASP.NET Core + EF Core + Npgsql per locked ADR-002/003/005 **vs.** Option B: Supersede ADRs and continue on Kotlin + Compose Desktop + Ktor + jOOQ).
  2. Product Owner approves priority open ADRs (`ADR-009/017` Tenant topology, `ADR-010` Costing policy, `ADR-011` Negative stock policy, `ADR-012/013` Offline scope & edge topology, `ADR-015` Indonesia tax/statutory scope).

---

## Roadmap — Path A (Locked V3 Stack: C# WPF + ASP.NET Core + EF Core + Npgsql)

If the owner confirms **Option A (strict V3 locked stack)**, follow `docs/11-roadmap-acceptance.md` sequentially in vertical slices without blind mass-scaffolding:

| Phase | Scope | Exit Gate |
|---|---|---|
| **Phase 1: Engineering Foundation** | Create `NERP.sln`, `Directory.Build.props`, nullable enabled, analyzers, `NERP.Api`, `NERP.Worker`, `NERP.Desktop.Wpf`, `NERP.ArchitectureTests`, `NERP.IntegrationTests` (Testcontainers PostgreSQL 16), structured logging, `/health` + `/ready` + `/live`, OpenAPI, CI pipeline | Reproducible `dotnet build` & `dotnet test` in CI; architecture dependency tests pass |
| **Phase 2: Platform, Tenant & IAM** | Tenant, Legal Entity, Branch, Settings, IAM (Argon2id/OIDC/JWT, scoped RBAC), PostgreSQL RLS / tenant query filters, Audit Log, Device/Session registry | Cross-tenant isolation tests & permission escalation tests pass |
| **Phase 3: Master Data & Product** | Customer, Supplier, Product/SKU, UOM conversions, Barcode, Warehouse, Price List foundation, CSV/Excel import | Validation, duplicate prevention, tenant boundary tests pass |
| **Phase 4: Inventory Ledger & Costing** | Immutable stock ledger, balance projection + reconciliation, reservations, transfers (in-transit), stock count, approved costing method (ADR-010) | Concurrency allocation, idempotency replay, ledger-to-projection reconciliation tests pass |
| **Phase 5: Procurement Vertical Slice** | Requisition, RFQ, PO, GRN (partial receipt), Supplier Invoice 3-way match, AP handoff | Partial receipt, variance, approval, audit trail tests pass |
| **Phase 6: Sales O2C Vertical Slice** | Quotation, Sales Order, pricing/credit check, allocation, Delivery Order (partial), Invoice, Returns, AR handoff | Credit hold, partial delivery, return/reversal, AR reconciliation tests pass |
| **Phase 7: Cash, Treasury & GL** | COA, Double-Entry Journals, Period Close/Reopen, Cost Centers/Budgets, Cash/Bank receipts & payments, Financial Statements | Balanced journal invariants, closed-period block, subledger-to-GL reconciliation tests pass |
| **Phase 8: WMS & Distribution** | Bins/Locations, Putaway, Picking, Packing, Dispatch, Routes, Fleet, POD | Location traceability & throughput tests pass |
| **Phase 9: SFA & Approved Offline Sync** | Outbox/Inbox, device sync engine, encrypted local cache, conflict queue (non-LWW), remote revocation | Duplicate/reordered event, network drop, revocation tests pass |
| **Phase 10: BI, Tax, Integrations & Advanced** | Governed BI reports, Indonesia tax/e-Faktur compliance (verified rules), Trade Promotions, CRM, Webhooks | Lineage, tax rule verification, reliability tests pass |
| **Phase 11: Production Readiness** | Threat model review, load/performance testing, backup/PITR/restore DR drill, observability dashboards, runbooks, release sign-off | All release gates verified with evidence |

---

## Roadmap — Path B (Only if Owner Formally Supersedes ADR-002/003/005 to Keep Kotlin Stack)

If the owner approves an ADR superseding the .NET stack to preserve existing Kotlin work:
1. **Stage 1 (Baseline Hardening)**: Re-verify `./gradlew check --no-daemon`, add OpenAPI generation, add `/ready` & `/live` probes, add ArchUnit/module boundary checks, fix GitHub push 403 / CI verification.
2. **Stage 2 (Enterprise Multi-Tenancy & Reliability)**: Design & migrate `tenant_id` + RLS strategy (ADR-009/017), add Transactional Outbox/Inbox + worker runner, formalize offline conflict & local encryption rules.
3. **Stage 3 (Domain Expansion)**: Implement missing V3 domains in vertical slices (Sales Quotations, RFQ/Supplier Quotations, Cost Centers & Budgets, CRM, WMS, Distribution/Logistics, Indonesia Tax compliance).
4. **Stage 4 (Production Readiness)**: Load testing, security threat model & IDOR audit across all 139+ routes, automated backup/restore DR drill, and runbooks.

---

## Smallest Safe Next Step (After Owner Approval)

- **If Path A is chosen**: Create a minimal ADR-backed Phase 1 `.NET 8/9` solution skeleton (`NERP.sln`, `NERP.Api` with `/health`, `/ready`, `/live`, OpenAPI, and 1 PostgreSQL Testcontainers smoke test) in an approved branch/folder without deleting the existing Kotlin codebase.
- **If Path B is chosen**: Record the superseding ADR in `docs/adr/ADR-023-stack-continuation.md`, update `.agents/rules/nerp-architecture.md`, and run `./gradlew check --no-daemon` to establish a verified green baseline before adding OpenAPI + readiness probes.
