# ADR-014 / ADR-016 / ADR-022: Production Operations — RPO/RTO, Workload Sizing & Data Retention

- **Status**: Accepted
- **Date**: 2026-12-23
- **Owner**: Product Owner & Platform Operations Lead
- **Phase**: Phase 11 — Production Readiness

## ADR-014: Disaster Recovery (RPO / RTO)
- **Recovery Point Objective (RPO)**: **≤ 15 minutes**
  - Mechanism: PostgreSQL 16 continuous WAL archiving (`archive_mode = on`, `archive_timeout = 300s`) to encrypted object storage + Point-In-Time Recovery (PITR) via `pgBackRest` or `WAL-G`.
- **Recovery Time Objective (RTO)**: **≤ 1 hour**
  - Mechanism: Daily base backups + streaming warm standby in a separate availability zone, with automated failover verification and quarterly restore drills.
- **Verification**: Restore drills must be executed in an isolated staging environment and logged with exact restore duration and row-count/GL-balance reconciliation proof.

## ADR-016: Workload Sizing & Latency SLO
- **Target Workload Profile**: Enterprise Multi-Branch Distributor
  - **Concurrent Users**: Up to `500` active concurrent users (WPF Desktop + SFA Mobile Sync + API integrations).
  - **Transaction Volume**: Up to `100,000` business transactions/day (Sales Orders, DOs, GRNs, Stock Ledger postings, GL Journals).
- **API Latency SLOs**:
  - **p95 Latency**: `≤ 250 ms` for standard transactional & query endpoints.
  - **p99 Latency**: `≤ 500 ms` under peak concurrency.
  - **Availability**: `99.9%` monthly uptime for core API & PostgreSQL primary.
- **Database Sizing Baseline**: Dedicated PostgreSQL 16 primary + read replica for heavy BI reporting, PgBouncer transaction pooling, strict `PagedRequest` cap (`MaxPageSize = 200`), and composite `(tenant_id, ...)` indexes on all transactional tables.

## ADR-022: Data Retention & Privacy Policy
- **Financial, Tax, Inventory Ledger & Audit Records**: **10 years** retention (aligned with Indonesia UU KUP / statutory tax & accounting audit requirements). Append-only tables (`audit_logs`, `stock_ledger_entries`, `gl_journals`, `tax_invoices`) are never hard-deleted during the retention window; older partitions move to encrypted cold archive storage.
- **Operational Telemetry & Application Logs**: **1 year** hot/warm retention with PII/secret redaction enforced at ingestion (`AuditRedactor`).
- **PII Anonymization**: After statutory retention expires (or upon lawful erasure request where no statutory hold applies), personal identifiers (email, phone, NPWP, address) are deterministically anonymized while preserving aggregate financial/ledger integrity.
