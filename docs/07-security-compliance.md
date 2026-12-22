# 07 — Security & Compliance Blueprint

## Identity
- Central identity provider or approved ASP.NET Core identity design.
- MFA for privileged roles.
- Secure refresh-token lifecycle, revocation, rotation, and device/session inventory.
- Service identities separated from human accounts.

## Authorization
- RBAC plus scoped permissions.
- Scope dimensions may include tenant, legal entity, branch, warehouse, territory, and assigned customer.
- Deny by default.
- Check authorization on every server-side use case/resource.
- Separate approve and execute roles for high-risk transactions where feasible.
- Prevent self-approval where policy requires separation of duties.

## Data protection
- TLS for all network communication.
- Encryption at rest for database, backups, and edge storage.
- Secret manager/environment injection.
- Key rotation and recovery procedure.
- PII classification, masking, retention, export, and access logging.
- No sensitive data in logs or crash reports.

## Threat model
Evaluate:
- Cross-tenant IDOR and query leaks.
- Privilege escalation and role manipulation.
- Replay/duplicate offline sync.
- Lost/stolen device and cached data extraction.
- Malicious import files and spreadsheet formulas.
- Webhook spoofing and SSRF.
- SQL injection and unsafe dynamic filtering.
- Backup theft and insider access.
- Supply-chain dependency vulnerabilities.

## Audit
Audit sensitive master changes, permissions, pricing, credit overrides, posting/reversal, stock adjustment, cash handling, period close, exports, and admin actions. Protect audit integrity and restrict access.

## Compliance gate
Legal, privacy, tax, employment, and industry-specific obligations must be reviewed for target jurisdictions. This blueprint is not legal advice or a compliance certification.
