# PROMPT 05 — Release / Production Readiness Assessment

Assess the release against `docs/09-testing-quality-gates.md` and `docs/10-devops-hybrid-operations.md`.

Collect evidence for:
- approved scope and business acceptance,
- build and automated tests,
- security and tenant-isolation tests,
- dependency and secret scans,
- migration and upgrade validation,
- performance/load results,
- observability and alerting,
- backup and verified restore,
- RPO/RTO and DR drill,
- runbooks, support and rollback,
- tax/legal/business policy approvals,
- known defects and risk acceptance.

Return PASS / FAIL / NOT VERIFIED for every gate, with evidence. Do not infer pass from documentation or compilation. If any critical gate is FAIL or NOT VERIFIED, recommend NO-GO and list the smallest actions required.
