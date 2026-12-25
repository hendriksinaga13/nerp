---
name: nerp-sales-o2c-enterprise-standards
description: Standards for NERP Enterprise V3 Sales (O2C) End-to-End Desktop WPF Workspace, Read API Parity, and MasterData-to-Pricing V3 Commercial Bridge (ADR-034 / NERP-O2C-BRS-001).
---

# NERP Enterprise V3 — Sales (O2C) End-to-End Standards (`ADR-034`)

Activate this skill whenever building, modifying, or auditing:
- `NERP.Modules.Sales` (`SalesService`, `SalesEndpoints`, `PostgresSalesRepository`, `SalesCommercialOrchestrationService`)
- Desktop WPF `SalesO2cView.xaml`, `SalesO2cTabViewModel`, `PricingPromoView.xaml`, `PricingPromoTabViewModel`, or `MasterDataView.xaml` price-list sync.

## Non-Negotiable Invariants
1. **Zero Silent Legacy Pricing Fallback (`O2C-OD-001`)**:
   - `PricingEngineService` and `SalesPricingPortAdapter` MUST ONLY evaluate published `pricing.price_list_versions`. Never bypass Pricing V3 governance by silently querying `masterdata.price_list_items`.
   - Bridge legacy MasterData price lists explicitly via **1-Click Sinkron & Publish ke Pricing V3** or the dedicated **`Pricing & Promo V3 (Alt+P)`** workspace.
2. **Full 7-Stage O2C Parity (`O2C-OD-002..010`)**:
   - Desktop WPF `Sales (O2C)` MUST expose all 6 operational tabs: **Quotation**, **Multi-Item Sales Order (+ V3 Evaluation & Approval/Cancel)**, **Delivery Order (Surat Jalan)**, **Real Sales Invoice (AR/GL Posting & Print)**, **Return & Commercial Override (Maker-Checker SoD)**, and **Sales Policy**.
   - Never treat text-only SO print preview as a posted Sales Invoice; posting an invoice MUST call `POST /api/v1/sales/invoices` with an idempotency key.
3. **Read API & PostgreSQL 16 RLS Parity (`O2C-OD-012`)**:
   - `GET /api/v1/sales/quotations`, `GET /api/v1/sales/deliveries`, `GET /api/v1/sales/invoices`, and `GET /api/v1/sales/returns` MUST be implemented in both `InMemorySalesRepository` and `PostgresSalesRepository` with tenant isolation (`FORCE ROW LEVEL SECURITY`).
4. **Desktop WPF Quality (`O2C-OD-013..015`)**:
   - Zero GUID textboxes (human-readable lookups only), 100% `{DynamicResource}` theme brushes (zero hardcoded hex colors), `decimal` money math only, and graceful non-admin `403` handling.
5. **Mandatory Verification**:
   - Every change MUST pass `bash .agents/skills/nerp-enterprise-v3-application-audit/scripts/run-nerp-audit.sh` (`PASS=13 | WARN=0 | FAIL=0`) and live PostgreSQL 16 `PG-001`.
