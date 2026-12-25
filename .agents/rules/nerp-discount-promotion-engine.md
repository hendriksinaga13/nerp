# NERP Enterprise V3 — Discount & Promotion Engine Workspace Rule (`ADR-032`)

All changes touching `src/NERP.Modules.Promotion/`, `db/postgres/migrations/promotion/`, `src/NERP.Persistence.Postgres/**/Promotion*`, `src/NERP.Api/Endpoints/PromotionEngineEndpoints.cs`, or Desktop WPF Promotion Simulator MUST obey:

1. **Strict Module Decoupling**: `NERP.Modules.Promotion.csproj` may ONLY reference `NERP.Domain.Shared`. Never couple directly to MasterData, Pricing, Sales, Inventory, Finance, EF Core, or ASP.NET Core; use read-only ports (`IPromotionMasterDataPort`, `IPromotionPricingPort`).
2. **Zero Cross-Domain Writes**: Promotion Engine NEVER writes stock ledger, Sales posted documents, tax ledger, or GL journals. Bonus goods are returned as structured bonus-line instructions.
3. **Immutable Published Versions & SoD**: Published promotion versions are immutable (`409 PROMOTION_IMMUTABLE`) with 64-char SHA-256 `content_hash`. Self-approval MUST fail with `403 PROMO_SOD_VIOLATION`.
4. **Deterministic Conflict & Pro-Rata Allocation**: Exclusive by default unless `is_stackable = true`; equal-priority conflicts MUST return `409 PROMOTION_CONFLICT`. Cart discounts MUST allocate deterministically to eligible lines only (`sum == total`).
5. **Concurrency-Safe Idempotent Quota**: Quota/budget reservations (`reserve`, `consume`, `release`, `reverse`) MUST be idempotent per `(tenant_id, idempotency_key)` and concurrency-safe. Simulation NEVER consumes quota.
6. **Signed Offline SFA Safety (No Last-Write-Wins)**: Offline rule packages MUST be signed with HMAC-SHA256 (zero signing keys in DB/payload). `ONLINE_ONLY` rules MUST be rejected (`409 PROMOTION_RULE_UNSUPPORTED`). Expired or drifted offline evaluations MUST route to approval/manual-review (`PROMOTION_PACKAGE_EXPIRED` / `PROMOTION_REVALIDATION_REQUIRED`).
7. **PostgreSQL 16 Universal FORCE RLS & Decimal-Only**: All 14 `promotion.*` tables MUST enforce `ENABLE + FORCE ROW LEVEL SECURITY` on `app.current_tenant_id`, use `NUMERIC(18,4)`/`NUMERIC(18,6)` (zero `float`/`double`), and preserve backward compatibility of legacy `/api/v1/promotions`.
