# Database Table Review Checklist

- [ ] Domain owner and business purpose identified.
- [ ] Authoritative fact vs projection/cache identified.
- [ ] Tenant scope and tenant-safe relationships defined.
- [ ] PK, FK, unique and check constraints defined.
- [ ] Lifecycle and allowed status transitions defined.
- [ ] Audit and sensitive data classification defined.
- [ ] Money/quantity precision justified.
- [ ] Timestamp/business date semantics defined.
- [ ] Delete behavior explicitly selected.
- [ ] Indexes tied to query patterns.
- [ ] Concurrency and idempotency considered.
- [ ] Migration/backfill/rollback plan written.
- [ ] EF Core mapping explicit.
- [ ] PostgreSQL integration tests written.
- [ ] Reconciliation/rebuild path defined for projections.
- [ ] Data retention and archival requirements considered.
