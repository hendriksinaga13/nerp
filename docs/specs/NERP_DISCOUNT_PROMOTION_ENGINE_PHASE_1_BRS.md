# NERP Enterprise V3 — Discount & Promotion Engine
## Phase 1: Business Requirements & Scope (BRS)

**Document ID:** NERP-DPE-BRS-001 | **Version:** 1.0 | **Status:** Engineering baseline; policies pending approval  
**Platform:** C# WPF, ASP.NET Core, PostgreSQL, modular monolith, hybrid deployment  
**Related domains:** MDM, Pricing, Sales, Inventory, Tax, Finance, SFA

---

## 1. Executive summary

NERP Discount & Promotion Engine is a centralized, policy-driven capability that determines promotional eligibility, calculates benefits, allocates discounts/bonuses to transaction lines, resolves conflicts, and produces an auditable explanation.

The engine is shared by NERP Desktop, Sales workflows, and SFA. Online evaluation is authoritative on the server. SFA may evaluate a limited, versioned, signed subset of rules offline. Server reconciliation is required when offline transactions synchronize.

This BRS establishes business scope and requirements. It does not silently finalize stacking, precedence, budget consumption, retroactive eligibility, or stale offline promotion acceptance.

## 2. Business objectives

1. Standardize promotions across sales channels.
2. Reduce manual discount calculation and inconsistent salesperson practices.
3. Support trade promotions, free goods, bundles, quantity tiers, and invoice-level incentives.
4. Control who can create, approve, publish, consume, and override promotions.
5. Measure promotion cost and utilization.
6. Prevent duplicate or conflicting benefit application.
7. Preserve exact promotion results on historical transactions.
8. Support controlled offline selling through SFA.
9. Trace campaign → rule → transaction → benefit → approval.
10. Add promotion types without embedding all logic in Sales.

## 3. Scope

### 3.1 In scope
- Campaign and promotion lifecycle.
- Rule definition and eligibility.
- Targeting by product, customer, group, channel, branch, territory, salesman, warehouse, and time where approved.
- Percentage/fixed discounts; quantity/value tiers.
- Buy-X-get-Y, free goods, bundle and mix-and-match.
- Cart/order-level benefits.
- Priority, exclusivity, stacking, caps, conflict handling, benefit allocation.
- Budget/usage limits where configured.
- Approval, publishing, versioning, effective dates, suspension, expiry, audit.
- Simulation, preview, explanation, reporting.
- Sales order/invoice integration.
- SFA offline-compatible package and server reconciliation.
- Integration contracts with Pricing, Tax, Inventory, Finance.

### 3.2 Out of scope for this phase
- Full loyalty points wallet.
- Consumer coupon marketplace.
- Supplier-funded rebate settlement portal.
- Trade promotion optimization/AI forecasting.
- Marketing automation.
- General ledger posting design.
- Inventory reservation/ATP algorithm.
- Supplier quotation discount evaluation.
- Costing/HPP calculation.
- Tax law interpretation.
- Final UI screen designs and physical database DDL.

## 4. Domain boundaries and ownership

| Domain | Owns | Promotion Engine may request |
|---|---|---|
| MDM | Product/customer identity, group, channel, UOM, status, assignments | Read eligible context |
| Pricing | Price lists, price resolution, base price | Base price and pricing context |
| Promotion | Campaigns, rules, eligibility, benefit calculation, allocation, usage controls | Owns promotion decisions |
| Sales | Order/invoice/return lifecycle and transaction snapshots | Evaluate and persist result |
| Inventory | Stock ledger, reservation, movement | Validate/reserve bonus goods through contract |
| Tax | Tax classification and calculation | Discount allocation and taxable basis |
| Finance | Accounting and financial reporting | Promotion expense/utilization data |
| SFA | Local order capture and offline queue | Consume signed offline package |

Promotion Engine must not directly write stock ledger, Sales posted documents, tax ledger, or GL journals. Sales owns transaction persistence; Inventory owns stock movement; Tax owns tax calculation; Finance owns accounting.

## 5. Core business concepts

- **Campaign:** business container with owner, objective, period, target, approval state, and reporting identity.
- **Promotion:** published commercial offer with eligibility conditions and one or more benefits.
- **Rule:** versioned, testable, explainable condition/action definition.
- **Benefit:** line discount, cart discount, special price adjustment via Pricing contract, free product quantity, bundle price, or explicitly permitted combination.
- **Evaluation:** side-effect-free decision over transaction context and a published rule version.
- **Allocation:** deterministic distribution of benefit to eligible lines, persisted for returns, tax, and accounting.
- **Usage/budget:** consumption against monetary, quantity, customer, branch, or redemption limits; reservation and final consumption timing require policy approval.

## 6. Promotion taxonomy

| Code | Type | Example |
|---|---|---|
| DPE-01 | Percentage discount | 5% off selected products |
| DPE-02 | Fixed amount | Rp10,000 off a line |
| DPE-03 | Quantity tier | 1–10 cases 2%; 11–20 cases 4% |
| DPE-04 | Value tier | Spend Rp2m, get Rp100k off |
| DPE-05 | Buy X Get Y | Buy 10 cases, receive 1 case |
| DPE-06 | Same-product bonus | Buy 12 pcs, get 1 pc |
| DPE-07 | Different-product bonus | Buy A, get B |
| DPE-08 | Bundle | A+B+C at package price |
| DPE-09 | Mix-and-match | Any 3 items from product group |
| DPE-10 | Customer-specific | Special offer for customer X |
| DPE-11 | Customer group | Wholesale group offer |
| DPE-12 | Channel-specific | GT-only promotion |
| DPE-13 | Branch/territory | Regional campaign |
| DPE-14 | Time-window | Seasonal/weekend campaign |
| DPE-15 | Cart-level | Order threshold discount |
| DPE-16 | Coupon/code | Redeem campaign code |
| DPE-17 | Loyalty tier | Tier-based offer (future integration) |
| DPE-18 | Sales incentive | Salesman achievement reward (separate domain boundary) |

Salesman commissions/incentives are not automatically customer invoice discounts.

## 7. Lifecycle

```mermaid
flowchart TD
 A[Draft] --> B[Configure Rules and Benefits]
 B --> C[Validate and Simulate]
 C --> D{Valid?}
 D -- No --> B
 D -- Yes --> E[Submit for Approval]
 E --> F{Approved?}
 F -- No --> B
 F -- Yes --> G[Publish Immutable Version]
 G --> H[Distribute Online/Offline Rules]
 H --> I[Evaluate Transactions]
 I --> J[Record Usage and Allocation]
 J --> K[Monitor and Reconcile]
 K --> L[Expire or Retire]
```

Proposed states: Draft, Pending Approval, Approved, Published, Scheduled, Active, Suspended, Expired, Retired, Rejected, Cancelled. Final state transitions must prevent unauthorized publication and define immediate suspension behavior.

## 8. Actors and responsibilities

| Actor | Responsibilities | Restrictions |
|---|---|---|
| System Administrator | Technical configuration, roles, access | Does not automatically approve commercial offers |
| Promotion Administrator | Draft, clone, simulate, maintain rules | Cannot self-approve where SoD applies |
| Trade Marketing/Commercial Manager | Define objectives and target | Approval limits apply |
| Pricing Manager | Review price impact and discount interaction | Cannot alter posted transactions |
| Sales Manager | Request/approve within delegation | Cannot bypass published rules |
| Branch Manager | Manage delegated branch promotions | Branch scope only |
| Supervisor | Monitor usage and exceptions | Read-only unless delegated |
| Salesman | Use eligible published offers in SFA | Cannot edit promotion rules |
| Finance | Review costs, budgets, utilization | Does not own rule execution |
| Inventory/Warehouse | Fulfil bonus goods | Promotion does not move stock |
| Auditor | Read configuration, approvals, trace | No write access |

### 8.1 Segregation of duties
- Creator, approver, and publisher can be separated based on risk.
- A user cannot approve their own promotion when independent approval is required.
- Manual overrides require reason codes and authorization.
- Changes to bonus products, discount limits, budgets, or dates may require reapproval.
- Emergency publication is a separate permission with retrospective review.

## 9. Functional requirements

Priority: M = mandatory baseline; S = should-have; F = future/optional.

### 9.1 Campaign and promotion management
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-001 | Create, edit, clone, submit, approve, publish, suspend, expire, retire | M |
| DPE-FR-002 | Campaign may contain multiple promotions | M |
| DPE-FR-003 | Business owner, objective, code, description, cost-center reference | M |
| DPE-FR-004 | Effective period and business timezone | M |
| DPE-FR-005 | Draft and immutable published versions | M |
| DPE-FR-006 | Validate overlap/duplicate active configuration | M |
| DPE-FR-007 | Attach supporting document references | S |
| DPE-FR-008 | Full change history and actor audit | M |

### 9.2 Eligibility and targeting
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-009 | Target product, category, brand, product group | M |
| DPE-FR-010 | Target customer, group, type, channel | M |
| DPE-FR-011 | Target legal entity, branch, territory, sales scope | M |
| DPE-FR-012 | Target sales channel, including SFA/Desktop | M |
| DPE-FR-013 | Minimum/maximum quantity and order value | M |
| DPE-FR-014 | Date/time windows and weekdays | S |
| DPE-FR-015 | Customer/product exclusions | M |
| DPE-FR-016 | Validate target references and effective assignments against MDM | M |
| DPE-FR-017 | Coupon/code eligibility | F |
| DPE-FR-018 | Explain eligible/ineligible decision | M |

### 9.3 Discount and benefit calculation
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-019 | Percentage discount | M |
| DPE-FR-020 | Fixed amount discount | M |
| DPE-FR-021 | Quantity/value tiers | M |
| DPE-FR-022 | Buy-X-get-Y bonus quantity | M |
| DPE-FR-023 | Different reward product | M |
| DPE-FR-024 | Bundle and mix-and-match | S |
| DPE-FR-025 | Line-level and cart-level benefit | M |
| DPE-FR-026 | Maximum discount amount/percentage cap | M |
| DPE-FR-027 | Per-customer/order/period benefit limits | S |
| DPE-FR-028 | Return currency, basis, amount, quantity, rounding trace | M |
| DPE-FR-029 | Reject unsupported operators and invalid formulas | M |

### 9.4 Conflict, stacking, allocation
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-030 | Explicit priority and exclusivity policies | M |
| DPE-FR-031 | Stackable/non-stackable promotion definitions | M |
| DPE-FR-032 | Detect duplicate benefit application | M |
| DPE-FR-033 | Deterministic tie/conflict outcome | M |
| DPE-FR-034 | Allocate cart discount to eligible lines | M |
| DPE-FR-035 | Preserve allocation for returns, tax, accounting | M |
| DPE-FR-036 | Prevent discount exceeding eligible amount/floor | M |
| DPE-FR-037 | Return applied, rejected, skipped rules with reason codes | M |

### 9.5 Budget, quota, usage
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-038 | Configure monetary budget and/or quantity quota | S |
| DPE-FR-039 | Track usage by campaign, promotion, customer, branch, period | S |
| DPE-FR-040 | Define reserve, consume, release, reverse lifecycle | M |
| DPE-FR-041 | Concurrency-safe quota reservation when enabled | M |
| DPE-FR-042 | Reconcile usage on cancellation, return, rejection, reversal | M |
| DPE-FR-043 | Utilization and remaining quota reports | S |

### 9.6 Approval, governance, audit
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-044 | Configurable approval workflow and authority thresholds | M |
| DPE-FR-045 | Enforce SoD/maker-checker | M |
| DPE-FR-046 | Publish immutable version with actor, time, content hash | M |
| DPE-FR-047 | Suspend with reason and audit | M |
| DPE-FR-048 | Emergency exception and retrospective review | S |
| DPE-FR-049 | Audit manual override and admin changes | M |

### 9.7 Simulation, explanation, reporting
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-050 | Simulate without consuming quota | M |
| DPE-FR-051 | Preview benefit/margin impact when authorized cost data exists | S |
| DPE-FR-052 | Explain applied/rejected rules and allocation | M |
| DPE-FR-053 | Report campaign performance, redemption, discount, bonus, utilization | S |
| DPE-FR-054 | Export authorized reports | S |
| DPE-FR-055 | Compare campaign versions and outcomes | S |

### 9.8 Sales and SFA
| ID | Requirement | Priority |
|---|---|---|
| DPE-FR-056 | Evaluate Sales line and full cart | M |
| DPE-FR-057 | Return bonus lines as structured instructions, not stock movements | M |
| DPE-FR-058 | Persist promotion snapshot and allocation | M |
| DPE-FR-059 | Reconcile cancellation and return | M |
| DPE-FR-060 | Build signed/versioned offline-compatible package | M |
| DPE-FR-061 | Execute only explicitly supported offline rule types | M |
| DPE-FR-062 | Revalidate offline result on sync | M |
| DPE-FR-063 | Idempotent usage consumption on retry | M |

## 10. Non-functional requirements

| ID | Area | Requirement |
|---|---|---|
| DPE-NFR-001 | Consistency | Same input and rule version yields deterministic output |
| DPE-NFR-002 | Integrity | Published rules and posted snapshots immutable |
| DPE-NFR-003 | Security | Tenant/branch/role/resource scope enforced server-side |
| DPE-NFR-004 | Audit | Sensitive changes and overrides traceable |
| DPE-NFR-005 | Performance | Batch evaluation and bounded DB round trips |
| DPE-NFR-006 | Availability | Explicit Sales behavior on evaluation failure |
| DPE-NFR-007 | Offline | Signed packages, version/expiry validation, reconciliation |
| DPE-NFR-008 | Concurrency | Quota usage updates concurrency-safe |
| DPE-NFR-009 | Maintainability | Explicit, versioned, testable rule types |
| DPE-NFR-010 | Observability | Correlation ID, rule version, result, latency, reason |
| DPE-NFR-011 | Privacy | Minimize personal data in logs/packages |
| DPE-NFR-012 | Recovery | Backup/restore and usage reconciliation procedures |
| DPE-NFR-013 | Compatibility | API and offline package schema versioning |
| DPE-NFR-014 | Localization | Currency, decimal, timezone formatting separate from calculation |
| DPE-NFR-015 | Safety | Invalid/ambiguous rules fail explicitly |

Performance SLOs must be set after workload modelling and load testing; this BRS does not invent throughput targets.

## 11. Business process scenarios

### A. Percentage discount
Sales adds product → Pricing resolves base price → Promotion checks customer/product/channel/branch/date → calculates benefit and trace → Sales displays and persists snapshot at the defined commitment point.

### B. Buy 10 get 1
Validate qualifier product/UOM → normalize quantity → calculate reward quantity using configured rounding → return bonus line instruction → Sales/Inventory handles availability, reservation, delivery, and stock movement.

### C. Cart threshold
Sales sends complete cart → engine calculates eligible subtotal → checks threshold → allocates benefit deterministically → persists allocation for tax, returns, and finance.

### D. Conflicting promotions
Load all eligible rules → apply published priority/stacking policy → resolve exclusive/stackable groups → unresolved tie returns configuration conflict → explain applied/rejected rules.

### E. Offline SFA
Server assigns signed package → SFA evaluates compatible rules → stores package/version/trace → queues transaction → server revalidates and reconciles usage → mismatch enters explicit conflict workflow; no last-write-wins.

## 12. Data and transaction principles

- Promotion master data is relational and tenant-scoped.
- JSONB may store constrained rule configuration, but type, version, status, owner, dates, scope, and key numeric values remain queryable relational data.
- JSONB rule documents require schema version and validation.
- Do not store all campaign facts in one opaque JSON document.
- Published versions are immutable.
- Sales owns immutable promotion snapshots.
- Bonus fulfillment is Sales/Inventory responsibility.
- Usage reservations require idempotency and concurrency-safe transaction handling.
- Returns reference original allocation; never recalculate using today's rules.
- Simulation never consumes quota.
- Cancellation/return release behavior is policy-specific.

## 13. Integration requirements

| Integration | Direction | Contract |
|---|---|---|
| MDM | Read | Product/customer/group/channel/UOM/status/assignment |
| Pricing Engine | Request/response | Base price and pricing context |
| Sales | Bidirectional | Cart evaluation, snapshot, cancellation/return events |
| Inventory | Request/response/events | Bonus validation, reservation, fulfillment |
| Tax | Request/response | Discount allocation and taxable basis |
| Finance | Events/read model | Promotion expense and utilization |
| SFA | Package + sync | Signed rules, offline snapshot, reconciliation |

No cross-domain direct table writes. Use application contracts, domain events, or internal service interfaces.

## 14. Error categories

`PROMOTION_CONTEXT_INVALID`, `PROMOTION_NOT_ACTIVE`, `PROMOTION_NOT_ELIGIBLE`, `PROMOTION_RULE_UNSUPPORTED`, `PROMOTION_CONFIGURATION_INVALID`, `PROMOTION_CONFLICT`, `PROMOTION_QUOTA_EXCEEDED`, `PROMOTION_BUDGET_EXCEEDED`, `PROMOTION_PACKAGE_EXPIRED`, `PROMOTION_PACKAGE_SIGNATURE_INVALID`, `PROMOTION_REVALIDATION_REQUIRED`, `PROMOTION_ALLOCATION_FAILED`, `PROMOTION_USAGE_RESERVATION_CONFLICT`.

Sales must distinguish “no promotion applies” from “promotion evaluation failed.”

## 15. Reporting requirements

1. Active, scheduled, suspended, expired promotions.
2. Campaign usage by date, branch, channel, customer group.
3. Discount amount by promotion and product.
4. Bonus quantity by product and warehouse/branch.
5. Redemption by salesman.
6. Budget/quota utilization.
7. High rejection/conflict rates.
8. Manual overrides and emergency exceptions.
9. Offline package age and server mismatch.
10. Benefit allocation on returned/cancelled transactions.

Margin/ROI reports require authorized Costing/Finance data; selling price alone is not enough to infer margin.

## 16. Risks and controls

| Risk | Control |
|---|---|
| Excessive discounts | Approval thresholds, caps, simulation, cost-aware reports |
| Duplicate promotions | Priority/exclusivity and duplicate-benefit detection |
| Incorrect bonus quantity | UOM-aware calculation and golden tests |
| Campaign overspend | Concurrency-safe reservation/usage |
| Local rule manipulation | Signed package and server revalidation |
| Historical transaction changes | Immutable snapshot |
| Tax/return mismatch | Deterministic allocation snapshot |
| Rule complexity | Supported rule catalog and versioned compiler |
| Unauthorized publication | RBAC, SoD, approval |
| Promotion outage | Explicit fail-open/fail-closed policy per promotion class |

## 17. Open business decisions — NOT APPROVED

Recommendations below are discussion proposals, not final decisions.

| ID | Decision | Options/questions | Initial recommendation |
|---|---|---|---|
| DPE-OD-001 | Domain/schema | `promotion` vs `pricing` subdomain | Separate `promotion` domain/schema |
| DPE-OD-002 | Stacking | Stack all, exclusive, selected combinations | Explicit rule groups; exclusive by default |
| DPE-OD-003 | Priority | Fixed, specificity, best benefit | Configured priority; ties rejected |
| DPE-OD-004 | Best benefit | Auto-select greatest discount? | Only if campaign policy explicitly says so |
| DPE-OD-005 | Discount sequence | Additive/compounding | Explicit per group |
| DPE-OD-006 | Discount base | Before/after other discounts and tax | Define by benefit type with Tax owner |
| DPE-OD-007 | Quantity basis | Requested UOM/base UOM | Base UOM |
| DPE-OD-008 | Buy-X-get-Y rounding | Floor, multiples, partial qualification | Whole qualifying multiples unless specified |
| DPE-OD-009 | Bonus product | Same, different, alternatives | Same/different initially |
| DPE-OD-010 | Bonus shortage | Block, partial, substitute | Explicit policy; no silent substitution |
| DPE-OD-011 | Bundle | Fixed package price/component discounts | Distinct benefit types |
| DPE-OD-012 | Cart allocation | Pro-rata, value-based, eligible-only | Eligible-only deterministic pro-rata |
| DPE-OD-013 | Budget | Monetary, quantity, both, none | Optional monetary and quantity limits |
| DPE-OD-014 | Usage point | Order, approval, posting, delivery | Reserve at accepted order; consume at defined event |
| DPE-OD-015 | Cancellation | Release reserved quota? | Reverse by event type |
| DPE-OD-016 | Return | Reverse usage proportionally? | Reference original allocation |
| DPE-OD-017 | Customer cap | Per order/day/month/lifetime | Configurable period caps |
| DPE-OD-018 | Branch authority | HQ only/delegated branch | HQ governance with delegated scope |
| DPE-OD-019 | Emergency promo | Immediate publication? | Separate permission + retrospective review |
| DPE-OD-020 | Retroactive promo | Past effective date? | No retroactive change to posted docs |
| DPE-OD-021 | Coupon | Initial release? | Phase 2 |
| DPE-OD-022 | Loyalty | Include points/tier? | Separate future domain |
| DPE-OD-023 | Offline validity | Maximum package age? | Set risk-based maximum age |
| DPE-OD-024 | Offline mismatch | Accept/approval/reject/manual review | Risk-based reconciliation |
| DPE-OD-025 | Engine outage | Fail-open/fail-closed | Per promotion class; critical controls fail closed |
| DPE-OD-026 | Manual override | Roles, limits, reasons, approval | Role + threshold + reason + audit |
| DPE-OD-027 | Margin floor | Enforce minimum margin? | Optional, requires reliable cost |
| DPE-OD-028 | Promotion expense | Accounting treatment/GL mapping | Finance-owned policy |
| DPE-OD-029 | Timezone | Tenant/branch/legal entity | Store UTC; evaluate configured business timezone |
| DPE-OD-030 | Currency | Campaign currency/FX source | Explicit currency and FX policy |
| DPE-OD-031 | Tax treatment | Discount/bonus tax treatment | Tax domain determines |
| DPE-OD-032 | Return bonus | Return bonus/clawback/net adjustment | Define by original promotion and fulfillment state |

## 18. Phase 1 acceptance criteria

Phase 1 is reviewable when scope/exclusions, domain ownership, promotion catalog, actors/SoD, functional and non-functional requirements, scenarios, integration boundaries, and open decisions are documented. Recommendations must not be mistaken for approved policies.

This BRS is not production implementation and does not authorize final DDL or code until critical business policies and Phase 2 rules are approved.

## 19. Next phases

1. **Phase 2 — Business Rules & Decision Matrix:** promotion types, operators, precedence, stacking, benefit sequence, allocation, budget/usage lifecycle, return/cancellation, offline policy.
2. Phase 3 — Domain Architecture & Component Design.
3. Phase 4 — Database Engineering & ERD.
4. Phase 5 — Rule Evaluation and Benefit Allocation Algorithms.
5. Phase 6 — API Contracts.
6. Phase 7 — Sales/Pricing/Tax/Inventory Integration.
7. Phase 8 — SFA Offline Package and Reconciliation.
8. Phase 9 — Security, Testing, and Acceptance.
9. Phase 10 — Production Readiness and Engineering Skill.

**Phase 1 status:** Complete as a reviewable BRS baseline. Section 17 remains open until explicitly approved.
