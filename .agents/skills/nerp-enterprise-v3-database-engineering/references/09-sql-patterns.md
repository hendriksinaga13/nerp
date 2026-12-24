# PostgreSQL SQL Patterns — NERP Baseline

These are illustrative patterns. Adapt names, versions, and migration conventions to the actual repository.

## 1. Tenant-safe legal entity and branch relationship

```sql
CREATE TABLE platform.tenants (
    id uuid PRIMARY KEY,
    tenant_code varchar(50) NOT NULL,
    name varchar(200) NOT NULL,
    status varchar(30) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT uq_tenants_code UNIQUE (tenant_code)
);

CREATE TABLE platform.legal_entities (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    entity_code varchar(50) NOT NULL,
    legal_name varchar(250) NOT NULL,
    status varchar(30) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT uq_legal_entities_tenant_code UNIQUE (tenant_id, entity_code),
    CONSTRAINT uq_legal_entities_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_legal_entities_tenant
      FOREIGN KEY (tenant_id) REFERENCES platform.tenants(id)
);

CREATE TABLE platform.branches (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    legal_entity_id uuid NOT NULL,
    branch_code varchar(50) NOT NULL,
    name varchar(200) NOT NULL,
    status varchar(30) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT uq_branches_tenant_code UNIQUE (tenant_id, branch_code),
    CONSTRAINT uq_branches_tenant_id UNIQUE (tenant_id, id),
    CONSTRAINT fk_branches_legal_entity_tenant
      FOREIGN KEY (tenant_id, legal_entity_id)
      REFERENCES platform.legal_entities (tenant_id, id)
);
```

## 2. Base-UOM product and conversion

```sql
CREATE TABLE mdm.products (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    sku varchar(80) NOT NULL,
    name varchar(250) NOT NULL,
    base_uom_id uuid NOT NULL,
    tracks_lot boolean NOT NULL DEFAULT false,
    tracks_expiry boolean NOT NULL DEFAULT false,
    status varchar(30) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT uq_products_tenant_sku UNIQUE (tenant_id, sku),
    CONSTRAINT uq_products_tenant_id UNIQUE (tenant_id, id)
);

CREATE TABLE mdm.product_uoms (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    product_id uuid NOT NULL,
    uom_id uuid NOT NULL,
    conversion_to_base numeric(20,8) NOT NULL,
    barcode varchar(100),
    valid_from date,
    valid_to date,
    CONSTRAINT ck_product_uoms_conversion_positive CHECK (conversion_to_base > 0),
    CONSTRAINT ck_product_uoms_valid_range CHECK (valid_to IS NULL OR valid_from IS NULL OR valid_to >= valid_from),
    CONSTRAINT fk_product_uoms_product_tenant
      FOREIGN KEY (tenant_id, product_id)
      REFERENCES mdm.products (tenant_id, id)
);
```

## 3. Immutable inventory ledger concept

```sql
CREATE TABLE inventory.stock_ledger_entries (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    product_id uuid NOT NULL,
    lot_id uuid,
    stock_status_id uuid NOT NULL,
    source_document_type varchar(60) NOT NULL,
    source_document_id uuid NOT NULL,
    source_line_id uuid,
    quantity_delta_base numeric(20,6) NOT NULL,
    value_delta numeric(20,4),
    recorded_at timestamptz NOT NULL DEFAULT now(),
    recorded_by uuid NOT NULL,
    correlation_id uuid NOT NULL,
    reversal_of_entry_id uuid,
    CONSTRAINT ck_stock_ledger_nonzero_quantity CHECK (quantity_delta_base <> 0)
);
```

Production design must add all required composite FKs, dimensions, indexes, uniqueness/idempotency strategy, partitioning decision, and append-only permissions. Do not treat this illustrative table as complete DDL.

## 4. Journal line local invariant

```sql
CREATE TABLE accounting.journal_lines (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    journal_id uuid NOT NULL,
    line_number integer NOT NULL,
    account_id uuid NOT NULL,
    debit numeric(20,4) NOT NULL DEFAULT 0,
    credit numeric(20,4) NOT NULL DEFAULT 0,
    CONSTRAINT ck_journal_line_one_side CHECK (
      (debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)
    ),
    CONSTRAINT uq_journal_lines_number UNIQUE (tenant_id, journal_id, line_number)
);
```

The header-level sum(debit)=sum(credit) must be validated in posting transaction/service or a rigorously designed deferred mechanism. A row CHECK cannot aggregate sibling rows.

## 5. Outbox concept

```sql
CREATE TABLE integration.outbox_messages (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    aggregate_type varchar(100) NOT NULL,
    aggregate_id uuid NOT NULL,
    aggregate_version bigint,
    event_type varchar(150) NOT NULL,
    schema_version integer NOT NULL,
    payload jsonb NOT NULL,
    occurred_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    published_at timestamptz,
    attempt_count integer NOT NULL DEFAULT 0,
    next_attempt_at timestamptz,
    CONSTRAINT ck_outbox_attempt_nonnegative CHECK (attempt_count >= 0)
);
```

Use transactional write with the business aggregate. Add operational indexes, claim/lease strategy, idempotent consumer inbox, and payload schema governance.
