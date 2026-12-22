using NERP.Domain.Shared;

namespace NERP.Modules.Platform.Domain;

public sealed record Tenant(
    Guid Id,
    string Code,
    string Name,
    string IsolationTier,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy);

public sealed record LegalEntity(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    string? TaxId,
    string BaseCurrency,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record Branch(
    Guid Id,
    Guid TenantId,
    Guid LegalEntityId,
    string Code,
    string Name,
    string TimezoneIana,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record Warehouse(
    Guid Id,
    Guid TenantId,
    Guid BranchId,
    string Code,
    string Name,
    bool IsActive,
    long Version,
    DateTimeOffset CreatedAtUtc,
    string CreatedBy) : ITenantScoped;

public sealed record AuditLogEntry(
    Guid Id,
    Guid TenantId,
    Guid? ActorUserId,
    string? DeviceId,
    string CorrelationId,
    string Action,
    string EntityType,
    string EntityId,
    string? BeforeJson,
    string? AfterJson,
    string? Reason,
    string? IpAddress,
    DateTimeOffset OccurredAtUtc) : ITenantScoped;
