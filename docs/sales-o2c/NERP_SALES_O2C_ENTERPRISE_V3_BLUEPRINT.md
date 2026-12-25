# NERP Enterprise V3 — Sales (O2C) End-to-End Enterprise Blueprint (`NERP-O2C-V3`)

- **Document ID**: `NERP-O2C-BRS-001`
- **Architecture Decision**: `ADR-034` (extends `ADR-031`, `ADR-032`, `ADR-033`)
- **Target Release**: `v3.4.0`
- **Database**: PostgreSQL 16 (`sales.*`, `pricing.*`, `promotion.*`, `finance.*`, `inventory.*`) with `FORCE ROW LEVEL SECURITY`

---

## 1. End-to-End Order-to-Cash (O2C) 7-Stage Lifecycle

```mermaid
flowchart LR
    MD["Master Data\nDaftar Harga"] -->|"1-Klik Publish V3"| PP["Pricing & Promo V3\n(Alt+P)"]
    Q["1. Quotation\n(Penawaran)"] -->|"Convert"| SO["2. Sales Order (SO)\nMulti-Item Cart +\nEvaluasi V3"]
    PP --> SO
    SO -->|"Discount / Credit Hold"| APR["3. Governance Approval\nApprove Diskon / Release Hold\n/ Override Harga (SoD)"]
    APR --> DO["4. Delivery Order (DO)\nSurat Jalan & Potong Stok"]
    SO -->|"Confirmed"| DO
    DO --> INV["5. Sales Invoice\nFaktur Asli + Posting AR/GL\n+ Cetak A4/Half-A4"]
    INV --> RET["6. Sales Return\nRetur Barang & Snapshot Reversal"]
    INV --> FIN["7. AR Collection\n(Finance & GL Alt+5)"]
```

---

## 2. Locked Operational Decisions (`O2C-OD-001` .. `O2C-OD-016`)

| ID | Domain | Locked Decision |
| :--- | :--- | :--- |
| `O2C-OD-001` | Pricing Bridge | No silent fallback to `masterdata.price_list_items` during V3 evaluation; expose explicit **1-Click Sinkron & Publish ke Pricing V3** creating `PUBLISHED` `pricing.price_list_versions` + branch assignment. |
| `O2C-OD-002` | Multi-Item Cart | `SalesO2cTabViewModel` MUST maintain an editable `CartLines` collection (Product lookup, UOM, Qty, UnitPrice preview, LineTotal) before submitting SO or V3 Cart Evaluation. |
| `O2C-OD-003` | Quotation Flow | Desktop WPF MUST support creating multi-item Quotations (`POST /api/v1/sales/quotations`), listing them (`GET /api/v1/sales/quotations`), and converting them into Sales Orders (`POST /quotations/{id}/convert`). |
| `O2C-OD-004` | SO Governance | Desktop WPF MUST expose `Approve Discount` (`POST /orders/{id}/approve-discount`), `Release Credit Hold` (`POST /orders/{id}/release-credit-hold` with mandatory reason modal), and `Cancel SO` (`POST /orders/{id}/cancel` with mandatory reason modal). |
| `O2C-OD-005` | Delivery Order | Desktop WPF MUST expose `Post Delivery Order` (`POST /orders/{id}/deliveries` with idempotency key) and list posted DOs (`GET /api/v1/sales/deliveries`), deducting warehouse stock atomically. |
| `O2C-OD-006` | Real Sales Invoice | Desktop WPF MUST distinguish **Draft Text Preview** from **Post Real Sales Invoice** (`POST /api/v1/sales/invoices` with idempotency key) and list posted invoices (`GET /api/v1/sales/invoices`) that generate real AR & GL entries. |
| `O2C-OD-007` | Printing | Both Sales Invoices and Delivery Orders MUST support A4 & Half-A4 preview plus direct Windows print trigger (`PrintDialog` / fixed-width print output) without third-party proprietary reporting dependencies. |
| `O2C-OD-008` | Override SoD | Commercial price overrides MUST be requested against an immutable `sales_commercial_snapshots` record and approved/rejected by a different user (`403 SALES_SOD_VIOLATION` on self-approval). |
| `O2C-OD-009` | Sales Return | Desktop WPF MUST support both operational returns (`POST /api/v1/sales/returns`, `GET /api/v1/sales/returns`) and commercial snapshot return links (`POST /api/v1/sales/commercial-returns`) with proportional discount/tax reversal and `409` over-return guard. |
| `O2C-OD-010` | Sales Policy | Desktop WPF MUST allow authorized managers (`sales.discount.approve`) to view and update `MaxDiscountPercent`, `DefaultTaxRatePercent`, and `CurrencyCode` per Legal Entity (`GET/PUT /api/v1/sales/policy`). |
| `O2C-OD-011` | Pricing & Promo Menu | Add dedicated sidebar workspace **`Pricing & Promo V3 (Alt+P)`** with 4 sub-tabs: **Price List V3**, **Campaign Promo V3**, **Budget/Kuota & SoD**, and **Simulator Harga+Promo V3**. |
| `O2C-OD-012` | Read API Parity | `SalesEndpoints.cs` MUST expose tenant-isolated `GET /quotations`, `GET /deliveries`, `GET /invoices`, and `GET /returns` backed by both `InMemorySalesRepository` and `PostgresSalesRepository` (RLS). |
| `O2C-OD-013` | Zero-GUID WPF | All Desktop WPF O2C and Pricing/Promo forms MUST use human-readable `ComboBox` lookups (`Code — Name`), never raw GUID textboxes. |
| `O2C-OD-014` | Theme & RBAC Safety | 100% `{DynamicResource}` brushes (zero hardcoded hex colors); non-admin users encountering `403` MUST see graceful status text without crashing. |
| `O2C-OD-015` | Decimal-Only Money | Every subtotal, discount, tax base, PPN, and net payable across API, Desktop Core, and WPF MUST use `decimal` with `MidpointRounding.AwayFromZero`. |
| `O2C-OD-016` | Runtime Metadata | `/api/v1/system/info` MUST accurately report version `3.4.0` and all 15 NERP Enterprise V3 modules (including `HR`, `Pricing`, `Promotion`). |

---

## 3. Desktop WPF Layout Blueprint

### A. `Sales (O2C)` (`Alt+4`) — 6 Sub-Tabs
1. **Penawaran (Quotation)**: Header lookup + Multi-item cart + `Buat Quotation` + Grid Quotations + `Convert ke Sales Order`.
2. **Sales Order (SO)**: Header lookup + Multi-item cart (`+ Tambah Item`, `Hapus Baris`) + `Evaluasi Harga+Promo+PPN V3` (rincian Gross/Promo/DPP/PPN/Net) + `Buat Sales Order (Ctrl+S)` + Grid SO + `Approve Diskon`, `Release Credit Hold`, `Batalkan SO`.
3. **Surat Jalan (Delivery Order)**: Pilih SO `Confirmed` → `Post Surat Jalan (Potong Stok)` + Grid DO + Preview/Cetak Surat Jalan.
4. **Faktur Penjualan (Invoice & AR)**: Pilih SO/DO → `Terbitkan Faktur Penjualan (Post AR/GL)` + Grid Faktur + Preview & Cetak A4/Half-A4.
5. **Retur & Override Harga (SoD)**: Ajukan/Review Override Harga (`sales_commercial_overrides`) + Buat Retur Penjualan (`sales_returns` & `sales_return_commercial_links`) + Grid Retur.
6. **Kebijakan Penjualan (Policy)**: Form `MaxDiscountPercent`, `DefaultTaxRatePercent`, `CurrencyCode` per Perusahaan + `Simpan Policy`.

### B. `Pricing & Promo V3` (`Alt+P`) — 4 Sub-Tabs
1. **Price List V3**: Buat Price List V3, tambah baris harga produk, assign ke Perusahaan/Cabang/Customer, dan **Publish Version**.
2. **Campaign Promo V3**: Buat Campaign Diskon (% / Nominal / Buy-X-Get-Y), tambah Rule & Benefit, Submit & Approve (SoD).
3. **Budget & Kuota**: Atur anggaran/kuota per campaign dan monitor pemakaian.
4. **Simulator V3**: Uji harga deterministik + promo bertingkat + PPN langsung dari lookup Produk, Customer, dan Qty.
