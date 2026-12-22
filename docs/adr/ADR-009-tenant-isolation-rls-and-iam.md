# ADR-009: Multi-Tenant Isolation (Shared Schema + PostgreSQL RLS), Modular Boundaries & Built-In IAM

- **Date**: 2026-12-22
- **Status**: Accepted (Approved via `/grill-me` design interview)
- **Owner**: Product Owner
- **Supersedes / Refines**: `ADR-009` (Proposed → Accepted), `ADR-017` (Shared schema default with optional dedicated DB tier)

## Context
NERP Enterprise V3 must serve multiple distributor tenants securely on a modular-monolith hybrid platform while enforcing strict tenant isolation, scoped RBAC, device revocation, and tamper-evident audit trails.

## Locked Decisions
1. **Tenant Isolation Model**: Shared PostgreSQL database/schema with mandatory `tenant_id` on all tenant-owned tables + **PostgreSQL Row-Level Security (RLS)** (`ENABLE` + `FORCE ROW LEVEL SECURITY`), with architectural readiness for dedicated DB per enterprise tier.
2. **Database Enforcement**: Application connects via a non-superuser role; every transaction sets `SET LOCAL app.current_tenant_id = '<uuid>'` (fail-closed: missing or empty setting returns 0 rows). Schema migrations use a separate privileged migrator role.
3. **API Tenant Resolution**: Post-authentication `tenant_id` is read exclusively from verified JWT claims (`tid`). `tenantCode` is used only at pre-auth login. Any request sending an `X-Tenant-Id` header that disagrees with JWT `tid` is rejected with `403 Forbidden`.
4. **Module Boundaries**:
   - `NERP.Modules.Platform` (PostgreSQL schema `platform`): `tenants`, `legal_entities`, `branches`, `warehouses`, `tenant_settings`, `feature_flags`, `audit_logs`.
   - `NERP.Modules.Identity` (PostgreSQL schema `iam`): `users`, `roles`, `role_permissions`, `user_role_assignments`, `devices`, `refresh_tokens`.
   - Neither module may reference the other's internal persistence or `NERP.Api`.
5. **Organization Hierarchy**: `Tenant -> LegalEntity (PT/CV) -> Branch -> Warehouse`.
6. **Authentication & Sessions**: Built-in IAM with salted strong password hashing (PBKDF2-SHA512 210k iterations / pluggable Argon2id), HS256 JWT access tokens, **rotating refresh tokens with reuse detection** (replaying a rotated token revokes the entire token family), `device_id` registration, remote device revocation, and step-up/approval policy for sensitive actions. OIDC/SSO extensible.
7. **Authorization**: Deny-by-default RBAC (`module:resource:action`) combined with hierarchical scopes (`Tenant`, `LegalEntity`, `Branch`, `Warehouse`).
8. **Audit Trail**: Append-only `platform.audit_logs` (PostgreSQL trigger blocks `UPDATE`/`DELETE`) recording `tenant_id`, `actor_user_id`, `device_id`, `correlation_id`, `action`, `entity_type`, `entity_id`, `before_json`, `after_json`, `reason`, `ip_address`, `occurred_at_utc`, with automatic secret/PII redaction.
9. **Bootstrap**: Idempotent provisioning without hardcoded passwords; initial admin must change password on first login; tenant creation restricted to `PlatformOperator`.
10. **Desktop WPF Security**: Stores refresh/access tokens encrypted via Windows DPAPI (`ProtectedData`, `DataProtectionScope.CurrentUser`), supports auto-refresh and Legal Entity/Branch switching.
