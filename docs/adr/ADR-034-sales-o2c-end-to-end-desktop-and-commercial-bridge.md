# ADR-034: Sales (O2C) End-to-End Desktop Workspace & MasterData-to-Pricing V3 Commercial Bridge

- **Status**: Accepted (Locked — Wave O2C-0)
- **Date**: 2026-12-25
- **Scope**: `NERP.Modules.Sales`, `NERP.Api`, `NERP.Persistence.Postgres`, `NERP.Desktop.Core`, `NERP.Desktop.Wpf`
- **Related ADRs**: `ADR-031` (Pricing Engine V3), `ADR-032` (Discount & Promotion Engine V3), `ADR-033` (Sales Pricing Integration V3)

## Context
During live production verification of **NERP Enterprise V3.3.0** against **Supabase PostgreSQL 16**, an end-to-end audit of `Sales (O2C)` revealed two structural gaps:
1. **MasterData Legacy Price List vs. Pricing Engine V3 Disconnection (`SALES_PRICE_NOT_FOUND`)**:
   - Users creating price lists in `Master Data -> Daftar Harga` (`masterdata.price_lists` + `masterdata.price_list_items`) can create legacy Sales Orders, but clicking **Evaluasi Harga+Promo+PPN V3** in `Sales (O2C)` or **Simulasi Harga V3** in `Master Data` returns `404 SALES_PRICE_NOT_FOUND` because `PricingEngineService` strictly evaluates published `pricing.price_list_versions` (`ADR-031`, `ADR-033`).
2. **Incomplete Desktop WPF O2C Surface (~20% of Backend Capability Exposed)**:
   - While `NERP.Api` and PostgreSQL 16 already provide 25 Sales O2C & Commercial V3 endpoints, `SalesO2cView.xaml` only exposes single-item Sales Order creation and a text-only invoice preview — lacking Quotation management, Multi-Item SO Cart, Delivery Order (Surat Jalan), true Sales Invoice (AR/GL posting), Commercial Override (SoD), Sales Return Lineage, Sales Policy, and a dedicated `Pricing & Promo V3` management workspace.

## Decision
1. **Preserve Strict Pricing Governance (Zero Silent Fallback)**:
   - `PricingEngineService` and `SalesPricingPortAdapter` MUST NOT silently fall back to unapproved legacy `masterdata.price_list_items` during commercial evaluation. `SALES_PRICE_NOT_FOUND` remains the canonical error when no published Pricing V3 price list covers a product/context (`ADR-031`, `ADR-033`).
   - Instead, provide an explicit, audited **1-Click "Sinkron & Publish ke Pricing V3"** bridge from Master Data and a full **Pricing & Promo V3 (`Alt+P`)** Desktop WPF workspace so users publish governed `pricing.price_list_versions` cleanly.
2. **Complete Read API Parity for Sales O2C**:
   - Expose tenant-scoped, RLS-enforced `GET` endpoints in `SalesEndpoints.cs` for `quotations`, `deliveries`, `invoices`, and `returns` (`PermissionCodes.SalesRead`), backed by both InMemory and `PostgresSalesRepository`.
3. **Standardize 6-Sub-Tab Desktop WPF `Sales (O2C)` (`Alt+4`) & 4-Sub-Tab `Pricing & Promo V3` (`Alt+P`)**:
   - Upgrade `SalesO2cView.xaml` into a 6-sub-tab enterprise workspace: **Quotation**, **Multi-Item Sales Order (+ V3 Evaluation & Approval/Cancel)**, **Delivery Order (Surat Jalan)**, **Sales Invoice (AR/GL Posting & Windows Print)**, **Return & Commercial Override (Maker-Checker SoD)**, and **Sales Policy**.
   - Add sidebar module **`Pricing & Promo V3 (Alt+P)`** with 4 sub-tabs: **Price List V3**, **Campaign Promo V3**, **Budget/Quota & SoD Approval**, and **Price + Promo Simulator**.
   - Enforce 100% `{DynamicResource}` theme safety, Zero-GUID user inputs, decimal-only money math, and non-admin `403` safety.

## Consequences
- Users never hit dead-end `SALES_PRICE_NOT_FOUND` errors once they run 1-Click Publish or manage price lists in `Alt+P`.
- All 7 stages of Order-to-Cash operate end-to-end in Desktop WPF with real PostgreSQL 16 / Supabase persistence, real inventory deduction (DO), real AR/GL posting (Invoice), and Maker-Checker SoD governance (Override & Promo Approval).
