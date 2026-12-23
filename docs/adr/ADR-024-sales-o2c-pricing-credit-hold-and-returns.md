# ADR-024: Sales O2C Vertical Slice, Server-Authoritative Pricing, Credit Hold, Reservation & Returns

- **Date**: 2026-12-22
- **Status**: Accepted (Approved via `/grill-me phase 6`)
- **Owner**: Product Owner

## Locked Decisions
1. **Bounded Module**: `NERP.Modules.Sales` (PostgreSQL schema `sales`, fail-closed RLS) strictly decoupled from `MasterData` and `Inventory`; cross-module pricing, credit, and stock operations flow through `ISalesPricingCreditPort` and `ISalesInventoryPort`.
2. **O2C Document Flow**: Full `SalesQuotation -> SalesOrder -> Stock Reservation -> DeliveryOrder (partial delivery) -> SalesInvoice -> AR Outbox`, with optional direct SO creation without Quotation. Sequential numbering per `(tenant, legal_entity, doc_type, fiscal_year)`: `SQ-`, `SO-`, `DO-`, `INV-`, `SRET-`.
3. **Quotation Governance**: Mandatory `validUntilUtc` (expired quotations cannot convert -> `409`). Single-use conversion prevents duplicate SOs from one quotation (`409`).
4. **Server-Authoritative Pricing & Discount Approval**: Base unit prices are resolved server-side from active MasterData Price Lists. Line discounts exceeding the configured `MaxDiscountPercent` place the order in `PendingDiscountApproval` until approved by `sales:discount:approve`.
5. **Credit Limit & Credit Hold**: Confirmation checks `currentArExposure + openSoAmount + newOrderTotal > customer.CreditLimit`. Exceeding credit places the SO into `CreditHold` (blocking reservation/delivery) until released by explicit `sales:credit:override` permission + mandatory audit `reason`.
6. **Reservation, Partial Delivery & Cancellation**: Confirming an SO atomically reserves stock in Inventory. Posting a DO supports multiple partial deliveries, rejects over-delivery (`409`), releases reservation, and posts idempotent COGS stock issue. Cancelling an SO is permitted only before any DO and automatically releases reserved stock.
7. **Invoicing & Sales Returns**: Sales Invoice enforces `invoicedQty <= deliveredQty` (`409` on over-billing) with configurable `taxRatePercent` (never hardcoded) and emits `sales.invoice.posted_for_ar`. Sales Returns against delivered goods route to `RestockOnHand` or `Damaged` bucket in Inventory and emit `sales.return.credit_note_ready`.
