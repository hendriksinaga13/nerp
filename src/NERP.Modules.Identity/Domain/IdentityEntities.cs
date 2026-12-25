using NERP.Domain.Shared;

namespace NERP.Modules.Identity.Domain;

public static class PermissionCodes
{
    public const string PlatformOrgRead = "platform:org:read";
    public const string PlatformOrgWrite = "platform:org:write";
    public const string PlatformAuditRead = "platform:audit:read";
    public const string IamUserRead = "iam:user:read";
    public const string IamUserWrite = "iam:user:write";
    public const string IamRoleAssign = "iam:role:assign";
    public const string IamDeviceRevoke = "iam:device:revoke";
    public const string MasterDataRead = "masterdata:read";
    public const string MasterDataWrite = "masterdata:write";
    public const string MasterDataImport = "masterdata:import";
    public const string InventoryRead = "inventory:read";
    public const string InventoryPost = "inventory:post";
    public const string InventoryReserve = "inventory:reserve";
    public const string InventoryTransfer = "inventory:transfer";
    public const string InventoryAdjust = "inventory:adjust";
    public const string InventoryReverse = "inventory:reverse";
    public const string InventoryNegativeOverride = "inventory:negative:override";
    public const string ProcurementRead = "procurement:read";
    public const string ProcurementPrWrite = "procurement:pr:write";
    public const string ProcurementPoWrite = "procurement:po:write";
    public const string ProcurementPoApprove = "procurement:po:approve";
    public const string ProcurementGrnPost = "procurement:grn:post";
    public const string ProcurementInvoicePost = "procurement:invoice:post";
    public const string ProcurementVarianceApprove = "procurement:variance:approve";
    public const string ProcurementReturnPost = "procurement:return:post";
    public const string SalesRead = "sales:read";
    public const string SalesQuotationWrite = "sales:quotation:write";
    public const string SalesOrderWrite = "sales:order:write";
    public const string SalesDiscountApprove = "sales:discount:approve";
    public const string SalesCreditOverride = "sales:credit:override";
    public const string SalesDeliveryPost = "sales:delivery:post";
    public const string SalesInvoicePost = "sales:invoice:post";
    public const string SalesReturnPost = "sales:return:post";
    public const string FinanceRead = "finance:read";
    public const string FinanceCoaWrite = "finance:coa:write";
    public const string FinanceJournalPost = "finance:journal:post";
    public const string FinanceJournalReverse = "finance:journal:reverse";
    public const string FinancePeriodManage = "finance:period:manage";
    public const string FinancePeriodReopen = "finance:period:reopen";
    public const string FinanceArPost = "finance:ar:post";
    public const string FinanceApPost = "finance:ap:post";
    public const string WmsRead = "wms:read";
    public const string WmsWrite = "wms:write";
    public const string WmsExecute = "wms:execute";
    public const string DistributionRead = "distribution:read";
    public const string DistributionWrite = "distribution:write";
    public const string DistributionDispatch = "distribution:dispatch";
    public const string DistributionPod = "distribution:pod";
    public const string SfaSyncSubmit = "sfa:sync:submit";
    public const string SfaSyncRead = "sfa:sync:read";
    public const string SfaConflictResolve = "sfa:conflict:resolve";
    public const string SfaPolicyManage = "sfa:policy:manage";
    public const string TaxManage = "tax:manage";
    public const string TaxExport = "tax:export";
    public const string PromoManage = "promo:manage";
    public const string PromoEvaluate = "promo:evaluate";
    public const string IntegrationsManage = "integrations:manage";
    public const string BiReportRead = "bi:report:read";
    public const string HrRead = "hr:read";
    public const string HrTerritoryManage = "hr:territory:manage";
    public const string HrEmployeeWrite = "hr:employee:write";
    public const string HrWfmManage = "hr:wfm:manage";
    public const string HrAttendanceWrite = "hr:attendance:write";
    public const string HrLeaveApprove = "hr:leave:approve";
    public const string HrBenefitsManage = "hr:benefits:manage";
    public const string HrPayrollRead = "hr:payroll:read";
    public const string HrPayrollRun = "hr:payroll:run";
    public const string HrPayrollApprove = "hr:payroll:approve";
    public const string HrRecruitmentManage = "hr:recruitment:manage";
    public const string HrLifecycleManage = "hr:lifecycle:manage";
    public const string HrPerformanceManage = "hr:performance:manage";
    public const string HrLmsManage = "hr:lms:manage";
    public const string HrTalentManage = "hr:talent:manage";
    public const string HrSuccessionManage = "hr:succession:manage";
    public const string HrWellnessManage = "hr:wellness:manage";
    public const string HrAnalyticsRead = "hr:analytics:read";
    public const string MdmCustomerRead = "mdm:customer:read";
    public const string MdmCustomerCreate = "mdm:customer:create";
    public const string MdmCustomerUpdate = "mdm:customer:update";
    public const string MdmCustomerActivate = "mdm:customer:activate";
    public const string MdmCustomerBlock = "mdm:customer:block";
    public const string MdmCustomerArchive = "mdm:customer:archive";
    public const string MdmCustomerAssignBranch = "mdm:customer:assign:branch";
    public const string MdmCustomerAssignSalesman = "mdm:customer:assign:salesman";
    public const string MdmCustomerViewSensitive = "mdm:customer:view_sensitive";
    public const string MdmCustomerExport = "mdm:customer:export";
    public const string MdmCustomerMerge = "mdm:customer:merge";
    public const string MdmCustomerApprove = "mdm:customer:approve";
    public const string MdmProductRead = "mdm:product:read";
    public const string MdmProductCreate = "mdm:product:create";
    public const string MdmProductUpdate = "mdm:product:update";
    public const string MdmProductActivate = "mdm:product:activate";
    public const string MdmProductDeactivate = "mdm:product:deactivate";
    public const string MdmProductImport = "mdm:product:import";
    public const string MdmProductExport = "mdm:product:export";
    public const string MdmProductManageUom = "mdm:product:manage_uom";
    public const string MdmProductManageTracking = "mdm:product:manage_tracking";
    public const string PricingRead = "pricing:read";
    public const string PricingWrite = "pricing:write";
    public const string PricingPublish = "pricing:publish";
    public const string PricingRetire = "pricing:retire";
    public const string PricingEvaluate = "pricing:evaluate";
    public const string PricingSimulate = "pricing:simulate";
    public const string PricingContractRead = "pricing:contract:read";
    public const string PricingOverrideRequest = "pricing:override:request";
    public const string PricingOverrideApprove = "pricing:override:approve";
    public const string PricingOfflineManage = "pricing:offline:manage";
    public const string PromoRead = "promo:read";
    public const string PromoWrite = "promo:write";
    public const string PromoApprove = "promo:approve";
    public const string PromoPublish = "promo:publish";
    public const string PromoSuspend = "promo:suspend";
    public const string PromoEmergencyPublish = "promo:emergency_publish";
    public const string PromoSimulate = "promo:simulate";
    public const string PromoBudgetManage = "promo:budget:manage";
    public const string PromoOfflineManage = "promo:offline:manage";

    public static readonly IReadOnlyList<string> TenantAdminDefaults =
    [
        PlatformOrgRead,
        PlatformOrgWrite,
        PlatformAuditRead,
        IamUserRead,
        IamUserWrite,
        IamRoleAssign,
        IamDeviceRevoke,
        MasterDataRead,
        MasterDataWrite,
        MasterDataImport,
        InventoryRead,
        InventoryPost,
        InventoryReserve,
        InventoryTransfer,
        InventoryAdjust,
        InventoryReverse,
        ProcurementRead,
        ProcurementPrWrite,
        ProcurementPoWrite,
        ProcurementPoApprove,
        ProcurementGrnPost,
        ProcurementInvoicePost,
        ProcurementVarianceApprove,
        ProcurementReturnPost,
        SalesRead,
        SalesQuotationWrite,
        SalesOrderWrite,
        SalesDiscountApprove,
        SalesDeliveryPost,
        SalesInvoicePost,
        SalesReturnPost,
        FinanceRead,
        FinanceCoaWrite,
        FinanceJournalPost,
        FinanceJournalReverse,
        FinancePeriodManage,
        FinanceArPost,
        FinanceApPost,
        WmsRead,
        WmsWrite,
        WmsExecute,
        DistributionRead,
        DistributionWrite,
        DistributionDispatch,
        DistributionPod,
        SfaSyncSubmit,
        SfaSyncRead,
        SfaConflictResolve,
        SfaPolicyManage,
        TaxManage,
        TaxExport,
        PromoManage,
        PromoEvaluate,
        IntegrationsManage,
        BiReportRead,
        HrRead,
        HrTerritoryManage,
        HrEmployeeWrite,
        HrWfmManage,
        HrAttendanceWrite,
        HrLeaveApprove,
        HrBenefitsManage,
        HrPayrollRead,
        HrPayrollRun,
        HrPayrollApprove,
        HrRecruitmentManage,
        HrLifecycleManage,
        HrPerformanceManage,
        HrLmsManage,
        HrTalentManage,
        HrSuccessionManage,
        HrWellnessManage,
        HrAnalyticsRead,
        MdmCustomerRead,
        MdmCustomerCreate,
        MdmCustomerUpdate,
        MdmCustomerActivate,
        MdmCustomerBlock,
        MdmCustomerArchive,
        MdmCustomerAssignBranch,
        MdmCustomerAssignSalesman,
        MdmCustomerViewSensitive,
        MdmCustomerExport,
        MdmCustomerMerge,
        MdmCustomerApprove,
        MdmProductRead,
        MdmProductCreate,
        MdmProductUpdate,
        MdmProductActivate,
        MdmProductDeactivate,
        MdmProductImport,
        MdmProductExport,
        MdmProductManageUom,
        MdmProductManageTracking,
        PricingRead,
        PricingWrite,
        PricingPublish,
        PricingRetire,
        PricingEvaluate,
        PricingSimulate,
        PricingContractRead,
        PricingOverrideRequest,
        PricingOverrideApprove,
        PricingOfflineManage,
        PromoRead,
        PromoWrite,
        PromoApprove,
        PromoPublish,
        PromoSuspend,
        PromoEmergencyPublish,
        PromoSimulate,
        PromoBudgetManage,
        PromoOfflineManage
    ];
}

public sealed record UserRecord(
    Guid Id,
    Guid TenantId,
    string Username,
    string Email,
    string PasswordHash,
    bool MustChangePassword,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record RoleRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsSystem,
    IReadOnlySet<string> Permissions) : ITenantScoped;

public sealed record UserScopeAssignment(
    Guid Id,
    Guid TenantId,
    Guid UserId,
    Guid RoleId,
    Guid? LegalEntityId,
    Guid? BranchId,
    Guid? WarehouseId) : ITenantScoped;

public sealed record DeviceSessionRecord(
    Guid Id,
    Guid TenantId,
    Guid UserId,
    string DeviceKey,
    string DeviceName,
    string? Fingerprint,
    bool IsRevoked,
    DateTimeOffset? RevokedAtUtc,
    string? RevokedReason,
    DateTimeOffset LastSeenUtc,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record RefreshTokenRecord(
    Guid Id,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    Guid TokenFamilyId,
    string TokenHash,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? UsedAtUtc,
    Guid? ReplacedByTokenId,
    DateTimeOffset? RevokedAtUtc,
    string? RevokedReason,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record ScopedRoleGrant(
    Guid RoleId,
    IReadOnlySet<string> Permissions,
    Guid TenantId,
    Guid? LegalEntityId,
    Guid? BranchId,
    Guid? WarehouseId);

public sealed record AuthenticatedPrincipal(
    Guid TenantId,
    Guid UserId,
    string Username,
    Guid DeviceId,
    bool MustChangePassword,
    IReadOnlySet<string> Permissions,
    IReadOnlyList<UserScopeAssignment> Scopes,
    IReadOnlyList<ScopedRoleGrant>? Grants = null);
