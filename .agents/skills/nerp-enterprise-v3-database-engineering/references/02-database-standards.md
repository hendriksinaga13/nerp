# NERP Enterprise V3 — PostgreSQL Data Standards

## 1. Identifier and naming

- PostgreSQL identifiers use `snake_case`.
- Primary key is `id UUID`.
- Use UUIDv7 when a vetted generator is available; verify PostgreSQL/runtime version before relying on native generation. Otherwise generate UUIDv7 in application code or use an approved UUID strategy.
- FK columns use `<referenced_entity>_id`.
- Name constraints: `pk_<table>`, `fk_<table>_<referenced>`, `uq_<table>_<scope>`, `ck_<table>_<rule>`.
- Name indexes: `ix_<table>_<columns>` or a documented abbreviation.
- Avoid quoted mixed-case identifiers.

## 2. Tenant and scope

Tenant-owned rows must have tenant scope. For relationships between tenant-owned records, prefer composite uniqueness and FK:
```sql
ALTER TABLE platform.legal_entities
  ADD CONSTRAINT uq_legal_entities_tenant_id
  UNIQUE (tenant_id, id);

ALTER TABLE platform.branches
  ADD CONSTRAINT fk_branches_legal_entity_tenant
  FOREIGN KEY (tenant_id, legal_entity_id)
  REFERENCES platform.legal_entities (tenant_id, id);
```
Do not rely solely on a query filter in EF Core. Test cross-tenant access and cross-tenant FK attempts. RLS is an additional layer, not a replacement for application authorization.

## 3. Types and precision

Provisional baseline (must be validated before freeze):
| Purpose | Proposed type |
|---|---|
| IDs | UUID |
| Money | NUMERIC(20,4) |
| Quantity | NUMERIC(20,6) |
| Unit conversion | NUMERIC(20,8) |
| Percentage/rate | NUMERIC with explicit precision/scale |
| Instant | TIMESTAMPTZ |
| Business date | DATE |
| Currency | CHAR(3) or validated code domain |
| Boolean | BOOLEAN |
| Flexible metadata | JSONB with schema/version discipline |

The uploaded source draft used `numeric(18,2)` for money and `numeric(18,4)` for quantity. The wider precision above is a proposed V2 technical baseline, not an automatic legal/accounting decision. Confirm currency minor units, tax rounding, product UOM precision, maximum quantities, and report requirements before locking it.

Do not use binary floating point for monetary or inventory calculations. Do not assume every currency has two decimals.

## 4. Time and date

- Store instants in UTC using `TIMESTAMPTZ`.
- Preserve business date separately where accounting/operational date differs from UTC timestamp.
- Store timezone identifier for tenant/branch configuration when local scheduling or cut-off rules require it.
- Never silently convert a business date to UTC timestamp or vice versa.

## 5. Audit columns and lifecycle

Mutable master/working records may use:
```text
created_at, created_by, updated_at, updated_by, row_version
```
Immutable ledger rows should use:
```text
recorded_at, recorded_by, source_document_type, source_document_id,
source_line_id, correlation_id
```
Do not add soft-delete as a substitute for lifecycle rules. Posted documents are corrected through reversal/correction documents.

## 6. Document numbering

- Numbering is scoped by tenant/legal entity/branch/document type/period according to approved business rules.
- Do not use `MAX(number)+1`.
- Use a dedicated sequence/counter row with atomic update/locking or PostgreSQL sequence where gap behavior and scope semantics are acceptable.
- Define whether gaps are allowed. Never promise gapless numbering without understanding concurrency and legal requirements.
- Enforce uniqueness with a database constraint.

## 7. Indexing and query design

- Index FK columns where query plans require them.
- Design composite indexes around real predicates, tenant scope, joins, sort order and pagination.
- Avoid speculative indexes on every column.
- Use partial indexes for stable selective predicates where justified.
- Use `EXPLAIN (ANALYZE, BUFFERS)` on representative workloads.
- Use keyset pagination for large ordered datasets where appropriate.
- Partition only after measured volume/maintenance need; candidate tables include large append-only audit/integration/ledger history.
- Ensure partitioning strategy preserves required uniqueness semantics.

## 8. Constraints

Use database constraints for invariants that can be expressed locally:
- NOT NULL.
- UNIQUE.
- FK.
- CHECK (positive quantities, valid ranges, mutually exclusive debit/credit per journal line).
- Exclusion constraints where appropriate.

Cross-row/cross-table invariants (e.g. journal total debit equals credit) require posting transaction/service logic or carefully designed deferred enforcement. A simple CHECK cannot sum sibling rows.

## 9. Delete behavior

- Use RESTRICT/NO ACTION for posted documents, financial facts, ledger entries and referenced master data.
- Cascade only for true dependent, non-authoritative child data whose lifecycle is strictly owned by the parent.
- Avoid cascading deletes across business domains.

## 10. JSONB policy

Use JSONB for versioned integration payloads, bounded extension attributes, and non-authoritative metadata. Do not put core queryable business facts, money, quantities, tenant scope, or relationships exclusively in JSONB.

## 11. Security

- Separate migration/owner role from runtime role.
- Runtime role gets least privilege; no superuser.
- Consider separate roles for read/reporting, worker, integration and migration.
- Protect secrets and sensitive data; use encryption at rest/in transit and field-level controls where required.
- Avoid putting passwords, tokens, bank details, NIK, payroll, or personal data in logs.
- Validate RLS with pooled connections and ensure session tenant context cannot leak between requests.
