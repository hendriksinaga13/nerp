# NERP Enterprise V3 — Operational Runbooks & DR Drill

- **Version**: 3.0.0-rc.1 (Phase 11)
- **SLOs**: RPO ≤ 15 min, RTO ≤ 1 hour (ADR-014); p95 ≤ 250ms, p99 ≤ 500ms (ADR-016).

---

## Runbook 1: Incident Triage (API 5xx / Latency Spike)
1. Check `/live`, `/ready`, and `/health` probes on `NERP.Api`.
2. Correlate failing requests via `X-Correlation-Id` in structured JSON logs.
3. Inspect PostgreSQL active connections, lock waits (`pg_stat_activity`), and slow queries (`pg_stat_statements`).
4. If caused by a recent deployment, execute **Runbook 6 (Release Rollback)** immediately.

## Runbook 2: Failed Posting & Outbox / Webhook DLQ Recovery
1. Query stuck `OutboxMessage` records where `processed_at_utc IS NULL` and `attempt_count >= 5`.
2. Inspect `last_error` and `correlation_id`; fix downstream transient failure or invalid master-data mapping.
3. For Integration Hub `DeadLettered` webhook deliveries:
   - Verify target endpoint health and HMAC secret alignment.
   - Replay via `POST /api/v1/integrations/webhooks/deliveries/{deliveryId}/replay` (requires `integrations:manage`).
4. Never delete failed financial outbox records; resolve or issue compensating reversal entries.

## Runbook 3: Stuck SFA Offline Sync & Lost/Compromised Device
1. Check device health via `GET /api/v1/sfa/health/{deviceId}`.
2. For open conflict tickets (`GET /api/v1/sfa/conflicts?onlyOpen=true`), review with Branch Supervisor and resolve via `POST /api/v1/sfa/conflicts/{ticketId}/resolve` (`AcceptServer` / `AcceptClientOverride` / `Reject`).
3. If a field device is lost or stolen:
   - Immediately revoke device via `POST /api/v1/auth/devices/{deviceId}/revoke` (`iam:device:revoke`).
   - Confirm immediate `401` rejection on subsequent API/sync calls.
   - Wipe local device cache on next check-in and issue a new device registration.

## Runbook 4: PostgreSQL PITR Backup & Restore DR Drill (RPO ≤ 15m, RTO ≤ 1h)
1. Provision an isolated DR target PostgreSQL 16 instance.
2. Restore latest base backup + replay WAL segments up to target timestamp (`recovery_target_time`).
3. Verify RLS enforcement: confirm queries without `app.current_tenant_id` return 0 rows.
4. Run financial & inventory integrity checks:
   - Trial Balance (`TotalDebit == TotalCredit`)
   - Balance Sheet (`Assets == Liabilities + Equity`)
   - AR/AP Subledger-to-GL Reconciliation (`Variance == 0`)
   - Inventory Ledger-to-Balance Reconciliation (`Variance == 0`)
5. Record start time, end time, actual RTO, and actual RPO in the quarterly DR Drill Log.

## Runbook 5: Secret & Certificate Rotation
1. **TLS Certificates**: Automated renewal via ACME/cert-manager 30 days prior to expiry; alert at 14 days.
2. **JWT Signing Secret**: Rotate using dual-key verification window (sign with new key, verify old + new for `AccessTokenLifetime` = 15 min, then retire old key).
3. **Database Credentials**: Rotate via secret manager using zero-downtime dual-role PostgreSQL accounts.

## Runbook 6: Controlled Release Rollback
1. **Application Rollback**: Re-deploy previous immutable container/binary tag and verify `/ready` returns `200 OK`.
2. **Database Schema Policy**: All migrations follow **expand → migrate → contract**. Destructive column drops are deferred to a subsequent release so application rollback never breaks active schema contracts. Do NOT run destructive `DROP` rollbacks on production data; use forward-fix migrations instead.
