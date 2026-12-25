---
name: nerp-customer-mdm-standards
description: Permanent enterprise standards for NERP Enterprise V3 Customer Master Data (NERP-MDM-CUSTOMER-V3, Hybrid ownership, 20 relational masterdata.* tables, ERD, effective-dated branch/salesman/territory assignments, PII encryption/masking, duplicate detection & merge, SoD change requests, controlled batch import, and SFA Android provisioning).
---

# NERP Enterprise V3 — Customer Master Data (MDM) Enterprise Standards (`NERP-MDM-CUSTOMER-V3`)

## Purpose
This skill governs all design, database migrations, domain services, REST APIs, Desktop WPF UI, and Android SFA provisioning for **Customer Master Data** inside **`NERP.Modules.MasterData`** (`masterdata.*` schema) in **NERP Enterprise V3**, locked by **`ADR-029`**.

## Authoritative Reference Files
- [`references/customer-mdm-20-table-erd-and-dictionary.md`](references/customer-mdm-20-table-erd-and-dictionary.md) — Complete 20-table `masterdata.*` Customer MDM specification, columns, constraints, indexes, and Mermaid `erDiagram`.
- [`references/customer-mdm-decision-register-and-rules.md`](references/customer-mdm-decision-register-and-rules.md) — Approved Decision Register (`CUS-DEC-01..11`), 12 granular `mdm:customer:*` permissions, PII masking/encryption rules, duplicate scoring, transaction-safe merge, and SFA offline subset contract.
- [`docs/architecture/CUSTOMER_MDM_ERD.md`](../../../docs/architecture/CUSTOMER_MDM_ERD.md) — Public repository ERD & cross-module ownership map.
- [`docs/adr/ADR-029-customer-master-data-v3-hybrid-mdm.md`](../../../docs/adr/ADR-029-customer-master-data-v3-hybrid-mdm.md) — Architecture Decision Record & Wave CUST-1..5 roadmap.

## Non-Negotiable Customer MDM Invariants
1. **Relational Core, Controlled JSONB**: All core business facts (identity, classifications, addresses, contacts, identifiers, assignments, status history, merge history) MUST live in relational PostgreSQL 16 tables under `masterdata.*`. JSONB is strictly limited to validated non-core `metadata`, `requested_changes` proposals, or bounded `before_snapshot` audit payloads.
2. **Hybrid Ownership & Zero Permanent `salesman_id` on `customers`**:
   - Customer identity is managed centrally in `masterdata.customers`.
   - Branch access is controlled via effective-dated `masterdata.customer_branch_assignments`.
   - Salesman responsibility is controlled via effective-dated `masterdata.customer_sales_assignments` (`primary`/`secondary`/`support`, anti-overlap) — **NEVER add a permanent `salesman_id` column to `masterdata.customers`**.
3. **Domain Ownership Boundaries**:
   - Customer Master NEVER duplicates AR balances, Sales Orders, Invoices, SFA visit logs, or transaction pricing. Sales/AR/Distribution store immutable **transaction snapshots** on their own documents.
4. **Zero Operational Hard Delete & Hierarchy Safety**:
   - Customers referenced by transactions are NEVER physically deleted (`Draft` / `Active` / `Inactive` / `Blocked` / `Archived`).
   - `parent_customer_id` MUST forbid self-reference (`CHECK (parent_customer_id <> id)`) and domain validation MUST forbid parent-child cycles (`409 MDM_HIERARCHY_CYCLE`).
5. **PII Protection, Encryption & Masking**:
   - Sensitive identifiers (`masterdata.customer_identifiers`) MUST store encrypted values + normalized `identifier_search_hash` (SHA-256), return masked values by default, and require `mdm:customer:view_sensitive` for unmasked access. Raw PII MUST NEVER appear in logs or audit trails.
6. **Segregation of Duties (SoD) & Safe Merge**:
   - `masterdata.customer_change_requests` MUST enforce `reviewed_by <> requested_by` (`403 MDM_SOD_VIOLATION`).
   - Duplicate detection only produces candidates; merging requires `mdm:customer:merge`, is transaction-safe, records `masterdata.customer_merge_history`, and archives the merged duplicate without losing history.
7. **Universal Fail-Closed `FORCE RLS` & Optimistic Concurrency**:
   - All 20 Customer MDM tables MUST enforce `ENABLE` + `FORCE ROW LEVEL SECURITY` (`app.current_tenant_id`) and composite `(tenant_id, id)` foreign keys.
   - `masterdata.customers` MUST enforce `version` / `ETag` optimistic concurrency on updates.
8. **SFA Android Subset & Offline Proposal Rule**:
   - SFA provisioning MUST send ONLY customers assigned to the salesman/device (zero cross-tenant data, zero sensitive bank/unnecessary PII), accompanied by a signed/SHA-256 manifest.
   - Offline edits from SFA MUST be submitted as proposals to `customer_change_requests` — NEVER blind last-write-wins overwrites.

## Wave Delivery Roadmap
- **Wave CUST-0 (Locked — Current)**: Skill MD, References, Workspace Rule, `CUSTOMER_MDM_ERD.md`, `ADR-029`, `CUST-000` & `run-nerp-audit.sh` gate.
- **Wave CUST-1**: Core `customers` upgrade + Classifications (`types`, `groups`, `channels`, `classification_types`, `classifications`) + Multi-Address (`customer_addresses`) + Multi-Contact (`customer_contacts`, `customer_contact_channels`) + 12 `mdm:customer:*` permissions + Paginated `/api/v1/customers/*` + Outbox Domain Events.
- **Wave CUST-2**: Sensitive `customer_identifiers` (encryption + search hash + masking), `customer_documents`, `customer_relationships`, effective-dated `customer_branch_assignments` / `customer_sales_assignments` / `customer_territory_assignments`, and `customer_notes`.
- **Wave CUST-3**: `customer_status_history`, `customer_change_requests` (SoD approval), Duplicate Detection Engine, Transaction-Safe `customer_merge_history`, and Controlled Batch Import (`customer_import_jobs`, `customer_import_rows`).
- **Wave CUST-4**: Desktop WPF Customer Master UI upgrade (Server-side Paginated List, Filters, Form, Detail Tabs, Assignments, Approvals, Duplicate/Merge, History — Zero-GUID, 100% `{DynamicResource}`).
- **Wave CUST-5**: Cross-Module Transaction Snapshot integration & SFA Android Assigned-Subset Provisioning (`GET /api/v1/sfa/customers/provision` + offline change proposals).
