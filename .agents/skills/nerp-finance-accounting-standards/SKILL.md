---
name: nerp-finance-accounting-standards
description: Permanent enterprise standards for NERP Enterprise V3 Finance & Accounting module (PSAK/IFRS, 20-table PostgreSQL 16 finance.* schema, Mermaid ERD, Append-Only Immutable GL, Multi-Currency FX Revaluation, Treasury/Bank Reconciliation, Fixed Assets Depreciation, Budgeting & Year-End Closing).
---

# NERP Enterprise V3 — Finance & Accounting Enterprise Standards (PSAK / IFRS)

## Purpose
This skill governs all design, database engineering, domain logic, REST API, and Desktop WPF work for **`NERP.Modules.Finance`** (`finance.*` PostgreSQL 16 schema) in **NERP Enterprise V3**. It extends `ADR-025` (Core GL, Fiscal Periods & AR/AP Subledger) via **`ADR-028`** into a full **20-Table Enterprise Finance & Accounting Engine** aligned with **PSAK (Indonesia)** and **IFRS**.

## Authoritative Reference Files
- [`references/finance-20-table-schema-and-erd.md`](references/finance-20-table-schema-and-erd.md) — Complete 20-table specification (`finance.*`), column types, composite `(tenant_id, id)` FKs, constraints, indexes, and Mermaid `erDiagram`.
- [`references/psak-ifrs-accounting-invariants.md`](references/psak-ifrs-accounting-invariants.md) — Mandatory accounting equations, PSAK 1/2/10/16 rules, double-entry balance enforcement, SoD gates, FX revaluation, depreciation formulas, and period-closing invariants.
- [`docs/architecture/FINANCE_ACCOUNTING_ERD.md`](../../../docs/architecture/FINANCE_ACCOUNTING_ERD.md) — Public repository ERD & cross-module Auto-GL integration blueprint.
- [`docs/adr/ADR-028-finance-accounting-20-table-psak-ifrs-architecture.md`](../../../docs/adr/ADR-028-finance-accounting-20-table-psak-ifrs-architecture.md) — Architecture Decision Record & Wave FIN-1..3 delivery roadmap.

## Non-Negotiable Architecture & Accounting Invariants
1. **Strict Module Isolation**: `NERP.Modules.Finance` MUST NOT reference any other domain module (`Sales`, `Procurement`, `Inventory`, `Hr`, etc.), `NERP.Api`, `NERP.Worker`, or EF Core / Npgsql. All cross-module GL posting flows through explicit ports/adapters in `NERP.Api`.
2. **Decimal-Only Money & High-Precision FX**:
   - All monetary amounts use C# `decimal` and PostgreSQL `NUMERIC(18,4)` (`MidpointRounding.AwayFromZero`).
   - All FX exchange rates use C# `decimal` and PostgreSQL `NUMERIC(18,8)` with `CHECK (rate > 0)`.
   - Zero `float` or `double` anywhere in `NERP.Modules.Finance`.
3. **Append-Only Immutable General Ledger**:
   - `finance.journal_entries` and `finance.journal_lines` are strictly **append-only** — enforced by both PostgreSQL `BEFORE UPDATE OR DELETE` triggers AND `REVOKE UPDATE, DELETE ... FROM nerp_app`.
   - Every journal entry MUST balance to zero (`SUM(debit_amount) == SUM(credit_amount)` and `> 0`) and each line MUST be strictly one-sided (`(debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)`).
   - Corrections are ONLY allowed via balanced **Reversal Journals** (`reverses_journal_id`), blocking double-reversal and reverse-of-reversal (`409 Conflict`).
4. **Universal Multi-Tenant Isolation**:
   - Every one of the **20 `finance.*` tables** MUST enforce `ENABLE ROW LEVEL SECURITY` + `FORCE ROW LEVEL SECURITY` keyed on `NULLIF(current_setting('app.current_tenant_id', true), '')::uuid`.
   - Every foreign key between `finance.*` tables MUST use composite tenant-scoped keys `(tenant_id, id)` to prevent cross-tenant linking at the DB engine level.
5. **Fiscal Period Lock & Segregation of Duties (SoD)**:
   - No journal may be posted into a `CLOSED` or `LOCKED` fiscal period (`409 Conflict`). Once `LOCKED`, a period can NEVER be reopened.
   - Petty Cash approval, Budget approval, and Year-End Period Closing MUST enforce SoD (`approver != requester`, returning `403 FIN_SOD_VIOLATION`).
6. **Direct Relational Parity & Desktop WPF Standards**:
   - `PostgresFinanceRepository` MUST persist all 20 tables directly via EF Core 8 `IEntityTypeConfiguration<T>` (0 JSONB blob fallback).
   - Desktop WPF `FinanceGlView.xaml` MUST remain 100% API-client-only, **Zero-GUID** (human-readable ComboBox lookups), and **100% `{DynamicResource}`** (0 hardcoded hex colors).

## Wave Delivery Roadmap
- **Wave FIN-0 (Locked — Current)**: Skill MD, References, Workspace Rule, `FINANCE_ACCOUNTING_ERD.md`, `ADR-028`, `FIN-000` & `run-nerp-audit.sh` gate.
- **Wave FIN-1**: Multi-Currency (`exchange_rates`), FX Revaluation (`fx_revaluation_runs`, PSAK 10), AR/AP Aging (`subledger_documents.due_date`), and Cash Flow Statement (PSAK 2).
- **Wave FIN-2**: Treasury — Bank Reconciliation (`bank_statements`, `bank_statement_lines`), Inter-Account `cash_transfers`, and `petty_cash_vouchers` (SoD + Auto-GL).
- **Wave FIN-3**: Fixed Assets & Automated Monthly Depreciation (`asset_categories`, `fixed_assets`, `asset_depreciation_schedules`, PSAK 16), Budgeting (`budgets`, `budget_lines`), Period/Year-End Closing (`period_closing_checklists` + Retained Earnings Auto-GL + SHA-256), and Desktop WPF `FinanceGlView.xaml` upgrade.
