# NERP Enterprise V3 — Critical Workflows & Invariants

## 1. Document lifecycle baseline
Suggested lifecycle:
`draft → submitted → pending_approval → approved → posted → partially_fulfilled/closed`
Alternative terminal states may include `rejected`, `cancelled`, `reversed`. Each document type must define its allowed state transitions. Never allow arbitrary status updates.

A posted document is immutable. Correction uses a linked reversal/correction document.

## 2. Purchase-to-Pay (P2P)
1. Purchase request (optional by policy).
2. Approval.
3. Purchase order.
4. One or more goods receipts; support partial receipt and discrepancy.
5. Quality/quantity disposition.
6. Supplier invoice.
7. Three-way match (PO, receipt, invoice) with tolerances.
8. AP open item creation.
9. Supplier payment and allocations.
10. Accounting posting and reconciliation.

Invariants:
- Receipt quantity cannot exceed tolerance without approval.
- Invoice matching cannot exceed allowed received/ordered quantity without exception approval.
- Return must reference original receipt/lot where traceability is required.
- Landed cost allocation must reconcile to source charges and allocation basis.
- Payment allocations cannot exceed available payment or open item amounts except explicit credit/advance workflows.

## 3. Order-to-Cash (O2C)
1. Quotation or sales order.
2. Customer/credit validation.
3. Pricing and promotion calculation.
4. Stock availability and reservation.
5. Picking and packing.
6. Delivery order / shipment.
7. Partial or complete proof of delivery.
8. Invoice posting according to approved invoice trigger.
9. AR open item creation.
10. Receipt, allocation and reconciliation.

Invariants:
- Client cannot dictate trusted price/tax/discount/stock.
- Price and promotion snapshots are retained.
- Reservation is not physical issue.
- Dispatch and customer delivery are distinct events.
- Return references original invoice/delivery where required.
- Credit override is authorized and audited.

## 4. Inventory posting
One database transaction should:
1. Validate tenant, scope, document state and idempotency key.
2. Lock affected balance rows in deterministic order to reduce deadlocks.
3. Validate stock policy and status/lot/serial rules.
4. Append immutable ledger entries.
5. Update balance projection.
6. Apply reservation changes if applicable.
7. Apply valuation/costing event.
8. Write outbox event.
9. Mark source document posted.
10. Commit.

All effects must rollback together. Define unique idempotency/source constraints so retries cannot duplicate business effect.

## 5. Stock balance
Baseline dimensions:
`tenant, legal_entity, branch, warehouse, location, product, lot, serial (when applicable), stock_status, owner/consignment (when applicable)`.

Conceptual:
`available = eligible_on_hand - active_reservations`.
Do not subtract quarantine/damaged/blocked stock as if all stock had same availability. Define availability by status and allocation policy.

Balance projection must be rebuildable/reconcilable from ledger + reservations + explicit operational states.

## 6. Transfer
- Transfer order has source and destination.
- Dispatch creates in-transit stock movement.
- Receipt confirms actual received quantity and discrepancy.
- Partial receipt is supported.
- Lost/damaged in transit requires explicit disposition and accounting treatment.
- Do not represent transfer as a single direct source decrement and destination increment if it hides in-transit state.

## 7. Costing
Design must support FIFO and moving weighted average, but policy remains open until approved.
Test:
- purchase at multiple costs,
- partial issue across layers,
- return to supplier,
- customer return,
- transfer,
- landed cost,
- damaged stock,
- backdated movement,
- negative stock if ever permitted,
- cost recalculation and period close.

Do not conflate FEFO picking with FIFO financial valuation.

## 8. AR/AP
- Open item is created from posted invoice/bill or approved adjustment.
- Payment/receipt is separate from allocation.
- One payment may allocate to many open items.
- One open item may receive many allocations.
- Unapplied cash remains visible.
- Reversal of payment reverses allocations and accounting effect coherently.
- Reconcile open items to GL control accounts.

## 9. Journal posting
Before posting:
- source is valid and idempotent,
- accounting period is open,
- accounts are active and permitted,
- dimensions are valid,
- total debit equals total credit,
- currency and FX policy is applied,
- posting rule version is recorded.

After posting:
- no ordinary update/delete,
- reversal/correction is linked,
- period lock prevents unauthorized posting,
- subledger reconciliation is available.

## 10. Hybrid synchronization
- Event ID stable and globally unique.
- Event schema version explicit.
- Producer writes business data and outbox row in one local transaction.
- Consumer records inbox/idempotency before applying effects.
- Retry is bounded and observable.
- Out-of-order events are handled by aggregate version/sequence or domain policy.
- Conflict case is durable and assigned to a workflow.
- Dead-letter replay is operator-controlled and audited.
- Central/edge authority is explicit per domain and operation.
