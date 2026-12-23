# ADR-012 / ADR-013: SFA Approved Offline Commands, Edge Topology, Grace Period & Non-LWW Conflict Queue

- **Date**: 2026-12-22
- **Status**: Accepted (Owner approved Phase 9 design)
- **Owner**: Product Owner

## Locked Decisions
1. **Bounded Module**: `NERP.Modules.SfaSync` (PostgreSQL schema `sfa`, fail-closed RLS) strictly decoupled from all other domain modules.
2. **Approved Offline Commands (`ADR-012`)**:
   - **Permitted offline**: `SalesVisitCheckIn`, `OutletRegistration` (New Outlet Opening / pending verification), `DraftSalesOrder`, `FieldCollectionReceipt` (pending verification), `ProofOfDelivery`.
   - **Explicitly forbidden offline**: GL journal posting, final stock ledger mutation, credit override, period close/reopen (`RejectedPolicy` / `SFA_COMMAND_FORBIDDEN_OFFLINE`).
3. **Edge Topology & Inbox Deduplication (`ADR-013`)**:
   - Queue-only client with encrypted read-only local cache.
   - Server Inbox deduplicates strictly by `(tenant_id, device_id, client_event_id)` and orders incoming batches by `local_sequence` ascending to handle reordered network retries safely.
4. **Non-LWW Conflict Queue**:
   - Last-Write-Wins is strictly prohibited for orders, payments, stock, and GL.
   - Version mismatches or offline exposure limit breaches route the event to `ConflictReview` with a `SyncConflictTicket` resolved explicitly by an operator (`sfa:conflict:resolve` + mandatory audit reason).
5. **Grace Period & Revocation**:
   - Configurable `MaxOfflineGraceHours` (default 24h) and `MaxOfflineOrderExposure` per tenant.
   - Events older than the grace window are rejected (`SFA_GRACE_PERIOD_EXCEEDED`); revoked devices are blocked immediately at JWT auth middleware (`401 IAM_SESSION_REVOKED`).
