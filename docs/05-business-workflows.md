# 05 — Business Workflows

## Order-to-cash (O2C)
1. Customer and credit status validation.
2. Price and discount determination by effective date and precedence.
3. Sales order capture and validation.
4. Credit check and approval if required.
5. Inventory availability and allocation.
6. Pick, pack, dispatch, and proof of delivery.
7. Invoice creation/posting.
8. AR open item creation.
9. Receipt capture and allocation.
10. GL posting and reconciliation.

Support partial allocation, partial shipment, backorder, cancellation, returns, credit notes, and disputes through explicit state transitions.

## Procure-to-pay (P2P)
1. Purchase requisition or replenishment proposal.
2. Supplier and contract/price validation.
3. Purchase order approval.
4. Goods receipt with quantity/quality checks.
5. Supplier invoice capture.
6. Two-way/three-way matching based on policy.
7. AP posting.
8. Payment proposal, approval, execution, and reconciliation.

## Inventory
- Receipt, putaway, transfer, reservation, pick, ship, return, adjustment, count, quarantine, release, and disposal.
- Every movement has source, destination, quantity, UOM, reason, actor, and posting reference.
- Serial/lot/expiry traceability is enabled where product policy requires it.

## Van sales / SFA
- Assign route, customers, rep, vehicle, and van stock.
- Download only authorized data to device.
- Record visits, orders, deliveries, collections, and returns.
- Sync with idempotent event identifiers.
- Reconcile opening stock + load - sales - returns - closing stock.
- Define offline credit and cash acceptance limits before enabling.

## State machine discipline
For each document define allowed transitions, who may perform them, validation, side effects, reversal path, and audit event. Avoid free-form status updates.
