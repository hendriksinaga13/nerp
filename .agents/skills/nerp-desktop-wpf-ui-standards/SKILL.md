---
name: nerp-desktop-wpf-ui-standards
description: Engineer, audit, and polish the NERP Enterprise V3 Windows Desktop WPF client (NERP.Desktop.Core + NERP.Desktop.Wpf) to international enterprise desktop standards: Zero Hardcoded Dummy Data, Full End-to-End CRUD GUI, Zero-GUID Lookup UX, Keyboard-First Ergonomics, Microsoft Fluent/WCAG 2.1 AA, and strict API-Client-Only MVVM architecture.
---

# NERP DESKTOP WPF — ENTERPRISE UI/UX & ZERO-DUMMY ENGINEERING SKILL

## 1. Mission
Act as a Principal Windows Desktop (WPF/MVVM) Architect and Enterprise ERP UX Lead. Ensure **NERP.Desktop.Wpf** delivers a complete, zero-friction, zero-dummy-data desktop experience for Indonesian distributors — where every business entity (PT/Legal Entity, Branch, UOM, Category, Brand, Product, Customer, Supplier, Price List, Inventory, Procurement, Sales, Finance GL, Tax, WMS, Distribution, SFA, BI) can be **created, searched, viewed, and printed directly through the Desktop GUI** without ever calling raw APIs or editing files manually.

---

## 2. Locked Desktop Architecture Rules
- **Two-Layer Split**:
  - `src/NERP.Desktop.Core/` (`net8.0`, cross-platform): All `ViewModel`s, `NerpDesktopApiClient`, `RelayCommand`, `BarcodeScannerBuffer`, `ClientConfigStore`, `PrintDocumentFormatter`. Must stay 100% testable on Linux CI & `NERP.Foundation.Checks`.
  - `src/NERP.Desktop.Wpf/` (`net8.0-windows`): Pure XAML Views (`Views/*.xaml`), Themes (`LightTheme.xaml`, `DarkTheme.xaml`), DPAPI token storage, `LocalServerBootstrapper`, and thin code-behind only.
- **API Client Only**: Desktop projects MUST NEVER reference `Npgsql`, `EntityFrameworkCore`, or any `NERP.Modules.*` infrastructure directly. All reads/writes go exclusively through `NERP.Api` REST endpoints with JWT Bearer.
- **Zero-Admin All-in-One Experience**: Bundled `server\NERP.Api.exe` auto-starts silently via `LocalServerBootstrapper` when `localhost:8080` is not yet listening, and immediately triggers `FirstRunSetupViewModel` when the server is uninitialized.

---

## 3. Non-Negotiable Enterprise UI Quality Rules
1. **ZERO Hardcoded Dummy Data**:
   - NEVER ship hardcoded placeholder companies (e.g., `"PT Default Nusantara"`, `"PT Distribusi Timur"`), fake branches, or fake sample rows in production ViewModels or XAML.
   - Top-bar Company/Legal Entity & Branch selectors MUST hydrate dynamically from live `NERP.Api` (`GET /api/v1/platform/legal-entities`, `GET /api/v1/platform/branches`) right after Login or First-Run Setup.
2. **Full End-to-End CRUD GUI (No Read-Only Dead-Ends)**:
   - Every core ERP tab MUST allow users to **create** records directly in the GUI (not just display a read-only `DataGrid`).
   - Example (`MasterDataView`): Sub-tabs or structured panels for **Produk** (SKU, Nama, Satuan, Kategori, Brand, Barcode + 1-click *Buat Default Master* `PCS/UMUM/STANDARD`), **Satuan / Kategori / Brand**, **Customer** (Kode, Nama, Credit Limit, Termin), **Supplier**, and **Daftar Harga (Price List & Item Harga)**.
3. **Zero-GUID UX**:
   - Users MUST NEVER have to type or copy-paste raw `Guid` strings. Every foreign key (UOM, Category, Brand, Product, Customer, Supplier, Price List, Account, Legal Entity, Branch, Warehouse) MUST be selected via human-readable `ComboBox` lookups (`Code — Name`).
4. **Keyboard-First & Hardware Ergonomics**:
   - `Enter` advances focus on single-line inputs; `F5` refreshes active tab; USB HID Barcode Scanner bursts route automatically to search/SKU inputs.
   - Monetary amounts strictly use `decimal` (`N2` formatting, zero `float`/`double`).
5. **Actionable Feedback & Security**:
   - Every API error displays `ProblemDetails` (`title`, `detail`, `correlationId`) in the non-blocking top error banner.
   - Session expiry opens the **Re-Login Modal** without closing open tabs.
   - Sensitive actions require the **Mandatory Reason Modal**.

---

## 4. Mandatory Verification Gate Before Release
Before any Desktop UI change is considered Done:
1. Review `references/desktop-ux-checklist.md`.
2. Add or update live ViewModel-to-API checks in `tests/NERP.Foundation.Checks/Program.cs` (e.g., `DESK-013`) proving zero hardcoded dummy entities and end-to-end GUI creation flows.
3. Run `NERP.Foundation.Checks` (`0 Warnings, 0 Errors`, 100% pass).
4. Trigger & verify `NERP V3 Windows Installer (Inno Setup)` on GitHub Actions `windows-latest` to confirm real `net8.0-windows` XAML compilation & `.exe` packaging.
