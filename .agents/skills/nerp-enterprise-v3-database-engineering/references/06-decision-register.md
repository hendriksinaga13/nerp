# NERP Enterprise V3 — Database Decision Register (Synced with Repo ADRs)

Status labels:
- **LOCKED**: project owner has explicitly selected & implemented in repository.
- **BASELINE**: recommended engineering standard; may be refined through ADR.
- **OPEN**: requires owner/business/accounting/security approval.
- **PROVISIONAL**: technical proposal, not yet frozen.

| ID | Decision | Status | Current position |
|---|---|---|---|
| ADR-DB-001 | Application architecture | LOCKED | Modular monolith (`NERP.sln`, 12 bounded domain modules) |
| ADR-DB-002 | Desktop | LOCKED | C# WPF (`NERP.Desktop.Core` + `NERP.Desktop.Wpf`, API client only) |
| ADR-DB-003 | Backend | LOCKED | ASP.NET Core 8 (`NERP.Api` + `NERP.Worker`) |
| ADR-DB-004 | Database | LOCKED | PostgreSQL 16 (100% vendor-neutral portable SQL: Supabase, RDS, Neon, VPS, Docker, Windows) |
| ADR-DB-005 | ORM/provider | LOCKED | EF Core 8 + Npgsql (`NERP.Persistence.Postgres`, `IEntityTypeConfiguration<T>`) |
| ADR-DB-006 | Deployment | LOCKED | Hybrid (All-in-One Windows, LAN, Cloud VPS Caddy HTTPS, Mobile SFA Android Kotlin) |
| ADR-DB-007 | Target distributor types | LOCKED | All |
| ADR-DB-008 | Scale | LOCKED | Enterprise |
| ADR-DB-009 | Initial tenant topology | LOCKED | Shared database + 12 domain schemas, `tenant_id` + fail-closed `FORCE ROW LEVEL SECURITY` (`docs/adr/ADR-009`) |
| ADR-DB-010 | Costing method | LOCKED | Both FIFO (`fifo_cost_layers`) and Moving Weighted Average supported (`docs/adr/ADR-010`) |
| ADR-DB-011 | Negative stock | LOCKED | Prohibited by default (`409`); controlled override requires permission + mandatory audit reason (`docs/adr/ADR-010`) |
| ADR-DB-012 | Offline authority/scope | LOCKED | 5-command allowlist (`SALES_VISIT_CHECKIN`, `OUTLET_REGISTRATION` NOO, `DRAFT_SALES_ORDER`, `FIELD_COLLECTION_RECEIPT`, `PROOF_OF_DELIVERY`); Non-LWW conflict queue (`docs/adr/ADR-012`) |
| ADR-DB-013 | Edge topology | LOCKED | Central PostgreSQL 16 is system of record; SFA Android Kotlin (`mobile/nerp-sfa-android/`) uses Room SQLite outbox + WorkManager sync (`docs/adr/ADR-012`) |
| ADR-DB-014 | RPO/RTO | LOCKED | Documented by tier & verified via live `pg_dump`/`pg_restore` DR drill (`docs/adr/ADR-014-016-022`) |
| ADR-DB-015 | Tax and legal retention | LOCKED | Indonesia effective-dated PPN 11% & PPN 12% DPP Nilai Lain (`11/12`), PPh 23, anti-duplicate NSFP, Coretax CSV/XML (`docs/adr/ADR-015`) |
| ADR-DB-016 | Subdistributor classification | LOCKED | Subdistributor is classified as an external **Customer / Partner** (not an internal Branch) |
| ADR-DB-017 | Decimal precision/rounding | LOCKED | Money `numeric(18,2)`, unit cost/price `numeric(18,4)`, quantity `numeric(18,6)` / `(18,4)` (IDR & existing migrations); zero `float`/`double` |
| ADR-DB-018 | UUID generation | BASELINE | UUID primary key (`Guid.NewGuid()` / UUIDv7 compatible) |
| ADR-DB-019 | Serial tracking | LOCKED | Supported per product (`None`, `Lot`, `Serial`, `LotAndExpiry`) |
| ADR-DB-020 | Product compliance extensions | OPEN | Determine whether pharma/hazardous categories need extra regulated columns |
| ADR-DB-021 | Document numbering gap policy | LOCKED | Atomic PostgreSQL counter (`INSERT ... ON CONFLICT DO UPDATE ... RETURNING` / `FOR UPDATE`); gaps on rollback permitted for concurrency; never `MAX+1` |
| ADR-DB-022 | Currency and FX | BASELINE | ISO 3-char currency (`IDR` default); multi-currency PO supported (`docs/adr/ADR-019`) |
| ADR-DB-023 | RLS strategy | LOCKED | Fail-closed `ENABLE` + `FORCE ROW LEVEL SECURITY` with `TenantRlsConnectionInterceptor` (`set_config('app.current_tenant_id', ...)`), verified live on PostgreSQL 16 with `nerp_app` (`NOSUPERUSER NOBYPASSRLS`) + Composite Tenant FKs `(tenant_id, id)` |
| ADR-DB-024 | Data retention/deletion | BASELINE | Append-only triggers on `audit_logs`, `stock_ledger_entries`, `journal_entries`, `journal_lines`; legal retention per `docs/adr/ADR-014-016-022` |

## ADR template

For every material decision record:
- ID and title
- status
- context/problem
- options considered
- decision
- consequences/trade-offs
- owner and approval date
- migration/rollout impact
- tests and review date

AI must not convert OPEN or PROVISIONAL decisions to LOCKED without explicit approval.
