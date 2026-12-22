# PROMPT 01 — Deep Repository Audit

Read the NERP skill and permanent rules. Audit the existing repository without modifying application code.

Inspect:
- solution/project graph and dependency direction,
- target frameworks and NuGet packages,
- configuration and secret management,
- EF Core DbContext, entity mappings, migrations and SQL,
- tenant and branch enforcement,
- authentication/authorization and audit trail,
- inventory and finance posting logic,
- API contracts, validation, error handling and OpenAPI,
- WPF MVVM, API clients and UI states,
- background jobs, outbox/inbox and integrations,
- tests, CI/CD, deployment, logs, metrics and backup documentation.

Produce evidence-based reports under `docs/audit/`. Include a severity-ranked issue list and test/build results. Distinguish missing implementation from implementation not yet inspected. No code changes until approved.
