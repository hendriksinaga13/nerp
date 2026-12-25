# Customer Master Data — 20-Table PostgreSQL 16 Schema & ERD (`masterdata.*`)

## 1. Entity-Relationship Diagram (All 20 Customer MDM Tables)

```mermaid
erDiagram
    CUSTOMER_TYPES {
        uuid id PK
        uuid tenant_id UK
        varchar code UK
        varchar name
        boolean is_active
        int sort_order
    }

    CUSTOMER_GROUPS {
        uuid id PK
        uuid tenant_id UK
        varchar code UK
        varchar name
        boolean is_active
        int sort_order
    }

    CUSTOMER_CHANNELS {
        uuid id PK
        uuid tenant_id UK
        varchar code UK
        varchar name
        boolean is_active
        int sort_order
    }

    CUSTOMERS {
        uuid id PK
        uuid tenant_id UK
        varchar code UK
        varchar name
        varchar legal_name
        uuid customer_type_id FK
        uuid customer_group_id FK
        uuid customer_channel_id FK
        uuid parent_customer_id FK
        varchar primary_phone
        varchar primary_email
        varchar website
        varchar status "Draft|Active|Inactive|Blocked|Archived"
        numeric credit_limit_amount "NUMERIC(18,2)"
        int payment_terms_days
        jsonb metadata
        bigint version
    }

    CUSTOMER_ADDRESSES {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        varchar address_code
        varchar address_type "registered|billing|shipping|correspondence|outlet|other"
        varchar label
        varchar address_line1
        varchar city
        varchar province
        varchar postal_code
        char country_code
        numeric latitude "NUMERIC(10,7)"
        numeric longitude "NUMERIC(10,7)"
        boolean is_primary
        boolean is_active
        date effective_from
        date effective_to
    }

    CUSTOMER_CONTACTS {
        uuid id PK
        uuid tenant_id UK
        uuid customer_id FK
        varchar contact_name
        varchar position_title
        varchar department
        varchar phone
        varchar mobile_phone
        varchar email
        boolean is_primary
        boolean is_decision_maker
        boolean is_active
    }

    CUSTOMER_CONTACT_CHANNELS {
        uuid id PK
        uuid tenant_id
        uuid customer_contact_id FK
        varchar channel_type "WHATSAPP|EMAIL|PHONE|TELEGRAM"
        varchar channel_value
        boolean is_verified
        boolean is_primary
    }

    CUSTOMER_IDENTIFIERS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        varchar identifier_type "NPWP_16|NIK|NITKU|NIB|PASSPORT"
        text identifier_value_encrypted
        varchar identifier_search_hash "SHA-256"
        varchar masked_display
        char issuing_country
        date expires_at
        varchar verification_status
    }

    CUSTOMER_DOCUMENTS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        varchar document_type
        varchar document_number_masked
        uuid file_object_id
        varchar file_name
        varchar content_type
        bigint file_size_bytes
        char checksum_sha256
        varchar verification_status
    }

    CUSTOMER_CLASSIFICATION_TYPES {
        uuid id PK
        uuid tenant_id UK
        varchar code UK
        varchar name
        boolean is_active
    }

    CUSTOMER_CLASSIFICATIONS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        uuid classification_type_id FK
        varchar classification_value
        date effective_from
        date effective_to
    }

    CUSTOMER_RELATIONSHIPS {
        uuid id PK
        uuid tenant_id
        uuid from_customer_id FK
        uuid to_customer_id FK
        varchar relationship_type "HO_OUTLET|PARENT_SUB|PRINCIPAL_RESELLER"
        date effective_from
        date effective_to
    }

    CUSTOMER_BRANCH_ASSIGNMENTS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        uuid branch_id
        varchar assignment_type
        boolean is_primary
        date effective_from
        date effective_to
        varchar status
    }

    CUSTOMER_SALES_ASSIGNMENTS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        uuid salesman_id
        uuid branch_id
        varchar assignment_role "primary|secondary|support"
        date effective_from
        date effective_to
        varchar status
    }

    CUSTOMER_TERRITORY_ASSIGNMENTS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        uuid territory_id
        date effective_from
        date effective_to
    }

    CUSTOMER_STATUS_HISTORY {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        varchar old_status
        varchar new_status
        varchar reason_code
        text reason
        timestamptz changed_at_utc
        varchar changed_by
        uuid approval_id
    }

    CUSTOMER_CHANGE_REQUESTS {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        varchar request_type
        jsonb requested_changes
        text reason
        varchar status "Pending|Approved|Rejected"
        varchar requested_by
        varchar reviewed_by "SoD != requested_by"
        timestamptz reviewed_at_utc
    }

    CUSTOMER_MERGE_HISTORY {
        uuid id PK
        uuid tenant_id
        uuid surviving_customer_id FK
        uuid merged_customer_id FK
        text merge_reason
        varchar merged_by
        timestamptz merged_at_utc
        jsonb before_snapshot
    }

    CUSTOMER_NOTES {
        uuid id PK
        uuid tenant_id
        uuid customer_id FK
        varchar note_type
        text note_text
        varchar visibility_scope
        varchar created_by
    }

    CUSTOMER_IMPORT_JOBS {
        uuid id PK
        uuid tenant_id UK
        varchar file_name
        varchar status "Staged|Validated|Committed|Failed"
        int total_rows
        int valid_rows
        int error_rows
        varchar created_by
    }

    CUSTOMER_IMPORT_ROWS {
        uuid id PK
        uuid tenant_id
        uuid import_job_id FK
        int row_number
        varchar raw_customer_code
        varchar raw_customer_name
        varchar validation_status
        text error_message
    }

    CUSTOMER_TYPES ||--o{ CUSTOMERS : "customer_type_id"
    CUSTOMER_GROUPS ||--o{ CUSTOMERS : "customer_group_id"
    CUSTOMER_CHANNELS ||--o{ CUSTOMERS : "customer_channel_id"
    CUSTOMERS ||--o{ CUSTOMERS : "parent_customer_id"
    CUSTOMERS ||--o{ CUSTOMER_ADDRESSES : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_CONTACTS : "customer_id"
    CUSTOMER_CONTACTS ||--o{ CUSTOMER_CONTACT_CHANNELS : "customer_contact_id"
    CUSTOMERS ||--o{ CUSTOMER_IDENTIFIERS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_DOCUMENTS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_CLASSIFICATIONS : "customer_id"
    CUSTOMER_CLASSIFICATION_TYPES ||--o{ CUSTOMER_CLASSIFICATIONS : "classification_type_id"
    CUSTOMERS ||--o{ CUSTOMER_RELATIONSHIPS : "from_to_customer_id"
    CUSTOMERS ||--o{ CUSTOMER_BRANCH_ASSIGNMENTS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_SALES_ASSIGNMENTS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_TERRITORY_ASSIGNMENTS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_STATUS_HISTORY : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_CHANGE_REQUESTS : "customer_id"
    CUSTOMERS ||--o{ CUSTOMER_MERGE_HISTORY : "surviving_merged_id"
    CUSTOMERS ||--o{ CUSTOMER_NOTES : "customer_id"
    CUSTOMER_IMPORT_JOBS ||--|{ CUSTOMER_IMPORT_ROWS : "import_job_id"
```

## 2. Migration Mapping (Non-Destructive Upgrade on `masterdata.*`)

| Migration | Tables | Count |
| :--- | :--- | :---: |
| `001_masterdata_schema_and_rls.sql` (Live) | `customers` (upgraded non-destructively in `002`) | **1** |
| `002_masterdata_customer_core_classifications_addr_contact_rls.sql` (Wave CUST-1) | `customer_types`, `customer_groups`, `customer_channels`, `customer_classification_types`, `customer_classifications`, `customer_addresses`, `customer_contacts`, `customer_contact_channels` | **8** |
| `003_masterdata_customer_identifiers_docs_assignments_rls.sql` (Wave CUST-2) | `customer_identifiers`, `customer_documents`, `customer_relationships`, `customer_branch_assignments`, `customer_sales_assignments`, `customer_territory_assignments`, `customer_notes` | **7** |
| `004_masterdata_customer_governance_merge_import_rls.sql` (Wave CUST-3) | `customer_status_history`, `customer_change_requests`, `customer_merge_history`, `customer_import_jobs`, `customer_import_rows` | **5** |
| **Total** | **21 Tables (1 Upgraded + 20 New Customer MDM Tables under `masterdata.*`)** | **21** |

## 3. Mandatory Physical Constraints
- Composite tenant-scoped FKs `(tenant_id, id)` across all parent-child Customer MDM tables.
- Partial unique index on `masterdata.customer_addresses (tenant_id, customer_id, address_type) WHERE is_primary = TRUE AND is_active = TRUE`.
- Coordinate bounds: `CHECK (latitude IS NULL OR (latitude >= -90 AND latitude <= 90))` and `CHECK (longitude IS NULL OR (longitude >= -180 AND longitude <= 180))`.
- Self-parent & self-relationship guards: `CHECK (parent_customer_id IS NULL OR parent_customer_id <> id)`, `CHECK (from_customer_id <> to_customer_id)`, `CHECK (surviving_customer_id <> merged_customer_id)`.
- SoD approval guard: `CHECK (reviewed_by IS NULL OR reviewed_by <> requested_by)` on `masterdata.customer_change_requests`.
- Universal `ENABLE ROW LEVEL SECURITY` + `FORCE ROW LEVEL SECURITY` on every table.
