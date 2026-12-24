# Data Dictionary Template

Create one entry per table and one entry per column.

## Table specification

- Schema:
- Table:
- Owning domain:
- Business purpose:
- Authoritative / projection / cache:
- Tenant-owned: yes/no; tenant enforcement method:
- Lifecycle:
- Volume estimate and growth:
- Retention:
- Data classification:
- Write owner:
- Read consumers:
- Source documents/events:
- Rebuild/reconciliation method (if projection):
- Partitioning decision and evidence:

## Column specification

| Column | Type/precision | Null? | PK/FK/Unique | Default | Meaning | Validation/business rule | Sensitive? |
|---|---|---|---|---|---|---|---|

## Relationship specification
- Parent:
- Child:
- Cardinality:
- FK:
- Tenant-safe composite relationship:
- Delete behavior:
- Optionality:
- Lifecycle constraints:

## Index specification
- Index name:
- Columns and order:
- Predicate:
- Query pattern supported:
- Selectivity/workload evidence:
- Write/storage cost:
- Validation query plan:

## API/application mapping
- Entity:
- Aggregate root:
- EF Core configuration:
- DbContext/module:
- Commands:
- Queries:
- Events:
- Authorization scope:

## Tests
- Positive:
- Negative:
- Tenant isolation:
- Concurrency:
- Migration:
- Performance:
