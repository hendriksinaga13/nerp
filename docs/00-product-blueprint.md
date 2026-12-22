# 00 — Product Blueprint

## Product vision
NERP Enterprise V3 is a configurable enterprise resource planning platform for distributors. It should support different distribution models without forcing every customer into one rigid workflow.

## Target operating models
- General trading and wholesale distribution.
- FMCG and fast-moving consumer goods.
- Food and beverage distribution.
- Building materials and industrial supplies.
- Pharmaceutical/regulated distribution (only after specialized compliance requirements are defined).
- Multi-branch and multi-warehouse distributors.
- Van sales / pre-sales / telesales / modern trade / general trade.

## Personas
- Owner / executive: profitability, cash, growth, risk.
- Finance manager: GL, AR/AP, cash, tax, period close.
- Sales manager: target, pricing, customer credit, sales performance.
- Sales representative: visits, orders, collections, stock-on-van.
- Warehouse manager: receiving, putaway, picking, dispatch, count.
- Procurement: supplier, purchase planning, PO, receipt, invoice match.
- Operations manager: branch, fleet, route, delivery, service level.
- IT administrator: users, security, integrations, monitoring.

## Product principles
1. Configuration over customer-specific forks.
2. Financial and inventory traceability.
3. API-first, desktop productivity.
4. Secure tenant and branch isolation.
5. Offline capability only where explicitly safe.
6. Auditable approvals and segregation of duties.
7. Reports traceable to source transactions.
8. Incremental delivery with vertical slices.

## Product capability tiers (proposed)
- Core: master data, sales, purchasing, inventory, AR/AP, GL, basic reporting.
- Advanced: WMS, pricing agreements, route distribution, SFA, promotions, cash/bank reconciliation.
- Enterprise: multi-entity, intercompany, advanced approvals, BI, integration hub, edge operations, consolidation.

## Non-functional targets to approve
Do not invent numerical targets. Establish measurable SLOs for:
- Concurrent users by tenant and deployment.
- API p95/p99 latency by endpoint class.
- Posting throughput and queue lag.
- Availability and maintenance windows.
- Recovery Point Objective (RPO) and Recovery Time Objective (RTO).
- Maximum offline duration and sync backlog.
- Data retention and audit availability.
- Supported desktop OS/runtime versions.

## Scope control
Every feature needs: persona, business outcome, process, data ownership, permissions, acceptance criteria, telemetry, and support model. Features without a clear owner or policy remain out of implementation scope.
