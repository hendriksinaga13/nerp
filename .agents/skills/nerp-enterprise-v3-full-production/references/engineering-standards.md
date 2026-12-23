# Engineering Standards

## Naming
- C#: PascalCase types/methods/properties; camelCase locals/parameters; async methods end in `Async`.
- Database: snake_case; explicit names for constraints and indexes.
- API: resource-oriented nouns, plural collections, consistent versioning.
- Avoid abbreviations except well-known domain terms.

## Code quality
- Nullable reference types enabled.
- Treat warnings as errors where practical after baseline cleanup.
- Use analyzers and formatter consistently.
- Keep methods cohesive and avoid hidden side effects.
- Avoid generic repository abstractions that obscure EF Core capabilities.
- Use explicit transaction boundaries for multi-write business operations.
- Use cancellation tokens for I/O paths.
- Do not swallow exceptions; translate at application/API boundary and preserve diagnostic context.

## Persistence
- Configure decimal precision explicitly.
- Configure FK, unique, check constraints and indexes explicitly.
- Avoid lazy loading for API query paths.
- Use projections for read models; avoid loading entire aggregates for lists.
- Use concurrency tokens for mutable records.
- Review generated migration SQL before applying.
- Seed only stable reference data; never seed production-like business transactions.

## API
- Validate all inputs server-side.
- Never trust client-provided price, tax, discount, tenant, role, or posting status without authoritative validation.
- Return stable error codes.
- Paginate large lists and cap page sizes.
- Use allowlists for sorting and filtering.
- Keep commands separate from queries where this clarifies invariants.

## Security
- No secrets in source or logs.
- No raw SQL string concatenation.
- Explicit authorization at endpoint and use-case levels.
- Verify tenant and branch scope on every resource access.
- Redact sensitive values in logs and audit records.

## Git and change management
- Small commits with descriptive messages.
- Never rewrite shared history without approval.
- No generated binaries, local DB dumps, or secrets in Git.
- Every migration and behavior change has a reviewable diff.
