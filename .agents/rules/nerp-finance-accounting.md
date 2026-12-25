# Workspace Rule — NERP Finance & Accounting (`NERP.Modules.Finance`)

1. **Strict Module Isolation**: `NERP.Modules.Finance` MUST NOT reference any other domain module (`Sales`, `Procurement`, `Inventory`, `Hr`, `Warehouse`, `Distribution`, `ComplianceAndPromotions`, `SfaSync`, `IntegrationsAndBi`), `NERP.Api`, `NERP.Worker`, or EF Core/Npgsql. Cross-module GL posting MUST use ports/adapters in `NERP.Api`.
2. **Decimal-Only Accounting**: NEVER use `float` or `double` in `NERP.Modules.Finance` or Finance DTOs. Use `decimal` (`NUMERIC(18,4)` for money, `NUMERIC(18,8)` for FX rates).
3. **Append-Only GL Immutability**: NEVER weaken, drop, or bypass `trg_finance_journal_entries_immutable`, `trg_finance_journal_lines_immutable`, or `REVOKE UPDATE, DELETE` on `finance.journal_entries` / `finance.journal_lines`. All corrections MUST use balanced reversal journals.
4. **Universal Fail-Closed RLS & Composite Tenant FKs**: Every `finance.*` table (all 20 tables) MUST enforce `ENABLE` + `FORCE ROW LEVEL SECURITY` with `app.current_tenant_id` and composite `(tenant_id, id)` foreign keys.
5. **Segregation of Duties (SoD) & Period Lock**: Petty Cash approval, Budget approval, and Year-End Period Closing MUST reject self-approval (`403 FIN_SOD_VIOLATION`). Posting to `CLOSED`/`LOCKED` periods MUST fail with `409`.
6. **Direct Relational Parity & Desktop WPF Safety**: All 20 `finance.*` tables MUST be persisted directly via EF Core 8 (`PostgresFinanceRepository.cs`, 0 JSONB blob storage). `FinanceGlView.xaml` MUST remain 100% API-client-only, Zero-GUID, and 100% `{DynamicResource}`.
