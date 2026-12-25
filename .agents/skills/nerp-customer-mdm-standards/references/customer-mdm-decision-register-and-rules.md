# Customer MDM — Approved Decision Register (`CUS-DEC-01..11`), RBAC & Operational Rules

## 1. Locked Decision Register (`CUS-DEC-01..11`)

| ID | Decision | Approved Standard | Status |
| :--- | :--- | :--- | :--- |
| **CUS-DEC-01** | Ownership model | **Hybrid**: central identity in `masterdata.customers`, branch access via `customer_branch_assignments` | **Approved** |
| **CUS-DEC-02** | Customer code | Atomic per-tenant sequence (`CUST-000001`, configurable) + controlled manual override; retired/merged codes never reused | **Approved** |
| **CUS-DEC-03** | Creation authority | Branches & SFA salesmen may submit `Draft` / NOO proposals; activation governed by policy | **Approved** |
| **CUS-DEC-04** | Approval & SoD | Sensitive changes (activation, legal name, tax ID, parent hierarchy, merge) require SoD approval (`reviewed_by != requested_by`, `403 MDM_SOD_VIOLATION`) | **Approved** |
| **CUS-DEC-05** | Duplicate policy | Automated candidate scoring (normalized identifier hash, name+phone, name+address, GPS); merge restricted to `mdm:customer:merge` | **Approved** |
| **CUS-DEC-06** | Multi-branch serving | Supported via effective-dated `customer_branch_assignments` (1 primary branch per active date) | **Approved** |
| **CUS-DEC-07** | Salesman assignment | Effective-dated `customer_sales_assignments` (`primary`/`secondary`/`support`, anti-overlap); **ZERO `salesman_id` column on `customers`** | **Approved** |
| **CUS-DEC-08** | SFA offline edits | Submitted as `customer_change_requests` proposals (with idempotency key & reason); never blind LWW overwrite | **Approved** |
| **CUS-DEC-09** | Sensitive identifiers | Encrypted at rest + `identifier_search_hash` (SHA-256) + masked by default + `mdm:customer:view_sensitive` RBAC | **Approved** |
| **CUS-DEC-10** | Retention & deletion | **Zero operational hard delete**; use `Inactive` / `Archived` preserving full transaction history | **Approved** |
| **CUS-DEC-11** | PostgreSQL schema | Retain **`masterdata.*`** for 100% non-destructive compatibility with all 13 NERP V3 schemas | **Approved** |

## 2. Granular RBAC Permissions (12 Permissions)
- `mdm:customer:read` — Read customers within tenant/branch/salesman scope
- `mdm:customer:create` — Create draft/new customer
- `mdm:customer:update` — Update non-sensitive customer fields (with `version` optimistic lock)
- `mdm:customer:activate` — Transition customer `Draft/Inactive -> Active`
- `mdm:customer:block` — Transition customer MDM status to `Blocked`
- `mdm:customer:archive` — Transition customer to `Archived` (zero hard delete)
- `mdm:customer:assign:branch` — Manage `customer_branch_assignments`
- `mdm:customer:assign:salesman` — Manage `customer_sales_assignments`
- `mdm:customer:view_sensitive` — View unmasked identifiers & sensitive documents (audited)
- `mdm:customer:export` — Export customer dataset within authorized scope (audited)
- `mdm:customer:merge` — Execute transaction-safe duplicate customer merge
- `mdm:customer:approve` — Approve/reject `customer_change_requests` (SoD enforced)

## 3. Domain Events (via `platform.outbox_messages`)
`CustomerCreated`, `CustomerUpdated`, `CustomerActivated`, `CustomerDeactivated`, `CustomerArchived`, `CustomerAddressChanged`, `CustomerClassificationChanged`, `CustomerBranchAssignmentChanged`, `CustomerSalesAssignmentChanged`, `CustomerMerged`.

## 4. SFA Android Provisioning Contract
- Endpoint returns ONLY customers assigned to the authenticated salesman/device (`customer_sales_assignments` active as of today).
- Excludes cross-tenant rows, bank accounts, unmasked sensitive identifiers, and historical ledgers.
- Includes `manifest` (`schemaVersion`, `packageVersion`, `contentSha256`, `tenantId`, `salesmanId`, `generatedAtUtc`).
