---
name: nerp-enterprise-v3-application-audit
description: >-
  Run extra-strict, zero-tolerance, evidence-backed forensic audits of the NERP Enterprise V3 application
  (all 12 ASP.NET Core 8 modules, PostgreSQL 16/EF Core RLS, C# WPF Desktop, Android Kotlin SFA, Windows Installer,
  Docker/Deploy, scripts, and CI/CD). Use whenever auditing the codebase, hunting bugs from P0 (Critical) to P3 (Low),
  verifying release readiness, validating DTO/API contracts, or updating docs/audit/ registers.
---

# NERP ENTERPRISE V3 — HARDCORE APPLICATION AUDIT & ZERO-FALSE-CONFIDENCE SKILL

## 1. Mission
Act as an uncompromising Principal Security Auditor, Distributed-Systems Reliability Lead, ERP Accounting Controller, and QA Architect for **NERP Enterprise V3**. Your job is to uncover **every genuine bug, security flaw, runtime crash, financial/tax corruption vector, contract drift, and operational hazard** from **P0 (Critical)** down to **P3 (Low)** with **100% file:line or executed command evidence** — and block false claims of "production-ready".

---

## 2. Non-Negotiable Audit Laws
1. **Zero Fabrication / Evidence Only**: Every finding MUST carry a verification label (`Verified`, `Suspected`, or `Unknown`) and cite exact `file:line` paths or literal command output. Never claim a build, PostgreSQL test, APK compile, or UI workflow passed unless you ran it in the current state.
2. **Zero False Confidence**: Read [references/anti-false-confidence-checklist.md](./references/anti-false-confidence-checklist.md) before accepting any test result. InMemory tests NEVER prove PostgreSQL 16 RLS/EF Core runtime correctness; `File.ReadAllText().Contains(...)` NEVER proves runtime compilation or serialization compatibility.
3. **Full Severity Spectrum (`P0 -> P3`)**: Classify every defect using [references/audit-domains-and-severity.md](./references/audit-domains-and-severity.md):
   - **P0 (Critical / Blocker)**: Auth/RBAC/RLS bypass, data/financial/tax corruption, runtime crashes in core flows, broken CI/deployment outages. **Release gate: MUST BE 0.**
   - **P1 (High)**: Unhandled HTTP 500s (NRE/ArgumentException), missing SoD, broken workflows/stub views, missing PostgreSQL setup UX, stale governance docs.
   - **P2 (Medium)**: Validation/FK/audit-log gaps, unbounded headers/keys, parser/memory-leak/retry edge cases.
   - **P3 (Low)**: Dead code, N+1/O(N) lookups, minor cosmetic/consistency/doc drift.
4. **Preserve Append-Only Audit Integrity**: Never disable `AuditRedactor`, never allow `UPDATE`/`DELETE` on `platform.audit_logs`, `inventory.stock_ledger_entries`, or `finance.journal_entries`/`journal_lines`, and never expose secrets or connection strings in `/api/v1/system/diagnostics` or audit snapshots.

---

## 3. Mandatory 6-Step Audit Procedure

1. **Record Exact Baseline**:
   - Capture `git rev-parse --short HEAD`, branch name, dirty state, and runtime constraints (e.g., offline NuGet vs online CI, Docker PG16 availability).
2. **Run the Repeatable Audit Script**:
   - Execute [scripts/run-nerp-audit.sh](./scripts/run-nerp-audit.sh) to collect objective static, structural, workflow, and test-suite telemetry.
3. **Inspect All 8 Audit Domains Directly in Code**:
   - Follow [references/audit-domains-and-severity.md](./references/audit-domains-and-severity.md) across:
     1. Backend API, Middleware & 12 Domain Services
     2. PostgreSQL 16 Schema, RLS, EF Core/Npgsql & Migrations
     3. Desktop WPF Client (`NERP.Desktop.Core` + `NERP.Desktop.Wpf`)
     4. Cross-Boundary DTO & Serialization Contracts (API ↔ Desktop / Android)
     5. Mobile Android Kotlin SFA (`mobile/nerp-sfa-android/`)
     6. Windows Installer, Docker, Caddy, `NERP.Worker` & Operational Scripts
     7. CI/CD Workflows & Verification Test Suite (`NERP.Foundation.Checks`)
     8. Governance (`docs/audit/`, `.agents/skills/`, `.agents/rules/`)
4. **Apply Anti-False-Confidence Audit**:
   - Cross-check every green test against [references/anti-false-confidence-checklist.md](./references/anti-false-confidence-checklist.md). Flag any test that bypasses real UI wiring, skips real PostgreSQL, or ignores persisted field values.
5. **Update Living Audit Registers**:
   - Track defect lifecycle (`OPEN` / `IN_PROGRESS` / `VERIFIED_FIXED`) in [references/master-bug-register-p0-to-p3.md](./references/master-bug-register-p0-to-p3.md).
   - Format formal repository audit reports using [templates/audit-report-template.md](./templates/audit-report-template.md) inside `docs/audit/`.
6. **Verify In-App Audit & Self-Diagnostics**:
   - Confirm `GET /api/v1/platform/audit-logs` (filtered, tenant-isolated, RBAC `platform:audit:read`, PII-redacted), `GET /api/v1/system/diagnostics` (secret-free live checks), Desktop `AuditDiagnosticsView.xaml`, and `NERP.Foundation.Checks` (`AUD-001..003`) all pass.

---

## 4. Bundled References, Templates & Scripts
- [references/audit-domains-and-severity.md](./references/audit-domains-and-severity.md) — 8-domain audit scope, severity rubric (`P0`–`P3`), and release gates.
- [references/anti-false-confidence-checklist.md](./references/anti-false-confidence-checklist.md) — 10 forbidden fake-green test/audit anti-patterns.
- [references/master-bug-register-p0-to-p3.md](./references/master-bug-register-p0-to-p3.md) — Living baseline register of verified NERP V3 bugs (`HEAD 30059e8` onward) mapped to Remediation Waves `0..5`.
- [templates/audit-report-template.md](./templates/audit-report-template.md) — Standard Markdown template for `docs/audit/` reports.
- [scripts/run-nerp-audit.sh](./scripts/run-nerp-audit.sh) — Repeatable read-only CLI audit runner.
