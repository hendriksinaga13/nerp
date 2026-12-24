# Prompt 03 — Implement an Approved Database Package

Activate `/nerp-enterprise-v3-database-engineering`.

Implement only the approved design/ADR: [REFERENCE].

Requirements:
- inspect current branch and migrations,
- create/update entities and explicit EF Core configurations,
- create migration(s) with safe expand/backfill/contract approach,
- enforce tenant-safe FK and constraints,
- add indexes based on known queries,
- use explicit decimal precision and delete behavior,
- add unit/integration tests against real PostgreSQL,
- update data dictionary and migration notes,
- do not auto-apply to production,
- do not delete or rewrite posted facts,
- preserve compatibility or document required coordinated deployment.

Run available tests and report exact commands, results, skipped tests, and remaining risks. Do not claim production-ready without the full production gate.
