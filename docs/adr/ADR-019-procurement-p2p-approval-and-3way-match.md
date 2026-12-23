# ADR-019 / ADR-021: Procurement P2P Vertical Slice, Approval SoD, 3-Way Match & Document Numbering

- **Date**: 2026-12-22
- **Status**: Accepted (Approved via `/grill-me Phase 5`)
- **Owner**: Product Owner

## Locked Decisions
1. **Bounded Module**: `NERP.Modules.Procurement` (PostgreSQL schema `procurement`, fail-closed RLS) with zero direct dependency on `NERP.Modules.Inventory` or other modules; inventory stock posting occurs via `IInventoryProcurementPort`.
2. **P2P Flow**: Full `PurchaseRequisition -> PurchaseOrder -> GoodsReceipt -> SupplierInvoice -> AP Outbox`, with optional direct PO creation without PR (permission-gated).
3. **Approval Matrix & Segregation of Duties (`ADR-021`)**: Configurable nominal threshold per tenant/legal entity. POs above threshold enter `PendingApproval` and cannot be approved by their creator (`403 PROC_SOD_VIOLATION`).
4. **Partial Receipt, Over-Receipt & Cancellation**: Multiple partial GRNs supported; `received > ordered` is rejected (`409 PROC_OVER_RECEIPT`). PO status transitions automatically (`Approved -> PartiallyReceived -> FullyReceived`), with audited `CloseShort`. POs cannot be cancelled once any GRN is posted (`409`).
5. **3-Way Match & Price Variance**: `invoiceQty <= grnReceivedQty` strictly enforced (`409`). Price variances within configurable tolerance are recorded and approved (`MatchedApproved` -> emits `procurement.invoice.approved_for_ap`). Variances exceeding tolerance enter `BlockedVariance` until approved by `procurement:variance:approve` with mandatory reason.
6. **Purchase Returns**: Returns against posted GRNs issue stock out via `IInventoryProcurementPort` and emit `procurement.return.debit_note_ready` outbox events.
7. **Document Numbering & Multi-Currency (`ADR-019`)**: Sequential per `(tenant_id, legal_entity_id, doc_type, fiscal_year)` (e.g., `PO-2026-000001`), storing `currency_code`, `exchange_rate NUMERIC(18,6)`, and base currency totals.
