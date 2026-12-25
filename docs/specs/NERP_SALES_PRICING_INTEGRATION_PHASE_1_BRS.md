# NERP Enterprise V3 — Sales Pricing Integration
## Phase 1: Business Requirements & Scope (BRS)

**Document ID:** NERP-SPI-BRS-001 | **Version:** 1.0  
**Status:** Engineering baseline; commercial policies pending approval  
**Platform:** C# WPF, ASP.NET Core, PostgreSQL, modular monolith, hybrid deployment  
**Domain owner:** Sales orchestration and transaction snapshot  
**Collaborating domains:** MDM, Pricing, Promotion, Tax, Inventory, Finance, SFA

---

## 1. Executive summary

Sales Pricing Integration connects Product Pricing, Pricing Engine, Discount & Promotion Engine, and Tax Engine to the distributor sales lifecycle. It ensures every channel receives consistent commercial terms, shows transparent calculations, preserves the exact result on transactions, and follows controlled rules when a transaction changes, is approved, invoiced, cancelled, returned, or synchronized from offline SFA.

This is an orchestration capability, not a new pricing algorithm. Sales owns the transaction and its commercial snapshot. Pricing owns base-price resolution; Promotion owns promotion eligibility and benefits; Tax owns tax calculation. Sales must not duplicate these algorithms.

Online evaluation is server-authoritative. SFA offline evaluation and signed package mechanics are handled in a later dedicated phase.

## 2. Objectives

1. One end-to-end commercial calculation flow across Sales channels.
2. No divergent price/promotion algorithms in WPF, API, or SFA.
3. Correct evaluation context: tenant, legal entity, branch, customer, product, UOM, quantity, currency, channel, and transaction time.
4. Explicit, explainable recalculation.
5. Immutable price, discount, promotion, allocation, and tax snapshots at the approved commitment point.
6. Controlled manual overrides and approvals.
7. Historical lineage for returns, credit notes, audit, and finance.
8. Visible failure behavior; never silently omit promotion or substitute zero price.
9. Stable contract for future SFA offline integration.

## 3. Scope

### In scope
- Sales order line and cart pricing orchestration.
- Base price through Pricing Engine.
- Discount/promotion evaluation through Promotion Engine.
- Tax calculation through Tax Engine.
- MDM context validation for product, customer, UOM, and assignments.
- Recalculation triggers and stale-result detection.
- Calculation display and explanation.
- Manual price/discount override request and approval integration.
- Commercial snapshot creation and immutability.
- Draft, submit, approve, confirm, invoice, cancel, return/credit lifecycle.
- Idempotency, concurrency, audit, errors, observability.
- Sales API and desktop interaction requirements.
- Reconciliation hooks for future SFA integration.

### Out of scope
- Re-design of Pricing or Promotion algorithms.
- Full Tax Engine design/legal interpretation.
- Costing/HPP and margin calculation.
- Stock reservation/warehouse allocation algorithm.
- SFA offline evaluator and package builder.
- Salesman commission/incentive engine.
- Full GL/accounting posting design.
- Final UI pixel design, physical DDL, and production implementation.

## 4. Domain ownership

| Capability | Owner | Sales integration |
|---|---|---|
| Product/customer/UOM identity and assignments | MDM | Read and validate |
| Base/list/customer/contract price | Pricing | Request authoritative evaluation |
| Promotion eligibility, benefits, allocation | Promotion | Request evaluation and allocation |
| Tax category/rate/calculation | Tax | Request authoritative tax result |
| Order/invoice/return lifecycle | Sales | Own commands, states, snapshots |
| Stock availability/reservation/movement | Inventory | Use inventory contracts |
| Accounting/financial posting | Finance | Consume posted Sales events/snapshots |

Sales must not directly read or write private tables belonging to other domains. Use application interfaces or versioned contracts. No Sales-side fallback algorithm.

## 5. End-to-end calculation model

```mermaid
flowchart TD
 A[Create or change Sales cart] --> B[Validate customer, product, UOM and scope]
 B --> C[Pricing Engine: resolve base price]
 C --> D[Promotion Engine: evaluate benefits]
 D --> E[Allocate line and cart benefits]
 E --> F[Tax Engine: calculate tax]
 F --> G[Build commercial result]
 G --> H[Display price and explanation]
 H --> I{Confirm or edit?}
 I -- Edit --> A
 I -- Confirm --> J[Persist Sales commercial snapshot]
 J --> K[Approval / commitment]
 K --> L[Invoice / fulfilment]
 L --> M[Return / credit references original snapshot]
```

The final sequence of discount allocation and tax calculation must follow approved Tax policy. This diagram expresses orchestration, not a final legal tax formula.

## 6. Calculation context

| Field | Required | Notes |
|---|---:|---|
| tenant_id | Yes | Derived from authenticated principal |
| legal_entity_id | Yes | Valid legal entity |
| branch_id | Yes | Authorized transaction branch |
| sales_document_type | Yes | Quote, order, invoice, etc. |
| transaction_at | Yes | Business-effective timestamp |
| customer_id | Policy-dependent | Generic/walk-in only if approved |
| customer group/channel | Derived | Resolved from MDM |
| product_id | Yes | Active and sellable |
| requested_uom_id | Yes | Valid UOM for product |
| quantity | Yes | Positive for normal sale |
| currency_code | Yes | Supported currency |
| sales_channel | Yes | Desktop, SFA, API, etc. |
| salesman_id | Conditional | Required for applicable channels |
| warehouse_id | Conditional | When relevant to policy |
| contract_id | Optional | Valid active customer contract |
| cart_id / line_id | Persisted cart | Stable transaction identity |
| calculation_revision | Yes | Incremented on relevant changes |
| idempotency_key | Commands | Prevent duplicate persistence |

Server validates all references and scope. Client-supplied prices/discounts are not trusted as final values.

## 7. Orchestration and recalculation rules

### 7.1 Evaluation
- Support single-line evaluation for responsive entry and whole-cart evaluation for cart-level promotions.
- Batch requests; avoid N+1 domain calls.
- Use stable cart revision and input hash.
- Identify exact price, promotion, and tax versions used.
- Return applied and rejected promotion explanations.
- Reject commit if result revision is older than current cart revision.

### 7.2 Recalculation triggers
Recalculate on material changes to customer, branch/legal entity, product, UOM, quantity, transaction time, currency, contract, channel, cart composition, promotion code, relevant MDM assignment/classification, or explicit refresh. Internal notes should not trigger recalculation unless policy says otherwise.

### 7.3 Determinism
Same context and published rule versions must yield the same result. Candidate ordering must not affect output. Ambiguous configuration returns explicit error. Use decimal/numeric arithmetic and shared rounding policies.

### 7.4 Failure behavior
Distinguish:
- no promotion eligible;
- no price configured;
- Pricing unavailable;
- Promotion unavailable;
- Tax unavailable;
- invalid/stale calculation;
- ambiguous configuration;
- approval required.

Evaluation failure must never be interpreted as “no promotion applies.” Whether an incomplete draft may be saved is an open policy. Posting/commitment should fail closed unless an approved exception workflow exists.

## 8. Commercial result and Sales snapshot

### 8.1 Evaluation response
Conceptual response fields:
- calculation_id, cart_id, cart_revision;
- evaluated_at, transaction_at, currency;
- price source/version, base unit price, gross amount;
- promotion IDs/versions, applied/rejected benefits;
- line and cart discount allocations;
- bonus/reward line instructions;
- taxable basis and tax result/version;
- rounding policy/version;
- warnings/errors and explanation trace;
- input hash and result hash.

### 8.2 Sales-owned immutable snapshot
Persist enough data to reconstruct the commercial agreement:
- product, UOM, quantity, conversion factor;
- source price list, line, version;
- base price and gross amount;
- override details and approvals, if any;
- campaign/promotion/rule IDs and versions;
- benefit type, parameters, value, allocated amount;
- bonus product and quantity instruction;
- line/cart allocation;
- tax category/rate/basis/amount snapshot from Tax;
- currency and rounding policy;
- calculation time, channel, actor, device reference if relevant;
- calculation ID and input/result hashes.

Snapshot becomes immutable at the approved commitment point. Before that point, a new draft revision may replace a calculation while retaining required audit history.

### 8.3 Historical integrity
Published price or promotion changes never mutate posted order/invoice snapshots. Returns and credit notes reference original commercial snapshot and allocation. Corrections use explicit amendment, cancellation, reversal, or credit workflows. Never recalculate a historical transaction using today's rules.

## 9. Document lifecycle and price lock

- **Draft:** editable; recalculation may occur.
- **Submitted:** awaiting approval; snapshot policy must be defined.
- **Approved:** commercial terms locked or changed only through controlled reapproval.
- **Confirmed/committed:** immutable commercial commitment except amendment workflow.
- **Invoiced/posted:** historical snapshot immutable.
- **Cancelled:** promotion usage/budget release follows Promotion policy.
- **Returned/credited:** reference original allocation and return policy.

Recommendation for review: draft recalculates on material changes; submission stores a snapshot; approval confirms or revalidates; posting locks the commercial result. This is not yet approved policy.

## 10. Manual override and approval

Override is a governed command, never direct mutation of calculated fields.

Required audit:
- original system result and requested override;
- override type and reason code/comment;
- requesting actor/time;
- approver/time;
- authority policy;
- resulting snapshot and recalculation references.

Controls include tenant/branch/document permissions, amount/percentage thresholds, maker-checker, optional margin floor only with trusted Costing data, and mandatory recalculation of promotion/tax effects after approval. Posted documents cannot be directly overridden.

## 11. Functional requirements

Priority: M = mandatory baseline; S = should-have.

| ID | Requirement | Priority |
|---|---|---|
| SPI-FR-001 | Request base price from Pricing; no local duplicate algorithm | M |
| SPI-FR-002 | Request promotion evaluation from Promotion | M |
| SPI-FR-003 | Request tax calculation from Tax | M |
| SPI-FR-004 | Support line and whole-cart evaluation | M |
| SPI-FR-005 | Send validated customer/product/UOM/branch/currency/channel/time context | M |
| SPI-FR-006 | Use cart revision and calculation input hash | M |
| SPI-FR-007 | Recalculate on material context changes | M |
| SPI-FR-008 | Reject stale revision at commit | M |
| SPI-FR-009 | Display base price, discount, promotion, tax, net payable | M |
| SPI-FR-010 | Explain applied and rejected promotions | M |
| SPI-FR-011 | Persist full commercial snapshot in Sales | M |
| SPI-FR-012 | Preserve snapshot immutability after commitment/posting | M |
| SPI-FR-013 | Support governed manual price/discount override | M |
| SPI-FR-014 | Enforce maker-checker and approval thresholds | M |
| SPI-FR-015 | Represent bonus as structured Sales line/instruction | M |
| SPI-FR-016 | Prevent duplicate commits through idempotency | M |
| SPI-FR-017 | Support batch whole-cart calculation | M |
| SPI-FR-018 | Record calculation source versions and trace | M |
| SPI-FR-019 | Link cancellation/return to original snapshot | M |
| SPI-FR-020 | Emit Sales lifecycle events | M |
| SPI-FR-021 | Simulate draft without consuming promotion quota | M |
| SPI-FR-022 | Authorized commercial audit and reports | S |
| SPI-FR-023 | Quote-to-order snapshot carry-forward policy | S |
| SPI-FR-024 | Controlled reprice/renewal workflow | S |
| SPI-FR-025 | Reconciliation contract for future SFA offline sales | M |

## 12. Non-functional requirements

| ID | Area | Requirement |
|---|---|---|
| SPI-NFR-001 | Consistency | Same input and source versions yield same result |
| SPI-NFR-002 | Integrity | Committed snapshots immutable |
| SPI-NFR-003 | Security | Tenant/branch/role/resource scope enforced server-side |
| SPI-NFR-004 | Concurrency | Cart revision and optimistic concurrency prevent stale commit |
| SPI-NFR-005 | Idempotency | Retries cannot duplicate snapshot or usage consumption |
| SPI-NFR-006 | Performance | Batch evaluation; avoid N+1 calls |
| SPI-NFR-007 | Availability | Explicit failure policy by document state |
| SPI-NFR-008 | Audit | Override, approval, calculation, versions traceable |
| SPI-NFR-009 | Observability | Correlation ID and stage-level latency/error metrics |
| SPI-NFR-010 | Compatibility | Versioned domain contracts |
| SPI-NFR-011 | Privacy | Minimize PII in logs/traces |
| SPI-NFR-012 | Recovery | Replay/reconciliation without duplicate financial effects |
| SPI-NFR-013 | Precision | Decimal arithmetic and explicit rounding |
| SPI-NFR-014 | Maintainability | Sales orchestrates; algorithms remain in owning domains |

## 13. API and application contract outline

Suggested Sales endpoints:
- `POST /api/v1/sales/carts`
- `POST /api/v1/sales/carts/{cartId}/lines`
- `PATCH /api/v1/sales/carts/{cartId}/lines/{lineId}`
- `POST /api/v1/sales/carts/{cartId}/evaluate`
- `GET /api/v1/sales/carts/{cartId}/calculation`
- `POST /api/v1/sales/orders`
- `POST /api/v1/sales/orders/{orderId}/submit`
- `POST /api/v1/sales/orders/{orderId}/approve`
- `POST /api/v1/sales/orders/{orderId}/recalculate`
- `POST /api/v1/sales/orders/{orderId}/overrides`
- `POST /api/v1/sales/orders/{orderId}/cancel`
- `POST /api/v1/sales/returns`

Internal contracts:
`IPriceEvaluationService`, `IPromotionEvaluationService`, `ITaxCalculationService`, `ICommercialSnapshotRepository`, `ISalesApprovalService`, `ISalesLifecyclePublisher`.

These are proposals; final route and contract naming belongs to API design phase.

## 14. WPF user experience requirements

Show product/UOM/quantity, base unit price, price source, discount/promotion, bonus item/quantity, tax summary, net line/order total, eligibility explanation, stale calculation, and approval/override status.

Required states: loading, success, no promotion, no price, evaluation error, stale result, approval required, conflict, and future offline/not-supported state.

Keyboard-first operation is required. Recalculation must not steal focus or discard unsaved input. System-calculated amounts must not appear as freely editable fields.

## 15. Events and integration

Proposed events:
- `SalesCartCommercialEvaluationRequested`
- `SalesCartCommercialEvaluationCompleted`
- `SalesOrderSubmitted`
- `SalesOrderApproved`
- `SalesOrderCommitted`
- `SalesOrderInvoiced`
- `SalesOrderCancelled`
- `SalesReturnAccepted`
- `SalesCommercialOverrideRequested`
- `SalesCommercialOverrideApproved`

Event envelope includes tenant, aggregate ID/version, event ID, occurred time, correlation ID, and causation ID. Use outbox/inbox and idempotent consumers. Events do not replace synchronous evaluation when a user needs a price before confirmation.

## 16. Error model

| Code | Meaning | Handling |
|---|---|---|
| `SALES_CALCULATION_STALE` | Cart changed after evaluation | Re-evaluate |
| `SALES_PRICE_NOT_FOUND` | No eligible price | Block or approved exception |
| `SALES_PROMOTION_EVALUATION_FAILED` | Promotion service failed | Show failure, not “no promo” |
| `SALES_TAX_CALCULATION_FAILED` | Tax unavailable | Apply document-state policy; block posting |
| `SALES_COMMERCIAL_CONTEXT_INVALID` | Invalid customer/product/UOM/scope | Correct context/master |
| `SALES_OVERRIDE_APPROVAL_REQUIRED` | Override needs approval | Submit approval |
| `SALES_SNAPSHOT_IMMUTABLE` | Attempt to mutate committed snapshot | Amendment/correction workflow |
| `SALES_IDEMPOTENCY_CONFLICT` | Same key, different payload | Reject and investigate |
| `SALES_DOMAIN_VERSION_UNSUPPORTED` | Contract/schema mismatch | Upgrade or supported version |

## 17. Security and audit

- Enforce tenant, legal entity, branch, role, and data scope on every operation.
- Derive tenant from authenticated principal; validate all client references.
- Contract-price visibility may require a separate permission.
- Salesman cannot manipulate source IDs to force a benefit.
- Override requires authority and immutable audit.
- Minimize personal data in calculation trace.
- Authenticate internal service calls and propagate correlation context.
- PostgreSQL RLS may be defense-in-depth, not a replacement for application authorization.
- Snapshot and event access is scope-controlled.

## 18. Testing strategy

**Unit:** orchestration order, error propagation, cart revision, stale result, snapshot immutability, idempotency, override authorization.

**Contract:** Pricing, Promotion, Tax request/response; version mismatch; unsupported feature.

**Integration:** PostgreSQL persistence, optimistic concurrency, snapshot+outbox atomicity, approval, cancellation/return lineage, tenant isolation.

**Golden fixtures:** context, source versions, promotion versions, tax version, expected line totals, allocation, tax, final total, reason codes.

**E2E scenarios:**
1. Add product → evaluate → submit → approve → invoice.
2. Change quantity → recalculate → stale revision rejected.
3. Cart promotion → allocation → tax.
4. Override → approval → recalculate → snapshot.
5. Cancel order → reconcile usage.
6. Return product → reference original allocation.
7. Retry commit → no duplicate order/snapshot/usage.
8. Change current price/promotion → historical order unchanged.

## 19. Operational metrics

- Evaluation latency p50/p95/p99.
- Success/failure by domain.
- No-price rate.
- Promotion and Tax failure rate.
- Stale revision rejection rate.
- Manual override rate/value.
- Approval queue age.
- Snapshot persistence failure rate.
- Idempotency conflict rate.
- Return allocation mismatch.
- Contract version mismatch.

SLO targets must be established through realistic workload modelling and load tests.

## 20. Open decisions — NOT APPROVED

| ID | Decision | Options/questions | Recommendation for review |
|---|---|---|---|
| SPI-OD-001 | Commitment point | Draft/submit/approval/confirmation/posting | Snapshot on submit; lock at approved commitment/posting |
| SPI-OD-002 | Reprice at approval | Always/if stale/never | Revalidate if context or source versions changed |
| SPI-OD-003 | Quote-to-order | Carry snapshot/recalculate | Carry only while valid; otherwise explicit re-evaluation |
| SPI-OD-004 | Price lock | Order or invoice | Explicit per document type |
| SPI-OD-005 | Promotion quota reservation | Evaluate/submit/approve/commit | Reserve at accepted commitment |
| SPI-OD-006 | Tax sequence | Discount before/after tax; inclusive/exclusive | Tax-owner policy |
| SPI-OD-007 | Tax failure | Save draft/block submit/block posting | Incomplete draft may be saved; block posting |
| SPI-OD-008 | Promotion failure | Fail-open/fail-closed | No silent omission; explicit exception |
| SPI-OD-009 | Price failure | Manual quote/override? | Controlled exception and approval |
| SPI-OD-010 | Override threshold | Role/amount/percentage/margin | Delegated authority matrix |
| SPI-OD-011 | Customer-less sale | Generic customer/mandatory customer | Approve walk-in model explicitly |
| SPI-OD-012 | Multi-currency | Per entity/transaction | Currency and FX policy required |
| SPI-OD-013 | Rounding | Per line/document/currency | Shared server policy |
| SPI-OD-014 | Bonus shortage | Block/partial/backorder/substitute | Explicit fulfilment policy |
| SPI-OD-015 | Return allocation | Reverse original discount proportionally? | Reference original allocation |
| SPI-OD-016 | Sales return price | Original snapshot/current price | Original snapshot |
| SPI-OD-017 | Invoice from order | Carry snapshot/recalculate | Carry committed snapshot absent amendment |
| SPI-OD-018 | Approval change | Reapproval on commercial change? | Reapprove material changes |
| SPI-OD-019 | Usage release | Cancellation/return timing | Promotion-owned lifecycle contract |
| SPI-OD-020 | Offline transactions | Which SFA states may commit? | Decide in SFA Offline phase |
| SPI-OD-021 | Calculation retention | All attempts/committed only | Persist committed and exceptions; limit previews |
| SPI-OD-022 | Margin guard | Minimum margin? | Only with trusted Costing data |
| SPI-OD-023 | Snapshot schema | Header/line/unified | Header + line allocation |
| SPI-OD-024 | Recalculation UX | Automatic/debounced/manual | Automatic for material changes with visible revision |

## 21. Phase 1 acceptance criteria

- Ownership boundaries are clear.
- Sales does not duplicate Pricing, Promotion, or Tax algorithms.
- Context and recalculation triggers are defined.
- Snapshot and immutability requirements are documented.
- Failure is distinguishable from “no benefit.”
- Approval and override controls are specified.
- Return/cancellation lineage is covered.
- APIs, events, tests, and metrics are outlined.
- Open decisions are visible and not treated as approved.

## 22. Next phases

1. **Phase 2 — Commercial Workflow & Policy Decision Matrix:** price lock, recalculation points, tax sequence, quota, failure behavior, override authority, returns, quote-to-order.
2. Phase 3 — Domain Architecture & Application Service Design.
3. Phase 4 — Sales Commercial Snapshot Database Engineering & ERD.
4. Phase 5 — API and Internal Contract Specification.
5. Phase 6 — WPF Sales UX and State Model.
6. Phase 7 — Pricing/Promotion/Tax/Inventory Integration Plan.
7. Phase 8 — Security, Testing, and Acceptance.
8. Phase 9 — SFA Offline Pricing Integration.
9. Phase 10 — Production Readiness and Engineering Skill.

**Phase 1 status:** Complete as a reviewable BRS baseline. Section 20 decisions require explicit approval before final DDL and implementation.
