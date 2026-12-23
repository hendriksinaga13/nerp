# Domain Catalog and Ownership

| Domain | Owns | Key invariants / integration |
|---|---|---|
| Platform | Tenant, legal entity, branch, settings, feature flags | Tenant lifecycle and configuration |
| IAM | Users, roles, permissions, sessions, devices | Least privilege, scoped authorization |
| Master Data | Customers, suppliers, addresses, contacts, territories | Effective dates, duplicate resolution |
| Product | SKU, UOM, conversion, barcode, category, tax class | Valid conversion and item identity |
| Sales | Quotations, orders, allocations, shipments, invoices, returns | Order-to-cash and credit policy |
| Pricing | Price lists, agreements, discounts, promotions | Effective dates, precedence, approval |
| Procurement | Requisitions, POs, receipts, supplier invoices | Procure-to-pay, 3-way match |
| Warehouse | Locations, bins, putaway, picking, packing, cycle count | Location-level traceability |
| Inventory | Movements, balances, reservations, costing | Immutable ledger and reconciliation |
| Distribution | Routes, vehicles, dispatch, proof of delivery | Chain of custody and delivery status |
| SFA | Sales visits, van sales, collections, orders | Territory/device scope and sync |
| CRM | Cases, activities, customer interactions | Privacy and service history |
| AR | Receivables, allocations, aging, collections | Invoice/payment reconciliation |
| AP | Payables, supplier settlements, aging | Invoice/receipt/PO matching |
| Treasury | Cash/bank, payment batches, reconciliation | Approval and bank traceability |
| GL | Chart of accounts, journals, periods, statements | Balanced immutable postings |
| Tax | Tax codes, rates, returns, compliance outputs | Jurisdiction/effective-date accuracy |
| HR/Payroll | Employees, attendance, payroll | Sensitive data and local law |
| BI | Reports, KPIs, semantic models | Read isolation and data lineage |
| Integration | Connectors, webhooks, outbox/inbox, imports | Idempotency, retries, observability |

Module ownership must be explicit. Cross-module writes should occur through application contracts or orchestrated workflows. Avoid shared mutable tables.
