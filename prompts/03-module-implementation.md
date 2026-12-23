# PROMPT 03 — Implement One Approved Module

Implement only the named and approved module/vertical slice. Read its domain spec and inspect neighboring module contracts first.

Before coding, state:
- user/business outcome,
- in-scope and out-of-scope,
- aggregates and invariants,
- API contracts,
- permission and tenant scope,
- database changes,
- events/integrations,
- failure and reversal behavior,
- tests and acceptance criteria.

Then implement in small increments. Keep domain logic out of WPF and controllers. Add migration only after schema review. Add unit, integration, authorization, idempotency and concurrency tests appropriate to the workflow. Run tests and report exact results. Update docs and ADRs. Do not broaden scope silently.
