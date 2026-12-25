using NERP.Domain.Shared;

namespace NERP.Modules.MasterData.Domain;

// =========================================================================
// Wave PROD-1: Product Types, Permitted UOMs & Packaging Dimensions
// =========================================================================
public sealed record ProductTypeRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsStocked,
    bool IsBundle,
    bool IsReturnable,
    bool DefaultAllowFraction,
    bool IsActive,
    int SortOrder,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

public sealed record ProductUomRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid UomId,
    bool IsBase,
    bool AllowFraction,
    int DecimalPrecision,
    bool IsPurchaseUom,
    bool IsSalesUom,
    bool IsInventoryUom,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record ProductPackagingRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid UomId,
    string PackagingLevel,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? HeightCm,
    decimal? GrossWeightKg,
    decimal? NetWeightKg,
    decimal? VolumeCbm,
    bool IsStackable,
    int? MaxStackLayers,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

// =========================================================================
// Wave PROD-2: Attributes, Media, Documents, Suppliers (No Price) & Warehouse Params (No Stock)
// =========================================================================
public sealed record ProductAttributeRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string DataType,
    bool IsRequired,
    bool IsActive) : ITenantScoped;

public sealed record ProductAttributeValueRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid AttributeId,
    string AttributeValue,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record ProductImageRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid FileObjectId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string ChecksumSha256,
    bool IsPrimary,
    int SortOrder,
    DateTimeOffset UploadedAtUtc,
    string UploadedBy) : ITenantScoped;

public sealed record ProductDocumentRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    string DocumentType,
    Guid FileObjectId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    string ChecksumSha256,
    DateOnly? IssuedAt,
    DateOnly? ExpiresAt,
    DateTimeOffset UploadedAtUtc,
    string UploadedBy) : ITenantScoped;

public sealed record ProductSupplierRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid SupplierId,
    string? SupplierProductCode,
    bool IsPreferred,
    decimal MinOrderQty,
    int LeadTimeDays,
    Guid? PurchaseUomId,
    string Status,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record ProductWarehouseSettingRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid WarehouseId,
    decimal MinStockQty,
    decimal? MaxStockQty,
    decimal ReorderPointQty,
    string? PutawayPreference,
    string? PickingPreference,
    string? StorageConstraints,
    string Status,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy) : ITenantScoped;

// =========================================================================
// Wave PROD-3: Lifecycle History, Structured Change Logs & Idempotent Batch Import
// =========================================================================
public sealed record ProductStatusHistoryRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    string? OldStatus,
    string NewStatus,
    string? ReasonCode,
    string? Reason,
    DateTimeOffset ChangedAtUtc,
    string ChangedBy) : ITenantScoped;

public sealed record ProductChangeLogRecord(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    string Action,
    string? CorrelationId,
    string? BeforeJson,
    string? AfterJson,
    DateTimeOffset ChangedAtUtc,
    string ChangedBy) : ITenantScoped;

public sealed record ProductImportJobRecord(
    Guid Id,
    Guid TenantId,
    string IdempotencyKey,
    string FileName,
    string Status,
    int TotalRows,
    int ValidRows,
    int ErrorRows,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CommittedAtUtc) : ITenantScoped;

public sealed record ProductImportRowRecord(
    Guid Id,
    Guid TenantId,
    Guid ImportJobId,
    int RowNumber,
    string? RawSku,
    string? RawName,
    string? RawBaseUomCode,
    string ValidationStatus,
    string? ErrorMessage) : ITenantScoped;

public sealed record ProductPagedResultDto(int Page, int PageSize, int TotalCount, IReadOnlyList<ProductRecord> Items);
public sealed record SfaProductUomSnapshotDto(Guid UomId, string UomCode, bool IsBase, decimal ToBaseFactor, bool AllowFraction, int DecimalPrecision);
public sealed record SfaProductCatalogItemDto(Guid ProductId, string Sku, string Name, string Status, string BaseUomCode, IReadOnlyList<string> Barcodes, IReadOnlyList<SfaProductUomSnapshotDto> SalesUoms);
public sealed record SfaProductProvisionPackageDto(Guid TenantId, string SchemaVersion, string PackageVersion, string ContentSha256, DateTimeOffset GeneratedAtUtc, IReadOnlyList<SfaProductCatalogItemDto> Products);
