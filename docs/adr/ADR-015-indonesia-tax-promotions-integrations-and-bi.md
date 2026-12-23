# ADR-015: Indonesia Tax & Compliance, Promotions Engine, Integration Hub, and BI Governance

- **Status**: Accepted
- **Date**: 2026-12-23
- **Owner**: Product Owner & Architecture Lead
- **Phase**: Phase 10 — BI, Indonesia Tax/Compliance, Promotions & Integration Hub

## Context
Enterprise distributors in Indonesia require:
1. Configurable, effective-dated Indonesian tax compliance (PPN 11% / PPN 12% with DPP Nilai Lain `11/12`, optional PPh 22/23 withholding, and Faktur Pajak / Coretax CSV & XML export) without hardcoding tax rates in application logic.
2. Deterministic promotions evaluation (percentage, fixed amount, Buy-X-Get-Y) that prevents accidental margin erosion from uncontrolled discount stacking or budget overruns.
3. Reliable external integrations (e-commerce, banks, logistics) using signed webhooks, retry/DLQ, and idempotent inbound connectors.
4. Governed executive BI reporting with explicit data lineage, tenant/branch scoping, and RBAC enforcement.

## Decisions

### 1. Indonesia Tax & Compliance (`compliance_promo` schema)
- **Effective-dated tax rules**: Tax rates are stored as effective-dated rules (`EffectiveFromUtc`, `EffectiveToUtc`) per tenant/legal entity, supporting:
  - `PpnStandard` (e.g., 11% on full DPP)
  - `PpnDppNilaiLain` (e.g., 12% on DPP Nilai Lain = `11/12` of TaxBase, per PMK 131/2024 pattern)
  - `Pph22` / `Pph23` optional withholding taxes
- **Decimal-only arithmetic**: All tax bases, DPP Nilai Lain, PPN, and PPh calculations use `decimal` with `MidpointRounding.AwayFromZero` to the nearest Rupiah (or configured scale).
- **Faktur Pajak & Coretax Export**: Issued `TaxInvoice` records store NSFP (Nomor Seri Faktur Pajak), seller/buyer NPWP, DPP, DPP Nilai Lain, PPN, PPh, and support deterministic export to **Coretax CSV** and **Coretax XML**.

### 2. Promotions Engine (`compliance_promo` schema)
- **Non-stackable by default** (`IsStackable = false`): When multiple active promotions match, the engine selects the highest-priority promotion (and breaks ties by highest discount amount to the buyer, unless explicitly marked stackable).
- **Supported types**: `Percentage`, `FixedAmount`, and `BuyXGetY` (free quantity valued at unit price).
- **Guardrails**: Effective date window (`EffectiveFromUtc`..`EffectiveToUtc`), minimum order amount, and hard **BudgetCap** enforcement (`BudgetUsed + discount <= BudgetCap`, otherwise skipped or rejected with `409`).

### 3. Integration Hub (`integrations_bi` schema)
- **Outbound Webhooks**:
  - Signed with **HMAC-SHA256** (`X-Nerp-Signature: sha256=<hex>` over `<timestamp>.<payload>`).
  - Delivery failures schedule **exponential backoff** retries (`2^attempt * baseSeconds`).
  - Exhausting `MaxRetries` transitions the delivery to **DeadLettered** (`DLQ`), where operators with `integrations:manage` can inspect and **Replay** the message.
- **Inbound Connectors**:
  - Strictly **idempotent** by `(TenantId, SourceSystem, ExternalEventId)` with a PostgreSQL `UNIQUE` constraint. Duplicate webhook deliveries return the original ingestion record without re-executing downstream side effects.

### 4. BI & Governed Analytics (`integrations_bi` schema)
- **Governed KPI Snapshots**: Executive snapshots cover Sales Revenue, COGS & Gross Margin %, Stock Aging (`0-30`, `31-60`, `61-90`, `>90` days), and AR/AP Aging (`Current`, `1-30`, `31-60`, `>60` days).
- **Data Lineage & Access Control**:
  - Every report includes `ReportLineage` (`ReportCode`, `TenantId`, `BranchId`, `GeneratedByUserId`, `GeneratedAtUtc`, `SourceModules`, `RowCount`, `SchemaVersion`, `ContentSha256`).
  - Access requires `bi:report:read` and respects tenant + branch scope; cross-tenant queries are impossible.

## Consequences
- Two strictly decoupled modules are introduced: `NERP.Modules.ComplianceAndPromotions` and `NERP.Modules.IntegrationsAndBi`. Neither references any other domain module, `NERP.Api`, or `NERP.Worker`.
- PostgreSQL schemas `compliance_promo` and `integrations_bi` enforce fail-closed RLS (`current_setting('app.current_tenant_id', true)`).
