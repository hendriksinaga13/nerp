# Prompt 01 — Initialize NERP Database Engineering

Activate `/nerp-enterprise-v3-database-engineering`.

You are working on NERP Enterprise V3. Follow the skill and all references.

Task: perform a READ-ONLY repository and database architecture audit. Do not modify code, schema, migrations, or data.

Inspect:
- solution/project structure,
- .NET, EF Core, Npgsql and PostgreSQL versions,
- DbContext/entity configurations,
- migrations and current schema,
- existing business modules and database access,
- tenant/branch/warehouse scope,
- inventory, costing, finance, accounting and sync implementation,
- tests and deployment configuration.

Create:
1. `docs/database/audit/REPOSITORY_DATABASE_AUDIT.md`
2. `docs/database/audit/SCHEMA_INVENTORY.md`
3. `docs/database/audit/ARCHITECTURE_GAP_ANALYSIS.md`
4. `docs/database/audit/TECHNICAL_RISK_REGISTER.md`
5. `docs/database/audit/PHASED_IMPLEMENTATION_PLAN.md`

For each finding cite exact file paths and symbols. Separate verified facts, assumptions, and unknowns. Compare with the locked architecture and decision register. Do not invent a current implementation. Stop and present findings for approval.
