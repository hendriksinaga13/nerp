# PROMPT 04 — Principal Engineer Code Review

Review the current diff and related code. Do not modify files during the initial review.

Check:
- correctness and domain invariants,
- tenant/branch/warehouse isolation,
- authorization and privilege escalation,
- concurrency and idempotency,
- transaction boundaries and ledger immutability,
- SQL/query performance and N+1 behavior,
- API contract compatibility,
- WPF responsiveness and MVVM separation,
- exception handling and sensitive logging,
- migration safety,
- test quality and missing negative cases,
- maintainability and module coupling.

Report findings by Critical/High/Medium/Low with exact file/line references and remediation. Distinguish confirmed bugs from concerns. After approval, fix only agreed findings and rerun relevant tests.
