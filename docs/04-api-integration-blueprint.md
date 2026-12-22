# 04 — API & Integration Blueprint

## API conventions
- REST resource naming and consistent version strategy.
- OpenAPI generated and reviewed as a release artifact.
- DTOs are separate from persistence entities.
- Validate at API boundary and again enforce domain invariants.
- Standard error contract (Problem Details or documented equivalent).
- Pagination required for unbounded collections.
- Sort/filter fields use allowlists.
- Use UTC timestamps and ISO currency codes.
- Include correlation ID in response/logging.

## Command examples (conceptual)
- POST `/api/v1/sales-orders`
- POST `/api/v1/sales-orders/{id}/confirm`
- POST `/api/v1/shipments`
- POST `/api/v1/sales-invoices/{id}/post`
- POST `/api/v1/stock-transfers`
- GET `/api/v1/inventory/balances`
- POST `/api/v1/ar-receipts`
- POST `/api/v1/gl/journals/{id}/post`

Commands must validate state transitions, tenant scope, permissions, idempotency, and concurrency. Do not expose a generic endpoint that lets clients set `status=posted`.

## Integration patterns
- Outbound: transactional outbox.
- Inbound: authenticated webhook/import → inbox/deduplication → validation → application command.
- External connectors: adapter per provider, contract tests, secrets externalized.
- Retry only transient failures; route permanent failures to dead-letter/operator queue.
- Preserve original payload securely with retention/redaction policy.
- Track source system, external ID, received time, processing attempts, and outcome.

## Import/export
- Validate file type, size, encoding, schema, and formulas.
- Preview and validate before committing.
- Provide row-level error report.
- Make imports idempotent and resumable.
- Audit export jobs and enforce field-level permissions.
