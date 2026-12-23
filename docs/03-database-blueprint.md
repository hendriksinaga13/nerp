# 03 — Database Blueprint

## Core standards
- PostgreSQL as transactional database.
- EF Core + Npgsql as approved ORM/provider.
- UUID primary keys; evaluate UUIDv7 for write-heavy tables.
- `numeric(p,s)` for money and quantities; map to .NET `decimal`.
- `timestamptz` for UTC instants.
- Store currency ISO code and explicit precision/rounding policy.
- Use `created_at`, `created_by`, `updated_at`, `updated_by` where applicable.
- Add `tenant_id` to tenant-owned data and scope all reads/writes.
- Use explicit FK, unique, check constraints and indexes.
- Use migrations under version control.

## Canonical platform entities
- tenants
- legal_entities
- branches
- warehouses
- warehouse_locations
- users / roles / permissions / role_permissions / user_scopes
- devices / sessions
- currencies / exchange_rates
- fiscal_years / fiscal_periods
- document_sequences
- audit_events
- outbox_messages / inbox_messages
- idempotency_records

## Business entities (illustrative)
- customers, customer_addresses, customer_contacts
- suppliers, supplier_addresses
- products, product_barcodes, product_uoms, product_categories
- price_lists, price_list_items, discount_rules
- sales_orders, sales_order_lines, allocations, shipments, shipment_lines
- sales_invoices, invoice_lines, sales_returns
- purchase_orders, purchase_order_lines, goods_receipts, supplier_invoices
- warehouses, bins, stock_ledger_entries, stock_balances, reservations, stock_counts
- ar_invoices, ar_receipts, ar_allocations
- ap_invoices, ap_payments
- gl_accounts, journal_entries, journal_lines, accounting_periods

These are conceptual names, not a finalized ERD. Confirm aggregate boundaries and cardinalities before migrations.

## Tenant isolation
1. Derive tenant scope from authenticated identity and authorized context.
2. Apply tenant filters in application queries and command handlers.
3. Include tenant in unique constraints where business keys are tenant-specific.
4. Validate cross-tenant foreign key references.
5. Consider PostgreSQL RLS as defense in depth; test connection-pool/session context reset.
6. Add automated tests that attempt cross-tenant reads and writes.
7. Treat background jobs and integration consumers as privileged attack surfaces.

## Ledger model
Inventory ledger and GL journal are append-only after posting. A posted entry records:
- immutable source document reference,
- posting batch,
- tenant/legal entity/branch scope,
- actor and timestamp,
- quantity/value/currency,
- reason and reversal reference,
- correlation and idempotency keys.

Balances may be maintained as projections, but must reconcile to ledger totals. Do not edit balances directly as a substitute for posting.

## Concurrency and idempotency
- Use unique idempotency keys scoped to tenant + operation.
- Use unique source references to prevent duplicate posting.
- Use optimistic concurrency for mutable aggregates.
- Use database constraints to protect critical invariants.
- Test concurrent allocation, payment allocation, and duplicate message delivery.

## Indexing and performance
Index tenant scope plus common filters/sort keys. Use partial indexes only when query patterns justify them. Review `EXPLAIN (ANALYZE, BUFFERS)` for critical queries with representative data. Avoid indexing every column.

## Migration policy
- Generate migration.
- Inspect migration code and SQL.
- Test upgrade from previous supported version.
- Test fresh install.
- Test rollback strategy or documented forward-fix.
- Assess lock duration, table rewrite, index build, and backfill impact.
- Back up before production migration and verify restore path.
- Never run production migration without explicit approval.

## Retention and deletion
Define legal retention, anonymization, archival, and erasure policy per data class. Posted ledger records generally require retention; personal data handling needs jurisdictional review.
