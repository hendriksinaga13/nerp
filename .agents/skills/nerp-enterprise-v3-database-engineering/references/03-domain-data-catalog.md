# NERP Enterprise V3 — Domain Data Catalog (Logical Baseline)

This is a logical catalog, not final physical DDL. Every table still needs a data dictionary, lifecycle, FK, unique constraints, indexes, tenant strategy, and test cases.

## 1. Platform
```text
platform.tenants
platform.legal_entities
platform.branches
platform.warehouses
platform.warehouse_locations
platform.regions
platform.fiscal_years
platform.document_sequences
platform.tenant_settings
platform.branch_settings
```
Core relationships: tenant 1:N legal_entities; legal_entity 1:N branches; branch 1:N warehouses; warehouse 1:N locations.

## 2. IAM
```text
iam.users
iam.user_profiles
iam.roles
iam.permissions
iam.role_permissions
iam.user_role_assignments
iam.user_scope_assignments
iam.user_sessions
iam.mfa_methods
iam.api_clients
iam.login_events
iam.access_policies
```
Keep identity credentials and HR employee profile separated. Support role + scope assignment and least privilege.

## 3. Master data
```text
mdm.parties
mdm.party_addresses
mdm.party_contacts
mdm.party_identifiers
mdm.party_bank_accounts
mdm.customers
mdm.customer_sites
mdm.customer_credit_profiles
mdm.suppliers
mdm.supplier_sites
mdm.supplier_products
mdm.principals
mdm.product_categories
mdm.brands
mdm.units_of_measure
mdm.products
mdm.product_uoms
mdm.product_barcodes
mdm.product_branch_settings
mdm.product_attributes
mdm.employees
```
Party is a reusable identity concept; customer/supplier/principal are roles/profiles. Define whether one party can play multiple roles. Product base UOM is canonical; conversion rows need effective date/version strategy if conversions can change.

## 4. Pricing
```text
pricing.price_groups
pricing.price_lists
pricing.price_list_versions
pricing.price_list_lines
pricing.customer_price_assignments
pricing.discount_rules
pricing.promotions
pricing.promotion_conditions
pricing.promotion_rewards
pricing.promotion_scopes
pricing.promotion_redemptions
pricing.price_approvals
```
Price lists and rules are effective-dated and versioned. Sales document stores applied price and promotion snapshots.

## 5. Procurement
```text
procurement.purchase_requests
procurement.purchase_request_lines
procurement.purchase_orders
procurement.purchase_order_lines
procurement.goods_receipts
procurement.goods_receipt_lines
procurement.supplier_invoices
procurement.supplier_invoice_lines
procurement.supplier_returns
procurement.supplier_return_lines
procurement.supplier_invoice_matches
procurement.landed_cost_documents
procurement.landed_cost_allocations
```
PO can have multiple receipts; receipt can be partial; supplier invoice can match multiple receipt/PO lines subject to policy.

## 6. Warehouse
```text
warehouse.receiving_tasks
warehouse.putaway_tasks
warehouse.pick_waves
warehouse.pick_tasks
warehouse.pick_task_lines
warehouse.packages
warehouse.staging_tasks
warehouse.dispatch_tasks
warehouse.cycle_count_tasks
```
Warehouse execution tasks are operational state, not stock ledger. Stock changes occur through inventory posting.

## 7. Inventory and costing
```text
inventory.lots
inventory.serial_numbers
inventory.stock_statuses
inventory.stock_movements
inventory.stock_ledger_entries
inventory.stock_balances
inventory.stock_reservations
inventory.transfer_orders
inventory.transfer_lines
inventory.transfer_receipts
inventory.stock_counts
inventory.stock_count_lines
inventory.adjustments
inventory.adjustment_lines
inventory.valuation_books
inventory.costing_policies
inventory.cost_layers
inventory.cost_layer_consumptions
inventory.moving_average_balances
inventory.valuation_events
inventory.valuation_adjustments
inventory.valuation_snapshots
inventory.reconciliation_runs
inventory.reconciliation_exceptions
```
`stock_ledger_entries` are immutable facts; `stock_balances` are maintained projections. A single source document may create multiple ledger rows. Keep reversal linkage.

## 8. Sales
```text
sales.quotations
sales.quotation_lines
sales.sales_orders
sales.sales_order_lines
sales.delivery_orders
sales.delivery_order_lines
sales.invoices
sales.invoice_lines
sales.sales_returns
sales.sales_return_lines
sales.credit_notes
sales.credit_note_lines
sales.principal_claims
sales.principal_claim_lines
```
Persist customer, address, UOM, conversion, price, discount, tax, promotion and cost snapshots needed to reproduce posted documents.

## 9. Logistics and SFA/CRM
```text
logistics.vehicles
logistics.drivers
logistics.routes
logistics.route_stops
logistics.route_assignments
logistics.shipments
logistics.shipment_documents
logistics.shipment_invoice_links
logistics.proof_of_delivery
logistics.delivery_attempts
logistics.delivery_expenses
sfa.salesman_assignments
sfa.customer_routes
sfa.sales_targets
sfa.visits
sfa.visit_outcomes
sfa.field_activities
crm.customer_interactions
crm.customer_notes
```
Geolocation data requires access, purpose, retention and consent/legal review where applicable.

## 10. Finance
```text
finance.ar_items
finance.ar_adjustments
finance.cash_receipts
finance.cash_receipt_lines
finance.ar_allocations
finance.ap_items
finance.ap_adjustments
finance.supplier_payments
finance.supplier_payment_lines
finance.ap_allocations
finance.cash_accounts
finance.bank_accounts
finance.cash_transactions
finance.bank_statements
finance.bank_statement_lines
finance.bank_reconciliations
finance.cheques_giros
finance.payment_methods
finance.exchange_rates
```
AR/AP open items and allocation records are authoritative. Derived outstanding balances may be materialized and reconciled.

## 11. Accounting and tax
```text
accounting.chart_of_accounts
accounting.account_groups
accounting.fiscal_years
accounting.fiscal_periods
accounting.journals
accounting.journal_lines
accounting.posting_rules
accounting.posting_rule_versions
accounting.accounting_dimensions
accounting.period_close_runs
accounting.account_balances
accounting.journal_reversals
accounting.subledger_reconciliations
tax.tax_jurisdictions
tax.tax_codes
tax.tax_rates
tax.tax_exemptions
tax.tax_registration_profiles
tax.tax_calculation_snapshots
tax.tax_document_references
```
Tax rules and legal retention must be verified for the jurisdiction and effective date.

## 12. HR
```text
hr.employees
hr.employee_assignments
hr.attendance
hr.pay_periods
hr.payroll_runs
hr.payroll_items
hr.payroll_components
```
Payroll is restricted data. Do not expose to general branch roles.

## 13. Integration, audit, document, analytics
```text
integration.sync_nodes
integration.node_capabilities
integration.outbox_messages
integration.inbox_messages
integration.sync_checkpoints
integration.sync_batch_runs
integration.external_id_mappings
integration.conflict_cases
integration.dead_letter_messages
integration.event_schema_versions
integration.idempotency_records

audit.business_events
audit.security_events
audit.access_events
audit.administrative_events

document.files
document.file_versions
document.attachments
document.document_links
document.retention_policies

analytics.* (read models / reporting projections)
```
Avoid making analytics tables authoritative for transactions.
