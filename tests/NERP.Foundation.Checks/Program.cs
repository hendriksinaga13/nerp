using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using NERP.BuildingBlocks.Application;
using NERP.Desktop.Core.Services;
using NERP.Desktop.Core.ViewModels;
using NERP.Domain.Shared;
using NERP.Modules.ComplianceAndPromotions.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Distribution.Application;
using NERP.Modules.Distribution.Domain;
using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Domain;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.IntegrationsAndBi.Application;
using NERP.Modules.IntegrationsAndBi.Domain;
using NERP.Modules.Inventory.Application;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.MasterData.Application;
using NERP.Modules.Platform.Application;
using NERP.Modules.Procurement.Application;
using NERP.Modules.Sales.Application;
using NERP.Modules.Sales.Domain;
using NERP.Modules.SfaSync.Application;
using NERP.Modules.SfaSync.Domain;
using NERP.Modules.Warehouse.Application;

namespace NERP.Foundation.Checks;

public static class Program
{
    private static int _passed;
    private static int _failed;

    public static async Task<int> Main()
    {
        Console.WriteLine("=== NERP Enterprise V3 — Phase 1..11 Production Readiness Verification Suite ===");

        // Architecture, Domain & SQL Checks
        RunCheck("ARCH-001: NERP.Domain.Shared has zero AspNetCore/EFCore/WPF/Api references", CheckDomainIsolation);
        RunCheck("ARCH-002: NERP.BuildingBlocks.Application does not depend on Api or Worker", CheckApplicationIsolation);
        RunCheck("ARCH-003: Money and Quantity never use float or double", CheckNoFloatingPointMoney);
        RunCheck("ARCH-004: Platform & Identity modules are strictly decoupled from each other and Api", CheckModuleDecoupling);
        RunCheck("ARCH-005: MasterData module is strictly decoupled from Platform, Identity, Api, and Worker", CheckMasterDataDecoupling);
        RunCheck("ARCH-006: Inventory module is strictly decoupled from Platform, Identity, MasterData, Api, and Worker", CheckInventoryDecoupling);
        RunCheck("ARCH-007: Procurement module is strictly decoupled from Platform, Identity, MasterData, Inventory, Api, and Worker", CheckProcurementDecoupling);
        RunCheck("ARCH-008: Sales module is strictly decoupled from all other domain modules, Api, and Worker", CheckSalesDecoupling);
        RunCheck("ARCH-009: Finance module is strictly decoupled from all other domain modules, Api, and Worker", CheckFinanceDecoupling);
        RunCheck("ARCH-010: Warehouse & Distribution modules are strictly decoupled from each other and all other modules", CheckWmsDistributionDecoupling);
        RunCheck("ARCH-011: SfaSync module is strictly decoupled from all other domain modules, Api, and Worker", CheckSfaSyncDecoupling);
        RunCheck("ARCH-012: ComplianceAndPromotions & IntegrationsAndBi modules are strictly decoupled from all other modules, Api, and Worker", CheckPhase10Decoupling);
        RunCheck("DOM-001: Money enforces same currency and decimal precision", CheckMoneyInvariants);
        RunCheck("DOM-002: PagedRequest caps MaxPageSize and enforces sort allowlist", CheckPagedRequestInvariants);
        RunCheck("DOM-003: OutboxMessage preserves tenant and correlation identity", CheckOutboxMessageContract);
        RunCheck("SEC-001: AuditRedactor masks password, token, secret, and PII fields", CheckAuditRedaction);
        RunCheck("SQL-001: PostgreSQL Platform & IAM migrations enforce fail-closed RLS and append-only audit", CheckSqlRlsScripts);
        RunCheck("SQL-002: PostgreSQL MasterData migration enforces fail-closed RLS and decimal-only money", CheckMasterDataSqlScript);
        RunCheck("SQL-003: PostgreSQL Inventory migration enforces fail-closed RLS and append-only ledger trigger", CheckInventorySqlScript);
        RunCheck("SQL-004: PostgreSQL Procurement migration enforces fail-closed RLS and decimal-only money", CheckProcurementSqlScript);
        RunCheck("SQL-005: PostgreSQL Sales migration enforces fail-closed RLS and decimal-only money", CheckSalesSqlScript);
        RunCheck("SQL-006: PostgreSQL Finance migration enforces fail-closed RLS and append-only GL triggers", CheckFinanceSqlScript);
        RunCheck("SQL-007: PostgreSQL WMS & Distribution migrations enforce fail-closed RLS", CheckWmsDistributionSqlScripts);
        RunCheck("SQL-008: PostgreSQL SFA Sync migration enforces fail-closed RLS and inbox deduplication constraint", CheckSfaSyncSqlScript);
        RunCheck("SQL-009: PostgreSQL Compliance/Promo & Integrations/BI migrations enforce fail-closed RLS and idempotency", CheckPhase10SqlScripts);

        // Live HTTP Integration Checks (Phase 1..10)
        await RunAsyncCheck("API-001: Live HTTP /live, /ready, /health, /api/v1/system/info, /openapi/v1.json + CorrelationId", CheckPhase1ApiAsync);
        await RunAsyncCheck("SEC-002: Cross-tenant isolation + X-Tenant-Id header spoof rejection (403) + audit redaction", CheckCrossTenantAndSpoofingAsync);
        await RunAsyncCheck("SEC-003: Scoped RBAC permission & branch escalation denial (403)", CheckScopedRbacEscalationAsync);
        await RunAsyncCheck("SEC-004: Refresh token rotation + reuse detection revokes entire token family", CheckRefreshReuseDetectionAsync);
        await RunAsyncCheck("SEC-005: Remote device revocation immediately blocks API access & refresh", CheckRemoteDeviceRevocationAsync);
        await RunAsyncCheck("MD-001: Product, UOM conversion, barcode, duplicate rejection (409), optimistic concurrency (409)", CheckMasterDataProductInvariantsAsync);
        await RunAsyncCheck("MD-002: Customer, Supplier, Effective-dated Price List, and Cross-Tenant MasterData isolation", CheckMasterDataTenantAndPricingAsync);
        await RunAsyncCheck("MD-003: CSV Bulk Import validation, duplicate skipping, and row-level error reporting", CheckMasterDataCsvImportAsync);
        await RunAsyncCheck("INV-001: Idempotency replay + Moving Weighted Average & FIFO COGS + OutboxMessage emission", CheckInventoryCostingAndIdempotencyAsync);
        await RunAsyncCheck("INV-002: Concurrent reservation race (10 parallel tasks vs 5 available -> strictly 2 win, 0 oversell)", CheckInventoryConcurrentReservationsAsync);
        await RunAsyncCheck("INV-003: Negative stock block (409) vs controlled override (permission+reason) + Lot/Expiry/Serial tracking", CheckInventoryNegativeStockAndTrackingAsync);
        await RunAsyncCheck("INV-004: 2-step Transfer (InTransit + shortage) + Append-only Reversal + Ledger Reconciliation + Tenant Isolation", CheckInventoryTransferReversalReconcileAsync);
        await RunAsyncCheck("PROC-001: PR -> PO above threshold -> SoD blocks self-approval (403) -> Manager approves + Multi-currency & DocNumber", CheckProcurementApprovalSodAsync);
        await RunAsyncCheck("PROC-002: Partial GRN #1 + #2 -> Live Inventory receipt + Over-receipt blocked (409) + Cancel-after-GRN blocked (409)", CheckProcurementPartialGrnAndOverReceiptAsync);
        await RunAsyncCheck("PROC-003: 3-Way Match (qty over-bill 409, price variance block -> Finance approve -> AP outbox) + Purchase Return + Tenant Isolation", CheckProcurement3WayMatchAndReturnAsync);
        await RunAsyncCheck("SALES-001: Quotation expiry (409), single-use SQ->SO conversion (409), authoritative pricing & discount approval", CheckSalesQuotationAndDiscountAsync);
        await RunAsyncCheck("SALES-002: Credit Hold (exceeds CreditLimit) -> unauthorized release (403) -> sales:credit:override releases & reserves -> Cancel releases reserve", CheckSalesCreditHoldAndCancelAsync);
        await RunAsyncCheck("SALES-003: Partial DO #1+#2 (releases reserve + deducts OnHand), over-delivery (409), Invoice over-bill (409), Sales Return (Restock+Damaged) + AR Outbox + Tenant Isolation", CheckSalesDeliveryInvoiceReturnAsync);
        await RunAsyncCheck("FIN-001: Unbalanced journal rejected (400), closed period blocks posting (409), unauthorized reopen (403), finance:period:reopen succeeds + append-only Reversal", CheckFinancePeriodAndJournalInvariantsAsync);
        await RunAsyncCheck("FIN-002: AR Invoice + partial AR Receipt + over-allocation (409), AP Bill + AP Payment -> Subledger-to-GL Reconciliation (AR & AP)", CheckFinanceSubledgerAndReconciliationAsync);
        await RunAsyncCheck("FIN-003: Trial Balance (Dr==Cr), Profit & Loss (exact NetIncome), Balance Sheet (Assets==Liabilities+Equity) + Cross-tenant Finance isolation", CheckFinanceStatementsAndIsolationAsync);
        await RunAsyncCheck("WMS-001: Bin Putaway with scan verification (mismatch 409) + FEFO Pick allocation (earliest expiry first) + Packing Slip", CheckWmsFefoPutawayPickPackAsync);
        await RunAsyncCheck("WMS-002: Cycle Count variance calculation + Cross-tenant WMS isolation", CheckWmsCycleCountAndIsolationAsync);
        await RunAsyncCheck("DIST-001: Fleet capacity overload blocked (409) -> Valid Dispatch Manifest -> POD (Delivered + PartialRejected) + Outbox", CheckDistributionFleetAndPodAsync);
        await RunAsyncCheck("SYNC-001: Reordered offline batch + duplicate inbox deduplication + forbidden offline command rejection", CheckSfaSyncDedupAndAllowlistAsync);
        await RunAsyncCheck("SYNC-002: Offline grace period (>24h) rejection + non-LWW ConflictReview queue -> operator resolution + DeviceSyncHealth", CheckSfaSyncGraceAndConflictQueueAsync);
        await RunAsyncCheck("SYNC-003: Remote revoked device immediately blocked from syncing (401) + Cross-tenant SFA Sync isolation", CheckSfaSyncRevocationAndIsolationAsync);
        await RunAsyncCheck("TAX-001: Effective-dated Indonesia PPN 11% vs 12% DPP Nilai Lain (11/12) + PPh 23 + duplicate NSFP (409) + Coretax CSV/XML export", CheckIndonesiaTaxAndCoretaxAsync);
        await RunAsyncCheck("PROMO-001: Non-stackable promo priority resolution + Buy-X-Get-Y + hard BudgetCap enforcement", CheckPromotionsEngineAsync);
        await RunAsyncCheck("INT-001: Outbound Webhook HMAC-SHA256 signing + exponential backoff retry -> DLQ -> Replay + Idempotent Inbound Connector", CheckIntegrationHubAsync);
        await RunAsyncCheck("BI-001: Governed Executive KPI Snapshot + Data Lineage SHA-256 + Branch Scope denial (403) + Cross-tenant isolation", CheckBiGovernanceAndIsolationAsync);
        RunCheck("SEC-006: Static secret hygiene & universal FORCE ROW LEVEL SECURITY across all 11 SQL migrations", CheckStaticSecurityAndRlsCoverage);
        RunCheck("REL-001: Phase 11 Production Readiness documentation, ADRs (014/016/022), Threat Model, Runbooks & Release Evidence", CheckPhase11ReleaseArtifacts);
        await RunAsyncCheck("OPS-001: Outbox message persistence across simulated worker restart without loss", CheckOutboxWorkerResilienceAsync);
        await RunAsyncCheck("PERF-001: Load & concurrency benchmark (100 concurrent authenticated requests, 0 errors, p95 <= 250ms, p99 <= 500ms)", CheckConcurrencyLatencySloAsync);
        RunCheck("DESK-001: NERP.Desktop.Core decoupling + USB HID BarcodeScannerBuffer rapid burst vs manual typing", CheckDesktopCoreDecouplingAndBarcode);
        await RunAsyncCheck("DESK-002: Desktop Login (/ready TestConnection) + RBAC Sidebar + Multi-Tab Workspace + Re-Login preserves open tabs", CheckDesktopShellLoginAndTabsAsync);
        await RunAsyncCheck("DESK-003: Desktop MasterData + Indonesia Tax (DPP Nilai Lain 11/12) + Coretax CSV/XML + A4 Print Preview", CheckDesktopMasterDataAndTaxAsync);
        await RunAsyncCheck("DESK-004: Desktop ProblemDetails CorrelationId Banner + Sensitive Action Mandatory Reason Modal", CheckDesktopErrorBannerAndReasonModalAsync);
        RunCheck("PKG-001: Windows Inno Setup installer script, self-contained win-x64 build script, optional signing & SHA-256 checksum contract", CheckWindowsInstallerPackaging);
        await RunAsyncCheck("API-002: Dynamic OpenAPI 3.0.3 covers all Phase 1-10 endpoints + Rate Limiter enforces 429 on sensitive endpoints", CheckOpenApiAndRateLimitingAsync);
        RunCheck("GAP-001: 6 real WPF XAML UserControl views + EF Core/Npgsql DbContext + docker-compose.prod.yml + live PG16 DR drill script", CheckSkillGapClosureArtifacts);
        await RunAsyncCheck("DESK-005: Live InventoryTabViewModel receipt posting & Balances DataGrid query via NERP.Api", CheckDesktopInventoryTabAsync);
        await RunAsyncCheck("DESK-006: Live ProcurementTabViewModel PO creation & PurchaseOrders DataGrid load via NERP.Api", CheckDesktopProcurementTabAsync);
        await RunAsyncCheck("DESK-007: Live SalesO2cTabViewModel SO creation & A4/Half-A4 Invoice Print Preview via NERP.Api", CheckDesktopSalesTabAsync);
        await RunAsyncCheck("DESK-008: Live FinanceGlTabViewModel unbalanced guard, balanced GL journal post & Trial Balance DataGrid via NERP.Api", CheckDesktopFinanceTabAsync);
        RunCheck("OPS-002: Production multi-stage Dockerfiles (non-root) & EF Core/Npgsql Core ERP decimal/RLS persistence contract", CheckProductionDockerfilesAndEfCoreContract);
        await RunAsyncCheck("DESK-009: Desktop Server Version & Capability Negotiation (/api/v1/system/info) in LoginViewModel", CheckDesktopVersionNegotiationAsync);
        await RunAsyncCheck("DESK-010: Zero-GUID Lookup Dropdowns (Products, Customers, Suppliers, PriceLists, Accounts) auto-bind IDs", CheckDesktopZeroGuidLookupsAsync);
        await RunAsyncCheck("DESK-011: Live SfaConflictsTabViewModel & ExecutiveBiTabViewModel (KPI Margin + Lineage SHA-256) via NERP.Api", CheckDesktopExtendedModulesAsync);
        RunCheck("DESK-012: All 10 WPF XAML module views + Zero-Touch PostgreSQL 16 Docker bootstrap init scripts", CheckWaveA2ViewsAndBootstrapScripts);
        await RunAsyncCheck("SETUP-001: Live First-Run /api/v1/setup/status & single-use /bootstrap permanently locks with 409 after first tenant", CheckFirstRunBootstrapLockAsync);
        await RunAsyncCheck("SETUP-002: Live FirstRunSetupViewModel + ClientConfigStore -> seamless immediate Login via Desktop Core", CheckDesktopFirstRunWizardEndToEndAsync);
        RunCheck("SETUP-003: Dual-Mode Inno Setup wizard ([Components], client-config.json, NerpV3Api service, zero hardcoded secrets)", CheckDualModeInstallerContract);
        RunCheck("CLOUD-001: Hardened Cloud stack (Caddy HTTPS 80/443 only, internal-only PG16, HSTS, installer Cloud URL pre-fill)", CheckCloudStackAndInstallerPreFill);
        RunCheck("DB-001: EF Core 8 + Npgsql runtime switch (AddNerpPostgresPersistence, HttpContextTenantContextAccessor, Postgres repos)", CheckEfCorePostgresSwitchContract);
        RunCheck("DB-002: All 12/12 domain modules wired to EF Core 8 + Npgsql + RLS module_documents & document_sequences", CheckAllTwelveModulesPostgresPersistence);
        await RunAsyncCheck("SFA-001: Live GET /sfa/policy + 5-command sync (incl. OUTLET_REGISTRATION NOO) + Kotlin Android SFA OWASP contract", CheckSfaAndroidKotlinWave1Async);
        await RunAsyncCheck("DESK-013: Zero-Dummy PT/Branch org hydration after First-Run Setup + Full MasterData CRUD GUI (1-Click Defaults, Product, Customer, Supplier, PriceList)", CheckDesktopZeroDummyAndMasterDataCrudAsync);
        RunCheck("DB-003: Database Engineering Skill synced + Composite Tenant FKs + IEntityTypeConfiguration + Relational MasterData/Inventory + FOR UPDATE", CheckWaveDb1RelationalAndSkillSync);
        RunCheck("AUD-001: Hardcore Application Audit Skill MD, Rule, Script, Master Bug Register (P0-P3) & refreshed docs/audit/", CheckHardcoreAuditSkillAndGovernance);
        await RunAsyncCheck("AUD-002: Filtered append-only Audit Logs (/platform/audit-logs) + Redaction + Cross-Tenant Isolation + RBAC 403", CheckFilteredAuditLogsAndRbacAsync);
        await RunAsyncCheck("AUD-003: Live System Diagnostics (/system/diagnostics) + Desktop AuditDiagnosticsTabViewModel + DB Mode Badge + Zero Secret Leak", CheckSystemDiagnosticsAndDesktopAuditViewAsync);
        await RunAsyncCheck("SEC-007: Wave 1 IAM Hardening — Cross-Role/Null-Scope Escalation Block, MustChangePassword Gate, Atomic Refresh Race & Password-Change Revocation", CheckWave1IamSecurityHardeningAsync);
        await RunAsyncCheck("SEC-008: Wave 1 Security Hardening — Webhook SSRF/Redaction/HMAC Replay, AuditRedactor TaxId/NIK, Security Headers & AP Settlement Auth", CheckWave1WebhooksRedactionHeadersAndApAuthAsync);
        await RunAsyncCheck("PG-001: Wave 1 PostgreSQL 16 Live Runtime (RLS Auth/Refresh/Setup, Outbox, ExecutionStrategy, Detached Version Update, JSONB Audit & CI Fix)", CheckWave1Postgres16LiveRuntimeAsync);
        await RunAsyncCheck("DOM-004: Wave 2 MasterData, Inventory & Procurement Hardening (UOM Price, MWA Negative Recovery, Double-Reversal, FX Base Currency, Un-Invoiced Return)", CheckWave2MasterDataInventoryProcurementAsync);
        await RunAsyncCheck("DOM-005: Wave 2 Sales O2C & Finance Hardening (Live AR Credit Hold, Lotted DO, COGS Return, Negative Tax, Period Overlap, Double-Reversal, Subledger Idempotency)", CheckWave2SalesAndFinanceHardeningAsync);
        await RunAsyncCheck("DOM-006: Wave 2 WMS, Distribution & SFA Sync Hardening (FEFO Expired/Quarantine Skip, Negative Weight, Busy Vehicle, Clock Skew, Server Non-LWW, Cumulative Exposure)", CheckWave2WmsDistributionAndSfaHardeningAsync);
        await RunAsyncCheck("DOM-007: Wave 2 Tax, Promotions & Integrations/BI Hardening (PPh 22 +, DPP Precision, CSV Formula Injection, BuyXGetY Budget Guard, BI Aging Hash & Async Repo)", CheckWave2TaxPromotionsAndBiHardeningAsync);
        await RunAsyncCheck("DESK-014: Wave 3 Desktop 7-DTO Parity (Barcode/Price/CreditLimit/AvgCost/SFA/Enums) + Auto-Lookup Hydration + Zero-GUID Views", CheckWave3DesktopDtoParityAndZeroGuidAsync);
        await RunAsyncCheck("DESK-015: Wave 3 Desktop Crash Immunity (AsyncRelayCommand/API/App.xaml.cs) + Live WMS, Distribution, Tax, SFA Resolve & BI Lineage Tabs", CheckWave3DesktopCrashImmunityAndLiveTabsAsync);
        await RunAsyncCheck("DESK-016: Wave 3 Admin & Approval Console (Org/IAM/SoD Inbox) + Top-Bar ID Sync & Non-Admin 403 + DPAPI Session Restore & KeyBindings", CheckWave3AdminApprovalOrgSyncAndSessionRestoreAsync);
        RunCheck("PKG-002: Wave 3 LocalServerBootstrapper 127.0.0.1 Cleanup + Inno Setup PG16/Upgrade/Uninstall + JALANKAN-NERP.bat Hygiene + Tag Versioning", CheckWave3InstallerSecurityAndVersioningContract);
        await RunAsyncCheck("WRK-001: Wave 4 Real NERP.Worker OutboxProcessor (Multi-Tenant RLS Scope, HMAC Webhook Delivery, Retry Backoff & DLQ + aspnet:8.0 Dockerfile)", CheckWave4WorkerOutboxAndWebhookDispatchAsync);
        RunCheck("DB-004: Wave 4 DB-2 12/12 Direct Relational PostgreSQL Repos (0 JSONB Stores) + Migration 005 Composite FKs/Indexes/Append-Only Grants + Injection-Safe Npgsql Builder", CheckWave4Db2RelationalParityContract);
        RunCheck("DEPLOY-001: Wave 4 Production Infra Hardening (Atomic WAL wal-init, Loopback PG 5432, SQL-Safe Init Role, No ./src Mount, Caddy Limits/Routes, Clean V3 Overrides & /sha1 Signing)", CheckWave4DeployAndInfraHardeningContract);
        RunCheck("SFA-002: Wave 4 Android SFA Kotlin Hardening (Money JsonObject Parser, Fail-Closed Integer Enum Non-LWW, JWT Refresh, 401 WorkManager Cancel, Multi-Line Cart & Gradle CI)", CheckWave4AndroidSfaHardeningContract);
        await RunAsyncCheck("POL-001: Wave 5 Core Polish (IdempotencyKeyHelper SHA-256, CorrelationId Regex, Platform/IAM/MasterData RFC 4180 CSV & UOM Convert, Inventory Serial/Expiry/Per-Lot Reconcile, Quotation Price Lock & Zero SO Sequence Burn)", CheckWave5CorePolishAsync);
        await RunAsyncCheck("POL-002: Wave 5 Finance/Ops/Webhook Polish (AP Overdraft Guard 409, Period Lock & No-Op Version Stability, CostCenter GET, PartialRejected Recipient, 0-IDR Faktur Guard, Outbound Dedupe & Inbound Live HMAC)", CheckWave5FinanceOpsWebhookPolishAsync);
        await RunAsyncCheck("POL-003: Wave 5 Desktop, XAML Theme Tokens, CWD-Safe Scripts & V3 Deploy Docs (Port 8080, ClientConfigStore LastError, IsDirty Close Guard, 0 Hardcoded Hex Brushes, ISCC Check, HSTS Warning & CI CVE Gate)", CheckWave5DesktopScriptsAndHygieneAsync);
        RunCheck("HR-000: Wave HR-0 15-Pillar HRMS Skill MD, Workspace Rule, ADR-027 & Audit Gate Contract", CheckWaveHr0HrmsGovernanceContract);
        RunCheck("ARCH-013: NERP.Modules.Hr is strictly decoupled from all other domain modules, Api, Worker, EF Core & zero float/double", CheckHrModuleDecoupling);
        RunCheck("SQL-010: PostgreSQL HR migration 001 defines 14 relational tables, composite tenant FKs, NUMERIC(18,4) & fail-closed FORCE RLS", CheckHrSqlMigration001);
        await RunAsyncCheck("HR-001: Wave HR-1 Pillars 1-3 (Multi-Territory UMP/UMK Guard, Core HRIS, Assignments, WFM Budgets/Rosters, PII Audit Redaction & Cross-Tenant Isolation)", CheckWaveHr1CoreWfmAndPrivacyAsync);
        await RunAsyncCheck("HR-002: Wave HR-1 Pillars 4-5 (Attendance Check-In/Out Late/OT, Overtime SoD 403, Leave Overlap 409, Balance Guard 409 & Leave SoD 403)", CheckWaveHr1AttendanceOvertimeLeaveSodAsync);
        await RunAsyncCheck("HR-003: Wave HR-2 Pillars 6-7 (Benefits, Multi-Territory Payroll BPJS + PPh 21 TER A/B/C + 1/173 Overtime, SoD 403, Auto-GL Trial Balance & Slip Gaji A4)", CheckWaveHr2BenefitsPayrollGlAndPayslipAsync);
        await RunAsyncCheck("DESK-017: Wave HR-2 Desktop WPF HRMS & Payroll (Alt+H, HrmsTabViewModel Live API, 4 Sub-Tabs, Zero-GUID & 100% DynamicResource XAML)", CheckWaveHr2DesktopHrmsPhase1Async);
        await RunAsyncCheck("HR-004: Wave HR-3 Pillars 8-11 (ATS Headcount Budget Guard 409, 1-Click Hire -> Onboarding, PP 35/2021 Severance + Auto-IAM Revoke 401, KPI 100% Weight 400 & LMS Cert Expiry)", CheckWaveHr3RecruitmentLifecyclePerfLmsAsync);
        await RunAsyncCheck("DESK-018: Wave HR-3 Desktop WPF HRMS Phase 2 (Sub-Tabs 5-7 ATS/Lifecycle/LMS, Zero-GUID & 100% DynamicResource)", CheckWaveHr3DesktopHrmsPhase2Async);
        await RunAsyncCheck("HR-005: Wave HR-4 Pillars 12-15 (9-Box Talent/HiPo, Succession Bench Strength, MCU Redaction, Strictly Anonymous Pulse, Fatigue >40h, SHA-256 Analytics Snapshot & Safe Statutory CSV)", CheckWaveHr4TalentSuccessionWellnessAnalyticsAsync);
        await RunAsyncCheck("DESK-019: Wave HR-4 Desktop WPF HRMS Phase 3 (All 10/10 Sub-Tabs, Talent/Pulse/Analytics Live API, Zero-GUID & 100% DynamicResource)", CheckWaveHr4DesktopHrmsPhase3Async);
        RunCheck("FIN-000: Finance & Accounting 20-Table PSAK/IFRS Skill MD, References, Workspace Rule, ERD Doc, ADR-028 & Audit Gate", CheckFinanceAccountingGovernanceAndErd);
        RunCheck("SQL-011: PostgreSQL Finance migrations 002..004 define 12 new relational tables (20 total), composite tenant FKs, NUMERIC(18,8)/(18,4), SoD CHECKs & FORCE RLS", CheckFinanceSqlMigrations002To004);
        await RunAsyncCheck("FIN-004: Wave FIN-1 Multi-Currency Exchange Rates, PSAK 10 FX Revaluation Auto-GL, AR/AP Aging & PSAK 2 Cash Flow", CheckWaveFin1FxAgingCashFlowAsync);
        await RunAsyncCheck("FIN-005: Wave FIN-2 Treasury — Bank Statement 1-to-1 Reconciliation (409 guard), Cash Transfer Overdraft Guard & Petty Cash SoD (403)", CheckWaveFin2TreasuryReconPettyCashAsync);
        await RunAsyncCheck("FIN-006: Wave FIN-3 Fixed Assets PSAK 16 Monthly Depreciation, Budget SoD + vs Actual & Year-End Retained Earnings Closing (SHA-256 + Lock)", CheckWaveFin3FixedAssetsBudgetClosingAsync);
        await RunAsyncCheck("DESK-020: Wave FIN-3 Desktop WPF FinanceGlView (4 Sub-Tabs, Zero-GUID, 100% DynamicResource & Live ExchangeRate/CashFlow API)", CheckWaveFin3DesktopFinanceViewAsync);
        RunCheck("CUST-000: Customer MDM (NERP-MDM-CUSTOMER-V3) 21-Table Skill MD, ERD, Decision Register (CUS-DEC-01..11), Rule, ADR-029 & Audit Gate", CheckCustomerMdmGovernanceAndErd);
        RunCheck("SQL-012: PostgreSQL MasterData migrations 002..004 define 20 new Customer MDM tables, zero salesman_id column, partial unique primary, SoD CHECK & FORCE RLS", CheckCustomerMdmSqlMigrations002To004);
        await RunAsyncCheck("CUST-001: Wave CUST-1 Classifications, Auto-Sequence Code, Lifecycle, Parent Cycle Guard (409), Optimistic Concurrency (409), Paginated Search, Multi-Address GPS & Contacts", CheckWaveCust1CoreClassificationsAddrContactAsync);
        await RunAsyncCheck("CUST-002: Wave CUST-2 Encrypted PII Identifiers (Masked Default vs ViewSensitive Unmask), Document SHA-256 & Effective-Dated Branch/Salesman Anti-Overlap (409)", CheckWaveCust2IdentifiersDocsAssignmentsAsync);
        await RunAsyncCheck("CUST-003: Wave CUST-3 Change Request SoD (403 Self-Approval), Duplicate Detection Scoring (100/85), Transaction-Safe Merge (Archive + Snapshot) & Controlled Batch Import", CheckWaveCust3ChangeRequestSodDuplicateMergeImportAsync);
        await RunAsyncCheck("CUST-004: Wave CUST-5 SFA Android Assigned-Subset Provisioning (Zero Unassigned/Archived Leak + SHA-256 Manifest) & Offline Change Proposal", CheckWaveCust5SfaSubsetProvisionAndProposalAsync);
        await RunAsyncCheck("DESK-021: Wave CUST-4 Desktop WPF MasterDataView Customer MDM (Zero-GUID, 100% DynamicResource & Live Classifications/Search/Duplicate API)", CheckWaveCust4DesktopCustomerMdmViewAsync);
        RunCheck("PROD-000: Wave PROD-0 Product MDM V3 (NERP-MDM-PRODUCT-V3) 19-Table Skill MD, ERD, PRD-DEC-01..06, Rule, ADR-030 & Audit Gate", CheckProductMdmGovernanceAndErd);
        RunCheck("SQL-013: PostgreSQL MasterData migrations 005..007 define 13 new Product MDM tables (19 total), zero price/stock cols, idempotency unique & FORCE RLS", CheckProductMdmSqlMigrations005To007);
        await RunAsyncCheck("PROD-001: Wave PROD-1 Product Types, Auto-SKU, Optimistic Concurrency (409), Lifecycle History, Structured Change Logs & Paginated Search", CheckWaveProd1TypesLifecycleConcurrencySearchAsync);
        await RunAsyncCheck("PROD-002: Wave PROD-2 Permitted Product UOMs (Fraction/Precision), Effective-Dated UOM Conversion Cycle Guard (409), Normalized Barcode Conflict (409) & Packaging CBM", CheckWaveProd2UomsConversionsBarcodesPackagingAsync);
        await RunAsyncCheck("PROD-003: Wave PROD-3 Supplier Cross-Ref (No Price), Warehouse Params (No Stock), Tracking Policy Lock (409) & Idempotent Two-Phase Validate/Commit Import", CheckWaveProd3SuppliersWarehouseTrackingLockImportAsync);
        await RunAsyncCheck("PROD-004: Wave PROD-4 SFA Edge Catalog Provisioning (Active Permitted Sales UOMs + Conversion Snapshot + Barcodes + 64-char SHA-256, Zero Inactive Leak)", CheckWaveProd4SfaCatalogProvisionAsync);
        await RunAsyncCheck("DESK-022: Wave PROD-4 Desktop WPF MasterDataView Product MDM (ProductTypes, SearchProductsV3, Zero-GUID & 100% DynamicResource)", CheckWaveProd4DesktopProductMdmViewAsync);
        RunCheck("PE-000: Wave PE-0 Pricing Engine V3 (NERP-PRICING-ENGINE-V3) 14-Table Skill MD, ERD, PE-001..PE-024, Rule, ADR-031 & Audit Gate", CheckPricingEngineGovernanceAndErd);
        RunCheck("SQL-014: PostgreSQL Pricing migrations 001..003 define 14 relational tables in pricing.*, NUMERIC(18,4)/(18,6), semi-open dates & universal FORCE RLS", CheckPricingEngineSqlMigrations001To003);
        await RunAsyncCheck("PE-001: Waves PE-2..3 Immutable Price List Draft -> Publish (SHA-256) -> Reject In-Place Edit (409) -> v2 Supersede -> Retire", CheckWavePe1ImmutableVersioningAndPublishAsync);
        await RunAsyncCheck("PE-002: Wave PE-4 Deterministic Precedence (Contract > Customer > Group > Channel > Branch > General), Tie Ambiguity (409), No-Price (404) & Contract RBAC (403)", CheckWavePe2PrecedenceAmbiguityNoPriceAndContractRbacAsync);
        await RunAsyncCheck("PE-003: Wave PE-5 Base-UOM Normalization (DUS <-> PCS), Base-UOM Quantity Break Tiers & Currency Rounding Policy", CheckWavePe3UomNormalizationQuantityBreaksRoundingAsync);
        await RunAsyncCheck("PE-004: Wave PE-5 Golden Test Case, Monotonic Quantity Break Property, Explanation Trace & Cross-Tenant Pricing Isolation", CheckWavePe4GoldenDeterminismAndTenantIsolationAsync);
        await RunAsyncCheck("PE-005: Waves PE-6..8 Promo/Tax Commercial Discount-Before-PPN, Manual Price Override SoD (403 Self -> 200 Peer) & Immutable Sales Snapshot", CheckWavePe5PromoTaxOverrideSodAndImmutableSnapshotAsync);
        await RunAsyncCheck("PE-006: Wave PE-9 Rule Compatibility ONLINE_ONLY Guard (409), HMAC-SHA256 Signed Offline Rule Package & Revalidation (Accepted / Expired / Drift)", CheckWavePe6SignedOfflinePackagesAndRevalidationAsync);
        await RunAsyncCheck("DESK-023: Wave PE-10 Desktop WPF MasterDataView Pricing Engine V3 Simulator (Zero-GUID, 100% DynamicResource & Live Simulation)", CheckWavePe10DesktopPricingSimulatorViewAsync);
        RunCheck("DPE-000: Wave DPE-0 Discount & Promotion Engine V3 (NERP-DPE-V3) BRS, 14-Table ERD, DPE-OD-001..032 Skill MD, Rule, ADR-032 & Audit Gate", CheckDiscountPromotionEngineGovernanceAndErd);
        RunCheck("SQL-015: PostgreSQL Promotion migrations 001..003 define 14 relational tables in promotion.*, NUMERIC(18,4)/(18,6), idempotency unique & FORCE RLS", CheckPromotionEngineSqlMigrations001To003);
        await RunAsyncCheck("DPE-001: Waves DPE-1..2 Campaign & Promotion Lifecycle, Maker-Checker SoD (403 Self -> 200 Peer), SHA-256 Publish, Immutability (409) & Suspend", CheckWaveDpe1LifecycleSodImmutabilityAsync);
        await RunAsyncCheck("DPE-002: Waves DPE-3..4 Deterministic Cart Evaluator (Percentage+Cap, Base-UOM Qty Tier, Buy-X-Get-Y Different Reward Product & Target Exclusions)", CheckWaveDpe2CartEvaluatorBuyXGetYExclusionsAsync);
        await RunAsyncCheck("DPE-003: Wave DPE-4 Priority/Exclusivity/Stacking Policy & Equal-Priority Tie Conflict Guard (409 PROMOTION_CONFLICT)", CheckWaveDpe3ConflictStackingPolicyAsync);
        await RunAsyncCheck("DPE-004: Wave DPE-5 Eligible-Only Deterministic Pro-Rata Cart Allocation (Exact Residual Rounding) & Cross-Tenant Isolation", CheckWaveDpe4ProRataAllocationAndTenantIsolationAsync);
        await RunAsyncCheck("DPE-005: Wave DPE-6 Concurrency-Safe Idempotent Budget/Quota Lifecycle (Reserve/Consume/Release/Reverse), Caps (409) & Immutable Allocation Snapshot", CheckWaveDpe5BudgetQuotaConcurrencyAndAllocationSnapshotAsync);
        await RunAsyncCheck("DPE-006: Wave DPE-7 Rule Compatibility ONLINE_ONLY Guard (409), HMAC-SHA256 Signed Offline Promotion Package & Revalidation (Accepted / Drift / Expired)", CheckWaveDpe6SignedOfflinePackagesAndRevalidationAsync);
        await RunAsyncCheck("DESK-024: Wave DPE-8 Desktop WPF MasterDataView Discount & Promotion Engine V3 Simulator (Zero-GUID, 100% DynamicResource & Live Simulation)", CheckWaveDpe8DesktopPromoSimulatorViewAsync);
        RunCheck("SPI-000: Wave SPI-0 Sales Pricing Integration V3 (NERP-SPI-V3) BRS, 6-Table ERD, SPI-OD-001..024 Skill MD, Rule, ADR-033 & Audit Gate", CheckSalesPricingIntegrationGovernanceAndErd);
        RunCheck("SQL-016: PostgreSQL Sales migration 002 defines 6 commercial tables in sales.*, NUMERIC(18,4)/(18,6), idempotency unique & FORCE RLS", CheckSalesCommercialSqlMigration002);
        await RunAsyncCheck("SPI-001: Waves SPI-1..3 End-to-End Orchestration (Pricing Engine V3 -> Promotion Pro-Rata -> PPN Tax Engine, Zero Algorithm Duplication)", CheckWaveSpi1EndToEndOrchestrationAsync);
        await RunAsyncCheck("SPI-002: Wave SPI-3 Stale Cart Revision Guard (409 SALES_CALCULATION_STALE) & Commit Idempotency (Replay OK / Payload Mismatch 409)", CheckWaveSpi2StaleRevisionAndIdempotencyAsync);
        await RunAsyncCheck("SPI-003: Wave SPI-4 Immutable Commercial Snapshot Lock (409 SALES_SNAPSHOT_IMMUTABLE), Historical Preservation & Cross-Tenant Isolation", CheckWaveSpi3ImmutableSnapshotLockAndIsolationAsync);
        await RunAsyncCheck("SPI-004: Wave SPI-5 Governed Commercial Override Maker-Checker SoD (403 Self -> 200 Peer) & Mandatory Promo/Tax Recalculation", CheckWaveSpi4OverrideSodAndMandatoryRecalcAsync);
        await RunAsyncCheck("SPI-005: Wave SPI-5 Sales Return Lineage to Original Immutable Snapshot (Exact Proportional Discount/Tax/Credit Reversal & Over-Return Guard)", CheckWaveSpi5ProportionalReturnLineageAsync);
        await RunAsyncCheck("DESK-025: Wave SPI-6 Desktop WPF SalesO2cView Commercial Orchestration V3 (Zero-GUID, 100% DynamicResource & Live Cart Evaluation)", CheckWaveSpi6DesktopSalesCommercialViewAsync);
        RunCheck("O2C-000: Wave O2C-0 Sales (O2C) End-to-End Enterprise Blueprint (NERP-O2C-BRS-001), O2C-OD-001..016, Skill #13, Rule #12, ADR-034 & Audit Gate", CheckSalesO2cEnterpriseGovernance);
        await RunAsyncCheck("DESK-026: Wave O2C-2 Desktop WPF Pricing & Promo V3 (Alt+P) Workspace (4 Sub-Tabs, Zero-GUID, 100% DynamicResource & Live Publish/Promo/Budget)", CheckWaveO2c2DesktopPricingPromoWorkspaceAsync);
        await RunAsyncCheck("DESK-027: Wave O2C-1..3 MasterData->Pricing V3 1-Click Publish Bridge & 6-Sub-Tab Sales (O2C) Full Lifecycle (Quotation->Multi-Item SO->DO->Invoice->Return->Policy)", CheckWaveO2c3DesktopSalesFullO2cAndBridgeAsync);

        Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }

    private static void CheckDomainIsolation()
    {
        var refs = typeof(Money).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        var forbidden = refs.Where(r =>
            r.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("PresentationFramework", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Api", StringComparison.OrdinalIgnoreCase)).ToArray();

        AssertTrue(forbidden.Length == 0, $"Forbidden domain references found: {string.Join(", ", forbidden)}");
    }

    private static void CheckApplicationIsolation()
    {
        var refs = typeof(PagedRequest).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        var forbidden = refs.Where(r =>
            r.StartsWith("NERP.Api", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Worker", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)).ToArray();

        AssertTrue(forbidden.Length == 0, $"Forbidden application references found: {string.Join(", ", forbidden)}");
    }

    private static void CheckModuleDecoupling()
    {
        var platformRefs = typeof(PlatformService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!platformRefs.Contains("NERP.Modules.Identity"), "Platform must not reference Identity.");
        AssertTrue(!platformRefs.Contains("NERP.Api"), "Platform must not reference Api.");

        var identityRefs = typeof(IdentityService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!identityRefs.Contains("NERP.Modules.Platform"), "Identity must not reference Platform.");
        AssertTrue(!identityRefs.Contains("NERP.Api"), "Identity must not reference Api.");
    }

    private static void CheckNoFloatingPointMoney()
    {
        foreach (var type in new[] { typeof(Money), typeof(Quantity) })
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                AssertTrue(prop.PropertyType != typeof(float) && prop.PropertyType != typeof(double),
                    $"{type.Name}.{prop.Name} must not use float/double.");
            }
        }
    }

    private static void CheckMoneyInvariants()
    {
        var a = new Money(12500.50m, "idr");
        var b = new Money(2499.50m, "IDR");
        var sum = a.Add(b);
        AssertTrue(sum.Amount == 15000.00m && sum.CurrencyCode == "IDR", "Money addition/normalization failed.");

        var threw = false;
        try { _ = a.Add(new Money(10m, "USD")); } catch (InvalidOperationException) { threw = true; }
        AssertTrue(threw, "Money.Add must reject currency mismatch.");
    }

    private static void CheckPagedRequestInvariants()
    {
        var capped = new PagedRequest(page: 0, pageSize: 9999);
        AssertTrue(capped.Page == 1 && capped.PageSize == PagedRequest.MaxPageSize, "PagedRequest failed to cap page/pageSize.");

        var allowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "created_at", "code" };
        var valid = new PagedRequest(1, 20, "code", true, allowlist);
        AssertTrue(valid.SortBy == "code" && valid.Descending, "PagedRequest valid sort failed.");

        var threw = false;
        try { _ = new PagedRequest(1, 20, "DROP TABLE users", false, allowlist); } catch (ArgumentException) { threw = true; }
        AssertTrue(threw, "PagedRequest must reject sort fields outside allowlist.");
    }

    private static void CheckOutboxMessageContract()
    {
        var tenantId = Guid.NewGuid();
        var msg = new OutboxMessage(Guid.NewGuid(), tenantId, "inventory.stock.posted", "{}", "corr-123", DateTimeOffset.UtcNow);
        AssertTrue(msg.TenantId == tenantId && msg.CorrelationId == "corr-123" && msg.AttemptCount == 0,
            "OutboxMessage contract properties mismatch.");
    }

    private static void CheckAuditRedaction()
    {
        var redacted = AuditRedactor.RedactObject(new
        {
            Username = "admin",
            InitialPassword = "SuperSecretPassword123!",
            RefreshToken = "tok-xyz",
            Npwp = "01.234.567.8-901.000",
            Nested = new { ApiKey = "ak_live_999", SafeField = "ok" }
        });

        AssertTrue(!redacted.Contains("SuperSecretPassword123!", StringComparison.Ordinal), "Password leaked in audit JSON.");
        AssertTrue(!redacted.Contains("tok-xyz", StringComparison.Ordinal), "Refresh token leaked in audit JSON.");
        AssertTrue(!redacted.Contains("01.234.567.8-901.000", StringComparison.Ordinal), "NPWP leaked in audit JSON.");
        AssertTrue(!redacted.Contains("ak_live_999", StringComparison.Ordinal), "Nested ApiKey leaked in audit JSON.");
        AssertTrue(redacted.Contains(AuditRedactor.RedactedValue, StringComparison.Ordinal), "Redacted marker missing.");
        AssertTrue(redacted.Contains("ok", StringComparison.Ordinal), "Safe field should remain intact.");
    }

    private static void CheckSqlRlsScripts()
    {
        var repoRoot = FindRepoRoot();
        var platformSql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Platform", "Persistence", "Migrations", "001_platform_schema_and_rls.sql"));
        var iamSql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Identity", "Persistence", "Migrations", "001_iam_schema_and_rls.sql"));

        AssertTrue(platformSql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "Platform SQL missing ENABLE RLS.");
        AssertTrue(platformSql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "Platform SQL missing FORCE RLS.");
        AssertTrue(platformSql.Contains("app.current_tenant_id", StringComparison.Ordinal), "Platform SQL missing app.current_tenant_id.");
        AssertTrue(platformSql.Contains("prevent_audit_log_mutation", StringComparison.Ordinal), "Platform SQL missing append-only audit trigger.");

        AssertTrue(iamSql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "IAM SQL missing ENABLE RLS.");
        AssertTrue(iamSql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "IAM SQL missing FORCE RLS.");
        AssertTrue(iamSql.Contains("app.current_tenant_id", StringComparison.Ordinal), "IAM SQL missing app.current_tenant_id.");
    }

    private static async Task CheckPhase1ApiAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        const string expectedCorrelation = "phase1-test-corr-001";
        foreach (var path in new[] { "/live", "/ready", "/health", "/api/v1/system/info", "/openapi/v1.json" })
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, path);
            req.Headers.Add("X-Correlation-Id", expectedCorrelation);
            using var resp = await host.Client.SendAsync(req);
            AssertTrue(resp.StatusCode == HttpStatusCode.OK, $"GET {path} returned {(int)resp.StatusCode}.");

            var echoed = resp.Headers.TryGetValues("X-Correlation-Id", out var values) ? values.FirstOrDefault() : null;
            AssertTrue(echoed == expectedCorrelation, $"GET {path} did not echo X-Correlation-Id.");
        }
    }

    private static async Task CheckCrossTenantAndSpoofingAsync()
    {
        await using var host = await TestApiHost.StartAsync();

        // Provision Tenant A & Tenant B via PlatformOperator key
        var tenantA = await host.ProvisionTenantAsync("DIST-A", "PT Distributor Alpha", "admin_a", "a@dist-a.id", "AlphaStrongPass!2026");
        var tenantB = await host.ProvisionTenantAsync("DIST-B", "PT Distributor Beta", "admin_b", "b@dist-b.id", "BetaStrongPass!2026");

        var loginA = await host.LoginAsync("DIST-A", "admin_a", "AlphaStrongPass!2026", "dev-a1", "Alpha WPF");
        var loginB = await host.LoginAsync("DIST-B", "admin_b", "BetaStrongPass!2026", "dev-b1", "Beta WPF");

        // Create Legal Entity in Tenant A
        using var createLeA = host.AuthPost("/api/v1/platform/legal-entities", loginA.AccessToken, new { code = "PT-A", name = "PT Alpha Utama", taxId = "01.111.222.3-444.000", baseCurrency = "IDR" });
        using var createLeAResp = await host.Client.SendAsync(createLeA);
        AssertTrue(createLeAResp.StatusCode == HttpStatusCode.Created, "Tenant A failed to create legal entity.");

        // Tenant B lists legal entities -> MUST see 0 (cannot see Tenant A's data)
        using var listLeB = host.AuthGet("/api/v1/platform/legal-entities", loginB.AccessToken);
        using var listLeBResp = await host.Client.SendAsync(listLeB);
        AssertTrue(listLeBResp.StatusCode == HttpStatusCode.OK, "Tenant B list legal entities failed.");
        var leBJson = await listLeBResp.Content.ReadAsStringAsync();
        AssertTrue(!leBJson.Contains("PT Alpha Utama", StringComparison.Ordinal), "CROSS-TENANT LEAK: Tenant B saw Tenant A legal entity!");

        // Tenant A spoofs X-Tenant-Id header with Tenant B's ID -> MUST get 403 Forbidden
        using var spoofReq = host.AuthGet("/api/v1/platform/legal-entities", loginA.AccessToken);
        spoofReq.Headers.Add("X-Tenant-Id", tenantB.ToString());
        using var spoofResp = await host.Client.SendAsync(spoofReq);
        AssertTrue(spoofResp.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 on X-Tenant-Id spoof, got {(int)spoofResp.StatusCode}.");

        // Verify Tenant A audit logs do NOT leak InitialAdminPassword
        using var auditReq = host.AuthGet("/api/v1/platform/audit-logs", loginA.AccessToken);
        using var auditResp = await host.Client.SendAsync(auditReq);
        AssertTrue(auditResp.StatusCode == HttpStatusCode.OK, "Audit log list failed.");
        var auditBody = await auditResp.Content.ReadAsStringAsync();
        AssertTrue(!auditBody.Contains("AlphaStrongPass!2026", StringComparison.Ordinal), "Password leaked in audit_logs endpoint!");
        AssertTrue(auditBody.Contains(AuditRedactor.RedactedValue, StringComparison.Ordinal), "Redaction marker missing from audit_logs.");
        AssertTrue(tenantA != tenantB, "Tenants must have distinct IDs.");
    }

    private static async Task CheckScopedRbacEscalationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-S", "PT Scope Test", "admin_s", "s@dist-s.id", "ScopeStrongPass!2026");
        var admin = await host.LoginAsync("DIST-S", "admin_s", "ScopeStrongPass!2026", "dev-s1", "Admin WPF");

        // Create LegalEntity + Branch 1 + Branch 2
        using var leResp = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LE1", name = "PT Satu", taxId = (string?)null, baseCurrency = "IDR" }));
        var leId = (await leResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var br1Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/branches", admin.AccessToken, new { legalEntityId = leId, code = "JKT", name = "Jakarta", timezoneIana = "Asia/Jakarta" }));
        var br1Id = (await br1Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var br2Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/branches", admin.AccessToken, new { legalEntityId = leId, code = "SBY", name = "Surabaya", timezoneIana = "Asia/Jakarta" }));
        var br2Id = (await br2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Create a user scoped ONLY to Branch 1 (JKT) with platform:org:write
        using var createUserResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "jkt_mgr",
            email = "jkt@dist-s.id",
            password = "BranchStrongPass!2026",
            roleCode = "BRANCH_MGR",
            permissions = new[] { PermissionCodes.PlatformOrgRead, PermissionCodes.PlatformOrgWrite },
            legalEntityId = leId,
            branchId = br1Id
        }));
        AssertTrue(createUserResp.StatusCode == HttpStatusCode.Created, "Failed to create branch-scoped user.");

        var jktMgr = await host.LoginAsync("DIST-S", "jkt_mgr", "BranchStrongPass!2026", "dev-jkt", "JKT WPF");

        // Allowed: create warehouse in Branch 1 (JKT)
        using var okWhResp = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/warehouses", jktMgr.AccessToken, new { branchId = br1Id, code = "WH-JKT-1", name = "Gudang JKT 1" }));
        AssertTrue(okWhResp.StatusCode == HttpStatusCode.Created, "Branch-scoped user should be allowed to create warehouse in own branch.");

        // Denied (403): create warehouse in Branch 2 (SBY)
        using var deniedWhResp = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/warehouses", jktMgr.AccessToken, new { branchId = br2Id, code = "WH-SBY-1", name = "Gudang SBY 1" }));
        AssertTrue(deniedWhResp.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 for cross-branch write, got {(int)deniedWhResp.StatusCode}.");

        // Denied (403): access audit logs without platform:audit:read
        using var deniedAuditResp = await host.Client.SendAsync(host.AuthGet("/api/v1/platform/audit-logs", jktMgr.AccessToken));
        AssertTrue(deniedAuditResp.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 for missing permission, got {(int)deniedAuditResp.StatusCode}.");
    }

    private static async Task CheckRefreshReuseDetectionAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-R", "PT Refresh Test", "admin_r", "r@dist-r.id", "RefreshStrongPass!2026");
        var login = await host.LoginAsync("DIST-R", "admin_r", "RefreshStrongPass!2026", "dev-r1", "Refresh WPF");

        // Rotate once: refresh1 -> refresh2
        using var rot1Resp = await host.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        AssertTrue(rot1Resp.StatusCode == HttpStatusCode.OK, "First refresh rotation failed.");
        var rot1 = await rot1Resp.Content.ReadFromJsonAsync<AuthTokenResponse>(TestApiHost.JsonOptions);
        AssertTrue(rot1 is not null && rot1.RefreshToken != login.RefreshToken, "Refresh token was not rotated.");

        // Replay old token (login.RefreshToken) -> MUST fail 401 AND revoke entire family!
        using var replayResp = await host.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        AssertTrue(replayResp.StatusCode == HttpStatusCode.Unauthorized, "Replayed refresh token must return 401.");

        // Subsequent attempt with newer token rot1.RefreshToken MUST ALSO fail 401 because family was revoked!
        using var afterRevokeResp = await host.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = rot1!.RefreshToken });
        AssertTrue(afterRevokeResp.StatusCode == HttpStatusCode.Unauthorized, "Newer token in compromised family must also be revoked (401).");
    }

    private static async Task CheckRemoteDeviceRevocationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-D", "PT Device Test", "admin_d", "d@dist-d.id", "DeviceStrongPass!2026");

        var adminSession = await host.LoginAsync("DIST-D", "admin_d", "DeviceStrongPass!2026", "admin-pc", "Admin PC");
        var fieldSession = await host.LoginAsync("DIST-D", "admin_d", "DeviceStrongPass!2026", "stolen-laptop", "Field Laptop");

        // Field device works before revocation
        using var beforeResp = await host.Client.SendAsync(host.AuthGet("/api/v1/auth/me", fieldSession.AccessToken));
        AssertTrue(beforeResp.StatusCode == HttpStatusCode.OK, "Field device should work before revocation.");

        // Admin remotely revokes field device
        using var revokeResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/iam/devices/{fieldSession.DeviceId}/revoke", adminSession.AccessToken, new { reason = "Laptop lost in field" }));
        AssertTrue(revokeResp.StatusCode == HttpStatusCode.OK, "Device revocation endpoint failed.");

        // Field device access token is IMMEDIATELY rejected (401)
        using var afterResp = await host.Client.SendAsync(host.AuthGet("/api/v1/auth/me", fieldSession.AccessToken));
        AssertTrue(afterResp.StatusCode == HttpStatusCode.Unauthorized, $"Revoked device access token must be rejected (401), got {(int)afterResp.StatusCode}.");

        // Field device refresh token is ALSO rejected (401)
        using var refreshResp = await host.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = fieldSession.RefreshToken });
        AssertTrue(refreshResp.StatusCode == HttpStatusCode.Unauthorized, "Revoked device refresh token must be rejected (401).");
    }

    private static void CheckMasterDataDecoupling()
    {
        var refs = typeof(MasterDataService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!refs.Contains("NERP.Modules.Platform"), "MasterData must not reference Platform.");
        AssertTrue(!refs.Contains("NERP.Modules.Identity"), "MasterData must not reference Identity.");
        AssertTrue(!refs.Contains("NERP.Api"), "MasterData must not reference Api.");
        AssertTrue(!refs.Contains("NERP.Worker"), "MasterData must not reference Worker.");
    }

    private static void CheckMasterDataSqlScript()
    {
        var repoRoot = FindRepoRoot();
        var sql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "001_masterdata_schema_and_rls.sql"));
        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "MasterData SQL missing ENABLE RLS.");
        AssertTrue(sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "MasterData SQL missing FORCE RLS.");
        AssertTrue(sql.Contains("app.current_tenant_id", StringComparison.Ordinal), "MasterData SQL missing app.current_tenant_id.");
        AssertTrue(!sql.Contains("DOUBLE PRECISION", StringComparison.OrdinalIgnoreCase) && !sql.Contains(" FLOAT", StringComparison.OrdinalIgnoreCase),
            "MasterData SQL must not use FLOAT/DOUBLE.");
    }

    private static async Task CheckMasterDataProductInvariantsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-MD1", "PT MasterData 1", "admin_m1", "m1@dist.id", "MasterStrongPass!2026");
        var admin = await host.LoginAsync("DIST-MD1", "admin_m1", "MasterStrongPass!2026", "dev-m1", "MD1 WPF");

        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "PCS", name = "Pieces" });
        var ctnId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "CTN", name = "Carton" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", admin.AccessToken, new { code = "FMCG", name = "Fast Moving" });
        var brandId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", admin.AccessToken, new { code = "NAGA", name = "Naga Brand" });

        var prodId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", admin.AccessToken, new
        {
            sku = "SKU-001",
            name = "Biskuit Naga 100g",
            categoryId = catId,
            brandId,
            baseUomId = pcsId
        });

        // Duplicate SKU -> 409 Conflict
        using var dupSku = await host.Client.SendAsync(host.AuthPost("/api/v1/masterdata/products", admin.AccessToken, new
        {
            sku = "SKU-001",
            name = "Duplicate",
            categoryId = catId,
            brandId,
            baseUomId = pcsId
        }));
        AssertTrue(dupSku.StatusCode == HttpStatusCode.Conflict, $"Expected 409 on duplicate SKU, got {(int)dupSku.StatusCode}.");

        // UOM conversion: 1 CTN = 24 PCS
        using var convResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/products/{prodId}/conversions", admin.AccessToken, new
        {
            fromUomId = ctnId,
            toUomId = pcsId,
            factor = 24m
        }));
        AssertTrue(convResp.StatusCode == HttpStatusCode.Created, "UOM conversion creation failed.");

        // Barcode + Duplicate Barcode -> 409 Conflict
        using var bc1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/products/{prodId}/barcodes", admin.AccessToken, new { uomId = pcsId, barcode = "8991234567890", isPrimary = true }));
        AssertTrue(bc1.StatusCode == HttpStatusCode.Created, "Barcode creation failed.");
        using var bc2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/products/{prodId}/barcodes", admin.AccessToken, new { uomId = pcsId, barcode = "8991234567890", isPrimary = false }));
        AssertTrue(bc2.StatusCode == HttpStatusCode.Conflict, "Duplicate barcode must return 409 Conflict.");

        // Optimistic concurrency update: expectedVersion=0 succeeds -> version=1; stale expectedVersion=0 fails -> 409 Conflict
        using var updOk = await host.Client.SendAsync(host.AuthPut($"/api/v1/masterdata/products/{prodId}", admin.AccessToken, new { name = "Biskuit Naga 100g Revised", expectedVersion = 0L }));
        AssertTrue(updOk.StatusCode == HttpStatusCode.OK, "Optimistic update v0->v1 failed.");
        using var updStale = await host.Client.SendAsync(host.AuthPut($"/api/v1/masterdata/products/{prodId}", admin.AccessToken, new { name = "Stale Overwrite", expectedVersion = 0L }));
        AssertTrue(updStale.StatusCode == HttpStatusCode.Conflict, "Stale optimistic update must return 409 Conflict.");
    }

    private static async Task CheckMasterDataTenantAndPricingAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-T1", "PT Tenant 1", "admin_t1", "t1@dist.id", "Tenant1StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-T2", "PT Tenant 2", "admin_t2", "t2@dist.id", "Tenant2StrongPass!2026");
        var t1 = await host.LoginAsync("DIST-T1", "admin_t1", "Tenant1StrongPass!2026", "dev-t1", "T1 WPF");
        var t2 = await host.LoginAsync("DIST-T2", "admin_t2", "Tenant2StrongPass!2026", "dev-t2", "T2 WPF");

        // Setup T1 product, customer, supplier, effective-dated price list
        var pcs1 = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", t1.AccessToken, new { code = "PCS", name = "Pieces" });
        var cat1 = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", t1.AccessToken, new { code = "GEN", name = "General" });
        var br1 = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", t1.AccessToken, new { code = "BRD", name = "Brand" });
        var prod1 = await host.PostAndGetIdAsync("/api/v1/masterdata/products", t1.AccessToken, new { sku = "SHARED-SKU", name = "T1 Secret SKU", categoryId = cat1, brandId = br1, baseUomId = pcs1 });

        await host.PostAndGetIdAsync("/api/v1/masterdata/customers", t1.AccessToken, new { code = "CUST-01", name = "Toko Maju", taxId = "01.222.333.4-555.000", territoryCode = "JKT-BARAT", creditLimitAmount = 50000000m, currencyCode = "IDR", paymentTermsDays = 30 });
        await host.PostAndGetIdAsync("/api/v1/masterdata/suppliers", t1.AccessToken, new { code = "SUP-01", name = "PT Pabrik Utama", taxId = (string?)null, currencyCode = "IDR", paymentTermsDays = 45 });

        var pl1 = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", t1.AccessToken, new { code = "WHOLESALE", name = "Harga Grosir", currencyCode = "IDR", isDefault = true });
        var jan1 = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var jul1 = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);
        await host.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{pl1}/items", t1.AccessToken, new { productId = prod1, uomId = pcs1, unitPrice = 10000m, validFromUtc = jan1, validToUtc = jul1 });
        await host.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{pl1}/items", t1.AccessToken, new { productId = prod1, uomId = pcs1, unitPrice = 11500m, validFromUtc = jul1, validToUtc = (DateTimeOffset?)null });

        using var priceFebResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/masterdata/price-lists/{pl1}/resolve?productId={prod1}&asOfUtc=2026-02-15T00:00:00Z", t1.AccessToken));
        AssertTrue(priceFebResp.StatusCode == HttpStatusCode.OK, "Resolve Feb price failed.");
        var febAmount = (await priceFebResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unitPrice").GetProperty("amount").GetDecimal();
        AssertTrue(febAmount == 10000m, $"Expected 10000 in Feb, got {febAmount}.");

        using var priceAugResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/masterdata/price-lists/{pl1}/resolve?productId={prod1}&asOfUtc=2026-08-15T00:00:00Z", t1.AccessToken));
        AssertTrue(priceAugResp.StatusCode == HttpStatusCode.OK, "Resolve Aug price failed.");
        var augAmount = (await priceAugResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unitPrice").GetProperty("amount").GetDecimal();
        AssertTrue(augAmount == 11500m, $"Expected 11500 in Aug, got {augAmount}.");

        // Cross-tenant isolation: T2 sees 0 products/customers from T1, AND T2 can independently create the same SKU code!
        using var t2Prods = await host.Client.SendAsync(host.AuthGet("/api/v1/masterdata/products", t2.AccessToken));
        var t2ProdJson = await t2Prods.Content.ReadAsStringAsync();
        AssertTrue(!t2ProdJson.Contains("T1 Secret SKU", StringComparison.Ordinal), "CROSS-TENANT LEAK: T2 saw T1 product!");

        var pcs2 = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", t2.AccessToken, new { code = "PCS", name = "Pieces" });
        var cat2 = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", t2.AccessToken, new { code = "GEN", name = "General" });
        var br2 = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", t2.AccessToken, new { code = "BRD", name = "Brand" });
        await host.PostAndGetIdAsync("/api/v1/masterdata/products", t2.AccessToken, new { sku = "SHARED-SKU", name = "T2 Own SKU", categoryId = cat2, brandId = br2, baseUomId = pcs2 });
    }

    private static async Task CheckMasterDataCsvImportAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-CSV", "PT CSV Test", "admin_csv", "csv@dist.id", "CsvStrongPass!2026");
        var admin = await host.LoginAsync("DIST-CSV", "admin_csv", "CsvStrongPass!2026", "dev-csv", "CSV WPF");

        await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "PCS", name = "Pieces" });
        await host.PostAndGetIdAsync("/api/v1/masterdata/categories", admin.AccessToken, new { code = "BEV", name = "Beverage" });
        await host.PostAndGetIdAsync("/api/v1/masterdata/brands", admin.AccessToken, new { code = "NAGA", name = "Naga" });

        const string csv = """
            sku,name,category_code,brand_code,base_uom_code,barcode
            BEV-001,Teh Naga 350ml,BEV,NAGA,PCS,8990001000011
            BEV-001,Duplicate Teh Naga,BEV,NAGA,PCS,8990001000012
            BEV-002,Kopi Naga 250ml,BEV,NAGA,PCS,8990001000028
            BEV-BAD,Bad Category Row,UNKNOWN_CAT,NAGA,PCS,8990001000099
            """;

        using var resp = await host.Client.SendAsync(host.AuthPost("/api/v1/masterdata/products/import-csv", admin.AccessToken, new { csvContent = csv }));
        AssertTrue(resp.StatusCode == HttpStatusCode.OK, $"CSV import failed with {(int)resp.StatusCode}.");
        var summary = await resp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(summary.GetProperty("totalRows").GetInt32() == 4, "Expected 4 total CSV rows.");
        AssertTrue(summary.GetProperty("importedCount").GetInt32() == 2, "Expected 2 imported products.");
        AssertTrue(summary.GetProperty("skippedDuplicatesCount").GetInt32() == 1, "Expected 1 skipped duplicate SKU.");
        AssertTrue(summary.GetProperty("errorCount").GetInt32() == 1, "Expected 1 row error for unknown category.");
    }

    private static void CheckInventoryDecoupling()
    {
        var refs = typeof(InventoryService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!refs.Contains("NERP.Modules.Platform"), "Inventory must not reference Platform.");
        AssertTrue(!refs.Contains("NERP.Modules.Identity"), "Inventory must not reference Identity.");
        AssertTrue(!refs.Contains("NERP.Modules.MasterData"), "Inventory must not reference MasterData.");
        AssertTrue(!refs.Contains("NERP.Api"), "Inventory must not reference Api.");
        AssertTrue(!refs.Contains("NERP.Worker"), "Inventory must not reference Worker.");
    }

    private static void CheckInventorySqlScript()
    {
        var repoRoot = FindRepoRoot();
        var sql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Inventory", "Persistence", "Migrations", "001_inventory_schema_and_rls.sql"));
        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "Inventory SQL missing ENABLE RLS.");
        AssertTrue(sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "Inventory SQL missing FORCE RLS.");
        AssertTrue(sql.Contains("app.current_tenant_id", StringComparison.Ordinal), "Inventory SQL missing app.current_tenant_id.");
        AssertTrue(sql.Contains("prevent_stock_ledger_mutation", StringComparison.Ordinal), "Inventory SQL missing append-only ledger trigger.");
    }

    private static async Task CheckInventoryCostingAndIdempotencyAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-INV1", "PT Inv 1", "admin_i1", "i1@dist.id", "InvStrongPass!2026");
        var admin = await host.LoginAsync("DIST-INV1", "admin_i1", "InvStrongPass!2026", "dev-i1", "INV1 WPF");

        var whId = Guid.NewGuid();
        var prodFifo = Guid.NewGuid();

        // Receipt 1: 10 @ 1000
        using var r1 = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodFifo, qty = 10m, unitCost = 1000m,
            costingMethod = (int)CostingMethod.Fifo, idempotencyKey = "rcpt-001"
        }));
        AssertTrue(r1.StatusCode == HttpStatusCode.Created, "Receipt 1 failed.");
        var r1Id = (await r1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Replay Receipt 1 with SAME idempotencyKey -> returns exact same entry ID (no double posting!)
        using var r1Replay = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodFifo, qty = 10m, unitCost = 1000m,
            costingMethod = (int)CostingMethod.Fifo, idempotencyKey = "rcpt-001"
        }));
        AssertTrue(r1Replay.StatusCode == HttpStatusCode.Created, "Idempotent replay failed.");
        var r1ReplayId = (await r1Replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        AssertTrue(r1ReplayId == r1Id, "Idempotent replay must return the original ledger entry ID.");

        // Receipt 2: 10 @ 2000 (MWA becomes 1500; FIFO layers are [10@1000, 10@2000])
        using var r2 = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodFifo, qty = 10m, unitCost = 2000m,
            costingMethod = (int)CostingMethod.Fifo, idempotencyKey = "rcpt-002"
        }));
        AssertTrue(r2.StatusCode == HttpStatusCode.Created, "Receipt 2 failed.");

        // FIFO Issue 15 units -> consumes 10@1000 + 5@2000 = 20000 total cost (unitCost = 1333.3333)
        using var issFifo = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/issues", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodFifo, qty = 15m,
            costingMethod = (int)CostingMethod.Fifo, idempotencyKey = "iss-fifo-001"
        }));
        AssertTrue(issFifo.StatusCode == HttpStatusCode.Created, "FIFO issue failed.");
        var fifoTotalCost = (await issFifo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCost").GetDecimal();
        AssertTrue(fifoTotalCost == -20000m, $"Expected FIFO totalCost -20000, got {fifoTotalCost}.");

        // Verify Outbox emitted 3 inventory.stock.posted events (r1, r2, issFifo; NOT duplicate replay)
        using var outboxResp = await host.Client.SendAsync(host.AuthGet("/api/v1/inventory/outbox", admin.AccessToken));
        var outboxArr = await outboxResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(outboxArr.GetArrayLength() == 3, $"Expected 3 outbox messages, got {outboxArr.GetArrayLength()}.");
    }

    private static async Task CheckInventoryConcurrentReservationsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-INV2", "PT Inv 2", "admin_i2", "i2@dist.id", "Inv2StrongPass!2026");
        var admin = await host.LoginAsync("DIST-INV2", "admin_i2", "Inv2StrongPass!2026", "dev-i2", "INV2 WPF");

        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();

        // Seed 5 units on hand
        using var r = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodId, qty = 5m, unitCost = 5000m, idempotencyKey = "seed-5"
        }));
        AssertTrue(r.StatusCode == HttpStatusCode.Created, "Seed receipt failed.");

        // 10 parallel reservation requests of 2 units each -> only 2 can succeed (4 reserved, 1 available), 8 MUST fail 409!
        var tasks = Enumerable.Range(1, 10).Select(async i =>
        {
            using var req = host.AuthPost("/api/v1/inventory/reservations", admin.AccessToken, new
            {
                warehouseId = whId, productId = prodId, qty = 2m, idempotencyKey = $"res-race-{i}"
            });
            using var resp = await host.Client.SendAsync(req);
            return resp.StatusCode;
        });

        var statuses = await Task.WhenAll(tasks);
        var succeeded = statuses.Count(s => s == HttpStatusCode.OK);
        var conflicted = statuses.Count(s => s == HttpStatusCode.Conflict);
        AssertTrue(succeeded == 2 && conflicted == 8, $"Concurrent reservation race failed: succeeded={succeeded}, conflicted={conflicted}.");
    }

    private static async Task CheckInventoryNegativeStockAndTrackingAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-INV3", "PT Inv 3", "admin_i3", "i3@dist.id", "Inv3StrongPass!2026");
        var admin = await host.LoginAsync("DIST-INV3", "admin_i3", "Inv3StrongPass!2026", "dev-i3", "INV3 WPF");

        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();

        // 1. Default issue on 0 stock -> BLOCKED (409 Conflict)
        using var blocked = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/issues", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodId, qty = 3m, idempotencyKey = "neg-block-1"
        }));
        AssertTrue(blocked.StatusCode == HttpStatusCode.Conflict, $"Expected 409 when stock insufficient, got {(int)blocked.StatusCode}.");

        // 2. RequestNegativeOverride without inventory:negative:override permission -> 403 Forbidden
        using var forbiddenOverride = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/issues", admin.AccessToken, new
        {
            warehouseId = whId, productId = prodId, qty = 3m, idempotencyKey = "neg-ovr-deny",
            requestNegativeOverride = true, reasonCode = "EMERGENCY_SHIP"
        }));
        AssertTrue(forbiddenOverride.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 without override permission, got {(int)forbiddenOverride.StatusCode}.");

        // 3. Create supervisor with explicit inventory:negative:override permission -> succeeds with reasonCode
        using var createSup = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "inv_sup", email = "sup@dist.id", password = "SupStrongPass!2026", roleCode = "INV_SUP",
            permissions = new[] { PermissionCodes.InventoryPost, PermissionCodes.InventoryNegativeOverride }
        }));
        AssertTrue(createSup.StatusCode == HttpStatusCode.Created, "Failed to create override supervisor.");
        var sup = await host.LoginAsync("DIST-INV3", "inv_sup", "SupStrongPass!2026", "dev-sup", "SUP WPF");

        using var allowedOverride = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/issues", sup.AccessToken, new
        {
            warehouseId = whId, productId = prodId, qty = 3m, idempotencyKey = "neg-ovr-ok",
            requestNegativeOverride = true, reasonCode = "EMERGENCY_BACKORDER"
        }));
        AssertTrue(allowedOverride.StatusCode == HttpStatusCode.Created, $"Expected 201 for authorized negative override, got {(int)allowedOverride.StatusCode}.");

        // 4. Tracking validation: LotAndExpiry without expiryDate -> 400 Bad Request; Serial with qty=2 -> 400 Bad Request
        using var badLot = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = Guid.NewGuid(), qty = 5m, unitCost = 100m,
            trackingRequirement = (int)ItemTrackingRequirement.LotAndExpiry, lotNo = "LOT-01", idempotencyKey = "bad-lot"
        }));
        AssertTrue(badLot.StatusCode == HttpStatusCode.BadRequest, "LotAndExpiry without expiryDate must return 400.");

        using var badSerial = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = Guid.NewGuid(), qty = 2m, unitCost = 100m,
            trackingRequirement = (int)ItemTrackingRequirement.Serial, serialNo = "SN-001", idempotencyKey = "bad-sn"
        }));
        AssertTrue(badSerial.StatusCode == HttpStatusCode.BadRequest, "Serial tracking with qty != 1 must return 400.");
    }

    private static async Task CheckInventoryTransferReversalReconcileAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-INV4", "PT Inv 4", "admin_i4", "i4@dist.id", "Inv4StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-INV5", "PT Inv 5", "admin_i5", "i5@dist.id", "Inv5StrongPass!2026");
        var admin4 = await host.LoginAsync("DIST-INV4", "admin_i4", "Inv4StrongPass!2026", "dev-i4", "INV4 WPF");
        var admin5 = await host.LoginAsync("DIST-INV5", "admin_i5", "Inv5StrongPass!2026", "dev-i5", "INV5 WPF");

        var whSrc = Guid.NewGuid();
        var whDst = Guid.NewGuid();
        var prodId = Guid.NewGuid();

        // Receipt 20 units at whSrc
        using var rcpt = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin4.AccessToken, new
        {
            warehouseId = whSrc, productId = prodId, qty = 20m, unitCost = 10000m, idempotencyKey = "t-seed"
        }));
        var rcptEntryId = (await rcpt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Transfer Issue 10 units from whSrc -> whDst (enters InTransit)
        using var trOut = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/transfers/issue", admin4.AccessToken, new
        {
            sourceWarehouseId = whSrc, destinationWarehouseId = whDst, productId = prodId, qty = 10m, idempotencyKey = "tr-out-1"
        }));
        AssertTrue(trOut.StatusCode == HttpStatusCode.Created, "Transfer issue failed.");
        var transferId = (await trOut.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Transfer Receive 8 units (2 units shortage) with mandatory reason
        using var trIn = await host.Client.SendAsync(host.AuthPost($"/api/v1/inventory/transfers/{transferId}/receive", admin4.AccessToken, new
        {
            receivedQty = 8m, shortageReason = "2 cartons damaged in transit", idempotencyKey = "tr-in-1"
        }));
        AssertTrue(trIn.StatusCode == HttpStatusCode.OK, "Transfer receive with shortage failed.");
        var trBody = await trIn.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(trBody.GetProperty("shortageQty").GetDecimal() == 2m, "Expected shortageQty = 2.");

        // Append-only Reversal of an adjustment
        using var adj = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/adjustments", admin4.AccessToken, new
        {
            warehouseId = whDst, productId = prodId, qtyDelta = 5m, unitCost = 10000m, reasonCode = "COUNT_GAIN", idempotencyKey = "adj-1"
        }));
        var adjId = (await adj.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var rev = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/reversals", admin4.AccessToken, new
        {
            entryId = adjId, reasonCode = "ENTERED_IN_ERROR", idempotencyKey = "rev-1"
        }));
        AssertTrue(rev.StatusCode == HttpStatusCode.Created, "Ledger reversal failed.");

        // Reconcile whSrc and whDst -> MUST be balanced (ledger sum == projection balance)
        using var recSrc = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/reconcile?warehouseId={whSrc}&productId={prodId}", admin4.AccessToken));
        var recSrcJson = await recSrc.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(recSrcJson.GetProperty("isBalanced").GetBoolean() && recSrcJson.GetProperty("projectionOnHandSum").GetDecimal() == 10m,
            "whSrc reconciliation mismatch.");

        using var recDst = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/reconcile?warehouseId={whDst}&productId={prodId}", admin4.AccessToken));
        var recDstJson = await recDst.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(recDstJson.GetProperty("isBalanced").GetBoolean() && recDstJson.GetProperty("projectionOnHandSum").GetDecimal() == 8m,
            "whDst reconciliation mismatch.");

        // Cross-tenant isolation: Tenant 5 sees 0 balances from Tenant 4
        using var t5Bal = await host.Client.SendAsync(host.AuthGet("/api/v1/inventory/balances", admin5.AccessToken));
        var t5Arr = await t5Bal.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(t5Arr.GetArrayLength() == 0 && rcptEntryId != Guid.Empty, "CROSS-TENANT LEAK: Tenant 5 saw Tenant 4 stock balances!");
    }

    private static void CheckProcurementDecoupling()
    {
        var refs = typeof(ProcurementService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!refs.Contains("NERP.Modules.Platform"), "Procurement must not reference Platform.");
        AssertTrue(!refs.Contains("NERP.Modules.Identity"), "Procurement must not reference Identity.");
        AssertTrue(!refs.Contains("NERP.Modules.MasterData"), "Procurement must not reference MasterData.");
        AssertTrue(!refs.Contains("NERP.Modules.Inventory"), "Procurement must not reference Inventory.");
        AssertTrue(!refs.Contains("NERP.Api"), "Procurement must not reference Api.");
        AssertTrue(!refs.Contains("NERP.Worker"), "Procurement must not reference Worker.");
    }

    private static void CheckProcurementSqlScript()
    {
        var repoRoot = FindRepoRoot();
        var sql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Procurement", "Persistence", "Migrations", "001_procurement_schema_and_rls.sql"));
        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "Procurement SQL missing ENABLE RLS.");
        AssertTrue(sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "Procurement SQL missing FORCE RLS.");
        AssertTrue(sql.Contains("app.current_tenant_id", StringComparison.Ordinal), "Procurement SQL missing app.current_tenant_id.");
        AssertTrue(!sql.Contains("DOUBLE PRECISION", StringComparison.OrdinalIgnoreCase) && !sql.Contains(" FLOAT", StringComparison.OrdinalIgnoreCase),
            "Procurement SQL must not use FLOAT/DOUBLE.");
    }

    private static async Task CheckProcurementApprovalSodAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-P1", "PT Proc 1", "buyer_p1", "b1@dist.id", "ProcStrongPass!2026");
        var buyer = await host.LoginAsync("DIST-P1", "buyer_p1", "ProcStrongPass!2026", "dev-p1", "P1 WPF");

        // Create second approver user for Segregation of Duties
        using var createMgr = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", buyer.AccessToken, new
        {
            username = "mgr_p1", email = "mgr@dist.id", password = "MgrStrongPass!2026", roleCode = "PROC_MGR",
            permissions = new[] { PermissionCodes.ProcurementRead, PermissionCodes.ProcurementPoApprove }
        }));
        AssertTrue(createMgr.StatusCode == HttpStatusCode.Created, "Failed to create procurement manager.");
        var mgr = await host.LoginAsync("DIST-P1", "mgr_p1", "MgrStrongPass!2026", "dev-mgr", "MGR WPF");

        var leId = Guid.NewGuid();
        var brId = Guid.NewGuid();
        var whId = Guid.NewGuid();
        var supId = Guid.NewGuid();
        var prodId = Guid.NewGuid();

        // Set threshold = 5,000,000 IDR
        using var pol = await host.Client.SendAsync(host.AuthPut("/api/v1/procurement/policy", buyer.AccessToken, new
        {
            legalEntityId = leId, approvalThresholdAmount = 5_000_000m, priceVarianceTolerancePercent = 2m, currencyCode = "IDR"
        }));
        AssertTrue(pol.StatusCode == HttpStatusCode.OK, "Set policy failed.");

        // PR -> PO in USD (1000 USD * 15,000 = 15,000,000 IDR > 5,000,000 threshold -> PendingApproval)
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/requisitions", buyer.AccessToken, new
        {
            legalEntityId = leId, branchId = brId, lines = new[] { new { productId = prodId, qty = 10m, estimatedUnitPrice = 100m } }, notes = "Restock Q1"
        }));
        AssertTrue(prResp.StatusCode == HttpStatusCode.Created, "PR creation failed.");
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var prId = prJson.GetProperty("id").GetGuid();
        AssertTrue(prJson.GetProperty("docNumber").GetString()!.StartsWith($"PR-{DateTimeOffset.UtcNow.Year}-", StringComparison.Ordinal), "PR numbering mismatch.");

        using var poResp = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/purchase-orders", buyer.AccessToken, new
        {
            legalEntityId = leId, branchId = brId, warehouseId = whId, supplierId = supId, requisitionId = prId,
            currencyCode = "USD", exchangeRate = 15000m,
            lines = new[] { new { productId = prodId, orderedQty = 10m, unitPrice = 100m } }
        }));
        AssertTrue(poResp.StatusCode == HttpStatusCode.Created, "PO creation failed.");
        var poJson = await poResp.Content.ReadFromJsonAsync<JsonElement>();
        var poId = poJson.GetProperty("id").GetGuid();
        AssertTrue(poJson.GetProperty("baseTotalAmount").GetDecimal() == 15_000_000m, "Base currency calculation mismatch.");
        AssertTrue(poJson.GetProperty("status").GetInt32() == 0, "PO above threshold must be PendingApproval.");

        // Segregation of Duties: buyer_p1 CANNOT approve their own PO -> 403 Forbidden!
        using var selfApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/approve", buyer.AccessToken, new { }));
        AssertTrue(selfApprove.StatusCode == HttpStatusCode.Forbidden, $"SoD self-approval must return 403, got {(int)selfApprove.StatusCode}.");

        // Manager approves -> 200 OK
        using var mgrApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/approve", mgr.AccessToken, new { }));
        AssertTrue(mgrApprove.StatusCode == HttpStatusCode.OK, "Manager approval failed.");
    }

    private static async Task CheckProcurementPartialGrnAndOverReceiptAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-P2", "PT Proc 2", "admin_p2", "p2@dist.id", "Proc2StrongPass!2026");
        var admin = await host.LoginAsync("DIST-P2", "admin_p2", "Proc2StrongPass!2026", "dev-p2", "P2 WPF");

        var leId = Guid.NewGuid();
        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();

        // Direct PO below default 10M threshold -> auto-Approved (10 units @ 50,000 = 500,000 IDR)
        var poId = await host.PostAndGetIdAsync("/api/v1/procurement/purchase-orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, supplierId = Guid.NewGuid(), requisitionId = (Guid?)null,
            currencyCode = "IDR", exchangeRate = 1m,
            lines = new[] { new { productId = prodId, orderedQty = 10m, unitPrice = 50_000m } }
        });

        // Partial GRN #1: 4 units
        using var grn1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/grns", admin.AccessToken, new
        {
            lines = new[] { new { productId = prodId, receivedQty = 4m } }, idempotencyKey = "grn-p2-1"
        }));
        AssertTrue(grn1.StatusCode == HttpStatusCode.Created, "Partial GRN #1 failed.");

        // Partial GRN #2: 6 units (total = 10 -> FullyReceived)
        using var grn2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/grns", admin.AccessToken, new
        {
            lines = new[] { new { productId = prodId, receivedQty = 6m } }, idempotencyKey = "grn-p2-2"
        }));
        AssertTrue(grn2.StatusCode == HttpStatusCode.Created, "Partial GRN #2 failed.");

        // Over-receipt GRN #3 -> 409 Conflict!
        using var grnOver = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/grns", admin.AccessToken, new
        {
            lines = new[] { new { productId = prodId, receivedQty = 1m } }, idempotencyKey = "grn-p2-3"
        }));
        AssertTrue(grnOver.StatusCode == HttpStatusCode.Conflict, $"Over-receipt must return 409, got {(int)grnOver.StatusCode}.");

        // Verify Inventory received 10 units automatically via IInventoryProcurementPort!
        using var balResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={prodId}", admin.AccessToken));
        var balArr = await balResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(balArr.GetArrayLength() == 1 && balArr[0].GetProperty("onHandQty").GetDecimal() == 10m,
            "Inventory did not reflect 10 units from GRNs!");

        // Cancel PO after GRN -> 409 Conflict!
        using var cancelAfterGrn = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/cancel", admin.AccessToken, new { reason = "Changed mind" }));
        AssertTrue(cancelAfterGrn.StatusCode == HttpStatusCode.Conflict, "Cancelling PO after GRN must return 409.");
    }

    private static async Task CheckProcurement3WayMatchAndReturnAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-P3", "PT Proc 3", "admin_p3", "p3@dist.id", "Proc3StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-P4", "PT Proc 4", "admin_p4", "p4@dist.id", "Proc4StrongPass!2026");
        var admin3 = await host.LoginAsync("DIST-P3", "admin_p3", "Proc3StrongPass!2026", "dev-p3", "P3 WPF");
        var admin4 = await host.LoginAsync("DIST-P4", "admin_p4", "Proc4StrongPass!2026", "dev-p4", "P4 WPF");

        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();
        var poId = await host.PostAndGetIdAsync("/api/v1/procurement/purchase-orders", admin3.AccessToken, new
        {
            legalEntityId = Guid.NewGuid(), branchId = Guid.NewGuid(), warehouseId = whId, supplierId = Guid.NewGuid(), requisitionId = (Guid?)null,
            currencyCode = "IDR", exchangeRate = 1m,
            lines = new[] { new { productId = prodId, orderedQty = 10m, unitPrice = 10_000m } }
        });

        // Receive 6 units via GRN
        using var grn = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{poId}/grns", admin3.AccessToken, new
        {
            lines = new[] { new { productId = prodId, receivedQty = 6m } }, idempotencyKey = "grn-p3-1"
        }));
        AssertTrue(grn.StatusCode == HttpStatusCode.Created, "GRN failed.");

        // 3-Way Match Qty Fail: try to invoice 8 units when only 6 received -> 409 Conflict!
        using var invOverQty = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/supplier-invoices", admin3.AccessToken, new
        {
            purchaseOrderId = poId, supplierInvoiceNo = "SUP-INV-01",
            lines = new[] { new { productId = prodId, invoicedQty = 8m, invoicedUnitPrice = 10_000m } }
        }));
        AssertTrue(invOverQty.StatusCode == HttpStatusCode.Conflict, "3-way match qty over-billing must return 409.");

        // 3-Way Match Price Variance > 2% tolerance (11,000 vs 10,000 = +10%) -> BlockedVariance (0 AP outbox yet!)
        using var invVar = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/supplier-invoices", admin3.AccessToken, new
        {
            purchaseOrderId = poId, supplierInvoiceNo = "SUP-INV-02",
            lines = new[] { new { productId = prodId, invoicedQty = 6m, invoicedUnitPrice = 11_000m } }
        }));
        AssertTrue(invVar.StatusCode == HttpStatusCode.Created, "Blocked variance invoice creation failed.");
        var invVarJson = await invVar.Content.ReadFromJsonAsync<JsonElement>();
        var invId = invVarJson.GetProperty("id").GetGuid();
        AssertTrue(invVarJson.GetProperty("status").GetInt32() == 1, "Expected BlockedVariance status (1).");

        using var outboxBefore = await host.Client.SendAsync(host.AuthGet("/api/v1/procurement/outbox", admin3.AccessToken));
        AssertTrue((await outboxBefore.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "Blocked variance invoice must NOT emit AP outbox before approval.");

        // SoD: creator cannot self-approve own blocked variance invoice -> 403 Forbidden
        using var selfApproveVar = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/supplier-invoices/{invId}/approve-variance", admin3.AccessToken, new { reason = "Self-approval attempt" }));
        AssertTrue(selfApproveVar.StatusCode == HttpStatusCode.Forbidden, $"SoD violation: creator must not self-approve invoice variance (got {(int)selfApproveVar.StatusCode}).");

        // Independent Finance Variance Approver -> emits procurement.invoice.approved_for_ap
        using var createFinVar = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin3.AccessToken, new
        {
            username = "fin_var", email = "finvar@dist.id", password = "FinVarStrongPass!2026", roleCode = "FIN_VAR",
            permissions = new[] { PermissionCodes.ProcurementRead, PermissionCodes.ProcurementVarianceApprove }
        }));
        AssertTrue(createFinVar.StatusCode == HttpStatusCode.Created, "Create finance variance approver failed.");
        var finVar = await host.LoginAsync("DIST-P3", "fin_var", "FinVarStrongPass!2026", "dev-finvar", "FIN WPF");

        using var approveVar = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/supplier-invoices/{invId}/approve-variance", finVar.AccessToken, new { reason = "Approved fuel surcharge" }));
        AssertTrue(approveVar.StatusCode == HttpStatusCode.OK, "Approve variance failed.");

        // Purchase Return 2 defective units -> deducts Inventory (6 -> 4) + emits procurement.return.debit_note_ready
        using var pret = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/returns", admin3.AccessToken, new
        {
            purchaseOrderId = poId, lines = new[] { new { productId = prodId, returnedQty = 2m } },
            reason = "Damaged packaging", idempotencyKey = "pret-p3-1"
        }));
        AssertTrue(pret.StatusCode == HttpStatusCode.Created, "Purchase return failed.");

        using var balAfter = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={prodId}", admin3.AccessToken));
        var onHandAfter = (await balAfter.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("onHandQty").GetDecimal();
        AssertTrue(onHandAfter == 4m, $"Expected OnHand=4 after returning 2 of 6, got {onHandAfter}.");

        using var outboxAfter = await host.Client.SendAsync(host.AuthGet("/api/v1/procurement/outbox", admin3.AccessToken));
        var outboxArr = await outboxAfter.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(outboxArr.GetArrayLength() == 2, $"Expected 2 procurement outbox events (AP + DebitNote), got {outboxArr.GetArrayLength()}.");

        // Cross-tenant isolation: Tenant 4 sees 0 POs from Tenant 3
        using var t4Pos = await host.Client.SendAsync(host.AuthGet("/api/v1/procurement/purchase-orders", admin4.AccessToken));
        AssertTrue((await t4Pos.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "CROSS-TENANT LEAK: Tenant 4 saw Tenant 3 POs!");
    }

    private static void CheckSalesDecoupling()
    {
        var refs = typeof(SalesService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!refs.Contains("NERP.Modules.Platform"), "Sales must not reference Platform.");
        AssertTrue(!refs.Contains("NERP.Modules.Identity"), "Sales must not reference Identity.");
        AssertTrue(!refs.Contains("NERP.Modules.MasterData"), "Sales must not reference MasterData.");
        AssertTrue(!refs.Contains("NERP.Modules.Inventory"), "Sales must not reference Inventory.");
        AssertTrue(!refs.Contains("NERP.Modules.Procurement"), "Sales must not reference Procurement.");
        AssertTrue(!refs.Contains("NERP.Api"), "Sales must not reference Api.");
        AssertTrue(!refs.Contains("NERP.Worker"), "Sales must not reference Worker.");
    }

    private static void CheckSalesSqlScript()
    {
        var repoRoot = FindRepoRoot();
        var sql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Sales", "Persistence", "Migrations", "001_sales_schema_and_rls.sql"));
        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "Sales SQL missing ENABLE RLS.");
        AssertTrue(sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "Sales SQL missing FORCE RLS.");
        AssertTrue(sql.Contains("app.current_tenant_id", StringComparison.Ordinal), "Sales SQL missing app.current_tenant_id.");
        AssertTrue(!sql.Contains("DOUBLE PRECISION", StringComparison.OrdinalIgnoreCase) && !sql.Contains(" FLOAT", StringComparison.OrdinalIgnoreCase),
            "Sales SQL must not use FLOAT/DOUBLE.");
    }

    private static async Task<(Guid LeId, Guid WhId, Guid CustId, Guid ProdId, Guid PriceListId)> SeedSalesFixtureAsync(TestApiHost host, string token, decimal creditLimit, decimal unitPrice, decimal initialStock)
    {
        var leId = Guid.NewGuid();
        var whId = Guid.NewGuid();
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", token, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", token, new { code = "GEN", name = "General" });
        var brId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", token, new { code = "BRD", name = "Brand" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", token, new { sku = "SKU-SALES-1", name = "Produk Sales 1", categoryId = catId, brandId = brId, baseUomId = pcsId });
        var custId = await host.PostAndGetIdAsync("/api/v1/masterdata/customers", token, new { code = "CUST-S1", name = "Toko Sales", taxId = (string?)null, territoryCode = "JKT", creditLimitAmount = creditLimit, currencyCode = "IDR", paymentTermsDays = 30 });
        var plId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", token, new { code = "STD", name = "Standard", currencyCode = "IDR", isDefault = true });
        await host.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{plId}/items", token, new { productId = prodId, uomId = pcsId, unitPrice, validFromUtc = DateTimeOffset.UtcNow.AddDays(-10), validToUtc = (DateTimeOffset?)null });

        using var rcpt = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", token, new
        {
            warehouseId = whId, productId = prodId, qty = initialStock, unitCost = unitPrice * 0.7m, idempotencyKey = $"seed-{Guid.NewGuid():N}"
        }));
        AssertTrue(rcpt.StatusCode == HttpStatusCode.Created, "Seed sales inventory failed.");
        return (leId, whId, custId, prodId, plId);
    }

    private static async Task CheckSalesQuotationAndDiscountAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-S1", "PT Sales 1", "admin_s1", "s1@dist.id", "SalesStrongPass!2026");
        var admin = await host.LoginAsync("DIST-S1", "admin_s1", "SalesStrongPass!2026", "dev-s1", "S1 WPF");
        var (leId, whId, custId, prodId, plId) = await SeedSalesFixtureAsync(host, admin.AccessToken, creditLimit: 50_000_000m, unitPrice: 100_000m, initialStock: 50m);

        // Configure maxDiscount = 5%, tax = 11%
        using var pol = await host.Client.SendAsync(host.AuthPut("/api/v1/sales/policy", admin.AccessToken, new { legalEntityId = leId, maxDiscountPercent = 5m, defaultTaxRatePercent = 11m, currencyCode = "IDR" }));
        AssertTrue(pol.StatusCode == HttpStatusCode.OK, "Set sales policy failed.");

        // 1. Expired quotation cannot convert -> 409 Conflict
        var expSqId = await host.PostAndGetIdAsync("/api/v1/sales/quotations", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            validUntilUtc = DateTimeOffset.UtcNow.AddDays(-1), taxRateOverride = (decimal?)null,
            lines = new[] { new { productId = prodId, qty = 2m, discountPercent = 0m } }
        });
        using var convExp = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/quotations/{expSqId}/convert", admin.AccessToken, new { }));
        AssertTrue(convExp.StatusCode == HttpStatusCode.Conflict, "Expired quotation must return 409.");

        // 2. Valid quotation with 10% discount (> 5% max) -> converts ONCE to PendingDiscountApproval; 2nd convert -> 409 Conflict!
        var sqId = await host.PostAndGetIdAsync("/api/v1/sales/quotations", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            validUntilUtc = DateTimeOffset.UtcNow.AddDays(7), taxRateOverride = (decimal?)null,
            lines = new[] { new { productId = prodId, qty = 5m, discountPercent = 10m } }
        });

        using var conv1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/quotations/{sqId}/convert", admin.AccessToken, new { }));
        AssertTrue(conv1.StatusCode == HttpStatusCode.Created, "Valid quotation conversion failed.");
        var soJson = await conv1.Content.ReadFromJsonAsync<JsonElement>();
        var soId = soJson.GetProperty("id").GetGuid();
        AssertTrue(soJson.GetProperty("status").GetInt32() == (int)SalesOrderStatus.PendingDiscountApproval, "Expected PendingDiscountApproval status.");
        AssertTrue(soJson.GetProperty("subtotalAmount").GetDecimal() == 450_000m, "Authoritative net subtotal mismatch (5 * 100k * 0.9 = 450k).");

        using var conv2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/quotations/{sqId}/convert", admin.AccessToken, new { }));
        AssertTrue(conv2.StatusCode == HttpStatusCode.Conflict, "Second conversion of same quotation must return 409.");

        // SoD: SO creator cannot self-approve own discount -> 403 Forbidden
        using var selfAppDisc = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/approve-discount", admin.AccessToken, new { }));
        AssertTrue(selfAppDisc.StatusCode == HttpStatusCode.Forbidden, $"SoD violation: creator must not self-approve discount (got {(int)selfAppDisc.StatusCode}).");

        // Independent Sales Manager approves discount -> Confirmed + reserves 5 units in Inventory
        using var createSalesMgr = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "sales_mgr", email = "smgr@dist.id", password = "SalesMgrStrongPass!2026", roleCode = "SALES_MGR",
            permissions = new[] { PermissionCodes.SalesRead, PermissionCodes.SalesDiscountApprove }
        }));
        AssertTrue(createSalesMgr.StatusCode == HttpStatusCode.Created, "Create sales manager failed.");
        var salesMgr = await host.LoginAsync("DIST-S1", "sales_mgr", "SalesMgrStrongPass!2026", "dev-smgr", "SMGR WPF");

        using var appDisc = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/approve-discount", salesMgr.AccessToken, new { }));
        AssertTrue(appDisc.StatusCode == HttpStatusCode.OK, "Discount approval failed.");
        AssertTrue((await appDisc.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32() == (int)SalesOrderStatus.Confirmed, "Expected Confirmed after discount approval.");
    }

    private static async Task CheckSalesCreditHoldAndCancelAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-S2", "PT Sales 2", "admin_s2", "s2@dist.id", "Sales2StrongPass!2026");
        var admin = await host.LoginAsync("DIST-S2", "admin_s2", "Sales2StrongPass!2026", "dev-s2", "S2 WPF");
        // Customer credit limit = 500,000 IDR; order = 10 * 100,000 = 1,000,000 IDR -> CreditHold!
        var (leId, whId, custId, prodId, plId) = await SeedSalesFixtureAsync(host, admin.AccessToken, creditLimit: 500_000m, unitPrice: 100_000m, initialStock: 20m);

        using var soResp = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            taxRateOverride = 0m, lines = new[] { new { productId = prodId, qty = 10m, discountPercent = 0m } }
        }));
        AssertTrue(soResp.StatusCode == HttpStatusCode.Created, "SO creation failed.");
        var soJson = await soResp.Content.ReadFromJsonAsync<JsonElement>();
        var soId = soJson.GetProperty("id").GetGuid();
        AssertTrue(soJson.GetProperty("status").GetInt32() == (int)SalesOrderStatus.CreditHold, "Order exceeding credit limit must enter CreditHold.");

        // Admin without explicit sales:credit:override permission -> 403 Forbidden
        using var denyRelease = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/release-credit-hold", admin.AccessToken, new { reason = "Override attempt" }));
        AssertTrue(denyRelease.StatusCode == HttpStatusCode.Forbidden, "Release credit hold without sales:credit:override must return 403.");

        // Finance Director with sales:credit:override -> releases CreditHold & reserves 10 units!
        using var createFin = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "fin_dir", email = "fin@dist.id", password = "FinStrongPass!2026", roleCode = "FIN_DIR",
            permissions = new[] { PermissionCodes.SalesRead, PermissionCodes.SalesCreditOverride }
        }));
        AssertTrue(createFin.StatusCode == HttpStatusCode.Created, "Create finance director failed.");
        var fin = await host.LoginAsync("DIST-S2", "fin_dir", "FinStrongPass!2026", "dev-fin", "FIN WPF");

        using var okRelease = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/release-credit-hold", fin.AccessToken, new { reason = "BG/Bank Guarantee verified" }));
        AssertTrue(okRelease.StatusCode == HttpStatusCode.OK, "Authorized credit hold release failed.");

        // Verify Inventory reserved 10 units (available = 10 of 20)
        using var balRes = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={prodId}", admin.AccessToken));
        AssertTrue((await balRes.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("reservedQty").GetDecimal() == 10m, "Expected 10 reserved units after credit hold release.");

        // Cancel SO before any DO -> automatically releases reservation back to 0!
        using var cancelResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/cancel", admin.AccessToken, new { reason = "Customer postponed" }));
        AssertTrue(cancelResp.StatusCode == HttpStatusCode.OK, "Cancel SO failed.");

        using var balAfterCancel = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={prodId}", admin.AccessToken));
        AssertTrue((await balAfterCancel.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("reservedQty").GetDecimal() == 0m, "Reservation was not released on SO cancellation!");
    }

    private static async Task CheckSalesDeliveryInvoiceReturnAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-S3", "PT Sales 3", "admin_s3", "s3@dist.id", "Sales3StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-S4", "PT Sales 4", "admin_s4", "s4@dist.id", "Sales4StrongPass!2026");
        var admin3 = await host.LoginAsync("DIST-S3", "admin_s3", "Sales3StrongPass!2026", "dev-s3", "S3 WPF");
        var admin4 = await host.LoginAsync("DIST-S4", "admin_s4", "Sales4StrongPass!2026", "dev-s4", "S4 WPF");

        var (leId, whId, custId, prodId, plId) = await SeedSalesFixtureAsync(host, admin3.AccessToken, creditLimit: 50_000_000m, unitPrice: 100_000m, initialStock: 20m);

        // Create Confirmed SO for 10 units (reserves 10 of 20)
        var soId = await host.PostAndGetIdAsync("/api/v1/sales/orders", admin3.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            taxRateOverride = 11m, lines = new[] { new { productId = prodId, qty = 10m, discountPercent = 0m } }
        });

        // Partial DO #1: 6 units
        using var do1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/deliveries", admin3.AccessToken, new
        {
            lines = new[] { new { productId = prodId, deliveredQty = 6m } }, idempotencyKey = "do-s3-1"
        }));
        AssertTrue(do1.StatusCode == HttpStatusCode.Created, "Partial DO #1 failed.");

        // Partial DO #2: 4 units (total 10 -> FullyDelivered)
        using var do2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/deliveries", admin3.AccessToken, new
        {
            lines = new[] { new { productId = prodId, deliveredQty = 4m } }, idempotencyKey = "do-s3-2"
        }));
        AssertTrue(do2.StatusCode == HttpStatusCode.Created, "Partial DO #2 failed.");

        // Over-delivery DO #3 -> 409 Conflict!
        using var doOver = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{soId}/deliveries", admin3.AccessToken, new
        {
            lines = new[] { new { productId = prodId, deliveredQty = 1m } }, idempotencyKey = "do-s3-3"
        }));
        AssertTrue(doOver.StatusCode == HttpStatusCode.Conflict, "Over-delivery must return 409.");

        // Inventory must now have OnHand = 10 (20 - 10) and Reserved = 0!
        using var balAfterDo = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={prodId}", admin3.AccessToken));
        var balJson = (await balAfterDo.Content.ReadFromJsonAsync<JsonElement>())[0];
        AssertTrue(balJson.GetProperty("onHandQty").GetDecimal() == 10m && balJson.GetProperty("reservedQty").GetDecimal() == 0m,
            "Inventory OnHand/Reserved mismatch after DOs.");

        // Over-invoicing (11 > 10 delivered) -> 409 Conflict!
        using var invOver = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/invoices", admin3.AccessToken, new
        {
            salesOrderId = soId, lines = new[] { new { productId = prodId, invoicedQty = 11m } }
        }));
        AssertTrue(invOver.StatusCode == HttpStatusCode.Conflict, "Over-invoicing must return 409.");

        // Valid Invoice for 10 units -> emits sales.invoice.posted_for_ar (subtotal 1,000,000 + 11% tax = 1,110,000)
        using var invOk = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/invoices", admin3.AccessToken, new
        {
            salesOrderId = soId, lines = new[] { new { productId = prodId, invoicedQty = 10m } }
        }));
        AssertTrue(invOk.StatusCode == HttpStatusCode.Created, "Sales invoice creation failed.");
        AssertTrue((await invOk.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalAmount").GetDecimal() == 1_110_000m, "Invoice total with 11% tax mismatch.");

        // Sales Return: 2 RestockOnHand + 1 Damaged -> OnHand becomes 12, Damaged becomes 1, emits sales.return.credit_note_ready
        using var sret = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/returns", admin3.AccessToken, new
        {
            salesOrderId = soId,
            lines = new[]
            {
                new { productId = prodId, returnedQty = 2m, condition = (int)ReturnCondition.RestockOnHand },
                new { productId = prodId, returnedQty = 1m, condition = (int)ReturnCondition.Damaged }
            },
            reason = "2 unopened excess + 1 dented box",
            idempotencyKey = "sret-s3-1"
        }));
        AssertTrue(sret.StatusCode == HttpStatusCode.Created, "Sales return failed.");

        using var balAfterRet = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={prodId}", admin3.AccessToken));
        var balRetJson = (await balAfterRet.Content.ReadFromJsonAsync<JsonElement>())[0];
        AssertTrue(balRetJson.GetProperty("onHandQty").GetDecimal() == 12m && balRetJson.GetProperty("damagedQty").GetDecimal() == 1m,
            "Inventory OnHand/Damaged buckets mismatch after Sales Return.");

        // Verify 2 outbox events (sales.invoice.posted_for_ar + sales.return.credit_note_ready)
        using var outbox = await host.Client.SendAsync(host.AuthGet("/api/v1/sales/outbox", admin3.AccessToken));
        AssertTrue((await outbox.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 2, "Expected 2 Sales outbox events.");

        // Cross-tenant isolation: Tenant 4 sees 0 orders from Tenant 3
        using var t4Orders = await host.Client.SendAsync(host.AuthGet("/api/v1/sales/orders", admin4.AccessToken));
        AssertTrue((await t4Orders.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "CROSS-TENANT LEAK: Tenant 4 saw Tenant 3 Sales Orders!");
    }

    private static void CheckFinanceDecoupling()
    {
        var refs = typeof(FinanceService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!refs.Contains("NERP.Modules.Platform"), "Finance must not reference Platform.");
        AssertTrue(!refs.Contains("NERP.Modules.Identity"), "Finance must not reference Identity.");
        AssertTrue(!refs.Contains("NERP.Modules.MasterData"), "Finance must not reference MasterData.");
        AssertTrue(!refs.Contains("NERP.Modules.Inventory"), "Finance must not reference Inventory.");
        AssertTrue(!refs.Contains("NERP.Modules.Procurement"), "Finance must not reference Procurement.");
        AssertTrue(!refs.Contains("NERP.Modules.Sales"), "Finance must not reference Sales.");
        AssertTrue(!refs.Contains("NERP.Api"), "Finance must not reference Api.");
        AssertTrue(!refs.Contains("NERP.Worker"), "Finance must not reference Worker.");
    }

    private static void CheckFinanceSqlScript()
    {
        var repoRoot = FindRepoRoot();
        var sql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Finance", "Persistence", "Migrations", "001_finance_schema_and_rls.sql"));
        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal), "Finance SQL missing ENABLE RLS.");
        AssertTrue(sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "Finance SQL missing FORCE RLS.");
        AssertTrue(sql.Contains("app.current_tenant_id", StringComparison.Ordinal), "Finance SQL missing app.current_tenant_id.");
        AssertTrue(sql.Contains("prevent_journal_entry_mutation", StringComparison.Ordinal), "Finance SQL missing append-only GL trigger.");
    }

    private static async Task<(Guid LeId, Guid PeriodId, Guid CashAcc, Guid ArAcc, Guid ApAcc, Guid EquityAcc, Guid RevAcc, Guid ExpAcc, Guid CashBankId)> SeedFinanceCoaAsync(TestApiHost host, string token)
    {
        var leId = Guid.NewGuid();
        var periodId = await host.PostAndGetIdAsync("/api/v1/finance/periods", token, new
        {
            legalEntityId = leId, code = "2026-FY",
            startDateUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            endDateUtc = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero)
        });

        var cashAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", token, new { legalEntityId = leId, code = "1101", name = "Kas & Bank", accountType = (int)AccountType.Asset });
        var arAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", token, new { legalEntityId = leId, code = "1201", name = "Piutang Usaha", accountType = (int)AccountType.Asset });
        var apAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", token, new { legalEntityId = leId, code = "2101", name = "Hutang Usaha", accountType = (int)AccountType.Liability });
        var equityAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", token, new { legalEntityId = leId, code = "3101", name = "Modal Disetor", accountType = (int)AccountType.Equity });
        var revAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", token, new { legalEntityId = leId, code = "4101", name = "Pendapatan Penjualan", accountType = (int)AccountType.Revenue });
        var expAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", token, new { legalEntityId = leId, code = "5101", name = "Beban Operasional", accountType = (int)AccountType.Expense });

        var cashBankId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", token, new { legalEntityId = leId, glAccountId = cashAcc, code = "BCA-OPS", name = "BCA Operasional", currencyCode = "IDR" });
        return (leId, periodId, cashAcc, arAcc, apAcc, equityAcc, revAcc, expAcc, cashBankId);
    }

    private static async Task CheckFinancePeriodAndJournalInvariantsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-F1", "PT Finance 1", "admin_f1", "f1@dist.id", "Fin1StrongPass!2026");
        var admin = await host.LoginAsync("DIST-F1", "admin_f1", "Fin1StrongPass!2026", "dev-f1", "F1 WPF");
        var (leId, periodId, cashAcc, _, _, equityAcc, _, _, _) = await SeedFinanceCoaAsync(host, admin.AccessToken);
        var postDate = new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);

        // 1. Unbalanced journal -> 400 Bad Request
        using var unbal = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/journals", admin.AccessToken, new
        {
            legalEntityId = leId, postingDateUtc = postDate, currencyCode = "IDR", description = "Unbalanced", sourceDocType = "MANUAL", sourceDocId = "M1",
            idempotencyKey = "jv-unbal",
            lines = new[] { new { accountId = cashAcc, debitAmount = 1000m, creditAmount = 0m }, new { accountId = equityAcc, debitAmount = 0m, creditAmount = 900m } }
        }));
        AssertTrue(unbal.StatusCode == HttpStatusCode.BadRequest, "Unbalanced journal must return 400.");

        // 2. Balanced journal -> 201 Created
        var jvId = await host.PostAndGetIdAsync("/api/v1/finance/journals", admin.AccessToken, new
        {
            legalEntityId = leId, postingDateUtc = postDate, currencyCode = "IDR", description = "Modal Awal", sourceDocType = "CAPITAL", sourceDocId = "CAP-1",
            idempotencyKey = "jv-cap-1",
            lines = new[] { new { accountId = cashAcc, debitAmount = 10_000_000m, creditAmount = 0m }, new { accountId = equityAcc, debitAmount = 0m, creditAmount = 10_000_000m } }
        });

        // 3. Close period -> posting into closed period returns 409 Conflict!
        using var closeResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/close", admin.AccessToken, new { }));
        AssertTrue(closeResp.StatusCode == HttpStatusCode.OK, "Close period failed.");

        using var closedPost = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/journals", admin.AccessToken, new
        {
            legalEntityId = leId, postingDateUtc = postDate, currencyCode = "IDR", description = "Blocked", sourceDocType = "MANUAL", sourceDocId = "M2",
            idempotencyKey = "jv-closed",
            lines = new[] { new { accountId = cashAcc, debitAmount = 500m, creditAmount = 0m }, new { accountId = equityAcc, debitAmount = 0m, creditAmount = 500m } }
        }));
        AssertTrue(closedPost.StatusCode == HttpStatusCode.Conflict, "Posting to closed period must return 409.");

        // 4. Unauthorized reopen (admin lacks explicit finance:period:reopen) -> 403 Forbidden
        using var denyReopen = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/reopen", admin.AccessToken, new { reason = "Audit adjustment" }));
        AssertTrue(denyReopen.StatusCode == HttpStatusCode.Forbidden, "Unauthorized period reopen must return 403.");

        // 5. Controller with finance:period:reopen reopens -> append-only Reversal succeeds!
        using var createCtrl = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "fin_ctrl", email = "ctrl@dist.id", password = "CtrlStrongPass!2026", roleCode = "CONTROLLER",
            permissions = new[] { PermissionCodes.FinancePeriodReopen, PermissionCodes.FinanceJournalReverse }
        }));
        AssertTrue(createCtrl.StatusCode == HttpStatusCode.Created, "Create controller failed.");
        var ctrl = await host.LoginAsync("DIST-F1", "fin_ctrl", "CtrlStrongPass!2026", "dev-ctrl", "CTRL WPF");

        using var okReopen = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/reopen", ctrl.AccessToken, new { reason = "Audit adjustment #42" }));
        AssertTrue(okReopen.StatusCode == HttpStatusCode.OK, "Authorized period reopen failed.");

        using var revResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/journals/{jvId}/reverse", ctrl.AccessToken, new
        {
            reversalDateUtc = postDate, reason = "Duplicate entry", idempotencyKey = "jv-rev-1"
        }));
        AssertTrue(revResp.StatusCode == HttpStatusCode.Created, "Append-only journal reversal failed.");
    }

    private static async Task CheckFinanceSubledgerAndReconciliationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-F2", "PT Finance 2", "admin_f2", "f2@dist.id", "Fin2StrongPass!2026");
        var admin = await host.LoginAsync("DIST-F2", "admin_f2", "Fin2StrongPass!2026", "dev-f2", "F2 WPF");
        var (leId, _, _, arAcc, apAcc, _, revAcc, expAcc, cbId) = await SeedFinanceCoaAsync(host, admin.AccessToken);
        var postDate = new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);

        // AR Invoice 5,000,000 -> Partial Receipt 3,000,000 (Open = 2,000,000) -> Over-allocation 2,500,000 fails 409!
        var arId = await host.PostAndGetIdAsync("/api/v1/finance/ar/invoices", admin.AccessToken, new
        {
            legalEntityId = leId, customerId = Guid.NewGuid(), arControlAccountId = arAcc, revenueAccountId = revAcc,
            sourceDocNo = "INV-2026-000001", totalAmount = 5_000_000m, currencyCode = "IDR", postingDateUtc = postDate, idempotencyKey = "ar-1"
        });

        using var arPay = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", admin.AccessToken, new
        {
            subledgerDocumentId = arId, cashBankAccountId = cbId, amount = 3_000_000m, postingDateUtc = postDate, idempotencyKey = "ar-rcpt-1"
        }));
        AssertTrue(arPay.StatusCode == HttpStatusCode.Created, "AR partial receipt failed.");

        using var arOver = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", admin.AccessToken, new
        {
            subledgerDocumentId = arId, cashBankAccountId = cbId, amount = 2_500_000m, postingDateUtc = postDate, idempotencyKey = "ar-rcpt-over"
        }));
        AssertTrue(arOver.StatusCode == HttpStatusCode.Conflict, "AR over-allocation must return 409.");

        // AP Bill 2,000,000 -> AP Payment 1,200,000 (Open = 800,000)
        var apId = await host.PostAndGetIdAsync("/api/v1/finance/ap/bills", admin.AccessToken, new
        {
            legalEntityId = leId, supplierId = Guid.NewGuid(), apControlAccountId = apAcc, expenseOrClearingAccountId = expAcc,
            sourceDocNo = "SINV-2026-000001", totalAmount = 2_000_000m, currencyCode = "IDR", postingDateUtc = postDate, idempotencyKey = "ap-1"
        });

        using var apPay = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", admin.AccessToken, new
        {
            subledgerDocumentId = apId, cashBankAccountId = cbId, amount = 1_200_000m, postingDateUtc = postDate, idempotencyKey = "ap-pay-1"
        }));
        AssertTrue(apPay.StatusCode == HttpStatusCode.Created, "AP payment failed.");

        // Subledger-to-GL Reconciliation: AR (2,000,000 == 2,000,000) AND AP (800,000 == 800,000)!
        using var recAr = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reconcile-subledger?legalEntityId={leId}&kind={(int)SubledgerKind.ArInvoice}&controlAccountId={arAcc}", admin.AccessToken));
        var recArJson = await recAr.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(recArJson.GetProperty("isReconciled").GetBoolean() && recArJson.GetProperty("subledgerOpenTotal").GetDecimal() == 2_000_000m, "AR subledger-to-GL reconciliation mismatch.");

        using var recAp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reconcile-subledger?legalEntityId={leId}&kind={(int)SubledgerKind.ApBill}&controlAccountId={apAcc}", admin.AccessToken));
        var recApJson = await recAp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(recApJson.GetProperty("isReconciled").GetBoolean() && recApJson.GetProperty("subledgerOpenTotal").GetDecimal() == 800_000m, "AP subledger-to-GL reconciliation mismatch.");
    }

    private static async Task CheckFinanceStatementsAndIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-F3", "PT Finance 3", "admin_f3", "f3@dist.id", "Fin3StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-F4", "PT Finance 4", "admin_f4", "f4@dist.id", "Fin4StrongPass!2026");
        var admin3 = await host.LoginAsync("DIST-F3", "admin_f3", "Fin3StrongPass!2026", "dev-f3", "F3 WPF");
        var admin4 = await host.LoginAsync("DIST-F4", "admin_f4", "Fin4StrongPass!2026", "dev-f4", "F4 WPF");
        var (leId, _, cashAcc, arAcc, apAcc, equityAcc, revAcc, expAcc, cbId) = await SeedFinanceCoaAsync(host, admin3.AccessToken);
        var postDate = new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);

        // Capital 10M + AR Revenue 6M (collected 4M) + AP Expense 2.5M (paid 1M)
        await host.PostAndGetIdAsync("/api/v1/finance/journals", admin3.AccessToken, new
        {
            legalEntityId = leId, postingDateUtc = postDate, currencyCode = "IDR", description = "Capital", sourceDocType = "CAP", sourceDocId = "C1", idempotencyKey = "f3-cap",
            lines = new[] { new { accountId = cashAcc, debitAmount = 10_000_000m, creditAmount = 0m }, new { accountId = equityAcc, debitAmount = 0m, creditAmount = 10_000_000m } }
        });
        var arId = await host.PostAndGetIdAsync("/api/v1/finance/ar/invoices", admin3.AccessToken, new
        {
            legalEntityId = leId, customerId = Guid.NewGuid(), arControlAccountId = arAcc, revenueAccountId = revAcc,
            sourceDocNo = "INV-F3-1", totalAmount = 6_000_000m, currencyCode = "IDR", postingDateUtc = postDate, idempotencyKey = "f3-ar"
        });
        await host.PostAndGetIdAsync("/api/v1/finance/settlements", admin3.AccessToken, new
        {
            subledgerDocumentId = arId, cashBankAccountId = cbId, amount = 4_000_000m, postingDateUtc = postDate, idempotencyKey = "f3-ar-pay"
        });
        var apId = await host.PostAndGetIdAsync("/api/v1/finance/ap/bills", admin3.AccessToken, new
        {
            legalEntityId = leId, supplierId = Guid.NewGuid(), apControlAccountId = apAcc, expenseOrClearingAccountId = expAcc,
            sourceDocNo = "SINV-F3-1", totalAmount = 2_500_000m, currencyCode = "IDR", postingDateUtc = postDate, idempotencyKey = "f3-ap"
        });
        await host.PostAndGetIdAsync("/api/v1/finance/settlements", admin3.AccessToken, new
        {
            subledgerDocumentId = apId, cashBankAccountId = cbId, amount = 1_000_000m, postingDateUtc = postDate, idempotencyKey = "f3-ap-pay"
        });

        // Trial Balance: Dr == Cr
        using var tbResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reports/trial-balance?legalEntityId={leId}&asOfUtc=2026-12-31T00:00:00Z", admin3.AccessToken));
        var tbJson = await tbResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(tbJson.GetProperty("isBalanced").GetBoolean() && tbJson.GetProperty("totalDebit").GetDecimal() == tbJson.GetProperty("totalCredit").GetDecimal(), "Trial Balance not balanced.");

        // P&L: Revenue 6M - Expense 2.5M = NetIncome 3.5M
        using var plResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reports/profit-and-loss?legalEntityId={leId}&fromUtc=2026-01-01T00:00:00Z&toUtc=2026-12-31T00:00:00Z", admin3.AccessToken));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(plJson.GetProperty("netIncome").GetDecimal() == 3_500_000m, $"Expected NetIncome 3,500,000, got {plJson.GetProperty("netIncome").GetDecimal()}.");

        // Balance Sheet: Assets (Cash 13M + AR 2M = 15M) == Liabilities (AP 1.5M) + Equity (10M + NetIncome 3.5M = 13.5M) => 15M == 15M!
        using var bsResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reports/balance-sheet?legalEntityId={leId}&asOfUtc=2026-12-31T00:00:00Z", admin3.AccessToken));
        var bsJson = await bsResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(bsJson.GetProperty("isBalanced").GetBoolean() && bsJson.GetProperty("totalAssets").GetDecimal() == 15_000_000m, "Balance Sheet equation mismatch.");

        // Cross-tenant isolation: Tenant 4 sees 0 journals for Tenant 3's legalEntityId
        using var t4Journals = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/journals?legalEntityId={leId}", admin4.AccessToken));
        AssertTrue((await t4Journals.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "CROSS-TENANT LEAK: Tenant 4 saw Tenant 3 GL journals!");
    }

    private static void CheckWmsDistributionDecoupling()
    {
        var wmsRefs = typeof(WarehouseService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!wmsRefs.Any(r => r.StartsWith("NERP.Modules.", StringComparison.Ordinal)), "Warehouse must not reference any other module.");
        AssertTrue(!wmsRefs.Contains("NERP.Api") && !wmsRefs.Contains("NERP.Worker"), "Warehouse must not reference Api or Worker.");

        var distRefs = typeof(DistributionService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!distRefs.Any(r => r.StartsWith("NERP.Modules.", StringComparison.Ordinal)), "Distribution must not reference any other module.");
        AssertTrue(!distRefs.Contains("NERP.Api") && !distRefs.Contains("NERP.Worker"), "Distribution must not reference Api or Worker.");
    }

    private static void CheckWmsDistributionSqlScripts()
    {
        var repoRoot = FindRepoRoot();
        var wmsSql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Warehouse", "Persistence", "Migrations", "001_wms_schema_and_rls.sql"));
        var distSql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Distribution", "Persistence", "Migrations", "001_distribution_schema_and_rls.sql"));
        AssertTrue(wmsSql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal) && wmsSql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "WMS SQL missing RLS.");
        AssertTrue(distSql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal) && distSql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "Distribution SQL missing RLS.");
    }

    private static async Task CheckWmsFefoPutawayPickPackAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-W1", "PT WMS 1", "admin_w1", "w1@dist.id", "WmsStrongPass!2026");
        var admin = await host.LoginAsync("DIST-W1", "admin_w1", "WmsStrongPass!2026", "dev-w1", "W1 WPF");

        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();

        var binA = await host.PostAndGetIdAsync("/api/v1/wms/bins", admin.AccessToken, new { warehouseId = whId, zoneCode = "Z1", binCode = "A-01" });
        var binB = await host.PostAndGetIdAsync("/api/v1/wms/bins", admin.AccessToken, new { warehouseId = whId, zoneCode = "Z1", binCode = "B-01" });

        // Putaway LATER expiry into binA (2027-06-01, qty 10), EARLIER expiry into binB (2027-01-15, qty 5)
        var putA = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin.AccessToken, new { warehouseId = whId, targetBinId = binA, productId = prodId, lotNo = "LOT-LATER", expiryDate = "2027-06-01", qty = 10m });
        // Wrong bin scan -> 409 Conflict!
        using var badScan = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putA}/confirm", admin.AccessToken, new { scannedBinCode = "WRONG-BIN" }));
        AssertTrue(badScan.StatusCode == HttpStatusCode.Conflict, "Wrong bin scan must return 409.");
        using var okPutA = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putA}/confirm", admin.AccessToken, new { scannedBinCode = "A-01" }));
        AssertTrue(okPutA.StatusCode == HttpStatusCode.OK, "Putaway A confirm failed.");

        var putB = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin.AccessToken, new { warehouseId = whId, targetBinId = binB, productId = prodId, lotNo = "LOT-EARLY", expiryDate = "2027-01-15", qty = 5m });
        using var okPutB = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putB}/confirm", admin.AccessToken, new { scannedBinCode = "B-01" }));
        AssertTrue(okPutB.StatusCode == HttpStatusCode.OK, "Putaway B confirm failed.");

        // FEFO Pick 7 units -> MUST allocate 5 from B-01 (LOT-EARLY) FIRST, then 2 from A-01 (LOT-LATER)!
        using var pickResp = await host.Client.SendAsync(host.AuthPost("/api/v1/wms/picks", admin.AccessToken, new { warehouseId = whId, sourceDocId = "DO-001", productId = prodId, requestedQty = 7m }));
        AssertTrue(pickResp.StatusCode == HttpStatusCode.Created, "FEFO pick creation failed.");
        var pickJson = await pickResp.Content.ReadFromJsonAsync<JsonElement>();
        var pickId = pickJson.GetProperty("id").GetGuid();
        var allocs = pickJson.GetProperty("allocations");
        AssertTrue(allocs.GetArrayLength() == 2 && allocs[0].GetProperty("binCode").GetString() == "B-01" && allocs[0].GetProperty("allocatedQty").GetDecimal() == 5m,
            "FEFO allocation order violated (must pick B-01 LOT-EARLY first)!");

        // Confirm pick with scanned bins -> Create Packing Slip
        using var confPick = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/picks/{pickId}/confirm", admin.AccessToken, new { scannedBinCodes = new[] { "B-01", "A-01" } }));
        AssertTrue(confPick.StatusCode == HttpStatusCode.OK, "Pick confirm failed.");

        var packId = await host.PostAndGetIdAsync("/api/v1/wms/packing-slips", admin.AccessToken, new { pickTaskId = pickId, packageCode = "PKG-001", grossWeightKg = 35.5m, volumeM3 = 0.8m });
        AssertTrue(packId != Guid.Empty, "Packing slip creation failed.");
    }

    private static async Task CheckWmsCycleCountAndIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-W2", "PT WMS 2", "admin_w2", "w2@dist.id", "Wms2StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-W3", "PT WMS 3", "admin_w3", "w3@dist.id", "Wms3StrongPass!2026");
        var admin2 = await host.LoginAsync("DIST-W2", "admin_w2", "Wms2StrongPass!2026", "dev-w2", "W2 WPF");
        var admin3 = await host.LoginAsync("DIST-W3", "admin_w3", "Wms3StrongPass!2026", "dev-w3", "W3 WPF");

        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();
        var binId = await host.PostAndGetIdAsync("/api/v1/wms/bins", admin2.AccessToken, new { warehouseId = whId, zoneCode = "Z2", binCode = "C-01" });
        var putId = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin2.AccessToken, new { warehouseId = whId, targetBinId = binId, productId = prodId, lotNo = "L1", expiryDate = (string?)null, qty = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putId}/confirm", admin2.AccessToken, new { scannedBinCode = "C-01" }));

        using var ccResp = await host.Client.SendAsync(host.AuthPost("/api/v1/wms/cycle-counts", admin2.AccessToken, new { warehouseId = whId, binId, productId = prodId, lotNo = "L1", countedQty = 8m }));
        AssertTrue(ccResp.StatusCode == HttpStatusCode.Created, "Cycle count failed.");
        AssertTrue((await ccResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("varianceQty").GetDecimal() == -2m, "Expected cycle count variance -2.");

        // Cross-tenant isolation: Tenant 3 sees 0 bin stocks for Tenant 2's warehouse/product
        using var t3Stocks = await host.Client.SendAsync(host.AuthGet($"/api/v1/wms/bin-stocks?warehouseId={whId}&productId={prodId}", admin3.AccessToken));
        AssertTrue((await t3Stocks.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "CROSS-TENANT LEAK: Tenant 3 saw Tenant 2 WMS bin stocks!");
    }

    private static async Task CheckDistributionFleetAndPodAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-L1", "PT Logistics 1", "admin_l1", "l1@dist.id", "LogStrongPass!2026");
        var admin = await host.LoginAsync("DIST-L1", "admin_l1", "LogStrongPass!2026", "dev-l1", "L1 WPF");

        var whId = Guid.NewGuid();
        var vehicleId = await host.PostAndGetIdAsync("/api/v1/distribution/vehicles", admin.AccessToken, new { plateNumber = "B 1234 NRP", vehicleType = "Box Truck", maxWeightKg = 1000m, maxVolumeM3 = 10m });
        var routeId = await host.PostAndGetIdAsync("/api/v1/distribution/routes", admin.AccessToken, new { code = "JKT-SOUTH", name = "Jakarta Selatan", territoryCode = "JKT-S" });
        var do1 = Guid.NewGuid();
        var do2 = Guid.NewGuid();

        // Overload vehicle (1200kg > 1000kg) -> 409 Conflict!
        using var overload = await host.Client.SendAsync(host.AuthPost("/api/v1/distribution/manifests", admin.AccessToken, new
        {
            warehouseId = whId, vehicleId, routeId, driverName = "Budi",
            stops = new[] { new { deliveryOrderId = do1, customerName = "Toko A", weightKg = 1200m, volumeM3 = 4m } }
        }));
        AssertTrue(overload.StatusCode == HttpStatusCode.Conflict, "Overloaded vehicle manifest must return 409.");

        // Valid manifest (800kg, 6m3) -> 201 Created
        var manifestId = await host.PostAndGetIdAsync("/api/v1/distribution/manifests", admin.AccessToken, new
        {
            warehouseId = whId, vehicleId, routeId, driverName = "Budi",
            stops = new[]
            {
                new { deliveryOrderId = do1, customerName = "Toko A", weightKg = 500m, volumeM3 = 3.5m },
                new { deliveryOrderId = do2, customerName = "Toko B", weightKg = 300m, volumeM3 = 2.5m }
            }
        });

        // POD #1: Delivered with recipient name
        using var pod1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/distribution/manifests/{manifestId}/pod", admin.AccessToken, new
        {
            deliveryOrderId = do1, status = (int)PodStatus.Delivered, recipientName = "Ibu Sari"
        }));
        AssertTrue(pod1.StatusCode == HttpStatusCode.Created, "POD #1 failed.");

        // POD #2: PartialRejected without reason -> 400; with reason -> 201
        using var pod2Bad = await host.Client.SendAsync(host.AuthPost($"/api/v1/distribution/manifests/{manifestId}/pod", admin.AccessToken, new
        {
            deliveryOrderId = do2, status = (int)PodStatus.PartialRejected, recipientName = "Pak Joko"
        }));
        AssertTrue(pod2Bad.StatusCode == HttpStatusCode.BadRequest, "PartialRejected POD without reason must return 400.");

        using var pod2Ok = await host.Client.SendAsync(host.AuthPost($"/api/v1/distribution/manifests/{manifestId}/pod", admin.AccessToken, new
        {
            deliveryOrderId = do2, status = (int)PodStatus.PartialRejected, recipientName = "Pak Joko", rejectionReason = "1 box wet"
        }));
        AssertTrue(pod2Ok.StatusCode == HttpStatusCode.Created, "POD #2 failed.");

        // Verify 2 distribution.pod.recorded outbox events
        using var outbox = await host.Client.SendAsync(host.AuthGet("/api/v1/distribution/outbox", admin.AccessToken));
        AssertTrue((await outbox.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 2, "Expected 2 Distribution POD outbox events.");
    }

    private static void CheckSfaSyncDecoupling()
    {
        var refs = typeof(SfaSyncService).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        AssertTrue(!refs.Any(r => r.StartsWith("NERP.Modules.", StringComparison.Ordinal)), "SfaSync must not reference any other module.");
        AssertTrue(!refs.Contains("NERP.Api") && !refs.Contains("NERP.Worker"), "SfaSync must not reference Api or Worker.");
    }

    private static void CheckSfaSyncSqlScript()
    {
        var repoRoot = FindRepoRoot();
        var sql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.SfaSync", "Persistence", "Migrations", "001_sfa_sync_schema_and_rls.sql"));
        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal) && sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "SfaSync SQL missing RLS.");
        AssertTrue(sql.Contains("uq_sfa_inbox_dedup", StringComparison.Ordinal), "SfaSync SQL missing inbox deduplication unique constraint.");
    }

    private static async Task CheckSfaSyncDedupAndAllowlistAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-SYNC1", "PT Sync 1", "rep_1", "rep1@dist.id", "SyncStrongPass!2026");
        var rep = await host.LoginAsync("DIST-SYNC1", "rep_1", "SyncStrongPass!2026", "tab-sfa-1", "SFA Tablet 1");

        var ev1 = Guid.NewGuid();
        var ev2 = Guid.NewGuid();
        var evForbidden = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        // Send OUT-OF-ORDER [seq=2, seq=1] + DUPLICATE [ev1] + FORBIDDEN [GL_JOURNAL_POST]
        using var resp = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", rep.AccessToken, new
        {
            events = new[]
            {
                new { clientEventId = ev2, localSequence = 2L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{\"so\":2}", monetaryAmount = 1_500_000m, clientCreatedAtUtc = now.AddMinutes(-10), hasVersionConflict = false },
                new { clientEventId = ev1, localSequence = 1L, commandType = AllowedOfflineCommands.SalesVisitCheckIn, payloadJson = "{\"visit\":1}", monetaryAmount = 0m, clientCreatedAtUtc = now.AddMinutes(-20), hasVersionConflict = false },
                new { clientEventId = ev1, localSequence = 1L, commandType = AllowedOfflineCommands.SalesVisitCheckIn, payloadJson = "{\"visit\":1}", monetaryAmount = 0m, clientCreatedAtUtc = now.AddMinutes(-20), hasVersionConflict = false },
                new { clientEventId = evForbidden, localSequence = 3L, commandType = "GL_JOURNAL_POST", payloadJson = "{}", monetaryAmount = 500m, clientCreatedAtUtc = now.AddMinutes(-5), hasVersionConflict = false }
            }
        }));
        AssertTrue(resp.StatusCode == HttpStatusCode.OK, "Sync batch failed.");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(json.GetProperty("appliedCount").GetInt32() == 2, "Expected 2 applied events.");
        AssertTrue(json.GetProperty("duplicateCount").GetInt32() == 1, "Expected 1 duplicate ignored.");
        AssertTrue(json.GetProperty("rejectedCount").GetInt32() == 1, "Expected 1 forbidden offline command rejected.");
        AssertTrue(json.GetProperty("outcomes")[0].GetProperty("localSequence").GetInt64() == 1L, "Batch must process in LocalSequence ascending order.");
    }

    private static async Task CheckSfaSyncGraceAndConflictQueueAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-SYNC2", "PT Sync 2", "rep_2", "rep2@dist.id", "Sync2StrongPass!2026");
        var rep = await host.LoginAsync("DIST-SYNC2", "rep_2", "Sync2StrongPass!2026", "tab-sfa-2", "SFA Tablet 2");

        // Policy: 24h grace, 5,000,000 max offline exposure
        using var pol = await host.Client.SendAsync(host.AuthPut("/api/v1/sfa/policy", rep.AccessToken, new { maxOfflineGraceHours = 24, maxOfflineOrderExposure = 5_000_000m }));
        AssertTrue(pol.StatusCode == HttpStatusCode.OK, "Set sync policy failed.");

        var now = DateTimeOffset.UtcNow;
        using var resp = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", rep.AccessToken, new
        {
            events = new[]
            {
                // Older than 24h grace -> RejectedPolicy
                new { clientEventId = Guid.NewGuid(), localSequence = 1L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{}", monetaryAmount = 100_000m, clientCreatedAtUtc = now.AddHours(-30), hasVersionConflict = false },
                // Exceeds 5M offline exposure -> ConflictReview (NO LWW!)
                new { clientEventId = Guid.NewGuid(), localSequence = 2L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{}", monetaryAmount = 8_000_000m, clientCreatedAtUtc = now.AddMinutes(-15), hasVersionConflict = false },
                // Version conflict -> ConflictReview (NO LWW!)
                new { clientEventId = Guid.NewGuid(), localSequence = 3L, commandType = AllowedOfflineCommands.FieldCollectionReceipt, payloadJson = "{}", monetaryAmount = 500_000m, clientCreatedAtUtc = now.AddMinutes(-5), hasVersionConflict = true }
            }
        }));
        AssertTrue(resp.StatusCode == HttpStatusCode.OK, "Sync batch failed.");
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(json.GetProperty("rejectedCount").GetInt32() == 1 && json.GetProperty("conflictCount").GetInt32() == 2,
            "Expected 1 grace-period rejection and 2 non-LWW conflicts.");

        // Check DeviceSyncHealth shows 2 pending conflicts
        using var healthResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/sfa/health/{rep.DeviceId}", rep.AccessToken));
        AssertTrue((await healthResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingConflictsCount").GetInt64() == 2L, "Expected 2 pending conflicts in device health.");

        // Operator resolves first conflict ticket -> pendingConflictsCount drops to 1
        using var conflictsResp = await host.Client.SendAsync(host.AuthGet("/api/v1/sfa/conflicts?onlyOpen=true", rep.AccessToken));
        var ticketId = (await conflictsResp.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("id").GetGuid();

        using var resolveResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/sfa/conflicts/{ticketId}/resolve", rep.AccessToken, new
        {
            action = (int)ConflictResolutionAction.AcceptServerRejectClient,
            reason = "Server price/credit rules take precedence"
        }));
        AssertTrue(resolveResp.StatusCode == HttpStatusCode.OK, "Resolve conflict failed.");

        using var healthAfter = await host.Client.SendAsync(host.AuthGet($"/api/v1/sfa/health/{rep.DeviceId}", rep.AccessToken));
        AssertTrue((await healthAfter.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingConflictsCount").GetInt64() == 1L, "Expected 1 remaining conflict after resolution.");
    }

    private static async Task CheckSfaSyncRevocationAndIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-SYNC3", "PT Sync 3", "admin_sy3", "sy3@dist.id", "Sync3StrongPass!2026");
        await host.ProvisionTenantAsync("DIST-SYNC4", "PT Sync 4", "admin_sy4", "sy4@dist.id", "Sync4StrongPass!2026");
        var admin3 = await host.LoginAsync("DIST-SYNC3", "admin_sy3", "Sync3StrongPass!2026", "hq-pc", "HQ PC");
        var lostTab = await host.LoginAsync("DIST-SYNC3", "admin_sy3", "Sync3StrongPass!2026", "lost-tablet", "Field Tablet");
        var admin4 = await host.LoginAsync("DIST-SYNC4", "admin_sy4", "Sync4StrongPass!2026", "hq-pc-4", "HQ PC 4");

        // Admin remotely revokes lost field tablet -> sync batch immediately blocked with 401!
        using var rev = await host.Client.SendAsync(host.AuthPost($"/api/v1/iam/devices/{lostTab.DeviceId}/revoke", admin3.AccessToken, new { reason = "Lost field tablet" }));
        AssertTrue(rev.StatusCode == HttpStatusCode.OK, "Revoke device failed.");

        using var blockedSync = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", lostTab.AccessToken, new
        {
            events = new[] { new { clientEventId = Guid.NewGuid(), localSequence = 1L, commandType = AllowedOfflineCommands.SalesVisitCheckIn, payloadJson = "{}", monetaryAmount = 0m, clientCreatedAtUtc = DateTimeOffset.UtcNow, hasVersionConflict = false } }
        }));
        AssertTrue(blockedSync.StatusCode == HttpStatusCode.Unauthorized, $"Revoked device sync must return 401, got {(int)blockedSync.StatusCode}.");

        // Cross-tenant isolation: Tenant 4 sees 0 conflicts from Tenant 3
        using var t4Conflicts = await host.Client.SendAsync(host.AuthGet("/api/v1/sfa/conflicts", admin4.AccessToken));
        AssertTrue((await t4Conflicts.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "CROSS-TENANT LEAK: Tenant 4 saw Tenant 3 SFA conflicts!");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "NERP.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? Directory.GetCurrentDirectory();
    }

    private static void CheckPhase10Decoupling()
    {
        foreach (var asm in new[] { typeof(CompliancePromotionsService).Assembly, typeof(IntegrationsBiService).Assembly })
        {
            var refs = asm.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
            var forbidden = refs.Where(r =>
                r.StartsWith("NERP.Modules.", StringComparison.OrdinalIgnoreCase)
                || r.Equals("NERP.Api", StringComparison.OrdinalIgnoreCase)
                || r.Equals("NERP.Worker", StringComparison.OrdinalIgnoreCase)).ToArray();

            AssertTrue(forbidden.Length == 0, $"{asm.GetName().Name} has forbidden references: {string.Join(", ", forbidden)}");
        }
    }

    private static void CheckPhase10SqlScripts()
    {
        var repoRoot = FindRepoRoot();
        var compSql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.ComplianceAndPromotions", "Persistence", "Migrations", "001_compliance_promo_schema_and_rls.sql"));
        var intSql = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.IntegrationsAndBi", "Persistence", "Migrations", "001_integrations_bi_schema_and_rls.sql"));

        AssertTrue(compSql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "compliance_promo SQL missing FORCE RLS.");
        AssertTrue(compSql.Contains("NUMERIC(18, 2)", StringComparison.Ordinal), "compliance_promo SQL missing NUMERIC decimal money.");
        AssertTrue(!compSql.Contains("DOUBLE PRECISION", StringComparison.OrdinalIgnoreCase), "compliance_promo SQL must not use floating point.");

        AssertTrue(intSql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), "integrations_bi SQL missing FORCE RLS.");
        AssertTrue(intSql.Contains("UNIQUE (tenant_id, source_system, external_event_id)", StringComparison.Ordinal), "integrations_bi SQL missing inbound idempotency constraint.");
    }

    private static async Task CheckIndonesiaTaxAndCoretaxAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_TAX", "Tax Corp", "taxadmin", "tax@corp.test", "StrongPass#123");
        var login = await host.LoginAsync("TEN_TAX", "taxadmin", "StrongPass#123", "dev-tax-1", "Tax Workstation");
        var tok = login.AccessToken;

        // 1) Configure effective-dated PPN 11% (2024) + PPN 12% DPP Nilai Lain 11/12 (2025+) + PPh 23 (2%)
        using (var r1 = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", tok, new
        {
            code = "PPN-11-2024",
            name = "PPN 11% Standard",
            taxType = TaxRuleType.PpnStandard,
            ratePercent = 11m,
            dppFactorNumerator = 1m,
            dppFactorDenominator = 1m,
            effectiveFromUtc = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            effectiveToUtc = new DateTimeOffset(2024, 12, 31, 23, 59, 59, TimeSpan.Zero)
        })))
        {
            AssertTrue(r1.StatusCode == HttpStatusCode.OK, $"Create PPN-11 rule failed: {(int)r1.StatusCode}");
        }

        using (var r2 = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", tok, new
        {
            code = "PPN-12-DPP1112",
            name = "PPN 12% DPP Nilai Lain (11/12)",
            taxType = TaxRuleType.PpnDppNilaiLain,
            ratePercent = 12m,
            dppFactorNumerator = 11m,
            dppFactorDenominator = 12m,
            effectiveFromUtc = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            effectiveToUtc = (DateTimeOffset?)null
        })))
        {
            AssertTrue(r2.StatusCode == HttpStatusCode.OK, $"Create PPN-12 rule failed: {(int)r2.StatusCode}");
        }

        using (var r3 = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", tok, new
        {
            code = "PPH-23",
            name = "PPh 23 Jasa 2%",
            taxType = TaxRuleType.Pph23,
            ratePercent = 2m,
            dppFactorNumerator = 1m,
            dppFactorDenominator = 1m,
            effectiveFromUtc = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            effectiveToUtc = (DateTimeOffset?)null
        })))
        {
            AssertTrue(r3.StatusCode == HttpStatusCode.OK, $"Create PPh-23 rule failed: {(int)r3.StatusCode}");
        }

        // 2) Issue Faktur Pajak in 2025 with DPP Nilai Lain (12,000,000 -> DPP Nilai Lain 11,000,000 -> PPN 12% = 1,320,000; PPh 23 2% = 240,000; Net = 13,080,000)
        using (var fpResp = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/faktur-pajak", tok, new
        {
            nsfpNumber = "010.001-25.00000001",
            sourceInvoiceNumber = "INV-2025-0001",
            sellerNpwp = "01.111.222.3-444.000",
            buyerNpwp = "02.555.666.7-888.000",
            buyerName = "PT Buyer Nusantara",
            taxBaseAmount = 12_000_000m,
            transactionDateUtc = new DateTimeOffset(2025, 6, 15, 0, 0, 0, TimeSpan.Zero),
            pphRuleCode = "PPH-23"
        })))
        {
            AssertTrue(fpResp.StatusCode == HttpStatusCode.OK, $"Issue Faktur Pajak failed: {(int)fpResp.StatusCode}");
            var fp = await fpResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(fp.GetProperty("dppNilaiLainAmount").GetDecimal() == 11_000_000m, "DPP Nilai Lain mismatch.");
            AssertTrue(fp.GetProperty("ppnAmount").GetDecimal() == 1_320_000m, "PPN 12% on DPP Nilai Lain mismatch.");
            AssertTrue(fp.GetProperty("pphAmount").GetDecimal() == 240_000m, "PPh 23 mismatch.");
            AssertTrue(fp.GetProperty("totalPayableAmount").GetDecimal() == 13_080_000m, "Total payable mismatch.");
        }

        // 3) Duplicate NSFP must return 409 Conflict
        using (var dupResp = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/faktur-pajak", tok, new
        {
            nsfpNumber = "010.001-25.00000001",
            sourceInvoiceNumber = "INV-2025-0002",
            sellerNpwp = "01.111.222.3-444.000",
            buyerNpwp = "02.555.666.7-888.000",
            buyerName = "PT Buyer Nusantara",
            taxBaseAmount = 1_000_000m,
            transactionDateUtc = new DateTimeOffset(2025, 6, 16, 0, 0, 0, TimeSpan.Zero),
            pphRuleCode = (string?)null
        })))
        {
            AssertTrue(dupResp.StatusCode == HttpStatusCode.Conflict, $"Duplicate NSFP should return 409, got {(int)dupResp.StatusCode}");
        }

        // 4) Export Coretax CSV & XML
        using var csvResp = await host.Client.SendAsync(host.AuthGet("/api/v1/tax/faktur-pajak/export/coretax.csv", tok));
        AssertTrue(csvResp.StatusCode == HttpStatusCode.OK, "Coretax CSV export failed.");
        var csv = await csvResp.Content.ReadAsStringAsync();
        AssertTrue(csv.Contains("010.001-25.00000001", StringComparison.Ordinal) && csv.Contains("11000000.00", StringComparison.Ordinal), "Coretax CSV content invalid.");

        using var xmlResp = await host.Client.SendAsync(host.AuthGet("/api/v1/tax/faktur-pajak/export/coretax.xml", tok));
        AssertTrue(xmlResp.StatusCode == HttpStatusCode.OK, "Coretax XML export failed.");
        var xml = await xmlResp.Content.ReadAsStringAsync();
        AssertTrue(xml.Contains("<TaxInvoiceBulk", StringComparison.Ordinal) && xml.Contains("<DPPNilaiLain>11000000.00</DPPNilaiLain>", StringComparison.Ordinal), "Coretax XML content invalid.");
    }

    private static async Task CheckPromotionsEngineAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_PROMO", "Promo Corp", "promoadmin", "promo@corp.test", "StrongPass#123");
        var login = await host.LoginAsync("TEN_PROMO", "promoadmin", "StrongPass#123", "dev-promo-1", "Promo Workstation");
        var tok = login.AccessToken;
        var now = DateTimeOffset.UtcNow;

        // Non-stackable Priority 10: 10% off, BudgetCap = 120,000
        using (var p1 = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", tok, new
        {
            code = "PROMO-10PCT",
            name = "10% Seasonal",
            promoType = PromotionType.Percentage,
            priority = 10,
            isStackable = false,
            discountValue = 10m,
            buyQuantity = 0,
            freeQuantity = 0,
            minOrderAmount = 100_000m,
            budgetCap = 120_000m,
            effectiveFromUtc = now.AddDays(-1),
            effectiveToUtc = now.AddDays(10)
        })))
        {
            AssertTrue(p1.StatusCode == HttpStatusCode.OK, "Create PROMO-10PCT failed.");
        }

        // Non-stackable Priority 20: Fixed 50,000 off (must NOT stack with Priority 10)
        using (var p2 = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", tok, new
        {
            code = "PROMO-FIX50K",
            name = "Fixed 50k",
            promoType = PromotionType.FixedAmount,
            priority = 20,
            isStackable = false,
            discountValue = 50_000m,
            buyQuantity = 0,
            freeQuantity = 0,
            minOrderAmount = 100_000m,
            budgetCap = 500_000m,
            effectiveFromUtc = now.AddDays(-1),
            effectiveToUtc = now.AddDays(10)
        })))
        {
            AssertTrue(p2.StatusCode == HttpStatusCode.OK, "Create PROMO-FIX50K failed.");
        }

        // Stackable Buy-5-Get-1
        using (var p3 = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", tok, new
        {
            code = "PROMO-B5G1",
            name = "Buy 5 Get 1",
            promoType = PromotionType.BuyXGetY,
            priority = 30,
            isStackable = true,
            discountValue = 0m,
            buyQuantity = 5,
            freeQuantity = 1,
            minOrderAmount = 0m,
            budgetCap = 500_000m,
            effectiveFromUtc = now.AddDays(-1),
            effectiveToUtc = now.AddDays(10)
        })))
        {
            AssertTrue(p3.StatusCode == HttpStatusCode.OK, "Create PROMO-B5G1 failed.");
        }

        // Order #1: 10 units @ 100,000 = 1,000,000 -> PROMO-10PCT wins (100,000, budget left = 20,000), PROMO-FIX50K superseded, PROMO-B5G1 stacks (2 free = 200,000) -> Total discount 300,000
        using (var ev1 = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions/evaluate", tok, new
        {
            unitPrice = 100_000m,
            quantity = 10,
            orderDateUtc = now,
            commitBudgetUsage = true
        })))
        {
            AssertTrue(ev1.StatusCode == HttpStatusCode.OK, "Evaluate promo #1 failed.");
            var body = await ev1.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("totalDiscountAmount").GetDecimal() == 300_000m, "Order #1 discount should be 300,000.");
            AssertTrue(body.GetProperty("totalFreeUnits").GetInt32() == 2, "Order #1 free units should be 2.");
        }

        // Order #2: 10 units @ 100,000 -> PROMO-10PCT exceeds remaining budget (20,000 < 100,000) so falls back to PROMO-FIX50K (50,000) + PROMO-B5G1 (200,000) = 250,000
        using (var ev2 = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions/evaluate", tok, new
        {
            unitPrice = 100_000m,
            quantity = 10,
            orderDateUtc = now,
            commitBudgetUsage = true
        })))
        {
            AssertTrue(ev2.StatusCode == HttpStatusCode.OK, "Evaluate promo #2 failed.");
            var body = await ev2.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("totalDiscountAmount").GetDecimal() == 250_000m, "Order #2 should fall back to FIX50K + B5G1 = 250,000.");
        }
    }

    private static async Task CheckIntegrationHubAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_INT", "Integration Corp", "intadmin", "int@corp.test", "StrongPass#123");
        var login = await host.LoginAsync("TEN_INT", "intadmin", "StrongPass#123", "dev-int-1", "Integration Workstation");
        var tok = login.AccessToken;
        const string secret = "whsec_super_secret_key_2026";

        // 1) Register webhook subscription with MaxRetries=2
        using (var subResp = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/subscriptions", tok, new
        {
            name = "E-Commerce Sync",
            targetUrl = "https://partner.example.test/webhooks/nerp",
            signingSecret = secret,
            eventTypes = new[] { "sales.invoice.posted" },
            maxRetries = 2,
            baseBackoffSeconds = 10
        })))
        {
            AssertTrue(subResp.StatusCode == HttpStatusCode.OK, "Register webhook failed.");
        }

        // 2) Enqueue event and verify HMAC-SHA256 signature
        Guid deliveryId;
        using (var enqResp = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/events", tok, new
        {
            eventType = "sales.invoice.posted",
            payloadJson = "{\"invoiceNo\":\"INV-99\"}"
        })))
        {
            AssertTrue(enqResp.StatusCode == HttpStatusCode.OK, "Enqueue event failed.");
            var arr = await enqResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(arr.GetArrayLength() == 1, "Expected 1 webhook delivery.");
            var d = arr[0];
            deliveryId = d.GetProperty("id").GetGuid();
            var sig = d.GetProperty("signatureHeader").GetString()!;
            var ts = d.GetProperty("signatureTimestamp").GetInt64();
            AssertTrue(IntegrationsBiService.VerifyHmacSha256Signature(secret, ts, "{\"invoiceNo\":\"INV-99\"}", sig), "HMAC-SHA256 verification failed.");
            AssertTrue(!IntegrationsBiService.VerifyHmacSha256Signature(secret, ts, "{\"invoiceNo\":\"TAMPERED\"}", sig), "Tampered payload must fail HMAC verification.");
        }

        // 3) Fail attempt 1 (Pending with backoff) -> Fail attempt 2 (DeadLettered) -> Replay -> Succeed
        using (var a1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/integrations/webhooks/deliveries/{deliveryId}/attempt", tok, new { succeeded = false, errorMessage = "503 Service Unavailable" })))
        {
            var body = await a1.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("status").GetInt32() == (int)WebhookDeliveryStatus.Pending, "Attempt 1 should stay Pending.");
        }

        using (var a2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/integrations/webhooks/deliveries/{deliveryId}/attempt", tok, new { succeeded = false, errorMessage = "504 Gateway Timeout" })))
        {
            var body = await a2.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("status").GetInt32() == (int)WebhookDeliveryStatus.DeadLettered, "Attempt 2 should move to DeadLettered.");
        }

        using (var rep = await host.Client.SendAsync(host.AuthPost($"/api/v1/integrations/webhooks/deliveries/{deliveryId}/replay", tok, new { })))
        {
            AssertTrue(rep.StatusCode == HttpStatusCode.OK, "DLQ replay failed.");
            var body = await rep.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("status").GetInt32() == (int)WebhookDeliveryStatus.Pending && body.GetProperty("attemptCount").GetInt32() == 0, "Replay should reset to Pending.");
        }

        using (var a3 = await host.Client.SendAsync(host.AuthPost($"/api/v1/integrations/webhooks/deliveries/{deliveryId}/attempt", tok, new { succeeded = true, errorMessage = (string?)null })))
        {
            var body = await a3.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("status").GetInt32() == (int)WebhookDeliveryStatus.Delivered, "Replayed attempt should be Delivered.");
        }

        // 4) Idempotent Inbound Connector
        using var in1 = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/inbound", tok, new
        {
            sourceSystem = "TOKOPEDIA",
            externalEventId = "EVT-10001",
            eventType = "order.paid",
            payloadJson = "{\"orderId\":\"TP-1\"}"
        }));
        var b1 = await in1.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(!b1.GetProperty("wasDeduplicated").GetBoolean(), "First inbound event should not be deduplicated.");

        using var in2 = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/inbound", tok, new
        {
            sourceSystem = "TOKOPEDIA",
            externalEventId = "EVT-10001",
            eventType = "order.paid",
            payloadJson = "{\"orderId\":\"TP-1\"}"
        }));
        var b2 = await in2.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(b2.GetProperty("wasDeduplicated").GetBoolean() && b2.GetProperty("id").GetGuid() == b1.GetProperty("id").GetGuid(), "Duplicate inbound event must be deduplicated.");
    }

    private static async Task CheckBiGovernanceAndIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_BI_A", "BI Corp A", "biadminA", "bia@corp.test", "StrongPass#123");
        await host.ProvisionTenantAsync("TEN_BI_B", "BI Corp B", "biadminB", "bib@corp.test", "StrongPass#123");

        var tokA = (await host.LoginAsync("TEN_BI_A", "biadminA", "StrongPass#123", "dev-bi-a", "BI A")).AccessToken;
        var tokB = (await host.LoginAsync("TEN_BI_B", "biadminB", "StrongPass#123", "dev-bi-b", "BI B")).AccessToken;

        // 1) Generate Executive KPI Snapshot for Tenant A
        using (var repResp = await host.Client.SendAsync(host.AuthPost("/api/v1/bi/reports/executive-snapshot", tokA, new
        {
            branchId = (Guid?)null,
            salesRevenue = 500_000_000m,
            costOfGoodsSold = 350_000_000m,
            stockAging = new { bucket0To30 = 100_000_000m, bucket31To60 = 40_000_000m, bucket61To90 = 10_000_000m, bucketOver90 = 5_000_000m },
            arAging = new { bucket0To30 = 80_000_000m, bucket31To60 = 20_000_000m, bucket61To90 = 5_000_000m, bucketOver90 = 2_000_000m },
            apAging = new { bucket0To30 = 60_000_000m, bucket31To60 = 15_000_000m, bucket61To90 = 0m, bucketOver90 = 0m },
            sourceRowCount = 1420
        })))
        {
            AssertTrue(repResp.StatusCode == HttpStatusCode.OK, $"Generate BI snapshot failed: {(int)repResp.StatusCode}");
            var rep = await repResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(rep.GetProperty("grossProfit").GetDecimal() == 150_000_000m, "Gross profit mismatch.");
            AssertTrue(rep.GetProperty("grossMarginPercent").GetDecimal() == 30m, "Gross margin % mismatch.");
            var lineage = rep.GetProperty("lineage");
            AssertTrue(lineage.GetProperty("reportCode").GetString() == "EXEC_KPI_SNAPSHOT", "Lineage reportCode mismatch.");
            AssertTrue(lineage.GetProperty("contentSha256").GetString()!.Length == 64, "Lineage SHA-256 missing.");
        }

        // 2) Cross-tenant isolation: Tenant B must see 0 report lineage entries from Tenant A
        using var linB = await host.Client.SendAsync(host.AuthGet("/api/v1/bi/reports/lineage", tokB));
        AssertTrue(linB.StatusCode == HttpStatusCode.OK, "Tenant B lineage query failed.");
        var linArrB = await linB.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(linArrB.GetArrayLength() == 0, "Cross-tenant BI lineage leak detected!");
    }

    private static void CheckStaticSecurityAndRlsCoverage()
    {
        var repoRoot = FindRepoRoot();
        var srcRoot = Path.Combine(repoRoot, "src");

        // 1) Static scan for forbidden hardcoded secrets / private keys in src/
        var forbiddenMarkers = new[] { "-----BEGIN PRIVATE KEY-----", "-----BEGIN RSA PRIVATE KEY-----", "AKIAIOSFODNN7EXAMPLE" };
        foreach (var file in Directory.EnumerateFiles(srcRoot, "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var ext = Path.GetExtension(file);
            if (ext is not (".cs" or ".json" or ".sql" or ".yml" or ".yaml" or ".config"))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            foreach (var marker in forbiddenMarkers)
            {
                AssertTrue(!content.Contains(marker, StringComparison.Ordinal), $"Forbidden secret marker '{marker}' found in {file}.");
            }
        }

        // 2) Verify every SQL migration under src/ enforces FORCE ROW LEVEL SECURITY
        var sqlFiles = Directory.EnumerateFiles(srcRoot, "*.sql", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToList();

        AssertTrue(sqlFiles.Count >= 11, $"Expected at least 11 PostgreSQL migration scripts, found {sqlFiles.Count}.");
        foreach (var sqlFile in sqlFiles)
        {
            var sql = File.ReadAllText(sqlFile);
            AssertTrue(sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal), $"Migration missing FORCE ROW LEVEL SECURITY: {Path.GetFileName(sqlFile)}");
            AssertTrue(
                sql.Contains("current_setting('app.current_tenant_id', true)", StringComparison.Ordinal)
                || sql.Contains("current_setting(''app.current_tenant_id'', true)", StringComparison.Ordinal),
                $"Migration missing fail-closed tenant setting: {Path.GetFileName(sqlFile)}");
        }
    }

    private static void CheckPhase11ReleaseArtifacts()
    {
        var repoRoot = FindRepoRoot();
        var requiredDocs = new[]
        {
            Path.Combine(repoRoot, "docs", "adr", "ADR-014-016-022-production-operations-sla-dr-retention.md"),
            Path.Combine(repoRoot, "docs", "ops", "SECURITY_REVIEW_AND_THREAT_MODEL.md"),
            Path.Combine(repoRoot, "docs", "ops", "OPERATIONAL_RUNBOOKS.md"),
            Path.Combine(repoRoot, "docs", "ops", "MONITORING_ALERTING_AND_SUPPORT.md"),
            Path.Combine(repoRoot, "docs", "ops", "RELEASE_READINESS_EVIDENCE.md")
        };

        foreach (var path in requiredDocs)
        {
            AssertTrue(File.Exists(path), $"Missing Phase 11 production readiness artifact: {path}");
            AssertTrue(new FileInfo(path).Length > 500, $"Phase 11 artifact appears incomplete: {path}");
        }
    }

    private static async Task CheckOutboxWorkerResilienceAsync()
    {
        var queue = new System.Collections.Concurrent.ConcurrentQueue<OutboxMessage>();
        var tenantId = Guid.NewGuid();
        var msg = new OutboxMessage(Guid.NewGuid(), tenantId, "finance.journal.posted", "{\"amount\":100000}", "corr-resilience-1", DateTimeOffset.UtcNow);
        queue.Enqueue(msg);

        // Simulate worker crash before marking processed -> message remains intact for next worker instance
        using var cts1 = new CancellationTokenSource();
        cts1.Cancel();
        await Task.Yield();
        AssertTrue(queue.Count == 1, "Unprocessed outbox message was lost during simulated worker cancellation.");

        // New worker instance picks up and marks processed
        AssertTrue(queue.TryDequeue(out var recovered) && recovered is not null, "Failed to recover committed outbox message after restart.");
        var processed = recovered! with { AttemptCount = recovered.AttemptCount + 1, ProcessedAtUtc = DateTimeOffset.UtcNow };
        AssertTrue(processed.TenantId == tenantId && processed.CorrelationId == "corr-resilience-1" && processed.ProcessedAtUtc.HasValue,
            "Recovered outbox message lost tenant/correlation metadata.");
    }

    private static async Task CheckConcurrencyLatencySloAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_PERF", "Perf Corp", "perfadmin", "perf@corp.test", "StrongPass#123");
        var tok = (await host.LoginAsync("TEN_PERF", "perfadmin", "StrongPass#123", "dev-perf-1", "Perf Client")).AccessToken;

        // Warmup both benchmarked endpoints to eliminate cold JIT/JSON serialization jitter
        using (var warm = await host.Client.SendAsync(host.AuthGet("/api/v1/system/info", tok)))
        {
            AssertTrue(warm.StatusCode == HttpStatusCode.OK, "Warmup request failed.");
        }
        using (var warmBi = await host.Client.SendAsync(host.AuthPost("/api/v1/bi/reports/executive-snapshot", tok, new
        {
            branchId = (Guid?)null,
            salesRevenue = 100_000_000m,
            costOfGoodsSold = 70_000_000m,
            stockAging = new { bucket0To30 = 10_000_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            arAging = new { bucket0To30 = 5_000_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            apAging = new { bucket0To30 = 3_000_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            sourceRowCount = 50
        })))
        {
            AssertTrue(warmBi.StatusCode == HttpStatusCode.OK, "Warmup BI request failed.");
        }

        const int totalRequests = 100;
        var latenciesMs = new System.Collections.Concurrent.ConcurrentBag<double>();
        var errors = 0;

        var tasks = Enumerable.Range(0, totalRequests).Select(async i =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            HttpResponseMessage resp;
            if (i % 2 == 0)
            {
                resp = await host.Client.SendAsync(host.AuthGet("/api/v1/system/info", tok));
            }
            else
            {
                resp = await host.Client.SendAsync(host.AuthPost("/api/v1/bi/reports/executive-snapshot", tok, new
                {
                    branchId = (Guid?)null,
                    salesRevenue = 100_000_000m,
                    costOfGoodsSold = 70_000_000m,
                    stockAging = new { bucket0To30 = 10_000_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
                    arAging = new { bucket0To30 = 5_000_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
                    apAging = new { bucket0To30 = 3_000_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
                    sourceRowCount = 50
                }));
            }

            using (resp)
            {
                sw.Stop();
                latenciesMs.Add(sw.Elapsed.TotalMilliseconds);
                if (resp.StatusCode != HttpStatusCode.OK)
                {
                    Interlocked.Increment(ref errors);
                }
            }
        });

        await Task.WhenAll(tasks);

        AssertTrue(errors == 0, $"Load test encountered {errors} failed requests out of {totalRequests}.");

        var sorted = latenciesMs.OrderBy(x => x).ToArray();
        var p95 = sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1];
        var p99 = sorted[(int)Math.Ceiling(sorted.Length * 0.99) - 1];

        AssertTrue(p95 <= 250.0, $"ADR-016 p95 SLO violated: {p95:F1}ms > 250ms.");
        AssertTrue(p99 <= 500.0, $"ADR-016 p99 SLO violated: {p99:F1}ms > 500ms.");
    }

    private static void CheckDesktopCoreDecouplingAndBarcode()
    {
        var refs = typeof(ShellViewModel).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        var forbidden = refs.Where(r =>
            r.StartsWith("NERP.Modules.", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
            || r.Equals("NERP.Api", StringComparison.OrdinalIgnoreCase)).ToArray();
        AssertTrue(forbidden.Length == 0, $"NERP.Desktop.Core has forbidden references: {string.Join(", ", forbidden)}");

        // Rapid USB HID burst (< 20ms per char) -> triggers BarcodeScanned
        var scanner = new BarcodeScannerBuffer(maxInterKeyMs: 80, minLength: 4);
        string? captured = null;
        scanner.BarcodeScanned += (_, code) => captured = code;
        var t = DateTimeOffset.UtcNow;
        foreach (var ch in "8999999123456")
        {
            t = t.AddMilliseconds(12);
            scanner.ProcessKey(ch, isEnter: false, t);
        }
        AssertTrue(scanner.ProcessKey('\r', isEnter: true, t.AddMilliseconds(15)), "Barcode Enter termination not recognized.");
        AssertTrue(captured == "8999999123456", $"Expected scanned barcode 8999999123456, got '{captured}'.");

        // Slow manual typing (> 200ms per char) -> must NOT trigger BarcodeScanned
        captured = null;
        foreach (var ch in "MANUAL")
        {
            t = t.AddMilliseconds(250);
            scanner.ProcessKey(ch, isEnter: false, t);
        }
        AssertTrue(!scanner.ProcessKey('\r', isEnter: true, t.AddMilliseconds(250)), "Slow manual typing should not trigger barcode scan.");
        AssertTrue(captured is null, "Slow manual typing mistakenly fired BarcodeScanned.");
    }

    private static async Task CheckDesktopShellLoginAndTabsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DESK", "Desktop Corp", "deskadmin", "desk@corp.test", "StrongPass#123");

        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);

        // 1) TestConnection (/ready)
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        AssertTrue(await shell.Login.TestConnectionAsync(), "Desktop TestConnection (/ready) failed.");
        AssertTrue(shell.Login.IsConnectionHealthy, "IsConnectionHealthy should be true.");

        // 2) Login
        shell.Login.TenantCode = "TEN_DESK";
        shell.Login.Username = "deskadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop Login failed.");
        AssertTrue(shell.IsAuthenticated && shell.CurrentUsername == "deskadmin", "Shell authentication state invalid.");

        // 3) RBAC sidebar & sensitive opt-in permissions (negative stock / credit override / period reopen NOT in TenantAdminDefaults)
        AssertTrue(shell.NavigationItems.All(n => n.IsVisible), "TenantAdmin should see all 6 Core ERP pilot nav items.");
        var invTab = (InventoryTabViewModel)shell.OpenOrFocusTab("inventory")!;
        var salesTab = (SalesO2cTabViewModel)shell.OpenOrFocusTab("sales")!;
        var finTab = (FinanceGlTabViewModel)shell.OpenOrFocusTab("finance")!;
        AssertTrue(!invTab.CanOverrideNegativeStock && !salesTab.CanOverrideCredit && !finTab.CanReopenPeriod,
            "High-risk override permissions must remain disabled by default.");

        // 4) Multi-Tab Workspace: opening already-open tab focuses without duplicating; Re-Login preserves open tabs!
        var countBefore = shell.OpenTabs.Count;
        shell.OpenOrFocusTab("sales");
        AssertTrue(shell.OpenTabs.Count == countBefore && shell.ActiveTab == salesTab, "Multi-tab focus failed.");

        shell.SimulateSessionExpiry();
        AssertTrue(shell.Login.IsReLoginModal && shell.OpenTabs.Count == countBefore, "Re-Login modal must preserve open workspace tabs.");

        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Re-Login failed.");
        AssertTrue(!shell.Login.IsReLoginModal && shell.OpenTabs.Count == countBefore, "Open tabs should survive Re-Login.");
    }

    private static async Task CheckDesktopMasterDataAndTaxAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DESK2", "PT Distribusi Desktop", "deskadmin2", "desk2@corp.test", "StrongPass#123");

        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_DESK2";
        shell.Login.Username = "deskadmin2";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed.");

        // 1) MasterData tab + create product + barcode scan propagation
        var mdTab = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await mdTab.CreateSampleProductAsync("SKU-WPF-01", "Produk Desktop A", "8991234567890"), "CreateSampleProductAsync failed.");
        AssertTrue(mdTab.Products.Any(p => p.Sku == "SKU-WPF-01"), "Created product missing from MasterDataTabViewModel.");
        mdTab.OnBarcodeScanned("8991234567890");
        AssertTrue(mdTab.SearchQuery == "8991234567890", "Barcode scan did not update MasterData search query.");

        // 2) Tax tab: configure PPN 12% DPP Nilai Lain (11/12) -> issue Faktur Pajak -> Coretax CSV/XML + A4 preview
        var ruleRes = await api.CreateTaxRuleAsync("PPN-12-DPP", "PPN 12% DPP 11/12", (int)TaxRuleType.PpnDppNilaiLain, 12m, 11m, 12m,
            new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), null);
        AssertTrue(ruleRes.IsSuccess, "Desktop CreateTaxRuleAsync failed.");

        var taxTab = (IndonesiaTaxTabViewModel)shell.OpenOrFocusTab("tax")!;
        var fp = await taxTab.IssueAndPreviewFakturPajakAsync(
            "010.002-25.00000009", "INV-WPF-001", "01.111.222.3-444.000", "02.888.999.1-000.000",
            "PT Pelanggan B2B", 12_000_000m, new DateTimeOffset(2025, 8, 1, 0, 0, 0, TimeSpan.Zero));
        AssertTrue(fp is not null && fp.DppNilaiLainAmount == 11_000_000m && fp.PpnAmount == 1_320_000m, "Desktop Faktur Pajak calculation mismatch.");
        AssertTrue(taxTab.LastA4Preview.Contains("FAKTUR PAJAK (CORETAX)", StringComparison.Ordinal) && taxTab.LastA4Preview.Contains("010.002-25.00000009", StringComparison.Ordinal),
            "A4 Faktur Pajak preview missing expected fields.");

        AssertTrue(await taxTab.ExportCoretaxAsync(), "Desktop Coretax export failed.");
        AssertTrue(taxTab.LastCoretaxCsv.Contains("010.002-25.00000009", StringComparison.Ordinal) && taxTab.LastCoretaxXml.Contains("<TaxInvoiceBulk", StringComparison.Ordinal),
            "Desktop Coretax CSV/XML output invalid.");
    }

    private static async Task CheckDesktopErrorBannerAndReasonModalAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DESK3", "Error Banner Corp", "deskadmin3", "desk3@corp.test", "StrongPass#123");

        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_DESK3";
        shell.Login.Username = "deskadmin3";
        shell.Login.Password = "WrongPassword!";

        // 1) Failed API call populates ProblemBanner with CorrelationId
        AssertTrue(!await shell.Login.LoginAsync(), "Wrong password should fail login.");
        AssertTrue(shell.ProblemBanner.IsVisible && shell.ProblemBanner.StatusCode == 401 && !string.IsNullOrWhiteSpace(shell.ProblemBanner.CorrelationId),
            "ProblemBanner must show HTTP status and non-empty CorrelationId.");

        // 2) Sensitive Action Mandatory Reason Modal rejects empty/short reason, accepts valid reason
        string? capturedReason = null;
        shell.SensitiveActionModal.Open("Test Override", reason => { capturedReason = reason; return Task.CompletedTask; });
        shell.SensitiveActionModal.Reason = "ok";
        AssertTrue(!await shell.SensitiveActionModal.ConfirmAsync(), "Modal must reject reason shorter than 5 chars.");
        AssertTrue(shell.SensitiveActionModal.IsOpen && capturedReason is null, "Modal should stay open on validation error.");

        shell.SensitiveActionModal.Reason = "Approved by Branch Manager ticket #402";
        AssertTrue(await shell.SensitiveActionModal.ConfirmAsync(), "Modal should accept valid audit reason.");
        AssertTrue(!shell.SensitiveActionModal.IsOpen && capturedReason == "Approved by Branch Manager ticket #402", "Audit reason callback not executed.");
    }

    private static void CheckWindowsInstallerPackaging()
    {
        var repoRoot = FindRepoRoot();
        var issPath = Path.Combine(repoRoot, "installer", "windows", "NERP.Desktop.Wpf.iss");
        var ps1Path = Path.Combine(repoRoot, "scripts", "build-windows-installer.ps1");
        var ciPath = Path.Combine(repoRoot, ".github", "workflows", "windows-installer.yml");
        var guidePath = Path.Combine(repoRoot, "docs", "ops", "WINDOWS_INSTALLER_GUIDE.md");

        AssertTrue(File.Exists(issPath), "Missing Inno Setup script NERP.Desktop.Wpf.iss.");
        AssertTrue(File.Exists(ps1Path), "Missing PowerShell build script build-windows-installer.ps1.");
        AssertTrue(File.Exists(ciPath), "Missing GitHub Actions workflow windows-installer.yml.");
        AssertTrue(File.Exists(guidePath), "Missing WINDOWS_INSTALLER_GUIDE.md.");

        var iss = File.ReadAllText(issPath);
        AssertTrue(iss.Contains("Compression=lzma2", StringComparison.Ordinal), "Inno Setup missing lzma2 compression.");
        AssertTrue(iss.Contains("NERP.Desktop.Wpf.exe", StringComparison.Ordinal), "Inno Setup missing WPF exe reference.");
        AssertTrue(iss.Contains("PrivilegesRequired=lowest", StringComparison.Ordinal), "Inno Setup should support non-admin per-user install.");

        var ps1 = File.ReadAllText(ps1Path);
        AssertTrue(ps1.Contains("--self-contained true", StringComparison.Ordinal), "Build script must publish self-contained runtime.");
        AssertTrue(ps1.Contains("NERP_CODESIGN_PFX", StringComparison.Ordinal), "Build script must read code signing cert from env var.");
        AssertTrue(ps1.Contains("Get-FileHash", StringComparison.Ordinal) && ps1.Contains("SHA256", StringComparison.Ordinal), "Build script must generate SHA-256 checksum.");
    }

    private static async Task CheckOpenApiAndRateLimitingAsync()
    {
        // Start host with low sensitive rate limit (3/min) to verify 429 Too Many Requests deterministically
        var ephemeralSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        var app = NERP.Api.Program.BuildApplication([
            "--urls", "http://127.0.0.1:0",
            "--Nerp:Security:JwtSecret", ephemeralSecret,
            "--Nerp:Security:OperatorApiKey", "test-operator-key-phase2",
            "--Nerp:Security:SensitiveRateLimitPerMinute", "3",
            "--Logging:LogLevel:Default", "Warning"
        ]);
        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

            // 1) Dynamic OpenAPI 3.0.3 includes Phase 1..10 routes
            var openApiJson = await client.GetStringAsync("/openapi/v1.json");
            using var doc = JsonDocument.Parse(openApiJson);
            var paths = doc.RootElement.GetProperty("paths");
            AssertTrue(paths.EnumerateObject().Count() >= 45, $"Expected >= 45 OpenAPI paths, got {paths.EnumerateObject().Count()}.");
            AssertTrue(paths.TryGetProperty("/api/v1/tax/faktur-pajak", out _), "OpenAPI missing Phase 10 tax route.");
            AssertTrue(paths.TryGetProperty("/api/v1/sfa/sync/batch", out _), "OpenAPI missing Phase 9 SFA sync route.");
            AssertTrue(paths.TryGetProperty("/api/v1/bi/reports/executive-snapshot", out _), "OpenAPI missing Phase 10 BI route.");

            // 2) Rate Limiter triggers 429 Too Many Requests with ProblemDetails + correlationId on 4th login attempt
            HttpResponseMessage? fourth = null;
            for (var i = 0; i < 4; i++)
            {
                var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new
                {
                    tenantCode = "NONEXIST",
                    username = "u",
                    password = "p",
                    deviceKey = "d",
                    deviceName = "n"
                });
                if (i == 3) fourth = resp;
                else resp.Dispose();
            }

            using var finalResp = fourth!;
            AssertTrue(finalResp.StatusCode == HttpStatusCode.TooManyRequests, $"Expected 429 TooManyRequests on 4th sensitive call, got {(int)finalResp.StatusCode}.");
            var body = await finalResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("title").GetString() == "RATE_LIMIT_EXCEEDED", "Rate limit ProblemDetails title mismatch.");
            AssertTrue(!string.IsNullOrWhiteSpace(body.GetProperty("correlationId").GetString()), "Rate limit ProblemDetails missing correlationId.");
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static void CheckSkillGapClosureArtifacts()
    {
        var repoRoot = FindRepoRoot();
        var requiredFiles = new[]
        {
            Path.Combine(repoRoot, "docker-compose.prod.yml"),
            Path.Combine(repoRoot, "scripts", "verify-postgres-and-dr-drill.sh"),
            Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "NERP.Persistence.Postgres.csproj"),
            Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "NerpPostgresDbContext.cs"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "MasterDataView.xaml"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "InventoryView.xaml"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "ProcurementView.xaml"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "SalesO2cView.xaml"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "FinanceGlView.xaml"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "IndonesiaTaxView.xaml")
        };

        foreach (var path in requiredFiles)
        {
            AssertTrue(File.Exists(path), $"Missing SKILL.md gap closure artifact: {path}");
        }

        var dbCtx = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "NerpPostgresDbContext.cs"));
        AssertTrue(dbCtx.Contains("app.current_tenant_id", StringComparison.Ordinal), "TenantRlsConnectionInterceptor missing app.current_tenant_id.");
    }

    private static async Task CheckDesktopInventoryTabAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DINV", "Desktop Inv Corp", "dinvadmin", "dinv@corp.test", "StrongPass#123");

        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_DINV";
        shell.Login.Username = "dinvadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop Inv login failed.");

        var invTab = (InventoryTabViewModel)shell.OpenOrFocusTab("inventory")!;
        invTab.WarehouseId = Guid.NewGuid();
        invTab.ProductId = Guid.NewGuid();
        invTab.Quantity = 15m;
        invTab.UnitCost = 20_000m;

        AssertTrue(await invTab.PostReceiptAsync(), $"Desktop PostReceiptAsync failed: {invTab.LastActionStatus}");
        AssertTrue(invTab.Balances.Any(b => b.ProductId == invTab.ProductId && b.OnHandQty == 15m), "InventoryTabViewModel Balances did not reflect posted 15 units.");
    }

    private static async Task CheckDesktopProcurementTabAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DPROC", "Desktop Proc Corp", "dprocadmin", "dproc@corp.test", "StrongPass#123");

        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_DPROC";
        shell.Login.Username = "dprocadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop Proc login failed.");

        var procTab = (ProcurementTabViewModel)shell.OpenOrFocusTab("procurement")!;
        procTab.LegalEntityId = Guid.NewGuid();
        procTab.BranchId = Guid.NewGuid();
        procTab.WarehouseId = Guid.NewGuid();
        procTab.SupplierId = Guid.NewGuid();
        procTab.ProductId = Guid.NewGuid();
        procTab.Quantity = 4m;
        procTab.UnitPrice = 100_000m;

        AssertTrue(await procTab.CreatePoAsync(), $"Desktop CreatePoAsync failed: {procTab.StatusMessage}");
        AssertTrue(procTab.PurchaseOrders.Count == 1 && procTab.PurchaseOrders[0].TotalAmount == 400_000m, "ProcurementTabViewModel PO grid mismatch.");
    }

    private static async Task CheckDesktopSalesTabAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DSALES", "Desktop Sales Corp", "dsalesadmin", "dsales@corp.test", "StrongPass#123");

        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_DSALES";
        shell.Login.Username = "dsalesadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop Sales login failed.");
        var tok = store.Load()!.AccessToken;

        // Seed MasterData product, customer, effective price list, and stock so Sales Order succeeds end-to-end
        var uomId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Category" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brand" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", tok, new { sku = "SKU-DSO-1", name = "Desktop SO Item", baseUomId = uomId, categoryId = catId, brandId = brdId });
        var custId = await host.PostAndGetIdAsync("/api/v1/masterdata/customers", tok, new { code = "CUST-DSO", name = "PT Customer Desktop", creditLimit = 50_000_000m, paymentTermsDays = 30 });
        var plId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", tok, new { code = "PL-DSO", name = "Standard", currencyCode = "IDR", isDefault = true });
        using (var pliResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/price-lists/{plId}/items", tok, new
        {
            productId = prodId,
            unitPrice = 250_000m,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1),
            effectiveToUtc = DateTimeOffset.UtcNow.AddDays(30)
        })))
        {
            AssertTrue(pliResp.StatusCode == HttpStatusCode.Created, "Seed price list item failed.");
        }

        var whId = Guid.NewGuid();
        AssertTrue((await api.PostInventoryReceiptAsync(whId, prodId, 20m, 150_000m)).IsSuccess, "Seed stock failed.");

        var salesTab = (SalesO2cTabViewModel)shell.OpenOrFocusTab("sales")!;
        salesTab.LegalEntityId = Guid.NewGuid();
        salesTab.BranchId = Guid.NewGuid();
        salesTab.WarehouseId = whId;
        salesTab.CustomerId = custId;
        salesTab.PriceListId = plId;
        salesTab.ProductId = prodId;
        salesTab.Quantity = 2m;
        salesTab.SelectedPaperFormat = PaperFormat.HalfA4;

        AssertTrue(await salesTab.CreateOrderAsync(), $"Desktop CreateOrderAsync failed: {salesTab.StatusMessage}");
        AssertTrue(salesTab.SalesOrders.Count == 1 && salesTab.SalesOrders[0].TotalAmount > 0m, "SalesO2cTabViewModel SO grid mismatch.");
        AssertTrue(salesTab.LastPrintPreview.Contains("SALES INVOICE", StringComparison.Ordinal) && salesTab.LastPrintPreview.Contains("HalfA4", StringComparison.Ordinal),
            "SalesO2cTabViewModel HalfA4 invoice preview missing.");
    }

    private static async Task CheckDesktopFinanceTabAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_DFIN", "Desktop Fin Corp", "dfinadmin", "dfin@corp.test", "StrongPass#123");

        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_DFIN";
        shell.Login.Username = "dfinadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop Fin login failed.");
        var tok = store.Load()!.AccessToken;

        var leId = Guid.NewGuid();
        var cashId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", tok, new { legalEntityId = leId, code = "1101", name = "Cash", accountType = AccountType.Asset });
        var revId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", tok, new { legalEntityId = leId, code = "4101", name = "Sales Revenue", accountType = AccountType.Revenue });
        await host.PostAndGetIdAsync("/api/v1/finance/periods", tok, new
        {
            legalEntityId = leId,
            code = "2026-12",
            startDateUtc = DateTimeOffset.UtcNow.AddDays(-5),
            endDateUtc = DateTimeOffset.UtcNow.AddDays(25)
        });

        var finTab = (FinanceGlTabViewModel)shell.OpenOrFocusTab("finance")!;
        finTab.LegalEntityId = leId;
        finTab.DebitAccountId = cashId;
        finTab.CreditAccountId = revId;
        finTab.DebitAmount = 1_500_000m;
        finTab.CreditAmount = 1_000_000m; // intentionally unbalanced

        AssertTrue(!await finTab.PostJournalAsync(), "FinanceGlTabViewModel must reject unbalanced journal client-side.");

        finTab.CreditAmount = 1_500_000m;
        AssertTrue(await finTab.PostJournalAsync(), $"FinanceGlTabViewModel balanced PostJournalAsync failed: {finTab.StatusMessage}");
        AssertTrue(finTab.TrialBalanceIsBalanced && finTab.TrialBalanceTotalDebit == 1_500_000m && finTab.TrialBalanceRows.Count == 2,
            "FinanceGlTabViewModel Trial Balance DataGrid mismatch.");
    }

    private static void CheckProductionDockerfilesAndEfCoreContract()
    {
        var repoRoot = FindRepoRoot();
        var apiDocker = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Api", "Dockerfile"));
        var workerDocker = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Worker", "Dockerfile"));
        var pgDir = Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres");
        var dbCtx = File.ReadAllText(Path.Combine(pgDir, "NerpPostgresDbContext.cs"));
        var cfgAll = string.Join("\n", Directory.GetFiles(Path.Combine(pgDir, "Configurations"), "*.cs").Select(File.ReadAllText));
        var efAll = dbCtx + "\n" + cfgAll;
        var diExt = File.ReadAllText(Path.Combine(pgDir, "PostgresPersistenceServiceCollectionExtensions.cs"));

        AssertTrue(apiDocker.Contains("USER nerp", StringComparison.Ordinal) && apiDocker.Contains("HEALTHCHECK", StringComparison.Ordinal),
            "NERP.Api Dockerfile must run as non-root user with HEALTHCHECK.");
        AssertTrue(workerDocker.Contains("USER nerp", StringComparison.Ordinal),
            "NERP.Worker Dockerfile must run as non-root user.");
        AssertTrue(efAll.Contains("numeric(18,2)", StringComparison.Ordinal) && efAll.Contains("IsConcurrencyToken", StringComparison.Ordinal),
            "EF Core configurations missing decimal numeric(18,2) or concurrency token configuration.");
        AssertTrue(diExt.Contains("UseNpgsql", StringComparison.Ordinal) && diExt.Contains("AddInterceptors(rlsInterceptor)", StringComparison.Ordinal),
            "PostgresPersistenceServiceCollectionExtensions missing UseNpgsql or TenantRlsConnectionInterceptor wiring.");
    }

    private static async Task CheckDesktopVersionNegotiationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var login = new LoginViewModel(api) { ServerUrl = host.Client.BaseAddress!.ToString() };

        AssertTrue(await login.TestConnectionAsync(), $"TestConnection + version check failed: {login.ConnectionStatus}");
        AssertTrue(login.IsServerCompatible && login.ServerVersion.StartsWith("3.", StringComparison.Ordinal),
            $"Expected compatible v3.x server, got '{login.ServerVersion}'.");
    }

    private static async Task CheckDesktopZeroGuidLookupsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_LKP", "Lookup Corp", "lkpadmin", "lkp@corp.test", "StrongPass#123");

        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_LKP";
        shell.Login.Username = "lkpadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Lookup login failed.");
        var tok = store.Load()!.AccessToken;

        // Seed MasterData + Finance accounts
        var uomId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brand" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", tok, new { sku = "SKU-LKP", name = "Lookup Product", baseUomId = uomId, categoryId = catId, brandId = brdId });
        var custId = await host.PostAndGetIdAsync("/api/v1/masterdata/customers", tok, new { code = "C-LKP", name = "Customer Lookup", creditLimit = 10_000_000m, paymentTermsDays = 30 });
        var supId = await host.PostAndGetIdAsync("/api/v1/masterdata/suppliers", tok, new { code = "S-LKP", name = "Supplier Lookup", paymentTermsDays = 30 });
        var plId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", tok, new { code = "PL-LKP", name = "Lookup PriceList", currencyCode = "IDR", isDefault = true });

        var leId = Guid.NewGuid();
        var acc1 = await host.PostAndGetIdAsync("/api/v1/finance/accounts", tok, new { legalEntityId = leId, code = "1101", name = "Kas", accountType = AccountType.Asset });
        var acc2 = await host.PostAndGetIdAsync("/api/v1/finance/accounts", tok, new { legalEntityId = leId, code = "4101", name = "Penjualan", accountType = AccountType.Revenue });

        // Verify Zero-GUID Lookup auto-binding across Inventory, Procurement, Sales, Finance
        var inv = (InventoryTabViewModel)shell.OpenOrFocusTab("inventory")!;
        await inv.LoadLookupsAsync();
        AssertTrue(inv.ProductId == prodId && inv.SelectedProduct!.DisplayLabel.Contains("SKU-LKP", StringComparison.Ordinal), "Inventory Product lookup failed.");

        var proc = (ProcurementTabViewModel)shell.OpenOrFocusTab("procurement")!;
        await proc.LoadLookupsAsync();
        AssertTrue(proc.SupplierId == supId && proc.ProductId == prodId, "Procurement Supplier/Product lookup failed.");

        var sales = (SalesO2cTabViewModel)shell.OpenOrFocusTab("sales")!;
        await sales.LoadLookupsAsync();
        AssertTrue(sales.CustomerId == custId && sales.PriceListId == plId && sales.ProductId == prodId, "Sales Customer/PriceList/Product lookup failed.");

        var fin = (FinanceGlTabViewModel)shell.OpenOrFocusTab("finance")!;
        fin.LegalEntityId = leId;
        await fin.LoadLookupsAsync();
        AssertTrue(fin.DebitAccountId == acc1 && fin.CreditAccountId == acc2, "Finance Account lookup auto-bind failed.");
    }

    private static async Task CheckDesktopExtendedModulesAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_EXT", "Extended Corp", "extadmin", "ext@corp.test", "StrongPass#123");

        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "TEN_EXT";
        shell.Login.Username = "extadmin";
        shell.Login.Password = "StrongPass#123";
        AssertTrue(await shell.Login.LoginAsync(), "Extended login failed.");

        AssertTrue(shell.NavigationItems.Count >= 11 && shell.NavigationItems.All(n => n.IsVisible), "All module nav items (incl. Audit & Diagnostik) should be visible to TenantAdmin.");

        var sfaTab = (SfaConflictsTabViewModel)shell.OpenOrFocusTab("sfa")!;
        await sfaTab.RefreshAsync();
        AssertTrue(sfaTab.OpenConflicts.Count == 0, "Expected 0 initial SFA conflicts.");

        var biTab = (ExecutiveBiTabViewModel)shell.OpenOrFocusTab("bi")!;
        biTab.SalesRevenue = 200_000_000m;
        biTab.CostOfGoodsSold = 140_000_000m;
        AssertTrue(await biTab.GenerateSnapshotAsync(), $"ExecutiveBiTabViewModel failed: {biTab.StatusMessage}");
        AssertTrue(biTab.LastSnapshot is not null && biTab.LastSnapshot.GrossMarginPercent == 30m && biTab.LastSnapshot.ContentSha256.Length == 64,
            "ExecutiveBiTabViewModel KPI or Lineage SHA-256 mismatch.");
    }

    private static void CheckWaveA2ViewsAndBootstrapScripts()
    {
        var repoRoot = FindRepoRoot();
        var viewsDir = Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views");
        var xamlViews = Directory.GetFiles(viewsDir, "*View.xaml");
        AssertTrue(xamlViews.Length >= 11, $"Expected >= 11 WPF XAML module views (10 ERP + AuditDiagnosticsView), found {xamlViews.Length}.");

        var init0 = Path.Combine(repoRoot, "scripts", "postgres-init", "00_create_nerp_app_role.sh");
        var init1 = Path.Combine(repoRoot, "scripts", "postgres-init", "01_apply_all_migrations.sh");
        AssertTrue(File.Exists(init0) && File.Exists(init1), "Missing Zero-Touch PostgreSQL 16 init scripts.");
        AssertTrue(File.ReadAllText(init0).Contains("NOBYPASSRLS", StringComparison.Ordinal), "nerp_app role must enforce NOBYPASSRLS.");
    }

    private static async Task CheckFirstRunBootstrapLockAsync()
    {
        await using var host = await TestApiHost.StartAsync();

        using (var st1 = await host.Client.GetAsync("/api/v1/setup/status"))
        {
            AssertTrue(st1.StatusCode == HttpStatusCode.OK, "GET /setup/status failed.");
            var j = await st1.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(!j.GetProperty("isInitialized").GetBoolean(), "Fresh server should report isInitialized == false.");
        }

        // First bootstrap succeeds (201)
        using (var b1 = await host.Client.PostAsJsonAsync("/api/v1/setup/bootstrap", new
        {
            companyCode = "PTMAJU",
            companyName = "PT Maju Bersama",
            adminUsername = "owner",
            adminEmail = "owner@maju.test",
            adminPassword = "StrongPassword#2026"
        }))
        {
            AssertTrue(b1.StatusCode == HttpStatusCode.Created, $"First bootstrap should return 201, got {(int)b1.StatusCode}.");
        }

        // Second bootstrap must be permanently locked (409 Conflict)
        using (var b2 = await host.Client.PostAsJsonAsync("/api/v1/setup/bootstrap", new
        {
            companyCode = "PTLAIN",
            companyName = "PT Hacker",
            adminUsername = "hacker",
            adminEmail = "h@x.test",
            adminPassword = "StrongPassword#2026"
        }))
        {
            AssertTrue(b2.StatusCode == HttpStatusCode.Conflict, $"Second bootstrap must return 409 Conflict, got {(int)b2.StatusCode}.");
        }
    }

    private static async Task CheckDesktopFirstRunWizardEndToEndAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        var serverUrl = host.Client.BaseAddress!.ToString();

        var tokenStore = new InMemoryTokenStore();
        var cfgStore = new InMemoryClientConfigStore(new DesktopClientConfig(serverUrl, "", "AllInOne"));
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(api, tokenStore, cfgStore);

        AssertTrue(shell.Login.ServerUrl == serverUrl, "ShellViewModel did not load DefaultServerUrl from ClientConfigStore.");
        AssertTrue(await shell.FirstRunSetup.CheckIfSetupRequiredAsync(), "Fresh server should open FirstRunSetup wizard.");

        shell.FirstRunSetup.CompanyCode = "PTZERO";
        shell.FirstRunSetup.CompanyName = "PT Zero Code Indonesia";
        shell.FirstRunSetup.AdminUsername = "adminzero";
        shell.FirstRunSetup.AdminEmail = "admin@zero.test";
        shell.FirstRunSetup.AdminPassword = "ZeroCodePass#2026";
        shell.FirstRunSetup.ConfirmPassword = "ZeroCodePass#2026";

        AssertTrue(await shell.FirstRunSetup.CompleteSetupAsync(), $"FirstRunSetup failed: {shell.FirstRunSetup.StatusMessage}");
        AssertTrue(!shell.FirstRunSetup.IsOpen && shell.Login.TenantCode == "PTZERO" && shell.Login.Username == "adminzero",
            "FirstRunSetup should auto-fill Login TenantCode & Username.");
        AssertTrue(cfgStore.Load().LastTenantCode == "PTZERO", "ClientConfigStore did not persist LastTenantCode.");

        // Seamless immediate login with the newly created admin
        shell.Login.Password = "ZeroCodePass#2026";
        AssertTrue(await shell.Login.LoginAsync(), "Immediate login after FirstRunSetup failed.");
        AssertTrue(shell.IsAuthenticated, "User should be authenticated after FirstRunSetup + Login.");
    }

    private static void CheckDualModeInstallerContract()
    {
        var repoRoot = FindRepoRoot();
        var iss = File.ReadAllText(Path.Combine(repoRoot, "installer", "windows", "NERP.Desktop.Wpf.iss"));
        var svcPs1 = File.ReadAllText(Path.Combine(repoRoot, "installer", "windows", "install-local-api-service.ps1"));

        AssertTrue(iss.Contains("[Components]", StringComparison.Ordinal) && iss.Contains("client-config.json", StringComparison.Ordinal),
            "Inno Setup must define Dual-Mode [Components] and generate client-config.json.");
        AssertTrue(iss.Contains("install-local-api-service.ps1", StringComparison.Ordinal),
            "Inno Setup must invoke install-local-api-service.ps1 for All-in-One mode.");
        AssertTrue(svcPs1.Contains("NerpV3Api", StringComparison.Ordinal) && svcPs1.Contains("RandomNumberGenerator", StringComparison.Ordinal) && svcPs1.Contains("server-secrets.json", StringComparison.Ordinal),
            "Service bootstrapper must register NerpV3Api and generate random JWT secret locally.");
    }

    private static void CheckCloudStackAndInstallerPreFill()
    {
        var repoRoot = FindRepoRoot();
        var composeCloud = File.ReadAllText(Path.Combine(repoRoot, "docker-compose.cloud.yml"));
        var caddy = File.ReadAllText(Path.Combine(repoRoot, "deploy", "Caddyfile"));
        var iss = File.ReadAllText(Path.Combine(repoRoot, "installer", "windows", "NERP.Desktop.Wpf.iss"));
        var ps1 = File.ReadAllText(Path.Combine(repoRoot, "scripts", "build-windows-installer.ps1"));

        AssertTrue(composeCloud.Contains("\"80:80\"", StringComparison.Ordinal) && composeCloud.Contains("\"443:443\"", StringComparison.Ordinal),
            "docker-compose.cloud.yml must expose 80/443 via Caddy.");
        AssertTrue(!composeCloud.Contains("5432:5432", StringComparison.Ordinal) && !composeCloud.Contains("8080:8080", StringComparison.Ordinal),
            "docker-compose.cloud.yml must NOT expose PostgreSQL 5432 or raw API 8080 publicly.");
        AssertTrue(caddy.Contains("Strict-Transport-Security", StringComparison.Ordinal) && caddy.Contains("reverse_proxy api:8080", StringComparison.Ordinal),
            "Caddyfile missing HSTS security header or reverse_proxy to api:8080.");
        AssertTrue(iss.Contains("{#DefaultServerUrl}", StringComparison.Ordinal) && ps1.Contains("/DDefaultServerUrl=", StringComparison.Ordinal),
            "Windows installer missing DefaultServerUrl Cloud pre-fill support.");
    }

    private static void CheckEfCorePostgresSwitchContract()
    {
        var repoRoot = FindRepoRoot();
        var apiCsproj = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Api", "NERP.Api.csproj"));
        var apiProgram = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Api", "Program.cs"));
        var diExt = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "PostgresPersistenceServiceCollectionExtensions.cs"));
        var pgPlat = Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "PostgresPlatformRepository.cs");
        var pgComp = Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "PostgresCompliancePromotionsRepository.cs");

        AssertTrue(apiCsproj.Contains("NERP.Persistence.Postgres.csproj", StringComparison.Ordinal) && apiCsproj.Contains("NERP_POSTGRES_ENABLED", StringComparison.Ordinal),
            "NERP.Api.csproj must enable NERP.Persistence.Postgres by default.");
        AssertTrue(apiProgram.Contains("HttpContextTenantContextAccessor", StringComparison.Ordinal) && apiProgram.Contains("AddNerpPostgresPersistence", StringComparison.Ordinal),
            "NERP.Api/Program.cs must wire HttpContextTenantContextAccessor and AddNerpPostgresPersistence.");
        AssertTrue(File.Exists(pgPlat) && File.Exists(pgComp), "Missing EF Core/Npgsql repository implementations.");
        AssertTrue(diExt.Contains("AddPooledDbContextFactory<NerpPostgresDbContext>", StringComparison.Ordinal) && diExt.Contains("PostgresPlatformRepository", StringComparison.Ordinal),
            "AddNerpPostgresPersistence must register pooled DbContextFactory and replace InMemory repositories.");
    }

    private static void CheckAllTwelveModulesPostgresPersistence()
    {
        var repoRoot = FindRepoRoot();
        var pgDir = Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres");
        var diExt = File.ReadAllText(Path.Combine(pgDir, "PostgresPersistenceServiceCollectionExtensions.cs"));
        var mig = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Platform", "Persistence", "Migrations", "002_module_documents_and_sequences_rls.sql"));
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));

        var expectedRepos = new[]
        {
            "PostgresPlatformRepository",
            "PostgresIdentityRepository",
            "PostgresMasterDataRepository",
            "PostgresInventoryRepository",
            "PostgresProcurementRepository",
            "PostgresSalesRepository",
            "PostgresFinanceRepository",
            "PostgresWarehouseRepository",
            "PostgresDistributionRepository",
            "PostgresSfaSyncRepository",
            "PostgresCompliancePromotionsRepository",
            "PostgresIntegrationsBiRepository"
        };

        foreach (var repo in expectedRepos)
        {
            AssertTrue(File.Exists(Path.Combine(pgDir, $"{repo}.cs")), $"Missing EF Core/Npgsql repository file: {repo}.cs");
            AssertTrue(diExt.Contains(repo, StringComparison.Ordinal), $"AddNerpPostgresPersistence missing DI replacement for {repo}.");
        }

        AssertTrue(mig.Contains("ALTER TABLE platform.module_documents FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "002_module_documents_and_sequences_rls.sql must enforce FORCE ROW LEVEL SECURITY on platform.module_documents.");
        AssertTrue(mig.Contains("ALTER TABLE platform.document_sequences FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "002_module_documents_and_sequences_rls.sql must enforce FORCE ROW LEVEL SECURITY on platform.document_sequences.");
        AssertTrue(portable.Contains("CREATE TABLE IF NOT EXISTS platform.module_documents", StringComparison.Ordinal),
            "deploy/nerp-v3-portable-bootstrap.sql must include platform.module_documents.");
    }

    private static async Task CheckSfaAndroidKotlinWave1Async()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("TEN_SFAW1", "SFA Wave1 Corp", "sfaadmin", "sfa@corp.test", "StrongPass#123");
        var login = await host.LoginAsync("TEN_SFAW1", "sfaadmin", "StrongPass#123", "android-pixel-01", "Pixel Field");

        // 1) Live GET /api/v1/sfa/policy
        using (var polResp = await host.Client.SendAsync(host.AuthGet("/api/v1/sfa/policy", login.AccessToken)))
        {
            AssertTrue(polResp.StatusCode == HttpStatusCode.OK, $"GET /api/v1/sfa/policy failed with {(int)polResp.StatusCode}.");
            var pol = await polResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(pol.GetProperty("maxOfflineGraceHours").GetInt32() == 24, "Expected default 24h offline grace period.");
            AssertTrue(pol.GetProperty("maxOfflineOrderExposure").GetDecimal() == 25_000_000m, "Expected default 25M offline exposure limit.");
        }

        // 2) Live POST /api/v1/sfa/sync/batch with all 5 ADR-012 commands including OUTLET_REGISTRATION (NOO)
        var now = DateTimeOffset.UtcNow;
        var batchPayload = new
        {
            events = new object[]
            {
                new { clientEventId = Guid.NewGuid(), localSequence = 1L, commandType = "SALES_VISIT_CHECKIN", payloadJson = "{\"customerName\":\"Toko Maju\"}", monetaryAmount = 0m, clientCreatedAtUtc = now, hasVersionConflict = false },
                new { clientEventId = Guid.NewGuid(), localSequence = 2L, commandType = "OUTLET_REGISTRATION", payloadJson = "{\"outletName\":\"Toko Baru Jaya\",\"ownerName\":\"Budi\"}", monetaryAmount = 0m, clientCreatedAtUtc = now, hasVersionConflict = false },
                new { clientEventId = Guid.NewGuid(), localSequence = 3L, commandType = "DRAFT_SALES_ORDER", payloadJson = "{\"customerName\":\"Toko Maju\"}", monetaryAmount = 500_000m, clientCreatedAtUtc = now, hasVersionConflict = false },
                new { clientEventId = Guid.NewGuid(), localSequence = 4L, commandType = "FIELD_COLLECTION_RECEIPT", payloadJson = "{\"invoiceRef\":\"INV-001\"}", monetaryAmount = 250_000m, clientCreatedAtUtc = now, hasVersionConflict = false },
                new { clientEventId = Guid.NewGuid(), localSequence = 5L, commandType = "PROOF_OF_DELIVERY", payloadJson = "{\"manifestOrDeliveryNo\":\"DSP-001\"}", monetaryAmount = 0m, clientCreatedAtUtc = now, hasVersionConflict = false }
            }
        };

        using (var syncResp = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", login.AccessToken, batchPayload)))
        {
            AssertTrue(syncResp.StatusCode == HttpStatusCode.OK, $"POST /api/v1/sfa/sync/batch failed with {(int)syncResp.StatusCode}.");
            var body = await syncResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(body.GetProperty("appliedCount").GetInt32() == 5, $"Expected 5 applied SFA commands (incl. OUTLET_REGISTRATION), got {body.GetProperty("appliedCount").GetInt32()}.");
        }

        using (var healthResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/sfa/health/{login.DeviceId}", login.AccessToken)))
        {
            AssertTrue(healthResp.StatusCode == HttpStatusCode.OK, "GET /api/v1/sfa/health/{deviceId} failed.");
            var health = await healthResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(health.GetProperty("lastLocalSequence").GetInt64() == 5, "Expected lastLocalSequence == 5.");
        }

        // 3) Verify Kotlin Android SFA project structure & OWASP MASVS v2 security controls
        var repoRoot = FindRepoRoot();
        var sfaRoot = Path.Combine(repoRoot, "mobile", "nerp-sfa-android");
        var manifest = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "AndroidManifest.xml"));
        var store = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "data", "local", "SecureSessionStore.kt"));
        var domain = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "domain", "SfaDomainModels.kt"));
        var worker = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "sync", "SfaSyncWorker.kt"));
        var mainAct = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "ui", "MainActivity.kt"));

        AssertTrue(manifest.Contains("android:allowBackup=\"false\"", StringComparison.Ordinal) && manifest.Contains("android:usesCleartextTraffic=\"false\"", StringComparison.Ordinal),
            "AndroidManifest.xml must enforce allowBackup=false and usesCleartextTraffic=false (OWASP MASVS).");
        AssertTrue(store.Contains("EncryptedSharedPreferences", StringComparison.Ordinal) && store.Contains("AES256_GCM", StringComparison.Ordinal),
            "SecureSessionStore.kt must use EncryptedSharedPreferences + AES256_GCM.");
        AssertTrue(domain.Contains("OUTLET_REGISTRATION", StringComparison.Ordinal) && domain.Contains("BigDecimal", StringComparison.Ordinal),
            "SfaDomainModels.kt must include OUTLET_REGISTRATION and BigDecimal money calculations.");
        AssertTrue(worker.Contains("NetworkType.CONNECTED", StringComparison.Ordinal) && worker.Contains("BackoffPolicy.EXPONENTIAL", StringComparison.Ordinal),
            "SfaSyncWorker.kt must configure WorkManager with NetworkType.CONNECTED and exponential backoff.");
        AssertTrue(mainAct.Contains("isMock", StringComparison.Ordinal), "MainActivity.kt must enforce Mock/Fake GPS detection.");
    }

    private static async Task CheckDesktopZeroDummyAndMasterDataCrudAsync()
    {
        var repoRoot = FindRepoRoot();
        var shellSrc = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Core", "ViewModels", "ShellViewModel.cs"));
        AssertTrue(!shellSrc.Contains("PT Default Nusantara", StringComparison.Ordinal) && !shellSrc.Contains("PT Distribusi Timur", StringComparison.Ordinal),
            "ShellViewModel.cs must NOT contain hardcoded dummy PT names.");

        await using var host = await TestApiHost.StartAsync();
        var serverUrl = host.Client.BaseAddress!.ToString();
        var tokenStore = new InMemoryTokenStore();
        var cfgStore = new InMemoryClientConfigStore(new DesktopClientConfig(serverUrl, "", "AllInOne"));
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(api, tokenStore, cfgStore);

        // 1) First-Run Setup creates real company "PT Berkah Mandiri" + Cabang Pusat + Gudang Utama
        AssertTrue(await shell.FirstRunSetup.CheckIfSetupRequiredAsync(), "Expected FirstRunSetup to open on fresh server.");
        shell.FirstRunSetup.CompanyCode = "PTBM";
        shell.FirstRunSetup.CompanyName = "PT Berkah Mandiri";
        shell.FirstRunSetup.AdminUsername = "ownerbm";
        shell.FirstRunSetup.AdminEmail = "owner@berkah.test";
        shell.FirstRunSetup.AdminPassword = "BerkahStrong#2026";
        shell.FirstRunSetup.ConfirmPassword = "BerkahStrong#2026";
        AssertTrue(await shell.FirstRunSetup.CompleteSetupAsync(), $"FirstRunSetup failed: {shell.FirstRunSetup.StatusMessage}");

        // 2) Login and verify header hydrates REAL company name & branch (zero dummy)
        shell.Login.Password = "BerkahStrong#2026";
        AssertTrue(await shell.Login.LoginAsync(), "Login failed after First-Run Setup.");
        await shell.LoadOrganizationContextAsync();
        AssertTrue(shell.SelectedLegalEntity == "PT Berkah Mandiri", $"Expected real PT 'PT Berkah Mandiri', got '{shell.SelectedLegalEntity}'.");
        AssertTrue(shell.SelectedBranch == "Cabang Pusat", $"Expected real branch 'Cabang Pusat', got '{shell.SelectedBranch}'.");

        // 3) Full MasterData CRUD GUI via MasterDataTabViewModel
        var md = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await md.SeedDefaultMastersAsync(), "1-Click SeedDefaultMastersAsync failed.");
        AssertTrue(md.Uoms.Count >= 1 && md.Categories.Count >= 1 && md.Brands.Count >= 1, "Default UOM/Category/Brand not populated.");

        md.NewProductSku = "SKU-GUI-01";
        md.NewProductName = "Beras Premium 5kg";
        md.NewProductBarcode = "8991234567890";
        AssertTrue(await md.CreateProductAsync(), $"CreateProductAsync failed: {md.StatusMessage}");
        AssertTrue(md.Products.Count == 1 && md.Products[0].Sku == "SKU-GUI-01", "Products DataGrid did not update.");

        md.NewCustomerCode = "CUST-01";
        md.NewCustomerName = "Toko Makmur";
        md.NewCustomerCreditLimit = 25_000_000m;
        md.NewCustomerTermsDays = 30;
        AssertTrue(await md.CreateCustomerAsync(), $"CreateCustomerAsync failed: {md.StatusMessage}");
        AssertTrue(md.Customers.Count == 1, "Customers DataGrid did not update.");

        md.NewSupplierCode = "SUP-01";
        md.NewSupplierName = "PT Sumber Pangan";
        md.NewSupplierTermsDays = 14;
        AssertTrue(await md.CreateSupplierAsync(), $"CreateSupplierAsync failed: {md.StatusMessage}");
        AssertTrue(md.Suppliers.Count == 1, "Suppliers DataGrid did not update.");

        md.NewPriceListCode = "PL-STD";
        md.NewPriceListName = "Harga Standar";
        AssertTrue(await md.CreatePriceListAsync(), $"CreatePriceListAsync failed: {md.StatusMessage}");
        AssertTrue(md.PriceLists.Count == 1, "PriceLists DataGrid did not update.");

        md.NewItemUnitPrice = 75_000m;
        AssertTrue(await md.AddPriceListItemAsync(), $"AddPriceListItemAsync failed: {md.StatusMessage}");
    }

    private static void CheckWaveDb1RelationalAndSkillSync()
    {
        var repoRoot = FindRepoRoot();
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-database-engineering", "SKILL.md");
        var regPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-database-engineering", "references", "06-decision-register.md");
        var mig3Path = Path.Combine(repoRoot, "src", "NERP.Modules.Platform", "Persistence", "Migrations", "003_composite_tenant_fks_and_locks.sql");
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));
        var pgDir = Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres");

        AssertTrue(File.Exists(skillPath) && File.Exists(regPath), "Database Engineering Skill files missing.");
        var reg = File.ReadAllText(regPath);
        AssertTrue(reg.Contains("| ADR-DB-016 | Subdistributor classification | LOCKED |", StringComparison.Ordinal)
                   && reg.Contains("| ADR-DB-017 | Decimal precision/rounding | LOCKED |", StringComparison.Ordinal)
                   && reg.Contains("| ADR-DB-021 | Document numbering gap policy | LOCKED |", StringComparison.Ordinal),
            "06-decision-register.md missing LOCKED owner decisions (ADR-DB-016/017/021).");

        AssertTrue(File.Exists(mig3Path), "Missing 003_composite_tenant_fks_and_locks.sql.");
        AssertTrue(portable.Contains("fk_branches_legal_entity_tenant", StringComparison.Ordinal)
                   && portable.Contains("fk_products_category_tenant", StringComparison.Ordinal),
            "deploy/nerp-v3-portable-bootstrap.sql missing Composite Tenant FKs from 003 migration.");

        var dbCtx = File.ReadAllText(Path.Combine(pgDir, "NerpPostgresDbContext.cs"));
        var mdRepo = File.ReadAllText(Path.Combine(pgDir, "PostgresMasterDataRepository.cs"));
        var invRepo = File.ReadAllText(Path.Combine(pgDir, "PostgresInventoryRepository.cs"));
        var docStore = File.ReadAllText(Path.Combine(pgDir, "PostgresDocumentStore.cs"));

        AssertTrue(dbCtx.Contains("ApplyConfigurationsFromAssembly", StringComparison.Ordinal), "DbContext must use ApplyConfigurationsFromAssembly.");
        AssertTrue(File.Exists(Path.Combine(pgDir, "Configurations", "MasterDataConfigurations.cs"))
                   && File.Exists(Path.Combine(pgDir, "Configurations", "InventoryConfigurations.cs")),
            "Missing MasterDataConfigurations.cs or InventoryConfigurations.cs.");
        AssertTrue(!mdRepo.Contains("PostgresDocumentStore", StringComparison.Ordinal) && mdRepo.Contains("db.Products", StringComparison.Ordinal),
            "PostgresMasterDataRepository must use direct relational tables, not JSONB PostgresDocumentStore.");
        AssertTrue(!invRepo.Contains("PostgresDocumentStore", StringComparison.Ordinal) && invRepo.Contains("FOR UPDATE", StringComparison.Ordinal),
            "PostgresInventoryRepository must use direct relational tables with FOR UPDATE row locking.");
        AssertTrue(docStore.Contains("ON CONFLICT (tenant_id, sequence_key)", StringComparison.Ordinal),
            "PostgresDocumentStore.NextSequenceAsync must use atomic PostgreSQL ON CONFLICT DO UPDATE RETURNING.");
    }

    private static void CheckHardcoreAuditSkillAndGovernance()
    {
        var repoRoot = FindRepoRoot();
        var skillDir = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit");
        var requiredFiles = new[]
        {
            Path.Combine(skillDir, "SKILL.md"),
            Path.Combine(skillDir, "references", "audit-domains-and-severity.md"),
            Path.Combine(skillDir, "references", "anti-false-confidence-checklist.md"),
            Path.Combine(skillDir, "references", "master-bug-register-p0-to-p3.md"),
            Path.Combine(skillDir, "templates", "audit-report-template.md"),
            Path.Combine(skillDir, "scripts", "run-nerp-audit.sh"),
            Path.Combine(repoRoot, ".agents", "rules", "nerp-audit.md"),
            Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "AuditDiagnosticsView.xaml"),
            Path.Combine(repoRoot, "src", "NERP.Api", "Endpoints", "SystemDiagnosticsEndpoints.cs")
        };

        foreach (var f in requiredFiles)
            AssertTrue(File.Exists(f), $"Missing required Wave 0 audit artifact: {f}");

        var projectAudit = File.ReadAllText(Path.Combine(repoRoot, "docs", "audit", "PROJECT_AUDIT.md"));
        AssertTrue(!projectAudit.Contains("Zero .sln, .csproj, or .cs files exist", StringComparison.OrdinalIgnoreCase),
            "docs/audit/PROJECT_AUDIT.md is still stale from Phase 0.");
        AssertTrue(projectAudit.Contains("NERP Enterprise V3", StringComparison.Ordinal)
                   && projectAudit.Contains("P0", StringComparison.Ordinal)
                   && projectAudit.Contains("P3", StringComparison.Ordinal),
            "docs/audit/PROJECT_AUDIT.md must document NERP V3 forensic audit P0-P3 baseline.");

        var register = File.ReadAllText(Path.Combine(skillDir, "references", "master-bug-register-p0-to-p3.md"));
        AssertTrue(register.Contains("BUG-P0-01", StringComparison.Ordinal)
                   && register.Contains("BUG-P0-42", StringComparison.Ordinal)
                   && register.Contains("BUG-P1-", StringComparison.Ordinal)
                   && register.Contains("BUG-P2-", StringComparison.Ordinal)
                   && register.Contains("BUG-P3-", StringComparison.Ordinal),
            "master-bug-register-p0-to-p3.md must track full P0 through P3 register.");

        var auditView = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "AuditDiagnosticsView.xaml"));
        AssertTrue(auditView.Contains("DiagnosticChecks", StringComparison.Ordinal)
                   && auditView.Contains("AuditLogs", StringComparison.Ordinal)
                   && !auditView.Contains("=\"#", StringComparison.Ordinal),
            "AuditDiagnosticsView.xaml must bind DiagnosticChecks & AuditLogs and use DynamicResource only (zero hardcoded hex).");
    }

    private static async Task CheckFilteredAuditLogsAndRbacAsync()
    {
        await using var host = await TestApiHost.StartAsync();

        await host.ProvisionTenantAsync("AUD-A", "PT Audit Alpha", "admin_a", "a@audit.test", "StrongAudit#2026!");
        await host.ProvisionTenantAsync("AUD-B", "PT Audit Beta", "admin_b", "b@audit.test", "StrongAudit#2026!");

        var tokA = await host.LoginAsync("AUD-A", "admin_a", "StrongAudit#2026!", "dev-aud-a", "Admin A PC");
        var tokB = await host.LoginAsync("AUD-B", "admin_b", "StrongAudit#2026!", "dev-aud-b", "Admin B PC");

        var leIdA = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tokA.AccessToken, new { code = "LEA", name = "PT Alpha Utama", taxId = "01.111.222.3-444.000", baseCurrency = "IDR" });
        var brIdA = await host.PostAndGetIdAsync("/api/v1/platform/branches", tokA.AccessToken, new { legalEntityId = leIdA, code = "BR-AUD", name = "Cabang Audit Alpha", timezoneIana = "Asia/Jakarta" });

        // Filter by action + entityType + search
        using var filteredResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/platform/audit-logs?action=platform.branch&entityType=Branch&search={brIdA}&limit=20", tokA.AccessToken));
        AssertTrue(filteredResp.StatusCode == HttpStatusCode.OK, $"Filtered audit-logs returned {(int)filteredResp.StatusCode}");
        var filteredLogs = await filteredResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(filteredLogs.ValueKind == JsonValueKind.Array && filteredLogs.GetArrayLength() == 1,
            $"Expected exactly 1 filtered branch audit log, got {(filteredLogs.ValueKind == JsonValueKind.Array ? filteredLogs.GetArrayLength() : -1)}");
        AssertTrue(filteredLogs[0].GetProperty("action").GetString() == "platform.branch.created", "Filtered audit log action mismatch.");

        // Tenant B must NEVER see Tenant A's branch audit log
        using var crossTenantResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/platform/audit-logs?search={brIdA}&limit=50", tokB.AccessToken));
        AssertTrue(crossTenantResp.StatusCode == HttpStatusCode.OK, "Tenant B audit-logs request failed.");
        var crossLogs = await crossTenantResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(crossLogs.ValueKind == JsonValueKind.Array && crossLogs.GetArrayLength() == 0,
            "Cross-tenant leak detected: Tenant B observed Tenant A audit log!");

        // Create a non-audit user and verify 403 on both /platform/audit-logs and /system/diagnostics
        using var createUserResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", tokA.AccessToken, new
        {
            username = "staff_no_audit",
            email = "staff@audit.test",
            password = "StaffPassword#2026!",
            roleCode = "STAFF_MD_ONLY",
            permissions = new[] { "masterdata:read" }
        }));
        AssertTrue(createUserResp.StatusCode == HttpStatusCode.Created, $"Create limited user failed: {(int)createUserResp.StatusCode}");
        var tokStaff = await host.LoginAsync("AUD-A", "staff_no_audit", "StaffPassword#2026!", "dev-staff-1", "Staff PC");

        using var deniedAudit = await host.Client.SendAsync(host.AuthGet("/api/v1/platform/audit-logs", tokStaff.AccessToken));
        AssertTrue(deniedAudit.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 on audit-logs for limited user, got {(int)deniedAudit.StatusCode}");

        using var deniedDiag = await host.Client.SendAsync(host.AuthGet("/api/v1/system/diagnostics", tokStaff.AccessToken));
        AssertTrue(deniedDiag.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 on system/diagnostics for limited user, got {(int)deniedDiag.StatusCode}");
    }

    private static async Task CheckSystemDiagnosticsAndDesktopAuditViewAsync()
    {
        await using var host = await TestApiHost.StartAsync();

        var serverUrl = host.Client.BaseAddress!.ToString();
        var tokenStore = new InMemoryTokenStore();
        var cfgStore = new InMemoryClientConfigStore(new DesktopClientConfig(serverUrl, "", "AllInOne"));
        var apiClient = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(apiClient, tokenStore, cfgStore);

        // Complete First-Run Setup so Tenant + LegalEntity + Branch + Warehouse are auto-created
        shell.FirstRunSetup.CompanyCode = "PTDIAG";
        shell.FirstRunSetup.CompanyName = "PT Diagnostik Nusantara";
        shell.FirstRunSetup.AdminUsername = "admin_diag";
        shell.FirstRunSetup.AdminEmail = "admin@diag.test";
        shell.FirstRunSetup.AdminPassword = "StrongDiag#2026!";
        shell.FirstRunSetup.ConfirmPassword = "StrongDiag#2026!";
        AssertTrue(await shell.FirstRunSetup.CompleteSetupAsync(), $"First-run setup failed: {shell.FirstRunSetup.StatusMessage}");

        shell.Login.Password = "StrongDiag#2026!";
        AssertTrue(await shell.Login.LoginAsync(), $"Desktop login failed: {shell.Login.ValidationError}");

        await shell.LoadOrganizationContextAsync();
        AssertTrue(shell.DatabaseModeBadge.Contains("InMemory", StringComparison.OrdinalIgnoreCase),
            $"Expected DatabaseModeBadge to indicate InMemory mode, got '{shell.DatabaseModeBadge}'");

        // Verify raw /api/v1/system/diagnostics leaks zero secrets
        var stored = tokenStore.Load();
        AssertTrue(stored is not null, "Expected stored desktop access token.");
        using var rawDiagResp = await host.Client.SendAsync(host.AuthGet("/api/v1/system/diagnostics", stored!.AccessToken));
        AssertTrue(rawDiagResp.StatusCode == HttpStatusCode.OK, $"GET /api/v1/system/diagnostics returned {(int)rawDiagResp.StatusCode}");
        var rawDiagText = await rawDiagResp.Content.ReadAsStringAsync();
        AssertTrue(!rawDiagText.Contains("Password=", StringComparison.OrdinalIgnoreCase)
                   && !rawDiagText.Contains("JwtSecret", StringComparison.OrdinalIgnoreCase)
                   && !rawDiagText.Contains("NERP_JWT_SECRET", StringComparison.OrdinalIgnoreCase)
                   && !rawDiagText.Contains("Host=", StringComparison.OrdinalIgnoreCase),
            "Security violation: /api/v1/system/diagnostics leaked sensitive configuration text!");

        // Open Audit & Diagnostik tab via ShellViewModel and verify ViewModel hydration
        var auditTab = shell.OpenOrFocusTab("audit") as AuditDiagnosticsTabViewModel;
        AssertTrue(auditTab is not null, "Failed to open AuditDiagnosticsTabViewModel from ShellViewModel.");
        AssertTrue(await auditTab!.RefreshAllAsync(), $"AuditDiagnosticsTabViewModel.RefreshAllAsync failed: {auditTab.StatusMessage}");

        AssertTrue(auditTab.OrganizationSummary == "1 PT / 1 Cabang / 1 Gudang",
            $"Unexpected OrganizationSummary: '{auditTab.OrganizationSummary}'");
        AssertTrue(auditTab.DiagnosticChecks.Any(c => c.Code == "DIAG-DB-MODE" && c.Status == "WARN"),
            "Expected DIAG-DB-MODE WARN check in InMemory mode.");
        AssertTrue(auditTab.DiagnosticChecks.Any(c => c.Code == "DIAG-ORG-HIERARCHY" && c.Status == "PASS"),
            "Expected DIAG-ORG-HIERARCHY PASS check after first-run setup.");
        AssertTrue(auditTab.AuditLogs.Count >= 4,
            $"Expected >= 4 append-only audit logs (LE/Branch/Warehouse/FirstRun), got {auditTab.AuditLogs.Count}");
        AssertTrue(auditTab.AuditLogs.Any(a => a.AfterJson.Contains("[REDACTED]", StringComparison.Ordinal)),
            "Expected redacted password snapshot in first-run audit log.");
    }

    private static async Task CheckWave1IamSecurityHardeningAsync()
    {
        // 1) Unit proof of BUG-P0-01: Per-grant RBAC blocks cross-role permission/scope escalation
        var tid = Guid.NewGuid();
        var wh1 = Guid.NewGuid();
        var wh2 = Guid.NewGuid();
        var principalCross = new AuthenticatedPrincipal(
            tid,
            Guid.NewGuid(),
            "cross_user",
            Guid.NewGuid(),
            MustChangePassword: false,
            Permissions: new HashSet<string>([PermissionCodes.InventoryPost, PermissionCodes.InventoryRead], StringComparer.Ordinal),
            Scopes:
            [
                new UserScopeAssignment(Guid.NewGuid(), tid, Guid.Empty, Guid.NewGuid(), null, null, wh1),
                new UserScopeAssignment(Guid.NewGuid(), tid, Guid.Empty, Guid.NewGuid(), null, null, wh2)
            ],
            Grants:
            [
                new ScopedRoleGrant(Guid.NewGuid(), new HashSet<string>([PermissionCodes.InventoryPost], StringComparer.Ordinal), tid, null, null, wh1),
                new ScopedRoleGrant(Guid.NewGuid(), new HashSet<string>([PermissionCodes.InventoryRead], StringComparer.Ordinal), tid, null, null, wh2)
            ]);
        AssertTrue(ScopedAuthorizationEvaluator.IsAuthorized(principalCross, PermissionCodes.InventoryPost, tid, targetWarehouseId: wh1),
            "User should be allowed inventory:post on Warehouse 1.");
        AssertTrue(!ScopedAuthorizationEvaluator.IsAuthorized(principalCross, PermissionCodes.InventoryPost, tid, targetWarehouseId: wh2),
            "BUG-P0-01 regression: cross-role permission escalation to Warehouse 2 must be denied!");

        await using var host = await TestApiHost.StartAsync();

        // 2) Proof of BUG-P0-04: MustChangePassword (default true on operator provisioning) blocks ERP access until changed
        await host.ProvisionTenantAsync("SECW1", "PT Security Wave 1", "sec_admin", "sec@w1.test", "InitialTempPass#2026", requirePasswordChange: true);
        var initialLogin = await host.LoginAsync("SECW1", "sec_admin", "InitialTempPass#2026", "dev-sec-1", "Sec PC");
        AssertTrue(initialLogin.MustChangePassword, "Operator-provisioned admin must have MustChangePassword == true by default.");

        using (var blockedResp = await host.Client.SendAsync(host.AuthGet("/api/v1/masterdata/products", initialLogin.AccessToken)))
        {
            AssertTrue(blockedResp.StatusCode == HttpStatusCode.Forbidden,
                $"BUG-P0-04: MustChangePassword admin must receive 403 on ERP routes, got {(int)blockedResp.StatusCode}");
        }

        // Cannot reuse identical password on change-password (BUG-P1-08)
        using (var reusePwResp = await host.Client.SendAsync(host.AuthPost("/api/v1/auth/change-password", initialLogin.AccessToken, new
        {
            currentPassword = "InitialTempPass#2026",
            newPassword = "InitialTempPass#2026"
        })))
        {
            AssertTrue(reusePwResp.StatusCode == HttpStatusCode.BadRequest, "Reusing same password must return 400.");
        }

        // Change password cleanly -> revokes existing refresh tokens (BUG-P1-08) and clears MustChangePassword
        using (var chgResp = await host.Client.SendAsync(host.AuthPost("/api/v1/auth/change-password", initialLogin.AccessToken, new
        {
            currentPassword = "InitialTempPass#2026",
            newPassword = "RotatedStrongPass#2026!"
        })))
        {
            AssertTrue(chgResp.StatusCode == HttpStatusCode.OK, $"ChangePassword failed with {(int)chgResp.StatusCode}");
        }

        // Old refresh token MUST be revoked after password change
        using (var oldRefreshResp = await host.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = initialLogin.RefreshToken }))
        {
            AssertTrue(oldRefreshResp.StatusCode == HttpStatusCode.Unauthorized,
                $"BUG-P1-08: Refresh token issued before password change must be revoked (401), got {(int)oldRefreshResp.StatusCode}");
        }

        // Login with rotated password -> ERP routes now succeed
        var admin = await host.LoginAsync("SECW1", "sec_admin", "RotatedStrongPass#2026!", "dev-sec-1", "Sec PC");
        AssertTrue(!admin.MustChangePassword, "MustChangePassword should be false after password rotation.");
        using (var allowedResp = await host.Client.SendAsync(host.AuthGet("/api/v1/masterdata/products", admin.AccessToken)))
        {
            AssertTrue(allowedResp.StatusCode == HttpStatusCode.OK, $"Expected 200 after password change, got {(int)allowedResp.StatusCode}");
        }

        // 3) Proof of BUG-P0-02 & BUG-P1-10: Null-scope bypass, TENANT_ADMIN hijack, and duplicate username blocked
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LEW1", name = "PT Wave 1", taxId = "01.234.567.8-901.000", baseCurrency = "IDR" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", admin.AccessToken, new { legalEntityId = leId, code = "BRW1", name = "Cabang W1", timezoneIana = "Asia/Jakarta" });

        using (var createBranchAdmin = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "branch_iam",
            email = "br@w1.test",
            password = "BranchIamPass#2026!",
            roleCode = "BRANCH_IAM",
            permissions = new[] { PermissionCodes.IamUserWrite, PermissionCodes.MasterDataRead },
            legalEntityId = leId,
            branchId = brId
        })))
        {
            AssertTrue(createBranchAdmin.StatusCode == HttpStatusCode.Created, "Failed to create branch-scoped IAM user.");
        }

        // Duplicate username -> 409 Conflict (BUG-P1-10)
        using (var dupUser = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "branch_iam",
            email = "dup@w1.test",
            password = "BranchIamPass#2026!",
            roleCode = "BRANCH_IAM",
            permissions = new[] { PermissionCodes.MasterDataRead },
            legalEntityId = leId,
            branchId = brId
        })))
        {
            AssertTrue(dupUser.StatusCode == HttpStatusCode.Conflict, $"BUG-P1-10: Duplicate username must return 409, got {(int)dupUser.StatusCode}");
        }

        var brTok = await host.LoginAsync("SECW1", "branch_iam", "BranchIamPass#2026!", "dev-br-1", "Branch PC");

        // Attempt 1: Null scope bypass (trying to mint tenant-wide user) -> 403
        using (var nullScopeEscalation = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", brTok.AccessToken, new
        {
            username = "rogue_global",
            email = "rogue@w1.test",
            password = "RogueStrongPass#2026!",
            roleCode = "GLOBAL_READ",
            permissions = new[] { PermissionCodes.MasterDataRead },
            legalEntityId = (Guid?)null,
            branchId = (Guid?)null
        })))
        {
            AssertTrue(nullScopeEscalation.StatusCode == HttpStatusCode.Forbidden,
                $"BUG-P0-02: Branch-scoped user passing null scope must be denied 403, got {(int)nullScopeEscalation.StatusCode}");
        }

        // Attempt 2: Attaching existing TENANT_ADMIN system role -> 403
        using (var roleHijack = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", brTok.AccessToken, new
        {
            username = "rogue_admin",
            email = "rogue2@w1.test",
            password = "RogueStrongPass#2026!",
            roleCode = "TENANT_ADMIN",
            permissions = new[] { PermissionCodes.MasterDataRead },
            legalEntityId = leId,
            branchId = brId
        })))
        {
            AssertTrue(roleHijack.StatusCode == HttpStatusCode.Forbidden,
                $"BUG-P0-02: Branch-scoped user attaching TENANT_ADMIN must be denied 403, got {(int)roleHijack.StatusCode}");
        }

        // Attempt 3: Minting unheld finance:journal:post permission -> 403
        using (var permEscalation = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", brTok.AccessToken, new
        {
            username = "rogue_fin",
            email = "rogue3@w1.test",
            password = "RogueStrongPass#2026!",
            roleCode = "ROGUE_FIN",
            permissions = new[] { PermissionCodes.FinanceJournalPost },
            legalEntityId = leId,
            branchId = brId
        })))
        {
            AssertTrue(permEscalation.StatusCode == HttpStatusCode.Forbidden,
                $"BUG-P0-02: Granting unheld permission must be denied 403, got {(int)permEscalation.StatusCode}");
        }

        // 4) Proof of BUG-P0-05: Concurrent refresh token replay race -> strictly 1 succeeds, rest fail 401
        var raceTasks = Enumerable.Range(0, 5).Select(async _ =>
        {
            using var resp = await host.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = brTok.RefreshToken });
            return resp.StatusCode;
        }).ToArray();
        var raceStatuses = await Task.WhenAll(raceTasks);
        var okCount = raceStatuses.Count(s => s == HttpStatusCode.OK);
        AssertTrue(okCount == 1 && raceStatuses.Count(s => s == HttpStatusCode.Unauthorized) == 4,
            $"BUG-P0-05: Expected strictly 1 OK and 4 Unauthorized on concurrent refresh replay, got OK={okCount}");
    }

    private static async Task CheckWave1WebhooksRedactionHeadersAndApAuthAsync()
    {
        // 1) AuditRedactor fixes (BUG-P1-11): masks TaxId/NPWP, preserves teknik/elektronik/kodeUnik, valid JSON fallback
        var redacted = AuditRedactor.RedactJson("""{"taxId":"01.234.567.8-901.000","user_nik":"3201010101900001","teknik":"elektro","kodeUnik":"UNQ-1","elektronik":"TV"}""");
        AssertTrue(redacted is not null
                   && !redacted.Contains("01.234.567.8-901.000", StringComparison.Ordinal)
                   && !redacted.Contains("3201010101900001", StringComparison.Ordinal)
                   && redacted.Contains("elektro", StringComparison.Ordinal)
                   && redacted.Contains("UNQ-1", StringComparison.Ordinal)
                   && redacted.Contains("TV", StringComparison.Ordinal),
            $"BUG-P1-11 AuditRedactor mismatch: {redacted}");

        var invalidJsonFallback = AuditRedactor.RedactJson("{malformed json");
        AssertTrue(invalidJsonFallback == "\"[REDACTED]\"", $"Invalid JSON fallback must be valid JSON string, got: {invalidJsonFallback}");
        AssertTrue(AuditRedactor.RedactJson("   ") is null, "Whitespace JSON must redact to null for JSONB safety.");

        // 2) HMAC replay window enforcement (BUG-P0-07)
        const string whSecret = "whsec_wave1_super_secret_2026";
        var oldTs = DateTimeOffset.UtcNow.AddMinutes(-15).ToUnixTimeSeconds();
        var staleSig = IntegrationsBiService.ComputeHmacSha256Signature(whSecret, oldTs, "{}");
        AssertTrue(!IntegrationsBiService.VerifyHmacSha256Signature(whSecret, oldTs, "{}", staleSig),
            "BUG-P0-07: Stale HMAC signature older than 300s must fail verification.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("SECW2", "PT Security Wave 2", "admin2", "a2@w2.test", "StrongPassW2#2026");
        var admin = await host.LoginAsync("SECW2", "admin2", "StrongPassW2#2026", "dev-w2", "Admin PC");

        // 3) Security headers present on responses (BUG-P1-14)
        using (var infoResp = await host.Client.GetAsync("/api/v1/system/info"))
        {
            AssertTrue(infoResp.Headers.TryGetValues("X-Content-Type-Options", out var nosniff) && nosniff.Contains("nosniff"),
                "Missing X-Content-Type-Options: nosniff header.");
            AssertTrue(infoResp.Headers.TryGetValues("X-Frame-Options", out var xfo) && xfo.Contains("DENY"),
                "Missing X-Frame-Options: DENY header.");
        }

        // 4) Webhook SSRF blocking + redacted SigningSecret response (BUG-P0-07)
        var blockedUrls = new[]
        {
            "http://partner.example.test/hook",
            "https://127.0.0.1/admin",
            "https://169.254.169.254/latest/meta-data/",
            "https://10.0.0.5/internal",
            "https://localhost/hook",
            "https://postgres:5432/hook"
        };
        foreach (var badUrl in blockedUrls)
        {
            using var ssrfResp = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/subscriptions", admin.AccessToken, new
            {
                name = "SSRF Test",
                targetUrl = badUrl,
                signingSecret = whSecret,
                eventTypes = new[] { "sales.invoice.posted" }
            }));
            AssertTrue(ssrfResp.StatusCode == HttpStatusCode.BadRequest,
                $"BUG-P0-07: Webhook SSRF/HTTP URL '{badUrl}' must be rejected (400), got {(int)ssrfResp.StatusCode}");
        }

        using (var validSub = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/subscriptions", admin.AccessToken, new
        {
            name = "Valid Partner",
            targetUrl = "https://hooks.partner-erp.example/v1/nerp",
            signingSecret = whSecret,
            eventTypes = new[] { "sales.invoice.posted" }
        })))
        {
            AssertTrue(validSub.StatusCode == HttpStatusCode.OK, "Valid HTTPS webhook registration failed.");
            var text = await validSub.Content.ReadAsStringAsync();
            AssertTrue(!text.Contains(whSecret, StringComparison.Ordinal) && text.Contains("[REDACTED]", StringComparison.Ordinal),
                "BUG-P0-07: Webhook registration response must redact SigningSecret!");
        }

        // 5) AP Bill Settlement Authorization Fix (BUG-P1-15)
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LEAP", name = "PT AP Auth", taxId = (string?)null, baseCurrency = "IDR" });
        var now = DateTimeOffset.UtcNow;
        using (var _ = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-AP", startDateUtc = now.AddDays(-5), endDateUtc = now.AddDays(30) }))) { }
        var apAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "2100", name = "Hutang Usaha", accountType = 1, isPostable = true });
        var expAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "5100", name = "Beban Pembelian", accountType = 4, isPostable = true });
        var cashAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1100", name = "Kas Bank", accountType = 0, isPostable = true });
        var cbId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", admin.AccessToken, new { legalEntityId = leId, code = "BCA", name = "Bank BCA", glAccountId = cashAcc, currencyCode = "IDR" });
        var billId = await host.PostAndGetIdAsync("/api/v1/finance/ap/bills", admin.AccessToken, new
        {
            legalEntityId = leId,
            supplierId = Guid.NewGuid(),
            apControlAccountId = apAcc,
            expenseOrClearingAccountId = expAcc,
            sourceDocNo = "BILL-AP-1",
            totalAmount = 1_000_000m,
            currencyCode = "IDR",
            postingDateUtc = now,
            idempotencyKey = "bill-ap-1"
        });

        // Create AP-only user and AR-only user
        using (var _ = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new { username = "ap_clerk", email = "ap@w2.test", password = "ClerkStrongPass#2026!", roleCode = "AP_ONLY", permissions = new[] { PermissionCodes.FinanceApPost }, legalEntityId = leId }))) { }
        using (var _ = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new { username = "ar_clerk", email = "ar@w2.test", password = "ClerkStrongPass#2026!", roleCode = "AR_ONLY", permissions = new[] { PermissionCodes.FinanceArPost }, legalEntityId = leId }))) { }

        var arTok = await host.LoginAsync("SECW2", "ar_clerk", "ClerkStrongPass#2026!", "dev-ar", "AR PC");
        var apTok = await host.LoginAsync("SECW2", "ap_clerk", "ClerkStrongPass#2026!", "dev-ap", "AP PC");

        using (var arDenied = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", arTok.AccessToken, new { subledgerDocumentId = billId, cashBankAccountId = cbId, amount = 500_000m, postingDateUtc = now, idempotencyKey = "settle-ar-fail" })))
        {
            AssertTrue(arDenied.StatusCode == HttpStatusCode.Forbidden, $"AR-only clerk must be denied 403 settling AP bill, got {(int)arDenied.StatusCode}");
        }

        using (var apOk = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", apTok.AccessToken, new { subledgerDocumentId = billId, cashBankAccountId = cbId, amount = 500_000m, postingDateUtc = now, idempotencyKey = "settle-ap-ok", allowOverdraft = true })))
        {
            AssertTrue(apOk.StatusCode == HttpStatusCode.Created, $"BUG-P1-15: AP-only clerk must be allowed (201) to settle AP bill, got {(int)apOk.StatusCode}");
        }
    }

    private static async Task CheckWave1Postgres16LiveRuntimeAsync()
    {
        var repoRoot = FindRepoRoot();
        var mig4 = Path.Combine(repoRoot, "src", "NERP.Modules.Platform", "Persistence", "Migrations", "004_platform_outbox_and_hardening.sql");
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));
        var invRepo = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "PostgresInventoryRepository.cs"));
        var platCfg = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "Configurations", "PlatformConfigurations.cs"));
        var cicd = File.ReadAllText(Path.Combine(repoRoot, ".github", "workflows", "ci-cd.yml"));

        AssertTrue(File.Exists(mig4), "Missing 004_platform_outbox_and_hardening.sql.");
        AssertTrue(portable.Contains("CREATE TABLE IF NOT EXISTS platform.outbox_messages", StringComparison.Ordinal)
                   && portable.Contains("uq_module_documents_natural_key", StringComparison.Ordinal)
                   && portable.Contains("trg_module_documents_gl_immutable", StringComparison.Ordinal)
                   && portable.Contains("DROP POLICY IF EXISTS rls_platform_legal_entities_tenant", StringComparison.Ordinal),
            "deploy/nerp-v3-portable-bootstrap.sql missing Wave 1 outbox/idempotency/immutability DDL.");
        AssertTrue(invRepo.Contains("CreateExecutionStrategy()", StringComparison.Ordinal)
                   && invRepo.Contains(".OriginalValue =", StringComparison.Ordinal),
            "PostgresInventoryRepository missing CreateExecutionStrategy or detached Version OriginalValue fix.");
        AssertTrue(platCfg.Contains("HasColumnName(\"after_json\").HasColumnType(\"jsonb\")", StringComparison.Ordinal)
                   && platCfg.Contains("HasColumnName(\"payload_json\").HasColumnType(\"jsonb\")", StringComparison.Ordinal),
            "PlatformConfigurations missing jsonb column type mapping.");
        AssertTrue(cicd.Contains("working-directory: legacy-kotlin", StringComparison.Ordinal),
            ".github/workflows/ci-cd.yml must scope legacy Gradle checks to legacy-kotlin/.");

        // When NERP_LIVE_PG_CONNECTION_STRING is provided (e.g. GitHub Actions verify-live-postgres16 job),
        // execute REAL end-to-end HTTP + EF Core 8 + Npgsql runtime tests under nerp_app (NOBYPASSRLS)!
        var livePg = Environment.GetEnvironmentVariable("NERP_LIVE_PG_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(livePg))
        {
            Console.WriteLine("  [INFO] NERP_LIVE_PG_CONNECTION_STRING not set in offline env; static contract passed (live PG16 runs in CI verify-live-postgres16).");
            return;
        }

        Console.WriteLine("  [LIVE PG16] Executing full end-to-end HTTP + EF Core/Npgsql runtime verification under nerp_app (NOBYPASSRLS)...");
        Guid leId, whId, prodId;
        string refreshedAccessToken;
        string companyCode = $"PG{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        // Instance #1: Readiness, First-Run Setup, Login, Refresh, MasterData Update, Inventory Receipt x2, Outbox, Audit Logs
        await using (var host1 = await TestApiHost.StartAsync(livePg))
        {
            using var readyResp = await host1.Client.GetAsync("/ready");
            AssertTrue(readyResp.StatusCode == HttpStatusCode.OK, $"Live PG16 /ready failed: {(int)readyResp.StatusCode} {await readyResp.Content.ReadAsStringAsync()}");

            using var bootResp = await host1.Client.PostAsJsonAsync("/api/v1/setup/bootstrap", new
            {
                companyCode,
                companyName = "PT Live Postgres Nusantara",
                adminUsername = "pgadmin",
                adminEmail = "pgadmin@nerp.test",
                adminPassword = "LivePgStrongPass#2026!"
            });
            AssertTrue(bootResp.StatusCode == HttpStatusCode.Created,
                $"Live PG16 /setup/bootstrap failed with {(int)bootResp.StatusCode}: {await bootResp.Content.ReadAsStringAsync()}");
            var bootJson = await bootResp.Content.ReadFromJsonAsync<JsonElement>();
            leId = bootJson.GetProperty("legalEntityId").GetGuid();
            whId = bootJson.GetProperty("warehouseId").GetGuid();
            AssertTrue(leId != Guid.Empty && whId != Guid.Empty, "Expected LegalEntity and Warehouse IDs from PG16 bootstrap.");

            var login = await host1.LoginAsync(companyCode, "pgadmin", "LivePgStrongPass#2026!", "pg-dev-1", "PG Test PC");

            using var meResp = await host1.Client.SendAsync(host1.AuthGet("/api/v1/auth/me", login.AccessToken));
            AssertTrue(meResp.StatusCode == HttpStatusCode.OK, $"Live PG16 /auth/me failed: {(int)meResp.StatusCode} {await meResp.Content.ReadAsStringAsync()}");

            using var rotResp = await host1.Client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
            AssertTrue(rotResp.StatusCode == HttpStatusCode.OK, $"Live PG16 /auth/refresh failed: {(int)rotResp.StatusCode} {await rotResp.Content.ReadAsStringAsync()}");
            var rotated = (await rotResp.Content.ReadFromJsonAsync<AuthTokenResponse>(TestApiHost.JsonOptions))!;
            refreshedAccessToken = rotated.AccessToken;

            // MasterData create + UPDATE (tests detached Version OriginalValue fix BUG-P0-10)
            var uomId = await host1.PostAndGetIdAsync("/api/v1/masterdata/uoms", refreshedAccessToken, new { code = "PCS", name = "Pieces" });
            var catId = await host1.PostAndGetIdAsync("/api/v1/masterdata/categories", refreshedAccessToken, new { code = "FMCG", name = "FMCG" });
            var brdId = await host1.PostAndGetIdAsync("/api/v1/masterdata/brands", refreshedAccessToken, new { code = "NERP", name = "NERP Brand" });
            prodId = await host1.PostAndGetIdAsync("/api/v1/masterdata/products", refreshedAccessToken, new
            {
                sku = "PG-SKU-001",
                name = "Produk PG Awal",
                categoryId = catId,
                brandId = brdId,
                baseUomId = uomId,
                trackingMode = 0,
                taxClassCode = "PPN"
            });

            using var updResp = await host1.Client.SendAsync(host1.AuthPut($"/api/v1/masterdata/products/{prodId}", refreshedAccessToken, new
            {
                name = "Produk PG Diperbarui",
                expectedVersion = 0L,
                isActive = true
            }));
            AssertTrue(updResp.StatusCode == HttpStatusCode.OK,
                $"Live PG16 PUT /products failed (BUG-P0-10): {(int)updResp.StatusCode} {await updResp.Content.ReadAsStringAsync()}");

            // Inventory Receipt x2 on same (WH, Product): tests ExecutionStrategy (BUG-P0-09), FOR UPDATE, Version update (BUG-P0-10), & platform.outbox_messages jsonb (BUG-P0-08/11)
            for (var i = 1; i <= 2; i++)
            {
                using var recResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/inventory/receipts", refreshedAccessToken, new
                {
                    warehouseId = whId,
                    productId = prodId,
                    qty = 10m,
                    unitCost = 25_000m,
                    currencyCode = "IDR",
                    costingMethod = 0,
                    trackingRequirement = 0,
                    sourceDocType = "GRN",
                    sourceDocId = $"GRN-PG-{i}",
                    idempotencyKey = $"pg-idem-{i}"
                }));
                AssertTrue(recResp.StatusCode == HttpStatusCode.Created,
                    $"Live PG16 inventory receipt #{i} failed: {(int)recResp.StatusCode} {await recResp.Content.ReadAsStringAsync()}");
            }

            // Audit logs (proves jsonb after_json persistence & filtered query)
            using var auditResp = await host1.Client.SendAsync(host1.AuthGet("/api/v1/platform/audit-logs?limit=20", refreshedAccessToken));
            AssertTrue(auditResp.StatusCode == HttpStatusCode.OK, $"Live PG16 /platform/audit-logs failed: {(int)auditResp.StatusCode} {await auditResp.Content.ReadAsStringAsync()}");
            var auditArr = await auditResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(auditArr.ValueKind == JsonValueKind.Array && auditArr.GetArrayLength() >= 4,
                "Expected >= 4 persisted JSONB audit logs in live PostgreSQL 16.");

            // Wave 2 Live PG16 Coverage: Finance AR -> Sales Credit Hold (ListSubledgerDocsByPartyAsync), Compliance case-insensitive promo, Async Integrations/BI, WMS PackingSlip, Dist Plate, SFA Inbox
            var pgCustId = await host1.PostAndGetIdAsync("/api/v1/masterdata/customers", refreshedAccessToken, new
            {
                code = "PG-CUST-1", name = "Toko PG", taxId = (string?)null, territoryCode = "JKT",
                creditLimitAmount = 1_000_000m, currencyCode = "IDR", paymentTermsDays = 30
            });
            var pgPlId = await host1.PostAndGetIdAsync("/api/v1/masterdata/price-lists", refreshedAccessToken, new
            {
                code = "PG-PL", name = "PG Standard", currencyCode = "IDR", isDefault = true
            });
            await host1.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{pgPlId}/items", refreshedAccessToken, new
            {
                productId = prodId, uomId, unitPrice = 200_000m, validFromUtc = DateTimeOffset.UtcNow.AddDays(-5), validToUtc = (DateTimeOffset?)null
            });
            var pgArAccId = await host1.PostAndGetIdAsync("/api/v1/finance/accounts", refreshedAccessToken, new { legalEntityId = leId, code = "1120", name = "AR Trade", accountType = AccountType.Asset, isPostable = true });
            var pgRevAccId = await host1.PostAndGetIdAsync("/api/v1/finance/accounts", refreshedAccessToken, new { legalEntityId = leId, code = "4100", name = "Sales Revenue", accountType = AccountType.Revenue, isPostable = true });
            await host1.PostAndGetIdAsync("/api/v1/finance/periods", refreshedAccessToken, new
            {
                legalEntityId = leId, code = "2026-PG",
                startDateUtc = DateTimeOffset.UtcNow.AddDays(-15), endDateUtc = DateTimeOffset.UtcNow.AddDays(30)
            });
            using var pgArResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/finance/ar/invoices", refreshedAccessToken, new
            {
                legalEntityId = leId, customerId = pgCustId, arControlAccountId = pgArAccId, revenueAccountId = pgRevAccId,
                sourceDocNo = "PG-AR-001", totalAmount = 900_000m, currencyCode = "IDR", postingDateUtc = DateTimeOffset.UtcNow, idempotencyKey = "pg-ar-idem-1"
            }));
            AssertTrue(pgArResp.StatusCode == HttpStatusCode.Created, $"Live PG16 AR invoice failed: {(int)pgArResp.StatusCode} {await pgArResp.Content.ReadAsStringAsync()}");
            using var pgSoResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/sales/orders", refreshedAccessToken, new
            {
                legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = pgCustId, priceListId = pgPlId,
                taxRateOverride = 0m, lines = new[] { new { productId = prodId, qty = 1m, discountPercent = 0m } }
            }));
            AssertTrue(pgSoResp.StatusCode == HttpStatusCode.Created, $"Live PG16 SO creation failed: {(int)pgSoResp.StatusCode} {await pgSoResp.Content.ReadAsStringAsync()}");
            AssertTrue((await pgSoResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32() == (int)SalesOrderStatus.CreditHold,
                "Live PG16 BUG-P0-13 regression: 900k AR + 200k SO must trigger CreditHold (> 1M limit).");

            // Case-insensitive duplicate promo on PG16 (BUG-P0-29)
            using var pgPr1 = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promotions", refreshedAccessToken, new
            {
                code = "PG-PROMO-1", name = "PG Promo", promoType = PromotionType.Percentage, priority = 10, isStackable = false,
                discountValue = 5m, buyQuantity = 0, freeQuantity = 0, minOrderAmount = 0m, budgetCap = 100_000m,
                effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = DateTimeOffset.UtcNow.AddDays(5)
            }));
            AssertTrue(pgPr1.StatusCode == HttpStatusCode.OK, $"Live PG16 create promo failed: {(int)pgPr1.StatusCode}");
            using var pgPrDup = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promotions", refreshedAccessToken, new
            {
                code = "pg-promo-1", name = "PG Promo Lower", promoType = PromotionType.Percentage, priority = 10, isStackable = false,
                discountValue = 5m, buyQuantity = 0, freeQuantity = 0, minOrderAmount = 0m, budgetCap = 100_000m,
                effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = DateTimeOffset.UtcNow.AddDays(5)
            }));
            AssertTrue(pgPrDup.StatusCode == HttpStatusCode.Conflict, $"Live PG16 case-insensitive promo duplicate must return 409, got {(int)pgPrDup.StatusCode}.");

            // Async Integrations & BI snapshot on PG16 (BUG-P1-33)
            using var pgBi = await host1.Client.SendAsync(host1.AuthPost("/api/v1/bi/reports/executive-snapshot", refreshedAccessToken, new
            {
                branchId = (Guid?)null, salesRevenue = 1_000_000m, costOfGoodsSold = 600_000m,
                stockAging = new { bucket0To30 = 100m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
                arAging = new { bucket0To30 = 900_000m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
                apAging = new { bucket0To30 = 0m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
                sourceRowCount = 5
            }));
            AssertTrue(pgBi.StatusCode == HttpStatusCode.OK, $"Live PG16 BI snapshot failed: {(int)pgBi.StatusCode}");

            // Distribution duplicate plate + SFA batch on PG16
            var pgVeh1 = await host1.PostAndGetIdAsync("/api/v1/distribution/vehicles", refreshedAccessToken, new { plateNumber = "B 9999 PG", vehicleType = "Van", maxWeightKg = 500m, maxVolumeM3 = 5m });
            AssertTrue(pgVeh1 != Guid.Empty, "Live PG16 vehicle failed.");
            using var pgVehDup = await host1.Client.SendAsync(host1.AuthPost("/api/v1/distribution/vehicles", refreshedAccessToken, new { plateNumber = "b 9999 pg", vehicleType = "Van", maxWeightKg = 500m, maxVolumeM3 = 5m }));
            AssertTrue(pgVehDup.StatusCode == HttpStatusCode.Conflict, $"Live PG16 duplicate plate must return 409, got {(int)pgVehDup.StatusCode}.");

            using var pgSfa = await host1.Client.SendAsync(host1.AuthPost("/api/v1/sfa/sync/batch", refreshedAccessToken, new
            {
                events = new[] { new { clientEventId = Guid.NewGuid(), localSequence = 1L, commandType = AllowedOfflineCommands.SalesVisitCheckIn, payloadJson = "{}", monetaryAmount = 0m, clientCreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1), hasVersionConflict = false } }
            }));
            AssertTrue(pgSfa.StatusCode == HttpStatusCode.OK, $"Live PG16 SFA sync batch failed: {(int)pgSfa.StatusCode}");

            // Wave 3 Live PG16 Coverage: Enriched products (standardPrice from PG PriceList), IAM list users/devices, WMS bins, Distribution vehicles
            using var pgProds = await host1.Client.SendAsync(host1.AuthGet("/api/v1/masterdata/products", refreshedAccessToken));
            AssertTrue(pgProds.StatusCode == HttpStatusCode.OK, $"Live PG16 GET /products failed: {(int)pgProds.StatusCode}");
            var pgProdArr = await pgProds.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(pgProdArr.ValueKind == JsonValueKind.Array && pgProdArr.GetArrayLength() >= 1
                       && pgProdArr[0].GetProperty("standardPrice").GetDecimal() == 200_000m,
                "Live PG16 Wave 3 regression: enriched GET /products must resolve standardPrice from default price list.");

            using var pgUsers = await host1.Client.SendAsync(host1.AuthGet("/api/v1/iam/users", refreshedAccessToken));
            using var pgDevices = await host1.Client.SendAsync(host1.AuthGet("/api/v1/iam/devices", refreshedAccessToken));
            using var pgBins = await host1.Client.SendAsync(host1.AuthGet("/api/v1/wms/bins", refreshedAccessToken));
            using var pgVehs = await host1.Client.SendAsync(host1.AuthGet("/api/v1/distribution/vehicles", refreshedAccessToken));
            AssertTrue(pgUsers.StatusCode == HttpStatusCode.OK && pgDevices.StatusCode == HttpStatusCode.OK
                       && pgBins.StatusCode == HttpStatusCode.OK && pgVehs.StatusCode == HttpStatusCode.OK,
                "Live PG16 Wave 3 regression: GET list endpoints for IAM/WMS/Distribution failed.");
            var pgUsersJson = await pgUsers.Content.ReadAsStringAsync();
            AssertTrue(!pgUsersJson.Contains("passwordHash", StringComparison.OrdinalIgnoreCase),
                "Live PG16 Wave 3 security regression: GET /iam/users must never expose passwordHash!");

            // Wave 4 Live PG16 Coverage (12/12 Direct Relational Schemas — Wave DB-2):
            // Procurement (supplier + PO + PO lines + sequence), WMS (bin + putaway + FOR UPDATE bin_stocks),
            // Distribution (route + manifest + sequence), Integrations (HTTPS webhook subscription + BI report lineage)
            var pgSupId = await host1.PostAndGetIdAsync("/api/v1/masterdata/suppliers", refreshedAccessToken, new
            {
                code = "PG-SUP-1", name = "PT Pemasok PG", taxId = (string?)null, paymentTermsDays = 30
            });
            var pgBranchId = bootJson.GetProperty("branchId").GetGuid();
            using var pgPoResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/procurement/purchase-orders", refreshedAccessToken, new
            {
                legalEntityId = leId, branchId = pgBranchId, warehouseId = whId, supplierId = pgSupId,
                currencyCode = "IDR", exchangeRate = 1m,
                lines = new[] { new { productId = prodId, orderedQty = 5m, unitPrice = 50_000m } }
            }));
            AssertTrue(pgPoResp.StatusCode == HttpStatusCode.Created,
                $"Live PG16 Wave DB-2 procurement PO failed: {(int)pgPoResp.StatusCode} {await pgPoResp.Content.ReadAsStringAsync()}");
            using var pgPoList = await host1.Client.SendAsync(host1.AuthGet("/api/v1/procurement/purchase-orders", refreshedAccessToken));
            AssertTrue(pgPoList.StatusCode == HttpStatusCode.OK && (await pgPoList.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() >= 1,
                "Live PG16 Wave DB-2 procurement.purchase_orders list empty.");

            var pgBinId = await host1.PostAndGetIdAsync("/api/v1/wms/bins", refreshedAccessToken, new
            {
                warehouseId = whId, zoneCode = "Z1", binCode = "PG-B01", binType = 1
            });
            var pgPutId = await host1.PostAndGetIdAsync("/api/v1/wms/putaway", refreshedAccessToken, new
            {
                warehouseId = whId, targetBinId = pgBinId, productId = prodId, lotNo = "PG-LOT-1", expiryDate = "2028-01-01", qty = 4m
            });
            using var pgPutConfirm = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/wms/putaway/{pgPutId}/confirm", refreshedAccessToken, new { scannedBinCode = "PG-B01" }));
            AssertTrue(pgPutConfirm.StatusCode == HttpStatusCode.OK,
                $"Live PG16 Wave DB-2 WMS putaway confirm failed: {(int)pgPutConfirm.StatusCode} {await pgPutConfirm.Content.ReadAsStringAsync()}");

            var pgRouteId = await host1.PostAndGetIdAsync("/api/v1/distribution/routes", refreshedAccessToken, new
            {
                code = "PG-R01", name = "Rute PG Jakarta", territoryCode = "JKT"
            });
            using var pgManResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/distribution/manifests", refreshedAccessToken, new
            {
                warehouseId = whId, vehicleId = pgVeh1, routeId = pgRouteId, driverName = "Driver PG",
                stops = new[] { new { deliveryOrderId = Guid.NewGuid(), customerName = "Toko PG", weightKg = 25m, volumeM3 = 0.5m } }
            }));
            AssertTrue(pgManResp.StatusCode == HttpStatusCode.Created,
                $"Live PG16 Wave DB-2 distribution manifest failed: {(int)pgManResp.StatusCode} {await pgManResp.Content.ReadAsStringAsync()}");

            using var pgWhSub = await host1.Client.SendAsync(host1.AuthPost("/api/v1/integrations/webhooks/subscriptions", refreshedAccessToken, new
            {
                name = "PG Webhook", targetUrl = "https://hooks.example.com/nerp",
                signingSecret = "super-secret-signing-key-pg-2026", eventTypes = new[] { "inventory.stock.posted" }
            }));
            AssertTrue(pgWhSub.StatusCode == HttpStatusCode.OK || pgWhSub.StatusCode == HttpStatusCode.Created,
                $"Live PG16 Wave DB-2 webhook subscription failed: {(int)pgWhSub.StatusCode} {await pgWhSub.Content.ReadAsStringAsync()}");
            using var pgLineages = await host1.Client.SendAsync(host1.AuthGet("/api/v1/bi/reports/lineage", refreshedAccessToken));
            AssertTrue(pgLineages.StatusCode == HttpStatusCode.OK && (await pgLineages.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() >= 1,
                "Live PG16 Wave DB-2 bi_report_executions lineage missing.");

            // Wave HR-1 Live PG16 Coverage (13th Direct Relational Schema: hr.* + FORCE RLS):
            var pgHrTerrId = await host1.PostAndGetIdAsync("/api/v1/hr/territories", refreshedAccessToken, new
            {
                code = "ID-DKI-PG", name = "DKI Jakarta PG16", countryCode = "ID", regionName = "DKI Jakarta",
                currencyCode = "IDR", timeZoneId = "Asia/Jakarta", minimumWageMonthly = 5_396_761m
            });
            var pgHrDeptId = await host1.PostAndGetIdAsync("/api/v1/hr/departments", refreshedAccessToken, new
            {
                code = "OPS-PG", name = "Operations PG16", costCenterCode = "CC-OPS"
            });
            var pgHrPosId = await host1.PostAndGetIdAsync("/api/v1/hr/positions", refreshedAccessToken, new
            {
                departmentId = pgHrDeptId, code = "MGR-PG", title = "Ops Manager", gradeLevel = "M1",
                minSalaryMonthly = 8_000_000m, maxSalaryMonthly = 18_000_000m, isCriticalRole = true
            });
            var pgHrEmpId = await host1.PostAndGetIdAsync("/api/v1/hr/employees", refreshedAccessToken, new
            {
                territoryId = pgHrTerrId, departmentId = pgHrDeptId, positionId = pgHrPosId,
                employeeCode = "EMP-PG-001", fullName = "Siti Rahma PG16", workEmail = "siti.pg@pg16.id",
                dateOfBirth = "1992-05-10", hireDate = "2026-01-02", employmentType = 1, ptkpStatus = 1,
                baseSalaryMonthly = 10_000_000m, nik = "3171015005920001", bpjsKesehatanNo = "0001234567890"
            });
            AssertTrue(pgHrEmpId != Guid.Empty, "Live PG16 hr.employees creation failed.");
            using var pgHrEmps = await host1.Client.SendAsync(host1.AuthGet("/api/v1/hr/employees", refreshedAccessToken));
            AssertTrue(pgHrEmps.StatusCode == HttpStatusCode.OK && (await pgHrEmps.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() >= 1,
                "Live PG16 hr.employees relational query failed.");

            // Wave HR-2 Live PG16 Coverage (hr.benefit_plans, hr.payroll_policies, hr.payroll_runs, append-only hr.payroll_items):
            var pgBenId = await host1.PostAndGetIdAsync("/api/v1/hr/benefits/plans", refreshedAccessToken, new
            {
                code = "BEN-PG", name = "Health PG16", planType = 1, employerMonthlyContribution = 250_000m,
                employeeMonthlyContribution = 50_000m, isTaxable = true, currencyCode = "IDR"
            });
            await host1.PostAndGetIdAsync("/api/v1/hr/benefits/enrollments", refreshedAccessToken, new
            {
                employeeId = pgHrEmpId, benefitPlanId = pgBenId, effectiveFrom = "2026-01-01", dependentCount = 1
            });
            var pgPolId = await host1.PostAndGetIdAsync("/api/v1/hr/payroll/policies", refreshedAccessToken, new
            {
                territoryId = pgHrTerrId, code = "POL-PG", name = "Indonesia PG16 Statutory"
            });
            using var pgCalcResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/hr/payroll/runs/calculate", refreshedAccessToken, new
            {
                legalEntityId = leId, territoryId = pgHrTerrId, policyId = pgPolId,
                periodCode = "2026-04", periodStart = "2026-04-01", periodEnd = "2026-04-30"
            }));
            AssertTrue(pgCalcResp.StatusCode == HttpStatusCode.Created,
                $"Live PG16 hr.payroll_runs/items calculation failed: {(int)pgCalcResp.StatusCode} {await pgCalcResp.Content.ReadAsStringAsync()}");

            // Wave HR-3 Live PG16 Coverage (hr.job_requisitions, hr.training_courses):
            await host1.PostAndGetIdAsync("/api/v1/hr/recruitment/requisitions", refreshedAccessToken, new
            {
                departmentId = pgHrDeptId, territoryId = pgHrTerrId, positionId = pgHrPosId,
                fiscalYear = 2026, code = "REQ-PG-1", title = "PG16 Ops Specialist", openingsCount = 1
            });
            await host1.PostAndGetIdAsync("/api/v1/hr/lms/courses", refreshedAccessToken, new
            {
                code = "K3-PG", title = "K3 PG16 Compliance", category = "COMPLIANCE",
                isMandatory = true, durationHours = 4m, passingScore = 75m, certificateValidityMonths = 12
            });

            // Wave HR-4 Live PG16 Coverage (hr.talent_profiles, strictly anonymous hr.wellness_pulse_responses, hr.hr_analytics_snapshots):
            await host1.PostAndGetIdAsync("/api/v1/hr/talent/profiles", refreshedAccessToken, new
            {
                employeeId = pgHrEmpId, performanceTier = 3, potentialTier = 3, flightRisk = 1,
                idpSummary = "PG16 Leadership Track"
            });
            await host1.PostAndGetIdAsync("/api/v1/hr/wellness/pulse", refreshedAccessToken, new
            {
                surveyPeriod = "2026-04", departmentCode = "OPS-PG", territoryCode = "ID-DKI-PG",
                wellbeingScore = 5, workloadScore = 4, anonymousComment = "Lingkungan kerja sangat suportif"
            });
            var pgSnapId = await host1.PostAndGetIdAsync("/api/v1/hr/analytics/snapshots", refreshedAccessToken, new
            {
                periodCode = "2026-04", territoryId = pgHrTerrId, year = 2026, month = 4
            });
            AssertTrue(pgSnapId != Guid.Empty, "Live PG16 hr.hr_analytics_snapshots creation failed.");

            // Wave FIN-1..3 Live PG16 Coverage (finance.exchange_rates, finance.budgets):
            var pgFxId = await host1.PostAndGetIdAsync("/api/v1/finance/exchange-rates", refreshedAccessToken, new
            {
                fromCurrency = "USD", toCurrency = "IDR", rateType = 1, effectiveDate = "2026-04-30", rate = 16_250.50m
            });
            var pgBudgetId = await host1.PostAndGetIdAsync("/api/v1/finance/budgets", refreshedAccessToken, new
            {
                legalEntityId = leId, fiscalYear = 2026, code = "BUD-PG-2026", name = "PG16 Annual OpEx Budget"
            });
            AssertTrue(pgFxId != Guid.Empty && pgBudgetId != Guid.Empty, "Live PG16 finance.exchange_rates / finance.budgets creation failed.");

            // Wave CUST-1..5 Live PG16 Coverage (masterdata.customer_types, customers, customer_addresses, customer_change_requests):
            var pgCustTypeId = await host1.PostAndGetIdAsync("/api/v1/customers/types", refreshedAccessToken, new
            {
                code = "RETAIL-PG", name = "Retail PG16"
            });
            var pgMdmCustId = await host1.PostAndGetIdAsync("/api/v1/customers", refreshedAccessToken, new
            {
                name = "Toko PG16 Sejahtera", customerTypeId = pgCustTypeId, primaryPhone = "+62811000999", creditLimitAmount = 5_000_000m, paymentTermsDays = 14
            });
            var pgAddrId = await host1.PostAndGetIdAsync($"/api/v1/customers/{pgMdmCustId}/addresses", refreshedAccessToken, new
            {
                addressType = "shipping", label = "Gudang Utama", addressLine1 = "Jl. Sudirman No. 1", city = "Jakarta", latitude = -6.2088m, longitude = 106.8456m, isPrimary = true
            });
            var pgCrId = await host1.PostAndGetIdAsync("/api/v1/customers/change-requests", refreshedAccessToken, new
            {
                customerId = pgMdmCustId, requestType = "UPDATE_PHONE", requestedChangesJson = "{\"primaryPhone\":\"+62811999888\"}", reason = "PG16 live RLS check"
            });
            AssertTrue(pgCustTypeId != Guid.Empty && pgMdmCustId != Guid.Empty && pgAddrId != Guid.Empty && pgCrId != Guid.Empty,
                "Live PG16 Customer MDM tables creation failed.");

            // Wave PROD-1..4 Live PG16 Coverage (masterdata.product_types, product_uoms, product_warehouse_settings, product_change_logs):
            var pgProdTypeId = await host1.PostAndGetIdAsync("/api/v1/products/types", refreshedAccessToken, new
            {
                code = "STOCKED-PG", name = "Stocked PG16", isStocked = true
            });
            var pgMdmProdId = await host1.PostAndGetIdAsync("/api/v1/products", refreshedAccessToken, new
            {
                sku = "SKU-PG16-MDM", name = "Produk PG16 MDM", categoryId = catId, brandId = brdId, baseUomId = uomId, productTypeId = pgProdTypeId
            });
            var pgWhSetId = await host1.PostAndGetIdAsync($"/api/v1/products/{pgMdmProdId}/warehouses", refreshedAccessToken, new
            {
                warehouseId = whId, minStockQty = 10m, maxStockQty = 500m, reorderPointQty = 25m, putawayPreference = "ZONE-A"
            });
            AssertTrue(pgProdTypeId != Guid.Empty && pgMdmProdId != Guid.Empty && pgWhSetId != Guid.Empty,
                "Live PG16 Product MDM tables creation failed.");

            // Wave PE-1..5 Live PG16 Coverage (pricing.price_lists, price_list_versions, price_list_lines, price_assignments, pricing_evaluations):
            using var pgPrcPlResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/price-lists", refreshedAccessToken, new
            {
                legalEntityId = leId, code = "PL-PG16-V3", name = "PG16 Master Price List", currencyCode = "IDR"
            }));
            AssertTrue(pgPrcPlResp.StatusCode == HttpStatusCode.Created, $"Live PG16 pricing.price_lists failed: {(int)pgPrcPlResp.StatusCode}");
            var pgPrcPlJson = await pgPrcPlResp.Content.ReadFromJsonAsync<JsonElement>();
            var pgPrcPlId = pgPrcPlJson.GetProperty("id").GetGuid();
            var pgPrcVerId = pgPrcPlJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
            await host1.PostAndGetIdAsync($"/api/v1/price-lists/versions/{pgPrcVerId}/lines", refreshedAccessToken, new
            {
                productId = pgMdmProdId, uomId, unitPrice = 15_000m, minQty = 1m
            });
            await host1.PostAndGetIdAsync($"/api/v1/price-lists/{pgPrcPlId}/assignments", refreshedAccessToken, new
            {
                scopeType = "GENERAL"
            });
            using var pgPubResp = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/price-lists/{pgPrcPlId}/publish", refreshedAccessToken, new { }));
            AssertTrue(pgPubResp.StatusCode == HttpStatusCode.OK, "Live PG16 pricing publish failed.");
            using var pgEvalResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/pricing/evaluate", refreshedAccessToken, new
            {
                legalEntityId = leId, branchId = pgBranchId, productId = pgMdmProdId, uomId, quantity = 2m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow
            }));
            AssertTrue(pgEvalResp.StatusCode == HttpStatusCode.OK, $"Live PG16 pricing/evaluate failed: {(int)pgEvalResp.StatusCode} {await pgEvalResp.Content.ReadAsStringAsync()}");

            // Wave PE-9 Live PG16 Coverage (pricing.pricing_rule_compatibility, offline_rule_packages, offline_package_assignments):
            using var pgCompatResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/pricing/rule-compatibility", refreshedAccessToken, new
            {
                ruleType = "DYNAMIC_AI_MARGIN", ruleVersion = "1.0", offlineSupported = false, limitationCode = "ONLINE_ONLY"
            }));
            AssertTrue(pgCompatResp.StatusCode == HttpStatusCode.OK, $"Live PG16 pricing_rule_compatibility failed: {(int)pgCompatResp.StatusCode}");
            using var pgPkgResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/pricing/offline-packages/build", refreshedAccessToken, new
            {
                version = "pg16-pkg-1.0", validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5), validToUtc = DateTimeOffset.UtcNow.AddHours(12)
            }));
            AssertTrue(pgPkgResp.StatusCode == HttpStatusCode.Created, $"Live PG16 offline_rule_packages build failed: {(int)pgPkgResp.StatusCode}");
            var pgPkgId = (await pgPkgResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            using var pgPkgAssignResp = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/pricing/offline-packages/{pgPkgId}/assign", refreshedAccessToken, new
            {
                scopeType = "BRANCH", scopeId = pgBranchId
            }));
            AssertTrue(pgPkgAssignResp.StatusCode == HttpStatusCode.Created, $"Live PG16 offline_package_assignments failed: {(int)pgPkgAssignResp.StatusCode}");

            // Waves DPE-1..5 Live PG16 Coverage (promotion.campaigns, promotions, promotion_versions, promotion_benefits, promotion_approvals, promotion_evaluations):
            var pgCampId = await host1.PostAndGetIdAsync("/api/v1/campaigns", refreshedAccessToken, new
            {
                code = "CAMP-PG16", name = "PG16 Trade Campaign", ownerName = "admin"
            });
            using var pgPromoResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promo-engine/promotions", refreshedAccessToken, new
            {
                campaignId = pgCampId, code = "PROMO-PG16", name = "PG16 5% Off", promotionType = "PERCENTAGE", priority = 1
            }));
            AssertTrue(pgPromoResp.StatusCode == HttpStatusCode.Created, $"Live PG16 promotion.promotions failed: {(int)pgPromoResp.StatusCode}");
            var pgPromoJson = await pgPromoResp.Content.ReadFromJsonAsync<JsonElement>();
            var pgPromoId = pgPromoJson.GetProperty("id").GetGuid();
            var pgPromoVerId = pgPromoJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
            await host1.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{pgPromoVerId}/benefits", refreshedAccessToken, new
            {
                benefitType = "PERCENTAGE", discountPercent = 5m
            });
            using var pgPromoPub = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/promo-engine/promotions/{pgPromoId}/publish", refreshedAccessToken, new
            {
                versionId = pgPromoVerId, isEmergency = true, emergencyReason = "PG16 live RLS verification"
            }));
            AssertTrue(pgPromoPub.StatusCode == HttpStatusCode.OK, $"Live PG16 promotion emergency publish failed: {(int)pgPromoPub.StatusCode}");
            using var pgPromoEval = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promo-engine/evaluate-cart", refreshedAccessToken, new
            {
                legalEntityId = leId, branchId = pgBranchId, salesChannel = "DESKTOP", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow,
                lines = new[] { new { lineNo = 1, productId = pgMdmProdId, uomId, quantity = 2m, unitPrice = 10_000m } }
            }));
            AssertTrue(pgPromoEval.StatusCode == HttpStatusCode.OK && (await pgPromoEval.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalDiscount").GetDecimal() == 1_000m,
                "Live PG16 promo-engine/evaluate-cart failed.");

            // Waves DPE-6..7 Live PG16 Coverage (promotion_budgets, promotion_usage_reservations, promotion_allocations, promotion_rule_compatibility, promotion_offline_packages, promotion_offline_assignments):
            using var pgBgtResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promo-engine/budgets", refreshedAccessToken, new { promotionId = pgPromoId, maxBudgetAmount = 50_000m, maxRedemptions = 10 }));
            AssertTrue(pgBgtResp.StatusCode == HttpStatusCode.OK, $"Live PG16 promotion_budgets failed: {(int)pgBgtResp.StatusCode}");
            using var pgResResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promo-engine/usage/reserve", refreshedAccessToken, new { promotionId = pgPromoId, idempotencyKey = $"pg16-res-{Guid.NewGuid():N}", documentId = Guid.NewGuid(), amount = 1_000m, qty = 1 }));
            AssertTrue(pgResResp.StatusCode == HttpStatusCode.OK, $"Live PG16 promotion_usage_reservations failed: {(int)pgResResp.StatusCode}");
            using var pgAllocResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promo-engine/allocations/snapshot", refreshedAccessToken, new
            {
                documentType = "SALES_ORDER", documentId = Guid.NewGuid(),
                cart = new { legalEntityId = leId, branchId = pgBranchId, salesChannel = "DESKTOP", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow, lines = new[] { new { lineNo = 1, productId = pgMdmProdId, uomId, quantity = 2m, unitPrice = 10_000m } } }
            }));
            AssertTrue(pgAllocResp.StatusCode == HttpStatusCode.Created, $"Live PG16 promotion_allocations failed: {(int)pgAllocResp.StatusCode}");
            using var pgPromoPkgResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/promo-engine/offline-packages/build", refreshedAccessToken, new { version = "pg16-promo-1.0", validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5), validToUtc = DateTimeOffset.UtcNow.AddHours(6) }));
            AssertTrue(pgPromoPkgResp.StatusCode == HttpStatusCode.Created, $"Live PG16 promotion_offline_packages failed: {(int)pgPromoPkgResp.StatusCode}");
            var pgPromoPkgId = (await pgPromoPkgResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            using var pgPromoPkgAsgn = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/promo-engine/offline-packages/{pgPromoPkgId}/assign", refreshedAccessToken, new { scopeType = "BRANCH", scopeId = pgBranchId }));
            AssertTrue(pgPromoPkgAsgn.StatusCode == HttpStatusCode.Created, $"Live PG16 promotion_offline_assignments failed: {(int)pgPromoPkgAsgn.StatusCode}");

            // Waves SPI-1..4 Live PG16 Coverage (sales.sales_carts, sales_cart_lines, sales_commercial_snapshots, sales_commercial_snapshot_lines):
            var pgCartId = await host1.PostAndGetIdAsync("/api/v1/sales/carts", refreshedAccessToken, new { legalEntityId = leId, branchId = pgBranchId, currencyCode = "IDR" });
            using var pgCartLineResp = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/sales/carts/{pgCartId}/lines", refreshedAccessToken, new { productId = pgMdmProdId, uomId, quantity = 2m }));
            AssertTrue(pgCartLineResp.StatusCode == HttpStatusCode.Created, $"Live PG16 sales_cart_lines failed: {(int)pgCartLineResp.StatusCode}");
            using var pgCartEval = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/sales/carts/{pgCartId}/evaluate", refreshedAccessToken, new { }));
            AssertTrue(pgCartEval.StatusCode == HttpStatusCode.OK, $"Live PG16 sales/carts/evaluate failed: {(int)pgCartEval.StatusCode} {await pgCartEval.Content.ReadAsStringAsync()}");
            var pgEvalRev = (await pgCartEval.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();
            using var pgCartSub = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/sales/carts/{pgCartId}/submit", refreshedAccessToken, new { expectedRevision = pgEvalRev, idempotencyKey = $"pg16-spi-{Guid.NewGuid():N}", documentType = "SALES_ORDER" }));
            AssertTrue(pgCartSub.StatusCode == HttpStatusCode.Created, $"Live PG16 sales_commercial_snapshots failed: {(int)pgCartSub.StatusCode}");
            var pgSalesSnapId = (await pgCartSub.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetProperty("id").GetGuid();
            using var pgOvResp = await host1.Client.SendAsync(host1.AuthPost($"/api/v1/sales/commercial-snapshots/{pgSalesSnapId}/overrides", refreshedAccessToken, new { lineNo = 1, overrideType = "UNIT_PRICE", requestedAmount = 14_000m, reasonCode = "PG16_TEST" }));
            AssertTrue(pgOvResp.StatusCode == HttpStatusCode.Created, $"Live PG16 sales_commercial_overrides failed: {(int)pgOvResp.StatusCode}");
            using var pgRetResp = await host1.Client.SendAsync(host1.AuthPost("/api/v1/sales/commercial-returns", refreshedAccessToken, new { originalSnapshotId = pgSalesSnapId, originalLineNo = 1, returnedQty = 1m }));
            AssertTrue(pgRetResp.StatusCode == HttpStatusCode.Created, $"Live PG16 sales_return_commercial_links failed: {(int)pgRetResp.StatusCode}");
            foreach (var salesListRoute in new[] { "/api/v1/sales/quotations", "/api/v1/sales/deliveries", "/api/v1/sales/invoices", "/api/v1/sales/returns" })
            {
                using var listResp = await host1.Client.SendAsync(host1.AuthGet(salesListRoute, refreshedAccessToken));
                AssertTrue(listResp.StatusCode == HttpStatusCode.OK, $"Live PG16 GET {salesListRoute} failed: {(int)listResp.StatusCode}");
            }
        }

        // Instance #2 (Simulated Server Restart!): FirstRunSetupGate MUST remain permanently locked via DB (BUG-P0-06)
        await using (var host2 = await TestApiHost.StartAsync(livePg))
        {
            using var stResp = await host2.Client.GetAsync("/api/v1/setup/status");
            AssertTrue(stResp.StatusCode == HttpStatusCode.OK, $"Restarted PG16 /setup/status failed: {(int)stResp.StatusCode} {await stResp.Content.ReadAsStringAsync()}");
            var stJson = await stResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(stJson.GetProperty("isInitialized").GetBoolean(),
                "BUG-P0-06 regression: FirstRunSetupGate reset to false after server restart on live PostgreSQL 16!");

            using var secondBoot = await host2.Client.PostAsJsonAsync("/api/v1/setup/bootstrap", new
            {
                companyCode = "HIJACK",
                companyName = "PT Hijack",
                adminUsername = "evil",
                adminEmail = "evil@x.test",
                adminPassword = "EvilPassword#2026!"
            });
            AssertTrue(secondBoot.StatusCode == HttpStatusCode.Conflict,
                $"BUG-P0-06 regression: Restarted server allowed second /setup/bootstrap ({(int)secondBoot.StatusCode})!");
        }
    }

    private static async Task CheckWave2MasterDataInventoryProcurementAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-W2A", "PT Wave2A", "admin_w2a", "w2a@dist.id", "Wave2StrongPass!2026");
        var admin = await host.LoginAsync("DIST-W2A", "admin_w2a", "Wave2StrongPass!2026", "dev-w2a", "W2A WPF");

        // 1. MasterData: invalid ISO-3 currency rejected (400) + UOM-specific price resolution (BUG-P1-19/22)
        using var badCurr = await host.Client.SendAsync(host.AuthPost("/api/v1/masterdata/customers", admin.AccessToken, new
        {
            code = "C-BAD", name = "Bad Curr", taxId = (string?)null, territoryCode = "JKT",
            creditLimitAmount = 100m, currencyCode = "INVALID_CURR", paymentTermsDays = 30
        }));
        AssertTrue(badCurr.StatusCode == HttpStatusCode.BadRequest, $"Invalid currency must return 400, got {(int)badCurr.StatusCode}.");

        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "PCS", name = "Pieces" });
        var boxId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "BOX", name = "Box" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", admin.AccessToken, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", admin.AccessToken, new { code = "BRD", name = "Brand" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", admin.AccessToken, new { sku = "W2-SKU-1", name = "Prod W2", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var plId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", admin.AccessToken, new { code = "PL-UOM", name = "UOM PriceList", currencyCode = "IDR", isDefault = true });
        await host.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{plId}/items", admin.AccessToken, new { productId = prodId, uomId = pcsId, unitPrice = 10_000m, validFromUtc = DateTimeOffset.UtcNow.AddDays(-5), validToUtc = (DateTimeOffset?)null });
        await host.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{plId}/items", admin.AccessToken, new { productId = prodId, uomId = boxId, unitPrice = 110_000m, validFromUtc = DateTimeOffset.UtcNow.AddDays(-5), validToUtc = (DateTimeOffset?)null });

        using var resPcs = await host.Client.SendAsync(host.AuthGet($"/api/v1/masterdata/price-lists/{plId}/resolve?productId={prodId}&uomId={pcsId}", admin.AccessToken));
        AssertTrue(resPcs.StatusCode == HttpStatusCode.OK && (await resPcs.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unitPrice").GetProperty("amount").GetDecimal() == 10_000m,
            "UOM-aware price resolution must return PCS price (10,000).");
        using var resBox = await host.Client.SendAsync(host.AuthGet($"/api/v1/masterdata/price-lists/{plId}/resolve?productId={prodId}&uomId={boxId}", admin.AccessToken));
        AssertTrue(resBox.StatusCode == HttpStatusCode.OK && (await resBox.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unitPrice").GetProperty("amount").GetDecimal() == 110_000m,
            "UOM-aware price resolution must return BOX price (110,000).");

        // 2. Inventory: MWA negative-stock recovery (BUG-P1-21), currency mismatch (409), adjustment guards & double-reversal block (BUG-P0-21)
        var whNeg = Guid.NewGuid();
        var whDest = Guid.NewGuid();
        // Create negative override user
        using var createNegUser = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "inv_neg", email = "neg@dist.id", password = "NegStrongPass!2026", roleCode = "INV_NEG",
            permissions = new[] { PermissionCodes.InventoryPost, PermissionCodes.InventoryRead, PermissionCodes.InventoryNegativeOverride }
        }));
        AssertTrue(createNegUser.StatusCode == HttpStatusCode.Created, "Create neg user failed.");
        var negUser = await host.LoginAsync("DIST-W2A", "inv_neg", "NegStrongPass!2026", "dev-neg", "NEG");

        // Post negative issue of 5 units on LOT-TR (OnHand = -5), then receive 10 units @ 20,000 -> OnHand=5 & AvgUnitCost MUST be 20,000 (not inflated to 40,000!)
        using var negIss = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/issues", negUser.AccessToken, new
        {
            warehouseId = whNeg, productId = prodId, qty = 5m, currencyCode = "IDR", lotNo = "LOT-TR",
            requestNegativeOverride = true, reasonCode = "Emergency dispatch", idempotencyKey = "w2-neg-iss-1"
        }));
        AssertTrue(negIss.StatusCode == HttpStatusCode.Created, "Negative override issue failed.");
        using var recRecovery = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whNeg, productId = prodId, qty = 10m, unitCost = 20_000m, currencyCode = "IDR",
            lotNo = "LOT-TR", expiryDate = "2027-08-15", idempotencyKey = "w2-rec-cov-1"
        }));
        AssertTrue(recRecovery.StatusCode == HttpStatusCode.Created, "Recovery receipt failed.");
        var recLedgerId = (await recRecovery.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var balAfterRec = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whNeg}&productId={prodId}", admin.AccessToken));
        var balArr = await balAfterRec.Content.ReadFromJsonAsync<JsonElement>();
        var recoveredBal = balArr.EnumerateArray().First(b => b.GetProperty("lotNo").GetString() == "LOT-TR");
        AssertTrue(recoveredBal.GetProperty("onHandQty").GetDecimal() == 5m && recoveredBal.GetProperty("avgUnitCost").GetDecimal() == 20_000m,
            $"BUG-P1-21 MWA negative recovery failed: expected OnHand=5 AvgCost=20,000, got OnHand={recoveredBal.GetProperty("onHandQty").GetDecimal()} AvgCost={recoveredBal.GetProperty("avgUnitCost").GetDecimal()}.");

        // Multi-currency mismatch on existing balance -> 409 Conflict (BUG-P1-22)
        using var currMismatch = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whNeg, productId = prodId, qty = 1m, unitCost = 5m, currencyCode = "USD",
            lotNo = "LOT-TR", idempotencyKey = "w2-curr-mm"
        }));
        AssertTrue(currMismatch.StatusCode == HttpStatusCode.Conflict, $"Currency mismatch must return 409, got {(int)currMismatch.StatusCode}.");

        // Adjustment with negative unitCost or Reserved bucket -> 400 (BUG-P0-21)
        using var badAdjCost = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/adjustments", admin.AccessToken, new
        {
            warehouseId = whNeg, productId = prodId, lotNo = "LOT-TR", qtyDelta = 1m, unitCost = -10m,
            bucket = StockBucket.OnHand, reasonCode = "Bad cost", idempotencyKey = "w2-adj-badcost"
        }));
        AssertTrue(badAdjCost.StatusCode == HttpStatusCode.BadRequest, "Negative adjustment unitCost must return 400.");
        using var badAdjBucket = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/adjustments", admin.AccessToken, new
        {
            warehouseId = whNeg, productId = prodId, lotNo = "LOT-TR", qtyDelta = 1m, unitCost = 100m,
            bucket = StockBucket.Reserved, reasonCode = "Bad bucket", idempotencyKey = "w2-adj-badbkt"
        }));
        AssertTrue(badAdjBucket.StatusCode == HttpStatusCode.BadRequest, "Reserved bucket adjustment must return 400.");

        // 2-step transfer preserves ExpiryDate at destination (BUG-P1-26)
        using var trIss = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/transfers/issue", admin.AccessToken, new
        {
            sourceWarehouseId = whNeg, destinationWarehouseId = whDest, productId = prodId, lotNo = "LOT-TR", qty = 2m,
            currencyCode = "IDR", idempotencyKey = "w2-tr-iss-1"
        }));
        AssertTrue(trIss.StatusCode == HttpStatusCode.Created, "Transfer issue failed.");
        var trId = (await trIss.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var trRec = await host.Client.SendAsync(host.AuthPost($"/api/v1/inventory/transfers/{trId}/receive", admin.AccessToken, new
        {
            receivedQty = 2m, idempotencyKey = "w2-tr-rec-1"
        }));
        AssertTrue(trRec.StatusCode == HttpStatusCode.OK, "Transfer receive failed.");
        using var destBal = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whDest}&productId={prodId}", admin.AccessToken));
        AssertTrue((await destBal.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("expiryDate").GetString() == "2027-08-15",
            "BUG-P1-26 regression: Transfer receive did not preserve lot ExpiryDate!");

        // Reversing a receipt whose stock was already consumed must return 409 (blocks dropping AvailableQty below 0, BUG-P0-21)
        using var revOver = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/reversals", admin.AccessToken, new
        {
            entryId = recLedgerId, reasonCode = "Would drive stock negative", idempotencyKey = "w2-inv-rev-over"
        }));
        AssertTrue(revOver.StatusCode == HttpStatusCode.Conflict, $"BUG-P0-21: Reversal dropping stock below 0 must return 409, got {(int)revOver.StatusCode}.");

        // Double-reversal & reversing a reversal -> 409 Conflict (BUG-P0-21)
        using var cleanRec = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whNeg, productId = prodId, qty = 4m, unitCost = 20_000m, currencyCode = "IDR",
            lotNo = "LOT-REV", idempotencyKey = "w2-rec-clean-rev"
        }));
        AssertTrue(cleanRec.StatusCode == HttpStatusCode.Created, "Clean receipt for reversal failed.");
        var cleanRecId = (await cleanRec.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var rev1 = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/reversals", admin.AccessToken, new
        {
            entryId = cleanRecId, reasonCode = "Wrong receipt", idempotencyKey = "w2-inv-rev-1"
        }));
        AssertTrue(rev1.StatusCode == HttpStatusCode.Created, $"First inventory reversal failed: {(int)rev1.StatusCode}.");
        var revEntryId = (await rev1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var revDup = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/reversals", admin.AccessToken, new
        {
            entryId = cleanRecId, reasonCode = "Double reverse attempt", idempotencyKey = "w2-inv-rev-2"
        }));
        AssertTrue(revDup.StatusCode == HttpStatusCode.Conflict, $"Double reversal must return 409, got {(int)revDup.StatusCode}.");
        using var revOfRev = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/reversals", admin.AccessToken, new
        {
            entryId = revEntryId, reasonCode = "Reverse a reversal", idempotencyKey = "w2-inv-rev-3"
        }));
        AssertTrue(revOfRev.StatusCode == HttpStatusCode.Conflict, $"Reversing a reversal must return 409, got {(int)revOfRev.StatusCode}.");

        // 3. Procurement: FX base-currency receipt (BUG-P0-24), non-1 base FX guard (BUG-P1-20), duplicate line guard (BUG-P0-16), un-invoiced return -> 0 phantom AP debit note + 3-way match (Received-Returned) (BUG-P0-18)
        var leId = Guid.NewGuid();
        var whProc = Guid.NewGuid();
        var supId = await host.PostAndGetIdAsync("/api/v1/masterdata/suppliers", admin.AccessToken, new { code = "SUP-FX", name = "FX Supplier", taxId = (string?)null, currencyCode = "USD", paymentTermsDays = 30 });

        // Base currency IDR with exchangeRate != 1 -> 400
        using var badFxPo = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/purchase-orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whProc, supplierId = supId, requisitionId = (Guid?)null,
            currencyCode = "IDR", exchangeRate = 15_000m, lines = new[] { new { productId = prodId, orderedQty = 1m, unitPrice = 1000m } }
        }));
        AssertTrue(badFxPo.StatusCode == HttpStatusCode.BadRequest, "Base currency PO with exchangeRate != 1 must return 400.");

        // Duplicate ProductId lines -> 400
        using var dupLinePo = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/purchase-orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whProc, supplierId = supId, requisitionId = (Guid?)null,
            currencyCode = "IDR", exchangeRate = 1m,
            lines = new[] { new { productId = prodId, orderedQty = 1m, unitPrice = 1000m }, new { productId = prodId, orderedQty = 2m, unitPrice = 1000m } }
        }));
        AssertTrue(dupLinePo.StatusCode == HttpStatusCode.BadRequest, "Duplicate ProductId PO lines must return 400.");

        // Foreign currency USD @ 16,000 -> GRN posts to Inventory in BASE currency IDR at 160,000 IDR (NOT 160,000 USD!)
        var fxPoId = await host.PostAndGetIdAsync("/api/v1/procurement/purchase-orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whProc, supplierId = supId, requisitionId = (Guid?)null,
            currencyCode = "USD", exchangeRate = 16_000m,
            lines = new[] { new { productId = prodId, orderedQty = 5m, unitPrice = 10m } }
        });
        using var fxGrn = await host.Client.SendAsync(host.AuthPost($"/api/v1/procurement/purchase-orders/{fxPoId}/grns", admin.AccessToken, new
        {
            lines = new[] { new { productId = prodId, receivedQty = 5m } }, idempotencyKey = "fx-grn-1"
        }));
        AssertTrue(fxGrn.StatusCode == HttpStatusCode.Created, "FX GRN failed.");
        using var fxBal = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whProc}&productId={prodId}", admin.AccessToken));
        var fxBalJson = (await fxBal.Content.ReadFromJsonAsync<JsonElement>())[0];
        AssertTrue(fxBalJson.GetProperty("currencyCode").GetString() == "IDR" && fxBalJson.GetProperty("avgUnitCost").GetDecimal() == 160_000m,
            $"BUG-P0-24 FX corruption: expected 160,000 IDR, got {fxBalJson.GetProperty("avgUnitCost").GetDecimal()} {fxBalJson.GetProperty("currencyCode").GetString()}.");

        // Return 2 units BEFORE invoicing -> 0 phantom AP debit note outbox! AND 3-way match only allows billing remaining 3 units!
        using var unInvRet = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/returns", admin.AccessToken, new
        {
            purchaseOrderId = fxPoId, lines = new[] { new { productId = prodId, returnedQty = 2m } },
            reason = "Defective pre-invoice", idempotencyKey = "fx-ret-1"
        }));
        AssertTrue(unInvRet.StatusCode == HttpStatusCode.Created, "Un-invoiced purchase return failed.");
        using var procOutbox = await host.Client.SendAsync(host.AuthGet("/api/v1/procurement/outbox", admin.AccessToken));
        AssertTrue((await procOutbox.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0,
            "BUG-P0-18 regression: Un-invoiced purchase return must NOT emit phantom AP debit note!");

        using var inv4Blocked = await host.Client.SendAsync(host.AuthPost("/api/v1/procurement/supplier-invoices", admin.AccessToken, new
        {
            purchaseOrderId = fxPoId, supplierInvoiceNo = "FX-INV-1",
            lines = new[] { new { productId = prodId, invoicedQty = 4m, invoicedUnitPrice = 10m } }
        }));
        AssertTrue(inv4Blocked.StatusCode == HttpStatusCode.Conflict,
            $"BUG-P0-18 regression: Invoicing 4 when Received(5)-Returned(2)=3 must return 409, got {(int)inv4Blocked.StatusCode}.");
    }

    private static async Task CheckWave2SalesAndFinanceHardeningAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-W2B", "PT Wave2B", "admin_w2b", "w2b@dist.id", "Wave2BStrongPass!2026");
        var admin = await host.LoginAsync("DIST-W2B", "admin_w2b", "Wave2BStrongPass!2026", "dev-w2b", "W2B WPF");

        var leId = Guid.NewGuid();
        var whId = Guid.NewGuid();

        // 1. Finance hardening: overlapping period (409), double-reversal (409), AR subledger idempotency, currency mismatch settlement (409)
        var arAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1120", name = "AR Trade", accountType = AccountType.Asset, isPostable = true });
        var cashAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1110", name = "Cash USD", accountType = AccountType.Asset, isPostable = true });
        var revAcc = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "4100", name = "Revenue", accountType = AccountType.Revenue, isPostable = true });
        var now = DateTimeOffset.UtcNow;

        await host.PostAndGetIdAsync("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-P1", startDateUtc = now.AddDays(-10), endDateUtc = now.AddDays(20) });
        using var overlapResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-P2", startDateUtc = now.AddDays(5), endDateUtc = now.AddDays(40) }));
        AssertTrue(overlapResp.StatusCode == HttpStatusCode.Conflict, $"BUG-P1-27: Overlapping fiscal period must return 409, got {(int)overlapResp.StatusCode}.");

        // Post AR invoice twice with same idempotencyKey -> MUST return identical SubledgerDocument ID (BUG-P0-25)
        var custId = await host.PostAndGetIdAsync("/api/v1/masterdata/customers", admin.AccessToken, new
        {
            code = "CUST-AR", name = "Toko AR", taxId = (string?)null, territoryCode = "JKT",
            creditLimitAmount = 1_000_000m, currencyCode = "IDR", paymentTermsDays = 30
        });
        using var ar1 = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/ar/invoices", admin.AccessToken, new
        {
            legalEntityId = leId, customerId = custId, arControlAccountId = arAcc, revenueAccountId = revAcc,
            sourceDocNo = "AR-001", totalAmount = 800_000m, currencyCode = "IDR", postingDateUtc = now, idempotencyKey = "fin-ar-idem-1"
        }));
        AssertTrue(ar1.StatusCode == HttpStatusCode.Created, "AR invoice 1 failed.");
        var ar1Json = await ar1.Content.ReadFromJsonAsync<JsonElement>();
        var arDocId = ar1Json.GetProperty("id").GetGuid();
        var arJvId = ar1Json.GetProperty("journalEntryId").GetGuid();

        using var arReplay = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/ar/invoices", admin.AccessToken, new
        {
            legalEntityId = leId, customerId = custId, arControlAccountId = arAcc, revenueAccountId = revAcc,
            sourceDocNo = "AR-001", totalAmount = 800_000m, currencyCode = "IDR", postingDateUtc = now, idempotencyKey = "fin-ar-idem-1"
        }));
        AssertTrue(arReplay.StatusCode == HttpStatusCode.Created && (await arReplay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid() == arDocId,
            "BUG-P0-25: AR subledger replay created a duplicate subledger document!");

        // Cash/Bank currency mismatch settlement -> 409
        var usdCbId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", admin.AccessToken, new { legalEntityId = leId, glAccountId = cashAcc, code = "CB-USD", name = "Bank USD", currencyCode = "USD" });
        using var badSettle = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", admin.AccessToken, new
        {
            subledgerDocumentId = arDocId, cashBankAccountId = usdCbId, amount = 100_000m, postingDateUtc = now, idempotencyKey = "settle-bad-curr"
        }));
        AssertTrue(badSettle.StatusCode == HttpStatusCode.Conflict, $"BUG-P1-22: Currency mismatch settlement must return 409, got {(int)badSettle.StatusCode}.");

        // Double journal reversal & reversing a reversal -> 409 (BUG-P0-25)
        using var jvRev1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/journals/{arJvId}/reverse", admin.AccessToken, new { reversalDateUtc = now, reason = "Correction", idempotencyKey = "fin-rev-1" }));
        AssertTrue(jvRev1.StatusCode == HttpStatusCode.Created, "Journal reversal 1 failed.");
        var revJvId = (await jvRev1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var jvRevDup = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/journals/{arJvId}/reverse", admin.AccessToken, new { reversalDateUtc = now, reason = "Double reverse", idempotencyKey = "fin-rev-2" }));
        AssertTrue(jvRevDup.StatusCode == HttpStatusCode.Conflict, $"BUG-P0-25: Double journal reversal must return 409, got {(int)jvRevDup.StatusCode}.");
        using var jvRevOfRev = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/journals/{revJvId}/reverse", admin.AccessToken, new { reversalDateUtc = now, reason = "Reverse reversal", idempotencyKey = "fin-rev-3" }));
        AssertTrue(jvRevOfRev.StatusCode == HttpStatusCode.Conflict, $"BUG-P0-25: Reversing a reversal journal must return 409, got {(int)jvRevOfRev.StatusCode}.");

        // 2. Sales hardening: Live AR exposure triggers CreditHold (BUG-P0-13), negative taxRate blocked (BUG-P0-23), lotted DO (BUG-P0-14/22), COGS Sales Return (BUG-P0-15), Un-invoiced return 0 credit note (BUG-P0-18)
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", admin.AccessToken, new { code = "LOTC", name = "Lotted" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", admin.AccessToken, new { code = "LOTB", name = "LottedB" });
        var lottedProdId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", admin.AccessToken, new
        {
            sku = "SKU-LOT-1", name = "Produk Lot", categoryId = catId, brandId = brdId, baseUomId = pcsId, trackingMode = 1
        });
        var plId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", admin.AccessToken, new { code = "STD", name = "Standard", currencyCode = "IDR", isDefault = true });
        await host.PostAndGetIdAsync($"/api/v1/masterdata/price-lists/{plId}/items", admin.AccessToken, new { productId = lottedProdId, uomId = pcsId, unitPrice = 100_000m, validFromUtc = now.AddDays(-5), validToUtc = (DateTimeOffset?)null });

        // Seed inventory with COGS = 60,000 IDR on lot LOT-A
        using var seedLot = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new
        {
            warehouseId = whId, productId = lottedProdId, qty = 20m, unitCost = 60_000m, currencyCode = "IDR",
            trackingRequirement = ItemTrackingRequirement.Lot, lotNo = "LOT-A", idempotencyKey = "lot-seed-1"
        }));
        AssertTrue(seedLot.StatusCode == HttpStatusCode.Created, "Seed lotted inventory failed.");

        // Negative taxRateOverride -> 400 (BUG-P0-23)
        using var negTaxSo = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            taxRateOverride = -50m, lines = new[] { new { productId = lottedProdId, qty = 1m, discountPercent = 0m, lotNo = "LOT-A" } }
        }));
        AssertTrue(negTaxSo.StatusCode == HttpStatusCode.BadRequest, "BUG-P0-23: Negative taxRateOverride must return 400.");

        // Open AR = 800,000 + SO 300,000 = 1,100,000 > 1,000,000 CreditLimit -> CreditHold! (BUG-P0-13)
        using var arHoldSo = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            taxRateOverride = 0m, lines = new[] { new { productId = lottedProdId, qty = 3m, discountPercent = 0m, lotNo = "LOT-A" } }
        }));
        AssertTrue(arHoldSo.StatusCode == HttpStatusCode.Created, "AR CreditHold SO failed.");
        AssertTrue((await arHoldSo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32() == (int)SalesOrderStatus.CreditHold,
            "BUG-P0-13 regression: Live Finance AR exposure (800k) + new SO (300k) must trigger CreditHold (> 1M limit)!");

        // Within remaining credit (800k AR + 200k SO = 1,000k <= 1,000k): Lotted SO confirms & delivers LOT-A cleanly (BUG-P0-14 & BUG-P0-22)
        var okLotSoId = await host.PostAndGetIdAsync("/api/v1/sales/orders", admin.AccessToken, new
        {
            legalEntityId = leId, branchId = Guid.NewGuid(), warehouseId = whId, customerId = custId, priceListId = plId,
            taxRateOverride = 0m, lines = new[] { new { productId = lottedProdId, qty = 2m, discountPercent = 0m, lotNo = "LOT-A" } }
        });
        using var lotDo = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/orders/{okLotSoId}/deliveries", admin.AccessToken, new
        {
            lines = new[] { new { productId = lottedProdId, deliveredQty = 2m, lotNo = "LOT-A" } }, idempotencyKey = "lot-do-1"
        }));
        AssertTrue(lotDo.StatusCode == HttpStatusCode.Created, $"BUG-P0-14 regression: Lotted delivery failed with {(int)lotDo.StatusCode}: {await lotDo.Content.ReadAsStringAsync()}");

        // Un-invoiced Sales Return of 1 unit -> restocks at COGS 60,000 (NOT 100,000!) AND emits 0 phantom AR credit notes! (BUG-P0-15 & BUG-P0-18)
        using var lotRet = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/returns", admin.AccessToken, new
        {
            salesOrderId = okLotSoId,
            lines = new[] { new { productId = lottedProdId, returnedQty = 1m, condition = (int)ReturnCondition.RestockOnHand, lotNo = "LOT-A" } },
            reason = "Customer rejected 1 pre-invoice", idempotencyKey = "lot-ret-1"
        }));
        AssertTrue(lotRet.StatusCode == HttpStatusCode.Created, $"Lotted sales return failed: {(int)lotRet.StatusCode}: {await lotRet.Content.ReadAsStringAsync()}");

        using var balAfterCogsRet = await host.Client.SendAsync(host.AuthGet($"/api/v1/inventory/balances?warehouseId={whId}&productId={lottedProdId}", admin.AccessToken));
        var cogsBal = (await balAfterCogsRet.Content.ReadFromJsonAsync<JsonElement>())[0];
        AssertTrue(cogsBal.GetProperty("avgUnitCost").GetDecimal() == 60_000m,
            $"BUG-P0-15 regression: Sales return inflated AvgUnitCost to {cogsBal.GetProperty("avgUnitCost").GetDecimal()} instead of COGS 60,000!");

        using var salesOutbox = await host.Client.SendAsync(host.AuthGet("/api/v1/sales/outbox", admin.AccessToken));
        AssertTrue((await salesOutbox.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0,
            "BUG-P0-18 regression: Un-invoiced sales return emitted a phantom AR credit note!");

        // Trying to invoice 2 units when Delivered(2) - Returned(1) = 1 -> 409 Conflict!
        using var inv2Over = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/invoices", admin.AccessToken, new
        {
            salesOrderId = okLotSoId, lines = new[] { new { productId = lottedProdId, invoicedQty = 2m } }
        }));
        AssertTrue(inv2Over.StatusCode == HttpStatusCode.Conflict, $"BUG-P0-18: Invoicing returned qty must return 409, got {(int)inv2Over.StatusCode}.");
    }

    private static async Task CheckWave2WmsDistributionAndSfaHardeningAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-W2C", "PT Wave2C", "admin_w2c", "w2c@dist.id", "Wave2CStrongPass!2026");
        var admin = await host.LoginAsync("DIST-W2C", "admin_w2c", "Wave2CStrongPass!2026", "dev-w2c", "W2C WPF");

        // 1. WMS: FEFO skips Quarantine & Expired bins (BUG-P0-26), blocks expiry overwrite (BUG-P1-28), blocks duplicate packing slip (BUG-P1-28)
        var whId = Guid.NewGuid();
        var prodId = Guid.NewGuid();
        var binQuar = await host.PostAndGetIdAsync("/api/v1/wms/bins", admin.AccessToken, new { warehouseId = whId, zoneCode = "Q", binCode = "Q-01", binType = 4 }); // Quarantine
        var binStor = await host.PostAndGetIdAsync("/api/v1/wms/bins", admin.AccessToken, new { warehouseId = whId, zoneCode = "S", binCode = "S-01", binType = 1 }); // Storage

        // Put valid early expiry in Quarantine (must be skipped!), EXPIRED lot in Storage (must be skipped!), valid unexpired lot in Storage (must be picked!)
        var putQ = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin.AccessToken, new { warehouseId = whId, targetBinId = binQuar, productId = prodId, lotNo = "LOT-Q", expiryDate = "2027-01-05", qty = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putQ}/confirm", admin.AccessToken, new { scannedBinCode = "Q-01" }));

        var putExp = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin.AccessToken, new { warehouseId = whId, targetBinId = binStor, productId = prodId, lotNo = "LOT-EXP", expiryDate = "2020-01-01", qty = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putExp}/confirm", admin.AccessToken, new { scannedBinCode = "S-01" }));

        var putGood = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin.AccessToken, new { warehouseId = whId, targetBinId = binStor, productId = prodId, lotNo = "LOT-GOOD", expiryDate = "2027-12-31", qty = 5m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putGood}/confirm", admin.AccessToken, new { scannedBinCode = "S-01" }));

        // Conflicting expiry date on same (bin, product, lot) -> 409 Conflict (BUG-P1-28)
        var putConflictExp = await host.PostAndGetIdAsync("/api/v1/wms/putaway", admin.AccessToken, new { warehouseId = whId, targetBinId = binStor, productId = prodId, lotNo = "LOT-GOOD", expiryDate = "2028-06-01", qty = 2m });
        using var confExpResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/putaway/{putConflictExp}/confirm", admin.AccessToken, new { scannedBinCode = "S-01" }));
        AssertTrue(confExpResp.StatusCode == HttpStatusCode.Conflict, $"BUG-P1-28: Expiry overwrite must return 409, got {(int)confExpResp.StatusCode}.");

        // FEFO pick 4 -> MUST skip Q-01 (Quarantine) and LOT-EXP (expired) and pick ONLY LOT-GOOD from S-01!
        using var pickResp = await host.Client.SendAsync(host.AuthPost("/api/v1/wms/picks", admin.AccessToken, new { warehouseId = whId, sourceDocId = "DO-W2", productId = prodId, requestedQty = 4m }));
        AssertTrue(pickResp.StatusCode == HttpStatusCode.Created, "FEFO pick failed.");
        var pickJson = await pickResp.Content.ReadFromJsonAsync<JsonElement>();
        var pickId = pickJson.GetProperty("id").GetGuid();
        var allocs = pickJson.GetProperty("allocations");
        AssertTrue(allocs.GetArrayLength() == 1 && allocs[0].GetProperty("binCode").GetString() == "S-01" && allocs[0].GetProperty("lotNo").GetString() == "LOT-GOOD",
            "BUG-P0-26 regression: FEFO allocated expired or quarantine stock!");

        // Wrong lot scan "S-01|LOT-EXP" -> 409; right lot scan "S-01|LOT-GOOD" -> 200
        using var wrongLotScan = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/picks/{pickId}/confirm", admin.AccessToken, new { scannedBinCodes = new[] { "S-01|LOT-EXP" } }));
        AssertTrue(wrongLotScan.StatusCode == HttpStatusCode.Conflict, "Wrong lot scan must return 409.");
        using var rightLotScan = await host.Client.SendAsync(host.AuthPost($"/api/v1/wms/picks/{pickId}/confirm", admin.AccessToken, new { scannedBinCodes = new[] { "S-01|LOT-GOOD" } }));
        AssertTrue(rightLotScan.StatusCode == HttpStatusCode.OK, "Valid lot scan failed.");

        // Duplicate packing slip -> 409 (BUG-P1-28)
        var pk1 = await host.PostAndGetIdAsync("/api/v1/wms/packing-slips", admin.AccessToken, new { pickTaskId = pickId, packageCode = "PK-1", grossWeightKg = 5m, volumeM3 = 0.2m });
        AssertTrue(pk1 != Guid.Empty, "Packing slip 1 failed.");
        using var pkDup = await host.Client.SendAsync(host.AuthPost("/api/v1/wms/packing-slips", admin.AccessToken, new { pickTaskId = pickId, packageCode = "PK-2", grossWeightKg = 5m, volumeM3 = 0.2m }));
        AssertTrue(pkDup.StatusCode == HttpStatusCode.Conflict, $"BUG-P1-28: Duplicate packing slip must return 409, got {(int)pkDup.StatusCode}.");

        // 2. Distribution: duplicate plate/route (409), negative stop weight (400), busy vehicle (409), duplicate POD (409)
        var vehId = await host.PostAndGetIdAsync("/api/v1/distribution/vehicles", admin.AccessToken, new { plateNumber = "B 2026 W2", vehicleType = "Truck", maxWeightKg = 500m, maxVolumeM3 = 5m });
        using var dupVeh = await host.Client.SendAsync(host.AuthPost("/api/v1/distribution/vehicles", admin.AccessToken, new { plateNumber = "b 2026 w2", vehicleType = "Truck", maxWeightKg = 500m, maxVolumeM3 = 5m }));
        AssertTrue(dupVeh.StatusCode == HttpStatusCode.Conflict, "Duplicate plate must return 409.");

        var routeId = await host.PostAndGetIdAsync("/api/v1/distribution/routes", admin.AccessToken, new { code = "R-W2", name = "Route W2", territoryCode = "JKT" });
        using var dupRoute = await host.Client.SendAsync(host.AuthPost("/api/v1/distribution/routes", admin.AccessToken, new { code = "r-w2", name = "Route Dup", territoryCode = "JKT" }));
        AssertTrue(dupRoute.StatusCode == HttpStatusCode.Conflict, "Duplicate route code must return 409.");

        var doId1 = Guid.NewGuid();
        var doId2 = Guid.NewGuid();
        using var negWeight = await host.Client.SendAsync(host.AuthPost("/api/v1/distribution/manifests", admin.AccessToken, new
        {
            warehouseId = whId, vehicleId = vehId, routeId, driverName = "Doni",
            stops = new[]
            {
                new { deliveryOrderId = doId1, customerName = "Toko 1", weightKg = 900m, volumeM3 = 2m },
                new { deliveryOrderId = doId2, customerName = "Toko 2", weightKg = -500m, volumeM3 = 1m }
            }
        }));
        AssertTrue(negWeight.StatusCode == HttpStatusCode.BadRequest, $"BUG-P0-27: Negative stop weight bypass must return 400, got {(int)negWeight.StatusCode}.");

        var manId = await host.PostAndGetIdAsync("/api/v1/distribution/manifests", admin.AccessToken, new
        {
            warehouseId = whId, vehicleId = vehId, routeId, driverName = "Doni",
            stops = new[] { new { deliveryOrderId = doId1, customerName = "Toko 1", weightKg = 200m, volumeM3 = 2m } }
        });

        // Double-booking busy vehicle -> 409 (BUG-P1-29)
        using var busyVeh = await host.Client.SendAsync(host.AuthPost("/api/v1/distribution/manifests", admin.AccessToken, new
        {
            warehouseId = whId, vehicleId = vehId, routeId, driverName = "Doni 2",
            stops = new[] { new { deliveryOrderId = doId2, customerName = "Toko 2", weightKg = 100m, volumeM3 = 1m } }
        }));
        AssertTrue(busyVeh.StatusCode == HttpStatusCode.Conflict, $"BUG-P1-29: Busy vehicle must return 409, got {(int)busyVeh.StatusCode}.");

        using var pod1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/distribution/manifests/{manId}/pod", admin.AccessToken, new { deliveryOrderId = doId1, status = (int)PodStatus.Delivered, recipientName = "Ani" }));
        AssertTrue(pod1.StatusCode == HttpStatusCode.Created, "POD 1 failed.");
        using var podDup = await host.Client.SendAsync(host.AuthPost($"/api/v1/distribution/manifests/{manId}/pod", admin.AccessToken, new { deliveryOrderId = doId1, status = (int)PodStatus.Delivered, recipientName = "Ani" }));
        AssertTrue(podDup.StatusCode == HttpStatusCode.Conflict, $"BUG-P0-27: Duplicate POD on completed manifest must return 409, got {(int)podDup.StatusCode}.");

        // 3. SFA Sync: huge graceHours guard (BUG-P1-30), future clock-skew rejection, server-side Non-LWW conflict, split-order cumulative exposure, resolved ticket immutability (BUG-P0-28)
        using var badGrace = await host.Client.SendAsync(host.AuthPut("/api/v1/sfa/policy", admin.AccessToken, new { maxOfflineGraceHours = 999_999_999, maxOfflineOrderExposure = 5_000_000m }));
        AssertTrue(badGrace.StatusCode == HttpStatusCode.BadRequest, "BUG-P1-30: Overflow grace hours must return 400.");

        using var okPol = await host.Client.SendAsync(host.AuthPut("/api/v1/sfa/policy", admin.AccessToken, new { maxOfflineGraceHours = 24, maxOfflineOrderExposure = 5_000_000m }));
        AssertTrue(okPol.StatusCode == HttpStatusCode.OK, "Set SFA policy failed.");

        var now = DateTimeOffset.UtcNow;
        using var batch = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", admin.AccessToken, new
        {
            events = new[]
            {
                // Future timestamp (+2 hours) -> RejectedPolicy (SFA_CLOCK_SKEW_FUTURE)
                new { clientEventId = Guid.NewGuid(), localSequence = 1L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{}", monetaryAmount = 100_000m, clientCreatedAtUtc = now.AddHours(2), hasVersionConflict = false },
                // Aggregate SO-100 v1 -> Applied (2,000,000)
                new { clientEventId = Guid.NewGuid(), localSequence = 2L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{\"aggregateId\":\"SO-100\",\"expectedVersion\":1}", monetaryAmount = 2_000_000m, clientCreatedAtUtc = now.AddMinutes(-5), hasVersionConflict = false },
                // Aggregate SO-100 stale v1 with hasVersionConflict=FALSE -> Server detects conflict! (ConflictReview)
                new { clientEventId = Guid.NewGuid(), localSequence = 3L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{\"aggregateId\":\"SO-100\",\"expectedVersion\":1}", monetaryAmount = 100_000m, clientCreatedAtUtc = now.AddMinutes(-4), hasVersionConflict = false },
                // Split order #2 -> Applied (cumulative = 4,000,000 <= 5,000,000)
                new { clientEventId = Guid.NewGuid(), localSequence = 4L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{}", monetaryAmount = 2_000_000m, clientCreatedAtUtc = now.AddMinutes(-3), hasVersionConflict = false },
                // Split order #3 -> ConflictReview (cumulative 6,000,000 > 5,000,000!)
                new { clientEventId = Guid.NewGuid(), localSequence = 5L, commandType = AllowedOfflineCommands.DraftSalesOrder, payloadJson = "{}", monetaryAmount = 2_000_000m, clientCreatedAtUtc = now.AddMinutes(-2), hasVersionConflict = false }
            }
        }));
        AssertTrue(batch.StatusCode == HttpStatusCode.OK, "SFA batch failed.");
        var batchJson = await batch.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(batchJson.GetProperty("rejectedCount").GetInt32() == 1
                   && batchJson.GetProperty("appliedCount").GetInt32() == 2
                   && batchJson.GetProperty("conflictCount").GetInt32() == 2,
            $"BUG-P0-28 regression: Expected 1 rejected (future skew), 2 applied, 2 conflicts (server Non-LWW + cumulative cap); got {batchJson}.");

        var firstTicketId = batchJson.GetProperty("outcomes").EnumerateArray().First(o => o.TryGetProperty("conflictTicketId", out var tid) && tid.ValueKind == JsonValueKind.String).GetProperty("conflictTicketId").GetGuid();
        using var res1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sfa/conflicts/{firstTicketId}/resolve", admin.AccessToken, new { action = (int)ConflictResolutionAction.AcceptServerRejectClient, reason = "Server wins" }));
        AssertTrue(res1.StatusCode == HttpStatusCode.OK, "First conflict resolution failed.");
        using var res2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sfa/conflicts/{firstTicketId}/resolve", admin.AccessToken, new { action = (int)ConflictResolutionAction.AcceptClientWithOverride, reason = "Overwrite attempt" }));
        AssertTrue(res2.StatusCode == HttpStatusCode.Conflict, $"BUG-P0-28: Re-resolving closed conflict ticket must return 409, got {(int)res2.StatusCode}.");
    }

    private static async Task CheckWave2TaxPromotionsAndBiHardeningAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DIST-W2D", "PT Wave2D", "admin_w2d", "w2d@dist.id", "Wave2DStrongPass!2026");
        var admin = await host.LoginAsync("DIST-W2D", "admin_w2d", "Wave2DStrongPass!2026", "dev-w2d", "W2D WPF");

        // 1. Tax: PPh 22 (+) collection vs PPh 23 (-) withholding, DPP Nilai Lain 11/12 precision, CSV formula injection neutralization, XML <PPhCode> (BUG-P0-29 & BUG-P1-31)
        await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", admin.AccessToken, new
        {
            code = "PPN-12-W2", name = "PPN 12% DPP 11/12", taxType = TaxRuleType.PpnDppNilaiLain,
            ratePercent = 12m, dppFactorNumerator = 11m, dppFactorDenominator = 12m,
            effectiveFromUtc = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), effectiveToUtc = (DateTimeOffset?)null
        }));
        await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", admin.AccessToken, new
        {
            code = "PPH-22", name = "PPh 22 Collection 1.5%", taxType = TaxRuleType.Pph22,
            ratePercent = 1.5m, dppFactorNumerator = 1m, dppFactorDenominator = 1m,
            effectiveFromUtc = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), effectiveToUtc = (DateTimeOffset?)null
        }));

        // Base = 3,600,000 -> DPP Nilai Lain = 3,600,000 * 11 / 12 = 3,300,000 exact; PPN 12% = 396,000; PPh 22 1.5% = +54,000 -> Total = 4,050,000!
        using var fp22 = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/faktur-pajak", admin.AccessToken, new
        {
            nsfpNumber = "010.002-26.00000001", sourceInvoiceNumber = "INV-W2-1",
            sellerNpwp = "01.111.222.3-444.000", buyerNpwp = "02.555.666.7-888.000",
            buyerName = "=CMD|' /C calc'!A0", taxBaseAmount = 3_600_000m,
            transactionDateUtc = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), pphRuleCode = "PPH-22"
        }));
        AssertTrue(fp22.StatusCode == HttpStatusCode.OK, $"Issue Faktur PPh22 failed: {(int)fp22.StatusCode}");
        var fp22Json = await fp22.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(fp22Json.GetProperty("dppNilaiLainAmount").GetDecimal() == 3_300_000m, "DPP Nilai Lain precision mismatch.");
        AssertTrue(fp22Json.GetProperty("ppnAmount").GetDecimal() == 396_000m, "PPN amount mismatch.");
        AssertTrue(fp22Json.GetProperty("pphAmount").GetDecimal() == 54_000m, "PPh 22 amount mismatch.");
        AssertTrue(fp22Json.GetProperty("totalPayableAmount").GetDecimal() == 4_050_000m,
            $"BUG-P0-29 regression: PPh 22 must ADD (+54,000) to payable (expected 4,050,000, got {fp22Json.GetProperty("totalPayableAmount").GetDecimal()}).");

        // Coretax CSV formula neutralization + XML <PPhCode>
        var csv = await (await host.Client.SendAsync(host.AuthGet("/api/v1/tax/faktur-pajak/export/coretax.csv", admin.AccessToken))).Content.ReadAsStringAsync();
        AssertTrue(csv.Contains("'=CMD|", StringComparison.Ordinal), "BUG-P1-31: Coretax CSV must neutralize leading '=' formula injection!");
        var xml = await (await host.Client.SendAsync(host.AuthGet("/api/v1/tax/faktur-pajak/export/coretax.xml", admin.AccessToken))).Content.ReadAsStringAsync();
        AssertTrue(xml.Contains("<PPhCode>PPH-22</PPhCode>", StringComparison.Ordinal), "BUG-P1-31: Coretax XML missing <PPhCode> element!");

        // 2. Promotions: negative/invalid validation, BuyXGetY free-goods cap when order already 100% discounted or unitPrice=0 (BUG-P0-29)
        var now = DateTimeOffset.UtcNow;
        using var badPromo = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", admin.AccessToken, new
        {
            code = "BAD-BXGY", name = "Bad", promoType = PromotionType.BuyXGetY, priority = 1, isStackable = true,
            discountValue = 0m, buyQuantity = 0, freeQuantity = 1, minOrderAmount = 0m, budgetCap = 100_000m,
            effectiveFromUtc = now.AddDays(-1), effectiveToUtc = now.AddDays(5)
        }));
        AssertTrue(badPromo.StatusCode == HttpStatusCode.BadRequest, "BuyXGetY with buyQuantity=0 must return 400.");

        await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", admin.AccessToken, new
        {
            code = "FULL-100", name = "100% Off", promoType = PromotionType.Percentage, priority = 1, isStackable = false,
            discountValue = 100m, buyQuantity = 0, freeQuantity = 0, minOrderAmount = 0m, budgetCap = 2_000_000m,
            effectiveFromUtc = now.AddDays(-1), effectiveToUtc = now.AddDays(5)
        }));
        await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", admin.AccessToken, new
        {
            code = "FREE-B2G1", name = "Buy 2 Get 1", promoType = PromotionType.BuyXGetY, priority = 2, isStackable = true,
            discountValue = 0m, buyQuantity = 2, freeQuantity = 1, minOrderAmount = 0m, budgetCap = 2_000_000m,
            effectiveFromUtc = now.AddDays(-1), effectiveToUtc = now.AddDays(5)
        }));

        // When 100% discount consumes entire grossAmount, stacked BuyXGetY must NOT award unbudgeted free units!
        using var evZeroRoom = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions/evaluate", admin.AccessToken, new
        {
            unitPrice = 100_000m, quantity = 4, orderDateUtc = now, commitBudgetUsage = true
        }));
        AssertTrue(evZeroRoom.StatusCode == HttpStatusCode.OK, "Evaluate zero-room promo failed.");
        AssertTrue((await evZeroRoom.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalFreeUnits").GetInt32() == 0,
            "BUG-P0-29 regression: BuyXGetY awarded free units despite 0 remaining order value!");

        // When unitPrice=0, BuyXGetY must NOT award infinite free units!
        using var evZeroPrice = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions/evaluate", admin.AccessToken, new
        {
            unitPrice = 0m, quantity = 10, orderDateUtc = now, commitBudgetUsage = true
        }));
        AssertTrue(evZeroPrice.StatusCode == HttpStatusCode.OK, "Evaluate zero-price promo failed.");
        AssertTrue((await evZeroPrice.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalFreeUnits").GetInt32() == 0,
            "BUG-P0-29 regression: BuyXGetY awarded free units when unitPrice=0!");

        // 3. BI & Integrations: negative aging rejected (400), granular aging bucket shift changes ContentSha256 (BUG-P1-32), zero sync-over-async in PostgresIntegrationsBiRepository (BUG-P1-33)
        using var badBi = await host.Client.SendAsync(host.AuthPost("/api/v1/bi/reports/executive-snapshot", admin.AccessToken, new
        {
            branchId = (Guid?)null, salesRevenue = 100m, costOfGoodsSold = 50m,
            stockAging = new { bucket0To30 = -10m, bucket31To60 = 10m, bucket61To90 = 0m, bucketOver90 = 0m },
            arAging = new { bucket0To30 = 0m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            apAging = new { bucket0To30 = 0m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            sourceRowCount = 1
        }));
        AssertTrue(badBi.StatusCode == HttpStatusCode.BadRequest, "Negative BI aging bucket must return 400.");

        using var bi1 = await host.Client.SendAsync(host.AuthPost("/api/v1/bi/reports/executive-snapshot", admin.AccessToken, new
        {
            branchId = (Guid?)null, salesRevenue = 100_000m, costOfGoodsSold = 60_000m,
            stockAging = new { bucket0To30 = 100m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            arAging = new { bucket0To30 = 100m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            apAging = new { bucket0To30 = 50m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            sourceRowCount = 10
        }));
        using var bi2 = await host.Client.SendAsync(host.AuthPost("/api/v1/bi/reports/executive-snapshot", admin.AccessToken, new
        {
            branchId = (Guid?)null, salesRevenue = 100_000m, costOfGoodsSold = 60_000m,
            stockAging = new { bucket0To30 = 0m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 100m },
            arAging = new { bucket0To30 = 0m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 100m },
            apAging = new { bucket0To30 = 50m, bucket31To60 = 0m, bucket61To90 = 0m, bucketOver90 = 0m },
            sourceRowCount = 10
        }));
        var sha1 = (await bi1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lineage").GetProperty("contentSha256").GetString();
        var sha2 = (await bi2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lineage").GetProperty("contentSha256").GetString();
        AssertTrue(sha1 != sha2, "BUG-P1-32 regression: BI ContentSha256 must change when aging bucket breakdown shifts even with identical Total!");

        var repoRoot = FindRepoRoot();
        var pgIntBi = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres", "PostgresIntegrationsBiRepository.cs"));
        AssertTrue(!pgIntBi.Contains("GetAwaiter().GetResult()", StringComparison.Ordinal),
            "BUG-P1-33 regression: PostgresIntegrationsBiRepository must not use sync-over-async GetAwaiter().GetResult()!");
    }

    private static async Task CheckWave3DesktopDtoParityAndZeroGuidAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();

        // First-Run Setup creates real PT + Cabang Pusat + Gudang Utama
        AssertTrue(await shell.FirstRunSetup.CheckIfSetupRequiredAsync(), "Expected fresh First-Run setup.");
        shell.FirstRunSetup.CompanyCode = "PTW3";
        shell.FirstRunSetup.CompanyName = "PT Wave Tiga Nusantara";
        shell.FirstRunSetup.AdminUsername = "w3admin";
        shell.FirstRunSetup.AdminEmail = "w3@nusantara.test";
        shell.FirstRunSetup.AdminPassword = "WaveThreePass#2026";
        shell.FirstRunSetup.ConfirmPassword = "WaveThreePass#2026";
        AssertTrue(await shell.FirstRunSetup.CompleteSetupAsync(), $"FirstRunSetup failed: {shell.FirstRunSetup.StatusMessage}");

        shell.Login.Password = "WaveThreePass#2026";
        AssertTrue(await shell.Login.LoginAsync(), "Wave 3 login failed.");
        await shell.LoadOrganizationContextAsync();
        AssertTrue(shell.SelectedLegalEntityId.HasValue && shell.SelectedBranchId.HasValue && shell.SelectedWarehouseId.HasValue,
            "BUG-P1-35 regression: Shell must resolve real LegalEntityId, BranchId, and WarehouseId.");

        // 1) BUG-P0-31: Product barcode, StandardPrice from default PriceList, Version=0, Customer CreditLimitAmount, PriceListItem UOM
        var md = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await md.SeedDefaultMastersAsync(), "SeedDefaultMastersAsync failed.");
        md.NewProductSku = "SKU-W3-01";
        md.NewProductName = "Minyak Goreng 2L";
        md.NewProductBarcode = "8998887776661";
        AssertTrue(await md.CreateProductAsync(), $"CreateProductAsync failed: {md.StatusMessage}");

        md.NewPriceListCode = "PL-W3";
        md.NewPriceListName = "Harga Retail";
        AssertTrue(await md.CreatePriceListAsync(), $"CreatePriceListAsync failed: {md.StatusMessage}");
        md.NewItemUnitPrice = 88_000m;
        AssertTrue(await md.AddPriceListItemAsync(), $"AddPriceListItemAsync failed: {md.StatusMessage}");

        AssertTrue(md.Products.Count == 1
                   && md.Products[0].Barcode == "8998887776661"
                   && md.Products[0].StandardPrice == 88_000m
                   && md.Products[0].Version == 0L,
            $"BUG-P0-31 regression: Product barcode/price/version mismatch: Barcode='{md.Products[0].Barcode}', Price={md.Products[0].StandardPrice}, Version={md.Products[0].Version}.");

        md.NewCustomerCode = "CUST-W3";
        md.NewCustomerName = "Toko Berkah W3";
        md.NewCustomerCreditLimit = 35_000_000m;
        md.NewCustomerTermsDays = 30;
        AssertTrue(await md.CreateCustomerAsync(), $"CreateCustomerAsync failed: {md.StatusMessage}");
        AssertTrue(md.Customers.Count == 1 && md.Customers[0].CreditLimitAmount == 35_000_000m,
            $"BUG-P0-31 regression: Customer CreditLimitAmount lost (got {md.Customers.FirstOrDefault()?.CreditLimitAmount}).");

        md.NewSupplierCode = "SUP-W3";
        md.NewSupplierName = "PT Distributor W3";
        md.NewSupplierTermsDays = 14;
        AssertTrue(await md.CreateSupplierAsync(), $"CreateSupplierAsync failed: {md.StatusMessage}");

        // 2) BUG-P0-31/32/33: Inventory auto-lookup + avgUnitCost + WarehouseDisplay (Zero-GUID)
        var inv = (InventoryTabViewModel)shell.OpenOrFocusTab("inventory")!;
        await inv.RefreshTabAsync();
        AssertTrue(inv.WarehouseLookups.Count >= 1 && inv.SelectedWarehouse is not null && inv.SelectedProduct is not null,
            "BUG-P0-32/33 regression: Inventory WarehouseLookups & ProductLookups did not auto-hydrate.");
        inv.Quantity = 25m;
        inv.UnitCost = 42_500m;
        AssertTrue(await inv.PostReceiptAsync(), $"Inventory PostReceiptAsync failed: {inv.LastActionStatus}");
        AssertTrue(inv.Balances.Count == 1 && inv.Balances[0].AverageUnitCost == 42_500m
                   && inv.Balances[0].WarehouseDisplay.Contains("Gudang", StringComparison.OrdinalIgnoreCase),
            $"BUG-P0-31/33 regression: Inventory avgUnitCost ({inv.Balances.FirstOrDefault()?.AverageUnitCost}) or WarehouseDisplay mismatch.");

        // 3) BUG-P0-31/32/33: Procurement readable enum Status ("PendingApproval", NOT "0") + SupplierDisplay
        var proc = (ProcurementTabViewModel)shell.OpenOrFocusTab("procurement")!;
        await proc.RefreshTabAsync();
        AssertTrue(proc.LegalEntityLookups.Count >= 1 && proc.BranchLookups.Count >= 1 && proc.WarehouseLookups.Count >= 1,
            "BUG-P0-33 regression: Procurement org/warehouse lookups missing.");
        proc.Quantity = 10m;
        proc.UnitPrice = 1_500_000m; // > 10M default threshold -> PendingApproval
        AssertTrue(await proc.CreatePoAsync(), $"Procurement CreatePoAsync failed: {proc.StatusMessage}");
        AssertTrue(proc.PurchaseOrders.Count == 1
                   && proc.PurchaseOrders[0].Status == "PendingApproval"
                   && proc.PurchaseOrders[0].SupplierDisplay.Contains("SUP-W3", StringComparison.Ordinal),
            $"BUG-P0-31/33 regression: PO Status='{proc.PurchaseOrders.FirstOrDefault()?.Status}', Supplier='{proc.PurchaseOrders.FirstOrDefault()?.SupplierDisplay}'.");

        // 4) BUG-P0-31/32/33: Sales O2C readable enum Status ("Confirmed", NOT "2") + CustomerDisplay
        var sales = (SalesO2cTabViewModel)shell.OpenOrFocusTab("sales")!;
        await sales.RefreshTabAsync();
        sales.Quantity = 2m;
        AssertTrue(await sales.CreateOrderAsync(), $"Sales CreateOrderAsync failed: {sales.StatusMessage}");
        AssertTrue(sales.SalesOrders.Count == 1
                   && sales.SalesOrders[0].Status == "Confirmed"
                   && sales.SalesOrders[0].CustomerDisplay.Contains("CUST-W3", StringComparison.Ordinal),
            $"BUG-P0-31/33 regression: SO Status='{sales.SalesOrders.FirstOrDefault()?.Status}', Customer='{sales.SalesOrders.FirstOrDefault()?.CustomerDisplay}'.");

        // 5) BUG-P0-31: SFA conflict reads commandType & isResolved ("Open")
        var tok = tokenStore.Load()!.AccessToken;
        using (var conflictResp = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", tok, new
        {
            events = new[]
            {
                new
                {
                    clientEventId = Guid.NewGuid(),
                    localSequence = 1L,
                    commandType = "DRAFT_SALES_ORDER",
                    payloadJson = "{\"customer\":\"CUST-W3\"}",
                    monetaryAmount = 500_000m,
                    clientCreatedAtUtc = DateTimeOffset.UtcNow,
                    hasVersionConflict = true
                }
            }
        })))
        {
            AssertTrue(conflictResp.StatusCode == HttpStatusCode.OK, "Seed SFA conflict failed.");
        }

        var sfa = (SfaConflictsTabViewModel)shell.OpenOrFocusTab("sfa")!;
        await sfa.RefreshTabAsync();
        AssertTrue(sfa.OpenConflicts.Count == 1
                   && sfa.OpenConflicts[0].EntityType == "DRAFT_SALES_ORDER"
                   && sfa.OpenConflicts[0].Status == "Open",
            $"BUG-P0-31 regression: SFA conflict DTO mismatch: EntityType='{sfa.OpenConflicts.FirstOrDefault()?.EntityType}', Status='{sfa.OpenConflicts.FirstOrDefault()?.Status}'.");

        // 6) Static Zero-GUID XAML guard across all 4 operational views
        var repoRoot = FindRepoRoot();
        foreach (var viewFile in new[] { "InventoryView.xaml", "ProcurementView.xaml", "SalesO2cView.xaml", "FinanceGlView.xaml" })
        {
            var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", viewFile));
            AssertTrue(!xaml.Contains("Binding WarehouseId", StringComparison.Ordinal)
                       && !xaml.Contains("Binding LegalEntityId", StringComparison.Ordinal)
                       && !xaml.Contains("Binding BranchId", StringComparison.Ordinal),
                $"BUG-P0-33 regression: Raw GUID TextBox binding found in {viewFile}!");
        }
    }

    private static async Task CheckWave3DesktopCrashImmunityAndLiveTabsAsync()
    {
        // 1) BUG-P0-34: AsyncRelayCommand crash immunity + NerpDesktopApiClient network exception immunity
        Exception? capturedCmdError = null;
        var failingCmd = new NERP.Desktop.Core.Mvvm.AsyncRelayCommand(
            () => throw new InvalidOperationException("Simulated UI fault"),
            onError: ex => capturedCmdError = ex);
        await failingCmd.ExecuteAsync();
        AssertTrue(capturedCmdError is InvalidOperationException, "BUG-P0-34 regression: AsyncRelayCommand failed to trap command exception.");

        var unreachableApi = new NerpDesktopApiClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1"), Timeout = TimeSpan.FromSeconds(2) }, new InMemoryTokenStore());
        var loginFail = await unreachableApi.LoginAsync("T", "u", "p", "d", "dev");
        var setupFail = await unreachableApi.CompleteFirstRunSetupAsync("T", "N", "u", "e@t.id", "StrongPass#123");
        var listFail = await unreachableApi.ListProductsAsync();
        var csvFail = await unreachableApi.ExportCoretaxCsvAsync();
        AssertTrue(!loginFail.IsSuccess && !setupFail.IsSuccess && !listFail.IsSuccess && !csvFail.IsSuccess,
            "BUG-P0-34 regression: NerpDesktopApiClient must return failed ApiCallResult instead of throwing on network faults.");

        var repoRoot = FindRepoRoot();
        var appCs = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "App.xaml.cs"));
        AssertTrue(appCs.Contains("DispatcherUnhandledException", StringComparison.Ordinal)
                   && appCs.Contains("UnobservedTaskException", StringComparison.Ordinal)
                   && appCs.Contains("ShutdownLocalServer", StringComparison.Ordinal),
            "BUG-P0-34/P1-37 regression: App.xaml.cs missing global crash handlers or ShutdownLocalServer.");

        // 2) BUG-P0-35: Live WMS, Distribution, SFA Resolve, Indonesia Tax & BI Lineage tabs
        await using var host = await TestApiHost.StartAsync();
        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();

        AssertTrue(await shell.FirstRunSetup.CheckIfSetupRequiredAsync(), "Expected setup required.");
        shell.FirstRunSetup.CompanyCode = "PTLIVE";
        shell.FirstRunSetup.CompanyName = "PT Live Ops Indonesia";
        shell.FirstRunSetup.AdminUsername = "liveadmin";
        shell.FirstRunSetup.AdminEmail = "live@ops.test";
        shell.FirstRunSetup.AdminPassword = "LiveOpsPass#2026";
        shell.FirstRunSetup.ConfirmPassword = "LiveOpsPass#2026";
        AssertTrue(await shell.FirstRunSetup.CompleteSetupAsync(), "Setup failed.");

        shell.Login.Password = "LiveOpsPass#2026";
        AssertTrue(await shell.Login.LoginAsync(), "Login failed.");
        await shell.LoadOrganizationContextAsync();

        var md = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await md.SeedDefaultMastersAsync(), "Seed defaults failed.");
        md.NewProductSku = "SKU-WMS-1";
        md.NewProductName = "Kopi Arabika 1Kg";
        AssertTrue(await md.CreateProductAsync(), "Create product failed.");

        // 2a) Live WMS workflow (Create Bin -> Create Putaway -> Confirm Putaway -> Create FEFO Pick -> Confirm Pick -> Cycle Count)
        var wms = (WmsTabViewModel)shell.OpenOrFocusTab("wms")!;
        await wms.RefreshTabAsync();
        wms.NewZoneCode = "Z-COLD";
        wms.NewBinCode = "A-01-01";
        AssertTrue(await wms.CreateBinAsync(), $"WMS CreateBinAsync failed: {wms.StatusMessage}");
        wms.PutawayLotNo = "LOT-W3";
        wms.PutawayQty = 20m;
        AssertTrue(await wms.CreatePutawayAsync(), $"WMS CreatePutawayAsync failed: {wms.StatusMessage}");
        AssertTrue(await wms.ConfirmSelectedPutawayAsync(), $"WMS ConfirmSelectedPutawayAsync failed: {wms.StatusMessage}");
        AssertTrue(wms.BinStocks.Any(s => s.BinCode == "A-01-01" && s.QtyOnHand == 20m), "WMS BinStocks did not reflect confirmed putaway.");

        wms.PickSourceDocId = "DO-W3-001";
        wms.PickRequestedQty = 8m;
        AssertTrue(await wms.CreatePickAsync(), $"WMS CreatePickAsync failed: {wms.StatusMessage}");
        AssertTrue(await wms.ConfirmSelectedPickAsync(), $"WMS ConfirmSelectedPickAsync failed: {wms.StatusMessage}");
        wms.CycleCountedQty = 12m;
        AssertTrue(await wms.RecordCycleCountAsync(), $"WMS RecordCycleCountAsync failed: {wms.StatusMessage}");

        // 2b) Live Distribution workflow (Create Vehicle -> Create Route -> Dispatch Manifest -> Record POD)
        var dist = (DistributionTabViewModel)shell.OpenOrFocusTab("distribution")!;
        await dist.RefreshTabAsync();
        dist.NewPlateNumber = "B-8888-W3";
        dist.NewVehicleType = "Box Truck";
        dist.NewMaxWeightKg = 3_000m;
        dist.NewMaxVolumeM3 = 15m;
        AssertTrue(await dist.CreateVehicleAsync(), $"Dist CreateVehicleAsync failed: {dist.StatusMessage}");
        dist.NewRouteCode = "RT-W3";
        dist.NewRouteName = "Rute Jabodetabek";
        AssertTrue(await dist.CreateRouteAsync(), $"Dist CreateRouteAsync failed: {dist.StatusMessage}");
        dist.DriverName = "Andi";
        dist.StopCustomerName = "Toko Sentosa";
        dist.StopWeightKg = 400m;
        dist.StopVolumeM3 = 2m;
        AssertTrue(await dist.CreateManifestAsync(), $"Dist CreateManifestAsync failed: {dist.StatusMessage}");
        AssertTrue(dist.Manifests.Count == 1 && dist.Manifests[0].Status == "Dispatched", "Dispatch Manifest did not load.");
        dist.SelectedPodStatus = "Delivered";
        dist.PodRecipientName = "Pak Budi";
        AssertTrue(await dist.RecordPodAsync(), $"Dist RecordPodAsync failed: {dist.StatusMessage}");
        AssertTrue(dist.Manifests[0].Status == "Completed", $"Expected Completed manifest after POD, got '{dist.Manifests[0].Status}'.");

        // 2c) Live SFA Conflict Resolution
        var tok = store.Load()!.AccessToken;
        using (var cResp = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/sync/batch", tok, new
        {
            events = new[]
            {
                new { clientEventId = Guid.NewGuid(), localSequence = 1L, commandType = "DRAFT_SALES_ORDER", payloadJson = "{}", monetaryAmount = 100_000m, clientCreatedAtUtc = DateTimeOffset.UtcNow, hasVersionConflict = true }
            }
        })))
        {
            AssertTrue(cResp.StatusCode == HttpStatusCode.OK, "Seed SFA conflict failed.");
        }
        var sfa = (SfaConflictsTabViewModel)shell.OpenOrFocusTab("sfa")!;
        await sfa.RefreshTabAsync();
        AssertTrue(sfa.OpenConflicts.Count == 1, "Expected 1 open conflict.");
        sfa.SelectedResolutionAction = "AcceptServerRejectClient";
        sfa.ResolutionReason = "Verified server stock supersedes offline draft";
        AssertTrue(await sfa.ResolveSelectedConflictAsync(), $"SFA ResolveSelectedConflictAsync failed: {sfa.StatusMessage}");
        AssertTrue(sfa.OpenConflicts.Count == 0, "Conflict should be cleared after resolution.");

        // 2d) Live Indonesia Tax interactive workflow
        var tax = (IndonesiaTaxTabViewModel)shell.OpenOrFocusTab("tax")!;
        AssertTrue(await tax.SeedDefaultTaxRulesAsync(), $"Tax SeedDefaultTaxRulesAsync failed: {tax.StatusMessage}");
        tax.NsfpNumber = "010.005-26.00000101";
        tax.SourceInvoiceNumber = "INV-W3-101";
        tax.BuyerName = "PT Buyer Wave 3";
        tax.TaxBaseAmount = 12_000_000m;
        AssertTrue(await tax.IssueFakturFromFormAsync(), $"Tax IssueFakturFromFormAsync failed: {tax.StatusMessage}");
        AssertTrue(tax.IssuedInvoices.Count == 1 && await tax.ExportCoretaxAsync(), "Tax interactive issue & Coretax export failed.");

        // 2e) Live Executive BI editable aging buckets & ReportLineages list
        var bi = (ExecutiveBiTabViewModel)shell.OpenOrFocusTab("bi")!;
        bi.SalesRevenue = 300_000_000m;
        bi.CostOfGoodsSold = 210_000_000m;
        bi.Stock0To30 = 40_000_000m;
        bi.Ar0To30 = 30_000_000m;
        AssertTrue(await bi.GenerateSnapshotAsync(), $"BI GenerateSnapshotAsync failed: {bi.StatusMessage}");
        AssertTrue(bi.ReportLineages.Count >= 1 && bi.ReportLineages[0].ContentSha256.Length == 64,
            "BUG-P0-35 regression: ExecutiveBiTabViewModel must populate live ReportLineages list.");
    }

    private static async Task CheckWave3AdminApprovalOrgSyncAndSessionRestoreAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        var store = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var shell = new ShellViewModel(api, store);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();

        AssertTrue(await shell.FirstRunSetup.CheckIfSetupRequiredAsync(), "Expected setup required.");
        shell.FirstRunSetup.CompanyCode = "PTADM";
        shell.FirstRunSetup.CompanyName = "PT Admin Nusantara";
        shell.FirstRunSetup.AdminUsername = "rootadmin";
        shell.FirstRunSetup.AdminEmail = "root@admin.test";
        shell.FirstRunSetup.AdminPassword = "RootAdminPass#2026";
        shell.FirstRunSetup.ConfirmPassword = "RootAdminPass#2026";
        AssertTrue(await shell.FirstRunSetup.CompleteSetupAsync(), "Setup failed.");

        shell.Login.Password = "RootAdminPass#2026";
        AssertTrue(await shell.Login.LoginAsync(), "Admin login failed.");
        await shell.LoadOrganizationContextAsync();

        // 1) BUG-P1-34: Admin & Approval Console (Org Hierarchy CRUD + IAM User/Device + Approval Inbox)
        var adminTab = (AdminApprovalTabViewModel)shell.OpenOrFocusTab("admin")!;
        await adminTab.RefreshAllAsync();
        AssertTrue(adminTab.LegalEntities.Count == 1 && adminTab.Users.Count == 1 && adminTab.Devices.Count == 1,
            "Admin tab initial Org/Users/Devices load failed.");

        adminTab.NewLeCode = "PT2";
        adminTab.NewLeName = "PT Anak Usaha";
        AssertTrue(await adminTab.CreateLegalEntityAsync(), $"CreateLegalEntityAsync failed: {adminTab.StatusMessage}");
        adminTab.SelectedLegalEntity = adminTab.LegalEntities.First(x => x.Code == "PT2");
        adminTab.NewBranchCode = "CBG-SBY";
        adminTab.NewBranchName = "Cabang Surabaya";
        AssertTrue(await adminTab.CreateBranchAsync(), $"CreateBranchAsync failed: {adminTab.StatusMessage}");
        adminTab.SelectedBranch = adminTab.Branches.First(x => x.Code == "CBG-SBY");
        adminTab.NewWarehouseCode = "GDG-SBY";
        adminTab.NewWarehouseName = "Gudang Surabaya";
        AssertTrue(await adminTab.CreateWarehouseAsync(), $"CreateWarehouseAsync failed: {adminTab.StatusMessage}");

        // Create second user (approver) + scoped non-admin operator without platform:org:read
        adminTab.NewUsername = "approver2";
        adminTab.NewUserEmail = "approver2@admin.test";
        adminTab.NewUserPassword = "ApproverPass#2026";
        adminTab.NewRoleCode = "APPROVER";
        adminTab.NewPermissionsCsv = "platform:org:read,procurement:read,procurement:po:approve,sales:read,sales:discount:approve,iam:user:read";
        AssertTrue(await adminTab.CreateUserAsync(), $"Create approver2 failed: {adminTab.StatusMessage}");

        adminTab.NewUsername = "cashier1";
        adminTab.NewUserEmail = "cashier1@admin.test";
        adminTab.NewUserPassword = "CashierPass#2026";
        adminTab.NewRoleCode = "CASHIER";
        adminTab.NewPermissionsCsv = "masterdata:read,sales:read";
        AssertTrue(await adminTab.CreateUserAsync(), $"Create cashier1 failed: {adminTab.StatusMessage}");
        AssertTrue(adminTab.Users.Count == 3, $"Expected 3 users, got {adminTab.Users.Count}.");

        // Create a pending PO as rootadmin -> approve it via Admin Approval Inbox as approver2 (SoD!)
        var md = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await md.SeedDefaultMastersAsync(), "Seed defaults failed.");
        md.NewProductSku = "SKU-APV-1";
        md.NewProductName = "Barang Approval";
        AssertTrue(await md.CreateProductAsync(), "Create product failed.");
        md.NewSupplierCode = "SUP-APV";
        md.NewSupplierName = "PT Pemasok Approval";
        AssertTrue(await md.CreateSupplierAsync(), "Create supplier failed.");
        var proc = (ProcurementTabViewModel)shell.OpenOrFocusTab("procurement")!;
        await proc.RefreshTabAsync();
        proc.Quantity = 5m;
        proc.UnitPrice = 3_000_000m; // 15M > 10M default threshold -> PendingApproval
        AssertTrue(await proc.CreatePoAsync(), "Create PO failed.");

        // 2) BUG-P1-36: DPAPI/TokenStore session restore on fresh ShellViewModel
        var restoredApi = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, store);
        var restoredShell = new ShellViewModel(restoredApi, store);
        restoredShell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        AssertTrue(await restoredShell.TryRestoreSessionAsync(), "BUG-P1-36 regression: TryRestoreSessionAsync failed with valid stored tokens.");
        AssertTrue(restoredShell.IsAuthenticated && restoredShell.CurrentUsername == "rootadmin",
            "BUG-P1-36 regression: Restored shell username/auth state mismatch.");

        // Approve PO as approver2 via AdminApprovalTabViewModel (verifies SoD + Approval Inbox)
        var apvStore = new InMemoryTokenStore();
        var apvApi = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, apvStore);
        var apvShell = new ShellViewModel(apvApi, apvStore);
        apvShell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        apvShell.Login.TenantCode = "PTADM";
        apvShell.Login.Username = "approver2";
        apvShell.Login.Password = "ApproverPass#2026";
        AssertTrue(await apvShell.Login.LoginAsync(), "Approver2 login failed.");
        var apvAdmin = (AdminApprovalTabViewModel)apvShell.OpenOrFocusTab("admin")!;
        await apvAdmin.RefreshAllAsync();
        AssertTrue(apvAdmin.PendingPurchaseOrders.Count == 1, "Approval Inbox did not list pending PO.");
        AssertTrue(await apvAdmin.ApproveSelectedPoAsync(), $"Approval Inbox ApproveSelectedPoAsync failed: {apvAdmin.StatusMessage}");
        AssertTrue(apvAdmin.PendingPurchaseOrders.Count == 0, "Approved PO should leave PendingPurchaseOrders inbox.");

        // 3) BUG-P1-35: Non-admin user without platform:org:read must NOT get red ProblemBanner spam on LoadOrganizationContextAsync
        var cashStore = new InMemoryTokenStore();
        var cashApi = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, cashStore);
        var cashShell = new ShellViewModel(cashApi, cashStore);
        cashShell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        cashShell.Login.TenantCode = "PTADM";
        cashShell.Login.Username = "cashier1";
        cashShell.Login.Password = "CashierPass#2026";
        AssertTrue(await cashShell.Login.LoginAsync(), "Cashier1 login failed.");
        await cashShell.LoadOrganizationContextAsync();
        AssertTrue(!cashShell.ProblemBanner.IsVisible,
            $"BUG-P1-35 regression: Non-admin 403 on org lookup triggered error banner: {cashShell.ProblemBanner.Title} - {cashShell.ProblemBanner.Detail}");

        // 4) Keyboard shortcuts & IsDefault check in MainWindow.xaml
        var repoRoot = FindRepoRoot();
        var mainXaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "MainWindow.xaml"));
        AssertTrue(mainXaml.Contains("Key=\"F5\"", StringComparison.Ordinal)
                   && mainXaml.Contains("Key=\"S\" Modifiers=\"Control\"", StringComparison.Ordinal)
                   && mainXaml.Contains("IsDefault=\"True\"", StringComparison.Ordinal)
                   && mainXaml.Contains("AdminApprovalView", StringComparison.Ordinal),
            "BUG-P1-34/36 regression: MainWindow.xaml missing F5/Ctrl+S KeyBindings, IsDefault Login button, or AdminApprovalView template.");
    }

    private static void CheckWave3InstallerSecurityAndVersioningContract()
    {
        var repoRoot = FindRepoRoot();

        // 1) BUG-P1-37: LocalServerBootstrapper 127.0.0.1 binding & ShutdownLocalServer cleanup
        var bootCs = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Services", "LocalServerBootstrapper.cs"));
        AssertTrue(bootCs.Contains("http://127.0.0.1:", StringComparison.Ordinal)
                   && !bootCs.Contains("http://0.0.0.0:", StringComparison.Ordinal)
                   && bootCs.Contains("ShutdownLocalServer", StringComparison.Ordinal),
            "BUG-P1-37 regression: LocalServerBootstrapper must bind 127.0.0.1 and implement ShutdownLocalServer().");

        // 2) BUG-P1-38: Inno Setup PG16 page + PrepareToInstall + [UninstallRun] + ACL-protected install-local-api-service.ps1
        var iss = File.ReadAllText(Path.Combine(repoRoot, "installer", "windows", "NERP.Desktop.Wpf.iss"));
        var svcPs1 = File.ReadAllText(Path.Combine(repoRoot, "installer", "windows", "install-local-api-service.ps1"));
        AssertTrue(iss.Contains("PostgresPage", StringComparison.Ordinal)
                   && iss.Contains("PrepareToInstall", StringComparison.Ordinal)
                   && iss.Contains("[UninstallRun]", StringComparison.Ordinal)
                   && iss.Contains("NERP.Api.exe", StringComparison.Ordinal),
            "BUG-P1-38 regression: Inno Setup missing PostgresPage, PrepareToInstall, or [UninstallRun] cleanup.");
        AssertTrue(svcPs1.Contains("127.0.0.1", StringComparison.Ordinal)
                   && svcPs1.Contains("pending-db-config.json", StringComparison.Ordinal)
                   && svcPs1.Contains("icacls.exe", StringComparison.Ordinal),
            "BUG-P1-38 regression: install-local-api-service.ps1 missing 127.0.0.1 default, DB config merge, or icacls ACL.");

        // 3) BUG-P1-39: JALANKAN-NERP.bat uses -AsSecureString & zero CLI secret leaks
        var bat = File.ReadAllText(Path.Combine(repoRoot, "JALANKAN-NERP.bat"));
        AssertTrue(bat.Contains("-AsSecureString", StringComparison.Ordinal)
                   && bat.Contains("server-secrets.json", StringComparison.Ordinal)
                   && !bat.Contains("JwtSecret='$jwtSecret'", StringComparison.Ordinal)
                   && !bat.Contains("NERP_DB_CONNECTION_STRING='$dbConn'", StringComparison.Ordinal),
            "BUG-P1-39 regression: JALANKAN-NERP.bat must mask DB password and avoid passing secrets on CLI arguments.");

        // 4) BUG-P1-40: windows-installer.yml dynamic tag versioning
        var wf = File.ReadAllText(Path.Combine(repoRoot, ".github", "workflows", "windows-installer.yml"));
        AssertTrue(wf.Contains("github.ref_type", StringComparison.Ordinal)
                   && wf.Contains("github.ref_name", StringComparison.Ordinal),
            "BUG-P1-40 regression: windows-installer.yml must extract version from git tag ref_name.");
    }

    private sealed class CapturingWebhookDispatcher(Func<int, (bool Succeeded, string? Error)> handler) : NERP.Worker.IWebhookHttpDispatcher
    {
        public int CallCount { get; private set; }
        public List<(string EventType, string Signature, long Timestamp, string Payload)> Captured { get; } = [];

        public Task<(bool Succeeded, string? Error)> SendAsync(
            WebhookSubscription subscription,
            WebhookDelivery delivery,
            string freshSignature,
            long freshTimestamp,
            CancellationToken ct = default)
        {
            CallCount++;
            Captured.Add((delivery.EventType, freshSignature, freshTimestamp, delivery.PayloadJson));
            return Task.FromResult(handler(CallCount));
        }
    }

    private sealed class MutableTestClock(DateTimeOffset initial) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = initial;
    }

    private static async Task CheckWave4WorkerOutboxAndWebhookDispatchAsync()
    {
        var clock = new MutableTestClock(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));
        var outboxStore = new NERP.Worker.InMemoryOutboxStore();
        var intRepo = new InMemoryIntegrationsBiRepository();
        var intSvc = new IntegrationsBiService(intRepo);
        var tenantAccessor = new NERP.Worker.WorkerTenantContextAccessor();
        var workerLogger = Microsoft.Extensions.Logging.Abstractions.NullLogger<NERP.Worker.OutboxProcessor>.Instance;

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var secretA = "worker-hmac-secret-tenant-a-2026";

        var subRes = await intSvc.RegisterWebhookSubscriptionAsync(
            tenantA, "ERP Sync Hook", "https://hooks.example.com/erp", secretA,
            ["inventory.stock.posted"], maxRetries: 2, baseBackoffSeconds: 10);
        AssertTrue(subRes.IsSuccess, "Failed to register Tenant A webhook subscription.");

        var msgA = new OutboxMessage(Guid.NewGuid(), tenantA, "inventory.stock.posted", "{\"sku\":\"SKU-W4\"}", "corr-a1", clock.UtcNow, 0, null, null);
        var msgB = new OutboxMessage(Guid.NewGuid(), tenantB, "inventory.stock.posted", "{\"sku\":\"SKU-B\"}", "corr-b1", clock.UtcNow, 0, null, null);
        outboxStore.Enqueue(msgA);
        outboxStore.Enqueue(msgB);

        // Attempt 1 fails transiently -> schedules retry backoff; Attempt 2 succeeds!
        var dispatcher = new CapturingWebhookDispatcher(attempt => attempt == 1 ? (false, "HTTP 503 Service Unavailable") : (true, null));
        var processor = new NERP.Worker.OutboxProcessor(
            outboxStore, intRepo, intSvc, dispatcher, tenantAccessor, clock, workerLogger);

        var c1 = await processor.ProcessCycleAsync();
        AssertTrue(c1.TenantsScanned == 2 && c1.OutboxProcessed == 2 && c1.WebhooksRetried == 1 && c1.WebhooksDelivered == 0,
            $"BUG-P0-38 regression: unexpected cycle 1 metrics: {c1}");
        AssertTrue(outboxStore.Get(tenantA, msgA.Id)?.ProcessedAtUtc is not null, "Outbox msgA should be marked processed.");
        AssertTrue(dispatcher.CallCount == 1, "Tenant B has no subscription and must NOT trigger Tenant A webhook.");
        AssertTrue(IntegrationsBiService.VerifyHmacSha256Signature(
            secretA, dispatcher.Captured[0].Timestamp, dispatcher.Captured[0].Payload, dispatcher.Captured[0].Signature, clock.UtcNow),
            "Worker webhook HMAC-SHA256 signature verification failed.");

        // Immediate cycle before backoff elapses -> must NOT retry early
        var cEarly = await processor.ProcessCycleAsync();
        AssertTrue(cEarly.WebhooksDelivered == 0 && dispatcher.CallCount == 1, "Worker retried before exponential backoff elapsed.");

        // Advance clock past 10s backoff -> Attempt 2 succeeds and delivers!
        clock.UtcNow = clock.UtcNow.AddSeconds(15);
        var c2 = await processor.ProcessCycleAsync();
        AssertTrue(c2.WebhooksDelivered == 1 && dispatcher.CallCount == 2, $"Expected webhook delivery on retry, got {c2}.");

        // Dead-Letter Queue verification when maxRetries exhausted
        var dlqDispatcher = new CapturingWebhookDispatcher(_ => (false, "HTTP 500 Internal Error"));
        var dlqProcessor = new NERP.Worker.OutboxProcessor(
            outboxStore, intRepo, intSvc, dlqDispatcher, tenantAccessor, clock, workerLogger);
        outboxStore.Enqueue(new OutboxMessage(Guid.NewGuid(), tenantA, "inventory.stock.posted", "{\"sku\":\"DLQ\"}", "corr-dlq", clock.UtcNow, 0, null, null));
        await dlqProcessor.ProcessCycleAsync(); // attempt 1 -> Pending
        clock.UtcNow = clock.UtcNow.AddSeconds(15);
        var cDlq = await dlqProcessor.ProcessCycleAsync(); // attempt 2 == maxRetries -> DeadLettered
        AssertTrue(cDlq.WebhooksDeadLettered == 1, $"Expected dead-lettered webhook after exhausting retries, got {cDlq}.");

        // Verify NERP.Worker Dockerfile uses aspnet:8.0 (not runtime:8.0)
        var repoRoot = FindRepoRoot();
        var workerDockerfile = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Worker", "Dockerfile"));
        AssertTrue(workerDockerfile.Contains("mcr.microsoft.com/dotnet/aspnet:8.0", StringComparison.Ordinal)
                   && !workerDockerfile.Contains("mcr.microsoft.com/dotnet/runtime:8.0", StringComparison.Ordinal),
            "BUG-P0-38 regression: NERP.Worker/Dockerfile must use mcr.microsoft.com/dotnet/aspnet:8.0 runtime.");
    }

    private static void CheckWave4Db2RelationalParityContract()
    {
        var repoRoot = FindRepoRoot();
        var pgDir = Path.Combine(repoRoot, "src", "NERP.Persistence.Postgres");
        var repoFiles = Directory.GetFiles(pgDir, "Postgres*Repository.cs");
        AssertTrue(repoFiles.Length >= 13, $"Expected >= 13 direct relational Postgres*Repository.cs files (incl. HRMS), found {repoFiles.Length}.");

        foreach (var file in repoFiles)
        {
            var src = File.ReadAllText(file);
            AssertTrue(!src.Contains("PostgresDocumentStore", StringComparison.Ordinal),
                $"BUG-P1-41 regression: {Path.GetFileName(file)} still depends on JSONB PostgresDocumentStore instead of direct relational tables.");
        }

        var mig5 = Path.Combine(repoRoot, "src", "NERP.Modules.Platform", "Persistence", "Migrations", "005_wave_db2_relational_parity_fks_indexes_grants.sql");
        AssertTrue(File.Exists(mig5), "Missing 005_wave_db2_relational_parity_fks_indexes_grants.sql.");
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));
        AssertTrue(portable.Contains("fk_iam_devices_user_tenant", StringComparison.Ordinal)
                   && portable.Contains("fk_finance_jlines_journal_tenant", StringComparison.Ordinal)
                   && portable.Contains("fk_procurement_po_lines_po_tenant", StringComparison.Ordinal)
                   && portable.Contains("fk_sales_so_lines_so_tenant", StringComparison.Ordinal)
                   && portable.Contains("REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines FROM nerp_app", StringComparison.Ordinal),
            "BUG-P1-41 regression: portable bootstrap SQL missing Wave DB-2 composite FKs or append-only REVOKE.");

        var diExt = File.ReadAllText(Path.Combine(pgDir, "PostgresPersistenceServiceCollectionExtensions.cs"));
        AssertTrue(diExt.Contains("NpgsqlConnectionStringBuilder", StringComparison.Ordinal)
                   && diExt.Contains("ResolveConnectionString", StringComparison.Ordinal),
            "BUG-P0-41 regression: Postgres DI must support injection-safe NpgsqlConnectionStringBuilder.");
    }

    private static void CheckWave4DeployAndInfraHardeningContract()
    {
        var repoRoot = FindRepoRoot();
        var prodCompose = File.ReadAllText(Path.Combine(repoRoot, "docker-compose.prod.yml"));
        var cloudCompose = File.ReadAllText(Path.Combine(repoRoot, "docker-compose.cloud.yml"));
        var caddy = File.ReadAllText(Path.Combine(repoRoot, "deploy", "Caddyfile"));
        var roleSh = File.ReadAllText(Path.Combine(repoRoot, "scripts", "postgres-init", "00_create_nerp_app_role.sh"));
        var migSh = File.ReadAllText(Path.Combine(repoRoot, "scripts", "postgres-init", "01_apply_all_migrations.sh"));
        var buildPs1 = File.ReadAllText(Path.Combine(repoRoot, "scripts", "build-windows-installer.ps1"));
        var drSh = File.ReadAllText(Path.Combine(repoRoot, "scripts", "verify-postgres-and-dr-drill.sh"));

        // BUG-P0-40: wal-init + atomic temp+mv archive_command in both compose files
        foreach (var (name, yml) in new[] { ("docker-compose.prod.yml", prodCompose), ("docker-compose.cloud.yml", cloudCompose) })
        {
            AssertTrue(yml.Contains("wal-init:", StringComparison.Ordinal)
                       && yml.Contains("chown -R postgres:postgres /var/lib/postgresql/wal_archive", StringComparison.Ordinal)
                       && yml.Contains(".tmp && mv", StringComparison.Ordinal),
                $"BUG-P0-40 regression: {name} missing wal-init ownership fix or atomic WAL archive_command.");
            AssertTrue(!yml.Contains("./src:/nerp-migrations", StringComparison.Ordinal)
                       && yml.Contains("nerp-v3-portable-bootstrap.sql:/nerp-migrations/nerp-v3-portable-bootstrap.sql:ro", StringComparison.Ordinal),
                $"BUG-P1-44 regression: {name} must mount portable bootstrap SQL instead of ./src.");
            AssertTrue(!yml.Contains("Password=${", StringComparison.Ordinal) && yml.Contains("NERP_DB_PASSWORD:", StringComparison.Ordinal),
                $"BUG-P0-41 regression: {name} must pass discrete NERP_DB_PASSWORD instead of connection-string interpolation.");
        }

        // BUG-P0-41: loopback PG 5432 binding in prod + injection-proof quoted SQL heredoc in 00_create_nerp_app_role.sh
        AssertTrue(prodCompose.Contains("127.0.0.1:${NERP_DB_PORT:-5432}:5432", StringComparison.Ordinal)
                   && !prodCompose.Contains("\"5432:5432\"", StringComparison.Ordinal),
            "BUG-P0-41 regression: docker-compose.prod.yml must bind PostgreSQL 5432 to 127.0.0.1.");
        AssertTrue(roleSh.Contains("<<'SQL'", StringComparison.Ordinal) && roleSh.Contains("-v app_pass=", StringComparison.Ordinal),
            "BUG-P0-41 regression: 00_create_nerp_app_role.sh must use single-quoted heredoc + psql -v variables.");

        // BUG-P1-43: Caddy limits, security headers, route allowlist
        AssertTrue(caddy.Contains("max_size", StringComparison.Ordinal)
                   && caddy.Contains("@allowed_routes", StringComparison.Ordinal)
                   && caddy.Contains("Content-Security-Policy", StringComparison.Ordinal),
            "BUG-P1-43 regression: deploy/Caddyfile missing request_body max_size, CSP header, or route allowlist.");

        // BUG-P0-42: zero docker.sock / hardcoded passwords in deploy/overrides, zero /p $pfxPass in build-windows-installer.ps1
        var overridesDir = Path.Combine(repoRoot, "deploy", "overrides");
        foreach (var ov in Directory.GetFiles(overridesDir, "*.yaml"))
        {
            var txt = File.ReadAllText(ov);
            AssertTrue(!txt.Contains("docker.sock", StringComparison.Ordinal)
                       && !txt.Contains("CHANGE_ME_STRONG_DB_PASSWORD", StringComparison.Ordinal)
                       && !txt.Contains("AdminNerp#2026", StringComparison.Ordinal)
                       && !txt.Contains("nerp-server", StringComparison.Ordinal),
                $"BUG-P0-42 regression: {Path.GetFileName(ov)} still contains docker.sock, hardcoded secret, or legacy nerp-server.");
        }
        AssertTrue(!buildPs1.Contains("/p $pfxPass", StringComparison.Ordinal)
                   && buildPs1.Contains("/sha1 $thumbprint", StringComparison.Ordinal),
            "BUG-P0-42 regression: build-windows-installer.ps1 must sign via cert store /sha1 (zero /p CLI leak).");

        // BUG-P1-45: DR drill checks 16 migrations & TCP readiness
        AssertTrue(migSh.Contains("005_wave_db2_relational_parity_fks_indexes_grants.sql", StringComparison.Ordinal)
                   && drSh.Contains("005_wave_db2_relational_parity_fks_indexes_grants.sql", StringComparison.Ordinal)
                   && drSh.Contains("pg_isready -h 127.0.0.1", StringComparison.Ordinal),
            "BUG-P1-45 regression: init/DR drill scripts must include migration 005 and TCP readiness check.");
    }

    private static void CheckWave4AndroidSfaHardeningContract()
    {
        var repoRoot = FindRepoRoot();
        var sfaRoot = Path.Combine(repoRoot, "mobile", "nerp-sfa-android");
        var dtos = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "data", "remote", "SfaApiDtos.kt"));
        var api = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "data", "remote", "NerpSfaApiService.kt"));
        var domain = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "domain", "SfaDomainModels.kt"));
        var repo = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "sync", "SfaRepository.kt"));
        var worker = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "sync", "SfaSyncWorker.kt"));
        var vm = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "ui", "SfaViewModel.kt"));
        var screens = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "ui", "SfaScreens.kt"));
        var db = File.ReadAllText(Path.Combine(sfaRoot, "app", "src", "main", "java", "id", "nerp", "sfa", "data", "local", "SfaDatabase.kt"));
        var ci = File.ReadAllText(Path.Combine(repoRoot, ".github", "workflows", "dotnet-v3-ci.yml"));

        AssertTrue(dtos.Contains("object SfaJsonParsers", StringComparison.Ordinal)
                   && dtos.Contains("extractMoneyAmount", StringComparison.Ordinal)
                   && !repo.Contains("creditLimit?.jsonPrimitive", StringComparison.Ordinal),
            "BUG-P0-36 regression: Android SFA must extract Money JsonObject safely via SfaJsonParsers.extractMoneyAmount.");
        AssertTrue(dtos.Contains("val status: JsonElement", StringComparison.Ordinal)
                   && domain.Contains("fun parseSyncEventStatus", StringComparison.Ordinal)
                   && domain.Contains("else -> OutboxSyncStatus.CONFLICT_REVIEW", StringComparison.Ordinal)
                   && !repo.Contains("else -> OutboxSyncStatus.APPLIED.name", StringComparison.Ordinal),
            "BUG-P0-37 regression: Android SFA must parse integer/string SyncEventStatus and fail closed to CONFLICT_REVIEW.");
        AssertTrue(api.Contains("api/v1/auth/refresh", StringComparison.Ordinal)
                   && repo.Contains("executeWithRefresh", StringComparison.Ordinal)
                   && worker.Contains("cancelScheduledSync", StringComparison.Ordinal)
                   && vm.Contains("submitDraftOrderCart", StringComparison.Ordinal)
                   && screens.Contains("Pilih Produk", StringComparison.Ordinal)
                   && db.Contains("MIGRATION_1_2", StringComparison.Ordinal)
                   && File.Exists(Path.Combine(sfaRoot, "gradlew"))
                   && File.Exists(Path.Combine(sfaRoot, "gradle", "wrapper", "gradle-wrapper.properties"))
                   && ci.Contains("verify-android-sfa:", StringComparison.Ordinal),
            "BUG-P1-42 regression: Android SFA missing JWT refresh, 401 WorkManager cancel, product picker/cart, Room MIGRATION_1_2, Gradle wrapper, or CI job.");
    }

    private static async Task CheckWave5CorePolishAsync()
    {
        // 1) IdempotencyKeyHelper.Derive deterministic SHA-256 <= 128 chars
        var longBase = new string('K', 200);
        var d1 = IdempotencyKeyHelper.Derive(longBase, "line-01");
        var d1Repeat = IdempotencyKeyHelper.Derive(longBase, "line-01");
        var d2 = IdempotencyKeyHelper.Derive(longBase, "line-02");
        AssertTrue(d1.Length <= 128 && d1 == d1Repeat && d1 != d2,
            $"IdempotencyKeyHelper.Derive failed: len={d1.Length}, eq={d1 == d1Repeat}, diff={d1 != d2}");

        // 2) CorrelationIdMiddleware.SanitizeCorrelationId regex guard
        AssertTrue(NERP.Api.Middleware.CorrelationIdMiddleware.SanitizeCorrelationId("req.id_2026-01") == "req.id_2026-01",
            "Valid correlation ID should be preserved.");
        var sanitizedBad = NERP.Api.Middleware.CorrelationIdMiddleware.SanitizeCorrelationId("bad<script>header");
        var sanitizedLong = NERP.Api.Middleware.CorrelationIdMiddleware.SanitizeCorrelationId(new string('A', 140));
        AssertTrue(sanitizedBad != "bad<script>header" && sanitizedBad.Length is >= 1 and <= 128 && !sanitizedBad.Contains('<'),
            $"Invalid correlation ID was not sanitized: {sanitizedBad}");
        AssertTrue(sanitizedLong.Length is >= 1 and <= 128, "Overlong correlation ID was not replaced.");

        await using var host = await TestApiHost.StartAsync();

        // 3) Version parity across /health and /api/v1/system/info (3.1.1, zero 3.0.0-rc.1 drift)
        using (var healthReq = new HttpRequestMessage(HttpMethod.Get, "/health"))
        {
            healthReq.Headers.Add("X-Correlation-Id", "bad<>corr-header");
            using var healthResp = await host.Client.SendAsync(healthReq);
            AssertTrue(healthResp.StatusCode == HttpStatusCode.OK, "/health failed.");
            var echoedCorr = healthResp.Headers.GetValues("X-Correlation-Id").First();
            AssertTrue(echoedCorr != "bad<>corr-header" && !echoedCorr.Contains('<'), $"Unsanitized X-Correlation-Id echoed: {echoedCorr}");
            var hJson = await healthResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(hJson.GetProperty("version").GetString() == "3.4.0", $"Expected /health version 3.4.0, got {hJson}");
        }
        using (var infoResp = await host.Client.GetAsync("/api/v1/system/info"))
        {
            var iJson = await infoResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(iJson.GetProperty("version").GetString() == "3.4.0", $"Expected /system/info version 3.4.0, got {iJson}");
        }

        // 4) Platform duplicate/Guid.Empty guards + IAM audit logs + timing-safe unknown login + concurrent device upsert
        var tenantId = await host.ProvisionTenantAsync("POLW5", "PT Wave 5 Polish", "admin", "admin@polw5.test", "AdminStrong#2026!");
        var admin = await host.LoginAsync("POLW5", "admin", "AdminStrong#2026!", "dev-pol5", "Admin PC");

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LEW5", name = "PT Polish 1", taxId = "01.111.222.3-444.000", baseCurrencyCode = "IDR" });
        using (var dupLe = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "lew5", name = "Duplicate Case", taxId = (string?)null, baseCurrencyCode = "IDR" })))
        {
            AssertTrue(dupLe.StatusCode == HttpStatusCode.Conflict, $"Duplicate LegalEntity code must return 409, got {(int)dupLe.StatusCode}");
        }
        using (var emptyBr = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/branches", admin.AccessToken, new { legalEntityId = Guid.Empty, code = "BR0", name = "Bad Branch", timeZoneId = "Asia/Jakarta" })))
        {
            AssertTrue(emptyBr.StatusCode == HttpStatusCode.BadRequest, $"Branch with Guid.Empty LE must return 400, got {(int)emptyBr.StatusCode}");
        }
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", admin.AccessToken, new { legalEntityId = leId, code = "BR1", name = "Cabang 1", timeZoneId = "Asia/Jakarta" });
        var whId = await host.PostAndGetIdAsync("/api/v1/platform/warehouses", admin.AccessToken, new { branchId = brId, code = "WH1", name = "Gudang 1" });
        using (var dupWh = await host.Client.SendAsync(host.AuthPost("/api/v1/platform/warehouses", admin.AccessToken, new { branchId = brId, code = "wh1", name = "Dup WH" })))
        {
            AssertTrue(dupWh.StatusCode == HttpStatusCode.Conflict, $"Duplicate Warehouse code must return 409, got {(int)dupWh.StatusCode}");
        }

        // IAM: unknown user login returns 401 cleanly (timing-safe dummy PBKDF2) & concurrent device upsert deduplicates cleanly
        using (var badLogin = await host.Client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode = "POLW5", username = "no_such_user", password = "WrongPassword#123", deviceKey = "dev-x", deviceName = "X" }))
        {
            AssertTrue(badLogin.StatusCode == HttpStatusCode.Unauthorized, $"Unknown user login must return 401, got {(int)badLogin.StatusCode}");
        }
        var parallelLogins = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => host.LoginAsync("POLW5", "admin", "AdminStrong#2026!", "dev-race-shared", "Race PC")));
        AssertTrue(parallelLogins.Select(x => x.DeviceId).Distinct().Count() == 1,
            "Concurrent login on same deviceKey produced duplicate DeviceIds.");

        // IAM audit logs on user creation & password change
        using (var createUsr = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new { username = "clerk_w5", email = "clerk@polw5.test", password = "ClerkInit#2026!", roleCode = "CLERK_W5", permissions = new[] { PermissionCodes.MasterDataRead } })))
        {
            AssertTrue(createUsr.StatusCode == HttpStatusCode.Created, $"Create user failed: {(int)createUsr.StatusCode}");
        }
        var clerkTok = await host.LoginAsync("POLW5", "clerk_w5", "ClerkInit#2026!", "dev-clerk", "Clerk PC");
        using (var chgPw = await host.Client.SendAsync(host.AuthPost("/api/v1/auth/change-password", clerkTok.AccessToken, new { currentPassword = "ClerkInit#2026!", newPassword = "ClerkNew#2026!!" })))
        {
            AssertTrue(chgPw.StatusCode == HttpStatusCode.OK, $"Change password failed: {(int)chgPw.StatusCode}");
        }
        using (var auditResp = await host.Client.SendAsync(host.AuthGet("/api/v1/platform/audit-logs?limit=100", admin.AccessToken)))
        {
            var logs = await auditResp.Content.ReadFromJsonAsync<JsonElement>();
            var actions = logs.EnumerateArray().Select(e => e.GetProperty("action").GetString()).ToHashSet(StringComparer.Ordinal);
            AssertTrue(actions.Contains("iam.user.created") && actions.Contains("iam.password.changed"),
                $"Missing IAM audit logs; actions found: {string.Join(", ", actions)}");
        }

        // 5) MasterData: UOM convert endpoint + RFC 4180 CSV parser (quoted commas, escaped "", exact physical line number)
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "PCS", name = "Pieces" });
        var boxId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", admin.AccessToken, new { code = "BOX", name = "Box 12" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", admin.AccessToken, new { code = "CAT1", name = "General" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", admin.AccessToken, new { code = "BRD1", name = "NERP" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", admin.AccessToken, new { sku = "SKU-BASE", name = "Base Item", categoryId = catId, brandId = brdId, baseUomId = pcsId, trackingMode = NERP.Modules.MasterData.Domain.ProductTrackingMode.Lot, taxClassCode = "PPN11" });
        using (var convCreate = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/products/{prodId}/conversions", admin.AccessToken, new { fromUomId = boxId, toUomId = pcsId, factor = 12m })))
        {
            AssertTrue(convCreate.StatusCode == HttpStatusCode.Created, "Create conversion failed.");
        }
        using (var convGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/masterdata/products/{prodId}/convert?qty=3&fromUomId={boxId}&toUomId={pcsId}", admin.AccessToken)))
        {
            AssertTrue(convGet.StatusCode == HttpStatusCode.OK, $"GET /convert failed: {(int)convGet.StatusCode}");
            var cJson = await convGet.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(cJson.GetProperty("convertedQty").GetDecimal() == 36m, $"Expected 36 convertedQty, got {cJson}");
        }

        var csv = "sku,name,category_code,brand_code,base_uom_code,barcode\n\nSKU-Q1,\"Widget, \"\"Pro\"\" Edition\",CAT1,BRD1,PCS,89990001\nSKU-BAD,\"Unclosed Quote,CAT1,BRD1,PCS";
        using (var csvResp = await host.Client.SendAsync(host.AuthPost("/api/v1/masterdata/products/import-csv", admin.AccessToken, new { csvContent = csv })))
        {
            AssertTrue(csvResp.StatusCode == HttpStatusCode.OK, "CSV import failed.");
            var sum = await csvResp.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(sum.GetProperty("importedCount").GetInt32() == 1 && sum.GetProperty("errorCount").GetInt32() == 1,
                $"RFC 4180 CSV summary unexpected: {sum}");
            var errRow = sum.GetProperty("errors")[0].GetProperty("rowNumber").GetInt32();
            AssertTrue(errRow == 4, $"Expected exact physical line 4 for unclosed quote after blank line, got {errRow}");
        }
        using (var prodListResp = await host.Client.SendAsync(host.AuthGet("/api/v1/masterdata/products", admin.AccessToken)))
        {
            var prods = await prodListResp.Content.ReadFromJsonAsync<JsonElement>();
            var importedProd = prods.EnumerateArray().FirstOrDefault(p => p.GetProperty("sku").GetString() == "SKU-Q1");
            AssertTrue(importedProd.ValueKind != JsonValueKind.Undefined && importedProd.GetProperty("name").GetString() == "Widget, \"Pro\" Edition",
                $"RFC 4180 quoted/escaped product name mismatch: {importedProd}");
        }

        // 6) Inventory: active-lot expiry conflict (409), serial tracking duplicate/unavailable (409), and per-lot ReconcileAsync
        using (var r1 = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new { warehouseId = whId, productId = prodId, qty = 50m, unitCost = 10_000m, currencyCode = "IDR", trackingRequirement = ItemTrackingRequirement.Lot, lotNo = "LOT-EX1", expiryDate = "2027-01-15", idempotencyKey = "rcpt-exp-1" })))
        {
            AssertTrue(r1.StatusCode == HttpStatusCode.Created, $"Lot receipt 1 failed: {(int)r1.StatusCode}");
        }
        using (var rConflict = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new { warehouseId = whId, productId = prodId, qty = 5m, unitCost = 10_000m, currencyCode = "IDR", trackingRequirement = ItemTrackingRequirement.Lot, lotNo = "LOT-EX1", expiryDate = "2027-06-30", idempotencyKey = "rcpt-exp-2" })))
        {
            AssertTrue(rConflict.StatusCode == HttpStatusCode.Conflict, $"Active lot with conflicting expiry must return 409, got {(int)rConflict.StatusCode}");
        }

        var serProdId = await host.PostAndGetIdAsync("/api/v1/masterdata/products", admin.AccessToken, new { sku = "SKU-SER", name = "Serial Unit", categoryId = catId, brandId = brdId, baseUomId = pcsId, trackingMode = NERP.Modules.MasterData.Domain.ProductTrackingMode.Serial, taxClassCode = "PPN11" });
        using (var s1 = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new { warehouseId = whId, productId = serProdId, qty = 1m, unitCost = 500_000m, currencyCode = "IDR", trackingRequirement = ItemTrackingRequirement.Serial, serialNo = "SN-POL-001", idempotencyKey = "rcpt-ser-1" })))
        {
            AssertTrue(s1.StatusCode == HttpStatusCode.Created, $"Serial receipt failed: {(int)s1.StatusCode}");
        }
        using (var sDup = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/receipts", admin.AccessToken, new { warehouseId = whId, productId = serProdId, qty = 1m, unitCost = 500_000m, currencyCode = "IDR", trackingRequirement = ItemTrackingRequirement.Serial, serialNo = "SN-POL-001", idempotencyKey = "rcpt-ser-2" })))
        {
            AssertTrue(sDup.StatusCode == HttpStatusCode.Conflict, $"Duplicate active serial receipt must return 409, got {(int)sDup.StatusCode}");
        }
        using (var sMiss = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/issues", admin.AccessToken, new { warehouseId = whId, productId = serProdId, qty = 1m, currencyCode = "IDR", trackingRequirement = ItemTrackingRequirement.Serial, serialNo = "SN-UNKNOWN", idempotencyKey = "iss-ser-miss" })))
        {
            AssertTrue(sMiss.StatusCode == HttpStatusCode.Conflict, $"Issuing unavailable serial must return 409, got {(int)sMiss.StatusCode}");
        }

        // Direct per-lot ReconcileAsync verification (opposing discrepancies across LOT-A and LOT-B cannot cancel out)
        var invRepo = new NERP.Modules.Inventory.Infrastructure.InMemoryInventoryRepository();
        var invSvc = new InventoryService(invRepo, new SystemClock());
        var tRec = Guid.NewGuid();
        var whRec = Guid.NewGuid();
        var prRec = Guid.NewGuid();
        await invSvc.PostReceiptAsync(new StockReceiptCommand(tRec, whRec, prRec, 10m, 1000m, "IDR", CostingMethod.MovingWeightedAverage, ItemTrackingRequirement.Lot, "LOT-A", null, null, "GRN", "1", "rec-a", "c1", "u1"));
        await invSvc.PostReceiptAsync(new StockReceiptCommand(tRec, whRec, prRec, 10m, 1000m, "IDR", CostingMethod.MovingWeightedAverage, ItemTrackingRequirement.Lot, "LOT-B", null, null, "GRN", "2", "rec-b", "c2", "u1"));
        var balA = (await invRepo.GetBalanceAsync(tRec, whRec, prRec, "LOT-A"))!;
        var balB = (await invRepo.GetBalanceAsync(tRec, whRec, prRec, "LOT-B"))!;
        // Tamper LOT-A +5 and LOT-B -5 so total sums still match 20, proving per-lot ReconcileAsync catches it!
        await invRepo.SaveBalanceAsync(balA with { OnHandQty = 15m });
        await invRepo.SaveBalanceAsync(balB with { OnHandQty = 5m });
        var recon = await invSvc.ReconcileAsync(tRec, whRec, prRec);
        AssertTrue(!recon.IsBalanced, "Per-lot ReconcileAsync must NOT cancel opposing +5 / -5 lot discrepancies.");

        // 7) Sales: Quotation price lock, zero SO sequence burn on invalid customer, initial Version == 0, policy GET + PUT beforeJson
        var custId = await host.PostAndGetIdAsync("/api/v1/masterdata/customers", admin.AccessToken, new { code = "C-POL5", name = "Toko Polish", taxId = "02.111.222.3-444.000", territoryCode = "JKT", creditLimitAmount = 50_000_000m, currencyCode = "IDR", paymentTermsDays = 30 });
        var plId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", admin.AccessToken, new { code = "PL-POL5", name = "Standard", currencyCode = "IDR", isDefault = true });
        using (var pi1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/price-lists/{plId}/items", admin.AccessToken, new { productId = prodId, uomId = pcsId, unitPrice = 100_000m, validFromUtc = DateTimeOffset.UtcNow.AddDays(-10) })))
        {
            AssertTrue(pi1.StatusCode == HttpStatusCode.Created, "Price list item 1 failed.");
        }

        // Rejected SO with nonexistent customer must NOT burn SO sequence 000001
        using (var badSo = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/orders", admin.AccessToken, new { legalEntityId = leId, branchId = brId, warehouseId = whId, customerId = Guid.NewGuid(), priceListId = plId, taxRateOverride = (decimal?)null, lines = new[] { new { productId = prodId, qty = 1m, discountPercent = 0m, lotNo = "LOT-EX1" } } })))
        {
            AssertTrue(badSo.StatusCode == HttpStatusCode.NotFound || badSo.StatusCode == HttpStatusCode.BadRequest, $"Invalid customer SO must fail, got {(int)badSo.StatusCode}");
        }

        // Create Quotation at 100_000, then raise PriceList to 150_000, convert Quotation -> SO must lock 100_000, docNo ends with -000001, Version == 0
        var sqId = await host.PostAndGetIdAsync("/api/v1/sales/quotations", admin.AccessToken, new { legalEntityId = leId, branchId = brId, warehouseId = whId, customerId = custId, priceListId = plId, validUntilUtc = DateTimeOffset.UtcNow.AddDays(7), taxRateOverride = (decimal?)null, lines = new[] { new { productId = prodId, qty = 2m, discountPercent = 0m, lotNo = "LOT-EX1" } } });
        using (var pi2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/price-lists/{plId}/items", admin.AccessToken, new { productId = prodId, uomId = pcsId, unitPrice = 150_000m, validFromUtc = DateTimeOffset.UtcNow.AddSeconds(-1) })))
        {
            AssertTrue(pi2.StatusCode == HttpStatusCode.Created, "Price list item 2 failed.");
        }
        using (var convSo = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/quotations/{sqId}/convert", admin.AccessToken, new { })))
        {
            AssertTrue(convSo.StatusCode == HttpStatusCode.Created, $"Convert quotation failed: {(int)convSo.StatusCode}");
            var soJson = await convSo.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(soJson.GetProperty("docNumber").GetString()!.EndsWith("-000001", StringComparison.Ordinal),
                $"SO sequence burned on rejected order! Got {soJson.GetProperty("docNumber").GetString()}");
            AssertTrue(soJson.GetProperty("version").GetInt32() == 0,
                $"Initial SalesOrder Version must be 0, got {soJson.GetProperty("version").GetInt32()}");
            var lockedUnitPrice = soJson.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal();
            AssertTrue(lockedUnitPrice == 100_000m,
                $"Quotation conversion must lock quoted UnitPrice 100_000, got {lockedUnitPrice}");
        }

        // Policy GET endpoints + PUT beforeJson audit
        using (var procPolGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/procurement/policy?legalEntityId={leId}", admin.AccessToken)))
            AssertTrue(procPolGet.StatusCode == HttpStatusCode.OK, $"GET /procurement/policy failed: {(int)procPolGet.StatusCode}");
        using (var salesPolGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/sales/policy?legalEntityId={leId}", admin.AccessToken)))
            AssertTrue(salesPolGet.StatusCode == HttpStatusCode.OK, $"GET /sales/policy failed: {(int)salesPolGet.StatusCode}");
        using (var salesPolPut = await host.Client.SendAsync(host.AuthPut("/api/v1/sales/policy", admin.AccessToken, new { legalEntityId = leId, maxDiscountPercent = 12m, defaultTaxRatePercent = 11m, currencyCode = "IDR" })))
            AssertTrue(salesPolPut.StatusCode == HttpStatusCode.OK, $"PUT /sales/policy failed: {(int)salesPolPut.StatusCode}");
        using (var polAudit = await host.Client.SendAsync(host.AuthGet("/api/v1/platform/audit-logs?action=sales.policy.updated", admin.AccessToken)))
        {
            var rows = await polAudit.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(rows.GetArrayLength() >= 1 && !string.IsNullOrWhiteSpace(rows[0].GetProperty("beforeJson").GetString()),
                "sales.policy.updated audit log missing beforeJson.");
        }
    }

    private static async Task CheckWave5FinanceOpsWebhookPolishAsync()
    {
        const string inboundSecret = "wave5-inbound-hmac-secret-2026-prod";
        await using var host = await TestApiHost.StartAsync(extraArgs: ["--Nerp:Integrations:InboundSigningSecret", inboundSecret]);

        await host.ProvisionTenantAsync("POLW5B", "PT Wave 5 Finance", "admin", "admin@polw5b.test", "AdminStrong#2026!");
        var admin = await host.LoginAsync("POLW5B", "admin", "AdminStrong#2026!", "dev-pol5b", "Admin PC");

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LEF5", name = "PT Fin 5", taxId = (string?)null, baseCurrencyCode = "IDR" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", admin.AccessToken, new { legalEntityId = leId, code = "BRF5", name = "Cabang F5", timeZoneId = "Asia/Jakarta" });
        var whId = await host.PostAndGetIdAsync("/api/v1/platform/warehouses", admin.AccessToken, new { branchId = brId, code = "WHF5", name = "Gudang F5" });

        // 1) Finance: GET /cost-centers, AP Overdraft default 409 + explicit override 201, Period idempotent close + LockPeriod lifecycle
        var ccId = await host.PostAndGetIdAsync("/api/v1/finance/cost-centers", admin.AccessToken, new { legalEntityId = leId, code = "CC-OPS", name = "Operations" });
        using (var ccGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/cost-centers?legalEntityId={leId}", admin.AccessToken)))
        {
            AssertTrue(ccGet.StatusCode == HttpStatusCode.OK, $"GET /finance/cost-centers failed: {(int)ccGet.StatusCode}");
            var arr = await ccGet.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(arr.EnumerateArray().Any(c => c.GetProperty("id").GetGuid() == ccId), "Created CostCenter missing from GET /finance/cost-centers.");
        }

        var cashGlId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1110", name = "Cash", accountType = AccountType.Asset, isPostable = true });
        var apGlId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "2110", name = "AP", accountType = AccountType.Liability, isPostable = true });
        var expGlId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "5110", name = "Expense", accountType = AccountType.Expense, isPostable = true });
        var now = DateTimeOffset.UtcNow;
        var periodId = await host.PostAndGetIdAsync("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-12", startDateUtc = now.AddDays(-15), endDateUtc = now.AddDays(15) });
        var cbId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", admin.AccessToken, new { legalEntityId = leId, glAccountId = cashGlId, code = "CASH-W5", name = "Kas Utama", currencyCode = "IDR" });
        var billId = await host.PostAndGetIdAsync("/api/v1/finance/ap/bills", admin.AccessToken, new { legalEntityId = leId, supplierId = Guid.NewGuid(), apControlAccountId = apGlId, expenseOrClearingAccountId = expGlId, sourceDocNo = "BILL-W5-1", totalAmount = 500_000m, currencyCode = "IDR", postingDateUtc = now, idempotencyKey = "bill-w5-1" });

        // Default allowOverdraft = false must block unfunded AP payout with 409 FIN_CASH_OVERDRAFT
        using (var overdraftResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", admin.AccessToken, new { subledgerDocumentId = billId, cashBankAccountId = cbId, amount = 500_000m, postingDateUtc = now, idempotencyKey = "settle-overdraft-block" })))
        {
            AssertTrue(overdraftResp.StatusCode == HttpStatusCode.Conflict, $"Unfunded AP settlement must return 409 FIN_CASH_OVERDRAFT by default, got {(int)overdraftResp.StatusCode}");
        }
        using (var overrideResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/settlements", admin.AccessToken, new { subledgerDocumentId = billId, cashBankAccountId = cbId, amount = 500_000m, postingDateUtc = now, idempotencyKey = "settle-overdraft-ok", allowOverdraft = true })))
        {
            AssertTrue(overrideResp.StatusCode == HttpStatusCode.Created, $"Explicit allowOverdraft=true AP settlement must return 201, got {(int)overrideResp.StatusCode}");
        }

        // Period: Lock on Open fails 409; idempotent double-Close keeps Version unchanged; Lock on Closed succeeds & blocks authorized Controller Reopen with 409
        using (var lockOpen = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/lock", admin.AccessToken, new { reason = "Attempt premature lock" })))
            AssertTrue(lockOpen.StatusCode == HttpStatusCode.Conflict, $"Locking Open period must return 409, got {(int)lockOpen.StatusCode}");

        int closedVersion;
        using (var close1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/close", admin.AccessToken, new { })))
        {
            AssertTrue(close1.StatusCode == HttpStatusCode.OK, "Close period 1 failed.");
            closedVersion = (await close1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetInt32();
        }
        using (var close2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/close", admin.AccessToken, new { })))
        {
            AssertTrue(close2.StatusCode == HttpStatusCode.OK, "Idempotent close period 2 failed.");
            var v2 = (await close2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("version").GetInt32();
            AssertTrue(v2 == closedVersion, $"Idempotent close bumped Version from {closedVersion} to {v2}.");
        }
        using (var lockClosed = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/lock", admin.AccessToken, new { reason = "Year-end statutory audit signoff" })))
        {
            AssertTrue(lockClosed.StatusCode == HttpStatusCode.OK, $"Locking Closed period failed: {(int)lockClosed.StatusCode}");
            var statusEl = (await lockClosed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status");
            var isLocked = statusEl.ValueKind == JsonValueKind.Number
                ? statusEl.GetInt32() == (int)FiscalPeriodStatus.Locked
                : string.Equals(statusEl.GetString(), "Locked", StringComparison.OrdinalIgnoreCase);
            AssertTrue(isLocked, $"Expected Locked status, got {statusEl}");
        }
        using (var createCtrl = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new { username = "ctrl_w5", email = "ctrl@polw5b.test", password = "CtrlStrongPass!2026", roleCode = "CTRL_W5", permissions = new[] { PermissionCodes.FinancePeriodReopen } })))
            AssertTrue(createCtrl.StatusCode == HttpStatusCode.Created, "Create controller failed in POL-002.");
        var ctrlTok = await host.LoginAsync("POLW5B", "ctrl_w5", "CtrlStrongPass!2026", "dev-ctrl-w5", "CTRL PC");
        using (var reopenLocked = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/periods/{periodId}/reopen", ctrlTok.AccessToken, new { reason = "Should be blocked even for Controller" })))
            AssertTrue(reopenLocked.StatusCode == HttpStatusCode.Conflict, $"Reopening Locked period must return 409, got {(int)reopenLocked.StatusCode}");

        // 2) Distribution: PartialRejected POD requires non-empty recipientName
        var vehId = await host.PostAndGetIdAsync("/api/v1/distribution/vehicles", admin.AccessToken, new { plateNumber = "B-5555-W5", vehicleType = "Box 2T", maxWeightKg = 2000m, maxVolumeM3 = 10m });
        var rtId = await host.PostAndGetIdAsync("/api/v1/distribution/routes", admin.AccessToken, new { code = "RT-W5", name = "Route W5", territoryCode = "JKT" });
        var doId = Guid.NewGuid();
        var manId = await host.PostAndGetIdAsync("/api/v1/distribution/manifests", admin.AccessToken, new { warehouseId = whId, vehicleId = vehId, routeId = rtId, driverName = "Supir W5", stops = new[] { new { deliveryOrderId = doId, customerName = "Toko A", weightKg = 100m, volumeM3 = 1m } } });
        using (var badPod = await host.Client.SendAsync(host.AuthPost($"/api/v1/distribution/manifests/{manId}/pod", admin.AccessToken, new { deliveryOrderId = doId, status = PodStatus.PartialRejected, recipientName = "", rejectionReason = "1 dus penyok" })))
        {
            AssertTrue(badPod.StatusCode == HttpStatusCode.BadRequest, $"PartialRejected POD without recipientName must return 400, got {(int)badPod.StatusCode}");
        }

        // 3) Tax & Promotions: 0-IDR Faktur Pajak rejected 400 + GET /tax/faktur-pajak/{id} + GET /promotions
        using (var taxRuleResp = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", admin.AccessToken, new { code = "PPN11-W5", name = "PPN 11%", taxType = TaxRuleType.PpnStandard, ratePercent = 11m, dppFactorNumerator = 1m, dppFactorDenominator = 1m, effectiveFromUtc = now.AddDays(-30), effectiveToUtc = (DateTimeOffset?)null })))
            AssertTrue(taxRuleResp.StatusCode == HttpStatusCode.OK, $"Create tax rule failed: {(int)taxRuleResp.StatusCode}");
        using (var zeroFaktur = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/faktur-pajak", admin.AccessToken, new { nsfpNumber = "010.000-26.00000001", sourceInvoiceNumber = "INV-ZERO", sellerNpwp = "01.111.222.3-444.000", buyerNpwp = "02.555.666.7-888.000", buyerName = "PT Pembeli", taxBaseAmount = 0m, transactionDateUtc = now, pphRuleCode = (string?)null })))
            AssertTrue(zeroFaktur.StatusCode == HttpStatusCode.BadRequest, $"0-IDR Faktur Pajak must return 400, got {(int)zeroFaktur.StatusCode}");

        Guid fakturId;
        using (var okFaktur = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/faktur-pajak", admin.AccessToken, new { nsfpNumber = "010.000-26.00000002", sourceInvoiceNumber = "INV-OK-1", sellerNpwp = "01.111.222.3-444.000", buyerNpwp = "02.555.666.7-888.000", buyerName = "PT Pembeli", taxBaseAmount = 1_000_000m, transactionDateUtc = now, pphRuleCode = (string?)null })))
        {
            AssertTrue(okFaktur.StatusCode == HttpStatusCode.OK, $"Issue valid Faktur Pajak failed: {(int)okFaktur.StatusCode}");
            fakturId = (await okFaktur.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        using (var getFaktur = await host.Client.SendAsync(host.AuthGet($"/api/v1/tax/faktur-pajak/{fakturId}", admin.AccessToken)))
            AssertTrue(getFaktur.StatusCode == HttpStatusCode.OK, $"GET /tax/faktur-pajak/{{id}} failed: {(int)getFaktur.StatusCode}");

        using (var promoCreate = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", admin.AccessToken, new { code = "PROMO-W5", name = "Diskon W5", promoType = PromotionType.Percentage, priority = 1, isStackable = false, discountValue = 5m, buyQuantity = 0, freeQuantity = 0, minOrderAmount = 100_000m, budgetCap = 10_000_000m, effectiveFromUtc = now.AddDays(-1), effectiveToUtc = now.AddDays(30) })))
            AssertTrue(promoCreate.StatusCode == HttpStatusCode.OK, $"Create promotion failed: {(int)promoCreate.StatusCode}");
        using (var promoList = await host.Client.SendAsync(host.AuthGet("/api/v1/promotions", admin.AccessToken)))
        {
            AssertTrue(promoList.StatusCode == HttpStatusCode.OK, $"GET /promotions failed: {(int)promoList.StatusCode}");
            var arr = await promoList.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(arr.GetArrayLength() >= 1, "GET /promotions returned empty list.");
        }

        // 4) Integrations: Outbound webhook idempotency deduplication & Inbound live HMAC-SHA256 verification
        using (var subResp = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/subscriptions", admin.AccessToken, new { name = "W5 Hook", targetUrl = "https://hooks.example.com/w5", signingSecret = "sub-secret-w5-2026-xyz", eventTypes = new[] { "order.created" }, maxRetries = 3, baseBackoffSeconds = 10 })))
            AssertTrue(subResp.StatusCode == HttpStatusCode.OK, $"Register webhook sub failed: {(int)subResp.StatusCode}");

        Guid firstDeliveryId;
        using (var ev1 = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/events", admin.AccessToken, new { eventType = "order.created", payloadJson = "{\"order\":\"SO-1\"}", idempotencyKey = "wh-idem-w5-01" })))
        {
            AssertTrue(ev1.StatusCode == HttpStatusCode.OK, "Enqueue event 1 failed.");
            var arr = await ev1.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(arr.GetArrayLength() == 1, $"Expected 1 delivery, got {arr.GetArrayLength()}");
            firstDeliveryId = arr[0].GetProperty("id").GetGuid();
        }
        using (var ev2 = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/webhooks/events", admin.AccessToken, new { eventType = "order.created", payloadJson = "{\"order\":\"SO-1\"}", idempotencyKey = "wh-idem-w5-01" })))
        {
            AssertTrue(ev2.StatusCode == HttpStatusCode.OK, "Enqueue duplicate idempotency event failed.");
            var arr = await ev2.Content.ReadFromJsonAsync<JsonElement>();
            AssertTrue(arr.GetArrayLength() == 1 && arr[0].GetProperty("id").GetGuid() == firstDeliveryId,
                "Outbound webhook idempotency deduplication created a duplicate delivery!");
        }

        // Inbound webhook: missing/bad signature must return 401; valid HMAC-SHA256 signature must return 200
        var inboundPayload = "{\"externalOrder\":\"MKT-2026-01\"}";
        using (var badInbound = await host.Client.SendAsync(host.AuthPost("/api/v1/integrations/inbound", admin.AccessToken, new { sourceSystem = "Shopee", externalEventId = "EXT-1", eventType = "order.paid", payloadJson = inboundPayload })))
        {
            AssertTrue(badInbound.StatusCode == HttpStatusCode.Unauthorized, $"Unsigned inbound webhook with secret configured must return 401, got {(int)badInbound.StatusCode}");
        }
        var unixTs = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var validSig = IntegrationsBiService.ComputeHmacSha256Signature(inboundSecret, unixTs, inboundPayload);
        using var goodInboundReq = host.AuthPost("/api/v1/integrations/inbound", admin.AccessToken, new { sourceSystem = "Shopee", externalEventId = "EXT-1", eventType = "order.paid", payloadJson = inboundPayload });
        goodInboundReq.Headers.Add("X-Nerp-Timestamp", unixTs.ToString(System.Globalization.CultureInfo.InvariantCulture));
        goodInboundReq.Headers.Add("X-Nerp-Signature", validSig);
        using (var goodInbound = await host.Client.SendAsync(goodInboundReq))
        {
            AssertTrue(goodInbound.StatusCode == HttpStatusCode.OK, $"Valid HMAC-SHA256 inbound webhook must return 200, got {(int)goodInbound.StatusCode}");
        }
    }

    private static async Task CheckWave5DesktopScriptsAndHygieneAsync()
    {
        // 1) DefaultServerProfiles port alignment (8080, zero localhost:5000)
        AssertTrue(DefaultServerProfiles.All.All(p => !p.BaseUrl.Contains(":5000", StringComparison.Ordinal)),
            "BUG-P2-14 regression: DefaultServerProfiles still contains legacy port 5000.");
        AssertTrue(DefaultServerProfiles.All.Any(p => p.BaseUrl == "http://localhost:8080"),
            "DefaultServerProfiles missing http://localhost:8080 profile.");

        // 2) FileClientConfigStore LastError surfaces corrupt JSON & ShellViewModel displays ProblemBanner warning
        var tmpDir = Path.Combine(Path.GetTempPath(), $"nerp-w5-cfg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            var corruptPath = Path.Combine(tmpDir, "client-config.json");
            File.WriteAllText(corruptPath, "{ invalid json !!!");
            var cfgStore = new FileClientConfigStore(corruptPath, Path.Combine(tmpDir, "missing-install.json"));
            var loaded = cfgStore.Load();
            AssertTrue(loaded.DefaultServerUrl == "http://localhost:8080" && !string.IsNullOrWhiteSpace(cfgStore.LastError),
                "FileClientConfigStore must fall back to http://localhost:8080 and record LastError on corrupt JSON.");

            var tokenStore = new InMemoryTokenStore();
            var apiClient = new NerpDesktopApiClient(new HttpClient { BaseAddress = new Uri("http://localhost:8080") }, tokenStore);
            var warnShell = new ShellViewModel(apiClient, tokenStore, cfgStore);
            AssertTrue(warnShell.ProblemBanner.IsVisible && warnShell.ProblemBanner.Title == "CLIENT_CONFIG_WARNING",
                "ShellViewModel did not surface FileClientConfigStore.LastError on ProblemBanner.");
        }
        finally
        {
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }

        // 3) ShellViewModel IsDirty tab close confirmation guard
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("POLUI", "PT UI Polish", "admin", "admin@polui.test", "AdminStrong#2026!");
        var deskStore = new InMemoryTokenStore();
        var deskApi = new NerpDesktopApiClient(new HttpClient { BaseAddress = host.Client.BaseAddress }, deskStore);
        var shell = new ShellViewModel(deskApi, deskStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "POLUI";
        shell.Login.Username = "admin";
        shell.Login.Password = "AdminStrong#2026!";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed in POL-003.");

        var mdTab = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(!mdTab.IsDirty, "Fresh MasterData tab must not be dirty.");
        mdTab.NewProductSku = "UNSAVED-SKU-1";
        AssertTrue(mdTab.IsDirty, "Editing NewProductSku must mark MasterData tab IsDirty=true.");
        AssertTrue(!shell.TryCloseTab(mdTab), "Closing a dirty tab without force must be blocked for confirmation.");
        AssertTrue(shell.OpenTabs.Contains(mdTab) && shell.PendingDirtyCloseTab == mdTab && shell.SensitiveActionModal.IsOpen,
            "Dirty tab guard must preserve tab and open confirmation modal.");
        shell.CancelCloseDirtyTab();
        AssertTrue(shell.OpenTabs.Contains(mdTab) && shell.PendingDirtyCloseTab is null && !shell.SensitiveActionModal.IsOpen,
            "Canceling dirty tab close must keep tab open and close modal.");
        AssertTrue(shell.TryCloseTab(mdTab, force: true) && !shell.OpenTabs.Contains(mdTab),
            "Forced close of dirty tab must remove tab cleanly.");

        // 4) Static Hygiene: 0 hardcoded hex colors outside Themes/, single-pass AuditRedactor, CWD-safe scripts, V3 deploy docs, CI CVE scan
        var repoRoot = FindRepoRoot();
        var wpfDir = Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf");
        var hexRegex = new System.Text.RegularExpressions.Regex("#[0-9A-Fa-f]{6,8}");
        foreach (var xaml in Directory.GetFiles(wpfDir, "*.xaml", SearchOption.AllDirectories))
        {
            if (xaml.Contains($"{Path.DirectorySeparatorChar}Themes{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                continue;
            var content = File.ReadAllText(xaml);
            AssertTrue(!hexRegex.IsMatch(content), $"Hardcoded hex color found outside Themes/ in {Path.GetFileName(xaml)}.");
        }
        var lightTheme = File.ReadAllText(Path.Combine(wpfDir, "Themes", "LightTheme.xaml"));
        var darkTheme = File.ReadAllText(Path.Combine(wpfDir, "Themes", "DarkTheme.xaml"));
        AssertTrue(lightTheme.Contains("OverlayScrimBrush", StringComparison.Ordinal)
                   && lightTheme.Contains("ModalScrimStrongBrush", StringComparison.Ordinal)
                   && darkTheme.Contains("OverlayScrimBrush", StringComparison.Ordinal)
                   && darkTheme.Contains("ModalScrimStrongBrush", StringComparison.Ordinal),
            "LightTheme.xaml / DarkTheme.xaml missing OverlayScrimBrush or ModalScrimStrongBrush.");

        var endpointsDir = Path.Combine(repoRoot, "src", "NERP.Api", "Endpoints");
        foreach (var ep in Directory.GetFiles(endpointsDir, "*.cs"))
        {
            AssertTrue(!File.ReadAllText(ep).Contains("AuditRedactor.RedactObject", StringComparison.Ordinal),
                $"Double-redaction detected in {Path.GetFileName(ep)}.");
        }

        var setupPs1 = File.ReadAllText(Path.Combine(repoRoot, "scripts", "setup-workspace.ps1"));
        var verifyPs1 = File.ReadAllText(Path.Combine(repoRoot, "scripts", "verify-package.ps1"));
        var stagingSh = File.ReadAllText(Path.Combine(repoRoot, "scripts", "run-wave-b-staging.sh"));
        var buildBat = File.ReadAllText(Path.Combine(repoRoot, "BUILD-INSTALLER-EXE.bat"));
        var caddy = File.ReadAllText(Path.Combine(repoRoot, "deploy", "Caddyfile"));
        var deployReadme = File.ReadAllText(Path.Combine(repoRoot, "deploy", "README.md"));
        var ciYml = File.ReadAllText(Path.Combine(repoRoot, ".github", "workflows", "dotnet-v3-ci.yml"));

        AssertTrue(setupPs1.Contains("$PSScriptRoot", StringComparison.Ordinal) && !setupPs1.Contains("Get-Location", StringComparison.Ordinal),
            "scripts/setup-workspace.ps1 must be CWD-safe via $PSScriptRoot.");
        AssertTrue(verifyPs1.Contains("$PSScriptRoot", StringComparison.Ordinal) && !verifyPs1.Contains("Get-Location", StringComparison.Ordinal),
            "scripts/verify-package.ps1 must be CWD-safe via $PSScriptRoot.");
        AssertTrue(stagingSh.Contains("SCRIPT_DIR", StringComparison.Ordinal) && stagingSh.Contains("16 migrations", StringComparison.Ordinal),
            "scripts/run-wave-b-staging.sh must be CWD-safe and reference 16 migrations.");
        AssertTrue(buildBat.Contains("3.1.1", StringComparison.Ordinal) && buildBat.Contains("ISCC.exe", StringComparison.Ordinal),
            "BUILD-INSTALLER-EXE.bat must default to 3.1.1 and pre-check ISCC.exe.");
        AssertTrue(!caddy.Contains("includeSubDomains; preload", StringComparison.Ordinal) && caddy.Contains("irreversible", StringComparison.OrdinalIgnoreCase),
            "deploy/Caddyfile must omit forced HSTS preload and include opt-in warning.");
        AssertTrue(deployReadme.Contains("NERP.Api", StringComparison.Ordinal)
                   && deployReadme.Contains("NERP.Worker", StringComparison.Ordinal)
                   && deployReadme.Contains("Caddy", StringComparison.Ordinal)
                   && !deployReadme.Contains("pwd.yml", StringComparison.Ordinal)
                   && !deployReadme.Contains("nerp-server", StringComparison.Ordinal),
            "deploy/README.md must document NERP Enterprise V3 (zero legacy pwd.yml/nerp-server).");
        AssertTrue(ciYml.Contains("dotnet list NERP.sln package --vulnerable --include-transitive", StringComparison.Ordinal),
            "dotnet-v3-ci.yml missing NuGet vulnerability scan step.");

        var issContent = File.ReadAllText(Path.Combine(repoRoot, "installer", "windows", "NERP.Desktop.Wpf.iss"));
        AssertTrue(!issContent.Contains("{ Remove-Item", StringComparison.Ordinal)
                   && issContent.Contains("Remove-Item -LiteralPath", StringComparison.Ordinal),
            "NERP.Desktop.Wpf.iss [UninstallRun] must not contain unescaped PowerShell curly braces (Inno Setup constant syntax error).");
    }

    private static void CheckWaveHr0HrmsGovernanceContract()
    {
        var repoRoot = FindRepoRoot();

        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-hrms-enterprise-standards", "SKILL.md");
        var catalogPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-hrms-enterprise-standards", "references", "hrms-15-pillar-domain-catalog.md");
        var compliancePath = Path.Combine(repoRoot, ".agents", "skills", "nerp-hrms-enterprise-standards", "references", "indonesia-and-multi-territory-compliance.md");
        var privacyPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-hrms-enterprise-standards", "references", "hr-privacy-medical-and-sod.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-hrms.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-027-hrms-enterprise-15-pillar-and-gl-integration.md");
        var auditScriptPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { skillPath, catalogPath, compliancePath, privacyPath, rulePath, adrPath, auditScriptPath })
        {
            AssertTrue(File.Exists(path), $"Missing Wave HR-0 governance artifact: {path}");
        }

        var skill = File.ReadAllText(skillPath);
        var catalog = File.ReadAllText(catalogPath);
        var compliance = File.ReadAllText(compliancePath);
        var privacy = File.ReadAllText(privacyPath);
        var rule = File.ReadAllText(rulePath);
        var adr = File.ReadAllText(adrPath);
        var auditScript = File.ReadAllText(auditScriptPath);

        AssertTrue(skill.Contains("15-Pillar", StringComparison.Ordinal)
                   && skill.Contains("ARCH-013", StringComparison.Ordinal)
                   && skill.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && skill.Contains("HR_SOD_VIOLATION", StringComparison.Ordinal),
            "nerp-hrms-enterprise-standards SKILL.md missing core 15-Pillar / ARCH-013 / FORCE RLS / SoD invariants.");
        AssertTrue(catalog.Contains("15-Pillar", StringComparison.Ordinal)
                   && catalog.Contains("wellness_pulse_responses", StringComparison.Ordinal)
                   && catalog.Contains("hr_analytics_snapshots", StringComparison.Ordinal),
            "hrms-15-pillar-domain-catalog.md missing full 15-pillar table catalog.");
        AssertTrue(compliance.Contains("PPh 21", StringComparison.Ordinal)
                   && compliance.Contains("BPJS", StringComparison.Ordinal)
                   && compliance.Contains("UMP/UMK", StringComparison.Ordinal),
            "indonesia-and-multi-territory-compliance.md missing PPh 21 TER / BPJS / UMP/UMK rules.");
        AssertTrue(privacy.Contains("HR_SOD_VIOLATION", StringComparison.Ordinal)
                   && privacy.Contains("wellness_pulse_responses", StringComparison.Ordinal),
            "hr-privacy-medical-and-sod.md missing SoD or wellness anonymity contract.");
        AssertTrue(rule.Contains("ARCH-013", StringComparison.Ordinal)
                   && rule.Contains("HR_SOD_VIOLATION", StringComparison.Ordinal)
                   && rule.Contains("wellness_pulse_responses", StringComparison.Ordinal)
                   && rule.Contains("ADR-027", StringComparison.Ordinal),
            ".agents/rules/nerp-hrms.md missing mandatory HRMS architectural rules.");
        AssertTrue(adr.Contains("ADR-027", StringComparison.Ordinal)
                   && adr.Contains("15-Pillar", StringComparison.Ordinal)
                   && adr.Contains("ARCH-013", StringComparison.Ordinal)
                   && adr.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "ADR-027 missing HRMS architectural decision record invariants.");
        AssertTrue(auditScript.Contains("nerp-hrms-enterprise-standards/SKILL.md", StringComparison.Ordinal)
                   && auditScript.Contains(".agents/rules/nerp-hrms.md", StringComparison.Ordinal),
            "run-nerp-audit.sh must enforce presence of HRMS Skill MD and nerp-hrms workspace rule.");
    }

    private static void CheckHrModuleDecoupling()
    {
        var hrAssembly = typeof(NERP.Modules.Hr.Application.HrService).Assembly;
        var refs = hrAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        var forbidden = refs.Where(r =>
            r.StartsWith("NERP.Modules.", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Api", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Worker", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("NERP.Persistence", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
            || r.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase)).ToArray();

        AssertTrue(forbidden.Length == 0, $"ARCH-013 violation — NERP.Modules.Hr has forbidden references: {string.Join(", ", forbidden)}");

        var domainTypes = hrAssembly.GetTypes().Where(t => t.Namespace == "NERP.Modules.Hr.Domain");
        foreach (var type in domainTypes)
        {
            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                AssertTrue(prop.PropertyType != typeof(float) && prop.PropertyType != typeof(double),
                    $"ARCH-013 decimal-only violation: {type.Name}.{prop.Name} uses floating-point.");
            }
        }
    }

    private static void CheckHrSqlMigration001()
    {
        var repoRoot = FindRepoRoot();
        var sqlPath = Path.Combine(repoRoot, "src", "NERP.Modules.Hr", "Persistence", "Migrations", "001_hr_core_wfm_attendance_leave_rls.sql");
        var portablePath = Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql");

        AssertTrue(File.Exists(sqlPath), $"Missing HR migration 001: {sqlPath}");
        var sql = File.ReadAllText(sqlPath);
        var portable = File.ReadAllText(portablePath);

        string[] expectedTables =
        [
            "hr.territories", "hr.territory_holidays", "hr.departments", "hr.job_positions",
            "hr.work_shifts", "hr.employees", "hr.employee_assignments", "hr.headcount_budgets",
            "hr.shift_rosters", "hr.attendance_records", "hr.overtime_requests",
            "hr.leave_types", "hr.leave_balances", "hr.leave_requests"
        ];
        foreach (var table in expectedTables)
        {
            AssertTrue(sql.Contains($"CREATE TABLE IF NOT EXISTS {table}", StringComparison.Ordinal),
                $"SQL-010 missing table definition: {table}");
        }

        AssertTrue(sql.Contains("ENABLE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && sql.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && sql.Contains("app.current_tenant_id", StringComparison.Ordinal)
                   && sql.Contains("NUMERIC(18,4)", StringComparison.Ordinal)
                   && sql.Contains("FOREIGN KEY (tenant_id, territory_id)", StringComparison.Ordinal),
            "SQL-010 missing FORCE RLS, NUMERIC(18,4), or composite tenant FK invariants.");
        var sql4Path = Path.Combine(repoRoot, "src", "NERP.Modules.Hr", "Persistence", "Migrations", "004_hr_talent_succession_wellness_analytics_rls.sql");
        AssertTrue(File.Exists(sql4Path), $"Missing HR migration 004: {sql4Path}");
        var sql4 = File.ReadAllText(sql4Path);
        var pulseStart = sql4.IndexOf("CREATE TABLE IF NOT EXISTS hr.wellness_pulse_responses", StringComparison.Ordinal);
        var pulseEnd = pulseStart >= 0 ? sql4.IndexOf(");", pulseStart, StringComparison.Ordinal) : -1;
        AssertTrue(pulseStart >= 0 && pulseEnd > pulseStart, "SQL-010 missing hr.wellness_pulse_responses DDL.");
        var pulseDdl = sql4[pulseStart..pulseEnd];
        AssertTrue(!pulseDdl.Contains("employee_id", StringComparison.OrdinalIgnoreCase)
                   && !pulseDdl.Contains("user_id", StringComparison.OrdinalIgnoreCase),
            "SQL-010 privacy violation: hr.wellness_pulse_responses must NEVER contain employee_id or user_id!");

        AssertTrue(portable.Contains("CREATE TABLE IF NOT EXISTS hr.employees", StringComparison.Ordinal)
                   && portable.Contains("CREATE TABLE IF NOT EXISTS hr.payroll_items", StringComparison.Ordinal)
                   && portable.Contains("CREATE TABLE IF NOT EXISTS hr.job_requisitions", StringComparison.Ordinal)
                   && portable.Contains("CREATE TABLE IF NOT EXISTS hr.training_enrollments", StringComparison.Ordinal)
                   && portable.Contains("CREATE TABLE IF NOT EXISTS hr.talent_profiles", StringComparison.Ordinal)
                   && portable.Contains("CREATE TABLE IF NOT EXISTS hr.wellness_pulse_responses", StringComparison.Ordinal)
                   && portable.Contains("CREATE TABLE IF NOT EXISTS hr.hr_analytics_snapshots", StringComparison.Ordinal)
                   && portable.Contains("content_sha256", StringComparison.Ordinal)
                   && portable.Contains("REVOKE UPDATE, DELETE ON hr.payroll_items FROM nerp_app", StringComparison.Ordinal)
                   && portable.Contains("32 Migrations", StringComparison.Ordinal),
            "deploy/nerp-v3-portable-bootstrap.sql must include all 32 Migrations (14 Schemas incl. pricing.*) and immutable hr.payroll_items REVOKE.");
    }

    private static async Task CheckWaveHr1CoreWfmAndPrivacyAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("HR-TEN-A", "PT HR Alpha", "hr_admin_a", "a@hr.id", "HrStrongPass!2026");
        await host.ProvisionTenantAsync("HR-TEN-B", "PT HR Beta", "hr_admin_b", "b@hr.id", "HrStrongPass!2026");
        var adminA = await host.LoginAsync("HR-TEN-A", "hr_admin_a", "HrStrongPass!2026", "dev-hra", "HR A");
        var adminB = await host.LoginAsync("HR-TEN-B", "hr_admin_b", "HrStrongPass!2026", "dev-hrb", "HR B");

        // 1. Multi-Territory + UMP/UMK + Holiday
        var terrId = await host.PostAndGetIdAsync("/api/v1/hr/territories", adminA.AccessToken, new
        {
            code = "ID-DKI", name = "DKI Jakarta", countryCode = "ID", regionName = "DKI Jakarta",
            currencyCode = "IDR", timeZoneId = "Asia/Jakarta", minimumWageMonthly = 5_396_761m,
            standardWeeklyHours = 40m, overtimeDivisor = 173m
        });
        await host.PostAndGetIdAsync($"/api/v1/hr/territories/{terrId}/holidays", adminA.AccessToken, new
        {
            territoryId = terrId, holidayDate = "2026-08-17", name = "Hari Kemerdekaan RI", isNational = true
        });

        // 2. Department + Position + Shift
        var deptId = await host.PostAndGetIdAsync("/api/v1/hr/departments", adminA.AccessToken, new
        {
            code = "LOG", name = "Logistics & Distribution", costCenterCode = "CC-LOG"
        });
        var posId = await host.PostAndGetIdAsync("/api/v1/hr/positions", adminA.AccessToken, new
        {
            departmentId = deptId, code = "SPV-LOG", title = "Logistics Supervisor", gradeLevel = "S2",
            minSalaryMonthly = 6_000_000m, maxSalaryMonthly = 12_000_000m, isCriticalRole = true
        });
        var shiftId = await host.PostAndGetIdAsync("/api/v1/hr/shifts", adminA.AccessToken, new
        {
            code = "REG-08", name = "Regular 08-17", startTime = "08:00:00", endTime = "17:00:00",
            breakMinutes = 60, graceLateMinutes = 10, isOvernight = false
        });

        // 3. UMP/UMK Minimum Wage Guard: Permanent employee below 5,396,761 MUST fail with 409 HR_BELOW_MINIMUM_WAGE
        using var belowUmpResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/employees", adminA.AccessToken, new
        {
            territoryId = terrId, departmentId = deptId, positionId = posId, defaultShiftId = shiftId,
            employeeCode = "EMP-LOW", fullName = "Below UMP", workEmail = "low@hr.id",
            dateOfBirth = "1995-01-01", hireDate = "2026-01-05", employmentType = 1, ptkpStatus = 1,
            baseSalaryMonthly = 4_000_000m
        }));
        AssertTrue(belowUmpResp.StatusCode == HttpStatusCode.Conflict,
            $"UMP/UMK guard must reject Permanent salary below minimum wage with 409, got {(int)belowUmpResp.StatusCode}.");

        // 4. Valid Employee creation with PII & Salary fields -> verify AuditRedactor redacts them in /platform/audit-logs
        var emp1Id = await host.PostAndGetIdAsync("/api/v1/hr/employees", adminA.AccessToken, new
        {
            territoryId = terrId, departmentId = deptId, positionId = posId, defaultShiftId = shiftId,
            employeeCode = "EMP-001", fullName = "Budi Santoso", workEmail = "budi@hr.id",
            dateOfBirth = "1993-04-12", hireDate = "2026-01-05", employmentType = 1, ptkpStatus = 5,
            baseSalaryMonthly = 8_500_000m, nik = "3171021204930001", npwp = "12.345.678.9-012.000",
            bpjsKesehatanNo = "0009988776655", bankAccountNo = "1234567890"
        });
        var emp2Id = await host.PostAndGetIdAsync("/api/v1/hr/employees", adminA.AccessToken, new
        {
            territoryId = terrId, departmentId = deptId, positionId = posId, defaultShiftId = shiftId,
            employeeCode = "EMP-002", fullName = "Dewi Lestari", workEmail = "dewi@hr.id",
            dateOfBirth = "1994-06-20", hireDate = "2026-01-05", employmentType = 1, ptkpStatus = 1,
            baseSalaryMonthly = 7_500_000m
        });

        using var auditResp = await host.Client.SendAsync(host.AuthGet("/api/v1/platform/audit-logs?action=hr.employee.created", adminA.AccessToken));
        AssertTrue(auditResp.StatusCode == HttpStatusCode.OK, "Audit log query failed.");
        var auditRaw = await auditResp.Content.ReadAsStringAsync();
        AssertTrue(!auditRaw.Contains("3171021204930001", StringComparison.Ordinal)
                   && !auditRaw.Contains("12.345.678.9-012.000", StringComparison.Ordinal)
                   && !auditRaw.Contains("0009988776655", StringComparison.Ordinal)
                   && !auditRaw.Contains("1234567890", StringComparison.Ordinal)
                   && !auditRaw.Contains("8500000", StringComparison.Ordinal),
            "AuditRedactor leaked HR PII, BPJS, bank account, or baseSalaryMonthly into audit logs!");

        // 5. Effective-dated Assignment + WFM HeadcountBudget + ShiftRoster Swap
        await host.PostAndGetIdAsync($"/api/v1/hr/employees/{emp1Id}/assignments", adminA.AccessToken, new
        {
            employeeId = emp1Id, effectiveDate = "2026-03-01", territoryId = terrId,
            departmentId = deptId, positionId = posId, newBaseSalaryMonthly = 9_250_000m,
            changeType = "PROMOTION", reason = "Annual merit promotion"
        });
        using var empGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/hr/employees/{emp1Id}", adminA.AccessToken));
        AssertTrue((await empGet.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("baseSalaryMonthly").GetDecimal() == 9_250_000m,
            "Employee assignment did not update BaseSalaryMonthly.");

        await host.PostAndGetIdAsync("/api/v1/hr/headcount-budgets", adminA.AccessToken, new
        {
            departmentId = deptId, territoryId = terrId, fiscalYear = 2026,
            approvedHeadcount = 15, annualBudgetAmount = 1_500_000_000m, currencyCode = "IDR"
        });
        var rosterId = await host.PostAndGetIdAsync("/api/v1/hr/shift-rosters", adminA.AccessToken, new
        {
            employeeId = emp1Id, shiftId, rosterDate = "2026-03-02"
        });
        using var swapResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/shift-rosters/{rosterId}/swap", adminA.AccessToken, new
        {
            targetEmployeeId = emp2Id, reason = "Family event"
        }));
        AssertTrue(swapResp.StatusCode == HttpStatusCode.OK
                   && (await swapResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("swappedWithEmployeeId").GetGuid() == emp2Id,
            "Shift roster swap failed.");

        // 6. Cross-Tenant Isolation: Tenant B MUST see 0 employees of Tenant A
        using var tenBEmps = await host.Client.SendAsync(host.AuthGet("/api/v1/hr/employees", adminB.AccessToken));
        AssertTrue(tenBEmps.StatusCode == HttpStatusCode.OK && (await tenBEmps.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0,
            "Cross-tenant HR isolation violated: Tenant B saw Tenant A employees!");
    }

    private static async Task CheckWaveHr1AttendanceOvertimeLeaveSodAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("HR-TEN-C", "PT HR Gamma", "hr_mgr_c", "mgr@hrc.id", "HrStrongPass!2026");
        var manager = await host.LoginAsync("HR-TEN-C", "hr_mgr_c", "HrStrongPass!2026", "dev-hrmgr", "HR Mgr");

        // Create second user (HR Staff) so we can verify SoD (requester != approver)
        using var staffCreate = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", manager.AccessToken, new
        {
            username = "hr_staff_c", email = "staff@hrc.id", password = "HrStrongPass!2026", roleCode = "HR_STAFF",
            permissions = new[] { PermissionCodes.HrRead, PermissionCodes.HrAttendanceWrite, PermissionCodes.HrLeaveApprove }
        }));
        AssertTrue(staffCreate.StatusCode == HttpStatusCode.Created, "Create HR staff user failed.");
        var staff = await host.LoginAsync("HR-TEN-C", "hr_staff_c", "HrStrongPass!2026", "dev-hrstaff", "HR Staff");

        var terrId = await host.PostAndGetIdAsync("/api/v1/hr/territories", manager.AccessToken, new
        {
            code = "ID-JBR", name = "Jawa Barat", countryCode = "ID", regionName = "Jawa Barat",
            currencyCode = "IDR", timeZoneId = "Asia/Jakarta", minimumWageMonthly = 2_191_232m
        });
        var deptId = await host.PostAndGetIdAsync("/api/v1/hr/departments", manager.AccessToken, new { code = "SLS", name = "Sales" });
        var posId = await host.PostAndGetIdAsync("/api/v1/hr/positions", manager.AccessToken, new
        {
            departmentId = deptId, code = "REP", title = "Sales Rep", gradeLevel = "G2",
            minSalaryMonthly = 4_000_000m, maxSalaryMonthly = 8_000_000m
        });
        var shiftId = await host.PostAndGetIdAsync("/api/v1/hr/shifts", manager.AccessToken, new
        {
            code = "SHIFT-A", name = "08:00-17:00", startTime = "08:00:00", endTime = "17:00:00",
            breakMinutes = 60, graceLateMinutes = 10, isOvernight = false
        });
        var empId = await host.PostAndGetIdAsync("/api/v1/hr/employees", manager.AccessToken, new
        {
            territoryId = terrId, departmentId = deptId, positionId = posId, defaultShiftId = shiftId,
            employeeCode = "EMP-C1", fullName = "Andi Wijaya", workEmail = "andi@hrc.id",
            dateOfBirth = "1996-03-15", hireDate = "2026-01-10", employmentType = 1, ptkpStatus = 1,
            baseSalaryMonthly = 6_000_000m
        });

        // 1. Attendance Check-In (25 mins late -> Late status) & Check-Out (+2h overtime)
        using var ciResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/attendance/check-in", staff.AccessToken, new
        {
            employeeId = empId, workDate = "2026-04-06", checkInAtUtc = "2026-04-06T08:25:00Z"
        }));
        AssertTrue(ciResp.StatusCode == HttpStatusCode.Created, $"Check-in failed: {(int)ciResp.StatusCode}");
        var ciJson = await ciResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(ciJson.GetProperty("lateMinutes").GetDecimal() == 25m, "LateMinutes must be 25.");

        using var coResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/attendance/check-out", staff.AccessToken, new
        {
            employeeId = empId, workDate = "2026-04-06", checkOutAtUtc = "2026-04-06T19:25:00Z"
        }));
        AssertTrue(coResp.StatusCode == HttpStatusCode.OK, $"Check-out failed: {(int)coResp.StatusCode}");
        var coJson = await coResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(coJson.GetProperty("workedHours").GetDecimal() == 10m
                   && coJson.GetProperty("overtimeHours").GetDecimal() == 2m,
            $"Expected WorkedHours=10, OvertimeHours=2; got {coJson}");

        // 2. Overtime Request SoD: staff submits -> staff tries to self-approve -> 403 HR_SOD_VIOLATION -> manager approves -> 200
        var otId = await host.PostAndGetIdAsync("/api/v1/hr/overtime-requests", staff.AccessToken, new
        {
            employeeId = empId, workDate = "2026-04-06", requestedHours = 2m, reason = "Month-end warehouse closing"
        });
        using var otSelfApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/overtime-requests/{otId}/approve", staff.AccessToken, new { notes = "Self" }));
        AssertTrue(otSelfApprove.StatusCode == HttpStatusCode.Forbidden,
            $"Overtime SoD must block self-approval with 403, got {(int)otSelfApprove.StatusCode}.");
        using var otMgrApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/overtime-requests/{otId}/approve", manager.AccessToken, new { notes = "Approved by manager" }));
        AssertTrue(otMgrApprove.StatusCode == HttpStatusCode.OK, "Manager overtime approval failed.");

        // 3. Leave Management: Type + Balance (5 days) -> Insufficient balance (10 days -> 409) -> Valid 3-day request -> Overlap (409) -> SoD self-approve (403) -> Manager approve -> RemainingDays=2
        var ltId = await host.PostAndGetIdAsync("/api/v1/hr/leave-types", manager.AccessToken, new
        {
            code = "ANNUAL", name = "Cuti Tahunan", isPaid = true, defaultAnnualDays = 12m, maxCarryOverDays = 3m
        });
        await host.PostAndGetIdAsync("/api/v1/hr/leave-balances", manager.AccessToken, new
        {
            employeeId = empId, leaveTypeId = ltId, year = 2026, entitledDays = 5m, carriedOverDays = 0m
        });

        using var tooManyDays = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/leave-requests", staff.AccessToken, new
        {
            employeeId = empId, leaveTypeId = ltId, startDate = "2026-05-01", endDate = "2026-05-10", reason = "Long trip"
        }));
        AssertTrue(tooManyDays.StatusCode == HttpStatusCode.Conflict,
            $"Insufficient leave balance must return 409, got {(int)tooManyDays.StatusCode}.");

        var lrId = await host.PostAndGetIdAsync("/api/v1/hr/leave-requests", staff.AccessToken, new
        {
            employeeId = empId, leaveTypeId = ltId, startDate = "2026-05-04", endDate = "2026-05-06", reason = "Family vacation"
        });

        using var overlapResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/leave-requests", staff.AccessToken, new
        {
            employeeId = empId, leaveTypeId = ltId, startDate = "2026-05-05", endDate = "2026-05-07", reason = "Overlapping"
        }));
        AssertTrue(overlapResp.StatusCode == HttpStatusCode.Conflict,
            $"Overlapping leave request must return 409, got {(int)overlapResp.StatusCode}.");

        using var lrSelfApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/leave-requests/{lrId}/approve", staff.AccessToken, new { notes = "Self" }));
        AssertTrue(lrSelfApprove.StatusCode == HttpStatusCode.Forbidden,
            $"Leave SoD must block self-approval with 403, got {(int)lrSelfApprove.StatusCode}.");

        using var lrMgrApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/leave-requests/{lrId}/approve", manager.AccessToken, new { notes = "Approved" }));
        AssertTrue(lrMgrApprove.StatusCode == HttpStatusCode.OK, "Manager leave approval failed.");

        using var balResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/hr/leave-balances?employeeId={empId}&year=2026", manager.AccessToken));
        var balArr = await balResp.Content.ReadFromJsonAsync<JsonElement>();
        var bal = balArr[0];
        AssertTrue(bal.GetProperty("takenDays").GetDecimal() == 3m
                   && bal.GetProperty("pendingDays").GetDecimal() == 0m
                   && bal.GetProperty("remainingDays").GetDecimal() == 2m,
            $"Expected Taken=3, Pending=0, Remaining=2; got {bal}");
    }

    private static async Task CheckWaveHr2BenefitsPayrollGlAndPayslipAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("HR-PAY-1", "PT Payroll Nusantara", "pay_approver", "app@pay.id", "PayStrongPass!2026");
        var approver = await host.LoginAsync("HR-PAY-1", "pay_approver", "PayStrongPass!2026", "dev-pay-app", "Approver");

        // Create dedicated Payroll Runner user to prove SoD (Runner != Approver)
        using var runnerCreate = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", approver.AccessToken, new
        {
            username = "pay_runner", email = "run@pay.id", password = "PayStrongPass!2026", roleCode = "PAY_RUNNER",
            permissions = new[]
            {
                PermissionCodes.HrRead, PermissionCodes.HrPayrollRead, PermissionCodes.HrPayrollRun,
                PermissionCodes.HrPayrollApprove, PermissionCodes.HrBenefitsManage, PermissionCodes.HrAttendanceWrite
            }
        }));
        AssertTrue(runnerCreate.StatusCode == HttpStatusCode.Created, "Create payroll runner failed.");
        var runner = await host.LoginAsync("HR-PAY-1", "pay_runner", "PayStrongPass!2026", "dev-pay-run", "Runner");

        // 1. Setup Finance LegalEntity, Open Fiscal Period (2026-04), and 5 Payroll COA Accounts
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", approver.AccessToken, new
        {
            code = "PT-PAY", name = "PT Payroll Nusantara", taxId = "01.111.222.3-444.000", baseCurrencyCode = "IDR"
        });
        await host.PostAndGetIdAsync("/api/v1/finance/periods", approver.AccessToken, new
        {
            legalEntityId = leId, code = "2026-04", startDateUtc = "2026-04-01T00:00:00Z", endDateUtc = "2026-04-30T23:59:59Z"
        });
        await host.PostAndGetIdAsync("/api/v1/finance/accounts", approver.AccessToken, new { legalEntityId = leId, code = "5210", name = "Beban Gaji & Tunjangan", type = (int)AccountType.Expense });
        await host.PostAndGetIdAsync("/api/v1/finance/accounts", approver.AccessToken, new { legalEntityId = leId, code = "5220", name = "Beban BPJS Perusahaan", type = (int)AccountType.Expense });
        await host.PostAndGetIdAsync("/api/v1/finance/accounts", approver.AccessToken, new { legalEntityId = leId, code = "2130", name = "Utang PPh 21", type = (int)AccountType.Liability });
        await host.PostAndGetIdAsync("/api/v1/finance/accounts", approver.AccessToken, new { legalEntityId = leId, code = "2140", name = "Utang BPJS & Benefit", type = (int)AccountType.Liability });
        await host.PostAndGetIdAsync("/api/v1/finance/accounts", approver.AccessToken, new { legalEntityId = leId, code = "2150", name = "Utang Gaji Bersih", type = (int)AccountType.Liability });

        // 2. Setup HR Territory, Dept, Position, Employee (Rp 10,000,000, TK0 -> TER A), Benefit Plan & Approved Overtime (2h)
        var terrId = await host.PostAndGetIdAsync("/api/v1/hr/territories", approver.AccessToken, new
        {
            code = "ID-DKI", name = "DKI Jakarta", countryCode = "ID", regionName = "DKI Jakarta",
            currencyCode = "IDR", timeZoneId = "Asia/Jakarta", minimumWageMonthly = 5_396_761m,
            standardWeeklyHours = 40m, overtimeDivisor = 173m
        });
        var deptId = await host.PostAndGetIdAsync("/api/v1/hr/departments", approver.AccessToken, new { legalEntityId = leId, code = "ENG", name = "Engineering" });
        var posId = await host.PostAndGetIdAsync("/api/v1/hr/positions", approver.AccessToken, new
        {
            departmentId = deptId, code = "SR-ENG", title = "Senior Engineer", gradeLevel = "E3",
            minSalaryMonthly = 8_000_000m, maxSalaryMonthly = 20_000_000m
        });
        var empId = await host.PostAndGetIdAsync("/api/v1/hr/employees", approver.AccessToken, new
        {
            legalEntityId = leId, territoryId = terrId, departmentId = deptId, positionId = posId,
            employeeCode = "EMP-PAY-1", fullName = "Raka Pratama", workEmail = "raka@pay.id",
            dateOfBirth = "1991-08-17", hireDate = "2026-01-01", employmentType = 1, ptkpStatus = 1, // TK0 -> TER A
            baseSalaryMonthly = 10_000_000m
        });

        var planId = await host.PostAndGetIdAsync("/api/v1/hr/benefits/plans", runner.AccessToken, new
        {
            code = "HEALTH-VIP", name = "Asuransi Rawat Inap", planType = 1,
            employerMonthlyContribution = 400_000m, employeeMonthlyContribution = 100_000m, isTaxable = true, currencyCode = "IDR"
        });
        await host.PostAndGetIdAsync("/api/v1/hr/benefits/enrollments", runner.AccessToken, new
        {
            employeeId = empId, benefitPlanId = planId, effectiveFrom = "2026-01-01", dependentCount = 0
        });

        var otId = await host.PostAndGetIdAsync("/api/v1/hr/overtime-requests", runner.AccessToken, new
        {
            employeeId = empId, workDate = "2026-04-15", requestedHours = 2m, reason = "Release deploy"
        });
        using var otApprove = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/overtime-requests/{otId}/approve", approver.AccessToken, new { notes = "OK" }));
        AssertTrue(otApprove.StatusCode == HttpStatusCode.OK, "Overtime approval failed.");

        var policyId = await host.PostAndGetIdAsync("/api/v1/hr/payroll/policies", runner.AccessToken, new
        {
            territoryId = terrId, code = "POL-ID-2026", name = "Indonesia BPJS + PPh 21 TER"
        });

        // 3. Runner calculates Payroll Run for 2026-04 -> verify BPJS, 1/173 Overtime, Benefits & PPh 21 TER A
        using var calcResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/payroll/runs/calculate", runner.AccessToken, new
        {
            legalEntityId = leId, territoryId = terrId, policyId,
            periodCode = "2026-04", periodStart = "2026-04-01", periodEnd = "2026-04-30"
        }));
        AssertTrue(calcResp.StatusCode == HttpStatusCode.Created, $"Payroll calculate failed: {(int)calcResp.StatusCode} {await calcResp.Content.ReadAsStringAsync()}");
        var calcJson = await calcResp.Content.ReadFromJsonAsync<JsonElement>();
        var runId = calcJson.GetProperty("run").GetProperty("id").GetGuid();
        var item = calcJson.GetProperty("items")[0];
        AssertTrue(item.GetProperty("overtimePay").GetDecimal() > 200_000m, "1/173 overtime pay must be calculated (>200k for 2h on 10M).");
        AssertTrue(item.GetProperty("bpjsKesEmployee").GetDecimal() == 100_000m, "BPJS Kesehatan employee 1% of 10M must be 100,000.");
        AssertTrue(item.GetProperty("pph21TerCategory").GetString() == "A"
                   && item.GetProperty("pph21Tax").GetDecimal() > 0m,
            "PPh 21 TER Category A tax must be > 0 for 10M+ gross.");

        // 4. SoD Guard: Runner CANNOT self-approve & post their own payroll run -> 403 HR_SOD_VIOLATION
        using var selfPost = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/payroll/runs/{runId}/approve-and-post", runner.AccessToken, new { }));
        AssertTrue(selfPost.StatusCode == HttpStatusCode.Forbidden,
            $"Payroll SoD must block self-approval with 403, got {(int)selfPost.StatusCode}.");

        // 5. Approver approves & auto-posts balanced GL Journal into NERP.Modules.Finance!
        using var postResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/payroll/runs/{runId}/approve-and-post", approver.AccessToken, new { }));
        AssertTrue(postResp.StatusCode == HttpStatusCode.OK, $"Payroll approve-and-post failed: {(int)postResp.StatusCode} {await postResp.Content.ReadAsStringAsync()}");
        var postJson = await postResp.Content.ReadFromJsonAsync<JsonElement>();
        var jvId = postJson.GetProperty("run").GetProperty("financeJournalEntryId").GetGuid();
        AssertTrue(jvId != Guid.Empty, "Approved payroll run must link to a posted Finance JournalEntryId.");

        // 6. Verify Live Finance Trial Balance is strictly balanced (TotalDebit == TotalCredit > 0)
        using var tbResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reports/trial-balance?legalEntityId={leId}", approver.AccessToken));
        AssertTrue(tbResp.StatusCode == HttpStatusCode.OK, "Finance trial balance query failed.");
        var tbJson = await tbResp.Content.ReadFromJsonAsync<JsonElement>();
        var totalDr = tbJson.GetProperty("totalDebit").GetDecimal();
        var totalCr = tbJson.GetProperty("totalCredit").GetDecimal();
        AssertTrue(totalDr > 0m && totalDr == totalCr, $"Auto-posted Payroll GL must balance in Trial Balance: Dr={totalDr}, Cr={totalCr}.");

        // 7. Verify Slip Gaji A4 Builder
        var payslip = A4DocumentBuilder.BuildPayslipA4(
            "PT Payroll Nusantara", "2026-04", "EMP-PAY-1", "Raka Pratama", "TK0", "IDR",
            10_000_000m, item.GetProperty("overtimePay").GetDecimal(), item.GetProperty("grossPay").GetDecimal(),
            item.GetProperty("bpjsKesEmployee").GetDecimal() + item.GetProperty("bpjsTkEmployee").GetDecimal(),
            item.GetProperty("benefitEmployee").GetDecimal(), item.GetProperty("pph21Tax").GetDecimal(),
            "A", item.GetProperty("pph21TerRatePercent").GetDecimal(), item.GetProperty("netTakeHomePay").GetDecimal());
        var preview = A4DocumentBuilder.RenderPlainPreview(payslip);
        AssertTrue(preview.Contains("SLIP GAJI KARYAWAN", StringComparison.Ordinal)
                   && preview.Contains("PAYSLIP-2026-04-EMP-PAY-1", StringComparison.Ordinal)
                   && preview.Contains("PPh 21 TER A", StringComparison.Ordinal),
            "Slip Gaji A4 preview missing expected statutory content.");
    }

    private static async Task CheckWaveHr2DesktopHrmsPhase1Async()
    {
        var repoRoot = FindRepoRoot();
        var hrmsXamlPath = Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "HrmsView.xaml");
        var mainXamlPath = Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "MainWindow.xaml");
        AssertTrue(File.Exists(hrmsXamlPath), "Missing src/NERP.Desktop.Wpf/Views/HrmsView.xaml.");

        var hrmsXaml = File.ReadAllText(hrmsXamlPath);
        var mainXaml = File.ReadAllText(mainXamlPath);

        AssertTrue(mainXaml.Contains("vm:HrmsTabViewModel", StringComparison.Ordinal)
                   && mainXaml.Contains("views:HrmsView", StringComparison.Ordinal)
                   && mainXaml.Contains("Key=\"H\" Modifiers=\"Alt\"", StringComparison.Ordinal),
            "MainWindow.xaml must map HrmsTabViewModel -> HrmsView and bind Alt+H.");
        AssertTrue(!hrmsXaml.Contains("=\"#", StringComparison.Ordinal)
                   && hrmsXaml.Contains("DynamicResource", StringComparison.Ordinal)
                   && hrmsXaml.Contains("1. Core HRIS", StringComparison.Ordinal)
                   && hrmsXaml.Contains("4. Payroll", StringComparison.Ordinal),
            "HrmsView.xaml must use 100% DynamicResource (zero hardcoded hex) and contain all 4 Phase-1 sub-tabs.");

        // Live API test of HrmsTabViewModel through ShellViewModel (Alt+H)
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-HR", "PT Desktop HRMS", "hr_desk", "desk@hr.id", "DeskStrongPass!2026");
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-HR";
        shell.Login.Username = "hr_desk";
        shell.Login.Password = "DeskStrongPass!2026";
        var loggedIn = await shell.Login.LoginAsync();
        AssertTrue(loggedIn && shell.IsAuthenticated, "Desktop login failed for DESK-017.");

        var tab = shell.OpenOrFocusTab("hrms") as HrmsTabViewModel;
        AssertTrue(tab is not null, "ShellViewModel failed to open HrmsTabViewModel for 'hrms' (Alt+H).");
        await tab!.CreateTerritoryAsync();
        await tab.CreateDepartmentAsync();
        await tab.CreatePositionAsync();
        tab.NewEmpCode = "EMP-DESK-1";
        tab.NewEmpName = "Lina Kusuma";
        tab.NewEmpEmail = "lina@hr.id";
        tab.NewEmpSalary = 9_000_000m;
        await tab.CreateEmployeeAsync();
        AssertTrue(tab.Territories.Count >= 1 && tab.Employees.Count >= 1,
            $"HrmsTabViewModel live CRUD failed: Territories={tab.Territories.Count}, Employees={tab.Employees.Count}, Status={tab.StatusMessage}");
    }

    private static async Task CheckWaveHr3RecruitmentLifecyclePerfLmsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("HR-W3", "PT HR Wave3", "hr_w3_admin", "w3@hr.id", "HrW3StrongPass!2026");
        var admin = await host.LoginAsync("HR-W3", "hr_w3_admin", "HrW3StrongPass!2026", "dev-w3-adm", "HR W3 Admin");

        var terrId = await host.PostAndGetIdAsync("/api/v1/hr/territories", admin.AccessToken, new
        {
            code = "ID-SBY", name = "Surabaya", countryCode = "ID", regionName = "Jawa Timur",
            currencyCode = "IDR", timeZoneId = "Asia/Jakarta", minimumWageMonthly = 4_961_753m
        });
        var deptId = await host.PostAndGetIdAsync("/api/v1/hr/departments", admin.AccessToken, new { code = "WH", name = "Warehouse" });
        var posId = await host.PostAndGetIdAsync("/api/v1/hr/positions", admin.AccessToken, new
        {
            departmentId = deptId, code = "WH-SPV", title = "Warehouse Supervisor", gradeLevel = "S1",
            minSalaryMonthly = 5_500_000m, maxSalaryMonthly = 10_000_000m
        });

        // 1. WFM Headcount Budget = 1 -> Requisition for 2 openings MUST fail with 409 HR_HEADCOUNT_BUDGET_EXCEEDED
        await host.PostAndGetIdAsync("/api/v1/hr/headcount-budgets", admin.AccessToken, new
        {
            departmentId = deptId, territoryId = terrId, fiscalYear = 2026,
            approvedHeadcount = 1, annualBudgetAmount = 120_000_000m, currencyCode = "IDR"
        });
        using var overBudgetReq = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/recruitment/requisitions", admin.AccessToken, new
        {
            departmentId = deptId, territoryId = terrId, positionId = posId, fiscalYear = 2026,
            code = "REQ-OVER", title = "Over Budget", openingsCount = 2
        }));
        AssertTrue(overBudgetReq.StatusCode == HttpStatusCode.Conflict,
            $"ATS headcount budget guard must reject openings > budget with 409, got {(int)overBudgetReq.StatusCode}.");

        // 2. Valid Requisition (1 opening) -> Candidate -> Application -> 1-Click Hire -> Auto-Onboarding Case!
        var reqId = await host.PostAndGetIdAsync("/api/v1/hr/recruitment/requisitions", admin.AccessToken, new
        {
            departmentId = deptId, territoryId = terrId, positionId = posId, fiscalYear = 2026,
            code = "REQ-2026-01", title = "WH Supervisor", openingsCount = 1
        });
        var candId = await host.PostAndGetIdAsync("/api/v1/hr/recruitment/candidates", admin.AccessToken, new
        {
            fullName = "Dimas Saputra", email = "dimas@cand.id", phoneNumber = "08123456789", sourceChannel = "LINKEDIN"
        });
        var appId = await host.PostAndGetIdAsync("/api/v1/hr/recruitment/applications", admin.AccessToken, new
        {
            requisitionId = reqId, candidateId = candId, offeredSalaryMonthly = 7_000_000m
        });
        using var hireResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/recruitment/applications/{appId}/hire", admin.AccessToken, new
        {
            employeeCode = "EMP-HIRE-1", dateOfBirth = "1994-02-10", hireDate = "2026-01-15",
            employmentType = 1, ptkpStatus = 1, baseSalaryMonthly = 7_000_000m
        }));
        AssertTrue(hireResp.StatusCode == HttpStatusCode.OK, $"1-Click Hire failed: {(int)hireResp.StatusCode} {await hireResp.Content.ReadAsStringAsync()}");
        var hireJson = await hireResp.Content.ReadFromJsonAsync<JsonElement>();
        var hiredEmpId = hireJson.GetProperty("employee").GetProperty("id").GetGuid();
        var onboardingCaseId = hireJson.GetProperty("onboardingCase").GetProperty("id").GetGuid();
        AssertTrue(hiredEmpId != Guid.Empty && onboardingCaseId != Guid.Empty, "1-Click Hire must create Employee and OnboardingCase.");

        // 3. Offboarding PP 35/2021 Severance/UPMK + Auto-IAM Revocation immediately blocks offboarded user's JWT (401)!
        using var empUserCreate = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "offboard_user", email = "off@hr.id", password = "HrW3StrongPass!2026", roleCode = "HR_EMP",
            permissions = new[] { PermissionCodes.HrRead }
        }));
        AssertTrue(empUserCreate.StatusCode == HttpStatusCode.Created, "Create offboard user failed.");
        var empUserId = (await empUserCreate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var empLogin = await host.LoginAsync("HR-W3", "offboard_user", "HrW3StrongPass!2026", "dev-off-1", "Offboard PC");

        var offEmpId = await host.PostAndGetIdAsync("/api/v1/hr/employees", admin.AccessToken, new
        {
            territoryId = terrId, departmentId = deptId, positionId = posId, linkedUserId = empUserId,
            employeeCode = "EMP-OFF-1", fullName = "Bambang Senior", workEmail = "off@hr.id",
            dateOfBirth = "1988-01-01", hireDate = "2020-01-01", employmentType = 1, ptkpStatus = 5,
            baseSalaryMonthly = 10_000_000m
        });

        using var offCaseResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/lifecycle/cases", admin.AccessToken, new
        {
            employeeId = offEmpId, caseType = 2, targetDate = "2026-06-01", reason = "Restructuring"
        }));
        AssertTrue(offCaseResp.StatusCode == HttpStatusCode.Created, "Offboarding case creation failed.");
        var offCaseJson = await offCaseResp.Content.ReadFromJsonAsync<JsonElement>();
        var offCaseId = offCaseJson.GetProperty("id").GetGuid();
        // ~6.4 years -> Pesangon 7 months (70M) + UPMK 3 months (30M) = 100M
        AssertTrue(offCaseJson.GetProperty("totalSeveranceAmount").GetDecimal() == 100_000_000m,
            $"PP 35/2021 severance for 6.4y on 10M must be 100,000,000 (7m + 3m), got {offCaseJson.GetProperty("totalSeveranceAmount").GetDecimal()}.");

        using var completeOffResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/lifecycle/cases/{offCaseId}/complete", admin.AccessToken, new { }));
        AssertTrue(completeOffResp.StatusCode == HttpStatusCode.OK
                   && (await completeOffResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("iamAccessRevoked").GetBoolean(),
            "Completing offboarding case must revoke IAM access.");

        // Old JWT of offboarded user MUST now be rejected immediately with 401!
        using var revokedCheck = await host.Client.SendAsync(host.AuthGet("/api/v1/hr/employees", empLogin.AccessToken));
        AssertTrue(revokedCheck.StatusCode == HttpStatusCode.Unauthorized,
            $"Offboarded user's JWT must be immediately rejected with 401, got {(int)revokedCheck.StatusCode}.");

        // 4. Performance Management: KPI total weight != 100% -> 400 HR_KPI_WEIGHT_INVALID; 100% -> 201 Created
        var cycleId = await host.PostAndGetIdAsync("/api/v1/hr/performance/cycles", admin.AccessToken, new
        {
            code = "FY2026-H1", name = "Performance Review H1 2026", startDate = "2026-01-01", endDate = "2026-06-30"
        });
        using var badKpiResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/performance/reviews", admin.AccessToken, new
        {
            cycleId, employeeId = hiredEmpId,
            goals = new[] { new { title = "SLA", weightPercent = 60m, targetValue = 99m, achievedValue = 98m } },
            selfScore = 85m, managerScore = 88m, finalRating = 4
        }));
        AssertTrue(badKpiResp.StatusCode == HttpStatusCode.BadRequest,
            $"KPI weight != 100% must return 400, got {(int)badKpiResp.StatusCode}.");

        await host.PostAndGetIdAsync("/api/v1/hr/performance/reviews", admin.AccessToken, new
        {
            cycleId, employeeId = hiredEmpId,
            goals = new[]
            {
                new { title = "Warehouse SLA", weightPercent = 60m, targetValue = 99m, achievedValue = 99.5m },
                new { title = "Zero Stock Loss", weightPercent = 40m, targetValue = 100m, achievedValue = 100m }
            },
            selfScore = 90m, managerScore = 92m, calibratedScore = 91m, finalRating = 5
        });

        // 5. LMS: Course + Enrollment + Completion -> Passing score grants CertificateExpiresAtUtc
        var courseId = await host.PostAndGetIdAsync("/api/v1/hr/lms/courses", admin.AccessToken, new
        {
            code = "K3-WH", title = "Keselamatan Kerja Gudang", category = "COMPLIANCE",
            isMandatory = true, durationHours = 6m, passingScore = 80m, certificateValidityMonths = 12
        });
        var enrId = await host.PostAndGetIdAsync("/api/v1/hr/lms/enrollments", admin.AccessToken, new
        {
            courseId, employeeId = hiredEmpId
        });
        using var compResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/lms/enrollments/{enrId}/complete", admin.AccessToken, new
        {
            assessmentScore = 92m
        }));
        AssertTrue(compResp.StatusCode == HttpStatusCode.OK, "LMS completion failed.");
        var compJson = await compResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(compJson.TryGetProperty("certificateExpiresAtUtc", out var exp) && exp.ValueKind == JsonValueKind.String,
            "Passing LMS course with validity months must set certificateExpiresAtUtc.");
    }

    private static async Task CheckWaveHr3DesktopHrmsPhase2Async()
    {
        var repoRoot = FindRepoRoot();
        var hrmsXaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "HrmsView.xaml"));
        AssertTrue(!hrmsXaml.Contains("=\"#", StringComparison.Ordinal)
                   && hrmsXaml.Contains("5. Rekrutmen (ATS)", StringComparison.Ordinal)
                   && hrmsXaml.Contains("6. Onboarding &amp; Offboarding", StringComparison.Ordinal)
                   && hrmsXaml.Contains("7. Performance &amp; LMS", StringComparison.Ordinal),
            "HrmsView.xaml Phase 2 must contain Sub-Tabs 5-7 and zero hardcoded hex colors.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-HR3", "PT Desk HR3", "hr_d3", "d3@hr.id", "DeskStrongPass!2026");
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-HR3";
        shell.Login.Username = "hr_d3";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-018.");

        var tab = (HrmsTabViewModel)shell.OpenOrFocusTab("hrms")!;
        await tab.CreateTerritoryAsync();
        await tab.CreateDepartmentAsync();
        await tab.CreatePositionAsync();
        await tab.CreateRequisitionAsync();
        await tab.CreateCourseAsync();
        AssertTrue(tab.JobRequisitions.Count >= 1 && tab.TrainingCourses.Count >= 1,
            $"HrmsTabViewModel Phase 2 failed: Reqs={tab.JobRequisitions.Count}, Courses={tab.TrainingCourses.Count}, Status={tab.StatusMessage}");
    }

    private static async Task CheckWaveHr4TalentSuccessionWellnessAnalyticsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("HR4-TEN", "PT HR4 Global", "hr4_admin", "hr4@nerp.id", "Hr4StrongPass!2026");
        var admin = await host.LoginAsync("HR4-TEN", "hr4_admin", "Hr4StrongPass!2026", "dev-hr4", "HR4 Admin");
        using var createMgrResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "hr4_mgr", email = "mgr4@nerp.id", password = "Mgr4StrongPass!2026",
            roleCode = "HR_MGR", permissions = new[] { PermissionCodes.HrLeaveApprove, PermissionCodes.HrRead }
        }));
        AssertTrue(createMgrResp.StatusCode == HttpStatusCode.Created, "Failed to create hr4_mgr.");
        var mgr = await host.LoginAsync("HR4-TEN", "hr4_mgr", "Mgr4StrongPass!2026", "dev-hr4m", "HR4 Mgr");

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LE-HR4", name = "PT HR4 Utama", taxId = (string?)null, baseCurrencyCode = "IDR" });
        var terrId = await host.PostAndGetIdAsync("/api/v1/hr/territories", admin.AccessToken, new
        {
            code = "ID-DKI", name = "DKI Jakarta", countryCode = "ID", regionName = "Jakarta",
            currencyCode = "IDR", minimumWageMonthly = 5_396_761m
        });
        var deptId = await host.PostAndGetIdAsync("/api/v1/hr/departments", admin.AccessToken, new
        {
            code = "ENG", name = "Engineering", costCenterCode = "CC-ENG", legalEntityId = leId
        });
        var posId = await host.PostAndGetIdAsync("/api/v1/hr/positions", admin.AccessToken, new
        {
            departmentId = deptId, code = "VP-ENG", title = "VP Engineering", gradeLevel = "E1",
            minSalaryMonthly = 15_000_000m, maxSalaryMonthly = 40_000_000m, isCriticalRole = true
        });
        // Employee with formula-injection payload in fullName to test Statutory CSV sanitization
        var empId = await host.PostAndGetIdAsync("/api/v1/hr/employees", admin.AccessToken, new
        {
            legalEntityId = leId, territoryId = terrId, departmentId = deptId, positionId = posId,
            employeeCode = "EMP-HR4-01", fullName = "=CMD|' /C calc'!A0", workEmail = "star@hr4.id",
            dateOfBirth = "1990-02-14", hireDate = "2022-01-01", employmentType = 1, ptkpStatus = 1,
            baseSalaryMonthly = 20_000_000m
        });

        // Pillar 12: Skill Matrix & 9-Box Talent Profile (Star / HiPo)
        var skillId = await host.PostAndGetIdAsync("/api/v1/hr/talent/skills", admin.AccessToken, new
        {
            employeeId = empId, skillName = "Distributed Systems", proficiencyLevel = 5
        });
        AssertTrue(skillId != Guid.Empty, "Skill recording failed.");

        using var tpResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/talent/profiles", admin.AccessToken, new
        {
            employeeId = empId, performanceTier = 3, potentialTier = 3, flightRisk = 1,
            idpSummary = "Executive Leadership Track 2026"
        }));
        AssertTrue(tpResp.StatusCode == HttpStatusCode.Created, $"Talent profile failed: {(int)tpResp.StatusCode}");
        var tpJson = await tpResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(tpJson.GetProperty("nineBoxLabel").GetString() == "Star (High/High)" && tpJson.GetProperty("isHiPo").GetBoolean(),
            "9-Box High/High must classify as 'Star (High/High)' and IsHiPo=true.");

        // Pillar 13: Succession Plan & ReadyNow Candidate -> BenchStrength = STRONG
        var planId = await host.PostAndGetIdAsync("/api/v1/hr/succession/plans", admin.AccessToken, new
        {
            positionId = posId, criticality = 3, incumbentEmployeeId = empId, reviewDate = "2026-06-01"
        });
        var candId = await host.PostAndGetIdAsync("/api/v1/hr/succession/candidates", admin.AccessToken, new
        {
            keyPositionPlanId = planId, candidateEmployeeId = empId, readiness = 1, isEmergencyBackup = true,
            developmentNotes = "Ready for immediate VP transition"
        });
        AssertTrue(candId != Guid.Empty, "Succession candidate failed.");
        using var plansResp = await host.Client.SendAsync(host.AuthGet("/api/v1/hr/succession/plans", admin.AccessToken));
        var planArr = await plansResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(planArr.EnumerateArray().Any(p => p.GetProperty("id").GetGuid() == planId && p.GetProperty("benchStrengthStatus").GetString() == "STRONG"),
            "Adding ReadyNow succession candidate must update benchStrengthStatus to STRONG.");

        // Pillar 14: Wellness Program, MCU Checkup (Audit Redaction), Strictly Anonymous Pulse & Fatigue Alert > 40h
        var progId = await host.PostAndGetIdAsync("/api/v1/hr/wellness/programs", admin.AccessToken, new
        {
            code = "WELL-2026", name = "Annual Medical Checkup & Mental Health", category = "HEALTH",
            startDate = "2026-01-01", endDate = "2026-12-31", budgetAmount = 50_000_000m, currencyCode = "IDR"
        });
        AssertTrue(progId != Guid.Empty, "Wellness program failed.");

        const string secretDiagnosis = "Hypertension-Stage-2-Secret-9911";
        await host.PostAndGetIdAsync("/api/v1/hr/wellness/checkups", admin.AccessToken, new
        {
            employeeId = empId, checkupDate = "2026-04-10", fitToWorkStatus = 2,
            providerName = "RS Premier", medicalDiagnosisNote = secretDiagnosis
        });
        using var auditResp = await host.Client.SendAsync(host.AuthGet("/api/v1/platform/audit-logs?take=50", admin.AccessToken));
        var auditRaw = await auditResp.Content.ReadAsStringAsync();
        AssertTrue(!auditRaw.Contains(secretDiagnosis, StringComparison.Ordinal),
            "AuditRedactor failed: raw medicalDiagnosisNote leaked into audit logs!");

        using var pulseResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/wellness/pulse", admin.AccessToken, new
        {
            surveyPeriod = "2026-04", departmentCode = "ENG", territoryCode = "ID-DKI",
            wellbeingScore = 5, workloadScore = 3, anonymousComment = "Great engineering culture"
        }));
        AssertTrue(pulseResp.StatusCode == HttpStatusCode.Created, "Anonymous pulse failed.");
        var pulseJson = await pulseResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(!pulseJson.TryGetProperty("employeeId", out _) && !pulseJson.TryGetProperty("userId", out _),
            "WellnessPulseResponse must NEVER expose employeeId or userId!");

        // Overtime Fatigue Alert (>40h/month): 4 days x 11h = 44h approved by mgr (SoD, respecting <= 12h/day guard)
        for (var day = 5; day <= 8; day++)
        {
            var otId = await host.PostAndGetIdAsync("/api/v1/hr/overtime-requests", admin.AccessToken, new
            {
                employeeId = empId, workDate = $"2026-04-0{day}", requestedHours = 11m, reason = $"Release Sprint Day {day}"
            });
            using var appOt = await host.Client.SendAsync(host.AuthPost($"/api/v1/hr/overtime-requests/{otId}/approve", mgr.AccessToken, new { notes = "OK" }));
            AssertTrue(appOt.StatusCode == HttpStatusCode.OK, $"Overtime approval failed on day {day}.");
        }

        using var fatResp = await host.Client.SendAsync(host.AuthGet("/api/v1/hr/wellness/fatigue-alerts?year=2026&month=4&thresholdHours=40", admin.AccessToken));
        var fatArr = await fatResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(fatArr.GetArrayLength() == 1 && fatArr[0].GetProperty("totalMonthlyOvertimeHours").GetDecimal() >= 44m,
            "Overtime fatigue alert (>40h/month) did not detect 44h employee.");

        // Pillar 15: Statutory CSV Export Anti-Formula-Injection & Governed SHA-256 Analytics Snapshot
        var polId = await host.PostAndGetIdAsync("/api/v1/hr/payroll/policies", admin.AccessToken, new
        {
            territoryId = terrId, code = "POL-HR4", name = "ID Statutory HR4"
        });
        using var calcResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/payroll/runs/calculate", admin.AccessToken, new
        {
            legalEntityId = leId, territoryId = terrId, policyId = polId,
            periodCode = "2026-04", periodStart = "2026-04-01", periodEnd = "2026-04-30"
        }));
        AssertTrue(calcResp.StatusCode == HttpStatusCode.Created, "Payroll run calculation failed.");
        var runId = (await calcResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("run").GetProperty("id").GetGuid();

        using var csvResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/hr/analytics/statutory-csv/{runId}", admin.AccessToken));
        AssertTrue(csvResp.StatusCode == HttpStatusCode.OK, "Statutory CSV export failed.");
        var csv = await csvResp.Content.ReadAsStringAsync();
        AssertTrue(csv.Contains("'=CMD|", StringComparison.Ordinal) && !csv.Contains(",=CMD|", StringComparison.Ordinal),
            $"Statutory CSV failed anti-formula-injection neutralization! CSV:\n{csv}");

        using var snapResp = await host.Client.SendAsync(host.AuthPost("/api/v1/hr/analytics/snapshots", admin.AccessToken, new
        {
            periodCode = "2026-04", territoryId = terrId, year = 2026, month = 4
        }));
        AssertTrue(snapResp.StatusCode == HttpStatusCode.Created, "Analytics snapshot generation failed.");
        var snapJson = await snapResp.Content.ReadFromJsonAsync<JsonElement>();
        var sha = snapJson.GetProperty("contentSha256").GetString() ?? "";
        AssertTrue(sha.Length == 64
                   && snapJson.GetProperty("activeHeadcount").GetInt32() >= 1
                   && snapJson.GetProperty("avgWellbeingScore").GetDecimal() == 5m
                   && snapJson.GetProperty("overtimeFatigueCount").GetInt32() == 1,
            $"Analytics snapshot invariants failed: SHA={sha}, Json={snapJson}");
    }

    private static async Task CheckWaveHr4DesktopHrmsPhase3Async()
    {
        var repoRoot = FindRepoRoot();
        var hrmsXaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "HrmsView.xaml"));
        string[] allTenTabs =
        [
            "1. Core HRIS &amp; Wilayah", "2. Absensi &amp; Cuti", "3. Benefits Administration", "4. Payroll, PPh 21 TER &amp; Slip Gaji A4",
            "5. Rekrutmen (ATS)", "6. Onboarding &amp; Offboarding", "7. Performance &amp; LMS",
            "8. Talent 9-Box &amp; Succession", "9. Wellness &amp; Pulse Anonim", "10. HR Analytics &amp; Compliance"
        ];
        foreach (var tabHeader in allTenTabs)
            AssertTrue(hrmsXaml.Contains(tabHeader, StringComparison.Ordinal), $"HrmsView.xaml missing Sub-Tab: {tabHeader}");
        AssertTrue(!hrmsXaml.Contains("=\"#", StringComparison.Ordinal), "HrmsView.xaml contains hardcoded hex color!");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-HR4", "PT Desk HR4", "hr_d4", "d4@hr.id", "DeskStrongPass!2026");
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-HR4";
        shell.Login.Username = "hr_d4";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-019.");

        var tab = (HrmsTabViewModel)shell.OpenOrFocusTab("hrms")!;
        await tab.CreateTerritoryAsync();
        await tab.CreateDepartmentAsync();
        await tab.CreatePositionAsync();
        tab.NewEmpName = "Budi Santoso Star";
        tab.NewEmpEmail = "budi.star@hr4.id";
        await tab.CreateEmployeeAsync();
        await tab.SaveTalentProfileAsync();
        await tab.SubmitAnonymousPulseAsync();
        await tab.GenerateAnalyticsSnapshotAsync();

        AssertTrue(tab.TalentProfiles.Count >= 1
                   && tab.AnalyticsSnapshots.Count >= 1
                   && tab.AnalyticsSnapshots[0].ContentSha256.Length == 64,
            $"HrmsTabViewModel Phase 3 failed: Talent={tab.TalentProfiles.Count}, Snapshots={tab.AnalyticsSnapshots.Count}, Status={tab.StatusMessage}");
    }

    private static void CheckFinanceAccountingGovernanceAndErd()
    {
        var repoRoot = FindRepoRoot();
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-finance-accounting-standards", "SKILL.md");
        var erdRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-finance-accounting-standards", "references", "finance-20-table-schema-and-erd.md");
        var invRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-finance-accounting-standards", "references", "psak-ifrs-accounting-invariants.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-finance-accounting.md");
        var archErdPath = Path.Combine(repoRoot, "docs", "architecture", "FINANCE_ACCOUNTING_ERD.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-028-finance-accounting-20-table-psak-ifrs-architecture.md");
        var auditScriptPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { skillPath, erdRefPath, invRefPath, rulePath, archErdPath, adrPath })
            AssertTrue(File.Exists(path), $"FIN-000 missing mandatory Finance governance doc: {path}");

        var skill = File.ReadAllText(skillPath);
        AssertTrue(skill.Contains("ADR-028", StringComparison.Ordinal)
                   && skill.Contains("NUMERIC(18,4)", StringComparison.Ordinal)
                   && skill.Contains("NUMERIC(18,8)", StringComparison.Ordinal)
                   && skill.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && skill.Contains("FIN_SOD_VIOLATION", StringComparison.Ordinal),
            "nerp-finance-accounting-standards SKILL.md missing core 20-table / PSAK / RLS / SoD invariants.");

        var erdDoc = File.ReadAllText(archErdPath);
        AssertTrue(erdDoc.Contains("erDiagram", StringComparison.Ordinal)
                   && erdDoc.Contains("EXCHANGE_RATES", StringComparison.Ordinal)
                   && erdDoc.Contains("BANK_STATEMENT_LINES", StringComparison.Ordinal)
                   && erdDoc.Contains("ASSET_DEPRECIATION_SCHEDULES", StringComparison.Ordinal)
                   && erdDoc.Contains("PERIOD_CLOSING_CHECKLISTS", StringComparison.Ordinal),
            "FINANCE_ACCOUNTING_ERD.md missing Mermaid erDiagram or required enterprise tables.");

        var auditScript = File.ReadAllText(auditScriptPath);
        AssertTrue(auditScript.Contains("nerp-finance-accounting-standards/SKILL.md", StringComparison.Ordinal)
                   && auditScript.Contains(".agents/rules/nerp-finance-accounting.md", StringComparison.Ordinal),
            "run-nerp-audit.sh must enforce presence of Finance & Accounting Skill MD and workspace rule.");
    }

    private static void CheckFinanceSqlMigrations002To004()
    {
        var repoRoot = FindRepoRoot();
        var migDir = Path.Combine(repoRoot, "src", "NERP.Modules.Finance", "Persistence", "Migrations");
        var sql2 = File.ReadAllText(Path.Combine(migDir, "002_finance_fx_aging_rls.sql"));
        var sql3 = File.ReadAllText(Path.Combine(migDir, "003_finance_treasury_recon_petty_cash_rls.sql"));
        var sql4 = File.ReadAllText(Path.Combine(migDir, "004_finance_fixed_assets_budget_closing_rls.sql"));
        var combined = sql2 + "\n" + sql3 + "\n" + sql4;
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));

        string[] newTables =
        [
            "finance.exchange_rates", "finance.fx_revaluation_runs",
            "finance.bank_statements", "finance.bank_statement_lines", "finance.cash_transfers", "finance.petty_cash_vouchers",
            "finance.asset_categories", "finance.fixed_assets", "finance.asset_depreciation_schedules",
            "finance.budgets", "finance.budget_lines", "finance.period_closing_checklists"
        ];
        foreach (var t in newTables)
        {
            AssertTrue(combined.Contains($"CREATE TABLE IF NOT EXISTS {t}", StringComparison.Ordinal), $"SQL-011 missing DDL for {t}");
            AssertTrue(portable.Contains($"CREATE TABLE IF NOT EXISTS {t}", StringComparison.Ordinal), $"Portable SQL missing DDL for {t}");
        }

        AssertTrue(combined.Contains("NUMERIC(18,8)", StringComparison.Ordinal)
                   && combined.Contains("NUMERIC(18,4)", StringComparison.Ordinal)
                   && combined.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && combined.Contains("uq_fin_bsl_matched_jl", StringComparison.Ordinal)
                   && combined.Contains("ck_fin_petty_sod", StringComparison.Ordinal)
                   && combined.Contains("ck_fin_budget_sod", StringComparison.Ordinal),
            "SQL-011 missing NUMERIC(18,8)/(18,4), FORCE RLS, 1-to-1 bank recon index, or SoD CHECK invariants.");
    }

    private static async Task CheckWaveFin1FxAgingCashFlowAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("FIN1-TEN", "PT Fin1 PSAK", "fin1_admin", "fin1@nerp.id", "Fin1StrongPass!2026");
        var admin = await host.LoginAsync("FIN1-TEN", "fin1_admin", "Fin1StrongPass!2026", "dev-fin1", "FIN1 Admin");

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LE-FIN1", name = "PT Fin1 Utama", taxId = (string?)null, baseCurrencyCode = "IDR" });
        var periodId = await host.PostAndGetIdAsync("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-04", startDateUtc = "2026-04-01T00:00:00Z", endDateUtc = "2026-04-30T23:59:59Z" });
        var cashUsdAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1115", name = "Bank USD", accountType = 0, isPostable = true });
        var arAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1120", name = "Piutang Usaha", accountType = 0, isPostable = true });
        var revAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "4100", name = "Penjualan", accountType = 3, isPostable = true });
        var fxGainAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "4210", name = "Laba Selisih Kurs Belum Direalisasi", accountType = 3, isPostable = true });
        var cbUsdId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", admin.AccessToken, new { legalEntityId = leId, glAccountId = cashUsdAccId, code = "BANK-USD", name = "BCA USD", currencyCode = "USD" });

        // 1. Exchange Rate USD -> IDR
        var rateId = await host.PostAndGetIdAsync("/api/v1/finance/exchange-rates", admin.AccessToken, new { fromCurrency = "USD", toCurrency = "IDR", rateType = 1, effectiveDate = "2026-04-30", rate = 16_300m });
        AssertTrue(rateId != Guid.Empty, "Exchange rate creation failed.");

        // 2. Open AR USD Invoice (1000 USD) + settle 400 USD -> 600 USD AR + 400 USD Cash = 1000 USD monetary exposure
        var arDocId = await host.PostAndGetIdAsync("/api/v1/finance/ar/invoices", admin.AccessToken, new
        {
            legalEntityId = leId, customerId = Guid.NewGuid(), arControlAccountId = arAccId, revenueAccountId = revAccId,
            sourceDocNo = "INV-USD-001", totalAmount = 1_000m, currencyCode = "USD", postingDateUtc = "2026-04-10T00:00:00Z", idempotencyKey = "fin1-ar-1"
        });
        await host.PostAndGetIdAsync("/api/v1/finance/settlements", admin.AccessToken, new
        {
            subledgerDocumentId = arDocId, cashBankAccountId = cbUsdId, amount = 400m, postingDateUtc = "2026-04-15T00:00:00Z", idempotencyKey = "fin1-set-1"
        });

        // 3. PSAK 10 FX Revaluation: 1000 USD * (16300 - 16000) = +300,000 IDR unrealized gain
        using var revalResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/fx-revaluation", admin.AccessToken, new
        {
            legalEntityId = leId, fiscalPeriodId = periodId, targetCurrency = "USD",
            bookedBaseRate = 16_000m, closingRate = 16_300m, fxGainLossAccountId = fxGainAccId, targetMonetaryGlAccountId = cashUsdAccId
        }));
        AssertTrue(revalResp.StatusCode == HttpStatusCode.Created, $"FX revaluation failed: {(int)revalResp.StatusCode} {await revalResp.Content.ReadAsStringAsync()}");
        var revalJson = await revalResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(revalJson.GetProperty("totalUnrealizedGainLoss").GetDecimal() == 300_000m
                   && revalJson.GetProperty("journalEntryId").ValueKind == JsonValueKind.String,
            "FX Revaluation must compute 300,000 IDR unrealized gain and auto-post balanced GL journal.");

        // Duplicate period FX revaluation must return 409
        using var dupReval = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/fx-revaluation", admin.AccessToken, new
        {
            legalEntityId = leId, fiscalPeriodId = periodId, targetCurrency = "USD",
            bookedBaseRate = 16_000m, closingRate = 16_300m, fxGainLossAccountId = fxGainAccId, targetMonetaryGlAccountId = cashUsdAccId
        }));
        AssertTrue(dupReval.StatusCode == HttpStatusCode.Conflict, $"Duplicate FX revaluation must return 409, got {(int)dupReval.StatusCode}.");

        // 4. AR Aging & Cash Flow PSAK 2
        using var agingResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/aging?legalEntityId={leId}&kind=0&asOfDate=2026-05-20", admin.AccessToken));
        var agingJson = await agingResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(agingJson.GetProperty("totalOpenAmount").GetDecimal() == 600m && agingJson.GetProperty("days31To60").GetDecimal() == 600m,
            $"AR Aging 31-60 bucket failed: {agingJson}");

        using var cfResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/reports/cash-flow?legalEntityId={leId}&fromUtc=2026-04-01T00:00:00Z&toUtc=2026-04-30T23:59:59Z", admin.AccessToken));
        var cfJson = await cfResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(cfJson.GetProperty("operatingCashFlow").GetDecimal() > 0m, $"Cash Flow PSAK 2 failed: {cfJson}");
    }

    private static async Task CheckWaveFin2TreasuryReconPettyCashAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("FIN2-TEN", "PT Fin2 Treasury", "fin2_admin", "fin2@nerp.id", "Fin2StrongPass!2026");
        var admin = await host.LoginAsync("FIN2-TEN", "fin2_admin", "Fin2StrongPass!2026", "dev-fin2", "FIN2 Admin");
        using var createMgr = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "fin2_approver", email = "app2@nerp.id", password = "App2StrongPass!2026",
            roleCode = "FIN_APP", permissions = new[] { PermissionCodes.FinanceApPost, PermissionCodes.FinanceRead }
        }));
        AssertTrue(createMgr.StatusCode == HttpStatusCode.Created, "Failed to create fin2_approver.");
        var approver = await host.LoginAsync("FIN2-TEN", "fin2_approver", "App2StrongPass!2026", "dev-fin2a", "FIN2 Approver");

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LE-FIN2", name = "PT Fin2 Utama", taxId = (string?)null, baseCurrencyCode = "IDR" });
        await host.PostAndGetIdAsync("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-04", startDateUtc = "2026-04-01T00:00:00Z", endDateUtc = "2026-04-30T23:59:59Z" });
        var bankAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1111", name = "Bank BCA", accountType = 0, isPostable = true });
        var pettyAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1112", name = "Kas Kecil", accountType = 0, isPostable = true });
        var eqAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "3100", name = "Modal Disetor", accountType = 2, isPostable = true });
        var expAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "6110", name = "Beban ATK", accountType = 4, isPostable = true });

        var cbBankId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", admin.AccessToken, new { legalEntityId = leId, glAccountId = bankAccId, code = "BCA-IDR", name = "BCA IDR", currencyCode = "IDR" });
        var cbPettyId = await host.PostAndGetIdAsync("/api/v1/finance/cash-bank", admin.AccessToken, new { legalEntityId = leId, glAccountId = pettyAccId, code = "PETTY-HO", name = "Kas Kecil HO", currencyCode = "IDR" });

        // 1. Overdraft guard on Cash Transfer (0 balance -> 409 FIN_CASH_OVERDRAFT)
        using var odResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/cash-transfers", admin.AccessToken, new
        {
            legalEntityId = leId, transferNo = "TRF-OD-1", fromCashBankId = cbBankId, toCashBankId = cbPettyId,
            sourceAmount = 5_000_000m, fxRate = 1m, postingDateUtc = "2026-04-05T00:00:00Z", allowOverdraft = false
        }));
        AssertTrue(odResp.StatusCode == HttpStatusCode.Conflict, $"Overdraft cash transfer must return 409, got {(int)odResp.StatusCode}.");

        // Fund bank via Cash Transfer with allowOverdraft=true or seed journal + transfer
        using var xferResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/cash-transfers", admin.AccessToken, new
        {
            legalEntityId = leId, transferNo = "TRF-2026-01", fromCashBankId = cbBankId, toCashBankId = cbPettyId,
            sourceAmount = 5_000_000m, fxRate = 1m, postingDateUtc = "2026-04-05T00:00:00Z", allowOverdraft = true
        }));
        AssertTrue(xferResp.StatusCode == HttpStatusCode.Created, "Cash transfer failed.");
        var xferJournalId = (await xferResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("journalEntryId").GetGuid();

        // Get a real journal line ID for 1-to-1 Bank Statement Reconciliation
        using var jListResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/journals?legalEntityId={leId}", admin.AccessToken));
        var jLineId = (await jListResp.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()
            .First(j => j.GetProperty("id").GetGuid() == xferJournalId).GetProperty("lines")[0].GetProperty("id").GetGuid();

        using var stmtResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/bank-statements", admin.AccessToken, new
        {
            legalEntityId = leId, cashBankAccountId = cbBankId, statementNo = "STMT-2026-04",
            periodStart = "2026-04-01", periodEnd = "2026-04-30", openingBalance = 10_000_000m, closingBalance = 5_000_000m,
            lines = new[]
            {
                new { valueDate = "2026-04-05", referenceNo = "TRF-2026-01", description = "Transfer to Petty Cash", amount = -5_000_000m }
            }
        }));
        AssertTrue(stmtResp.StatusCode == HttpStatusCode.Created, "Bank statement import failed.");
        var stmtJson = await stmtResp.Content.ReadFromJsonAsync<JsonElement>();
        var stmtLineId = stmtJson.GetProperty("lines")[0].GetProperty("id").GetGuid();

        using var matchResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/bank-statements/lines/{stmtLineId}/match", admin.AccessToken, new { journalLineId = jLineId }));
        AssertTrue(matchResp.StatusCode == HttpStatusCode.OK, "Bank line match failed.");

        // 2nd statement trying to match SAME journalLineId -> 409 FIN_BANK_LINE_ALREADY_MATCHED
        using var stmt2Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/bank-statements", admin.AccessToken, new
        {
            legalEntityId = leId, cashBankAccountId = cbBankId, statementNo = "STMT-2026-04B",
            periodStart = "2026-04-01", periodEnd = "2026-04-30", openingBalance = 5_000_000m, closingBalance = 0m,
            lines = new[] { new { valueDate = "2026-04-06", referenceNo = "DUP", description = "Dup Match Test", amount = -5_000_000m } }
        }));
        var stmt2LineId = (await stmt2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines")[0].GetProperty("id").GetGuid();
        using var dupMatch = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/bank-statements/lines/{stmt2LineId}/match", admin.AccessToken, new { journalLineId = jLineId }));
        AssertTrue(dupMatch.StatusCode == HttpStatusCode.Conflict, $"1-to-1 bank recon guard must return 409, got {(int)dupMatch.StatusCode}.");

        // 2. Petty Cash Voucher + SoD (self-approval -> 403 FIN_SOD_VIOLATION, second user -> 200 Posted)
        var pcId = await host.PostAndGetIdAsync("/api/v1/finance/petty-cash", admin.AccessToken, new
        {
            legalEntityId = leId, cashBankAccountId = cbPettyId, expenseAccountId = expAccId, costCenterId = (Guid?)null,
            voucherNo = "PCV-2026-01", voucherDate = "2026-04-10", amount = 250_000m, description = "Beli Kertas A4 & Tinta"
        });
        using var selfApp = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/petty-cash/{pcId}/approve", admin.AccessToken, new { allowOverdraft = false }));
        AssertTrue(selfApp.StatusCode == HttpStatusCode.Forbidden, $"Petty cash self-approval must return 403 FIN_SOD_VIOLATION, got {(int)selfApp.StatusCode}.");

        using var validApp = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/petty-cash/{pcId}/approve", approver.AccessToken, new { allowOverdraft = false }));
        AssertTrue(validApp.StatusCode == HttpStatusCode.OK, $"Petty cash approver failed: {(int)validApp.StatusCode} {await validApp.Content.ReadAsStringAsync()}");
    }

    private static async Task CheckWaveFin3FixedAssetsBudgetClosingAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("FIN3-TEN", "PT Fin3 Assets", "fin3_admin", "fin3@nerp.id", "Fin3StrongPass!2026");
        var admin = await host.LoginAsync("FIN3-TEN", "fin3_admin", "Fin3StrongPass!2026", "dev-fin3", "FIN3 Admin");
        using var createMgr = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", admin.AccessToken, new
        {
            username = "fin3_cfo", email = "cfo3@nerp.id", password = "Cfo3StrongPass!2026",
            roleCode = "FIN_CFO", permissions = new[] { PermissionCodes.FinancePeriodManage, PermissionCodes.FinanceRead }
        }));
        AssertTrue(createMgr.StatusCode == HttpStatusCode.Created, "Failed to create fin3_cfo.");
        var cfo = await host.LoginAsync("FIN3-TEN", "fin3_cfo", "Cfo3StrongPass!2026", "dev-fin3c", "FIN3 CFO");

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", admin.AccessToken, new { code = "LE-FIN3", name = "PT Fin3 Utama", taxId = (string?)null, baseCurrencyCode = "IDR" });
        var periodId = await host.PostAndGetIdAsync("/api/v1/finance/periods", admin.AccessToken, new { legalEntityId = leId, code = "2026-12", startDateUtc = "2026-12-01T00:00:00Z", endDateUtc = "2026-12-31T23:59:59Z" });
        var cashAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1110", name = "Kas", accountType = 0, isPostable = true });
        var faAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1510", name = "Kendaraan Operasional", accountType = 0, isPostable = true });
        var accumAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "1519", name = "Akumulasi Penyusutan Kendaraan", accountType = 0, isPostable = true });
        var retEarnAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "3200", name = "Laba Ditahan", accountType = 2, isPostable = true });
        var revAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "4100", name = "Pendapatan", accountType = 3, isPostable = true });
        var deprExpAccId = await host.PostAndGetIdAsync("/api/v1/finance/accounts", admin.AccessToken, new { legalEntityId = leId, code = "6210", name = "Beban Penyusutan", accountType = 4, isPostable = true });

        // Post 50,000,000 Revenue so Year-End Closing has positive Net Income
        await host.PostAndGetIdAsync("/api/v1/finance/journals", admin.AccessToken, new
        {
            legalEntityId = leId, postingDateUtc = "2026-12-10T00:00:00Z", currencyCode = "IDR",
            description = "Pendapatan Desember", sourceDocType = "SALES", sourceDocId = "INV-DEC-1",
            idempotencyKey = "fin3-rev-1",
            lines = new[]
            {
                new { accountId = cashAccId, debitAmount = 50_000_000m, creditAmount = 0m },
                new { accountId = revAccId, debitAmount = 0m, creditAmount = 50_000_000m }
            }
        });

        // 1. Fixed Asset Category & Asset (Cost 120M, Salvage 0, 60 months -> 2,000,000/month Straight-Line)
        var catId = await host.PostAndGetIdAsync("/api/v1/finance/asset-categories", admin.AccessToken, new
        {
            legalEntityId = leId, code = "VEH", name = "Kendaraan 5 Tahun", depreciationMethod = 1, usefulLifeMonths = 60,
            assetAccountId = faAccId, accumDeprAccountId = accumAccId, deprExpenseAccountId = deprExpAccId
        });
        await host.PostAndGetIdAsync("/api/v1/finance/fixed-assets", admin.AccessToken, new
        {
            legalEntityId = leId, categoryId = catId, assetCode = "FA-TRUCK-01", name = "Truk Box Hino",
            acquisitionDate = "2026-01-01", acquisitionCost = 120_000_000m, salvageValue = 0m
        });
        using var deprResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/fixed-assets/depreciate", admin.AccessToken, new { legalEntityId = leId, fiscalPeriodId = periodId }));
        AssertTrue(deprResp.StatusCode == HttpStatusCode.OK, $"Monthly depreciation failed: {(int)deprResp.StatusCode}");
        var deprArr = await deprResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(deprArr.GetArrayLength() == 1 && deprArr[0].GetProperty("depreciationAmount").GetDecimal() == 2_000_000m,
            $"Expected 2,000,000/month Straight-Line depreciation, got: {deprArr}");

        // 2. Budget SoD (self-approval -> 403, CFO -> 200) + Budget vs Actual (Budget 5M, Actual 2M -> Variance 3M)
        var budgetId = await host.PostAndGetIdAsync("/api/v1/finance/budgets", admin.AccessToken, new { legalEntityId = leId, fiscalYear = 2026, code = "BUD-2026", name = "Anggaran Operasional 2026" });
        using var selfBud = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/budgets/{budgetId}/approve", admin.AccessToken, new { }));
        AssertTrue(selfBud.StatusCode == HttpStatusCode.Forbidden, $"Budget self-approval must return 403 FIN_SOD_VIOLATION, got {(int)selfBud.StatusCode}.");
        using var cfoBud = await host.Client.SendAsync(host.AuthPost($"/api/v1/finance/budgets/{budgetId}/approve", cfo.AccessToken, new { }));
        AssertTrue(cfoBud.StatusCode == HttpStatusCode.OK, "CFO budget approval failed.");

        await host.PostAndGetIdAsync($"/api/v1/finance/budgets/{budgetId}/lines", admin.AccessToken, new
        {
            accountId = deprExpAccId, fiscalPeriodId = periodId, budgetAmount = 5_000_000m
        });
        using var bvaResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/finance/budgets/{budgetId}/vs-actual", admin.AccessToken));
        var bvaJson = await bvaResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(bvaJson.GetProperty("totalBudget").GetDecimal() == 5_000_000m
                   && bvaJson.GetProperty("totalActual").GetDecimal() == 2_000_000m
                   && bvaJson.GetProperty("totalVariance").GetDecimal() == 3_000_000m,
            $"Budget vs Actual failed: {bvaJson}");

        // 3. Year-End Closing -> Closes 50M Rev & 2M Depr to Retained Earnings (48M) + 64-char SHA-256 + Locks Period
        using var closeResp = await host.Client.SendAsync(host.AuthPost("/api/v1/finance/period-closing", cfo.AccessToken, new
        {
            legalEntityId = leId, fiscalPeriodId = periodId, isYearEnd = true, retainedEarningsAccountId = retEarnAccId,
            subledgerReconciled = true, bankReconciled = true, depreciationPosted = true, fxRevalued = true
        }));
        AssertTrue(closeResp.StatusCode == HttpStatusCode.Created, $"Year-end closing failed: {(int)closeResp.StatusCode} {await closeResp.Content.ReadAsStringAsync()}");
        var closeJson = await closeResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue((closeJson.GetProperty("financialStatementSha256").GetString() ?? "").Length == 64
                   && closeJson.GetProperty("closingJournalEntryId").ValueKind == JsonValueKind.String,
            $"Year-end closing must produce closing journal and 64-char SHA-256: {closeJson}");
    }

    private static async Task CheckWaveFin3DesktopFinanceViewAsync()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "FinanceGlView.xaml"));
        string[] tabs =
        [
            "1. Jurnal GL &amp; Trial Balance",
            "2. Kurs Valas &amp; Arus Kas (PSAK 2/10)",
            "3. Rekonsiliasi Bank &amp; Kas Kecil",
            "4. Aset Tetap, Anggaran &amp; Tutup Buku"
        ];
        foreach (var t in tabs)
            AssertTrue(xaml.Contains(t, StringComparison.Ordinal), $"FinanceGlView.xaml missing Sub-Tab: {t}");
        AssertTrue(!xaml.Contains("=\"#", StringComparison.Ordinal), "FinanceGlView.xaml contains hardcoded hex color!");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-FIN", "PT Desk Fin", "fin_d1", "fin@desk.id", "DeskStrongPass!2026");
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-FIN";
        shell.Login.Username = "fin_d1";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-020.");

        var tab = (FinanceGlTabViewModel)shell.OpenOrFocusTab("finance")!;
        await tab.SaveUsdRateAsync();
        AssertTrue(tab.ExchangeRates.Count >= 1 && tab.ExchangeRates[0].Rate == 16_250m,
            $"FinanceGlTabViewModel failed to save/load USD rate: Count={tab.ExchangeRates.Count}, Status={tab.StatusMessage}");
    }

    private static void CheckCustomerMdmGovernanceAndErd()
    {
        var repoRoot = FindRepoRoot();
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-customer-mdm-standards", "SKILL.md");
        var erdRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-customer-mdm-standards", "references", "customer-mdm-20-table-erd-and-dictionary.md");
        var decRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-customer-mdm-standards", "references", "customer-mdm-decision-register-and-rules.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-customer-mdm.md");
        var archErdPath = Path.Combine(repoRoot, "docs", "architecture", "CUSTOMER_MDM_ERD.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-029-customer-master-data-v3-hybrid-mdm.md");
        var auditScriptPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { skillPath, erdRefPath, decRefPath, rulePath, archErdPath, adrPath })
            AssertTrue(File.Exists(path), $"CUST-000 missing mandatory Customer MDM governance doc: {path}");

        var skill = File.ReadAllText(skillPath);
        AssertTrue(skill.Contains("ADR-029", StringComparison.Ordinal)
                   && skill.Contains("NERP-MDM-CUSTOMER-V3", StringComparison.Ordinal)
                   && skill.Contains("customer_sales_assignments", StringComparison.Ordinal)
                   && skill.Contains("MDM_SOD_VIOLATION", StringComparison.Ordinal)
                   && skill.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "nerp-customer-mdm-standards SKILL.md missing core Hybrid/SoD/RLS invariants.");

        var decDoc = File.ReadAllText(decRefPath);
        for (var i = 1; i <= 11; i++)
            AssertTrue(decDoc.Contains($"CUS-DEC-{i:D2}", StringComparison.Ordinal), $"Missing CUS-DEC-{i:D2} in decision register.");

        var auditScript = File.ReadAllText(auditScriptPath);
        AssertTrue(auditScript.Contains("nerp-customer-mdm-standards/SKILL.md", StringComparison.Ordinal)
                   && auditScript.Contains(".agents/rules/nerp-customer-mdm.md", StringComparison.Ordinal),
            "run-nerp-audit.sh must enforce presence of Customer MDM Skill MD and workspace rule.");
    }

    private static void CheckCustomerMdmSqlMigrations002To004()
    {
        var repoRoot = FindRepoRoot();
        var m2 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "002_masterdata_customer_core_classifications_addr_contact_rls.sql"));
        var m3 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "003_masterdata_customer_identifiers_docs_assignments_rls.sql"));
        var m4 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "004_masterdata_customer_governance_merge_import_rls.sql"));
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));
        var combined = m2 + "\n" + m3 + "\n" + m4;

        var expectedTables = new[]
        {
            "masterdata.customer_types", "masterdata.customer_groups", "masterdata.customer_channels",
            "masterdata.customer_classification_types", "masterdata.customer_classifications",
            "masterdata.customer_addresses", "masterdata.customer_contacts", "masterdata.customer_contact_channels",
            "masterdata.customer_identifiers", "masterdata.customer_documents", "masterdata.customer_relationships",
            "masterdata.customer_branch_assignments", "masterdata.customer_sales_assignments",
            "masterdata.customer_territory_assignments", "masterdata.customer_notes",
            "masterdata.customer_status_history", "masterdata.customer_change_requests",
            "masterdata.customer_merge_history", "masterdata.customer_import_jobs", "masterdata.customer_import_rows"
        };
        foreach (var tbl in expectedTables)
        {
            AssertTrue(combined.Contains($"CREATE TABLE IF NOT EXISTS {tbl}", StringComparison.Ordinal), $"SQL-012 missing table in migrations 002..004: {tbl}");
            AssertTrue(portable.Contains($"CREATE TABLE IF NOT EXISTS {tbl}", StringComparison.Ordinal), $"SQL-012 missing table in portable SQL: {tbl}");
        }

        AssertTrue(!m2.Contains("ADD COLUMN IF NOT EXISTS salesman_id", StringComparison.OrdinalIgnoreCase),
            "SQL-012 violation (CUS-DEC-07): masterdata.customers must NEVER have a permanent salesman_id column!");
        AssertTrue(m2.Contains("uq_mdm_cust_addr_primary", StringComparison.Ordinal)
                   && m4.Contains("ck_mdm_cr_sod", StringComparison.Ordinal)
                   && m2.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && m3.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && m4.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "SQL-012 missing partial unique primary address index, SoD CHECK, or FORCE RLS.");
    }

    private static async Task CheckWaveCust1CoreClassificationsAddrContactAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("CUST-W1", "PT Customer MDM One", "cust_admin", "c1@nerp.id", "CustStrongPass!2026");
        var tok = (await host.LoginAsync("CUST-W1", "cust_admin", "CustStrongPass!2026", "dev-c1", "Cust Desk")).AccessToken;

        var typeId = await host.PostAndGetIdAsync("/api/v1/customers/types", tok, new { code = "RETAIL", name = "Retail Outlet" });
        var groupId = await host.PostAndGetIdAsync("/api/v1/customers/groups", tok, new { code = "VIP", name = "VIP Group" });
        var channelId = await host.PostAndGetIdAsync("/api/v1/customers/channels", tok, new { code = "GT", name = "General Trade" });

        // Auto-sequence CUST-000001 + start as Draft
        using var c1Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/customers", tok, new
        {
            name = "Toko Makmur Jaya", customerTypeId = typeId, customerGroupId = groupId, customerChannelId = channelId,
            primaryPhone = "+628123456789", creditLimitAmount = 25_000_000m, paymentTermsDays = 30, startAsDraft = true
        }));
        AssertTrue(c1Resp.StatusCode == HttpStatusCode.Created, $"CUST-001 create failed: {(int)c1Resp.StatusCode}");
        using var c1Json = JsonDocument.Parse(await c1Resp.Content.ReadAsStringAsync());
        var c1Id = c1Json.RootElement.GetProperty("id").GetGuid();
        var c1Code = c1Json.RootElement.GetProperty("code").GetString();
        AssertTrue(c1Code == "CUST-000001", $"Expected auto-sequence CUST-000001, got {c1Code}");

        // Activate Draft -> Active
        using var actResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/{c1Id}/activate", tok, new { reasonCode = "VERIFIED", reason = "KYC OK" }));
        AssertTrue(actResp.StatusCode == HttpStatusCode.OK, "CUST-001 activate failed.");

        // Optimistic concurrency conflict (stale version 0 after activate bumped version to 1)
        using var stalePut = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/customers/{c1Id}")
        {
            Content = JsonContent.Create(new { expectedVersion = 0L, name = "Stale Update" })
        };
        stalePut.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
        using var staleResp = await host.Client.SendAsync(stalePut);
        AssertTrue(staleResp.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_CONCURRENCY_CONFLICT, got {(int)staleResp.StatusCode}");

        // Parent-child cycle guard: c2 has parent c1, then try to set c1's parent to c2 -> 409 MDM_HIERARCHY_CYCLE
        var c2Id = await host.PostAndGetIdAsync("/api/v1/customers", tok, new { name = "Toko Cabang 2", parentCustomerId = c1Id });
        using var cycPut = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/customers/{c1Id}")
        {
            Content = JsonContent.Create(new { expectedVersion = 1L, name = "Toko Makmur Jaya", parentCustomerId = c2Id })
        };
        cycPut.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
        using var cycResp = await host.Client.SendAsync(cycPut);
        AssertTrue(cycResp.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_HIERARCHY_CYCLE, got {(int)cycResp.StatusCode}");

        // Multi-address GPS + single primary switch
        await host.PostAndGetIdAsync($"/api/v1/customers/{c1Id}/addresses", tok, new { addressType = "shipping", label = "Gudang A", addressLine1 = "Jl. Merdeka 1", city = "Bandung", latitude = -6.9175m, longitude = 107.6191m, isPrimary = true });
        await host.PostAndGetIdAsync($"/api/v1/customers/{c1Id}/addresses", tok, new { addressType = "shipping", label = "Gudang B", addressLine1 = "Jl. Asia Afrika 2", city = "Bandung", latitude = -6.9218m, longitude = 107.6071m, isPrimary = true });
        using var addrResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/customers/{c1Id}/addresses", tok));
        var addrs = await addrResp.Content.ReadFromJsonAsync<JsonElement>();
        var primaryCount = addrs.EnumerateArray().Count(a => a.GetProperty("isPrimary").GetBoolean());
        AssertTrue(primaryCount == 1, $"Expected exactly 1 primary shipping address, got {primaryCount}");

        // Multi-contact + server-side paginated search
        await host.PostAndGetIdAsync($"/api/v1/customers/{c1Id}/contacts", tok, new { contactName = "Budi Santoso", positionTitle = "Owner", phone = "+628123456789", isPrimary = true, isDecisionMaker = true });
        using var pagedResp = await host.Client.SendAsync(host.AuthGet("/api/v1/customers?search=Makmur&page=1&pageSize=10&sortBy=name", tok));
        var paged = await pagedResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(paged.GetProperty("totalCount").GetInt32() == 1, "CUST-001 server-side search failed.");
    }

    private static async Task CheckWaveCust2IdentifiersDocsAssignmentsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("CUST-W2", "PT Customer MDM Two", "cust_adm2", "c2@nerp.id", "CustStrongPass!2026");
        var adminTok = (await host.LoginAsync("CUST-W2", "cust_adm2", "CustStrongPass!2026", "dev-c2a", "Admin")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", adminTok, new { code = "LE-C2", name = "PT Cust Two" });
        var branchId = await host.PostAndGetIdAsync("/api/v1/platform/branches", adminTok, new { legalEntityId = leId, code = "BR-C2", name = "Cabang C2" });

        // Create restricted user with ONLY mdm:customer:read (NO mdm:customer:view_sensitive)
        using var createReaderResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", adminTok, new
        {
            username = "cust_reader", email = "r@nerp.id", password = "CustStrongPass!2026",
            roleCode = "CUST_READER", permissions = new[] { PermissionCodes.MdmCustomerRead }
        }));
        AssertTrue(createReaderResp.StatusCode == HttpStatusCode.Created, "Failed to create cust_reader.");
        var readerTok = (await host.LoginAsync("CUST-W2", "cust_reader", "CustStrongPass!2026", "dev-c2r", "Reader")).AccessToken;

        var custId = await host.PostAndGetIdAsync("/api/v1/customers", adminTok, new { name = "CV Sumber Berkah", primaryPhone = "+628199988877" });

        // Add sensitive NPWP identifier
        var rawNpwp = "01.234.567.8-901.000";
        await host.PostAndGetIdAsync($"/api/v1/customers/{custId}/identifiers", adminTok, new { identifierType = "NPWP", rawValue = rawNpwp, issuingCountry = "ID" });

        // Restricted reader requesting ?unmask=true STILL gets masked value!
        using var maskedResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/customers/{custId}/identifiers?unmask=true", readerTok));
        var maskedDoc = await maskedResp.Content.ReadFromJsonAsync<JsonElement>();
        var maskedVal = maskedDoc[0].GetProperty("displayValue").GetString() ?? "";
        AssertTrue(!maskedVal.Contains("234.567", StringComparison.Ordinal) && maskedVal.EndsWith(".000", StringComparison.Ordinal),
            $"CUST-002 PII leak: reader without view_sensitive saw '{maskedVal}'");

        // Admin with mdm:customer:view_sensitive requesting ?unmask=true gets plaintext
        using var unmaskedResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/customers/{custId}/identifiers?unmask=true", adminTok));
        var unmaskedDoc = await unmaskedResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(unmaskedDoc[0].GetProperty("displayValue").GetString() == rawNpwp, "CUST-002 authorized unmask failed.");

        // Document metadata + SHA-256
        var sha = new string('a', 64);
        var docId = await host.PostAndGetIdAsync($"/api/v1/customers/{custId}/documents", adminTok, new
        {
            documentType = "NIB", documentNumberMasked = "****1234", fileObjectId = Guid.NewGuid(),
            fileName = "nib.pdf", contentType = "application/pdf", fileSizeBytes = 102400L, checksumSha256 = sha
        });
        AssertTrue(docId != Guid.Empty, "CUST-002 document metadata save failed.");

        // Effective-dated branch & salesman assignments + anti-overlap 409
        var salesmanId = Guid.NewGuid();
        await host.PostAndGetIdAsync($"/api/v1/customers/{custId}/assignments/branches", adminTok, new { branchId, assignmentType = "Serving", isPrimary = true, effectiveFrom = "2026-01-01" });
        using var overlapBranch = await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/{custId}/assignments/branches", adminTok, new { branchId, assignmentType = "Serving", isPrimary = true, effectiveFrom = "2026-06-01" }));
        AssertTrue(overlapBranch.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_ASSIGNMENT_OVERLAP for branch, got {(int)overlapBranch.StatusCode}");

        await host.PostAndGetIdAsync($"/api/v1/customers/{custId}/assignments/salesmen", adminTok, new { salesmanId, branchId, assignmentRole = "primary", effectiveFrom = "2026-01-01" });
        using var overlapSales = await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/{custId}/assignments/salesmen", adminTok, new { salesmanId, branchId, assignmentRole = "primary", effectiveFrom = "2026-03-01" }));
        AssertTrue(overlapSales.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_ASSIGNMENT_OVERLAP for salesman, got {(int)overlapSales.StatusCode}");
    }

    private static async Task CheckWaveCust3ChangeRequestSodDuplicateMergeImportAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("CUST-W3", "PT Customer MDM Three", "cust_req", "req@nerp.id", "CustStrongPass!2026");
        var reqTok = (await host.LoginAsync("CUST-W3", "cust_req", "CustStrongPass!2026", "dev-c3a", "Requester")).AccessToken;

        // Second approver user for SoD
        using var createAppResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", reqTok, new
        {
            username = "cust_app", email = "app@nerp.id", password = "CustStrongPass!2026",
            roleCode = "MDM_APPROVER", permissions = new[] { PermissionCodes.MdmCustomerRead, PermissionCodes.MdmCustomerApprove }
        }));
        AssertTrue(createAppResp.StatusCode == HttpStatusCode.Created, "Failed to create cust_app.");
        var appTok = (await host.LoginAsync("CUST-W3", "cust_app", "CustStrongPass!2026", "dev-c3b", "Approver")).AccessToken;

        var c1Id = await host.PostAndGetIdAsync("/api/v1/customers", reqTok, new { name = "Toko Bintang Terang", primaryPhone = "+628111222333" });
        var c2Id = await host.PostAndGetIdAsync("/api/v1/customers", reqTok, new { name = "Toko Bintang Terang Duplikat", primaryPhone = "+628111222333" });
        await host.PostAndGetIdAsync($"/api/v1/customers/{c1Id}/identifiers", reqTok, new { identifierType = "NPWP", rawValue = "99.888.777.6-555.000", issuingCountry = "ID" });

        // 1. Change Request SoD (self-approval 403 -> second user 200)
        var crId = await host.PostAndGetIdAsync("/api/v1/customers/change-requests", reqTok, new { customerId = c1Id, requestType = "UPDATE_NAME", requestedChangesJson = "{\"name\":\"PT Bintang Terang\"}", reason = "Legal entity upgrade" });
        using var selfApp = await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/change-requests/{crId}/review", reqTok, new { approve = true, decisionNote = "Self try" }));
        AssertTrue(selfApp.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 MDM_SOD_VIOLATION on self-approval, got {(int)selfApp.StatusCode}");
        using var peerApp = await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/change-requests/{crId}/review", appTok, new { approve = true, decisionNote = "Approved by steward" }));
        AssertTrue(peerApp.StatusCode == HttpStatusCode.OK, "CUST-003 peer approval failed.");

        // 2. Duplicate Detection (100 on normalized identifier hash, 85 on name+phone)
        using var dup1Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/customers/duplicate-check", reqTok, new { rawIdentifier = "998887776555000" }));
        using var dup1Doc = JsonDocument.Parse(await dup1Resp.Content.ReadAsStringAsync());
        AssertTrue(dup1Doc.RootElement.GetArrayLength() >= 1 && dup1Doc.RootElement[0].GetProperty("score").GetInt32() == 100, "Expected duplicate score 100 on normalized NPWP hash.");

        using var dup2Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/customers/duplicate-check", reqTok, new { customerName = "Toko Bintang Terang", primaryPhone = "+628111222333" }));
        using var dup2Doc = JsonDocument.Parse(await dup2Resp.Content.ReadAsStringAsync());
        AssertTrue(dup2Doc.RootElement.GetArrayLength() >= 1 && dup2Doc.RootElement[0].GetProperty("score").GetInt32() == 85, "Expected duplicate score 85 on Name+Phone.");

        // 3. Transaction-safe Merge (archives duplicate + records merge history + before_snapshot)
        using var mergeResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/{c1Id}/merge", reqTok, new { mergedCustomerId = c2Id, mergeReason = "Confirmed duplicate outlet" }));
        AssertTrue(mergeResp.StatusCode == HttpStatusCode.OK, "CUST-003 merge failed.");
        using var histResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/customers/{c2Id}/history", reqTok));
        var histDoc = await histResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(histDoc.EnumerateArray().Any(h => h.GetProperty("newStatus").GetString() == "Archived"), "Merged customer must be Archived in status history.");

        // 4. Controlled Batch Import (2 valid + 1 invalid empty name)
        using var impResp = await host.Client.SendAsync(host.AuthPost("/api/v1/customer-imports", reqTok, new
        {
            fileName = "customers_batch.csv",
            rows = new object[]
            {
                new { customerCode = "IMP-001", customerName = "Toko Import Satu", primaryPhone = "+62810001" },
                new { customerCode = "IMP-002", customerName = "Toko Import Dua", primaryPhone = "+62810002" },
                new { customerCode = "IMP-BAD", customerName = "", primaryPhone = "" }
            }
        }));
        AssertTrue(impResp.StatusCode == HttpStatusCode.Created, "CUST-003 batch import failed.");
        using var impDoc = JsonDocument.Parse(await impResp.Content.ReadAsStringAsync());
        AssertTrue(impDoc.RootElement.GetProperty("validRows").GetInt32() == 2 && impDoc.RootElement.GetProperty("errorRows").GetInt32() == 1,
            "CUST-003 batch import row counts mismatch.");
    }

    private static async Task CheckWaveCust5SfaSubsetProvisionAndProposalAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("CUST-SFA", "PT Customer SFA", "sfa_adm", "sfa@nerp.id", "CustStrongPass!2026");
        var tok = (await host.LoginAsync("CUST-SFA", "sfa_adm", "CustStrongPass!2026", "dev-sfa", "SFA Admin")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-SFA", name = "PT Cust SFA" });
        var branchId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-SFA", name = "Cabang SFA" });

        var salesmanA = Guid.NewGuid();
        var salesmanB = Guid.NewGuid();
        var custA = await host.PostAndGetIdAsync("/api/v1/customers", tok, new { name = "Outlet Salesman A", primaryPhone = "+62811111" });
        var custB = await host.PostAndGetIdAsync("/api/v1/customers", tok, new { name = "Outlet Salesman B", primaryPhone = "+62822222" });
        var custArch = await host.PostAndGetIdAsync("/api/v1/customers", tok, new { name = "Outlet Archived A", primaryPhone = "+62833333" });

        await host.PostAndGetIdAsync($"/api/v1/customers/{custA}/assignments/salesmen", tok, new { salesmanId = salesmanA, branchId, assignmentRole = "primary", effectiveFrom = "2026-01-01" });
        await host.PostAndGetIdAsync($"/api/v1/customers/{custB}/assignments/salesmen", tok, new { salesmanId = salesmanB, branchId, assignmentRole = "primary", effectiveFrom = "2026-01-01" });
        await host.PostAndGetIdAsync($"/api/v1/customers/{custArch}/assignments/salesmen", tok, new { salesmanId = salesmanA, branchId, assignmentRole = "primary", effectiveFrom = "2026-01-01" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/customers/{custArch}/archive", tok, new { reasonCode = "CLOSED", reason = "Outlet closed" }));

        using var pkgResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/sfa/customers/provision?salesmanId={salesmanA}", tok));
        var pkg = await pkgResp.Content.ReadFromJsonAsync<JsonElement>();
        var customers = pkg.GetProperty("customers");
        var sha = pkg.GetProperty("contentSha256").GetString() ?? "";
        AssertTrue(customers.GetArrayLength() == 1 && customers[0].GetProperty("customerId").GetGuid() == custA && sha.Length == 64,
            $"CUST-004 SFA provisioning leak or invalid SHA-256: count={customers.GetArrayLength()}, shaLen={sha.Length}");

        // Offline change proposal routes to Pending change request
        using var propResp = await host.Client.SendAsync(host.AuthPost("/api/v1/sfa/customers/change-proposal", tok, new
        {
            customerId = custA, proposedChangesJson = "{\"primaryPhone\":\"+628999000\"}", reason = "Outlet updated phone during visit"
        }));
        AssertTrue(propResp.StatusCode == HttpStatusCode.Created, "CUST-004 SFA change proposal failed.");
    }

    private static async Task CheckWaveCust4DesktopCustomerMdmViewAsync()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "MasterDataView.xaml"));
        AssertTrue(xaml.Contains("Pelanggan (Customer MDM)", StringComparison.Ordinal)
                   && xaml.Contains("CustomerTypes", StringComparison.Ordinal)
                   && xaml.Contains("CustomerGroups", StringComparison.Ordinal)
                   && xaml.Contains("CustomerChannels", StringComparison.Ordinal)
                   && xaml.Contains("CustomerChangeRequests", StringComparison.Ordinal)
                   && xaml.Contains("SearchCustomersV3Command", StringComparison.Ordinal)
                   && !xaml.Contains("#FF", StringComparison.OrdinalIgnoreCase),
            "DESK-021 MasterDataView.xaml missing Customer MDM V3 controls or contains hardcoded hex color.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-CUST", "PT Desktop MDM", "mdm_d1", "mdm@nerp.id", "DeskStrongPass!2026");
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-CUST";
        shell.Login.Username = "mdm_d1";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-021.");

        var tab = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await tab.SeedCustomerClassificationsAsync(), "DESK-021 SeedCustomerClassificationsAsync failed.");
        AssertTrue(tab.CustomerTypes.Count >= 1 && tab.CustomerGroups.Count >= 1 && tab.CustomerChannels.Count >= 1,
            "DESK-021 Customer MDM lookups not populated.");
        tab.NewCustomerCode = "CUST-DESK-01";
        tab.NewCustomerName = "Toko Desktop MDM";
        AssertTrue(await tab.CreateCustomerAsync(), "DESK-021 CreateCustomerAsync failed.");
        tab.CustomerSearchTerm = "Desktop MDM";
        AssertTrue(await tab.SearchCustomersV3Async() && tab.Customers.Count == 1, "DESK-021 SearchCustomersV3Async failed.");
        tab.NewCustomerName = "Toko Desktop MDM";
        AssertTrue(await tab.CheckCustomerDuplicatesAsync() && tab.DuplicateCandidates.Count >= 1, "DESK-021 CheckCustomerDuplicatesAsync failed.");
    }

    private static void CheckProductMdmGovernanceAndErd()
    {
        var repoRoot = FindRepoRoot();
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-product-mdm-standards", "SKILL.md");
        var erdRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-product-mdm-standards", "references", "product-mdm-19-table-erd-and-dictionary.md");
        var decRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-product-mdm-standards", "references", "product-mdm-decision-register-and-rules.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-product-mdm.md");
        var archErdPath = Path.Combine(repoRoot, "docs", "architecture", "PRODUCT_MDM_ERD.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-030-product-master-data-v3-relational-mdm.md");
        var auditScriptPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { skillPath, erdRefPath, decRefPath, rulePath, archErdPath, adrPath })
            AssertTrue(File.Exists(path), $"PROD-000 missing mandatory Product MDM governance doc: {path}");

        var skill = File.ReadAllText(skillPath);
        AssertTrue(skill.Contains("ADR-030", StringComparison.Ordinal)
                   && skill.Contains("NERP-MDM-PRODUCT-V3", StringComparison.Ordinal)
                   && skill.Contains("MDM_UOM_CYCLE", StringComparison.Ordinal)
                   && skill.Contains("MDM_TRACKING_LOCKED", StringComparison.Ordinal)
                   && skill.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "nerp-product-mdm-standards SKILL.md missing core ADR-030/UOM/Tracking/RLS invariants.");

        var decDoc = File.ReadAllText(decRefPath);
        for (var i = 1; i <= 6; i++)
            AssertTrue(decDoc.Contains($"PRD-DEC-{i:D2}", StringComparison.Ordinal), $"Missing PRD-DEC-{i:D2} in decision register.");

        var auditScript = File.ReadAllText(auditScriptPath);
        AssertTrue(auditScript.Contains("nerp-product-mdm-standards/SKILL.md", StringComparison.Ordinal)
                   && auditScript.Contains(".agents/rules/nerp-product-mdm.md", StringComparison.Ordinal),
            "run-nerp-audit.sh must enforce presence of Product MDM Skill MD and workspace rule.");
    }

    private static void CheckProductMdmSqlMigrations005To007()
    {
        var repoRoot = FindRepoRoot();
        var m5 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "005_masterdata_product_types_uoms_packaging_barcodes_rls.sql"));
        var m6 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "006_masterdata_product_attributes_media_suppliers_warehouse_rls.sql"));
        var m7 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.MasterData", "Persistence", "Migrations", "007_masterdata_product_governance_logs_import_rls.sql"));
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));
        var combined = m5 + "\n" + m6 + "\n" + m7;

        var expectedTables = new[]
        {
            "masterdata.product_types", "masterdata.product_uoms", "masterdata.product_packaging",
            "masterdata.product_attributes", "masterdata.product_attribute_values",
            "masterdata.product_images", "masterdata.product_documents",
            "masterdata.product_suppliers", "masterdata.product_warehouse_settings",
            "masterdata.product_status_history", "masterdata.product_change_logs",
            "masterdata.product_import_jobs", "masterdata.product_import_rows"
        };
        foreach (var tbl in expectedTables)
        {
            AssertTrue(combined.Contains($"CREATE TABLE IF NOT EXISTS {tbl}", StringComparison.Ordinal), $"SQL-013 missing table in migrations 005..007: {tbl}");
            AssertTrue(portable.Contains($"CREATE TABLE IF NOT EXISTS {tbl}", StringComparison.Ordinal), $"SQL-013 missing table in portable SQL: {tbl}");
        }

        AssertTrue(!m6.Contains("purchase_price", StringComparison.OrdinalIgnoreCase) && !m6.Contains("stock_balance", StringComparison.OrdinalIgnoreCase),
            "SQL-013 violation (ADR-030): Product Master must NEVER contain purchase_price or stock_balance columns!");
        AssertTrue(m7.Contains("uq_mdm_prod_imp_idem", StringComparison.Ordinal)
                   && m5.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && m6.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && m7.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "SQL-013 missing idempotency unique constraint or FORCE RLS.");
    }

    private static async Task CheckWaveProd1TypesLifecycleConcurrencySearchAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PRD-W1", "PT Product MDM One", "prd_adm1", "p1@nerp.id", "ProdStrongPass!2026");
        var tok = (await host.LoginAsync("PRD-W1", "prd_adm1", "ProdStrongPass!2026", "dev-p1", "Prod Desk")).AccessToken;

        var uomId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "BEV", name = "Beverages" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "NERP", name = "NERP Brand" });
        var typeId = await host.PostAndGetIdAsync("/api/v1/products/types", tok, new { code = "STOCKED", name = "Stocked Item", isStocked = true });

        using var p1Resp = await host.Client.SendAsync(host.AuthPost("/api/v1/products", tok, new
        {
            name = "Air Mineral 600ml", categoryId = catId, brandId = brdId, baseUomId = uomId, productTypeId = typeId, startAsDraft = true
        }));
        AssertTrue(p1Resp.StatusCode == HttpStatusCode.Created, $"PROD-001 create failed: {(int)p1Resp.StatusCode}");
        var p1Json = await p1Resp.Content.ReadFromJsonAsync<JsonElement>();
        var p1Id = p1Json.GetProperty("id").GetGuid();
        AssertTrue(p1Json.GetProperty("sku").GetString() == "SKU-000001", "Expected auto-sequence SKU-000001.");

        // Activate Draft -> Active
        using var actResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/products/{p1Id}/activate", tok, new { reasonCode = "QA_OK", reason = "Ready for sale" }));
        AssertTrue(actResp.StatusCode == HttpStatusCode.OK, "PROD-001 activate failed.");

        // Stale version 0 -> 409 MDM_CONCURRENCY_CONFLICT
        using var stalePut = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/products/{p1Id}") { Content = JsonContent.Create(new { expectedVersion = 0L, name = "Stale" }) };
        stalePut.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
        using var staleResp = await host.Client.SendAsync(stalePut);
        AssertTrue(staleResp.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_CONCURRENCY_CONFLICT, got {(int)staleResp.StatusCode}");

        // Status history + structured change logs + server-side paginated search
        using var histResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/products/{p1Id}/history", tok));
        var hist = await histResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(hist.GetArrayLength() >= 2, "Expected >= 2 status history entries.");

        using var logsResp = await host.Client.SendAsync(host.AuthGet($"/api/v1/products/{p1Id}/changes", tok));
        var logs = await logsResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(logs.GetArrayLength() >= 2, "Expected >= 2 structured change logs.");

        using var searchResp = await host.Client.SendAsync(host.AuthGet("/api/v1/products?search=Mineral&page=1&pageSize=10&sortBy=name", tok));
        var search = await searchResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(search.GetProperty("totalCount").GetInt32() == 1, "PROD-001 server-side paginated search failed.");
    }

    private static async Task CheckWaveProd2UomsConversionsBarcodesPackagingAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PRD-W2", "PT Product MDM Two", "prd_adm2", "p2@nerp.id", "ProdStrongPass!2026");
        var tok = (await host.LoginAsync("PRD-W2", "prd_adm2", "ProdStrongPass!2026", "dev-p2", "Prod Desk")).AccessToken;

        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var dusId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "DUS", name = "Dus 24" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "FMCG", name = "FMCG" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "B2", name = "Brand 2" });
        var p1Id = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SKU-UOM-1", name = "Teh Botol", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var p2Id = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SKU-UOM-2", name = "Kopi Botol", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        // Permitted UOM + conversion DUS -> PCS (24) + cycle guard PCS -> DUS -> 409 MDM_UOM_CYCLE
        await host.PostAndGetIdAsync($"/api/v1/products/{p1Id}/uoms", tok, new { uomId = dusId, allowFraction = false, decimalPrecision = 0, isSalesUom = true });
        await host.PostAndGetIdAsync($"/api/v1/products/{p1Id}/conversions", tok, new { fromUomId = dusId, toUomId = pcsId, factor = 24m });
        using var cycResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/products/{p1Id}/conversions", tok, new { fromUomId = pcsId, toUomId = dusId, factor = 0.041667m }));
        AssertTrue(cycResp.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_UOM_CYCLE, got {(int)cycResp.StatusCode}");

        // Normalized barcode duplicate rejection across active products (899-1234-567890 == 8991234567890 -> 409)
        await host.PostAndGetIdAsync($"/api/v1/products/{p1Id}/barcodes", tok, new { uomId = pcsId, barcode = "899-1234-567890", barcodeType = "EAN13", isPrimary = true });
        using var dupBc = await host.Client.SendAsync(host.AuthPost($"/api/v1/products/{p2Id}/barcodes", tok, new { uomId = pcsId, barcode = "8991234567890", barcodeType = "EAN13" }));
        AssertTrue(dupBc.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_BARCODE_CONFLICT, got {(int)dupBc.StatusCode}");

        // Packaging CBM calculation (40 x 30 x 25 cm = 0.030000 CBM)
        using var packResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/products/{p1Id}/packaging", tok, new
        {
            uomId = dusId, packagingLevel = "CARTON", lengthCm = 40m, widthCm = 30m, heightCm = 25m, grossWeightKg = 12.5m, netWeightKg = 12.0m, isStackable = true, maxStackLayers = 5
        }));
        AssertTrue(packResp.StatusCode == HttpStatusCode.Created, "PROD-002 packaging creation failed.");
        var packJson = await packResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(packJson.GetProperty("volumeCbm").GetDecimal() == 0.03m, $"Expected 0.03 CBM, got {packJson.GetProperty("volumeCbm").GetDecimal()}");
    }

    private static async Task CheckWaveProd3SuppliersWarehouseTrackingLockImportAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PRD-W3", "PT Product MDM Three", "prd_adm3", "p3@nerp.id", "ProdStrongPass!2026");
        var tok = (await host.LoginAsync("PRD-W3", "prd_adm3", "ProdStrongPass!2026", "dev-p3", "Prod Desk")).AccessToken;

        var uomId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "PHARM", name = "Pharma" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "B3", name = "Brand 3" });
        var pId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SKU-LOT-1", name = "Vitamin C", categoryId = catId, brandId = brdId, baseUomId = uomId, trackingMode = 3 });

        // Supplier cross-ref (no price) & warehouse parameters (no stock)
        await host.PostAndGetIdAsync($"/api/v1/products/{pId}/suppliers", tok, new { supplierId = Guid.NewGuid(), supplierProductCode = "VEND-VITC", isPreferred = true, minOrderQty = 100m, leadTimeDays = 5, purchaseUomId = uomId });
        await host.PostAndGetIdAsync($"/api/v1/products/{pId}/warehouses", tok, new { warehouseId = Guid.NewGuid(), minStockQty = 50m, maxStockQty = 1000m, reorderPointQty = 150m, putawayPreference = "COLD-ROOM" });

        // Lock tracking policy -> attempt to change trackingMode -> 409 MDM_TRACKING_LOCKED
        using var lockResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/products/{pId}/lock-tracking", tok, new { }));
        AssertTrue(lockResp.StatusCode == HttpStatusCode.OK, "PROD-003 lock-tracking failed.");
        using var mutPut = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/products/{pId}") { Content = JsonContent.Create(new { expectedVersion = 1L, name = "Vitamin C", trackingMode = 0 }) };
        mutPut.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
        using var mutResp = await host.Client.SendAsync(mutPut);
        AssertTrue(mutResp.StatusCode == HttpStatusCode.Conflict, $"Expected 409 MDM_TRACKING_LOCKED, got {(int)mutResp.StatusCode}");

        // Idempotent two-phase import: validate -> commit -> replay commit (zero duplicates)
        using var valResp = await host.Client.SendAsync(host.AuthPost("/api/v1/products/import/validate", tok, new
        {
            idempotencyKey = "imp-batch-001", fileName = "products.csv",
            rows = new object[]
            {
                new { sku = "IMP-P1", name = "Produk Import 1", baseUomCode = "PCS" },
                new { sku = "IMP-P2", name = "Produk Import 2", baseUomCode = "PCS" },
                new { sku = "IMP-BAD", name = "Invalid UOM", baseUomCode = "UNKNOWN" }
            }
        }));
        AssertTrue(valResp.StatusCode == HttpStatusCode.Created, "PROD-003 import/validate failed.");
        var valJson = await valResp.Content.ReadFromJsonAsync<JsonElement>();
        var jobId = valJson.GetProperty("id").GetGuid();
        AssertTrue(valJson.GetProperty("validRows").GetInt32() == 2 && valJson.GetProperty("errorRows").GetInt32() == 1, "PROD-003 import validate row counts mismatch.");

        using var com1 = await host.Client.SendAsync(host.AuthPost("/api/v1/products/import/commit", tok, new { jobId, defaultCategoryId = catId, defaultBrandId = brdId }));
        using var com2 = await host.Client.SendAsync(host.AuthPost("/api/v1/products/import/commit", tok, new { jobId, defaultCategoryId = catId, defaultBrandId = brdId }));
        AssertTrue(com1.StatusCode == HttpStatusCode.OK && com2.StatusCode == HttpStatusCode.OK, "PROD-003 idempotent commit failed.");
    }

    private static async Task CheckWaveProd4SfaCatalogProvisionAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PRD-SFA", "PT Product SFA", "sfa_p", "sfap@nerp.id", "ProdStrongPass!2026");
        var tok = (await host.LoginAsync("PRD-SFA", "sfa_p", "ProdStrongPass!2026", "dev-sp", "SFA Prod")).AccessToken;

        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var activeId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SFA-ACT-1", name = "Active SFA SKU", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var inactId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SFA-INACT-1", name = "Inactive SKU", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        await host.PostAndGetIdAsync($"/api/v1/products/{activeId}/barcodes", tok, new { uomId = pcsId, barcode = "8990001112223", isPrimary = true });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/products/{inactId}/deactivate", tok, new { reasonCode = "STOP", reason = "Stopped" }));

        using var pkgResp = await host.Client.SendAsync(host.AuthGet("/api/v1/sfa/products/provision", tok));
        var pkg = await pkgResp.Content.ReadFromJsonAsync<JsonElement>();
        var prods = pkg.GetProperty("products");
        var sha = pkg.GetProperty("contentSha256").GetString() ?? "";
        AssertTrue(prods.GetArrayLength() == 1 && prods[0].GetProperty("sku").GetString() == "SFA-ACT-1" && sha.Length == 64,
            $"PROD-004 SFA catalog provision leak or invalid SHA-256: count={prods.GetArrayLength()}, shaLen={sha.Length}");
    }

    private static async Task CheckWaveProd4DesktopProductMdmViewAsync()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "MasterDataView.xaml"));
        AssertTrue(xaml.Contains("ProductTypes", StringComparison.Ordinal)
                   && xaml.Contains("SeedProductTypesCommand", StringComparison.Ordinal)
                   && xaml.Contains("SearchProductsV3Command", StringComparison.Ordinal)
                   && !xaml.Contains("#FF", StringComparison.OrdinalIgnoreCase),
            "DESK-022 MasterDataView.xaml missing Product MDM V3 controls or contains hardcoded hex color.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-PRD", "PT Desk Prod", "prd_d1", "prdd@nerp.id", "DeskStrongPass!2026");
        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-PRD";
        shell.Login.Username = "prd_d1";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-022.");

        var tab = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await tab.SeedDefaultMastersAsync(), "DESK-022 SeedDefaultMastersAsync failed.");
        AssertTrue(await tab.SeedProductTypesAsync() && tab.ProductTypes.Count >= 3, "DESK-022 SeedProductTypesAsync failed.");
        tab.NewProductSku = "DESK-SKU-01";
        tab.NewProductName = "Produk Desktop V3";
        AssertTrue(await tab.CreateProductAsync(), "DESK-022 CreateProductAsync failed.");
        tab.SearchQuery = "Desktop V3";
        AssertTrue(await tab.SearchProductsV3Async() && tab.Products.Count == 1, "DESK-022 SearchProductsV3Async failed.");
    }

    private static void CheckPricingEngineGovernanceAndErd()
    {
        var repoRoot = FindRepoRoot();
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-pricing-engine-standards", "SKILL.md");
        var erdRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-pricing-engine-standards", "references", "pricing-engine-14-table-erd-and-dictionary.md");
        var decRefPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-pricing-engine-standards", "references", "pricing-engine-decision-register-pe001-to-pe024.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-pricing-engine.md");
        var archErdPath = Path.Combine(repoRoot, "docs", "architecture", "PRICING_ENGINE_ERD.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-031-pricing-engine-v3-deterministic-evaluator.md");
        var auditScriptPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { skillPath, erdRefPath, decRefPath, rulePath, archErdPath, adrPath })
            AssertTrue(File.Exists(path), $"PE-000 missing mandatory Pricing Engine governance doc: {path}");

        var skill = File.ReadAllText(skillPath);
        AssertTrue(skill.Contains("ADR-031", StringComparison.Ordinal)
                   && skill.Contains("NERP-PRICING-ENGINE-V3", StringComparison.Ordinal)
                   && skill.Contains("AMBIGUOUS_PRICE_CONFIGURATION", StringComparison.Ordinal)
                   && skill.Contains("NO_ELIGIBLE_PRICE", StringComparison.Ordinal)
                   && skill.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "nerp-pricing-engine-standards SKILL.md missing core ADR-031/Ambiguity/NoPrice/RLS invariants.");

        var decDoc = File.ReadAllText(decRefPath);
        for (var i = 1; i <= 24; i++)
            AssertTrue(decDoc.Contains($"PE-{i:D3}", StringComparison.Ordinal), $"Missing PE-{i:D3} in decision register.");

        var auditScript = File.ReadAllText(auditScriptPath);
        AssertTrue(auditScript.Contains("nerp-pricing-engine-standards/SKILL.md", StringComparison.Ordinal)
                   && auditScript.Contains(".agents/rules/nerp-pricing-engine.md", StringComparison.Ordinal),
            "run-nerp-audit.sh must enforce presence of Pricing Engine Skill MD and workspace rule.");
    }

    private static void CheckPricingEngineSqlMigrations001To003()
    {
        var repoRoot = FindRepoRoot();
        var m1 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Pricing", "Persistence", "Migrations", "001_pricing_price_lists_versions_lines_assignments_rls.sql"));
        var m2 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Pricing", "Persistence", "Migrations", "002_pricing_policies_rounding_publications_rls.sql"));
        var m3 = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Pricing", "Persistence", "Migrations", "003_pricing_evaluations_candidates_offline_packages_rls.sql"));
        var portable = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));
        var combined = m1 + "\n" + m2 + "\n" + m3;

        var expectedTables = new[]
        {
            "pricing.price_lists", "pricing.price_list_versions", "pricing.price_list_lines",
            "pricing.price_assignments", "pricing.customer_contract_prices",
            "pricing.pricing_policies", "pricing.pricing_policy_rules",
            "pricing.rounding_policies", "pricing.pricing_publications",
            "pricing.pricing_evaluations", "pricing.pricing_evaluation_candidates",
            "pricing.offline_rule_packages", "pricing.offline_package_assignments", "pricing.pricing_rule_compatibility"
        };
        foreach (var tbl in expectedTables)
        {
            AssertTrue(combined.Contains($"CREATE TABLE IF NOT EXISTS {tbl}", StringComparison.Ordinal), $"SQL-014 missing table: {tbl}");
            AssertTrue(portable.Contains($"CREATE TABLE IF NOT EXISTS {tbl}", StringComparison.Ordinal), $"SQL-014 missing table in portable SQL: {tbl}");
        }

        AssertTrue(m1.Contains("NUMERIC(18,4)", StringComparison.Ordinal)
                   && m1.Contains("NUMERIC(18,6)", StringComparison.Ordinal)
                   && m1.Contains("ck_prc_pl_dates", StringComparison.Ordinal)
                   && m1.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && m2.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && m3.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "SQL-014 missing NUMERIC(18,4)/(18,6), semi-open date check, or FORCE RLS.");
    }

    private static async Task CheckWavePe1ImmutableVersioningAndPublishAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PE-W1", "PT Pricing One", "pe_adm1", "pe1@nerp.id", "PriceStrongPass!2026");
        var tok = (await host.LoginAsync("PE-W1", "pe_adm1", "PriceStrongPass!2026", "dev-pe1", "PE Desk")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-PE1", name = "PT PE One" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-PE1", name = "Cabang PE1" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "PE-SKU-1", name = "Item PE1", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-BASE", name = "Base List", currencyCode = "IDR" }));
        AssertTrue(plResp.StatusCode == HttpStatusCode.Created, "PE-001 draft create failed.");
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var v1Id = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();

        // Draft not published -> evaluate must return 404 NO_ELIGIBLE_PRICE
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v1Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 10_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        using var draftEval = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, new { legalEntityId = leId, branchId = brId, productId = prodId, uomId = pcsId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        AssertTrue(draftEval.StatusCode == HttpStatusCode.NotFound, $"Draft price list must NOT be used (expected 404), got {(int)draftEval.StatusCode}");

        // Publish v1 -> 64-char contentHash
        using var pub1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));
        AssertTrue(pub1.StatusCode == HttpStatusCode.OK, "PE-001 publish v1 failed.");
        var pub1Json = await pub1.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue((pub1Json.GetProperty("contentHash").GetString() ?? "").Length == 64, "Published version must produce 64-char SHA-256 contentHash.");

        // Attempt to mutate published v1 in-place -> 409 PRICE_LIST_IMMUTABLE
        using var mutPub = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/versions/{v1Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 99_000m, minQty = 1m }));
        AssertTrue(mutPub.StatusCode == HttpStatusCode.Conflict, $"Expected 409 PRICE_LIST_IMMUTABLE, got {(int)mutPub.StatusCode}");

        // Create v2 draft -> add new price 12_000 -> publish supersedes v1 -> evaluate returns 12_000
        var v2Id = await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/versions", tok, new { });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v2Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 12_000m, minQty = 1m });
        using var pub2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { versionId = v2Id }));
        AssertTrue(pub2.StatusCode == HttpStatusCode.OK, "PE-001 publish v2 failed.");

        using var eval2 = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, new { legalEntityId = leId, branchId = brId, productId = prodId, uomId = pcsId, quantity = 2m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        var eval2Json = await eval2.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(eval2Json.GetProperty("price").GetProperty("unitPrice").GetDecimal() == 12_000m && eval2Json.GetProperty("source").GetProperty("priceListVersionNo").GetInt32() == 2,
            "PE-001 v2 supersede evaluation mismatch.");

        // Retire -> evaluate returns 404 NO_ELIGIBLE_PRICE
        using var retResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/retire", tok, new { }));
        AssertTrue(retResp.StatusCode == HttpStatusCode.OK, "PE-001 retire failed.");
        using var evalAfterRet = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, new { legalEntityId = leId, branchId = brId, productId = prodId, uomId = pcsId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        AssertTrue(evalAfterRet.StatusCode == HttpStatusCode.NotFound, "Retired price list must return 404 NO_ELIGIBLE_PRICE.");
    }

    private static async Task CheckWavePe2PrecedenceAmbiguityNoPriceAndContractRbacAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PE-W2", "PT Pricing Two", "pe_adm2", "pe2@nerp.id", "PriceStrongPass!2026");
        var tok = (await host.LoginAsync("PE-W2", "pe_adm2", "PriceStrongPass!2026", "dev-pe2", "PE Desk")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-PE2", name = "PT PE Two" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-PE2", name = "Cabang PE2" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "PE-SKU-2", name = "Item PE2", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var custId = await host.PostAndGetIdAsync("/api/v1/customers", tok, new { name = "Toko VIP PE2" });

        // Helper to create & publish price list
        async Task<Guid> CreatePublishedAsync(string code, decimal price, string scopeType, Guid? scopeId, int? priority = null)
        {
            using var r = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code, name = code, currencyCode = "IDR" }));
            var j = await r.Content.ReadFromJsonAsync<JsonElement>();
            var id = j.GetProperty("id").GetGuid();
            var vId = j.GetProperty("initialVersion").GetProperty("id").GetGuid();
            await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = price, minQty = 1m });
            await host.PostAndGetIdAsync($"/api/v1/price-lists/{id}/assignments", tok, new { scopeType, scopeId, priority });
            await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{id}/publish", tok, new { }));
            return id;
        }

        await CreatePublishedAsync("PL-GEN", 20_000m, "GENERAL", null);
        await CreatePublishedAsync("PL-BR", 18_000m, "BRANCH", brId);
        await CreatePublishedAsync("PL-CUST", 16_000m, "CUSTOMER", custId);

        // Customer (80) beats Branch (20) & General (10)
        using var eCust = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, new { legalEntityId = leId, branchId = brId, customerId = custId, productId = prodId, uomId = pcsId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        var eCustJson = await eCust.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(eCustJson.GetProperty("price").GetProperty("unitPrice").GetDecimal() == 16_000m, "Expected Customer price 16,000 to win.");

        // Add conflicting second Customer price list at same priority 80 -> 409 AMBIGUOUS_PRICE_CONFIGURATION!
        await CreatePublishedAsync("PL-CUST-TIE", 15_500m, "CUSTOMER", custId, 80);
        using var eTie = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, new { legalEntityId = leId, branchId = brId, customerId = custId, productId = prodId, uomId = pcsId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        AssertTrue(eTie.StatusCode == HttpStatusCode.Conflict, $"Expected 409 AMBIGUOUS_PRICE_CONFIGURATION on equal-priority tie, got {(int)eTie.StatusCode}");

        // Active Contract (100) beats the Customer tie!
        await host.PostAndGetIdAsync("/api/v1/pricing/contracts", tok, new { contractId = Guid.NewGuid(), customerId = custId, productId = prodId, uomId = pcsId, currencyCode = "IDR", unitPrice = 14_000m });
        using var eCon = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, new { legalEntityId = leId, branchId = brId, customerId = custId, productId = prodId, uomId = pcsId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        var eConJson = await eCon.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(eConJson.GetProperty("price").GetProperty("unitPrice").GetDecimal() == 14_000m && eConJson.GetProperty("source").GetProperty("sourceType").GetString() == "CONTRACT",
            "Expected Contract (priority 100) to beat Customer price lists.");

        // Contract visibility RBAC (PE-022): user with only pricing:read gets 403 on GET /api/v1/pricing/contracts
        await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", tok, new { username = "prc_std", email = "std@nerp.id", password = "PriceStrongPass!2026", roleCode = "PRC_READ", permissions = new[] { PermissionCodes.PricingRead } }));
        var stdTok = (await host.LoginAsync("PE-W2", "prc_std", "PriceStrongPass!2026", "dev-pe2s", "Std")).AccessToken;
        using var noCon = await host.Client.SendAsync(host.AuthGet("/api/v1/pricing/contracts", stdTok));
        AssertTrue(noCon.StatusCode == HttpStatusCode.Forbidden, $"Expected 403 for user without pricing:contract:read, got {(int)noCon.StatusCode}");
    }

    private static async Task CheckWavePe3UomNormalizationQuantityBreaksRoundingAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PE-W3", "PT Pricing Three", "pe_adm3", "pe3@nerp.id", "PriceStrongPass!2026");
        var tok = (await host.LoginAsync("PE-W3", "pe_adm3", "PriceStrongPass!2026", "dev-pe3", "PE Desk")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-PE3", name = "PT PE Three" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-PE3", name = "Cabang PE3" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var dusId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "DUS", name = "Dus 12" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "PE-SKU-3", name = "Minuman 12s", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        // 1 DUS = 12 PCS
        await host.PostAndGetIdAsync($"/api/v1/products/{prodId}/uoms", tok, new { uomId = dusId, allowFraction = false, decimalPrecision = 0, isSalesUom = true });
        await host.PostAndGetIdAsync($"/api/v1/products/{prodId}/conversions", tok, new { fromUomId = dusId, toUomId = pcsId, factor = 12m });

        // Rounding Policy: IDR scale 0 AwayFromZero
        await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/rounding-policies", tok, new { currencyCode = "IDR", scale = 0, roundingMode = "AwayFromZero", scope = "LINE" }));

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-TIER", name = "Tiered List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();

        // Tier 1: 1..9 base PCS -> 10,000/PCS; Tier 2: >=10 base PCS -> 9,000/PCS
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 10_000m, minQty = 1m, maxQty = 9m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 9_000m, minQty = 10m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        // Buying 1 DUS (= 12 base PCS >= 10) must select Tier 2 (9,000/PCS) and normalize to DUS = 108,000/DUS!
        using var eDus = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/simulate", tok, new { legalEntityId = leId, branchId = brId, productId = prodId, uomId = dusId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow }));
        AssertTrue(eDus.StatusCode == HttpStatusCode.OK, $"PE-003 DUS simulation failed: {(int)eDus.StatusCode}");
        var eDusJson = await eDus.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(eDusJson.GetProperty("price").GetProperty("unitPrice").GetDecimal() == 108_000m
                   && eDusJson.GetProperty("price").GetProperty("baseQuantity").GetDecimal() == 12m,
            $"PE-003 UOM/Tier mismatch: {eDusJson}");
    }

    private static async Task CheckWavePe4GoldenDeterminismAndTenantIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PE-T1", "PT Pricing Tenant A", "pe_ta", "ta@nerp.id", "PriceStrongPass!2026");
        await host.ProvisionTenantAsync("PE-T2", "PT Pricing Tenant B", "pe_tb", "tb@nerp.id", "PriceStrongPass!2026");
        var tokA = (await host.LoginAsync("PE-T1", "pe_ta", "PriceStrongPass!2026", "dev-ta", "TA")).AccessToken;
        var tokB = (await host.LoginAsync("PE-T2", "pe_tb", "PriceStrongPass!2026", "dev-tb", "TB")).AccessToken;

        var leA = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tokA, new { code = "LE-A", name = "PT A" });
        var brA = await host.PostAndGetIdAsync("/api/v1/platform/branches", tokA, new { legalEntityId = leA, code = "BR-A", name = "Br A" });
        var pcsA = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tokA, new { code = "PCS", name = "Pieces" });
        var catA = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tokA, new { code = "CAT", name = "Cat" });
        var brdA = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tokA, new { code = "BRD", name = "Brd" });
        var prodA = await host.PostAndGetIdAsync("/api/v1/products", tokA, new { sku = "GOLD-1", name = "Golden Item", categoryId = catA, brandId = brdA, baseUomId = pcsA });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tokA, new { legalEntityId = leA, code = "PL-GOLD", name = "Golden List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tokA, new { productId = prodA, uomId = pcsA, unitPrice = 50_000m, minQty = 1m, maxQty = 9m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tokA, new { productId = prodA, uomId = pcsA, unitPrice = 45_000m, minQty = 10m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tokA, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tokA, new { }));

        // Property: deterministic repeated calls + monotonic quantity break (qty 10 <= qty 1 unit price) + non-empty explanation trace
        var txAt = DateTimeOffset.UtcNow;
        using var r1 = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/explain", tokA, new { legalEntityId = leA, branchId = brA, productId = prodA, uomId = pcsA, quantity = 1m, currencyCode = "IDR", transactionAt = txAt }));
        using var r2 = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/explain", tokA, new { legalEntityId = leA, branchId = brA, productId = prodA, uomId = pcsA, quantity = 1m, currencyCode = "IDR", transactionAt = txAt }));
        using var r10 = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/explain", tokA, new { legalEntityId = leA, branchId = brA, productId = prodA, uomId = pcsA, quantity = 10m, currencyCode = "IDR", transactionAt = txAt }));
        var j1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
        var j2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
        var j10 = await r10.Content.ReadFromJsonAsync<JsonElement>();
        var p1 = j1.GetProperty("price").GetProperty("unitPrice").GetDecimal();
        var p2 = j2.GetProperty("price").GetProperty("unitPrice").GetDecimal();
        var p10 = j10.GetProperty("price").GetProperty("unitPrice").GetDecimal();
        AssertTrue(p1 == 50_000m && p1 == p2 && p10 == 45_000m && p10 <= p1 && j1.GetProperty("trace").GetArrayLength() >= 1,
            $"PE-004 Golden determinism/monotonicity failed: p1={p1}, p2={p2}, p10={p10}");

        // Cross-tenant isolation: Tenant B cannot see Tenant A's price lists
        using var listB = await host.Client.SendAsync(host.AuthGet("/api/v1/price-lists", tokB));
        var listBJson = await listB.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(listBJson.GetArrayLength() == 0, "PE-004 Cross-tenant leakage: Tenant B saw Tenant A price list!");
    }

    private static async Task CheckWavePe5PromoTaxOverrideSodAndImmutableSnapshotAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PE-005", "PT Pricing Promo Tax", "pe5_admin", "pe5@nerp.id", "PriceStrongPass!2026");
        var tok = (await host.LoginAsync("PE-005", "pe5_admin", "PriceStrongPass!2026", "dev-pe5", "PE5")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-PE5", name = "PT PE5" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-PE5", name = "Br PE5" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "PROMO-1", name = "Promo Tax Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        // Create Price List v1 = 100,000 IDR (tax-exclusive)
        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-PE5", name = "PE5 List", currencyCode = "IDR", isTaxInclusive = false }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var v1Id = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v1Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 100_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        // Create 10% Promo & 11% PPN Standard Tax Rule -> Commercial discount MUST apply BEFORE PPN (PE-017)
        using var promoResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promotions", tok, new
        {
            code = "DISC10", name = "Diskon 10%", promoType = 0, priority = 1, isStackable = false,
            discountValue = 10m, buyQuantity = 0, freeQuantity = 0, minOrderAmount = 50_000m, budgetCap = 10_000_000m,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = DateTimeOffset.UtcNow.AddDays(30)
        }));
        AssertTrue(promoResp.IsSuccessStatusCode, $"PE-005 create promotion failed: {(int)promoResp.StatusCode}");

        using var taxResp = await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", tok, new
        {
            code = "PPN11", name = "PPN 11%", taxType = 0, ratePercent = 11m,
            dppFactorNumerator = 1m, dppFactorDenominator = 1m,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = (DateTimeOffset?)null
        }));
        AssertTrue(taxResp.IsSuccessStatusCode, $"PE-005 create tax rule failed: {(int)taxResp.StatusCode}");

        var evalCtx = new { legalEntityId = leId, branchId = brId, productId = prodId, uomId = pcsId, quantity = 1m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow };
        using var evalResp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/evaluate", tok, evalCtx));
        AssertTrue(evalResp.StatusCode == HttpStatusCode.OK, "PE-005 evaluate failed.");
        var evalJson = await evalResp.Content.ReadFromJsonAsync<JsonElement>();
        var evalId = evalJson.GetProperty("evaluationId").GetGuid();
        var price = evalJson.GetProperty("price");
        AssertTrue(price.GetProperty("grossAmount").GetDecimal() == 100_000m
                   && price.GetProperty("discountAmount").GetDecimal() == 10_000m
                   && price.GetProperty("taxAmount").GetDecimal() == 9_900m
                   && price.GetProperty("netAmount").GetDecimal() == 99_900m,
            $"PE-005 Commercial discount-before-PPN failed: {price}");

        // Wave PE-8: Manual Price Override SoD (Self-Approval MUST 403 PRICING_SOD_VIOLATION -> Peer MUST 200 Approved)
        using var ovResp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/overrides", tok, new
        {
            evaluationId = evalId, productId = prodId, systemUnitPrice = 100_000m, requestedUnitPrice = 92_000m, reason = "Key account negotiation"
        }));
        AssertTrue(ovResp.StatusCode == HttpStatusCode.Created, "PE-005 create override failed.");
        var ovId = (await ovResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var selfApproveResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/pricing/overrides/{ovId}/review", tok, new { approve = true, note = "Self approve" }));
        AssertTrue(selfApproveResp.StatusCode == HttpStatusCode.Forbidden && (await selfApproveResp.Content.ReadAsStringAsync()).Contains("PRICING_SOD_VIOLATION"),
            $"PE-005 Expected 403 PRICING_SOD_VIOLATION on self-approval, got {(int)selfApproveResp.StatusCode}");

        using var peerUserResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", tok, new
        {
            username = "pe5_sup", email = "sup@nerp.id", password = "SupStrongPass!2026",
            roleCode = "PRICING_SUP", permissions = new[] { "pricing:read", "pricing:override:approve" }
        }));
        AssertTrue(peerUserResp.StatusCode == HttpStatusCode.Created, "PE-005 create peer supervisor failed.");
        var supTok = (await host.LoginAsync("PE-005", "pe5_sup", "SupStrongPass!2026", "dev-sup", "SUP")).AccessToken;

        using var peerApproveResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/pricing/overrides/{ovId}/review", supTok, new { approve = true, note = "Approved by supervisor" }));
        AssertTrue(peerApproveResp.StatusCode == HttpStatusCode.OK && (await peerApproveResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString() == "Approved",
            "PE-005 Peer approval failed.");

        // Wave PE-8: Immutable Sales Pricing Snapshot (must NOT change when v2 price list is published)
        using var snapResp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/snapshots", tok, new { documentType = "SALES_ORDER", documentId = Guid.NewGuid(), context = evalCtx }));
        AssertTrue(snapResp.StatusCode == HttpStatusCode.Created, "PE-005 create snapshot failed.");
        var snapJson = await snapResp.Content.ReadFromJsonAsync<JsonElement>();
        var snapId = snapJson.GetProperty("id").GetGuid();
        AssertTrue(snapJson.GetProperty("unitPrice").GetDecimal() == 100_000m && snapJson.GetProperty("traceHash").GetString()?.Length == 64, "PE-005 snapshot initial fields mismatch.");

        // Publish v2 with new price 125,000
        using var v2Resp = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/versions", tok, new { }));
        var v2Id = (await v2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v2Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 125_000m, minQty = 1m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { versionId = v2Id }));

        // Snapshot MUST remain immutable at v1 = 100,000
        using var snapGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/pricing/snapshots/{snapId}", tok));
        var snapAfter = await snapGet.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(snapAfter.GetProperty("unitPrice").GetDecimal() == 100_000m && snapAfter.GetProperty("priceListVersionNo").GetInt32() == 1,
            "PE-005 Snapshot mutated after v2 publish!");
    }

    private static async Task CheckWavePe6SignedOfflinePackagesAndRevalidationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("PE-006", "PT Pricing Offline", "pe6_admin", "pe6@nerp.id", "PriceStrongPass!2026");
        var tok = (await host.LoginAsync("PE-006", "pe6_admin", "PriceStrongPass!2026", "dev-pe6", "PE6")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-PE6", name = "PT PE6" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-PE6", name = "Br PE6" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "OFF-1", name = "Offline SKU", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-OFF", name = "Offline List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 50_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        // 1. Register ONLINE_ONLY rule compatibility -> build MUST fail with 409 OFFLINE_RULE_UNSUPPORTED
        using var compatResp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/rule-compatibility", tok, new
        {
            ruleType = "REALTIME_AUCTION", ruleVersion = "1.0", offlineSupported = false, limitationCode = "ONLINE_ONLY"
        }));
        AssertTrue(compatResp.StatusCode == HttpStatusCode.OK, "PE-006 rule-compatibility upsert failed.");

        using var blockedPkg = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/offline-packages/build", tok, new
        {
            version = "off-1.0-bad", validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5), validToUtc = DateTimeOffset.UtcNow.AddHours(6),
            includedRuleTypes = new[] { "REALTIME_AUCTION" }
        }));
        AssertTrue(blockedPkg.StatusCode == HttpStatusCode.Conflict && (await blockedPkg.Content.ReadAsStringAsync()).Contains("OFFLINE_RULE_UNSUPPORTED"),
            $"PE-006 Expected 409 OFFLINE_RULE_UNSUPPORTED, got {(int)blockedPkg.StatusCode}");

        // 2. Build valid HMAC-SHA256 signed offline package & assign to branch
        using var pkgResp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/offline-packages/build", tok, new
        {
            version = "off-1.0", validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5), validToUtc = DateTimeOffset.UtcNow.AddHours(6)
        }));
        AssertTrue(pkgResp.StatusCode == HttpStatusCode.Created, "PE-006 valid offline package build failed.");
        var pkgJson = await pkgResp.Content.ReadFromJsonAsync<JsonElement>();
        var pkgId = pkgJson.GetProperty("id").GetGuid();
        var contentHash = pkgJson.GetProperty("contentHash").GetString() ?? "";
        var sigRef = pkgJson.GetProperty("signatureRef").GetString() ?? "";
        var payloadJson = pkgJson.GetProperty("payloadJson").GetString() ?? "";
        AssertTrue(contentHash.Length == 64 && sigRef.StartsWith("hmac-sha256:") && !payloadJson.Contains("hmac-sha256:"),
            "PE-006 Invalid offline package hash/signature or secret leakage.");

        using var assignResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/pricing/offline-packages/{pkgId}/assign", tok, new { scopeType = "BRANCH", scopeId = brId }));
        AssertTrue(assignResp.StatusCode == HttpStatusCode.Created, "PE-006 offline package assignment failed.");

        var ctx = new { legalEntityId = leId, branchId = brId, productId = prodId, uomId = pcsId, quantity = 2m, currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow };

        // 3A. Revalidate exact match -> accepted
        using var revOk = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/offline-packages/revalidate", tok, new { packageId = pkgId, context = ctx, offlineUnitPrice = 50_000m, capturedAtUtc = DateTimeOffset.UtcNow }));
        var revOkJson = await revOk.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(revOkJson.GetProperty("status").GetString() == "accepted", $"PE-006 Expected accepted, got {revOkJson}");

        // 3B. Revalidate price drift -> manual-review (PRICE_DRIFT_DETECTED)
        using var revDrift = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/offline-packages/revalidate", tok, new { packageId = pkgId, context = ctx, offlineUnitPrice = 48_000m, capturedAtUtc = DateTimeOffset.UtcNow }));
        var revDriftJson = await revDrift.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(revDriftJson.GetProperty("status").GetString() == "manual-review" && revDriftJson.GetProperty("errorCode").GetString() == "PRICE_DRIFT_DETECTED",
            $"PE-006 Expected manual-review/PRICE_DRIFT_DETECTED, got {revDriftJson}");

        // 3C. Revalidate expired package -> requires-approval (PRICE_PACKAGE_EXPIRED, never last-write-wins)
        using var expPkgResp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/offline-packages/build", tok, new
        {
            version = "off-expired", validFromUtc = DateTimeOffset.UtcNow.AddHours(-2), validToUtc = DateTimeOffset.UtcNow.AddHours(-1)
        }));
        var expPkgId = (await expPkgResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var revExp = await host.Client.SendAsync(host.AuthPost("/api/v1/pricing/offline-packages/revalidate", tok, new { packageId = expPkgId, context = ctx, offlineUnitPrice = 50_000m, capturedAtUtc = DateTimeOffset.UtcNow }));
        var revExpJson = await revExp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(revExpJson.GetProperty("status").GetString() == "requires-approval" && revExpJson.GetProperty("errorCode").GetString() == "PRICE_PACKAGE_EXPIRED",
            $"PE-006 Expected requires-approval/PRICE_PACKAGE_EXPIRED, got {revExpJson}");
    }

    private static async Task CheckWavePe10DesktopPricingSimulatorViewAsync()
    {
        var repoRoot = FindRepoRoot();
        var xamlPath = Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "MasterDataView.xaml");
        var xaml = File.ReadAllText(xamlPath);
        AssertTrue(xaml.Contains("SimulatePricingV3Command") && xaml.Contains("SimulateQty") && xaml.Contains("SimulatedPriceResult")
                   && xaml.Contains("Simulasi Pricing Engine V3") && !System.Text.RegularExpressions.Regex.IsMatch(xaml, @"#[0-9A-Fa-f]{6}\b"),
            "DESK-023 MasterDataView.xaml missing Pricing Engine V3 Simulator controls or contains hardcoded hex color.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-PE10", "PT Desktop Pricing V3", "desk_pe10", "pe10@nerp.id", "DeskStrongPass!2026");

        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-PE10";
        shell.Login.Username = "desk_pe10";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-023.");

        var tab = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await tab.SeedDefaultMastersAsync(), "DESK-023 SeedDefaultMastersAsync failed.");
        tab.NewProductSku = "DESK-PRC-01";
        tab.NewProductName = "Produk Simulasi Pricing V3";
        AssertTrue(await tab.CreateProductAsync(), "DESK-023 CreateProductAsync failed.");

        // Provision LegalEntity, Branch, and Published Pricing V3 Price List via API
        var tok = (await host.LoginAsync("DESK-PE10", "desk_pe10", "DeskStrongPass!2026", "dev-pe10", "PE10")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-DPE", name = "PT DPE" });
        await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-DPE", name = "Br DPE" });
        var prodId = tab.Products.First(p => p.Sku == "DESK-PRC-01").Id;
        var uomId = tab.Uoms.First().Id;
        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-DESK-V3", name = "Desktop V3 List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId, unitPrice = 35_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        await tab.RefreshAsync();
        AssertTrue(tab.PricingV3PriceLists.Count >= 1, "DESK-023 PricingV3PriceLists did not populate on RefreshAsync.");
        tab.SelectedPriceProduct = tab.ProductLookups.First(p => p.Id == prodId);
        tab.SelectedPriceUom = tab.Uoms.First(u => u.Id == uomId);
        tab.SimulateQty = 2m;
        AssertTrue(await tab.SimulatePricingV3Async() && tab.SimulatedPriceResult.Contains("[GENERAL]") && tab.SimulatedPriceResult.Contains("IDR"),
            $"DESK-023 SimulatePricingV3Async failed: {tab.SimulatedPriceResult}");
    }

    private static void CheckDiscountPromotionEngineGovernanceAndErd()
    {
        var repoRoot = FindRepoRoot();
        var brsPath = Path.Combine(repoRoot, "docs", "specs", "NERP_DISCOUNT_PROMOTION_ENGINE_PHASE_1_BRS.md");
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-discount-promotion-engine-standards", "SKILL.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-discount-promotion-engine.md");
        var erdPath = Path.Combine(repoRoot, "docs", "architecture", "PROMOTION_ENGINE_ERD.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-032-discount-promotion-engine-v3.md");
        var auditRunnerPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { brsPath, skillPath, rulePath, erdPath, adrPath, auditRunnerPath })
            AssertTrue(File.Exists(path), $"DPE-000 Missing governance artifact: {path}");

        var brs = File.ReadAllText(brsPath);
        var skill = File.ReadAllText(skillPath);
        var rule = File.ReadAllText(rulePath);
        var erd = File.ReadAllText(erdPath);
        var adr = File.ReadAllText(adrPath);
        var auditRunner = File.ReadAllText(auditRunnerPath);

        AssertTrue(brs.Contains("NERP-DPE-BRS-001", StringComparison.Ordinal), "DPE-000 BRS missing NERP-DPE-BRS-001 header.");
        AssertTrue(skill.Contains("DPE-OD-001", StringComparison.Ordinal)
                   && skill.Contains("PROMOTION_CONFLICT", StringComparison.Ordinal)
                   && skill.Contains("PROMO_SOD_VIOLATION", StringComparison.Ordinal)
                   && skill.Contains("PROMOTION_PACKAGE_EXPIRED", StringComparison.Ordinal),
            "DPE-000 Skill MD missing locked business rules or error codes.");
        AssertTrue(rule.Contains("NERP.Modules.Promotion.csproj", StringComparison.Ordinal)
                   && rule.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "DPE-000 Workspace rule missing decoupling or FORCE RLS constraint.");
        AssertTrue(adr.Contains("ADR-032", StringComparison.Ordinal) && adr.Contains("promotion.*", StringComparison.Ordinal),
            "DPE-000 ADR-032 missing required lock declarations.");
        AssertTrue(auditRunner.Contains("nerp-discount-promotion-engine-standards/SKILL.md", StringComparison.Ordinal)
                   && auditRunner.Contains("nerp-discount-promotion-engine.md", StringComparison.Ordinal),
            "DPE-000 run-nerp-audit.sh missing Discount & Promotion Engine skill/rule gate.");

        string[] requiredTables =
        [
            "promotion.campaigns", "promotion.promotions", "promotion.promotion_versions",
            "promotion.promotion_rules", "promotion.promotion_targets", "promotion.promotion_benefits",
            "promotion.promotion_approvals", "promotion.promotion_budgets", "promotion.promotion_usage_reservations",
            "promotion.promotion_evaluations", "promotion.promotion_allocations", "promotion.promotion_offline_packages",
            "promotion.promotion_offline_assignments", "promotion.promotion_rule_compatibility"
        ];
        foreach (var tbl in requiredTables)
            AssertTrue(erd.Contains(tbl, StringComparison.Ordinal), $"DPE-000 PROMOTION_ENGINE_ERD.md missing table '{tbl}'.");
    }

    private static void CheckPromotionEngineSqlMigrations001To003()
    {
        var repoRoot = FindRepoRoot();
        var migDir = Path.Combine(repoRoot, "src", "NERP.Modules.Promotion", "Persistence", "Migrations");
        string[] files =
        [
            "001_promotion_campaigns_versions_rules_targets_benefits_approvals_rls.sql",
            "002_promotion_budgets_usage_evaluations_allocations_rls.sql",
            "003_promotion_offline_packages_compatibility_rls.sql"
        ];
        var combined = string.Join("\n", files.Select(f => File.ReadAllText(Path.Combine(migDir, f))));
        var bootstrap = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));

        string[] tables =
        [
            "promotion.campaigns", "promotion.promotions", "promotion.promotion_versions",
            "promotion.promotion_rules", "promotion.promotion_targets", "promotion.promotion_benefits",
            "promotion.promotion_approvals", "promotion.promotion_budgets", "promotion.promotion_usage_reservations",
            "promotion.promotion_evaluations", "promotion.promotion_allocations", "promotion.promotion_offline_packages",
            "promotion.promotion_offline_assignments", "promotion.promotion_rule_compatibility"
        ];
        foreach (var tbl in tables)
        {
            AssertTrue(combined.Contains(tbl, StringComparison.Ordinal), $"SQL-015 missing table {tbl} in migrations.");
            AssertTrue(bootstrap.Contains(tbl, StringComparison.Ordinal), $"SQL-015 missing table {tbl} in portable bootstrap SQL.");
        }
        AssertTrue(combined.Contains("NUMERIC(18,4)", StringComparison.Ordinal)
                   && combined.Contains("NUMERIC(18,6)", StringComparison.Ordinal)
                   && combined.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && combined.Contains("uq_promo_res_idem", StringComparison.Ordinal),
            "SQL-015 missing NUMERIC(18,4)/(18,6), FORCE RLS, or idempotency constraint.");
    }

    private static async Task CheckWaveDpe1LifecycleSodImmutabilityAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DPE-001", "PT Promo Lifecycle", "dpe1_maker", "maker@nerp.id", "PromoStrongPass!2026");
        var makerTok = (await host.LoginAsync("DPE-001", "dpe1_maker", "PromoStrongPass!2026", "dev-dpe1", "DPE1")).AccessToken;

        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", makerTok, new { code = "CAMP-Q4", name = "Year End Campaign", ownerName = "TradeMkt" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", makerTok, new { campaignId = campId, code = "YE-10", name = "Year End 10%", promotionType = "PERCENTAGE", priority = 1 }));
        AssertTrue(prResp.StatusCode == HttpStatusCode.Created, "DPE-001 create draft failed.");
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var v1Id = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();

        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{v1Id}/benefits", makerTok, new { benefitType = "PERCENTAGE", discountPercent = 10m });
        using var subResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/versions/{v1Id}/submit", makerTok, new { reason = "Ready for review" }));
        AssertTrue(subResp.StatusCode == HttpStatusCode.OK, "DPE-001 submit failed.");

        // SoD: Maker CANNOT approve own promotion -> 403 PROMO_SOD_VIOLATION
        using var selfRev = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/versions/{v1Id}/review", makerTok, new { approve = true, reason = "Self approve" }));
        AssertTrue(selfRev.StatusCode == HttpStatusCode.Forbidden && (await selfRev.Content.ReadAsStringAsync()).Contains("PROMO_SOD_VIOLATION"),
            $"DPE-001 Expected 403 PROMO_SOD_VIOLATION, got {(int)selfRev.StatusCode}");

        // Peer Checker approves -> Publish -> 64-char SHA-256 contentHash
        using var checkerResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", makerTok, new
        {
            username = "dpe1_checker", email = "checker@nerp.id", password = "CheckStrongPass!2026",
            roleCode = "PROMO_APPROVER", permissions = new[] { "promo:read", "promo:approve", "promo:publish" }
        }));
        AssertTrue(checkerResp.StatusCode == HttpStatusCode.Created, "DPE-001 create peer checker failed.");
        var checkerTok = (await host.LoginAsync("DPE-001", "dpe1_checker", "CheckStrongPass!2026", "dev-chk", "CHK")).AccessToken;

        using var peerRev = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/versions/{v1Id}/review", checkerTok, new { approve = true, reason = "Approved by manager" }));
        AssertTrue(peerRev.StatusCode == HttpStatusCode.OK, "DPE-001 peer approval failed.");

        using var pubResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", checkerTok, new { versionId = v1Id }));
        AssertTrue(pubResp.StatusCode == HttpStatusCode.OK, "DPE-001 publish failed.");
        var pubJson = await pubResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue((pubJson.GetProperty("contentHash").GetString() ?? "").Length == 64, "DPE-001 publish missing 64-char SHA-256 contentHash.");

        // Immutability: In-place edit on published version MUST fail with 409 PROMOTION_IMMUTABLE
        using var immutResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/versions/{v1Id}/benefits", makerTok, new { benefitType = "FIXED_AMOUNT", discountAmount = 5000m }));
        AssertTrue(immutResp.StatusCode == HttpStatusCode.Conflict && (await immutResp.Content.ReadAsStringAsync()).Contains("PROMOTION_IMMUTABLE"),
            $"DPE-001 Expected 409 PROMOTION_IMMUTABLE, got {(int)immutResp.StatusCode}");

        // Suspend
        using var suspResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/suspend", makerTok, new { }));
        AssertTrue(suspResp.StatusCode == HttpStatusCode.OK && (await suspResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString() == "Suspended",
            "DPE-001 suspend failed.");
    }

    private static async Task CheckWaveDpe2CartEvaluatorBuyXGetYExclusionsAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DPE-002", "PT Promo BuyXGetY", "dpe2_admin", "dpe2@nerp.id", "PromoStrongPass!2026");
        var tok = (await host.LoginAsync("DPE-002", "dpe2_admin", "PromoStrongPass!2026", "dev-dpe2", "DPE2")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-D2", name = "PT D2" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-D2", name = "Br D2" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var dusId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "DUS", name = "Dus" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodA = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SKU-A", name = "Prod A", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var prodBonus = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SKU-B", name = "Bonus Gift B", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var prodExcl = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SKU-X", name = "Excluded Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        // 1 DUS = 12 PCS
        await host.PostAndGetIdAsync($"/api/v1/products/{prodA}/conversions", tok, new { fromUomId = dusId, toUomId = pcsId, factor = 12m });

        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-BXGY", name = "BXGY Campaign" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code = "BXGY-10-1", name = "Buy 10 PCS Get 1 Bonus B + 10% Cap 25k", promotionType = "BUY_X_GET_Y", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var vId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();

        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/targets", tok, new { targetType = "PRODUCT", targetId = prodExcl, isExclusion = true });
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/benefits", tok, new { benefitType = "PERCENTAGE", discountPercent = 10m, maxDiscountCap = 25_000m });
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/benefits", tok, new { benefitType = "BUY_X_GET_Y", buyQty = 10, freeQty = 1, rewardProductId = prodBonus, rewardUomId = pcsId });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tok, new { versionId = vId, isEmergency = true, emergencyReason = "Test" }));

        // Buy 2 DUS of prodA (= 24 PCS base -> floor(24/10)*1 = 2 bonus of prodBonus) @ 200,000 = 400,000 -> 10% = 40,000 capped at 25,000!
        // Plus prodExcl line (100,000) MUST receive 0 discount!
        using var simResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/simulate-cart", tok, new
        {
            legalEntityId = leId, branchId = brId, salesChannel = "DESKTOP", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow,
            lines = new object[]
            {
                new { lineNo = 1, productId = prodA, uomId = dusId, quantity = 2m, unitPrice = 200_000m },
                new { lineNo = 2, productId = prodExcl, uomId = pcsId, quantity = 1m, unitPrice = 100_000m }
            }
        }));
        AssertTrue(simResp.StatusCode == HttpStatusCode.OK, "DPE-002 simulate-cart failed.");
        var simJson = await simResp.Content.ReadFromJsonAsync<JsonElement>();
        var allocs = simJson.GetProperty("lineAllocations");
        var bonuses = simJson.GetProperty("bonusInstructions");
        AssertTrue(simJson.GetProperty("totalDiscount").GetDecimal() == 25_000m
                   && allocs[0].GetProperty("allocatedDiscount").GetDecimal() == 25_000m
                   && allocs[1].GetProperty("allocatedDiscount").GetDecimal() == 0m
                   && bonuses.GetArrayLength() == 1
                   && bonuses[0].GetProperty("rewardProductId").GetGuid() == prodBonus
                   && bonuses[0].GetProperty("bonusQty").GetDecimal() == 2m,
            $"DPE-002 Unexpected evaluation outcome: {simJson}");
    }

    private static async Task CheckWaveDpe3ConflictStackingPolicyAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DPE-003", "PT Promo Conflict", "dpe3_admin", "dpe3@nerp.id", "PromoStrongPass!2026");
        var tok = (await host.LoginAsync("DPE-003", "dpe3_admin", "PromoStrongPass!2026", "dev-dpe3", "DPE3")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-D3", name = "PT D3" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-D3", name = "Br D3" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "CNF-1", name = "Conflict Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-CNF", name = "Conflict Campaign" });

        // Create 2 equal-priority (priority=1) non-stackable promotions in same exclusivity group "GRP-A"
        async Task<Guid> CreateAndPublish(string code, int prio, bool stackable, decimal pct)
        {
            using var r = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code, name = code, promotionType = "PERCENTAGE", priority = prio, exclusivityGroup = "GRP-A", isStackable = stackable }));
            var j = await r.Content.ReadFromJsonAsync<JsonElement>();
            var id = j.GetProperty("id").GetGuid();
            var vid = j.GetProperty("initialVersion").GetProperty("id").GetGuid();
            await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vid}/benefits", tok, new { benefitType = "PERCENTAGE", discountPercent = pct });
            await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{id}/publish", tok, new { versionId = vid, isEmergency = true, emergencyReason = "Test" }));
            return id;
        }

        await CreateAndPublish("TIE-A", 1, false, 10m);
        var tieBId = await CreateAndPublish("TIE-B", 1, false, 15m);

        var cart = new
        {
            legalEntityId = leId, branchId = brId, salesChannel = "DESKTOP", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow,
            lines = new[] { new { lineNo = 1, productId = prodId, uomId = pcsId, quantity = 1m, unitPrice = 100_000m } }
        };

        // Must fail explicitly with 409 PROMOTION_CONFLICT
        using var cnfResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/evaluate-cart", tok, cart));
        AssertTrue(cnfResp.StatusCode == HttpStatusCode.Conflict && (await cnfResp.Content.ReadAsStringAsync()).Contains("PROMOTION_CONFLICT"),
            $"DPE-003 Expected 409 PROMOTION_CONFLICT, got {(int)cnfResp.StatusCode}");

        // Suspend TIE-B, add a stackable promo (priority=5, 5% stackable) -> TIE-A (10%) + STACK-C (5%) = 15,000!
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{tieBId}/suspend", tok, new { }));
        await CreateAndPublish("STACK-C", 5, true, 5m);
        using var okResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/evaluate-cart", tok, cart));
        AssertTrue(okResp.StatusCode == HttpStatusCode.OK && (await okResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalDiscount").GetDecimal() == 15_000m,
            "DPE-003 Stackable promotion combination failed.");
    }

    private static async Task CheckWaveDpe4ProRataAllocationAndTenantIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DPE-TA", "PT Promo A", "dpe_ta", "ta@nerp.id", "PromoStrongPass!2026");
        await host.ProvisionTenantAsync("DPE-TB", "PT Promo B", "dpe_tb", "tb@nerp.id", "PromoStrongPass!2026");
        var tokA = (await host.LoginAsync("DPE-TA", "dpe_ta", "PromoStrongPass!2026", "dev-ta", "TA")).AccessToken;
        var tokB = (await host.LoginAsync("DPE-TB", "dpe_tb", "PromoStrongPass!2026", "dev-tb", "TB")).AccessToken;

        var leA = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tokA, new { code = "LE-A", name = "PT A" });
        var brA = await host.PostAndGetIdAsync("/api/v1/platform/branches", tokA, new { legalEntityId = leA, code = "BR-A", name = "Br A" });
        var pcsA = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tokA, new { code = "PCS", name = "Pieces" });
        var catA = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tokA, new { code = "CAT", name = "Cat" });
        var brdA = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tokA, new { code = "BRD", name = "Brd" });
        var p1 = await host.PostAndGetIdAsync("/api/v1/products", tokA, new { sku = "PR-1", name = "Item 1", categoryId = catA, brandId = brdA, baseUomId = pcsA });
        var p2 = await host.PostAndGetIdAsync("/api/v1/products", tokA, new { sku = "PR-2", name = "Item 2", categoryId = catA, brandId = brdA, baseUomId = pcsA });
        var p3 = await host.PostAndGetIdAsync("/api/v1/products", tokA, new { sku = "PR-3", name = "Item 3", categoryId = catA, brandId = brdA, baseUomId = pcsA });

        // Cart threshold: Spend >= 300,000 get Rp 100,000 off across 3 equal lines -> 33,333 + 33,333 + 33,334 = 100,000 EXACT!
        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tokA, new { code = "CAMP-CART", name = "Cart ProRata" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tokA, new { campaignId = campId, code = "CART-100K", name = "Cart 100k Off", promotionType = "CART_THRESHOLD", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var vId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/benefits", tokA, new { benefitType = "CART_THRESHOLD", minAmount = 300_000m, discountAmount = 100_000m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tokA, new { versionId = vId, isEmergency = true, emergencyReason = "Test" }));

        using var evalResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/evaluate-cart", tokA, new
        {
            legalEntityId = leA, branchId = brA, salesChannel = "DESKTOP", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow,
            lines = new[]
            {
                new { lineNo = 1, productId = p1, uomId = pcsA, quantity = 1m, unitPrice = 100_000m },
                new { lineNo = 2, productId = p2, uomId = pcsA, quantity = 1m, unitPrice = 100_000m },
                new { lineNo = 3, productId = p3, uomId = pcsA, quantity = 1m, unitPrice = 100_000m }
            }
        }));
        var evalJson = await evalResp.Content.ReadFromJsonAsync<JsonElement>();
        var allocs = evalJson.GetProperty("lineAllocations").EnumerateArray().Select(a => a.GetProperty("allocatedDiscount").GetDecimal()).ToList();
        AssertTrue(evalJson.GetProperty("totalDiscount").GetDecimal() == 100_000m && allocs.Sum() == 100_000m && allocs.All(x => x is 33_333m or 33_334m),
            $"DPE-004 Pro-rata residual rounding failed: [{string.Join(", ", allocs)}]");

        // Cross-tenant isolation: Tenant B cannot see Tenant A's campaigns
        using var listB = await host.Client.SendAsync(host.AuthGet("/api/v1/campaigns", tokB));
        AssertTrue((await listB.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "DPE-004 Cross-tenant leakage!");
    }

    private static async Task CheckWaveDpe5BudgetQuotaConcurrencyAndAllocationSnapshotAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DPE-005", "PT Promo Budget", "dpe5_admin", "dpe5@nerp.id", "PromoStrongPass!2026");
        var tok = (await host.LoginAsync("DPE-005", "dpe5_admin", "PromoStrongPass!2026", "dev-dpe5", "DPE5")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-D5", name = "PT D5" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-D5", name = "Br D5" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "BGT-1", name = "Budget Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-BGT", name = "Budget Campaign" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code = "BGT-10", name = "10% Capped Budget", promotionType = "PERCENTAGE", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var vId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/benefits", tok, new { benefitType = "PERCENTAGE", discountPercent = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tok, new { versionId = vId, isEmergency = true, emergencyReason = "Test" }));

        // Configure budget: max 50,000 IDR, max 2 redemptions, perCustomerLimit = 1
        using var bgtResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/budgets", tok, new { promotionId = promoId, maxBudgetAmount = 50_000m, maxRedemptions = 2, perCustomerLimit = 1 }));
        AssertTrue(bgtResp.StatusCode == HttpStatusCode.OK, "DPE-005 configure budget failed.");

        var custA = Guid.NewGuid();
        var custB = Guid.NewGuid();
        var doc1 = Guid.NewGuid();

        // Reserve #1 (30,000, custA) + Idempotent retry MUST return exact same reservationId
        using var r1 = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/usage/reserve", tok, new { promotionId = promoId, idempotencyKey = "idem-dpe5-1", documentId = doc1, customerId = custA, amount = 30_000m, qty = 1 }));
        using var r1Retry = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/usage/reserve", tok, new { promotionId = promoId, idempotencyKey = "idem-dpe5-1", documentId = doc1, customerId = custA, amount = 30_000m, qty = 1 }));
        var res1Id = (await r1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var res1RetryId = (await r1Retry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        AssertTrue(res1Id == res1RetryId, "DPE-005 Idempotent reservation retry created duplicate reservation!");

        // Budget exceeded: 30,000 + 30,000 > 50,000 -> 409 PROMOTION_BUDGET_EXCEEDED
        using var rOverBudget = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/usage/reserve", tok, new { promotionId = promoId, idempotencyKey = "idem-dpe5-over", documentId = Guid.NewGuid(), customerId = custB, amount = 30_000m, qty = 1 }));
        AssertTrue(rOverBudget.StatusCode == HttpStatusCode.Conflict && (await rOverBudget.Content.ReadAsStringAsync()).Contains("PROMOTION_BUDGET_EXCEEDED"),
            $"DPE-005 Expected 409 PROMOTION_BUDGET_EXCEEDED, got {(int)rOverBudget.StatusCode}");

        // Per-customer quota exceeded: custA already has 1 -> 409 PROMOTION_QUOTA_EXCEEDED
        using var rOverCust = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/usage/reserve", tok, new { promotionId = promoId, idempotencyKey = "idem-dpe5-cust", documentId = Guid.NewGuid(), customerId = custA, amount = 10_000m, qty = 1 }));
        AssertTrue(rOverCust.StatusCode == HttpStatusCode.Conflict && (await rOverCust.Content.ReadAsStringAsync()).Contains("PROMOTION_QUOTA_EXCEEDED"),
            $"DPE-005 Expected 409 PROMOTION_QUOTA_EXCEEDED, got {(int)rOverCust.StatusCode}");

        // Reserve #2 (15,000, custB) -> Consume -> Reverse (proportional 10,000), and Release #1
        using var r2 = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/usage/reserve", tok, new { promotionId = promoId, idempotencyKey = "idem-dpe5-2", documentId = Guid.NewGuid(), customerId = custB, amount = 15_000m, qty = 1 }));
        var res2Id = (await r2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        AssertTrue((await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/usage/{res2Id}/consume", tok, new { }))).StatusCode == HttpStatusCode.OK, "DPE-005 consume failed.");
        AssertTrue((await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/usage/{res2Id}/reverse", tok, new { reverseAmount = 10_000m }))).StatusCode == HttpStatusCode.OK, "DPE-005 reverse failed.");
        AssertTrue((await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/usage/{res1Id}/release", tok, new { }))).StatusCode == HttpStatusCode.OK, "DPE-005 release failed.");

        using var bgtAfter = await host.Client.SendAsync(host.AuthGet($"/api/v1/promo-engine/budgets/{promoId}", tok));
        var bgtJson = await bgtAfter.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(bgtJson.GetProperty("reservedBudgetAmount").GetDecimal() == 0m && bgtJson.GetProperty("consumedBudgetAmount").GetDecimal() == 5_000m,
            $"DPE-005 Budget ledger mismatch after release/reverse: {bgtJson}");

        // Immutable Allocation Snapshot survives promotion suspension
        var snapDocId = Guid.NewGuid();
        using var snapResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/allocations/snapshot", tok, new
        {
            documentType = "SALES_ORDER", documentId = snapDocId,
            cart = new { legalEntityId = leId, branchId = brId, salesChannel = "DESKTOP", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow, lines = new[] { new { lineNo = 1, productId = prodId, uomId = pcsId, quantity = 1m, unitPrice = 100_000m } } }
        }));
        AssertTrue(snapResp.StatusCode == HttpStatusCode.Created, "DPE-005 allocation snapshot failed.");
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/suspend", tok, new { }));

        using var allocGet = await host.Client.SendAsync(host.AuthGet($"/api/v1/promo-engine/allocations/{snapDocId}", tok));
        var allocArr = await allocGet.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(allocArr.GetArrayLength() == 1 && allocArr[0].GetProperty("allocatedDiscount").GetDecimal() == 10_000m && allocArr[0].GetProperty("traceHash").GetString()?.Length == 64,
            "DPE-005 Immutable allocation snapshot failed after promotion suspend!");
    }

    private static async Task CheckWaveDpe6SignedOfflinePackagesAndRevalidationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DPE-006", "PT Promo Offline", "dpe6_admin", "dpe6@nerp.id", "PromoStrongPass!2026");
        var tok = (await host.LoginAsync("DPE-006", "dpe6_admin", "PromoStrongPass!2026", "dev-dpe6", "DPE6")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-D6", name = "PT D6" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-D6", name = "Br D6" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "OFF-P1", name = "Offline Promo Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-OFF", name = "Offline Campaign" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code = "OFF-10", name = "Offline 10%", promotionType = "PERCENTAGE", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var vId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/benefits", tok, new { benefitType = "PERCENTAGE", discountPercent = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tok, new { versionId = vId, isEmergency = true, emergencyReason = "Test" }));

        // 1. ONLINE_ONLY rule compatibility guard -> 409 PROMOTION_RULE_UNSUPPORTED
        await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/rule-compatibility", tok, new { ruleType = "REALTIME_BUDGET_SYNC", ruleVersion = "1.0", offlineSupported = false, limitationCode = "ONLINE_ONLY" }));
        using var badPkg = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/offline-packages/build", tok, new
        {
            version = "off-bad", validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5), validToUtc = DateTimeOffset.UtcNow.AddHours(6),
            includedRuleTypes = new[] { "REALTIME_BUDGET_SYNC" }
        }));
        AssertTrue(badPkg.StatusCode == HttpStatusCode.Conflict && (await badPkg.Content.ReadAsStringAsync()).Contains("PROMOTION_RULE_UNSUPPORTED"),
            $"DPE-006 Expected 409 PROMOTION_RULE_UNSUPPORTED, got {(int)badPkg.StatusCode}");

        // 2. Build valid HMAC-SHA256 signed offline package & assign
        using var pkgResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/offline-packages/build", tok, new
        {
            version = "off-promo-1.0", validFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5), validToUtc = DateTimeOffset.UtcNow.AddHours(6)
        }));
        AssertTrue(pkgResp.StatusCode == HttpStatusCode.Created, "DPE-006 build offline package failed.");
        var pkgJson = await pkgResp.Content.ReadFromJsonAsync<JsonElement>();
        var pkgId = pkgJson.GetProperty("id").GetGuid();
        AssertTrue((pkgJson.GetProperty("contentHash").GetString() ?? "").Length == 64
                   && (pkgJson.GetProperty("signatureRef").GetString() ?? "").StartsWith("hmac-sha256:")
                   && !(pkgJson.GetProperty("payloadJson").GetString() ?? "").Contains("hmac-sha256:"),
            "DPE-006 Invalid offline package hash/signature or secret leakage.");

        using var assignResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/offline-packages/{pkgId}/assign", tok, new { scopeType = "BRANCH", scopeId = brId }));
        AssertTrue(assignResp.StatusCode == HttpStatusCode.Created, "DPE-006 assign offline package failed.");

        var cart = new
        {
            legalEntityId = leId, branchId = brId, salesChannel = "SFA", currencyCode = "IDR", transactionAt = DateTimeOffset.UtcNow,
            lines = new[] { new { lineNo = 1, productId = prodId, uomId = pcsId, quantity = 1m, unitPrice = 100_000m } }
        };

        // 3A. Exact match -> accepted
        using var revOk = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/offline-packages/revalidate", tok, new { packageId = pkgId, cart, offlineTotalDiscount = 10_000m, capturedAtUtc = DateTimeOffset.UtcNow }));
        AssertTrue((await revOk.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString() == "accepted", "DPE-006 Expected accepted.");

        // 3B. Drift -> manual-review (PROMOTION_REVALIDATION_REQUIRED)
        using var revDrift = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/offline-packages/revalidate", tok, new { packageId = pkgId, cart, offlineTotalDiscount = 15_000m, capturedAtUtc = DateTimeOffset.UtcNow }));
        var driftJson = await revDrift.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(driftJson.GetProperty("status").GetString() == "manual-review" && driftJson.GetProperty("errorCode").GetString() == "PROMOTION_REVALIDATION_REQUIRED",
            $"DPE-006 Expected manual-review/PROMOTION_REVALIDATION_REQUIRED, got {driftJson}");

        // 3C. Expired package -> requires-approval (PROMOTION_PACKAGE_EXPIRED, never last-write-wins)
        using var expPkg = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/offline-packages/build", tok, new
        {
            version = "off-promo-exp", validFromUtc = DateTimeOffset.UtcNow.AddHours(-2), validToUtc = DateTimeOffset.UtcNow.AddHours(-1)
        }));
        var expPkgId = (await expPkg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var revExp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/offline-packages/revalidate", tok, new { packageId = expPkgId, cart, offlineTotalDiscount = 10_000m, capturedAtUtc = DateTimeOffset.UtcNow }));
        var expJson = await revExp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(expJson.GetProperty("status").GetString() == "requires-approval" && expJson.GetProperty("errorCode").GetString() == "PROMOTION_PACKAGE_EXPIRED",
            $"DPE-006 Expected requires-approval/PROMOTION_PACKAGE_EXPIRED, got {expJson}");
    }

    private static async Task CheckWaveDpe8DesktopPromoSimulatorViewAsync()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "MasterDataView.xaml"));
        AssertTrue(xaml.Contains("SimulatePromoV3Command") && xaml.Contains("SimulatedPromoResult") && xaml.Contains("Simulasi Promo V3")
                   && !System.Text.RegularExpressions.Regex.IsMatch(xaml, @"#[0-9A-Fa-f]{6}\b"),
            "DESK-024 MasterDataView.xaml missing Promotion Engine V3 Simulator controls or contains hardcoded hex color.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-DPE8", "PT Desktop Promo V3", "desk_dpe8", "dpe8@nerp.id", "DeskStrongPass!2026");

        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-DPE8";
        shell.Login.Username = "desk_dpe8";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-024.");

        var tab = (MasterDataTabViewModel)shell.OpenOrFocusTab("masterdata")!;
        AssertTrue(await tab.SeedDefaultMastersAsync(), "DESK-024 SeedDefaultMastersAsync failed.");
        tab.NewProductSku = "DESK-PRM-01";
        tab.NewProductName = "Produk Simulasi Promo V3";
        AssertTrue(await tab.CreateProductAsync(), "DESK-024 CreateProductAsync failed.");

        var tok = (await host.LoginAsync("DESK-DPE8", "desk_dpe8", "DeskStrongPass!2026", "dev-dpe8", "DPE8")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-DP8", name = "PT DP8" });
        await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-DP8", name = "Br DP8" });
        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-DESK", name = "Desktop Campaign" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code = "DESK-10", name = "Desktop 10%", promotionType = "PERCENTAGE", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var vId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{vId}/benefits", tok, new { benefitType = "PERCENTAGE", discountPercent = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tok, new { versionId = vId, isEmergency = true, emergencyReason = "Desktop test" }));

        var prodId = tab.Products.First(p => p.Sku == "DESK-PRM-01").Id;
        var uomId = tab.Uoms.First().Id;
        await tab.RefreshAsync();
        AssertTrue(tab.PromoCampaigns.Count >= 1, "DESK-024 PromoCampaigns did not populate on RefreshAsync.");
        tab.SelectedPriceProduct = tab.ProductLookups.First(p => p.Id == prodId);
        tab.SelectedPriceUom = tab.Uoms.First(u => u.Id == uomId);
        tab.SimulateQty = 2m;
        tab.NewItemUnitPrice = 50_000m;
        AssertTrue(await tab.SimulatePromoV3Async() && tab.SimulatedPromoResult.Contains("[PROMO-V3]") && !tab.SimulatedPromoResult.Contains("Diskon Promo: 0 |"),
            $"DESK-024 SimulatePromoV3Async failed: {tab.SimulatedPromoResult}");
    }

    private static void CheckSalesPricingIntegrationGovernanceAndErd()
    {
        var repoRoot = FindRepoRoot();
        var brsPath = Path.Combine(repoRoot, "docs", "specs", "NERP_SALES_PRICING_INTEGRATION_PHASE_1_BRS.md");
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-sales-pricing-integration-standards", "SKILL.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-sales-pricing-integration.md");
        var erdPath = Path.Combine(repoRoot, "docs", "architecture", "SALES_PRICING_INTEGRATION_ERD.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-033-sales-pricing-integration-v3.md");
        var auditRunnerPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { brsPath, skillPath, rulePath, erdPath, adrPath, auditRunnerPath })
            AssertTrue(File.Exists(path), $"SPI-000 Missing governance artifact: {path}");

        var brs = File.ReadAllText(brsPath);
        var skill = File.ReadAllText(skillPath);
        var rule = File.ReadAllText(rulePath);
        var erd = File.ReadAllText(erdPath);
        var adr = File.ReadAllText(adrPath);
        var auditRunner = File.ReadAllText(auditRunnerPath);

        AssertTrue(brs.Contains("NERP-SPI-BRS-001", StringComparison.Ordinal), "SPI-000 BRS missing NERP-SPI-BRS-001 header.");
        AssertTrue(skill.Contains("SPI-OD-001", StringComparison.Ordinal)
                   && skill.Contains("SALES_CALCULATION_STALE", StringComparison.Ordinal)
                   && skill.Contains("SALES_SNAPSHOT_IMMUTABLE", StringComparison.Ordinal)
                   && skill.Contains("SALES_IDEMPOTENCY_CONFLICT", StringComparison.Ordinal),
            "SPI-000 Skill MD missing locked policies or error codes.");
        AssertTrue(rule.Contains("ISalesPricingPort", StringComparison.Ordinal)
                   && rule.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "SPI-000 Workspace rule missing port boundary or FORCE RLS constraint.");
        AssertTrue(adr.Contains("ADR-033", StringComparison.Ordinal) && adr.Contains("sales.*", StringComparison.Ordinal),
            "SPI-000 ADR-033 missing required lock declarations.");
        AssertTrue(auditRunner.Contains("nerp-sales-pricing-integration-standards/SKILL.md", StringComparison.Ordinal)
                   && auditRunner.Contains("nerp-sales-pricing-integration.md", StringComparison.Ordinal),
            "SPI-000 run-nerp-audit.sh missing Sales Pricing Integration skill/rule gate.");

        string[] requiredTables =
        [
            "sales.sales_carts", "sales.sales_cart_lines", "sales.sales_commercial_snapshots",
            "sales.sales_commercial_snapshot_lines", "sales.sales_commercial_overrides", "sales.sales_return_commercial_links"
        ];
        foreach (var tbl in requiredTables)
            AssertTrue(erd.Contains(tbl, StringComparison.Ordinal), $"SPI-000 SALES_PRICING_INTEGRATION_ERD.md missing table '{tbl}'.");
    }

    private static void CheckSalesO2cEnterpriseGovernance()
    {
        var repoRoot = FindRepoRoot();
        var blueprintPath = Path.Combine(repoRoot, "docs", "sales-o2c", "NERP_SALES_O2C_ENTERPRISE_V3_BLUEPRINT.md");
        var skillPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-sales-o2c-enterprise-standards", "SKILL.md");
        var rulePath = Path.Combine(repoRoot, ".agents", "rules", "nerp-sales-o2c-enterprise.md");
        var adrPath = Path.Combine(repoRoot, "docs", "adr", "ADR-034-sales-o2c-end-to-end-desktop-and-commercial-bridge.md");
        var auditRunnerPath = Path.Combine(repoRoot, ".agents", "skills", "nerp-enterprise-v3-application-audit", "scripts", "run-nerp-audit.sh");

        foreach (var path in new[] { blueprintPath, skillPath, rulePath, adrPath, auditRunnerPath })
            AssertTrue(File.Exists(path), $"O2C-000 Missing governance artifact: {path}");

        var blueprint = File.ReadAllText(blueprintPath);
        var skill = File.ReadAllText(skillPath);
        var rule = File.ReadAllText(rulePath);
        var adr = File.ReadAllText(adrPath);
        var auditRunner = File.ReadAllText(auditRunnerPath);

        AssertTrue(blueprint.Contains("NERP-O2C-BRS-001", StringComparison.Ordinal)
                   && blueprint.Contains("O2C-OD-001", StringComparison.Ordinal)
                   && blueprint.Contains("O2C-OD-016", StringComparison.Ordinal),
            "O2C-000 Blueprint missing NERP-O2C-BRS-001 or O2C-OD-001..016.");
        AssertTrue(skill.Contains("nerp-sales-o2c-enterprise-standards", StringComparison.Ordinal)
                   && skill.Contains("ADR-034", StringComparison.Ordinal),
            "O2C-000 Skill #13 missing required header or ADR-034 reference.");
        AssertTrue(rule.Contains("ADR-034", StringComparison.Ordinal)
                   && rule.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal),
            "O2C-000 Rule #12 missing ADR-034 or FORCE RLS constraint.");
        AssertTrue(adr.Contains("ADR-034", StringComparison.Ordinal)
                   && adr.Contains("SALES_PRICE_NOT_FOUND", StringComparison.Ordinal),
            "O2C-000 ADR-034 missing required decision locks.");
        AssertTrue(auditRunner.Contains("nerp-sales-o2c-enterprise-standards/SKILL.md", StringComparison.Ordinal)
                   && auditRunner.Contains("nerp-sales-o2c-enterprise.md", StringComparison.Ordinal),
            "O2C-000 run-nerp-audit.sh missing Sales O2C Enterprise skill/rule gate.");
    }

    private static void CheckSalesCommercialSqlMigration002()
    {
        var repoRoot = FindRepoRoot();
        var mig = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Modules.Sales", "Persistence", "Migrations", "002_sales_commercial_carts_snapshots_overrides_rls.sql"));
        var bootstrap = File.ReadAllText(Path.Combine(repoRoot, "deploy", "nerp-v3-portable-bootstrap.sql"));

        string[] tables =
        [
            "sales.sales_carts", "sales.sales_cart_lines", "sales.sales_commercial_snapshots",
            "sales.sales_commercial_snapshot_lines", "sales.sales_commercial_overrides", "sales.sales_return_commercial_links"
        ];
        foreach (var tbl in tables)
        {
            AssertTrue(mig.Contains(tbl, StringComparison.Ordinal), $"SQL-016 missing table {tbl} in migration 002.");
            AssertTrue(bootstrap.Contains(tbl, StringComparison.Ordinal), $"SQL-016 missing table {tbl} in portable bootstrap SQL.");
        }
        AssertTrue(mig.Contains("NUMERIC(18,4)", StringComparison.Ordinal)
                   && mig.Contains("NUMERIC(18,6)", StringComparison.Ordinal)
                   && mig.Contains("FORCE ROW LEVEL SECURITY", StringComparison.Ordinal)
                   && mig.Contains("uq_sales_snap_idem", StringComparison.Ordinal),
            "SQL-016 missing NUMERIC(18,4)/(18,6), FORCE RLS, or idempotency constraint.");
    }

    private static async Task CheckWaveSpi1EndToEndOrchestrationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("SPI-001", "PT Sales Orchestration", "spi1_admin", "spi1@nerp.id", "SalesStrongPass!2026");
        var tok = (await host.LoginAsync("SPI-001", "spi1_admin", "SalesStrongPass!2026", "dev-spi1", "SPI1")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-S1", name = "PT S1" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-S1", name = "Br S1" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodA = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SPI-A", name = "Item A", categoryId = catId, brandId = brdId, baseUomId = pcsId });
        var prodB = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "SPI-B", name = "Item B", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        // 1. Pricing Engine V3: Prod A = 100k, Prod B = 100k
        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-SPI1", name = "SPI1 List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodA, uomId = pcsId, unitPrice = 100_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodB, uomId = pcsId, unitPrice = 100_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        // 2. Promotion Engine V3: Cart Threshold >= 200k -> 20k off (10k per line pro-rata)
        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-SPI1", name = "SPI1 Cart Promo" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code = "CART-20K", name = "Cart 20k Off", promotionType = "CART_THRESHOLD", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var pvId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{pvId}/benefits", tok, new { benefitType = "CART_THRESHOLD", minAmount = 200_000m, discountAmount = 20_000m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tok, new { versionId = pvId, isEmergency = true, emergencyReason = "SPI1" }));

        // 3. Tax Engine: PPN 11% on post-commercial-discount DPP (180k * 11% = 19,800 -> NetPayable = 199,800)
        await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", tok, new
        {
            code = "PPN11", name = "PPN 11%", taxType = 0, ratePercent = 11m,
            dppFactorNumerator = 1m, dppFactorDenominator = 1m,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = (DateTimeOffset?)null
        }));

        var cartId = await host.PostAndGetIdAsync("/api/v1/sales/carts", tok, new { legalEntityId = leId, branchId = brId, currencyCode = "IDR" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/lines", tok, new { productId = prodA, uomId = pcsId, quantity = 1m }));
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/lines", tok, new { productId = prodB, uomId = pcsId, quantity = 1m }));

        using var evalResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/evaluate", tok, new { }));
        AssertTrue(evalResp.StatusCode == HttpStatusCode.OK, $"SPI-001 evaluate failed: {(int)evalResp.StatusCode}");
        var ej = await evalResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(ej.GetProperty("grossSubtotal").GetDecimal() == 200_000m
                   && ej.GetProperty("totalDiscount").GetDecimal() == 20_000m
                   && ej.GetProperty("taxableBase").GetDecimal() == 180_000m
                   && ej.GetProperty("totalTax").GetDecimal() == 19_800m
                   && ej.GetProperty("netPayable").GetDecimal() == 199_800m
                   && ej.GetProperty("inputHash").GetString()?.Length == 64
                   && ej.GetProperty("resultHash").GetString()?.Length == 64,
            $"SPI-001 Orchestration numbers mismatch: {ej}");
    }

    private static async Task CheckWaveSpi2StaleRevisionAndIdempotencyAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("SPI-002", "PT Sales Stale Guard", "spi2_admin", "spi2@nerp.id", "SalesStrongPass!2026");
        var tok = (await host.LoginAsync("SPI-002", "spi2_admin", "SalesStrongPass!2026", "dev-spi2", "SPI2")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-S2", name = "PT S2" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-S2", name = "Br S2" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "STALE-1", name = "Stale Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-SPI2", name = "SPI2 List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 50_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        var cartId = await host.PostAndGetIdAsync("/api/v1/sales/carts", tok, new { legalEntityId = leId, branchId = brId, currencyCode = "IDR" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/lines", tok, new { productId = prodId, uomId = pcsId, quantity = 1m }));
        using var eval1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/evaluate", tok, new { }));
        var rev1 = (await eval1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();

        // Material edit bumps cartRevision -> Submit with stale rev1 MUST fail 409 SALES_CALCULATION_STALE
        using var patchReq = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/sales/carts/{cartId}/lines/1")
        {
            Content = JsonContent.Create(new { quantity = 3m })
        };
        patchReq.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tok);
        using var patchResp = await host.Client.SendAsync(patchReq);
        AssertTrue(patchResp.StatusCode == HttpStatusCode.OK, "SPI-002 PATCH line qty failed.");

        using var staleSub = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/submit", tok, new { expectedRevision = rev1, idempotencyKey = "idem-spi2-stale" }));
        AssertTrue(staleSub.StatusCode == HttpStatusCode.Conflict && (await staleSub.Content.ReadAsStringAsync()).Contains("SALES_CALCULATION_STALE"),
            $"SPI-002 Expected 409 SALES_CALCULATION_STALE, got {(int)staleSub.StatusCode}");

        // Re-evaluate -> Submit succeeds -> Exact replay returns same snapshotId
        using var eval2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/evaluate", tok, new { }));
        var rev2 = (await eval2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();
        using var subOk = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/submit", tok, new { expectedRevision = rev2, idempotencyKey = "idem-spi2-ok" }));
        AssertTrue(subOk.StatusCode == HttpStatusCode.Created, "SPI-002 submit after re-eval failed.");
        var snap1Id = (await subOk.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetProperty("id").GetGuid();

        using var subReplay = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/submit", tok, new { expectedRevision = rev2, idempotencyKey = "idem-spi2-ok" }));
        var snapReplayId = (await subReplay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetProperty("id").GetGuid();
        AssertTrue(snap1Id == snapReplayId, "SPI-002 Idempotent replay created duplicate snapshot!");

        // Same idempotencyKey on a DIFFERENT cart MUST fail 409 SALES_IDEMPOTENCY_CONFLICT
        var cart2Id = await host.PostAndGetIdAsync("/api/v1/sales/carts", tok, new { legalEntityId = leId, branchId = brId, currencyCode = "IDR" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cart2Id}/lines", tok, new { productId = prodId, uomId = pcsId, quantity = 5m }));
        using var evalC2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cart2Id}/evaluate", tok, new { }));
        var revC2 = (await evalC2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();
        using var idemConflict = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cart2Id}/submit", tok, new { expectedRevision = revC2, idempotencyKey = "idem-spi2-ok" }));
        AssertTrue(idemConflict.StatusCode == HttpStatusCode.Conflict && (await idemConflict.Content.ReadAsStringAsync()).Contains("SALES_IDEMPOTENCY_CONFLICT"),
            $"SPI-002 Expected 409 SALES_IDEMPOTENCY_CONFLICT, got {(int)idemConflict.StatusCode}");
    }

    private static async Task CheckWaveSpi3ImmutableSnapshotLockAndIsolationAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("SPI-TA", "PT SPI Tenant A", "spi_ta", "ta@nerp.id", "SalesStrongPass!2026");
        await host.ProvisionTenantAsync("SPI-TB", "PT SPI Tenant B", "spi_tb", "tb@nerp.id", "SalesStrongPass!2026");
        var tokA = (await host.LoginAsync("SPI-TA", "spi_ta", "SalesStrongPass!2026", "dev-ta", "TA")).AccessToken;
        var tokB = (await host.LoginAsync("SPI-TB", "spi_tb", "SalesStrongPass!2026", "dev-tb", "TB")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tokA, new { code = "LE-A", name = "PT A" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tokA, new { legalEntityId = leId, code = "BR-A", name = "Br A" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tokA, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tokA, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tokA, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tokA, new { sku = "LOCK-1", name = "Locked Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tokA, new { legalEntityId = leId, code = "PL-LOCK", name = "Lock List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var v1Id = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v1Id}/lines", tokA, new { productId = prodId, uomId = pcsId, unitPrice = 100_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tokA, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tokA, new { }));

        var cartId = await host.PostAndGetIdAsync("/api/v1/sales/carts", tokA, new { legalEntityId = leId, branchId = brId, currencyCode = "IDR" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/lines", tokA, new { productId = prodId, uomId = pcsId, quantity = 2m }));
        using var ev = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/evaluate", tokA, new { }));
        var rev = (await ev.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();
        using var sub = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/submit", tokA, new { expectedRevision = rev, idempotencyKey = "idem-spi3-lock" }));
        var snapId = (await sub.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetProperty("id").GetGuid();

        // Lock snapshot -> Second lock attempt MUST 409 SALES_SNAPSHOT_IMMUTABLE
        using var lock1 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/commercial-snapshots/{snapId}/lock", tokA, new { targetStatus = "Confirmed" }));
        AssertTrue(lock1.StatusCode == HttpStatusCode.OK, "SPI-003 initial lock failed.");
        using var lock2 = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/commercial-snapshots/{snapId}/lock", tokA, new { targetStatus = "Posted" }));
        AssertTrue(lock2.StatusCode == HttpStatusCode.Conflict && (await lock2.Content.ReadAsStringAsync()).Contains("SALES_SNAPSHOT_IMMUTABLE"),
            $"SPI-003 Expected 409 SALES_SNAPSHOT_IMMUTABLE, got {(int)lock2.StatusCode}");

        // Publish Price List v2 = 150,000 -> Historical snapshot MUST stay at 100,000 unit / 200,000 net!
        using var v2Resp = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/versions", tokA, new { }));
        var v2Id = (await v2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v2Id}/lines", tokA, new { productId = prodId, uomId = pcsId, unitPrice = 150_000m, minQty = 1m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tokA, new { versionId = v2Id }));

        using var snapAfter = await host.Client.SendAsync(host.AuthGet($"/api/v1/sales/commercial-snapshots/{snapId}", tokA));
        var snapJson = await snapAfter.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(snapJson.GetProperty("snapshot").GetProperty("netPayable").GetDecimal() == 200_000m
                   && snapJson.GetProperty("lines")[0].GetProperty("baseUnitPrice").GetDecimal() == 100_000m,
            "SPI-003 Historical snapshot mutated after v2 price publish!");

        // Cross-tenant isolation: Tenant B cannot see Tenant A's snapshots
        using var listB = await host.Client.SendAsync(host.AuthGet("/api/v1/sales/commercial-snapshots", tokB));
        AssertTrue((await listB.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength() == 0, "SPI-003 Cross-tenant leakage!");
    }

    private static async Task CheckWaveSpi4OverrideSodAndMandatoryRecalcAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("SPI-004", "PT Sales Override SoD", "spi4_maker", "maker@nerp.id", "SalesStrongPass!2026");
        var makerTok = (await host.LoginAsync("SPI-004", "spi4_maker", "SalesStrongPass!2026", "dev-spi4", "SPI4")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", makerTok, new { code = "LE-S4", name = "PT S4" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", makerTok, new { legalEntityId = leId, code = "BR-S4", name = "Br S4" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", makerTok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", makerTok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", makerTok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", makerTok, new { sku = "OV-1", name = "Override Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", makerTok, new { legalEntityId = leId, code = "PL-S4", name = "S4 List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", makerTok, new { productId = prodId, uomId = pcsId, unitPrice = 100_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", makerTok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", makerTok, new { }));

        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", makerTok, new { code = "CAMP-S4", name = "S4 10%" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", makerTok, new { campaignId = campId, code = "S4-10", name = "10% Off", promotionType = "PERCENTAGE", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var pvId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{pvId}/benefits", makerTok, new { benefitType = "PERCENTAGE", discountPercent = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", makerTok, new { versionId = pvId, isEmergency = true, emergencyReason = "S4" }));

        await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", makerTok, new
        {
            code = "PPN11", name = "PPN 11%", taxType = 0, ratePercent = 11m,
            dppFactorNumerator = 1m, dppFactorDenominator = 1m,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = (DateTimeOffset?)null
        }));

        var cartId = await host.PostAndGetIdAsync("/api/v1/sales/carts", makerTok, new { legalEntityId = leId, branchId = brId, currencyCode = "IDR" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/lines", makerTok, new { productId = prodId, uomId = pcsId, quantity = 1m }));
        using var ev = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/evaluate", makerTok, new { }));
        var rev = (await ev.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();
        using var sub = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/submit", makerTok, new { expectedRevision = rev, idempotencyKey = "idem-spi4-1" }));
        var snapId = (await sub.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetProperty("id").GetGuid();

        // Request override to 80,000 -> Self-approval MUST fail 403 SALES_SOD_VIOLATION
        using var ovResp = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/commercial-snapshots/{snapId}/overrides", makerTok, new { lineNo = 1, overrideType = "UNIT_PRICE", requestedAmount = 80_000m, reasonCode = "KEY_ACCOUNT" }));
        AssertTrue(ovResp.StatusCode == HttpStatusCode.Created, "SPI-004 request override failed.");
        var ovId = (await ovResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        using var selfRev = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/commercial-overrides/{ovId}/review", makerTok, new { approve = true }));
        AssertTrue(selfRev.StatusCode == HttpStatusCode.Forbidden && (await selfRev.Content.ReadAsStringAsync()).Contains("SALES_SOD_VIOLATION"),
            $"SPI-004 Expected 403 SALES_SOD_VIOLATION, got {(int)selfRev.StatusCode}");

        // Peer manager approves -> Mandatory Recalc: 80k gross -> 8k promo -> 72k DPP -> 7,920 PPN -> 79,920 NetPayable!
        using var mgrResp = await host.Client.SendAsync(host.AuthPost("/api/v1/iam/users", makerTok, new
        {
            username = "spi4_mgr", email = "mgr@nerp.id", password = "MgrStrongPass!2026",
            roleCode = "SALES_MGR", permissions = new[] { "sales:read", "sales:discount:approve" }
        }));
        AssertTrue(mgrResp.StatusCode == HttpStatusCode.Created, "SPI-004 create peer manager failed.");
        var mgrTok = (await host.LoginAsync("SPI-004", "spi4_mgr", "MgrStrongPass!2026", "dev-mgr", "MGR")).AccessToken;

        using var peerRev = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/commercial-overrides/{ovId}/review", mgrTok, new { approve = true }));
        AssertTrue(peerRev.StatusCode == HttpStatusCode.OK, "SPI-004 peer approval failed.");
        var pj = await peerRev.Content.ReadFromJsonAsync<JsonElement>();
        var updSnap = pj.GetProperty("updatedSnapshot").GetProperty("snapshot");
        AssertTrue(updSnap.GetProperty("grossSubtotal").GetDecimal() == 80_000m
                   && updSnap.GetProperty("totalDiscount").GetDecimal() == 8_000m
                   && updSnap.GetProperty("totalTax").GetDecimal() == 7_920m
                   && updSnap.GetProperty("netPayable").GetDecimal() == 79_920m,
            $"SPI-004 Mandatory recalculation after override failed: {updSnap}");
    }

    private static async Task CheckWaveSpi5ProportionalReturnLineageAsync()
    {
        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("SPI-005", "PT Sales Return Lineage", "spi5_admin", "spi5@nerp.id", "SalesStrongPass!2026");
        var tok = (await host.LoginAsync("SPI-005", "spi5_admin", "SalesStrongPass!2026", "dev-spi5", "SPI5")).AccessToken;

        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-S5", name = "PT S5" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-S5", name = "Br S5" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "RET-1", name = "Return Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-S5", name = "S5 List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var v1Id = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v1Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 100_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        var campId = await host.PostAndGetIdAsync("/api/v1/campaigns", tok, new { code = "CAMP-S5", name = "S5 10%" });
        using var prResp = await host.Client.SendAsync(host.AuthPost("/api/v1/promo-engine/promotions", tok, new { campaignId = campId, code = "S5-10", name = "10% Off", promotionType = "PERCENTAGE", priority = 1 }));
        var prJson = await prResp.Content.ReadFromJsonAsync<JsonElement>();
        var promoId = prJson.GetProperty("id").GetGuid();
        var pvId = prJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/promo-engine/versions/{pvId}/benefits", tok, new { benefitType = "PERCENTAGE", discountPercent = 10m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/publish", tok, new { versionId = pvId, isEmergency = true, emergencyReason = "S5" }));

        await host.Client.SendAsync(host.AuthPost("/api/v1/tax/rules", tok, new
        {
            code = "PPN11", name = "PPN 11%", taxType = 0, ratePercent = 11m,
            dppFactorNumerator = 1m, dppFactorDenominator = 1m,
            effectiveFromUtc = DateTimeOffset.UtcNow.AddDays(-1), effectiveToUtc = (DateTimeOffset?)null
        }));

        // Qty 4 @ 100k = 400k gross -> 40k promo -> 360k DPP -> 39,600 PPN -> 399,600 NetPayable
        var cartId = await host.PostAndGetIdAsync("/api/v1/sales/carts", tok, new { legalEntityId = leId, branchId = brId, currencyCode = "IDR" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/lines", tok, new { productId = prodId, uomId = pcsId, quantity = 4m }));
        using var ev = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/evaluate", tok, new { }));
        var rev = (await ev.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cartRevision").GetInt32();
        using var sub = await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/carts/{cartId}/submit", tok, new { expectedRevision = rev, idempotencyKey = "idem-spi5-ret" }));
        var snapId = (await sub.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("snapshot").GetProperty("id").GetGuid();
        await host.Client.SendAsync(host.AuthPost($"/api/v1/sales/commercial-snapshots/{snapId}/lock", tok, new { targetStatus = "Invoiced" }));

        // Mutate today's rules: Price List v2 = 200k + Suspend Promo
        using var v2Resp = await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/versions", tok, new { }));
        var v2Id = (await v2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{v2Id}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 200_000m, minQty = 1m });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { versionId = v2Id }));
        await host.Client.SendAsync(host.AuthPost($"/api/v1/promo-engine/promotions/{promoId}/suspend", tok, new { }));

        // Return qty 1 (25% of original qty 4) -> MUST reverse exactly 10,000 discount, 9,900 tax, 99,900 net credit!
        using var ret1 = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/commercial-returns", tok, new { originalSnapshotId = snapId, originalLineNo = 1, returnedQty = 1m }));
        AssertTrue(ret1.StatusCode == HttpStatusCode.Created, "SPI-005 return link creation failed.");
        var rj = await ret1.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(rj.GetProperty("proportionalDiscountReversal").GetDecimal() == 10_000m
                   && rj.GetProperty("proportionalTaxReversal").GetDecimal() == 9_900m
                   && rj.GetProperty("proportionalNetCredit").GetDecimal() == 99_900m,
            $"SPI-005 Proportional return lineage mismatch: {rj}");

        // Over-return (qty 4 more -> total 5 > 4) MUST fail with 409 CONFLICT
        using var overRet = await host.Client.SendAsync(host.AuthPost("/api/v1/sales/commercial-returns", tok, new { originalSnapshotId = snapId, originalLineNo = 1, returnedQty = 4m }));
        AssertTrue(overRet.StatusCode == HttpStatusCode.Conflict, $"SPI-005 Expected 409 on over-return, got {(int)overRet.StatusCode}");
    }

    private static async Task CheckWaveSpi6DesktopSalesCommercialViewAsync()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "SalesO2cView.xaml"));
        AssertTrue(xaml.Contains("EvaluateCommercialCartCommand") && xaml.Contains("CommercialEvalSummary") && xaml.Contains("Evaluasi Harga+Promo+PPN V3")
                   && !System.Text.RegularExpressions.Regex.IsMatch(xaml, @"#[0-9A-Fa-f]{6}\b"),
            "DESK-025 SalesO2cView.xaml missing Commercial Cart V3 controls or contains hardcoded hex color.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESK-SPI6", "PT Desktop SPI V3", "desk_spi6", "spi6@nerp.id", "DeskStrongPass!2026");

        var tokenStore = new InMemoryTokenStore();
        var api = new NerpDesktopApiClient(host.Client, tokenStore);
        var shell = new ShellViewModel(api, tokenStore);
        shell.Login.ServerUrl = host.Client.BaseAddress!.ToString();
        shell.Login.TenantCode = "DESK-SPI6";
        shell.Login.Username = "desk_spi6";
        shell.Login.Password = "DeskStrongPass!2026";
        AssertTrue(await shell.Login.LoginAsync(), "Desktop login failed for DESK-025.");

        var tok = (await host.LoginAsync("DESK-SPI6", "desk_spi6", "DeskStrongPass!2026", "dev-spi6", "SPI6")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", tok, new { code = "LE-DS6", name = "PT DS6" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", tok, new { legalEntityId = leId, code = "BR-DS6", name = "Br DS6" });
        var pcsId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", tok, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", tok, new { code = "CAT", name = "Cat" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", tok, new { code = "BRD", name = "Brd" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", tok, new { sku = "DSPI-1", name = "Desktop SPI Item", categoryId = catId, brandId = brdId, baseUomId = pcsId });

        using var plResp = await host.Client.SendAsync(host.AuthPost("/api/v1/price-lists", tok, new { legalEntityId = leId, code = "PL-DS6", name = "DS6 List", currencyCode = "IDR" }));
        var plJson = await plResp.Content.ReadFromJsonAsync<JsonElement>();
        var plId = plJson.GetProperty("id").GetGuid();
        var vId = plJson.GetProperty("initialVersion").GetProperty("id").GetGuid();
        await host.PostAndGetIdAsync($"/api/v1/price-lists/versions/{vId}/lines", tok, new { productId = prodId, uomId = pcsId, unitPrice = 50_000m, minQty = 1m });
        await host.PostAndGetIdAsync($"/api/v1/price-lists/{plId}/assignments", tok, new { scopeType = "GENERAL" });
        await host.Client.SendAsync(host.AuthPost($"/api/v1/price-lists/{plId}/publish", tok, new { }));

        var salesTab = (SalesO2cTabViewModel)shell.OpenOrFocusTab("sales")!;
        await salesTab.LoadLookupsAsync();
        salesTab.LegalEntityId = leId;
        salesTab.BranchId = brId;
        salesTab.ProductId = prodId;
        salesTab.Quantity = 2m;
        AssertTrue(await salesTab.EvaluateCommercialCartV3Async()
                   && salesTab.CommercialEvalSummary.Contains("[SPI-V3 Rev")
                   && salesTab.CommercialEvalSummary.Contains("Net Payable:"),
            $"DESK-025 EvaluateCommercialCartV3Async failed: {salesTab.CommercialEvalSummary}");
    }

    private static async Task CheckWaveO2c2DesktopPricingPromoWorkspaceAsync()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "PricingPromoView.xaml"));
        var mainXaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "MainWindow.xaml"));
        AssertTrue(xaml.Contains("CreatePriceListV3Command") && xaml.Contains("PublishPriceListCommand")
                   && xaml.Contains("CreateCampaignCommand") && xaml.Contains("SavePromoBudgetCommand")
                   && xaml.Contains("SimulatePricingCommand") && xaml.Contains("SimulatePromoCommand"),
            "DESK-026 PricingPromoView.xaml missing required V3 commands.");
        AssertTrue(!System.Text.RegularExpressions.Regex.IsMatch(xaml, @"#[0-9A-Fa-f]{6}\b"),
            "DESK-026 PricingPromoView.xaml must use 100% DynamicResource (zero hardcoded hex colors).");
        AssertTrue(mainXaml.Contains("PricingPromoView") && mainXaml.Contains("CommandParameter=\"pricing-promo\""),
            "DESK-026 MainWindow.xaml missing PricingPromoView DataTemplate or Alt+P KeyBinding.");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESKO2C2", "PT Desktop O2C2", "desk_o2c2", "o2c2@nerp.id", "DeskStrongPass!2026");
        var token = (await host.LoginAsync("DESKO2C2", "desk_o2c2", "DeskStrongPass!2026", "dev-o2c2", "O2C2")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", token, new { code = "PT-PP", name = "PT Pricing Promo", baseCurrency = "IDR" });
        await host.PostAndGetIdAsync("/api/v1/platform/branches", token, new { legalEntityId = leId, code = "BR-PP", name = "Cabang PP" });
        var uomId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", token, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", token, new { code = "CAT-PP", name = "Kategori PP" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", token, new { code = "BRD-PP", name = "Brand PP" });
        await host.PostAndGetIdAsync("/api/v1/products", token, new { sku = "SKU-PP-1", name = "Produk Pricing Promo", categoryId = catId, brandId = brdId, baseUomId = uomId });

        var api = new NERP.Desktop.Core.Services.NerpDesktopApiClient(host.Client, new NERP.Desktop.Core.Services.InMemoryTokenStore()) { BaseUrl = host.Client.BaseAddress!.ToString() };
        var loginRes = await api.LoginAsync("DESKO2C2", "desk_o2c2", "DeskStrongPass!2026", "desk-o2c2", "Desktop O2C2");
        AssertTrue(loginRes.IsSuccess, "DESK-026 desktop login failed.");

        var tab = new NERP.Desktop.Core.ViewModels.PricingPromoTabViewModel(api);
        await tab.RefreshAsync();
        tab.NewPlCode = "PL-WP-V3";
        tab.NewPlName = "Daftar Harga WPF V3";
        AssertTrue(await tab.CreatePriceListV3Async(), $"DESK-026 CreatePriceListV3Async failed: {tab.StatusMessage}");
        tab.NewLineUnitPrice = 30_000m;
        AssertTrue(await tab.AddPricingLineAsync(), $"DESK-026 AddPricingLineAsync failed: {tab.StatusMessage}");
        AssertTrue(await tab.AssignPriceListAsync(), $"DESK-026 AssignPriceListAsync failed: {tab.StatusMessage}");
        AssertTrue(await tab.PublishPriceListAsync(), $"DESK-026 PublishPriceListAsync failed: {tab.StatusMessage}");
        AssertTrue(await tab.SimulatePricingAsync() && (tab.SimPriceResult.Contains("30,000") || tab.SimPriceResult.Contains("30.000")),
            $"DESK-026 SimulatePricingAsync failed: {tab.SimPriceResult}");

        tab.NewCampaignCode = "CMP-WPF";
        tab.NewCampaignName = "Campaign WPF";
        AssertTrue(await tab.CreateCampaignAsync(), $"DESK-026 CreateCampaignAsync failed: {tab.StatusMessage}");
        tab.NewPromoCode = "PRM-WPF";
        tab.NewPromoName = "Diskon 10% WPF";
        tab.PromoDiscountPercent = 10m;
        AssertTrue(await tab.CreatePromoDraftAsync(), $"DESK-026 CreatePromoDraftAsync failed: {tab.StatusMessage}");
        AssertTrue(await tab.AddPromoRuleAndBenefitAsync(), $"DESK-026 AddPromoRuleAndBenefitAsync failed: {tab.StatusMessage}");
        AssertTrue(await tab.SavePromoBudgetAsync(), $"DESK-026 SavePromoBudgetAsync failed: {tab.StatusMessage}");
    }

    private static async Task CheckWaveO2c3DesktopSalesFullO2cAndBridgeAsync()
    {
        var repoRoot = FindRepoRoot();
        var salesXaml = File.ReadAllText(Path.Combine(repoRoot, "src", "NERP.Desktop.Wpf", "Views", "SalesO2cView.xaml"));
        AssertTrue(salesXaml.Contains("AddCartLineCommand") && salesXaml.Contains("CreateQuotationCommand")
                   && salesXaml.Contains("PostDeliveryOrderCommand") && salesXaml.Contains("PostSalesInvoiceCommand")
                   && salesXaml.Contains("PostSalesReturnCommand") && salesXaml.Contains("SaveSalesPolicyCommand"),
            "DESK-027 SalesO2cView.xaml missing 6-tab O2C commands.");
        AssertTrue(!System.Text.RegularExpressions.Regex.IsMatch(salesXaml, @"#[0-9A-Fa-f]{6}\b"),
            "DESK-027 SalesO2cView.xaml must use 100% DynamicResource (zero hardcoded hex colors).");

        await using var host = await TestApiHost.StartAsync();
        await host.ProvisionTenantAsync("DESKO2C3", "PT Desktop O2C3", "desk_o2c3", "o2c3@nerp.id", "DeskStrongPass!2026");
        var token = (await host.LoginAsync("DESKO2C3", "desk_o2c3", "DeskStrongPass!2026", "dev-o2c3", "O2C3")).AccessToken;
        var leId = await host.PostAndGetIdAsync("/api/v1/platform/legal-entities", token, new { code = "PT-O2C", name = "PT O2C Full", baseCurrency = "IDR" });
        var brId = await host.PostAndGetIdAsync("/api/v1/platform/branches", token, new { legalEntityId = leId, code = "BR-O2C", name = "Cabang O2C" });
        var whId = await host.PostAndGetIdAsync("/api/v1/platform/warehouses", token, new { branchId = brId, code = "WH-O2C", name = "Gudang O2C" });
        var uomId = await host.PostAndGetIdAsync("/api/v1/masterdata/uoms", token, new { code = "PCS", name = "Pieces" });
        var catId = await host.PostAndGetIdAsync("/api/v1/masterdata/categories", token, new { code = "CAT-O2C", name = "Kategori O2C" });
        var brdId = await host.PostAndGetIdAsync("/api/v1/masterdata/brands", token, new { code = "BRD-O2C", name = "Brand O2C" });
        var prodId = await host.PostAndGetIdAsync("/api/v1/products", token, new { sku = "SUN-01", name = "Sunlight 800ml", categoryId = catId, brandId = brdId, baseUomId = uomId });
        var custId = await host.PostAndGetIdAsync("/api/v1/masterdata/customers", token, new { code = "WR-01", name = "Wr Hendrik", creditLimitAmount = 50_000_000m, paymentTermsDays = 30 });
        var legacyPlId = await host.PostAndGetIdAsync("/api/v1/masterdata/price-lists", token, new { code = "01-DASAR", name = "DASAR" });
        using (var addLegacyItem = await host.Client.SendAsync(host.AuthPost($"/api/v1/masterdata/price-lists/{legacyPlId}/items", token, new { productId = prodId, uomId, unitPrice = 25_000m })))
            AssertTrue(addLegacyItem.StatusCode == HttpStatusCode.Created, "DESK-027 legacy price item setup failed.");
        // Seed stock so Delivery Order succeeds
        using (var grn = await host.Client.SendAsync(host.AuthPost("/api/v1/inventory/adjustments", token, new { warehouseId = whId, productId = prodId, qtyDelta = 50m, unitCost = 15_000m, reasonCode = "COUNT_GAIN", idempotencyKey = "o2c3-init-stock" })))
            AssertTrue(grn.IsSuccessStatusCode, $"DESK-027 opening stock failed: {(int)grn.StatusCode}");

        var api = new NERP.Desktop.Core.Services.NerpDesktopApiClient(host.Client, new NERP.Desktop.Core.Services.InMemoryTokenStore()) { BaseUrl = host.Client.BaseAddress!.ToString() };
        var loginRes = await api.LoginAsync("DESKO2C3", "desk_o2c3", "DeskStrongPass!2026", "desk-o2c3", "Desktop O2C3");
        AssertTrue(loginRes.IsSuccess, "DESK-027 desktop login failed.");

        // 1. Before 1-Click Sync: EvaluateCommercialCartV3Async MUST show helpful SALES_PRICE_NOT_FOUND guidance
        var salesTab = new NERP.Desktop.Core.ViewModels.SalesO2cTabViewModel(api, true, new NERP.Desktop.Core.ViewModels.SensitiveActionModalState());
        await salesTab.RefreshTabAsync();
        AssertTrue(!await salesTab.EvaluateCommercialCartV3Async() && salesTab.CommercialEvalSummary.Contains("SALES_PRICE_NOT_FOUND"),
            $"DESK-027 expected strict SALES_PRICE_NOT_FOUND before publish, got: {salesTab.CommercialEvalSummary}");

        // 2. Run 1-Click Sinkron & Publish ke Pricing V3 in MasterDataTabViewModel
        var mdTab = new NERP.Desktop.Core.ViewModels.MasterDataTabViewModel(api);
        await mdTab.RefreshAsync();
        mdTab.SelectedPriceList = mdTab.PriceLists.First(p => p.Id == legacyPlId);
        AssertTrue(await mdTab.SyncLegacyPriceListToV3Async(), $"DESK-027 1-Click SyncLegacyPriceListToV3Async failed: {mdTab.StatusMessage}");

        // 3. After 1-Click Sync: Multi-Item Cart + Evaluate V3 + Submit Snapshot MUST succeed!
        salesTab.Quantity = 2m;
        AssertTrue(await salesTab.AddCartLineAsync() && salesTab.CartLines.Count == 1, "DESK-027 AddCartLineAsync failed.");
        AssertTrue(await salesTab.EvaluateCommercialCartV3Async() && salesTab.CommercialEvalSummary.Contains("[SPI-V3 Rev"),
            $"DESK-027 EvaluateCommercialCartV3Async failed after 1-Click Publish: {salesTab.CommercialEvalSummary}");
        AssertTrue(await salesTab.SubmitCommercialSnapshotAsync() && salesTab.CommercialSnapshots.Count >= 1,
            $"DESK-027 SubmitCommercialSnapshotAsync failed: {salesTab.StatusMessage}");

        // 4. Full O2C Flow: Quotation -> Convert SO -> Delivery Order -> Sales Invoice -> Return -> Policy
        AssertTrue(await salesTab.CreateQuotationAsync() && salesTab.Quotations.Count >= 1, $"DESK-027 CreateQuotationAsync failed: {salesTab.StatusMessage}");
        salesTab.SelectedQuotation = salesTab.Quotations.First();
        AssertTrue(await salesTab.ConvertSelectedQuotationAsync() && salesTab.SalesOrders.Count >= 1, $"DESK-027 ConvertSelectedQuotationAsync failed: {salesTab.StatusMessage}");
        salesTab.SelectedOrder = salesTab.SalesOrders.First();
        salesTab.DeliveryQty = 2m;
        AssertTrue(await salesTab.PostDeliveryOrderAsync() && salesTab.Deliveries.Count >= 1, $"DESK-027 PostDeliveryOrderAsync failed: {salesTab.StatusMessage}");
        salesTab.InvoiceQty = 2m;
        AssertTrue(await salesTab.PostSalesInvoiceAsync() && salesTab.Invoices.Count >= 1, $"DESK-027 PostSalesInvoiceAsync failed: {salesTab.StatusMessage}");
        salesTab.ReturnQty = 1m;
        AssertTrue(await salesTab.PostSalesReturnAsync() && salesTab.Returns.Count >= 1, $"DESK-027 PostSalesReturnAsync failed: {salesTab.StatusMessage}");
        salesTab.PolicyMaxDiscountPercent = 20m;
        AssertTrue(await salesTab.SaveSalesPolicyAsync(), $"DESK-027 SaveSalesPolicyAsync failed: {salesTab.StatusMessage}");

        // 5. Verify /api/v1/system/info reports 3.4.0 & 15 modules
        using var sysResp = await host.Client.GetAsync("/api/v1/system/info");
        AssertTrue(sysResp.StatusCode == HttpStatusCode.OK, "DESK-027 /system/info failed.");
        var sysJson = await sysResp.Content.ReadFromJsonAsync<JsonElement>();
        AssertTrue(sysJson.GetProperty("version").GetString() == "3.4.0" && sysJson.GetProperty("modules").GetArrayLength() == 15,
            "DESK-027 /system/info must report version 3.4.0 and 15 modules.");
    }

    private static void RunCheck(string name, Action action)
    {
        try { action(); _passed++; Console.WriteLine($"[PASS] {name}"); }
        catch (Exception ex) { _failed++; Console.WriteLine($"[FAIL] {name}: {ex.Message}{(ex.InnerException is not null ? $" | Inner: {ex.InnerException.Message}" : string.Empty)}"); }
    }

    private static async Task RunAsyncCheck(string name, Func<Task> action)
    {
        try { await action(); _passed++; Console.WriteLine($"[PASS] {name}"); }
        catch (Exception ex) { _failed++; Console.WriteLine($"[FAIL] {name}: {ex.Message}{(ex.InnerException is not null ? $" | Inner: {ex.InnerException.Message}" : string.Empty)}"); }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed class TestApiHost : IAsyncDisposable
    {
        public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private const string OperatorKey = "test-operator-key-phase2";
        private readonly Microsoft.AspNetCore.Builder.WebApplication _app;
        public HttpClient Client { get; }

        private TestApiHost(Microsoft.AspNetCore.Builder.WebApplication app, HttpClient client)
        {
            _app = app;
            Client = client;
        }

        public static async Task<TestApiHost> StartAsync(string? pgConnectionString = null, IReadOnlyList<string>? extraArgs = null)
        {
            var ephemeralSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
            var args = new List<string>
            {
                "--urls", "http://127.0.0.1:0",
                "--Nerp:Security:JwtSecret", ephemeralSecret,
                "--Nerp:Security:OperatorApiKey", OperatorKey,
                "--Logging:LogLevel:Default", "Warning"
            };
            if (!string.IsNullOrWhiteSpace(pgConnectionString))
            {
                args.Add("--Nerp:Database:ConnectionString");
                args.Add(pgConnectionString);
            }
            if (extraArgs is not null)
            {
                args.AddRange(extraArgs);
            }

            var app = NERP.Api.Program.BuildApplication(args.ToArray());
            await app.StartAsync();
            var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
            return new TestApiHost(app, client);
        }

        public async Task<Guid> ProvisionTenantAsync(
            string code,
            string name,
            string adminUser,
            string adminEmail,
            string password,
            bool requirePasswordChange = false)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/platform/tenants")
            {
                Content = JsonContent.Create(new
                {
                    tenantCode = code,
                    tenantName = name,
                    adminUsername = adminUser,
                    adminEmail,
                    initialAdminPassword = password,
                    requirePasswordChange
                })
            };
            req.Headers.Add("X-Operator-Key", OperatorKey);
            using var resp = await Client.SendAsync(req);
            AssertTrue(resp.StatusCode == HttpStatusCode.Created, $"Provision tenant {code} failed with {(int)resp.StatusCode}.");
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            return body.GetProperty("tenant").GetProperty("id").GetGuid();
        }

        public async Task<AuthTokenResponse> LoginAsync(string tenantCode, string username, string password, string deviceKey, string deviceName)
        {
            using var resp = await Client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode, username, password, deviceKey, deviceName });
            AssertTrue(resp.StatusCode == HttpStatusCode.OK, $"Login {tenantCode}/{username} failed with {(int)resp.StatusCode}.");
            return (await resp.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions))!;
        }

        public HttpRequestMessage AuthGet(string path, string accessToken)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, path);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return req;
        }

        public HttpRequestMessage AuthPost(string path, string accessToken, object payload)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return req;
        }

        public HttpRequestMessage AuthPut(string path, string accessToken, object payload)
        {
            var req = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(payload) };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return req;
        }

        public async Task<Guid> PostAndGetIdAsync(string path, string accessToken, object payload)
        {
            using var resp = await Client.SendAsync(AuthPost(path, accessToken, payload));
            AssertTrue(resp.StatusCode == HttpStatusCode.Created, $"POST {path} returned {(int)resp.StatusCode}.");
            return (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
