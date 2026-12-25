# Workspace Rule — Sales (O2C) End-to-End Enterprise & Commercial Bridge (`ADR-034`)

When modifying `NERP.Modules.Sales`, `SalesEndpoints.cs`, `SalesO2cView.xaml`, `SalesO2cTabViewModel`, `PricingPromoView.xaml`, or MasterData price-list sync:

1. **Strict Pricing V3 Governance**: Never add a silent fallback from `PricingEngineService` or `SalesPricingPortAdapter` to `masterdata.price_list_items`. Use explicit 1-Click Publish to `pricing.price_list_versions` (`PUBLISHED`) or the `Pricing & Promo V3 (Alt+P)` workspace.
2. **Multi-Item O2C & Real Document Posting**: `Sales (O2C)` MUST support multi-line carts, Delivery Order stock deduction (`POST /orders/{id}/deliveries`), real Sales Invoice AR/GL posting (`POST /invoices`), Sales Returns (`POST /returns` & `POST /commercial-returns`), and Maker-Checker SoD Overrides (`403 SALES_SOD_VIOLATION` on self-approval).
3. **RLS & Read API Parity**: All Sales `GET` list endpoints (`quotations`, `orders`, `deliveries`, `invoices`, `returns`) MUST work identically on InMemory and PostgreSQL 16 (`FORCE ROW LEVEL SECURITY`).
4. **Desktop WPF Standards**: Zero GUID inputs, 100% `{DynamicResource}` brushes, `decimal` money only, and non-admin `403` safe.
5. **Canonical References**: `docs/adr/ADR-034-sales-o2c-end-to-end-desktop-and-commercial-bridge.md` and `docs/sales-o2c/NERP_SALES_O2C_ENTERPRISE_V3_BLUEPRINT.md`.
