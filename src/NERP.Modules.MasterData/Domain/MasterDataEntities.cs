using NERP.Domain.Shared;

namespace NERP.Modules.MasterData.Domain;

public enum ProductTrackingMode
{
    None,
    Lot,
    Serial,
    LotAndExpiry
}

public sealed record UnitOfMeasure(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record ProductCategory(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    Guid? ParentId,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record ProductBrand(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public enum ProductStatus { Draft = 0, Active = 1, Inactive = 2, Discontinued = 3, Archived = 4 }

public sealed record ProductRecord(
    Guid Id,
    Guid TenantId,
    string Sku,
    string Name,
    Guid CategoryId,
    Guid BrandId,
    Guid BaseUomId,
    ProductTrackingMode TrackingMode,
    string TaxClassCode,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    DateTimeOffset? UpdatedAtUtc = null,
    string? UpdatedBy = null,
    Guid? ProductTypeId = null,
    string? Description = null,
    ProductStatus Status = ProductStatus.Active,
    bool TrackingPolicyLocked = false,
    string? MetadataJson = null) : ITenantScoped, IOptimisticConcurrency;

public sealed record ProductUomConversion(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid FromUomId,
    Guid ToUomId,
    decimal Factor,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null,
    string Status = "Active",
    DateTimeOffset? CreatedAtUtc = null,
    string? CreatedBy = null) : ITenantScoped;

public sealed record ProductBarcode(
    Guid Id,
    Guid TenantId,
    Guid ProductId,
    Guid UomId,
    string Barcode,
    bool IsPrimary,
    string BarcodeType = "EAN13",
    Guid? PackagingId = null,
    bool IsActive = true,
    DateTimeOffset? CreatedAtUtc = null,
    string? CreatedBy = null) : ITenantScoped;

public enum CustomerStatus { Draft = 0, Active = 1, Inactive = 2, Blocked = 3, Archived = 4 }

public sealed record CustomerRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string? TaxId,
    string? TerritoryCode,
    Money CreditLimit,
    int PaymentTermsDays,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy,
    string? LegalName = null,
    Guid? CustomerTypeId = null,
    Guid? CustomerGroupId = null,
    Guid? CustomerChannelId = null,
    Guid? ParentCustomerId = null,
    string? PrimaryPhone = null,
    string? PrimaryEmail = null,
    string? Website = null,
    CustomerStatus Status = CustomerStatus.Active,
    string? Notes = null,
    string? MetadataJson = null,
    DateTimeOffset? UpdatedAtUtc = null,
    string? UpdatedBy = null) : ITenantScoped, IOptimisticConcurrency;

public sealed record SupplierRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string? TaxId,
    string CurrencyCode,
    int PaymentTermsDays,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped, IOptimisticConcurrency;

public sealed record PriceListRecord(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string CurrencyCode,
    bool IsDefault,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record PriceListItemRecord(
    Guid Id,
    Guid TenantId,
    Guid PriceListId,
    Guid ProductId,
    Guid UomId,
    Money UnitPrice,
    DateTimeOffset ValidFromUtc,
    DateTimeOffset? ValidToUtc,
    long Version) : ITenantScoped;
