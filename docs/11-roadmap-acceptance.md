# 11 — Roadmap & Acceptance

## Phase 0: Repository discovery
Deliver: repository inventory, current architecture map, dependency map, risk register, gap analysis, implementation plan.
Gate: owner approves baseline and scope.

## Phase 1: Engineering foundation
Deliver: solution conventions, CI baseline, configuration/secrets, logging/health, test infrastructure, migration strategy.
Gate: reproducible local build and test.

## Phase 2: Platform, tenant, IAM
Deliver: tenant/legal entity/branch model, authentication, scoped authorization, audit, device/session foundation.
Gate: cross-tenant and permission tests pass.

## Phase 3: Master data and product
Deliver: customer, supplier, product, UOM, barcode, warehouse, price foundation.
Gate: validation, imports, duplicate handling, tenant scope.

## Phase 4: Inventory ledger and costing
Deliver: stock movement, reservation, transfer, count, valuation, reconciliation.
Gate: immutable ledger, concurrency, idempotency, costing policy approved and tested.

## Phase 5: Procurement vertical slice
Deliver: requisition/PO/receipt/invoice matching/AP handoff.
Gate: partial receipt, variance, approval, audit.

## Phase 6: Sales O2C vertical slice
Deliver: order/pricing/credit/allocation/shipment/invoice/AR.
Gate: partial delivery, returns, credit control, posting reconciliation.

## Phase 7: Cash and GL
Deliver: receipts/payments, journals, period controls, reconciliation, reports.
Gate: balanced journals and subledger-to-GL reconciliation.

## Phase 8: WMS and distribution
Deliver: bins, picking, packing, dispatch, route, POD.
Gate: traceability and warehouse throughput tests.

## Phase 9: SFA / offline
Deliver only approved offline workflows, device management, sync engine, conflict operations.
Gate: duplicate/reorder/network-loss/revocation tests.

## Phase 10: BI, integrations, advanced capabilities
Deliver: governed reports, integration hub, promotions, advanced analytics as approved.
Gate: lineage, permissions, reliability and performance.

## Phase 11: Production readiness
Deliver: security review, load test, DR drill, runbooks, monitoring, support model, release evidence.
Gate: every production readiness criterion approved.

## Definition of acceptance
Each story must include Given/When/Then or equivalent criteria, authorization rules, data effects, audit events, failure behavior, tests, and documentation. A screen is not accepted merely because it renders.
