# PROMPT 00 — NERP V3 Project Initialization

You are working inside the NERP Enterprise V3 repository. First read:
- `.agents/skills/nerp-enterprise-v3-full-production/SKILL.md`
- all relevant files under its `references/`
- `.agents/rules/nerp-architecture.md`
- all current `docs/` blueprint documents.

Respect locked stack: C# WPF, ASP.NET Core, PostgreSQL, EF Core + Npgsql, modular monolith, REST/OpenAPI, hybrid deployment.

Your first task is NOT to build modules. Perform repository discovery only:
1. Inventory files, solution/project structure, frameworks, package versions and build configuration.
2. Identify current architecture and actual module boundaries.
3. Inspect database schema, migrations, seed data and persistence patterns.
4. Inspect authentication, authorization, tenant scoping, audit and secrets handling.
5. Inspect tests, CI, logging, health checks, deployment and documentation.
6. Run safe read-only inspection commands and build/tests only when safe.
7. Identify defects, duplication, security risks, architectural drift and missing capabilities.

Create:
- `docs/audit/PROJECT_AUDIT.md`
- `docs/audit/ARCHITECTURE_GAP_ANALYSIS.md`
- `docs/audit/IMPLEMENTATION_ROADMAP.md`
- `docs/audit/TECHNICAL_RISK_REGISTER.md`

For every finding label it Verified / Suspected / Unknown and include evidence (file path, symbol, command output, or test result). Do not invent findings.

Do not:
- delete or overwrite existing code,
- run destructive commands,
- alter production data,
- apply production migrations,
- install large dependencies without approval,
- refactor broadly,
- scaffold all modules,
- claim tests passed if they were not run.

Finish with a concise executive summary, prioritized blockers, decisions needed from the owner, and the smallest safe next implementation step. Wait for approval before implementation.
