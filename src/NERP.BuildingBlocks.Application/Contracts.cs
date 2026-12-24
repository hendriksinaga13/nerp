using NERP.Domain.Shared;

namespace NERP.BuildingBlocks.Application;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IOutboxWriter
{
    Task EnqueueAsync(OutboxMessage message, CancellationToken cancellationToken = default);
}

public interface IIdempotencyStore
{
    Task<bool> TryBeginAsync(Guid tenantId, string idempotencyKey, string operation, CancellationToken cancellationToken = default);
    Task MarkCompletedAsync(Guid tenantId, string idempotencyKey, string responseHash, CancellationToken cancellationToken = default);
}

public sealed record TenantContext(Guid TenantId, Guid? LegalEntityId, Guid? BranchId);

public interface ITenantContextAccessor
{
    TenantContext? Current { get; }
    IDisposable BeginTenantScope(Guid tenantId, Guid? legalEntityId = null, Guid? branchId = null);
}

public sealed record PagedRequest
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 200;

    public int Page { get; }
    public int PageSize { get; }
    public string? SortBy { get; }
    public bool Descending { get; }

    public PagedRequest(
        int page = DefaultPage,
        int pageSize = DefaultPageSize,
        string? sortBy = null,
        bool descending = false,
        IReadOnlySet<string>? allowedSortFields = null)
    {
        Page = page < 1 ? DefaultPage : page;
        PageSize = Math.Clamp(pageSize <= 0 ? DefaultPageSize : pageSize, 1, MaxPageSize);
        Descending = descending;

        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            var normalized = sortBy.Trim();
            if (allowedSortFields is not null && !allowedSortFields.Contains(normalized))
            {
                throw new ArgumentException($"Sort field '{normalized}' is not in the allowlist.", nameof(sortBy));
            }

            SortBy = normalized;
        }
    }
}

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    long TotalCount);
