# NERP Enterprise V3 — Security Review & Threat Model (STRIDE)

- **Version**: 3.0.0-rc.1 (Phase 11)
- **Last Reviewed**: 2026-12-23
- **Scope**: `NERP.Api`, `NERP.Worker`, `NERP.Desktop.Wpf`, PostgreSQL 16 RLS, SFA Offline Sync, Integration Hub.

## 1. Security Architecture Controls
1. **Multi-Tenant Isolation (Defense in Depth)**:
   - Every tenant-owned PostgreSQL table across all 11 module migrations enforces `ENABLE ROW LEVEL SECURITY` and `FORCE ROW LEVEL SECURITY` using fail-closed `NULLIF(current_setting('app.current_tenant_id', true), '')::uuid`.
   - `JwtTenantAuthMiddleware` derives `TenantId` strictly from the signed JWT `tid` claim and rejects spoofed `X-Tenant-Id` headers with `403 Forbidden` (verified by `SEC-002`).
2. **Authentication & Session Security**:
   - Passwords hashed with PBKDF2-SHA512 (`210,000` iterations, per-user random salt, constant-time comparison).
   - Access tokens use HS256 JWT with mandatory `NERP_JWT_SECRET` enforcement in Production (startup fails fast if missing).
   - Refresh tokens rotate on every use; replay of a consumed refresh token immediately revokes the entire token family (verified by `SEC-004`).
   - Remote device revocation immediately invalidates API access and offline sync (`401`, verified by `SEC-005`, `SYNC-003`).
   - WPF Desktop stores tokens encrypted at rest via Windows DPAPI (`ProtectedData`, `DataProtectionScope.CurrentUser`).
3. **Authorization & Separation of Duties (SoD)**:
   - Deny-by-default hierarchical RBAC (`Tenant → LegalEntity → Branch → Warehouse`, verified by `SEC-003`).
   - High-risk permissions (`inventory:negative:override`, `sales:credit:override`, `finance:period:reopen`) are excluded from `TenantAdminDefaults` and require explicit opt-in + audit reason.
   - Procurement self-approval is blocked (`403`, verified by `PROC-001`).
4. **Audit & Secret Hygiene**:
   - `platform.audit_logs`, `inventory.stock_ledger_entries`, and `finance.gl_journals` enforce append-only immutability via PostgreSQL triggers.
   - `AuditRedactor` recursively masks passwords, tokens, API keys, secrets, and NPWP/PII before persistence (`SEC-001`).
5. **External Integrations**:
   - Outbound webhooks sign `<timestamp>.<payload>` with HMAC-SHA256 and constant-time verification (`INT-001`).
   - Inbound connectors enforce idempotency on `(tenant_id, source_system, external_event_id)`.

## 2. STRIDE Threat Model Matrix

| Threat Category | Attack Vector | Mitigation in NERP V3 | Verification |
|---|---|---|---|
| **Spoofing** | Forged JWT or spoofed `X-Tenant-Id` header | HS256 signature + `iss`/`aud`/`exp` validation + `X-Tenant-Id` mismatch `403` | `SEC-002`, `SEC-004` |
| **Tampering** | Altering posted GL journals, stock ledger, or audit logs | PostgreSQL `BEFORE UPDATE OR DELETE` append-only triggers; reversal-only corrections | `SQL-001`, `SQL-003`, `SQL-006`, `FIN-001`, `INV-004` |
| **Repudiation** | Denying sensitive overrides (negative stock, credit override, period reopen) | Mandatory reason string + immutable `audit_logs` with `UserId`, `DeviceId`, `CorrelationId` | `INV-003`, `SALES-002`, `FIN-001` |
| **Information Disclosure** | Cross-tenant read or secret/PII leakage in logs | Fail-closed PostgreSQL `FORCE RLS` + `AuditRedactor` + static secret scan | `SEC-001`, `SEC-002`, `SEC-006`, `BI-001` |
| **Denial of Service** | Unbounded pagination, concurrent stock race, webhook storm | `PagedRequest.MaxPageSize = 200`, atomic reservation locks, webhook exponential backoff + DLQ | `DOM-002`, `INV-002`, `INT-001`, `PERF-001` |
| **Elevation of Privilege** | Branch scope bypass, self-approval, forbidden offline commands | `ScopedAuthorizationEvaluator`, SoD checks, SFA offline command allowlist | `SEC-003`, `PROC-001`, `SYNC-001` |

## 3. Pre-Production Security Checklist (Target Environment)
- [ ] Store `NERP_JWT_SECRET`, DB credentials, and webhook signing keys in an external secret manager (Azure Key Vault / AWS Secrets Manager / HashiCorp Vault).
- [ ] Enforce TLS 1.3 on all external ingress and PostgreSQL connections (`SSL Mode=VerifyFull`).
- [ ] Enable automated `dotnet list package --vulnerable` and SBOM generation in CI once NuGet online restore runs.
- [ ] Run external penetration test against Staging before general availability.
