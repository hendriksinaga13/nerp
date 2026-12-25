# NERP Enterprise V3 — Customer Master Data Architecture & ERD (`NERP-MDM-CUSTOMER-V3`)

Dokumen ini adalah spesifikasi arsitektur permanen untuk **Customer Master Data (MDM)** pada modul [`NERP.Modules.MasterData`](../../src/NERP.Modules.MasterData) (**Hybrid Ownership**, skema `masterdata.*`, PostgreSQL 16 Direct Relational + Fail-Closed `FORCE RLS`, disetujui melalui [`ADR-029`](../adr/ADR-029-customer-master-data-v3-hybrid-mdm.md)).

---

## 1. Entity-Relationship Diagram (ERD — 21 Tabel Customer MDM `masterdata.*`)

```mermaid
erDiagram
    CUSTOMER_TYPES ||--o{ CUSTOMERS : "customer_type_id"
    CUSTOMER_GROUPS ||--o{ CUSTOMERS : "customer_group_id"
    CUSTOMER_CHANNELS ||--o{ CUSTOMERS : "customer_channel_id"
    CUSTOMERS ||--o{ CUSTOMERS : "parent_customer_id (non-cyclic)"
    CUSTOMERS ||--o{ CUSTOMER_ADDRESSES : "customer_id (multi Ship-To/Bill-To/GPS)"
    CUSTOMERS ||--o{ CUSTOMER_CONTACTS : "customer_id (multi-PIC)"
    CUSTOMER_CONTACTS ||--o{ CUSTOMER_CONTACT_CHANNELS : "customer_contact_id"
    CUSTOMERS ||--o{ CUSTOMER_IDENTIFIERS : "customer_id (encrypted + search_hash)"
    CUSTOMERS ||--o{ CUSTOMER_DOCUMENTS : "customer_id (metadata + sha256)"
    CUSTOMERS ||--o{ CUSTOMER_CLASSIFICATIONS : "customer_id"
    CUSTOMER_CLASSIFICATION_TYPES ||--o{ CUSTOMER_CLASSIFICATIONS : "classification_type_id"
    CUSTOMERS ||--o{ CUSTOMER_RELATIONSHIPS : "from_to_customer_id"
    CUSTOMERS ||--o{ CUSTOMER_BRANCH_ASSIGNMENTS : "customer_id (hybrid branch scope)"
    CUSTOMERS ||--o{ CUSTOMER_SALES_ASSIGNMENTS : "customer_id (effective-dated)"
    CUSTOMERS ||--o{ CUSTOMER_TERRITORY_ASSIGNMENTS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_STATUS_HISTORY : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_CHANGE_REQUESTS : "customer_id (SoD approval)"
    CUSTOMERS ||--o{ CUSTOMER_MERGE_HISTORY : "surviving_merged_id"
    CUSTOMERS ||--o{ CUSTOMER_NOTES : "customer_id"
    CUSTOMER_IMPORT_JOBS ||--|{ CUSTOMER_IMPORT_ROWS : "import_job_id"
```

---

## 2. Batas Kepemilikan & Integrasi Lintas Modul

```mermaid
flowchart LR
    MDM["NERP.Modules.MasterData\n(Customer MDM — 21 Tabel)\nOwner: Identitas, Klasifikasi,\nAlamat, Kontak, Assignment, Merge"]
    PLAT["NERP.Modules.Platform\n(Tenants, Branches, Outbox, Audit)"] -->|"branch_id, tenant_id"| MDM
    IAM["NERP.Modules.Identity\n(12 mdm:customer:* Permissions)"] -->|"RBAC & Scope"| MDM
    MDM -->|"10 Domain Events\n(Transactional Outbox)"| PLAT
    MDM -->|"Adapter: Status, Group, Channel,\nTransaction Snapshot"| SALES["NERP.Modules.Sales"]
    MDM -->|"Adapter: Customer Ref\n(Bukan saldo AR!)"| FIN["NERP.Modules.Finance"]
    MDM -->|"Adapter: Shipping Address & GPS"| DIST["NERP.Modules.Distribution"]
    MDM -->|"Adapter: Assigned Subset + SHA-256 Manifest\n(Offline Edit = Proposal Only)"| SFA["NERP.Modules.SfaSync &\nSFA Android SQLite"]
```

---

## 3. Roadmap Implementasi Terpatenkan (`Wave CUST-0` → `Wave CUST-5`)
- **Wave CUST-0 (Locked)**: Skill MD, 2 References (ERD + Decision Register `CUS-DEC-01..11`), Workspace Rule, `CUSTOMER_MDM_ERD.md`, `ADR-029`, dan `CUST-000` audit gate.
- **Wave CUST-1**: Migrasi `002` (upgrade `customers` + 8 tabel klasifikasi, alamat & kontak) + 12 permissions `mdm:customer:*` + Paginated REST API + Outbox Domain Events.
- **Wave CUST-2**: Migrasi `003` (7 tabel: `customer_identifiers` terenkripsi/masked, `customer_documents`, `customer_relationships`, `customer_branch_assignments`, `customer_sales_assignments`, `customer_territory_assignments`, `customer_notes`).
- **Wave CUST-3**: Migrasi `004` (5 tabel: `customer_status_history`, `customer_change_requests` SoD, `customer_merge_history`, `customer_import_jobs`, `customer_import_rows`) + Duplicate Detection & Transaction-Safe Merge.
- **Wave CUST-4**: Desktop WPF Customer Master UI (Paginated List, Filter, Form, Detail Tabs, Approval, Duplicate/Merge — Zero-GUID, 100% `{DynamicResource}`).
- **Wave CUST-5**: Cross-Module Snapshot Integration & SFA Android Assigned-Subset Provisioning (`GET /api/v1/sfa/customers/provision` + offline change proposals).
