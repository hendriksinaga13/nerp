# ADR-010 / ADR-011 / ADR-020: Inventory Costing, Negative Stock Policy, Tracking & Ledger Invariants

- **Date**: 2026-12-22
- **Status**: Accepted (Approved via `/grill-me phase 4`)
- **Owner**: Product Owner

## Locked Decisions
1. **Costing & Valuation (`ADR-010`)**: Configurable per Legal Entity / Item Class supporting **Moving Weighted Average (default)** and **FIFO (layer-based)** using exact `decimal` (`NUMERIC(18,4..6)`).
2. **Negative Stock Policy (`ADR-011`)**: **Blocked by default** (`409 Conflict` / `INV_INSUFFICIENT_STOCK`). Controlled override is permitted ONLY when the actor holds `inventory:negative:override` permission AND provides a non-empty `reasonCode` recorded in audit logs.
3. **Stock Buckets**: Separate `OnHand`, `Reserved`, `Available (OnHand - Reserved)`, `InTransit`, and `Damaged` per `(tenant_id, warehouse_id, product_id, lot_no)`.
4. **Product Tracking (`ADR-020`)**: Dynamically enforced per SKU `ItemTrackingRequirement`: `None`, `Lot` (requires `lotNo`), `LotAndExpiry` (requires `lotNo` + `expiryDate`, FEFO-ready), and `Serial` (unique `serialNo`, unit `qty = 1`).
5. **Inter-Warehouse Transfer**: Explicit 2-step flow: **Transfer Issue** (`OnHand` source → `InTransit`) followed by **Transfer Receipt** (`InTransit` → `OnHand` destination, supporting shortage/variance with mandatory reason).
6. **Idempotency & Concurrency**: Every stock mutation requires a tenant-scoped `Idempotency-Key` (duplicate replay returns original result without double posting) and atomic per-balance locking to prevent concurrent overselling.
7. **Immutable Ledger, Reversal, Reconciliation & Outbox**: `inventory.stock_ledger_entries` is 100% append-only (PostgreSQL trigger blocks `UPDATE`/`DELETE`). Corrections use reversal entries (`reverses_entry_id`). Ledger-vs-projection reconciliation endpoint verifies exact balance integrity. Financial stock postings atomically emit `OutboxMessage` (`inventory.stock.posted`) for Procurement, Sales, and GL integration.
