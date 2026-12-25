using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NERP.BuildingBlocks.Application;
using NERP.Modules.ComplianceAndPromotions.Domain;
using NERP.Modules.Distribution.Domain;
using NERP.Modules.Finance.Domain;
using NERP.Modules.Identity.Domain;
using NERP.Modules.IntegrationsAndBi.Domain;
using NERP.Modules.Inventory.Domain;
using NERP.Modules.MasterData.Domain;
using NERP.Modules.Platform.Domain;
using NERP.Modules.SfaSync.Domain;
using NERP.Modules.Warehouse.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Enforces fail-closed PostgreSQL Row-Level Security (ADR-009 / ADR-DB-023) by setting
/// app.current_tenant_id on every opened connection.
/// </summary>
public sealed class TenantRlsConnectionInterceptor : DbConnectionInterceptor
{
    private readonly ITenantContextAccessor _tenantAccessor;

    public TenantRlsConnectionInterceptor(ITenantContextAccessor tenantAccessor)
    {
        _tenantAccessor = tenantAccessor;
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        ApplyTenantContext(connection);
        base.ConnectionOpened(connection, eventData);
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await ApplyTenantContextAsync(connection, cancellationToken);
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    private void ApplyTenantContext(DbConnection connection)
    {
        var tenantId = _tenantAccessor.Current?.TenantId;
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT set_config('app.current_tenant_id', @tid, false);";
        var param = cmd.CreateParameter();
        param.ParameterName = "@tid";
        param.Value = tenantId.HasValue && tenantId.Value != Guid.Empty ? tenantId.Value.ToString() : string.Empty;
        cmd.Parameters.Add(param);
        cmd.ExecuteNonQuery();
    }

    private async Task ApplyTenantContextAsync(DbConnection connection, CancellationToken ct)
    {
        var tenantId = _tenantAccessor.Current?.TenantId;
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT set_config('app.current_tenant_id', @tid, false);";
        var param = cmd.CreateParameter();
        param.ParameterName = "@tid";
        param.Value = tenantId.HasValue && tenantId.Value != Guid.Empty ? tenantId.Value.ToString() : string.Empty;
        cmd.Parameters.Add(param);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}

public sealed record OutboxRecordEntity(
    Guid Id, Guid TenantId, string EventType, string PayloadJson, string CorrelationId, DateTimeOffset OccurredAtUtc, int AttemptCount, DateTimeOffset? ProcessedAtUtc, string? LastError);

public sealed class ModuleDocumentEntity
{
    public Guid TenantId { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? NaturalKey { get; set; }
    public string? ParentId { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class DocumentSequenceEntity
{
    public Guid TenantId { get; set; }
    public string SequenceKey { get; set; } = string.Empty;
    public long CurrentValue { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class NerpPostgresDbContext : DbContext
{
    public NerpPostgresDbContext(DbContextOptions<NerpPostgresDbContext> options) : base(options)
    {
    }

    // Platform
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<OutboxRecordEntity> OutboxMessages => Set<OutboxRecordEntity>();
    public DbSet<ModuleDocumentEntity> ModuleDocuments => Set<ModuleDocumentEntity>();
    public DbSet<DocumentSequenceEntity> DocumentSequences => Set<DocumentSequenceEntity>();

    // Identity (IAM — Wave DB-2)
    public DbSet<UserRecord> IamUsers => Set<UserRecord>();
    public DbSet<IamRoleRow> IamRoles => Set<IamRoleRow>();
    public DbSet<IamRolePermissionRow> IamRolePermissions => Set<IamRolePermissionRow>();
    public DbSet<IamUserRoleAssignmentRow> IamUserRoleAssignments => Set<IamUserRoleAssignmentRow>();
    public DbSet<DeviceSessionRecord> IamDevices => Set<DeviceSessionRecord>();
    public DbSet<RefreshTokenRecord> IamRefreshTokens => Set<RefreshTokenRecord>();

    // MasterData (Direct Relational Tables — Wave DB-1)
    public DbSet<UnitOfMeasure> Uoms => Set<UnitOfMeasure>();
    public DbSet<ProductCategory> Categories => Set<ProductCategory>();
    public DbSet<ProductBrand> Brands => Set<ProductBrand>();
    public DbSet<ProductRecord> Products => Set<ProductRecord>();
    public DbSet<ProductUomConversion> ProductUomConversions => Set<ProductUomConversion>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<CustomerRow> Customers => Set<CustomerRow>();
    public DbSet<SupplierRecord> Suppliers => Set<SupplierRecord>();
    public DbSet<PriceListRecord> PriceLists => Set<PriceListRecord>();
    public DbSet<PriceListItemRow> PriceListItems => Set<PriceListItemRow>();
    // Customer MDM V3 (Waves CUST-1..CUST-5 — 20 Relational Tables)
    public DbSet<CustomerTypeRecord> CustomerTypes => Set<CustomerTypeRecord>();
    public DbSet<CustomerGroupRecord> CustomerGroups => Set<CustomerGroupRecord>();
    public DbSet<CustomerChannelRecord> CustomerChannels => Set<CustomerChannelRecord>();
    public DbSet<CustomerClassificationTypeRecord> CustomerClassificationTypes => Set<CustomerClassificationTypeRecord>();
    public DbSet<CustomerClassificationRecord> CustomerClassifications => Set<CustomerClassificationRecord>();
    public DbSet<CustomerAddressRecord> CustomerAddresses => Set<CustomerAddressRecord>();
    public DbSet<CustomerContactRecord> CustomerContacts => Set<CustomerContactRecord>();
    public DbSet<CustomerContactChannelRecord> CustomerContactChannels => Set<CustomerContactChannelRecord>();
    public DbSet<CustomerIdentifierRecord> CustomerIdentifiers => Set<CustomerIdentifierRecord>();
    public DbSet<CustomerDocumentRecord> CustomerDocuments => Set<CustomerDocumentRecord>();
    public DbSet<CustomerRelationshipRecord> CustomerRelationships => Set<CustomerRelationshipRecord>();
    public DbSet<CustomerBranchAssignmentRecord> CustomerBranchAssignments => Set<CustomerBranchAssignmentRecord>();
    public DbSet<CustomerSalesAssignmentRecord> CustomerSalesAssignments => Set<CustomerSalesAssignmentRecord>();
    public DbSet<CustomerTerritoryAssignmentRecord> CustomerTerritoryAssignments => Set<CustomerTerritoryAssignmentRecord>();
    public DbSet<CustomerNoteRecord> CustomerNotes => Set<CustomerNoteRecord>();
    public DbSet<CustomerStatusHistoryRecord> CustomerStatusHistories => Set<CustomerStatusHistoryRecord>();
    public DbSet<CustomerChangeRequestRecord> CustomerChangeRequests => Set<CustomerChangeRequestRecord>();
    public DbSet<CustomerMergeHistoryRecord> CustomerMergeHistories => Set<CustomerMergeHistoryRecord>();
    public DbSet<CustomerImportJobRecord> CustomerImportJobs => Set<CustomerImportJobRecord>();
    public DbSet<CustomerImportRowRecord> CustomerImportRows => Set<CustomerImportRowRecord>();
    // Product MDM V3 (Waves PROD-1..PROD-4 — 13 Relational Tables)
    public DbSet<ProductTypeRecord> ProductTypes => Set<ProductTypeRecord>();
    public DbSet<ProductUomRecord> ProductUoms => Set<ProductUomRecord>();
    public DbSet<ProductPackagingRecord> ProductPackagings => Set<ProductPackagingRecord>();
    public DbSet<ProductAttributeRecord> ProductAttributes => Set<ProductAttributeRecord>();
    public DbSet<ProductAttributeValueRecord> ProductAttributeValues => Set<ProductAttributeValueRecord>();
    public DbSet<ProductImageRecord> ProductImages => Set<ProductImageRecord>();
    public DbSet<ProductDocumentRecord> ProductDocuments => Set<ProductDocumentRecord>();
    public DbSet<ProductSupplierRecord> ProductSuppliers => Set<ProductSupplierRecord>();
    public DbSet<ProductWarehouseSettingRecord> ProductWarehouseSettings => Set<ProductWarehouseSettingRecord>();
    public DbSet<ProductStatusHistoryRecord> ProductStatusHistories => Set<ProductStatusHistoryRecord>();
    public DbSet<ProductChangeLogRecord> ProductChangeLogs => Set<ProductChangeLogRecord>();
    public DbSet<ProductImportJobRecord> ProductImportJobs => Set<ProductImportJobRecord>();
    public DbSet<ProductImportRowRecord> ProductImportRows => Set<ProductImportRowRecord>();

    // Inventory (Direct Relational Tables — Wave DB-1)
    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<FifoCostLayer> FifoCostLayers => Set<FifoCostLayer>();
    public DbSet<StockTransferRow> StockTransfers => Set<StockTransferRow>();

    // Procurement (Direct Relational Tables — Wave DB-2)
    public DbSet<ProcurementPolicyRow> ProcurementPolicies => Set<ProcurementPolicyRow>();
    public DbSet<PurchaseRequisitionRow> PurchaseRequisitions => Set<PurchaseRequisitionRow>();
    public DbSet<PurchaseOrderRow> PurchaseOrders => Set<PurchaseOrderRow>();
    public DbSet<PurchaseOrderLineRow> PurchaseOrderLines => Set<PurchaseOrderLineRow>();
    public DbSet<GoodsReceiptRow> GoodsReceipts => Set<GoodsReceiptRow>();
    public DbSet<SupplierInvoiceRow> SupplierInvoices => Set<SupplierInvoiceRow>();
    public DbSet<PurchaseReturnRow> PurchaseReturns => Set<PurchaseReturnRow>();

    // Sales (Direct Relational Tables — Wave DB-2)
    public DbSet<SalesPolicyRow> SalesPolicies => Set<SalesPolicyRow>();
    public DbSet<SalesQuotationRow> SalesQuotations => Set<SalesQuotationRow>();
    public DbSet<SalesOrderRow> SalesOrders => Set<SalesOrderRow>();
    public DbSet<SalesOrderLineRow> SalesOrderLines => Set<SalesOrderLineRow>();
    public DbSet<DeliveryOrderRow> DeliveryOrders => Set<DeliveryOrderRow>();
    public DbSet<SalesInvoiceRow> SalesInvoices => Set<SalesInvoiceRow>();
    public DbSet<SalesReturnRow> SalesReturns => Set<SalesReturnRow>();

    // Finance (Direct Relational Tables + Append-Only GL Triggers — Wave DB-2)
    public DbSet<AccountRecord> FinanceAccounts => Set<AccountRecord>();
    public DbSet<CostCenterRecord> FinanceCostCenters => Set<CostCenterRecord>();
    public DbSet<FiscalPeriodRecord> FinanceFiscalPeriods => Set<FiscalPeriodRecord>();
    public DbSet<JournalEntryRow> FinanceJournalEntries => Set<JournalEntryRow>();
    public DbSet<JournalLineRow> FinanceJournalLines => Set<JournalLineRow>();
    public DbSet<CashBankAccountRecord> FinanceCashBankAccounts => Set<CashBankAccountRecord>();
    public DbSet<SubledgerDocumentRecord> FinanceSubledgerDocuments => Set<SubledgerDocumentRecord>();
    public DbSet<SubledgerSettlementRecord> FinanceSubledgerSettlements => Set<SubledgerSettlementRecord>();
    public DbSet<ExchangeRateRecord> FinanceExchangeRates => Set<ExchangeRateRecord>();
    public DbSet<FxRevaluationRunRecord> FinanceFxRevaluationRuns => Set<FxRevaluationRunRecord>();
    public DbSet<BankStatementRecord> FinanceBankStatements => Set<BankStatementRecord>();
    public DbSet<BankStatementLineRecord> FinanceBankStatementLines => Set<BankStatementLineRecord>();
    public DbSet<CashTransferRecord> FinanceCashTransfers => Set<CashTransferRecord>();
    public DbSet<PettyCashVoucherRecord> FinancePettyCashVouchers => Set<PettyCashVoucherRecord>();
    public DbSet<AssetCategoryRecord> FinanceAssetCategories => Set<AssetCategoryRecord>();
    public DbSet<FixedAssetRecord> FinanceFixedAssets => Set<FixedAssetRecord>();
    public DbSet<AssetDepreciationScheduleRecord> FinanceAssetDepreciationSchedules => Set<AssetDepreciationScheduleRecord>();
    public DbSet<BudgetRecord> FinanceBudgets => Set<BudgetRecord>();
    public DbSet<BudgetLineRecord> FinanceBudgetLines => Set<BudgetLineRecord>();
    public DbSet<PeriodClosingChecklistRecord> FinancePeriodClosingChecklists => Set<PeriodClosingChecklistRecord>();

    // WMS (Direct Relational Tables — Wave DB-2)
    public DbSet<WarehouseBin> WmsBins => Set<WarehouseBin>();
    public DbSet<BinStockRecord> WmsBinStocks => Set<BinStockRecord>();
    public DbSet<PutawayTaskRecord> WmsPutawayTasks => Set<PutawayTaskRecord>();
    public DbSet<PickTaskRow> WmsPickTasks => Set<PickTaskRow>();
    public DbSet<PackingSlipRecord> WmsPackingSlips => Set<PackingSlipRecord>();
    public DbSet<CycleCountRecord> WmsCycleCounts => Set<CycleCountRecord>();

    // Distribution (Direct Relational Tables — Wave DB-2)
    public DbSet<VehicleRecord> DistributionVehicles => Set<VehicleRecord>();
    public DbSet<RouteRecord> DistributionRoutes => Set<RouteRecord>();
    public DbSet<DispatchManifestRow> DistributionManifests => Set<DispatchManifestRow>();
    public DbSet<ProofOfDeliveryRecord> DistributionPods => Set<ProofOfDeliveryRecord>();

    // SFA Sync (Direct Relational Tables — Wave DB-2)
    public DbSet<OfflineSyncPolicy> SfaSyncPolicies => Set<OfflineSyncPolicy>();
    public DbSet<SyncInboxEvent> SfaInboxEvents => Set<SyncInboxEvent>();
    public DbSet<SyncConflictTicket> SfaConflictTickets => Set<SyncConflictTicket>();
    public DbSet<DeviceSyncHealth> SfaDeviceSyncHealths => Set<DeviceSyncHealth>();

    // Compliance & Promotions (Direct Relational Tables — Wave DB-1)
    public DbSet<TaxRule> TaxRules => Set<TaxRule>();
    public DbSet<TaxInvoice> TaxInvoices => Set<TaxInvoice>();
    public DbSet<PromotionRule> PromotionRules => Set<PromotionRule>();

    // Integrations & BI (Direct Relational Tables — Wave DB-2)
    public DbSet<WebhookSubscriptionRow> WebhookSubscriptions => Set<WebhookSubscriptionRow>();
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();
    public DbSet<InboundConnectorEventRow> InboundConnectorEvents => Set<InboundConnectorEventRow>();
    public DbSet<BiReportExecutionRow> BiReportExecutions => Set<BiReportExecutionRow>();

    // HRMS & Multi-Territory Payroll (Direct Relational Tables — Wave HR-1)
    public DbSet<NERP.Modules.Hr.Domain.HrTerritoryRecord> HrTerritories => Set<NERP.Modules.Hr.Domain.HrTerritoryRecord>();
    public DbSet<NERP.Modules.Hr.Domain.TerritoryHolidayRecord> HrTerritoryHolidays => Set<NERP.Modules.Hr.Domain.TerritoryHolidayRecord>();
    public DbSet<NERP.Modules.Hr.Domain.DepartmentRecord> HrDepartments => Set<NERP.Modules.Hr.Domain.DepartmentRecord>();
    public DbSet<NERP.Modules.Hr.Domain.JobPositionRecord> HrJobPositions => Set<NERP.Modules.Hr.Domain.JobPositionRecord>();
    public DbSet<NERP.Modules.Hr.Domain.WorkShiftRecord> HrWorkShifts => Set<NERP.Modules.Hr.Domain.WorkShiftRecord>();
    public DbSet<NERP.Modules.Hr.Domain.EmployeeRecord> HrEmployees => Set<NERP.Modules.Hr.Domain.EmployeeRecord>();
    public DbSet<NERP.Modules.Hr.Domain.EmployeeAssignmentRecord> HrEmployeeAssignments => Set<NERP.Modules.Hr.Domain.EmployeeAssignmentRecord>();
    public DbSet<NERP.Modules.Hr.Domain.HeadcountBudgetRecord> HrHeadcountBudgets => Set<NERP.Modules.Hr.Domain.HeadcountBudgetRecord>();
    public DbSet<NERP.Modules.Hr.Domain.ShiftRosterRecord> HrShiftRosters => Set<NERP.Modules.Hr.Domain.ShiftRosterRecord>();
    public DbSet<NERP.Modules.Hr.Domain.AttendanceRecord> HrAttendanceRecords => Set<NERP.Modules.Hr.Domain.AttendanceRecord>();
    public DbSet<NERP.Modules.Hr.Domain.OvertimeRequestRecord> HrOvertimeRequests => Set<NERP.Modules.Hr.Domain.OvertimeRequestRecord>();
    public DbSet<NERP.Modules.Hr.Domain.LeaveTypeRecord> HrLeaveTypes => Set<NERP.Modules.Hr.Domain.LeaveTypeRecord>();
    public DbSet<NERP.Modules.Hr.Domain.LeaveBalanceRecord> HrLeaveBalances => Set<NERP.Modules.Hr.Domain.LeaveBalanceRecord>();
    public DbSet<NERP.Modules.Hr.Domain.LeaveRequestRecord> HrLeaveRequests => Set<NERP.Modules.Hr.Domain.LeaveRequestRecord>();
    public DbSet<NERP.Modules.Hr.Domain.BenefitPlanRecord> HrBenefitPlans => Set<NERP.Modules.Hr.Domain.BenefitPlanRecord>();
    public DbSet<NERP.Modules.Hr.Domain.EmployeeBenefitEnrollmentRecord> HrBenefitEnrollments => Set<NERP.Modules.Hr.Domain.EmployeeBenefitEnrollmentRecord>();
    public DbSet<NERP.Modules.Hr.Domain.PayrollPolicyRecord> HrPayrollPolicies => Set<NERP.Modules.Hr.Domain.PayrollPolicyRecord>();
    public DbSet<NERP.Modules.Hr.Domain.Pph21TerBracketRecord> HrPph21TerBrackets => Set<NERP.Modules.Hr.Domain.Pph21TerBracketRecord>();
    public DbSet<NERP.Modules.Hr.Domain.PayrollRunRecord> HrPayrollRuns => Set<NERP.Modules.Hr.Domain.PayrollRunRecord>();
    public DbSet<NERP.Modules.Hr.Domain.PayrollItemRecord> HrPayrollItems => Set<NERP.Modules.Hr.Domain.PayrollItemRecord>();
    public DbSet<NERP.Modules.Hr.Domain.JobRequisitionRecord> HrJobRequisitions => Set<NERP.Modules.Hr.Domain.JobRequisitionRecord>();
    public DbSet<NERP.Modules.Hr.Domain.CandidateRecord> HrCandidates => Set<NERP.Modules.Hr.Domain.CandidateRecord>();
    public DbSet<NERP.Modules.Hr.Domain.JobApplicationRecord> HrJobApplications => Set<NERP.Modules.Hr.Domain.JobApplicationRecord>();
    public DbSet<NERP.Modules.Hr.Domain.LifecycleTemplateRecord> HrLifecycleTemplates => Set<NERP.Modules.Hr.Domain.LifecycleTemplateRecord>();
    public DbSet<NERP.Modules.Hr.Domain.LifecycleCaseRecord> HrLifecycleCases => Set<NERP.Modules.Hr.Domain.LifecycleCaseRecord>();
    public DbSet<NERP.Modules.Hr.Domain.LifecycleTaskRecord> HrLifecycleTasks => Set<NERP.Modules.Hr.Domain.LifecycleTaskRecord>();
    public DbSet<NERP.Modules.Hr.Domain.PerformanceCycleRecord> HrPerformanceCycles => Set<NERP.Modules.Hr.Domain.PerformanceCycleRecord>();
    public DbSet<NERP.Modules.Hr.Domain.PerformanceReviewRecord> HrPerformanceReviews => Set<NERP.Modules.Hr.Domain.PerformanceReviewRecord>();
    public DbSet<NERP.Modules.Hr.Domain.TrainingCourseRecord> HrTrainingCourses => Set<NERP.Modules.Hr.Domain.TrainingCourseRecord>();
    public DbSet<NERP.Modules.Hr.Domain.TrainingEnrollmentRecord> HrTrainingEnrollments => Set<NERP.Modules.Hr.Domain.TrainingEnrollmentRecord>();
    public DbSet<NERP.Modules.Hr.Domain.EmployeeSkillRecord> HrEmployeeSkills => Set<NERP.Modules.Hr.Domain.EmployeeSkillRecord>();
    public DbSet<NERP.Modules.Hr.Domain.TalentProfileRecord> HrTalentProfiles => Set<NERP.Modules.Hr.Domain.TalentProfileRecord>();
    public DbSet<NERP.Modules.Hr.Domain.KeyPositionPlanRecord> HrKeyPositionPlans => Set<NERP.Modules.Hr.Domain.KeyPositionPlanRecord>();
    public DbSet<NERP.Modules.Hr.Domain.SuccessionCandidateRecord> HrSuccessionCandidates => Set<NERP.Modules.Hr.Domain.SuccessionCandidateRecord>();
    public DbSet<NERP.Modules.Hr.Domain.WellnessProgramRecord> HrWellnessPrograms => Set<NERP.Modules.Hr.Domain.WellnessProgramRecord>();
    public DbSet<NERP.Modules.Hr.Domain.WellnessCheckupRecord> HrWellnessCheckups => Set<NERP.Modules.Hr.Domain.WellnessCheckupRecord>();
    public DbSet<NERP.Modules.Hr.Domain.WellnessPulseResponseRecord> HrWellnessPulseResponses => Set<NERP.Modules.Hr.Domain.WellnessPulseResponseRecord>();
    public DbSet<NERP.Modules.Hr.Domain.HrAnalyticsSnapshotRecord> HrAnalyticsSnapshots => Set<NERP.Modules.Hr.Domain.HrAnalyticsSnapshotRecord>();

    // Pricing Engine V3 (Dedicated Schema pricing.* — 14 Relational Tables — ADR-031)
    public DbSet<NERP.Modules.Pricing.Domain.PricingPriceListRecord> PricingPriceLists => Set<NERP.Modules.Pricing.Domain.PricingPriceListRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingPriceListVersionRecord> PricingPriceListVersions => Set<NERP.Modules.Pricing.Domain.PricingPriceListVersionRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingPriceListLineRecord> PricingPriceListLines => Set<NERP.Modules.Pricing.Domain.PricingPriceListLineRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingAssignmentRecord> PricingAssignments => Set<NERP.Modules.Pricing.Domain.PricingAssignmentRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.CustomerContractPriceRecord> PricingContractPrices => Set<NERP.Modules.Pricing.Domain.CustomerContractPriceRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingPolicyRecord> PricingPolicies => Set<NERP.Modules.Pricing.Domain.PricingPolicyRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingPolicyRuleRecord> PricingPolicyRules => Set<NERP.Modules.Pricing.Domain.PricingPolicyRuleRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.RoundingPolicyRecord> PricingRoundingPolicies => Set<NERP.Modules.Pricing.Domain.RoundingPolicyRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingPublicationRecord> PricingPublications => Set<NERP.Modules.Pricing.Domain.PricingPublicationRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingEvaluationRecord> PricingEvaluations => Set<NERP.Modules.Pricing.Domain.PricingEvaluationRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingEvaluationCandidateRecord> PricingEvaluationCandidates => Set<NERP.Modules.Pricing.Domain.PricingEvaluationCandidateRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.OfflineRulePackageRecord> PricingOfflinePackages => Set<NERP.Modules.Pricing.Domain.OfflineRulePackageRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.OfflinePackageAssignmentRecord> PricingOfflinePackageAssignments => Set<NERP.Modules.Pricing.Domain.OfflinePackageAssignmentRecord>();
    public DbSet<NERP.Modules.Pricing.Domain.PricingRuleCompatibilityRecord> PricingRuleCompatibilities => Set<NERP.Modules.Pricing.Domain.PricingRuleCompatibilityRecord>();

    // Discount & Promotion Engine V3 (Dedicated Schema promotion.* — 14 Relational Tables — ADR-032)
    public DbSet<NERP.Modules.Promotion.Domain.PromotionCampaignRecord> PromoCampaigns => Set<NERP.Modules.Promotion.Domain.PromotionCampaignRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionHeaderRecord> PromoHeaders => Set<NERP.Modules.Promotion.Domain.PromotionHeaderRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionVersionRecord> PromoVersions => Set<NERP.Modules.Promotion.Domain.PromotionVersionRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionRuleRecord> PromoRules => Set<NERP.Modules.Promotion.Domain.PromotionRuleRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionTargetRecord> PromoTargets => Set<NERP.Modules.Promotion.Domain.PromotionTargetRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionBenefitRecord> PromoBenefits => Set<NERP.Modules.Promotion.Domain.PromotionBenefitRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionApprovalRecord> PromoApprovals => Set<NERP.Modules.Promotion.Domain.PromotionApprovalRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionBudgetRecord> PromoBudgets => Set<NERP.Modules.Promotion.Domain.PromotionBudgetRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionUsageReservationRecord> PromoUsageReservations => Set<NERP.Modules.Promotion.Domain.PromotionUsageReservationRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionEvaluationRecord> PromoEvaluations => Set<NERP.Modules.Promotion.Domain.PromotionEvaluationRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionAllocationRecord> PromoAllocations => Set<NERP.Modules.Promotion.Domain.PromotionAllocationRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionOfflinePackageRecord> PromoOfflinePackages => Set<NERP.Modules.Promotion.Domain.PromotionOfflinePackageRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionOfflineAssignmentRecord> PromoOfflineAssignments => Set<NERP.Modules.Promotion.Domain.PromotionOfflineAssignmentRecord>();
    public DbSet<NERP.Modules.Promotion.Domain.PromotionRuleCompatibilityRecord> PromoRuleCompatibilities => Set<NERP.Modules.Promotion.Domain.PromotionRuleCompatibilityRecord>();

    // Sales Pricing Integration V3 (Schema sales.* — 6 Commercial Orchestration Tables — ADR-033)
    public DbSet<NERP.Modules.Sales.Domain.SalesCartRecord> SalesCarts => Set<NERP.Modules.Sales.Domain.SalesCartRecord>();
    public DbSet<NERP.Modules.Sales.Domain.SalesCartLineRecord> SalesCartLines => Set<NERP.Modules.Sales.Domain.SalesCartLineRecord>();
    public DbSet<NERP.Modules.Sales.Domain.SalesCommercialSnapshotRecord> SalesCommercialSnapshots => Set<NERP.Modules.Sales.Domain.SalesCommercialSnapshotRecord>();
    public DbSet<NERP.Modules.Sales.Domain.SalesCommercialSnapshotLineRecord> SalesCommercialSnapshotLines => Set<NERP.Modules.Sales.Domain.SalesCommercialSnapshotLineRecord>();
    public DbSet<NERP.Modules.Sales.Domain.SalesCommercialOverrideRecord> SalesCommercialOverrides => Set<NERP.Modules.Sales.Domain.SalesCommercialOverrideRecord>();
    public DbSet<NERP.Modules.Sales.Domain.SalesReturnCommercialLinkRecord> SalesReturnCommercialLinks => Set<NERP.Modules.Sales.Domain.SalesReturnCommercialLinkRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NerpPostgresDbContext).Assembly);
    }
}
