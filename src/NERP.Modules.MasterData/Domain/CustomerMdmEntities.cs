using NERP.Domain.Shared;

namespace NERP.Modules.MasterData.Domain;

// =========================================================================
// Wave CUST-1: Classifications, Multi-Address & Multi-Contact
// =========================================================================
public sealed record CustomerTypeRecord(Guid Id, Guid TenantId, string Code, string Name, string? Description, bool IsActive, int SortOrder, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc) : ITenantScoped;
public sealed record CustomerGroupRecord(Guid Id, Guid TenantId, string Code, string Name, string? Description, bool IsActive, int SortOrder, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc) : ITenantScoped;
public sealed record CustomerChannelRecord(Guid Id, Guid TenantId, string Code, string Name, string? Description, bool IsActive, int SortOrder, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc) : ITenantScoped;
public sealed record CustomerClassificationTypeRecord(Guid Id, Guid TenantId, string Code, string Name, bool IsActive) : ITenantScoped;
public sealed record CustomerClassificationRecord(Guid Id, Guid TenantId, Guid CustomerId, Guid ClassificationTypeId, string ClassificationValue, DateOnly? EffectiveFrom, DateOnly? EffectiveTo, DateTimeOffset CreatedAtUtc, string CreatedBy) : ITenantScoped;

public sealed record CustomerAddressRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    string? AddressCode,
    string AddressType,
    string? Label,
    string? RecipientName,
    string AddressLine1,
    string? AddressLine2,
    string? Village,
    string? District,
    string? City,
    string? Province,
    string? PostalCode,
    string CountryCode,
    decimal? Latitude,
    decimal? Longitude,
    string? DeliveryInstruction,
    bool IsPrimary,
    bool IsActive,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped;

public sealed record CustomerContactRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    string ContactName,
    string? PositionTitle,
    string? Department,
    string? Phone,
    string? MobilePhone,
    string? Email,
    bool IsPrimary,
    bool IsDecisionMaker,
    bool IsActive,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped;

public sealed record CustomerContactChannelRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerContactId,
    string ChannelType,
    string ChannelValue,
    bool IsVerified,
    DateTimeOffset? VerifiedAtUtc,
    bool IsPrimary) : ITenantScoped;

// =========================================================================
// Wave CUST-2: Sensitive Identifiers, Documents, Relationships, Assignments & Notes
// =========================================================================
public sealed record CustomerIdentifierRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    string IdentifierType,
    string IdentifierValueEncrypted,
    string IdentifierSearchHash,
    string MaskedDisplay,
    string IssuingCountry,
    DateOnly? IssuedAt,
    DateOnly? ExpiresAt,
    bool IsPrimary,
    string VerificationStatus,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record CustomerIdentifierViewDto(
    Guid Id,
    Guid CustomerId,
    string IdentifierType,
    string DisplayValue,
    bool IsUnmasked,
    string IssuingCountry,
    DateOnly? ExpiresAt,
    string VerificationStatus);

public sealed record CustomerDocumentRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    string DocumentType,
    string? DocumentNumberMasked,
    Guid FileObjectId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string ChecksumSha256,
    DateOnly? IssuedAt,
    DateOnly? ExpiresAt,
    string VerificationStatus,
    DateTimeOffset UploadedAtUtc,
    string UploadedBy) : ITenantScoped;

public sealed record CustomerRelationshipRecord(
    Guid Id,
    Guid TenantId,
    Guid FromCustomerId,
    Guid ToCustomerId,
    string RelationshipType,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record CustomerBranchAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    Guid BranchId,
    string AssignmentType,
    bool IsPrimary,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped;

public sealed record CustomerSalesAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    Guid SalesmanId,
    Guid BranchId,
    string AssignmentRole,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Status,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped;

public sealed record CustomerTerritoryAssignmentRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    Guid TerritoryId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record CustomerNoteRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    string NoteType,
    string NoteText,
    string VisibilityScope,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

// =========================================================================
// Wave CUST-3 & CUST-5: Governance, SoD Change Requests, Merge, Import & SFA Subset
// =========================================================================
public sealed record CustomerStatusHistoryRecord(
    Guid Id,
    Guid TenantId,
    Guid CustomerId,
    string? OldStatus,
    string NewStatus,
    string? ReasonCode,
    string? Reason,
    DateTimeOffset ChangedAtUtc,
    string ChangedBy,
    Guid? ApprovalId) : ITenantScoped;

public sealed record CustomerChangeRequestRecord(
    Guid Id,
    Guid TenantId,
    Guid? CustomerId,
    string RequestType,
    string RequestedChangesJson,
    string Reason,
    string Status,
    string RequestedBy,
    DateTimeOffset RequestedAtUtc,
    string? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    string? DecisionNote) : ITenantScoped;

public sealed record CustomerMergeHistoryRecord(
    Guid Id,
    Guid TenantId,
    Guid SurvivingCustomerId,
    Guid MergedCustomerId,
    string MergeReason,
    DateTimeOffset MergedAtUtc,
    string MergedBy,
    Guid? ApprovalId,
    string? BeforeSnapshotJson) : ITenantScoped;

public sealed record CustomerImportJobRecord(
    Guid Id,
    Guid TenantId,
    string FileName,
    string Status,
    int TotalRows,
    int ValidRows,
    int ErrorRows,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CommittedAtUtc) : ITenantScoped;

public sealed record CustomerImportRowRecord(
    Guid Id,
    Guid TenantId,
    Guid ImportJobId,
    int RowNumber,
    string? RawCustomerCode,
    string? RawCustomerName,
    string? RawPhone,
    string ValidationStatus,
    string? ErrorMessage) : ITenantScoped;

public sealed record CustomerPagedResultDto(int Page, int PageSize, int TotalCount, IReadOnlyList<CustomerRecord> Items);
public sealed record CustomerDuplicateCandidateDto(Guid CustomerId, string CustomerCode, string CustomerName, int Score, string MatchReason);
public sealed record SfaCustomerSubsetItemDto(Guid CustomerId, string CustomerCode, string CustomerName, string Status, string? PrimaryPhone, string? City, decimal? Latitude, decimal? Longitude, string AssignmentRole);
public sealed record SfaCustomerProvisionPackageDto(Guid TenantId, Guid SalesmanId, string SchemaVersion, string PackageVersion, string ContentSha256, DateTimeOffset GeneratedAtUtc, IReadOnlyList<SfaCustomerSubsetItemDto> Customers);
