# NERP Enterprise V3 — Monitoring, Alerting & Support Model

- **Version**: 3.0.0-rc.1 (Phase 11)

## 1. Golden Signals & Alert Thresholds

| Metric | Warning Threshold | Critical (Page) Threshold | Runbook |
|---|---|---|---|
| API HTTP 5xx Rate | > 0.5% for 5m | > 2.0% for 5m | Runbook 1 |
| API p95 Latency | > 200 ms for 10m | > 250 ms for 5m (ADR-016) | Runbook 1 |
| API p99 Latency | > 400 ms for 10m | > 500 ms for 5m (ADR-016) | Runbook 1 |
| PostgreSQL Connection Saturation | > 75% pool | > 90% pool for 3m | Runbook 1 |
| Outbox Unprocessed Lag | > 500 msgs or > 2m | > 2,000 msgs or > 10m | Runbook 2 |
| Webhook DLQ Growth | > 10 new DLQ/hr | > 50 new DLQ/hr | Runbook 2 |
| SFA Open Conflict Backlog | > 25 tickets | > 100 tickets | Runbook 3 |
| WAL Archive / Backup Failure | 1 missed interval | > 15 min without WAL (ADR-014) | Runbook 4 |
| Cross-Tenant 403 Spoof Spike | > 5 events / 5m | > 20 events / 5m (Security Alert) | Security Lead |

## 2. Telemetry Contract
- **Structured JSON Logs**: Always include `timestamp`, `level`, `service`, `correlationId`, `tenantId`, `userId`, `deviceId`, `durationMs`, and `statusCode`. Sensitive fields are redacted via `AuditRedactor`.
- **Health Probes**:
  - `GET /live`: Liveness probe (process alive).
  - `GET /ready`: Readiness probe (configuration & DB connectivity).
  - `GET /health`: Aggregated diagnostic status.

## 3. Support & Escalation Model
- **L1 (Helpdesk / Branch Ops)**: User onboarding, password reset, SFA conflict queue triage, printer/barcode scanner issues. Target response: 15 min (P1), 1 hr (P2).
- **L2 (Application Support / DBA)**: Outbox/DLQ replay, period reopen coordination, subledger reconciliation investigation, performance tuning. Target response: 15 min (P1), 2 hr (P2).
- **L3 (Core Engineering / Security Lead)**: Code defects, security incidents, schema forward-fix, DR failover execution. Target response: 15 min (P1 / Security).
